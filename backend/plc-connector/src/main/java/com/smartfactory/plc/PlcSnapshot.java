package com.smartfactory.plc;

/** PLC 레지스터 판독값. state: 0=정지, 1=가동, 2=알람 / counter: 40002(상위)·40003(하위) 32bit */
public record PlcSnapshot(int state, long counter) {

    public static final String ADDRESS = "holding-register:1[3]";

    public static PlcSnapshot of(int state, int counterHigh, int counterLow) {
        return new PlcSnapshot(state, ((long) (counterHigh & 0xFFFF) << 16) | (counterLow & 0xFFFF));
    }
}
