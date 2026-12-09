package com.smartfactory.eai;

import com.smartfactory.common.message.ProcessCompletedEvent;
import com.smartfactory.common.message.Queues;
import io.micrometer.core.instrument.MeterRegistry;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import java.util.concurrent.atomic.AtomicInteger;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.AmqpRejectAndDontRequeueException;
import org.springframework.messaging.Message;
import org.springframework.stereotype.Component;
import org.springframework.web.util.HtmlUtils;
import tools.jackson.databind.json.JsonMapper;

/** 공정 완료 이벤트 변환/송신 처리 (Spring Integration 흐름에서 호출). */
@Component
public class ProcessCompletedHandler {

    public static final String ERP = "ERP";
    public static final String MES_FILE = "MES_FILE";

    private static final Logger log = LoggerFactory.getLogger(ProcessCompletedHandler.class);

    /** 변환 결과: 원본 JSON 과 이벤트 */
    public record Envelope(ProcessCompletedEvent event, String rawJson, Object resendOf) {
    }

    private final JsonMapper json;
    private final ErpClient erpClient;
    private final IfMessageLogRepository logs;
    private final EaiProperties props;
    private final MeterRegistry meterRegistry;

    public ProcessCompletedHandler(JsonMapper json, ErpClient erpClient, IfMessageLogRepository logs,
                                   EaiProperties props, MeterRegistry meterRegistry) {
        this.json = json;
        this.erpClient = erpClient;
        this.logs = logs;
        this.props = props;
        this.meterRegistry = meterRegistry;
    }

    /** Transformer: JSON 문자열 → Envelope. 형식 오류는 재시도 의미가 없으므로 바로 DLQ 로 보낸다. */
    public Envelope parse(Message<String> message) {
        try {
            ProcessCompletedEvent event = json.readValue(message.getPayload(), ProcessCompletedEvent.class);
            return new Envelope(event, message.getPayload(), message.getHeaders().get(Queues.HEADER_RESEND_OF));
        } catch (RuntimeException e) {
            throw new AmqpRejectAndDontRequeueException("공정 완료 전문 파싱 실패: " + e.getMessage(), e);
        }
    }

    /** ERP 실적은 대상 공정의 OK(합격) 완료만 보낸다. NG 는 수리 후 재검사 OK 시 송신되고, XML 아카이브는 전부 남긴다. */
    public boolean isErpTarget(Envelope env) {
        return props.erpProcessCodes().contains(env.event().processCode()) && "OK".equals(env.event().result());
    }

    /** MES 아카이브: XML 파일 출력 (같은 이벤트는 같은 파일명으로 덮어써 멱등). */
    public void writeXml(Envelope env) {
        ProcessCompletedEvent e = env.event();
        String xml = """
                <?xml version="1.0" encoding="UTF-8"?>
                <ProcessResult eventId="%s">
                  <WoNo>%s</WoNo>
                  <Vin>%s</Vin>
                  <Model>%s</Model>
                  <ProcessCode>%s</ProcessCode>
                  <InTime>%s</InTime>
                  <OutTime>%s</OutTime>
                  <Result>%s</Result>
                </ProcessResult>
                """.formatted(x(e.eventId()), x(e.woNo()), x(e.vin()), x(e.model()), x(e.processCode()),
                e.inTime(), e.outTime(), x(e.result()));
        try {
            Path dir = Path.of(props.outboundDir());
            Files.createDirectories(dir);
            Path tmp = dir.resolve(e.eventId() + ".xml.tmp");
            Files.writeString(tmp, xml, StandardCharsets.UTF_8);
            Files.move(tmp, dir.resolve(e.eventId() + ".xml"), StandardCopyOption.REPLACE_EXISTING,
                    StandardCopyOption.ATOMIC_MOVE);
            logs.log(MES_FILE, e.eventId(), xml, IfMessageLogRepository.SUCCESS, 0, null);
        } catch (IOException ex) {
            logs.log(MES_FILE, e.eventId(), xml, IfMessageLogRepository.FAIL, 0, ex.getMessage());
            throw new AmqpRejectAndDontRequeueException("XML 파일 출력 실패", ex);
        }
    }

    /** ERP 송신. 이미 성공한 이벤트는 건너뛴다(At-least-once 중복 방지). */
    public void sendErp(Envelope env) {
        ProcessCompletedEvent e = env.event();
        if (logs.alreadySucceeded(e.eventId(), ERP)) {
            log.info("이미 ERP 송신 완료된 이벤트 건너뜀: {}", e.eventId());
            return;
        }
        AtomicInteger attempts = new AtomicInteger();
        try {
            erpClient.send(e, attempts);
            logs.log(ERP, e.eventId(), env.rawJson(), IfMessageLogRepository.SUCCESS, attempts.get() - 1, null);
            meterRegistry.counter("sf.eai.erp", "result", "success").increment();
            log.info("ERP 송신 성공 vin={} process={} attempts={} resendOf={}", e.vin(), e.processCode(),
                    attempts.get(), env.resendOf());
        } catch (RuntimeException ex) {
            logs.log(ERP, e.eventId(), env.rawJson(), IfMessageLogRepository.FAIL, Math.max(0, attempts.get() - 1),
                    ex.getMessage());
            meterRegistry.counter("sf.eai.erp", "result", "fail").increment();
            log.error("ERP 송신 실패 → DLQ vin={} process={} attempts={}: {}", e.vin(), e.processCode(),
                    attempts.get(), ex.getMessage());
            throw new AmqpRejectAndDontRequeueException("ERP 송신 실패", ex);
        }
    }

    private static String x(String v) {
        return v == null ? "" : HtmlUtils.htmlEscape(v);
    }
}
