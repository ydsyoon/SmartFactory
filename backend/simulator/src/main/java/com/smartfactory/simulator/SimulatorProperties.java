package com.smartfactory.simulator;

import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param gatewayHost        tag-gateway 호스트
 * @param gatewayPort        tag-gateway TCP 포트
 * @param modbusSlavePort    PLC 시뮬레이터(Modbus TCP 슬레이브) 포트
 * @param readerCount        리더 수 (공정 구역 1개당 1대, 구역 폭 100m)
 * @param vehicleCount       투입 차량 수
 * @param readIntervalMs     태그 인식 주기
 * @param speed              차량 이동 속도 (m/s)
 * @param vehicleGap         차량 간격 (m)
 * @param heartbeatSeconds   리더 하트비트 주기
 * @param alarmProbability   PLC 상태 변경 시 알람으로 바뀔 확률
 * @param ngProbability      최초 검사 NG 판정 확률 (NG 차량은 수리 구역 경유 후 재검사)
 * @param terminalId         검사 작업자 단말(PDA) ID
 * @param judgeDelayTicks    검사 구역 진입 후 판정까지 대기 틱 수
 * @param repairTicks        수리 구역 체류 틱 수
 * @param bootstrap          core-api 로 작업지시/태그/매핑 자동 생성
 */
@ConfigurationProperties("app.simulator")
public record SimulatorProperties(String gatewayHost, int gatewayPort, int modbusSlavePort, int readerCount,
                                  int vehicleCount, long readIntervalMs, double speed, double vehicleGap,
                                  int heartbeatSeconds, double alarmProbability, double ngProbability,
                                  String terminalId, int judgeDelayTicks, int repairTicks, Bootstrap bootstrap) {

    public record Bootstrap(boolean enabled, String coreApiUrl, String username, String password) {
    }
}
