package com.smartfactory.plc;

@FunctionalInterface
public interface PlcReader {

    PlcSnapshot read(PlcProperties.Equipment equipment) throws Exception;
}
