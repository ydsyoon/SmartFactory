package com.smartfactory.core.service;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.mes.Equipment;
import com.smartfactory.mes.MesService;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.stereotype.Service;

/** PLC 설비 상태 이벤트 처리: 상태 이력(MES) → 알람 등록(ops) → 실시간 푸시. */
@Service
public class EquipmentService {

    public record EquipmentMessage(String equipId, String status, long counter, java.time.Instant collectedAt) {
    }

    private final MesService mesService;
    private final AlarmMapper alarmMapper;
    private final SimpMessagingTemplate messaging;

    public EquipmentService(MesService mesService, AlarmMapper alarmMapper, SimpMessagingTemplate messaging) {
        this.mesService = mesService;
        this.alarmMapper = alarmMapper;
        this.messaging = messaging;
    }

    public void handle(EquipmentStatusEvent e) {
        boolean becameAlarm = mesService.recordEquipmentStatus(e.equipId(), e.state(), e.counter(), e.collectedAt());
        if (becameAlarm) {
            AlarmMapper.NewAlarm alarm = new AlarmMapper.NewAlarm("CRITICAL", e.equipId(), "설비 알람 발생 (PLC state=2)");
            alarmMapper.insert(alarm);
            messaging.convertAndSend("/topic/alarms", alarm);
        }
        messaging.convertAndSend("/topic/equipments",
                new EquipmentMessage(e.equipId(), Equipment.statusOf(e.state()), e.counter(), e.collectedAt()));
    }
}
