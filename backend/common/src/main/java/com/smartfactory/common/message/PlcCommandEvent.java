package com.smartfactory.common.message;

/**
 * PLC 레지스터 쓰기 명령 (core-api → MQ → plc-connector).
 *
 * @param register Modbus Holding Register 번호(4xxxx 표기, 예 40010)
 */
public record PlcCommandEvent(String equipId, int register, int value, String reason) {
}
