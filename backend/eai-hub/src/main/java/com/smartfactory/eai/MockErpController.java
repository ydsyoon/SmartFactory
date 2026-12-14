package com.smartfactory.eai;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.atomic.AtomicLong;
import java.util.concurrent.atomic.AtomicReference;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.client.RestClient;

/** Mock ERP: 실적 수신. fail-rate 로 장애를 흉내 내 재시도/DLQ/재전송을 시연한다. (로컬 개발용) */
@RestController
@RequestMapping("/mock/erp")
public class MockErpController {

    private static final Logger log = LoggerFactory.getLogger(MockErpController.class);
    private static final String[] MODELS = {"GV80", "G90", "IONIQ5"};

    private final AtomicReference<Double> failRate;
    private final AtomicLong received = new AtomicLong();
    private final EaiProperties props;
    private final RestClient restClient;

    public MockErpController(EaiProperties props, RestClient.Builder builder) {
        this.failRate = new AtomicReference<>(props.mockErpFailRate());
        this.props = props;
        this.restClient = builder.build();
    }

    @PostMapping("/results")
    public ResponseEntity<Void> receive(@RequestBody ProcessCompletedEvent event) {
        if (ThreadLocalRandom.current().nextDouble() < failRate.get()) {
            log.warn("[MOCK ERP] 장애 응답 503 vin={}", event.vin());
            return ResponseEntity.status(HttpStatus.SERVICE_UNAVAILABLE).build();
        }
        received.incrementAndGet();
        log.info("[MOCK ERP] 실적 수신 vin={} process={} result={}", event.vin(), event.processCode(), event.result());
        return ResponseEntity.ok().build();
    }

    @PutMapping("/fail-rate")
    public double changeFailRate(@RequestParam double value) {
        if (value < 0 || value > 1) {
            throw new IllegalArgumentException("0.0~1.0");
        }
        failRate.set(value);
        return value;
    }

    @GetMapping("/stats")
    public java.util.Map<String, Object> stats() {
        return java.util.Map.of("received", received.get(), "failRate", failRate.get());
    }

    /** ERP 측 작업지시 push 시뮬레이션: XML 전문을 EAI 인바운드 엔드포인트로 POST 한다. */
    @PostMapping("/push-work-order")
    public List<Map<String, Object>> pushWorkOrders(@RequestParam(defaultValue = "1") int count) {
        if (count < 1 || count > 20) {
            throw new IllegalArgumentException("count 1~20");
        }
        List<Map<String, Object>> results = new ArrayList<>();
        long base = System.currentTimeMillis() % 10_000_000_000L;
        for (int i = 0; i < count; i++) {
            long n = base + i;
            String orderNo = "ERP-%010d".formatted(n);
            String vin = "KMHPSH%011d".formatted(n);
            String xml = """
                    <?xml version="1.0" encoding="UTF-8"?>
                    <WorkOrder>
                      <ErpOrderNo>%s</ErpOrderNo>
                      <Vin>%s</Vin>
                      <Model>%s</Model>
                      <PlanDate>%s</PlanDate>
                    </WorkOrder>
                    """.formatted(orderNo, vin, MODELS[(int) (n % MODELS.length)], LocalDate.now());
            ResponseEntity<String> res = restClient.post()
                    .uri(props.inboundUrl())
                    .contentType(MediaType.APPLICATION_XML)
                    .header(WorkOrderInboundController.API_KEY_HEADER, props.inboundApiKey())
                    .body(xml)
                    .retrieve()
                    .onStatus(s -> true, (req, resp) -> { })
                    .toEntity(String.class);
            log.info("[MOCK ERP] 작업지시 push wo={} vin={} → {}", orderNo, vin, res.getStatusCode().value());
            results.add(Map.of("erpOrderNo", orderNo, "vin", vin, "status", res.getStatusCode().value()));
        }
        return results;
    }
}
