package com.smartfactory.plc;

@FunctionalInterface
public interface PlcWriter {

    /**
     * @param register Modbus 홀딩 레지스터 번호 (40001~49999)
     */
    void writeRegister(PlcProperties.Equipment equipment, int register, int value) throws Exception;
}
