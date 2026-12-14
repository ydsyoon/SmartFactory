package com.smartfactory.core.messaging;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.common.message.TagStatusEvent;
import com.smartfactory.common.message.WorkOrderReceivedEvent;
import com.smartfactory.core.service.EquipmentService;
import com.smartfactory.core.service.InspectionJudgeService;
import com.smartfactory.core.service.WorkOrderInboundService;
import com.smartfactory.core.tag.LocationService;
import com.smartfactory.core.tag.TagStatusService;
import org.springframework.amqp.rabbit.annotation.RabbitListener;
import org.springframework.stereotype.Component;

@Component
public class EventListeners {

    private final LocationService locationService;
    private final EquipmentService equipmentService;
    private final InspectionJudgeService judgeService;
    private final TagStatusService tagStatusService;
    private final WorkOrderInboundService workOrderInboundService;

    public EventListeners(LocationService locationService, EquipmentService equipmentService,
                          InspectionJudgeService judgeService, TagStatusService tagStatusService,
                          WorkOrderInboundService workOrderInboundService) {
        this.locationService = locationService;
        this.equipmentService = equipmentService;
        this.judgeService = judgeService;
        this.tagStatusService = tagStatusService;
        this.workOrderInboundService = workOrderInboundService;
    }

    /** 차량 이동 순서 보장을 위해 단일 소비자로 처리한다. */
    @RabbitListener(queues = Queues.CORE_TAG_READ, concurrency = "1")
    public void onTagRead(TagReadEvent event) {
        locationService.handle(event);
    }

    @RabbitListener(queues = Queues.CORE_EQUIPMENT_STATUS, concurrency = "1")
    public void onEquipmentStatus(EquipmentStatusEvent event) {
        equipmentService.handle(event);
    }

    /** 작업자 단말(PDA) 검사 판정 */
    @RabbitListener(queues = Queues.CORE_TERMINAL_JUDGE, concurrency = "1")
    public void onJudge(InspectionJudgedEvent event) {
        judgeService.handle(event);
    }

    /** 태그 센서 상태(배터리/온도) */
    @RabbitListener(queues = Queues.CORE_TAG_STATUS, concurrency = "1")
    public void onTagStatus(TagStatusEvent event) {
        tagStatusService.handle(event);
    }

    /** ERP → EAI 인바운드 작업지시 */
    @RabbitListener(queues = Queues.CORE_WORK_ORDER, concurrency = "1")
    public void onWorkOrder(WorkOrderReceivedEvent event) {
        workOrderInboundService.handle(event);
    }
}
