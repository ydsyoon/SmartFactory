package com.smartfactory.core.service;

import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.core.ops.AlarmMapper;
import com.smartfactory.mes.MesService;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import java.time.Instant;
import java.util.NoSuchElementException;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import org.springframework.stereotype.Service;

/**
 * 검사 판정 처리 (작업자 단말 JD 프레임 / REST 공통).
 * 단말 판정이 업무 규칙에 맞지 않으면(검사 구역에 없음, 판정 충돌) 재시도해도 같은 결과이므로
 * 메시지는 소비하고 WARN 알람으로 작업자/관리자에게 알린다.
 */
@Service
public class InspectionJudgeService {

    private static final Logger log = LoggerFactory.getLogger(InspectionJudgeService.class);

    public record JudgeMessage(String vin, String result, String defectCode, String terminalId, Instant judgedAt) {
    }

    private final MesService mesService;
    private final AlarmMapper alarmMapper;
    private final SimpMessagingTemplate messaging;
    private final MeterRegistry registry;
    private final PlcCommandPublisher plcCommands;

    public InspectionJudgeService(MesService mesService, AlarmMapper alarmMapper, SimpMessagingTemplate messaging,
                                  MeterRegistry registry, PlcCommandPublisher plcCommands) {
        this.mesService = mesService;
        this.alarmMapper = alarmMapper;
        this.messaging = messaging;
        this.registry = registry;
        this.plcCommands = plcCommands;
    }

    /** 단말 메시지 처리: 업무 오류는 알람으로 전환하고 예외를 던지지 않는다. */
    public void handle(InspectionJudgedEvent e) {
        try {
            judge(e.vin(), e.result(), e.defectCode(), e.terminalId(), e.judgedAt());
        } catch (IllegalArgumentException | IllegalStateException | NoSuchElementException ex) {
            log.warn("단말 판정 거부 terminal={} vin={} result={}: {}", e.terminalId(), e.vin(), e.result(), ex.getMessage());
            Counter.builder("sf.mes.inspections").tag("result", "REJECTED").register(registry).increment();
            AlarmMapper.NewAlarm alarm = new AlarmMapper.NewAlarm("WARN", e.terminalId(),
                    "검사 판정 거부 (" + e.vin() + " " + e.result() + "): " + ex.getMessage());
            alarmMapper.insert(alarm);
            messaging.convertAndSend("/topic/alarms", alarm);
        }
    }

    /** REST/단말 공통 판정. 업무 오류는 예외로 던진다(REST 는 400/404/409 로 변환). */
    public MesService.JudgeOutcome judge(String vin, String result, String defectCode, String terminalId, Instant at) {
        MesService.JudgeOutcome outcome = mesService.judge(vin, result, defectCode, terminalId, at);
        if (!outcome.duplicate()) {
            Counter.builder("sf.mes.inspections").description("검사 판정 수").tag("result", result)
                    .register(registry).increment();
            messaging.convertAndSend("/topic/inspections", new JudgeMessage(vin, result, defectCode, terminalId, at));
            log.info("검사 판정 vin={} result={} defect={} terminal={}", vin, result, defectCode, terminalId);
            if (MesService.RESULT_NG.equals(result)) {
                plcCommands.syncInspectionLamp("NG " + vin);
            }
        }
        return outcome;
    }
}
