package com.smartfactory.plc;

import com.smartfactory.common.message.PlcCommandEvent;
import com.smartfactory.common.message.Queues;
import io.micrometer.core.instrument.MeterRegistry;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.rabbit.annotation.RabbitListener;
import org.springframework.stereotype.Component;

/**
 * MES → PLC 제어 명령(예: 검사 NG 경광등 40010) 수신 후 Modbus 레지스터 쓰기.
 * 램프는 다음 명령에서 미결 불량 수 기준으로 다시 동기화되므로, 실패는 재큐잉하지 않고 로그·메트릭만 남긴다.
 */
@Component
public class PlcCommandListener {

    private static final Logger log = LoggerFactory.getLogger(PlcCommandListener.class);

    private final PlcProperties props;
    private final PlcWriter writer;
    private final MeterRegistry meterRegistry;

    public PlcCommandListener(PlcProperties props, PlcWriter writer, MeterRegistry meterRegistry) {
        this.props = props;
        this.writer = writer;
        this.meterRegistry = meterRegistry;
    }

    @RabbitListener(queues = Queues.PLC_COMMAND_QUEUE)
    public void onCommand(PlcCommandEvent cmd) {
        PlcProperties.Equipment eq = props.equipments().stream()
                .filter(e -> e.equipId().equals(cmd.equipId()))
                .findFirst()
                .orElse(null);
        if (eq == null) {
            log.warn("PLC 명령 대상 설비 없음: {}", cmd.equipId());
            meterRegistry.counter("sf.plc.write", "result", "unknown_equip").increment();
            return;
        }
        try {
            writer.writeRegister(eq, cmd.register(), cmd.value());
            meterRegistry.counter("sf.plc.write", "result", "success").increment();
            log.info("PLC 쓰기 {} {}={} ({})", eq.equipId(), cmd.register(), cmd.value(), cmd.reason());
        } catch (Exception e) {
            meterRegistry.counter("sf.plc.write", "result", "fail").increment();
            log.warn("PLC 쓰기 실패 {} {}={}: {}", eq.equipId(), cmd.register(), cmd.value(), e.getMessage());
        }
    }
}
