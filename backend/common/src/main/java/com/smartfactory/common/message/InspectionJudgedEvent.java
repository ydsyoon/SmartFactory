package com.smartfactory.common.message;

import java.time.Instant;

/** 작업자 단말(PDA)에서 검사 판정을 입력했을 때 발행되는 이벤트 (Socket JD 전문 → MQ). */
public record InspectionJudgedEvent(
        String terminalId,
        String vin,
        String result,
        String defectCode,
        Instant judgedAt) {
}
