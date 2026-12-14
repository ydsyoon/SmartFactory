package com.smartfactory.core.service;

import com.smartfactory.common.message.PlcCommandEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.mes.MesService;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.stereotype.Service;

/**
 * 상위 → PLC 쓰기 명령 발행 (plc-connector 가 Modbus Holding Register 에 기록).
 * 검사 설비 NG 경광등(40010)을 미결 결함 유무와 동기화한다. 경광등은 보조 표시라
 * 발행 실패가 업무 처리(판정/수리)를 실패시키지 않도록 예외를 삼킨다.
 */
@Service
public class PlcCommandPublisher {

    private static final Logger log = LoggerFactory.getLogger(PlcCommandPublisher.class);

    public static final String INSPECTION_EQUIP = "EQ-INSP-01";
    public static final int NG_LAMP_REGISTER = 40010;

    private final MesService mesService;
    private final RabbitTemplate rabbitTemplate;

    public PlcCommandPublisher(MesService mesService, RabbitTemplate rabbitTemplate) {
        this.mesService = mesService;
        this.rabbitTemplate = rabbitTemplate;
    }

    public void syncInspectionLamp(String reason) {
        try {
            long open = mesService.openDefectCount();
            int value = open > 0 ? 1 : 0;
            rabbitTemplate.convertAndSend(Queues.EXCHANGE, Queues.PLC_COMMAND,
                    new PlcCommandEvent(INSPECTION_EQUIP, NG_LAMP_REGISTER, value, reason));
            log.info("NG 경광등 동기화 {}={} (미결 결함 {}건, {})", INSPECTION_EQUIP, value, open, reason);
        } catch (RuntimeException e) {
            log.warn("NG 경광등 명령 발행 실패({}): {}", reason, e.getMessage());
        }
    }
}
