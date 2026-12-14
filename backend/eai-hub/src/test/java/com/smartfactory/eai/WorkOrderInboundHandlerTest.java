package com.smartfactory.eai;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.ArgumentMatchers.isNull;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.verifyNoInteractions;

import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.WorkOrderReceivedEvent;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import java.time.LocalDate;
import java.util.Set;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.mockito.ArgumentCaptor;
import org.springframework.amqp.AmqpException;
import org.springframework.amqp.core.AmqpTemplate;

/** ERP 인바운드: 인증, XML 검증(XXE 차단 포함), IN 이력, MQ 발행 */
class WorkOrderInboundHandlerTest {

    static final String KEY = "test-inbound-key-0123";
    static final String XML = """
            <?xml version="1.0" encoding="UTF-8"?>
            <WorkOrder>
              <ErpOrderNo>ERP-0000000001</ErpOrderNo>
              <Vin>KMHPSH00000000001</Vin>
              <Model>GV80</Model>
              <PlanDate>2026-03-02</PlanDate>
            </WorkOrder>
            """;

    AmqpTemplate amqp;
    IfMessageLogRepository logs;
    WorkOrderInboundHandler handler;

    @BeforeEach
    void setUp() {
        amqp = mock(AmqpTemplate.class);
        logs = mock(IfMessageLogRepository.class);
        handler = new WorkOrderInboundHandler(amqp, logs,
                new EaiProperties("http://erp", Set.of("INSP"), "build/out", 0, KEY, null), new SimpleMeterRegistry());
    }

    @Test
    void acceptsValidXmlAndPublishes() {
        WorkOrderInboundHandler.Result r = handler.receive(KEY, XML);

        assertThat(r.outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.ACCEPTED);
        ArgumentCaptor<Object> sent = ArgumentCaptor.forClass(Object.class);
        verify(amqp).convertAndSend(eq(Queues.EXCHANGE), eq(Queues.WORK_ORDER_RECEIVED), sent.capture());
        WorkOrderReceivedEvent e = (WorkOrderReceivedEvent) sent.getValue();
        assertThat(e.ifId()).isEqualTo(r.ifId());
        assertThat(e.erpOrderNo()).isEqualTo("ERP-0000000001");
        assertThat(e.vin()).isEqualTo("KMHPSH00000000001");
        assertThat(e.planDate()).isEqualTo(LocalDate.of(2026, 3, 2));
        verify(logs).logInbound(eq("ERP"), eq(r.ifId()), eq(XML), eq("SUCCESS"), isNull());
    }

    @Test
    void rejectsWrongApiKeyWithoutLogging() {
        assertThat(handler.receive("wrong", XML).outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.UNAUTHORIZED);
        assertThat(handler.receive(null, XML).outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.UNAUTHORIZED);
        verifyNoInteractions(amqp, logs);
    }

    @Test
    void rejectsInvalidVinAndLogsFail() {
        WorkOrderInboundHandler.Result r = handler.receive(KEY, XML.replace("KMHPSH00000000001", "KMHPSH0000000000O"));

        assertThat(r.outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.INVALID);
        verify(logs).logInbound(eq("ERP"), anyString(), anyString(), eq("FAIL"), anyString());
        verifyNoInteractions(amqp);
    }

    @Test
    void rejectsDoctypeToPreventXxe() {
        String xxe = """
                <?xml version="1.0"?>
                <!DOCTYPE WorkOrder [<!ENTITY x SYSTEM "file:///etc/passwd">]>
                <WorkOrder><ErpOrderNo>&x;</ErpOrderNo><Vin>KMHPSH00000000001</Vin><Model>GV80</Model><PlanDate>2026-03-02</PlanDate></WorkOrder>
                """;

        assertThat(handler.receive(KEY, xxe).outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.INVALID);
        verifyNoInteractions(amqp);
    }

    @Test
    void publishFailureIsLoggedAsFail() {
        doThrow(new AmqpException("down")).when(amqp).convertAndSend(anyString(), anyString(), any(Object.class));

        assertThat(handler.receive(KEY, XML).outcome()).isEqualTo(WorkOrderInboundHandler.Outcome.PUBLISH_FAILED);
        verify(logs).logInbound(eq("ERP"), anyString(), eq(XML), eq("FAIL"), anyString());
        verify(logs, never()).logInbound(anyString(), anyString(), anyString(), eq("SUCCESS"), any());
    }
}
