package com.smartfactory.core.tag;

import com.smartfactory.common.message.TagStatusEvent;
import com.smartfactory.core.ops.AlarmMapper;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.stereotype.Service;

/**
 * 태그 센서 상태(TS 전문) 처리: 배터리/최종 수신 시각 갱신 → 과열 시 WARN 알람 → 실시간 푸시.
 * 과열 알람은 임계치를 넘는 순간 1회만 발생시키고, 정상 온도로 돌아오면 재무장한다.
 */
@Service
public class TagStatusService {

    private static final Logger log = LoggerFactory.getLogger(TagStatusService.class);

    public record TagStatusMessage(String tagId, int battery, BigDecimal temperature, Instant measuredAt) {
    }

    private final JdbcClient tagJdbc;
    private final AlarmMapper alarmMapper;
    private final SimpMessagingTemplate messaging;
    private final BigDecimal tempThreshold;
    private final Counter received;
    private final Set<String> overheated = ConcurrentHashMap.newKeySet();

    public TagStatusService(@Qualifier("tagJdbcClient") JdbcClient tagJdbc, AlarmMapper alarmMapper,
                            SimpMessagingTemplate messaging, MeterRegistry registry,
                            @Value("${app.tag.temp-alarm-threshold:60}") BigDecimal tempThreshold) {
        this.tagJdbc = tagJdbc;
        this.alarmMapper = alarmMapper;
        this.messaging = messaging;
        this.tempThreshold = tempThreshold;
        this.received = Counter.builder("sf.core.tag.status").description("처리한 태그 센서상태 이벤트 수").register(registry);
    }

    public void handle(TagStatusEvent e) {
        Timestamp at = Timestamp.from(e.measuredAt());
        int updated = tagJdbc.sql("""
                        UPDATE tag SET battery = ?,
                               last_seen_at = CASE WHEN last_seen_at IS NULL OR last_seen_at < ? THEN ? ELSE last_seen_at END
                        WHERE tag_id = ?""")
                .params((short) e.battery(), at, at, e.tagId()).update();
        if (updated == 0) {
            log.warn("미등록 태그 센서상태 무시: {}", e.tagId());
            return;
        }
        received.increment();
        if (e.temperature().compareTo(tempThreshold) > 0) {
            if (overheated.add(e.tagId())) {
                AlarmMapper.NewAlarm alarm = new AlarmMapper.NewAlarm("WARN", e.tagId(),
                        "태그 과열 " + e.temperature() + "℃ (임계 " + tempThreshold + "℃)");
                alarmMapper.insert(alarm);
                messaging.convertAndSend("/topic/alarms", alarm);
            }
        } else {
            overheated.remove(e.tagId());
        }
        messaging.convertAndSend("/topic/tag-status",
                new TagStatusMessage(e.tagId(), e.battery(), e.temperature(), e.measuredAt()));
    }
}
