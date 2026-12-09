package com.smartfactory.core.api;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;

import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.core.security.AlertProperties;
import java.util.List;
import java.util.Map;
import org.junit.jupiter.api.Test;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.web.server.ResponseStatusException;

class AlertWebhookControllerTest {

    static final String TOKEN = "test-webhook-token-0123";

    final AlarmMapper alarms = mock(AlarmMapper.class);
    final SimpMessagingTemplate messaging = mock(SimpMessagingTemplate.class);
    final AlertWebhookController controller = new AlertWebhookController(alarms, messaging, new AlertProperties(TOKEN));

    @Test
    void mapsSeverityAndResolvedStatus() {
        AlarmMapper.NewAlarm critical = AlertWebhookController.toAlarm(new AlertWebhookController.Alert("firing",
                Map.of("alertname", "TargetDown", "severity", "critical"), Map.of("summary", "core-api 다운")));
        assertThat(critical.level).isEqualTo("CRITICAL");
        assertThat(critical.source).isEqualTo("PROMETHEUS");
        assertThat(critical.message).isEqualTo("[발생] TargetDown - core-api 다운");

        AlarmMapper.NewAlarm warn = AlertWebhookController.toAlarm(new AlertWebhookController.Alert("firing",
                Map.of("alertname", "MqBacklog", "severity", "warning"), null));
        assertThat(warn.level).isEqualTo("WARN");
        assertThat(warn.message).isEqualTo("[발생] MqBacklog");

        AlarmMapper.NewAlarm resolved = AlertWebhookController.toAlarm(new AlertWebhookController.Alert("resolved",
                Map.of("alertname", "TargetDown", "severity", "critical"), Map.of()));
        assertThat(resolved.level).isEqualTo("INFO");
        assertThat(resolved.message).startsWith("[해소] TargetDown");
    }

    @Test
    void rejectsInvalidTokenAndRegistersEachAlert() {
        var payload = new AlertWebhookController.AlertmanagerPayload("firing", List.of(
                new AlertWebhookController.Alert("firing", Map.of("alertname", "A"), Map.of()),
                new AlertWebhookController.Alert("firing", Map.of("alertname", "B"), Map.of())));

        assertThatThrownBy(() -> controller.receive("Bearer wrong", payload)).isInstanceOf(ResponseStatusException.class);
        assertThatThrownBy(() -> controller.receive(null, payload)).isInstanceOf(ResponseStatusException.class);
        verify(alarms, never()).insert(any());

        assertThat(controller.receive("Bearer " + TOKEN, payload)).containsEntry("received", 2);
        verify(alarms, times(2)).insert(any());
    }

    @Test
    void shortTokenFailsFast() {
        assertThatThrownBy(() -> new AlertWebhookController(alarms, messaging, new AlertProperties("short")))
                .isInstanceOf(IllegalStateException.class);
    }
}
