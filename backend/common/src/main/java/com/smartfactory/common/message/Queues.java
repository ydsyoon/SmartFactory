package com.smartfactory.common.message;

/** MQ Exchange / Routing Key / Queue 이름 상수. */
public final class Queues {

    public static final String EXCHANGE = "sf.events";
    public static final String DLX = "sf.events.dlx";

    /** 라우팅 키 */
    public static final String TAG_READ = "sf.tag.read";
    public static final String EQUIPMENT_STATUS = "sf.equipment.status";
    public static final String PROCESS_COMPLETED = "sf.process.completed";
    public static final String TERMINAL_JUDGE = "sf.terminal.judge";
    public static final String TAG_STATUS = "sf.tag.status";
    public static final String WORK_ORDER_RECEIVED = "sf.eai.work-order.received";
    public static final String PLC_COMMAND = "sf.plc.command";

    /** 소비자별 큐 */
    public static final String CORE_TAG_READ = "sf.core.tag-read";
    public static final String CORE_EQUIPMENT_STATUS = "sf.core.equipment-status";
    public static final String CORE_TERMINAL_JUDGE = "sf.core.terminal-judge";
    public static final String CORE_TAG_STATUS = "sf.core.tag-status";
    public static final String CORE_WORK_ORDER = "sf.core.work-order";
    public static final String PLC_COMMAND_QUEUE = "sf.plc.command";
    public static final String EAI_PROCESS_COMPLETED = "sf.eai.process-completed";
    public static final String EAI_PROCESS_COMPLETED_DLQ = "sf.eai.process-completed.dlq";

    /** 재전송 메시지 헤더 (원본 if_message_log.if_id) */
    public static final String HEADER_RESEND_OF = "x-resend-of";

    private Queues() {
    }
}
