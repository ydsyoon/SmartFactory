package com.smartfactory.eai;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.util.concurrent.atomic.AtomicInteger;
import org.springframework.http.MediaType;
import org.springframework.resilience.annotation.Retryable;
import org.springframework.stereotype.Component;
import org.springframework.web.client.RestClient;

/** ERP 실적 송신 (HTTP JSON). 실패 시 0.5초 → 1초 간격으로 2회 재시도(총 3회 시도). */
@Component
public class ErpClient {

    private final RestClient restClient;
    private final EaiProperties props;

    public ErpClient(RestClient.Builder builder, EaiProperties props) {
        this.restClient = builder.build();
        this.props = props;
    }

    @Retryable(maxRetries = 2, delay = 500, multiplier = 2)
    public void send(ProcessCompletedEvent event, AtomicInteger attempts) {
        attempts.incrementAndGet();
        restClient.post()
                .uri(props.erpEndpoint())
                .contentType(MediaType.APPLICATION_JSON)
                .body(event)
                .retrieve()
                .toBodilessEntity();
    }
}
