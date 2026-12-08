package com.smartfactory.common.message;

import java.time.Instant;

/** PLC 설비 상태 변경 이벤트. state: 0=정지, 1=가동, 2=알람 */
public record EquipmentStatusEvent(
        String equipId,
        int state,
        long counter,
        Instant collectedAt) {
}
