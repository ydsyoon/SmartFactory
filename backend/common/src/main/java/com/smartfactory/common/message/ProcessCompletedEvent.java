package com.smartfactory.common.message;

import java.time.Instant;

/**
 * 공정 완료(Out) 이벤트. core-api 가 Outbox 를 통해 발행하고 eai-hub 가 ERP/MES 로 연계한다.
 *
 * @param result OK / NG
 */
public record ProcessCompletedEvent(
        String eventId,
        String woNo,
        String vin,
        String model,
        String processCode,
        Instant inTime,
        Instant outTime,
        String result) {
}
