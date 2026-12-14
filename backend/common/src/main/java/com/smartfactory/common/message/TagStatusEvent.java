package com.smartfactory.common.message;

import java.math.BigDecimal;
import java.time.Instant;

/** 태그 센서 상태(배터리 %, 온도 ℃) 이벤트 (Socket TS 전문 → MQ). */
public record TagStatusEvent(
        String readerId,
        String tagId,
        int battery,
        BigDecimal temperature,
        Instant measuredAt) {
}
