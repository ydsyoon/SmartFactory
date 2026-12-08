package com.smartfactory.common.message;

import java.math.BigDecimal;
import java.time.Instant;

/** 리더가 태그를 인식했을 때 발행되는 이벤트 (Socket 전문 → MQ). */
public record TagReadEvent(
        String readerId,
        String tagId,
        int rssi,
        BigDecimal x,
        BigDecimal y,
        Instant readAt) {
}
