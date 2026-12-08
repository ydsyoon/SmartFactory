package com.smartfactory.plc;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.common.message.Queues;
import io.micrometer.core.instrument.MeterRegistry;
import java.time.Instant;
import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.boot.health.contributor.Health;
import org.springframework.boot.health.contributor.HealthIndicator;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** 설비별 레지스터를 주기적으로 폴링하고, 상태가 바뀐 경우에만 이벤트를 발행한다. */
@Component("plcConnections")
public class PlcPoller implements HealthIndicator {

    private static final Logger log = LoggerFactory.getLogger(PlcPoller.class);

    private record Last(PlcSnapshot snapshot, boolean connected, Instant at, String error) {
    }

    private final PlcProperties props;
    private final PlcReader reader;
    private final RabbitTemplate rabbitTemplate;
    private final MeterRegistry meterRegistry;
    private final Map<String, Last> last = new ConcurrentHashMap<>();

    public PlcPoller(PlcProperties props, PlcReader reader, RabbitTemplate rabbitTemplate, MeterRegistry meterRegistry) {
        this.props = props;
        this.reader = reader;
        this.rabbitTemplate = rabbitTemplate;
        this.meterRegistry = meterRegistry;
    }

    @Scheduled(fixedDelayString = "${app.plc.poll-interval-ms}")
    public void poll() {
        for (PlcProperties.Equipment eq : props.equipments()) {
            pollOne(eq);
        }
    }

    void pollOne(PlcProperties.Equipment eq) {
        Last prev = last.get(eq.equipId());
        PlcSnapshot snap;
        try {
            snap = reader.read(eq);
        } catch (Exception e) {
            if (prev == null || prev.connected()) {
                log.warn("PLC 읽기 실패 {} ({}:{}): {}", eq.equipId(), eq.host(), eq.port(), e.getMessage());
            }
            meterRegistry.counter("sf.plc.read.errors", "equip", eq.equipId()).increment();
            last.put(eq.equipId(), new Last(prev == null ? null : prev.snapshot(), false, Instant.now(), e.getMessage()));
            return;
        }
        Instant now = Instant.now();
        boolean changed = prev == null || prev.snapshot() == null || prev.snapshot().state() != snap.state();
        if (changed) {
            try {
                rabbitTemplate.convertAndSend(Queues.EXCHANGE, Queues.EQUIPMENT_STATUS,
                        new EquipmentStatusEvent(eq.equipId(), snap.state(), snap.counter(), now));
                log.info("설비 상태 변경 {}: {} -> {} (counter={})", eq.equipId(),
                        prev == null || prev.snapshot() == null ? "-" : prev.snapshot().state(), snap.state(), snap.counter());
            } catch (RuntimeException e) {
                // 발행 실패 시 이전 스냅샷을 유지해 다음 주기에 다시 발행한다.
                log.warn("설비 상태 발행 실패 {}: {}", eq.equipId(), e.getMessage());
                last.put(eq.equipId(), new Last(prev == null ? null : prev.snapshot(), true, now, null));
                return;
            }
        }
        last.put(eq.equipId(), new Last(snap, true, now, null));
    }

    @Override
    public Health health() {
        Map<String, Object> details = new LinkedHashMap<>();
        boolean allUp = true;
        for (PlcProperties.Equipment eq : props.equipments()) {
            Last l = last.get(eq.equipId());
            boolean up = l != null && l.connected();
            allUp &= up;
            details.put(eq.equipId(), l == null ? "NOT_POLLED" : !up ? "DOWN " + l.error() : l.snapshot() == null ? "UP" : "UP state=" + l.snapshot().state());
        }
        return (allUp ? Health.up() : Health.down()).withDetails(details).build();
    }
}
