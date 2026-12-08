package com.smartfactory.plc;

import java.util.List;
import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param pollIntervalMs 폴링 주기
 * @param timeoutMs      읽기 타임아웃
 * @param equipments     수집 대상 설비 목록
 */
@ConfigurationProperties("app.plc")
public record PlcProperties(long pollIntervalMs, long timeoutMs, List<Equipment> equipments) {

    public record Equipment(String equipId, String host, int port, int unitId) {
        public String connectionString() {
            return "modbus-tcp://" + host + ":" + port + "?default-unit-identifier=" + unitId;
        }
    }
}
