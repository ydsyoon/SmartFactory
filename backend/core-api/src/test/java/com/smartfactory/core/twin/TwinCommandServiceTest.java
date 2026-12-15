package com.smartfactory.core.twin;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;

import com.smartfactory.common.message.PlcCommandEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.core.ops.AuditLogMapper;
import com.smartfactory.core.twin.TwinHub.Change;
import java.time.Duration;
import java.time.Instant;
import java.util.List;
import java.util.NoSuchElementException;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.AmqpIOException;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.web.server.ResponseStatusException;

class TwinCommandServiceTest {

    static final Instant T0 = Instant.parse("2026-01-01T00:00:00Z");

    final MutableClock clock = new MutableClock(T0);
    final TwinProperties props = new TwinProperties(100, 5_000, 30, 30, 300, 200);
    final TwinHub hub = new TwinHub(props, clock, f -> { });
    final RabbitTemplate rabbit = mock(RabbitTemplate.class);
    final AuditLogMapper audit = mock(AuditLogMapper.class);
    final TwinCommandService service = new TwinCommandService(hub, rabbit, audit, props);

    void equipment(String status, Instant ts) {
        hub.apply("equipments", List.of(Change.of("equipment:EQ-INSP-01", TwinHub.EQUIPMENT, "status", status, ts)));
    }

    @Test
    void requestThenApproveByAnotherUserPublishesPlcCommandAndAudits() {
        equipment("RUN", T0);
        var cmd = service.request("EQ-INSP-01", "LAMP_ON", "점검", "operator", "10.0.0.1");
        assertThat(cmd.status()).isEqualTo(TwinCommandService.PENDING);
        assertThat(hub.entity("command:" + cmd.id()).orElseThrow().prop("status").orElseThrow().value())
                .isEqualTo("PENDING");

        var done = service.approve(cmd.id(), "admin", "10.0.0.2");

        assertThat(done.status()).isEqualTo(TwinCommandService.EXECUTED);
        verify(rabbit).convertAndSend(eq(Queues.EXCHANGE), eq(Queues.PLC_COMMAND),
                eq(new PlcCommandEvent("EQ-INSP-01", 40010, 1, "twin " + cmd.id() + " operator/admin")));
        verify(audit).insert(eq("operator"), eq("TWIN_CMD_REQUEST"), anyString(), eq("10.0.0.1"));
        verify(audit).insert(eq("admin"), eq("TWIN_CMD_APPROVE"), anyString(), eq("10.0.0.2"));
        assertThat(hub.entity("command:" + cmd.id()).orElseThrow().prop("status").orElseThrow().value())
                .isEqualTo("EXECUTED");
        assertThatThrownBy(() -> service.approve(cmd.id(), "admin", "ip")).isInstanceOf(IllegalStateException.class);
    }

    @Test
    void rejectsUnknownCommandUnknownEquipmentAndSelfApproval() {
        equipment("RUN", T0);
        assertThatThrownBy(() -> service.request("EQ-INSP-01", "SET_SPEED", "", "operator", "ip"))
                .isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> service.request("EQ-X", "LAMP_ON", "", "operator", "ip"))
                .isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> service.approve("nope", "admin", "ip")).isInstanceOf(NoSuchElementException.class);

        var cmd = service.request("EQ-INSP-01", "LAMP_OFF", "", "admin", "ip");
        assertThatThrownBy(() -> service.approve(cmd.id(), "admin", "ip")).isInstanceOf(ResponseStatusException.class);
        verify(rabbit, never()).convertAndSend(anyString(), anyString(), any(Object.class));
    }

    @Test
    void interlockBlocksStaleEquipmentDataAndKeepsCommandPending() {
        equipment("RUN", T0);
        var cmd = service.request("EQ-INSP-01", "LAMP_ON", "", "operator", "ip");
        clock.advance(Duration.ofSeconds(45));

        assertThatThrownBy(() -> service.approve(cmd.id(), "admin", "ip"))
                .isInstanceOf(IllegalStateException.class).hasMessageContaining("STALE");
        verify(audit).insert(eq("admin"), eq("TWIN_CMD_INTERLOCK"), anyString(), eq("ip"));
        verify(rabbit, never()).convertAndSend(anyString(), anyString(), any(Object.class));

        equipment("RUN", clock.instant());
        assertThat(service.approve(cmd.id(), "admin", "ip").status()).isEqualTo(TwinCommandService.EXECUTED);
    }

    @Test
    void expiresPendingCommandsAndRecordsPublishFailure() {
        equipment("RUN", T0);
        var stale = service.request("EQ-INSP-01", "LAMP_ON", "", "operator", "ip");
        clock.advance(Duration.ofSeconds(301));
        service.expire();
        assertThat(service.list()).first().extracting(TwinCommandService.CommandView::status)
                .isEqualTo(TwinCommandService.EXPIRED);
        assertThatThrownBy(() -> service.approve(stale.id(), "admin", "ip")).isInstanceOf(IllegalStateException.class);

        equipment("RUN", clock.instant());
        doThrow(new AmqpIOException(new java.io.IOException("mq down")))
                .when(rabbit).convertAndSend(anyString(), anyString(), any(Object.class));
        var cmd = service.request("EQ-INSP-01", "LAMP_ON", "", "operator", "ip");
        assertThat(service.approve(cmd.id(), "admin", "ip").status()).isEqualTo(TwinCommandService.FAILED);

        var rejected = service.request("EQ-INSP-01", "LAMP_OFF", "", "operator", "ip");
        assertThat(service.reject(rejected.id(), "admin", "불필요", "ip").detail()).isEqualTo("불필요");
        assertThat(service.list()).extracting(TwinCommandService.CommandView::id)
                .containsExactly(rejected.id(), cmd.id(), stale.id());
    }
}
