package com.smartfactory.core.messaging;

import com.smartfactory.common.message.EquipmentStatusEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.core.service.EquipmentService;
import com.smartfactory.core.tag.LocationService;
import org.springframework.amqp.rabbit.annotation.RabbitListener;
import org.springframework.stereotype.Component;

@Component
public class EventListeners {

    private final LocationService locationService;
    private final EquipmentService equipmentService;

    public EventListeners(LocationService locationService, EquipmentService equipmentService) {
        this.locationService = locationService;
        this.equipmentService = equipmentService;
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
}
