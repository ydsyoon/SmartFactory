package com.smartfactory.eai;

import com.smartfactory.common.message.ProcessCompletedEvent;
import java.util.concurrent.ThreadLocalRandom;
import java.util.concurrent.atomic.AtomicLong;
import java.util.concurrent.atomic.AtomicReference;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** Mock ERP: 실적 수신. fail-rate 로 장애를 흉내 내 재시도/DLQ/재전송을 시연한다. (로컬 개발용) */
@RestController
@RequestMapping("/mock/erp")
public class MockErpController {

    private static final Logger log = LoggerFactory.getLogger(MockErpController.class);

    private final AtomicReference<Double> failRate;
    private final AtomicLong received = new AtomicLong();

    public MockErpController(EaiProperties props) {
        this.failRate = new AtomicReference<>(props.mockErpFailRate());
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
}
