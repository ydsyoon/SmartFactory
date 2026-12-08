package com.smartfactory.plc;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.common.message.Queues;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import java.util.ArrayDeque;
import java.util.Deque;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.boot.health.contributor.Status;

class PlcPollerTest {

    final PlcProperties.Equipment eq = new PlcProperties.Equipment("EQ-1", "localhost", 502, 1);
    final RabbitTemplate rabbit = mock(RabbitTemplate.class);
    final Deque<Object> readings = new ArrayDeque<>();

    PlcPoller poller() {
        PlcReader reader = e -> {
            Object r = readings.pop();
            if (r instanceof Exception ex) {
                throw ex;
            }
            return (PlcSnapshot) r;
        };
        return new PlcPoller(new PlcProperties(1000, 1000, List.of(eq)), reader, rabbit, new SimpleMeterRegistry());
    }

    @Test
    void publishesOnlyWhenStateChanges() {
        readings.addAll(List.of(new PlcSnapshot(1, 10), new PlcSnapshot(1, 11), new PlcSnapshot(2, 12)));
        PlcPoller poller = poller();

        poller.poll();
        poller.poll();
        poller.poll();

        verify(rabbit, times(2)).convertAndSend(eq(Queues.EXCHANGE), eq(Queues.EQUIPMENT_STATUS), any(EquipmentStatusEvent.class));
        assertThat(poller.health().getStatus()).isEqualTo(Status.UP);
    }

    @Test
    void readFailureMarksHealthDownWithoutPublishing() {
        readings.add(new java.io.IOException("connection refused"));
        PlcPoller poller = poller();

        poller.poll();

        verify(rabbit, never()).convertAndSend(anyString(), anyString(), any(Object.class));
        assertThat(poller.health().getStatus()).isEqualTo(Status.DOWN);
    }
}
