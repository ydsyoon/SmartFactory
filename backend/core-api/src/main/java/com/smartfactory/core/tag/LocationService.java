package com.smartfactory.core.tag;

import com.smartfactory.common.message.ProcessCompletedEvent;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.core.ops.OutboxMapper;
import com.smartfactory.core.service.PlcCommandPublisher;
import com.smartfactory.mes.MesService;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import java.time.Duration;
import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.List;
import java.util.Objects;
import java.util.Optional;
import java.util.concurrent.atomic.AtomicReference;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;
import tools.jackson.databind.json.JsonMapper;

/**
 * 태그 인식 이벤트 처리: 위치 이력 저장 → 구역 판정 → 공정 In/Out(MES) → Outbox → 실시간 푸시.
 * DB 가 서로 달라 분산 트랜잭션 대신 DB 별 로컬 트랜잭션 + Outbox 로 처리한다.
 */
@Service
public class LocationService {

    private static final Logger log = LoggerFactory.getLogger(LocationService.class);

    public record LocationMessage(String tagId, String vin, BigDecimal x, BigDecimal y, String zoneId, Instant readAt) {
    }

    public record VehicleLocation(String vin, String model, String currentZoneId, BigDecimal x, BigDecimal y,
                                  Instant readAt) {
    }

    private record ZoneChange(String vin, String fromZone, String toZone) {
    }

    private final JdbcClient tagJdbc;
    private final TransactionTemplate tagTx;
    private final ZoneLocator zoneLocator;
    private final MesService mesService;
    private final OutboxMapper outboxMapper;
    private final SimpMessagingTemplate messaging;
    private final JsonMapper json;
    private final Counter processed;
    private final MeterRegistry registry;
    private final PlcCommandPublisher plcCommands;

    public LocationService(@Qualifier("tagJdbcClient") JdbcClient tagJdbc,
                           @Qualifier("tagTransactionTemplate") TransactionTemplate tagTx,
                           ZoneLocator zoneLocator, MesService mesService, OutboxMapper outboxMapper,
                           SimpMessagingTemplate messaging, JsonMapper json, MeterRegistry registry,
                           PlcCommandPublisher plcCommands) {
        this.tagJdbc = tagJdbc;
        this.tagTx = tagTx;
        this.zoneLocator = zoneLocator;
        this.mesService = mesService;
        this.outboxMapper = outboxMapper;
        this.messaging = messaging;
        this.json = json;
        this.registry = registry;
        this.plcCommands = plcCommands;
        this.processed = Counter.builder("sf.core.tag.reads").description("처리한 태그 인식 이벤트 수").register(registry);
    }

    public void handle(TagReadEvent e) {
        String zoneId = resolveZone(e);
        // MES/Outbox 처리 실패 시 tag 트랜잭션도 롤백되어 메시지 재처리 시 다시 시도된다.
        // MES 공정 전환은 멱등(같은 공정이면 무시)이라 tag 커밋 실패 후 재처리돼도 중복 실적이 생기지 않는다.
        AtomicReference<ProcessCompletedEvent> done = new AtomicReference<>();
        ZoneChange change = tagTx.execute(status -> {
            ZoneChange c = saveLocation(e, zoneId);
            if (c != null) {
                String processCode = c.toZone() == null ? null
                        : zoneLocator.byId(c.toZone()).map(ZoneLocator.Zone::processCode).orElse(null);
                Optional<ProcessCompletedEvent> completed = mesService.changeProcess(c.vin(), processCode, e.readAt());
                completed.ifPresent(this::writeOutbox);
                completed.ifPresent(done::set);
                if (c.toZone() == null && mesService.activeWorkOrder(c.vin()).isEmpty()) {
                    releaseTag(e.tagId(), e.readAt());
                }
            }
            return c;
        });
        processed.increment();
        if (done.get() != null) {
            recordDwell(done.get());
            if (MesService.REPAIR.equals(done.get().processCode())) {
                plcCommands.syncInspectionLamp("REPAIR out " + done.get().vin());
            }
        }
        messaging.convertAndSend("/topic/locations",
                new LocationMessage(e.tagId(), change == null ? currentVin(e.tagId()) : change.vin(),
                        e.x(), e.y(), zoneId, e.readAt()));
    }

    private String resolveZone(TagReadEvent e) {
        if (zoneLocator.hasPolygons()) {
            return zoneLocator.locate(e.x(), e.y()).map(ZoneLocator.Zone::zoneId).orElse(null);
        }
        return tagJdbc.sql("SELECT zone_id FROM reader WHERE reader_id = ?").param(e.readerId())
                .query(String.class).optional().orElse(null);
    }

    /** @return 매핑된 차량의 구역이 바뀌었으면 변경 정보, 아니면 null */
    private ZoneChange saveLocation(TagReadEvent e, String zoneId) {
        String vin = currentVin(e.tagId());
        Timestamp readAt = Timestamp.from(e.readAt());
        tagJdbc.sql("""
                        INSERT INTO location_history (tag_id, vin, x, y, zone_id, rssi, read_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?)""")
                .params(e.tagId(), vin, e.x(), e.y(), zoneId, e.rssi(), readAt)
                .update();
        int updated = tagJdbc.sql("UPDATE tag SET last_seen_at = ? WHERE tag_id = ? AND (last_seen_at IS NULL OR last_seen_at < ?)")
                .params(readAt, e.tagId(), readAt).update();
        if (updated == 0 && !tagExists(e.tagId())) {
            log.debug("미등록 태그 인식: {}", e.tagId());
        }
        if (vin == null) {
            return null;
        }
        String previous = tagJdbc.sql("SELECT current_zone_id FROM vehicle WHERE vin = ? FOR UPDATE").param(vin)
                .query((rs, n) -> Optional.ofNullable(rs.getString(1))).optional().flatMap(o -> o).orElse(null);
        if (Objects.equals(previous, zoneId)) {
            return null;
        }
        tagJdbc.sql("UPDATE vehicle SET current_zone_id = ? WHERE vin = ?").params(zoneId, vin).update();
        log.info("차량 구역 변경 vin={} {} -> {}", vin, previous, zoneId);
        return new ZoneChange(vin, previous, zoneId);
    }

    /** 작업지시가 완료된 차량이 라인을 벗어나면 태그를 회수(매핑 해제)해 다른 차량에 재사용할 수 있게 한다. */
    private void releaseTag(String tagId, Instant at) {
        tagJdbc.sql("UPDATE tag_vehicle_map SET unmapped_at = ? WHERE tag_id = ? AND unmapped_at IS NULL")
                .params(Timestamp.from(at), tagId).update();
        log.info("작업 완료 차량 라인 이탈 → 태그 회수 tag={}", tagId);
    }

    /** 공정 체류시간(In→Out) 분포. Grafana 에서 공정별 p95 로 병목을 본다. */
    private void recordDwell(ProcessCompletedEvent ev) {
        Timer.builder("sf.mes.process.dwell")
                .description("공정 체류시간 (In→Out)")
                .tag("process", ev.processCode())
                .publishPercentileHistogram()
                .minimumExpectedValue(Duration.ofSeconds(1))
                .maximumExpectedValue(Duration.ofHours(2))
                .register(registry)
                .record(Duration.between(ev.inTime(), ev.outTime()));
    }

    private void writeOutbox(ProcessCompletedEvent event) {
        outboxMapper.insert(new OutboxMapper.OutboxEvent(event.eventId(), "PROCESS_COMPLETED",
                json.writeValueAsString(event)));
    }

    private boolean tagExists(String tagId) {
        return tagJdbc.sql("SELECT COUNT(*) FROM tag WHERE tag_id = ?").param(tagId).query(Integer.class).single() > 0;
    }

    String currentVin(String tagId) {
        return tagJdbc.sql("SELECT vin FROM tag_vehicle_map WHERE tag_id = ? AND unmapped_at IS NULL").param(tagId)
                .query(String.class).optional().orElse(null);
    }

    public Optional<VehicleLocation> vehicleLocation(String vin) {
        return tagJdbc.sql("""
                        SELECT v.vin, v.model, v.current_zone_id, h.x, h.y, h.read_at
                        FROM vehicle v
                        LEFT JOIN LATERAL (
                            SELECT x, y, read_at FROM location_history
                            WHERE vin = v.vin ORDER BY read_at DESC LIMIT 1) h ON true
                        WHERE v.vin = ?""")
                .param(vin)
                .query((rs, n) -> new VehicleLocation(rs.getString("vin"), rs.getString("model"),
                        rs.getString("current_zone_id"), rs.getBigDecimal("x"), rs.getBigDecimal("y"),
                        rs.getTimestamp("read_at") == null ? null : rs.getTimestamp("read_at").toInstant()))
                .optional();
    }

    public List<LocationMessage> history(String vin, Instant from, Instant to) {
        return tagJdbc.sql("""
                        SELECT tag_id, vin, x, y, zone_id, read_at FROM location_history
                        WHERE vin = ? AND read_at >= ? AND read_at < ? ORDER BY read_at LIMIT 10000""")
                .params(vin, Timestamp.from(from), Timestamp.from(to))
                .query((rs, n) -> new LocationMessage(rs.getString("tag_id"), rs.getString("vin"),
                        rs.getBigDecimal("x"), rs.getBigDecimal("y"), rs.getString("zone_id"),
                        rs.getTimestamp("read_at").toInstant()))
                .list();
    }
}
