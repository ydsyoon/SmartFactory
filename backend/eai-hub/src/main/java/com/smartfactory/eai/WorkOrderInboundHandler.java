package com.smartfactory.eai;

import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.WorkOrderReceivedEvent;
import com.smartfactory.common.security.Secrets;
import io.micrometer.core.instrument.MeterRegistry;
import java.io.ByteArrayInputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.Instant;
import java.time.LocalDate;
import java.util.UUID;
import java.util.regex.Pattern;
import javax.xml.XMLConstants;
import javax.xml.parsers.DocumentBuilderFactory;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.core.AmqpTemplate;
import org.springframework.stereotype.Component;
import org.w3c.dom.Element;
import org.w3c.dom.NodeList;

/**
 * ERP → EAI 인바운드 작업지시 수신.
 * <pre>
 * POST /eai/inbound/work-orders (XML, X-API-KEY)
 *   → 인증 → XML 파싱(XXE 차단)·검증 → if_message_log(IN) → MQ(sf.eai.work-order.received) → core-api(MES 등록)
 * </pre>
 */
@Component
public class WorkOrderInboundHandler {

    public static final String ERP = "ERP";

    private static final Logger log = LoggerFactory.getLogger(WorkOrderInboundHandler.class);
    private static final Pattern VIN = Pattern.compile("[A-HJ-NPR-Z0-9]{17}");
    private static final Pattern ORDER_NO = Pattern.compile("[A-Za-z0-9-]{1,20}");

    public enum Outcome { ACCEPTED, UNAUTHORIZED, INVALID, PUBLISH_FAILED }

    public record Result(Outcome outcome, String ifId, String error) {
    }

    private final AmqpTemplate amqp;
    private final IfMessageLogRepository logs;
    private final EaiProperties props;
    private final MeterRegistry meterRegistry;

    public WorkOrderInboundHandler(AmqpTemplate amqp, IfMessageLogRepository logs, EaiProperties props,
                                   MeterRegistry meterRegistry) {
        this.amqp = amqp;
        this.logs = logs;
        this.props = props;
        this.meterRegistry = meterRegistry;
        Secrets.require("app.eai.inbound-api-key(EAI_INBOUND_KEY)", props.inboundApiKey(), 16);
    }

    public Result receive(String apiKey, String xml) {
        if (!authorized(apiKey)) {
            count("unauthorized");
            return new Result(Outcome.UNAUTHORIZED, null, "인증 실패");
        }
        String ifId = UUID.randomUUID().toString();
        String payload = xml == null ? "" : xml;
        WorkOrderReceivedEvent event;
        try {
            event = parse(ifId, payload);
        } catch (IllegalArgumentException e) {
            logs.logInbound(ERP, ifId, payload, IfMessageLogRepository.FAIL, e.getMessage());
            count("invalid");
            log.warn("ERP 작업지시 전문 오류 if_id={}: {}", ifId, e.getMessage());
            return new Result(Outcome.INVALID, ifId, e.getMessage());
        }
        try {
            amqp.convertAndSend(Queues.EXCHANGE, Queues.WORK_ORDER_RECEIVED, event);
        } catch (RuntimeException e) {
            logs.logInbound(ERP, ifId, payload, IfMessageLogRepository.FAIL, "MQ 발행 실패: " + e.getMessage());
            count("publish_error");
            log.error("ERP 작업지시 MQ 발행 실패 if_id={}: {}", ifId, e.getMessage());
            return new Result(Outcome.PUBLISH_FAILED, ifId, "일시적 오류");
        }
        logs.logInbound(ERP, ifId, payload, IfMessageLogRepository.SUCCESS, null);
        count("accepted");
        log.info("ERP 작업지시 수신 if_id={} wo={} vin={}", ifId, event.erpOrderNo(), event.vin());
        return new Result(Outcome.ACCEPTED, ifId, null);
    }

    private boolean authorized(String apiKey) {
        String expected = props.inboundApiKey();
        if (apiKey == null || expected == null || expected.isBlank()) {
            return false;
        }
        return MessageDigest.isEqual(expected.getBytes(StandardCharsets.UTF_8), apiKey.getBytes(StandardCharsets.UTF_8));
    }

    /** {@code <WorkOrder><ErpOrderNo/><Vin/><Model/><PlanDate/></WorkOrder>} */
    static WorkOrderReceivedEvent parse(String ifId, String xml) {
        Element root;
        try {
            DocumentBuilderFactory f = DocumentBuilderFactory.newInstance();
            f.setFeature("http://apache.org/xml/features/disallow-doctype-decl", true);
            f.setFeature(XMLConstants.FEATURE_SECURE_PROCESSING, true);
            f.setAttribute(XMLConstants.ACCESS_EXTERNAL_DTD, "");
            f.setAttribute(XMLConstants.ACCESS_EXTERNAL_SCHEMA, "");
            f.setXIncludeAware(false);
            f.setExpandEntityReferences(false);
            root = f.newDocumentBuilder()
                    .parse(new ByteArrayInputStream(xml.getBytes(StandardCharsets.UTF_8)))
                    .getDocumentElement();
        } catch (Exception e) {
            throw new IllegalArgumentException("XML 파싱 실패: " + e.getMessage());
        }
        if (!"WorkOrder".equals(root.getTagName())) {
            throw new IllegalArgumentException("루트 요소는 WorkOrder 여야 함");
        }
        String orderNo = text(root, "ErpOrderNo");
        String vin = text(root, "Vin");
        String model = text(root, "Model");
        String planDate = text(root, "PlanDate");
        if (!ORDER_NO.matcher(orderNo).matches()) {
            throw new IllegalArgumentException("ErpOrderNo 형식 오류(영숫자/-, 20자 이하)");
        }
        if (!VIN.matcher(vin).matches()) {
            throw new IllegalArgumentException("Vin 형식 오류(17자, I/O/Q 제외)");
        }
        if (model.isEmpty() || model.length() > 30) {
            throw new IllegalArgumentException("Model 길이 오류(1~30자)");
        }
        LocalDate date;
        try {
            date = LocalDate.parse(planDate);
        } catch (RuntimeException e) {
            throw new IllegalArgumentException("PlanDate 형식 오류(yyyy-MM-dd)");
        }
        return new WorkOrderReceivedEvent(ifId, orderNo, vin, model, date, Instant.now());
    }

    private static String text(Element root, String name) {
        NodeList nodes = root.getElementsByTagName(name);
        if (nodes.getLength() != 1) {
            throw new IllegalArgumentException(name + " 요소가 1개여야 함");
        }
        return nodes.item(0).getTextContent().trim();
    }

    private void count(String result) {
        meterRegistry.counter("sf.eai.inbound", "result", result).increment();
    }
}
