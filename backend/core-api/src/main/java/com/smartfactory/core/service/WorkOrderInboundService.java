package com.smartfactory.core.service;

import com.smartfactory.common.message.WorkOrderReceivedEvent;
import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.mes.MesService;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.stereotype.Service;

/**
 * ERP → EAI 인바운드 작업지시 반영. 같은 작업지시 재수신은 멱등 무시하고,
 * VIN 충돌 등 업무 오류는 재시도해도 같은 결과이므로 메시지를 소비하고 WARN 알람으로 알린다.
 */
@Service
public class WorkOrderInboundService {

    private static final Logger log = LoggerFactory.getLogger(WorkOrderInboundService.class);
    static final String SOURCE = "EAI-ERP";

    private final MesService mesService;
    private final AlarmMapper alarmMapper;
    private final SimpMessagingTemplate messaging;

    public WorkOrderInboundService(MesService mesService, AlarmMapper alarmMapper, SimpMessagingTemplate messaging) {
        this.mesService = mesService;
        this.alarmMapper = alarmMapper;
        this.messaging = messaging;
    }

    public void handle(WorkOrderReceivedEvent e) {
        try {
            boolean created = mesService.createWorkOrderIfAbsent(e.erpOrderNo(), e.vin(), e.model(), e.planDate());
            log.info("ERP 작업지시 {} wo={} vin={} (if_id={})", created ? "등록" : "중복 수신 무시",
                    e.erpOrderNo(), e.vin(), e.ifId());
        } catch (IllegalStateException | IllegalArgumentException ex) {
            log.warn("ERP 작업지시 반영 실패 wo={} vin={}: {}", e.erpOrderNo(), e.vin(), ex.getMessage());
            AlarmMapper.NewAlarm alarm = new AlarmMapper.NewAlarm("WARN", SOURCE,
                    "ERP 작업지시 반영 실패 (" + e.erpOrderNo() + "): " + ex.getMessage());
            alarmMapper.insert(alarm);
            messaging.convertAndSend("/topic/alarms", alarm);
        }
    }
}
