package com.smartfactory.common.message;

/** MQ Exchange / Queue 이름 상수. */
public final class Queues {

    public static final String EXCHANGE = "sf.events";
    public static final String TAG_READ = "sf.tag.read";
    public static final String EQUIPMENT_STATUS = "sf.equipment.status";
    public static final String PROCESS_COMPLETED = "sf.process.completed";

    private Queues() {
    }
}
