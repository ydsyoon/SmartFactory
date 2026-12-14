package com.smartfactory.common.message;

import java.time.Instant;
import java.time.LocalDate;

/** ERP → EAI 인바운드로 수신한 생산 작업지시 (eai-hub → MQ → core-api). */
public record WorkOrderReceivedEvent(
        String ifId,
        String erpOrderNo,
        String vin,
        String model,
        LocalDate planDate,
        Instant receivedAt) {
}
