package com.smartfactory.core.api;

import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.security.AlertProperties;
import com.smartfactory.core.security.SecurityConfig;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.List;
import java.util.Map;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

/**
 * Prometheus Alertmanager webhook 수신 → ops.alarm 등록 + /topic/alarms 푸시.
 * 대시보드 알람 패널과 같은 경로로 운영자에게 노출되어, 지표 기반 장애도 업무 알람과 함께 확인·ACK 한다.
 */
@RestController
public class AlertWebhookController {

    private static final Logger log = LoggerFactory.getLogger(AlertWebhookController.class);
    private static final int MAX_MESSAGE = 1000;

    /** Alertmanager webhook payload (사용 필드만) */
    public record AlertmanagerPayload(String status, List<Alert> alerts) {
    }

    public record Alert(String status, Map<String, String> labels, Map<String, String> annotations) {
    }

    private final AlarmMapper alarms;
    private final SimpMessagingTemplate messaging;
    private final byte[] token;

    public AlertWebhookController(AlarmMapper alarms, SimpMessagingTemplate messaging, AlertProperties props) {
        if (props.webhookToken() == null || props.webhookToken().length() < 16) {
            throw new IllegalStateException("app.alert.webhook-token(ALERT_WEBHOOK_TOKEN) 은 16자 이상이어야 합니다.");
        }
        this.alarms = alarms;
        this.messaging = messaging;
        this.token = ("Bearer " + props.webhookToken()).getBytes(StandardCharsets.UTF_8);
    }

    /** @return 등록한 알람 수 */
    @PostMapping(SecurityConfig.ALERT_WEBHOOK_PATH)
    public Map<String, Integer> receive(@RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String auth,
                                        @RequestBody AlertmanagerPayload payload) {
        if (auth == null || !MessageDigest.isEqual(token, auth.getBytes(StandardCharsets.UTF_8))) {
            throw new ResponseStatusException(HttpStatus.UNAUTHORIZED, "invalid webhook token");
        }
        int count = 0;
        for (Alert a : payload.alerts() == null ? List.<Alert>of() : payload.alerts()) {
            AlarmMapper.NewAlarm alarm = toAlarm(a);
            alarms.insert(alarm);
            messaging.convertAndSend("/topic/alarms", alarm);
            count++;
        }
        log.info("Alertmanager webhook 수신 status={} alerts={}", payload.status(), count);
        return Map.of("received", count);
    }

    static AlarmMapper.NewAlarm toAlarm(Alert a) {
        Map<String, String> labels = a.labels() == null ? Map.of() : a.labels();
        Map<String, String> annotations = a.annotations() == null ? Map.of() : a.annotations();
        boolean resolved = "resolved".equalsIgnoreCase(a.status());
        String level = resolved ? "INFO" : "critical".equalsIgnoreCase(labels.get("severity")) ? "CRITICAL" : "WARN";
        String name = labels.getOrDefault("alertname", "unknown");
        String summary = annotations.getOrDefault("summary", annotations.getOrDefault("description", ""));
        String message = (resolved ? "[해소] " : "[발생] ") + name + (summary.isBlank() ? "" : " - " + summary);
        if (message.length() > MAX_MESSAGE) {
            message = message.substring(0, MAX_MESSAGE);
        }
        return new AlarmMapper.NewAlarm(level, "PROMETHEUS", message);
    }
}
