package com.smartfactory.batch;

/** 점검 주기. inspection_result.period 와 알람 메시지 접두어로 쓰인다. */
public enum InspectionPeriod {
    DAILY("일일점검"),
    WEEKLY("주간점검");

    private final String label;

    InspectionPeriod(String label) {
        this.label = label;
    }

    public String label() {
        return label;
    }
}
