package com.smartfactory.eai;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.ArgumentMatchers.eq;
import static org.mockito.ArgumentMatchers.isNull;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;
import static org.springframework.test.web.client.ExpectedCount.times;
import static org.springframework.test.web.client.match.MockRestRequestMatchers.method;
import static org.springframework.test.web.client.match.MockRestRequestMatchers.requestTo;
import static org.springframework.test.web.client.response.MockRestResponseCreators.withStatus;
import static org.springframework.test.web.client.response.MockRestResponseCreators.withSuccess;

import com.smartfactory.common.message.ProcessCompletedEvent;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import java.time.Instant;
import java.util.Set;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.amqp.AmqpRejectAndDontRequeueException;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.http.HttpMethod;
import org.springframework.http.HttpStatus;
import org.springframework.resilience.annotation.EnableResilientMethods;
import org.springframework.test.context.junit.jupiter.SpringJUnitConfig;
import org.springframework.test.web.client.MockRestServiceServer;
import org.springframework.web.client.RestClient;
import tools.jackson.databind.json.JsonMapper;

/** ERP 송신: @Retryable 재시도 횟수, 성공/실패 이력, DLQ 거부, 중복 송신 방지 */
@SpringJUnitConfig
class ProcessCompletedHandlerTest {

    static final String URL = "http://erp.test/results";

    @Configuration
    @EnableResilientMethods
    static class Config {
        @Bean
        EaiProperties eaiProperties() {
            return new EaiProperties(URL, Set.of("INSP"), "build/test-outbound", 0, "test-key", null);
        }

        @Bean
        RestClient.Builder restClientBuilder() {
            return RestClient.builder();
        }

        @Bean
        MockRestServiceServer server(RestClient.Builder builder) {
            return MockRestServiceServer.bindTo(builder).build();
        }

        @Bean
        ErpClient erpClient(RestClient.Builder builder, MockRestServiceServer server, EaiProperties props) {
            return new ErpClient(builder, props);
        }

        @Bean
        IfMessageLogRepository logs() {
            return mock(IfMessageLogRepository.class);
        }

        @Bean
        ProcessCompletedHandler handler(ErpClient erp, IfMessageLogRepository logs, EaiProperties props) {
            return new ProcessCompletedHandler(JsonMapper.builder().build(), erp, logs, props, new SimpleMeterRegistry());
        }
    }

    @Autowired
    MockRestServiceServer server;

    @Autowired
    IfMessageLogRepository logs;

    @Autowired
    ProcessCompletedHandler handler;

    ProcessCompletedHandler.Envelope env;

    @BeforeEach
    void setUp() {
        server.reset();
        org.mockito.Mockito.reset(logs);
        env = new ProcessCompletedHandler.Envelope(new ProcessCompletedEvent("ev-1", "WO-1", "KMHXX00XXXX000001",
                "GV80", "INSP", Instant.now(), Instant.now(), "OK"), "{}", null);
    }

    @Test
    void retriesThenSucceeds() {
        server.expect(requestTo(URL)).andExpect(method(HttpMethod.POST)).andRespond(withStatus(HttpStatus.SERVICE_UNAVAILABLE));
        server.expect(requestTo(URL)).andRespond(withSuccess());

        handler.sendErp(env);

        server.verify();
        verify(logs).log(eq("ERP"), eq("ev-1"), anyString(), eq("SUCCESS"), eq(1), isNull());
    }

    @Test
    void failsAfterThreeAttemptsAndRejectsToDlq() {
        server.expect(times(3), requestTo(URL)).andRespond(withStatus(HttpStatus.SERVICE_UNAVAILABLE));

        assertThatThrownBy(() -> handler.sendErp(env)).isInstanceOf(AmqpRejectAndDontRequeueException.class);

        server.verify();
        verify(logs).log(eq("ERP"), eq("ev-1"), anyString(), eq("FAIL"), eq(2), anyString());
    }

    @Test
    void onlyOkInspectionIsErpTarget() {
        ProcessCompletedHandler.Envelope ng = new ProcessCompletedHandler.Envelope(new ProcessCompletedEvent("ev-2",
                "WO-1", "KMHXX00XXXX000001", "GV80", "INSP", Instant.now(), Instant.now(), "NG"), "{}", null);
        ProcessCompletedHandler.Envelope trim = new ProcessCompletedHandler.Envelope(new ProcessCompletedEvent("ev-3",
                "WO-1", "KMHXX00XXXX000001", "GV80", "TRIM", Instant.now(), Instant.now(), "OK"), "{}", null);

        assertThat(handler.isErpTarget(env)).isTrue();
        assertThat(handler.isErpTarget(ng)).isFalse();
        assertThat(handler.isErpTarget(trim)).isFalse();
    }

    @Test
    void skipsAlreadySucceededEvent() {
        when(logs.alreadySucceeded("ev-1", "ERP")).thenReturn(true);

        handler.sendErp(env);

        server.verify();
        verify(logs, never()).log(anyString(), anyString(), anyString(), anyString(), org.mockito.ArgumentMatchers.anyInt(), anyString());
    }
}
