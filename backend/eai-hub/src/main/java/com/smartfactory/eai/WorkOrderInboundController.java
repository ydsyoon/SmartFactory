package com.smartfactory.eai;

import java.util.Map;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RestController;

/** ERP → EAI 인바운드 수신 엔드포인트 (202 접수 / 400 전문 오류 / 401 인증 실패 / 503 일시 오류). */
@RestController
public class WorkOrderInboundController {

    public static final String API_KEY_HEADER = "X-API-KEY";

    private final WorkOrderInboundHandler handler;

    public WorkOrderInboundController(WorkOrderInboundHandler handler) {
        this.handler = handler;
    }

    @PostMapping(path = "/eai/inbound/work-orders",
            consumes = {MediaType.APPLICATION_XML_VALUE, MediaType.TEXT_XML_VALUE})
    public ResponseEntity<Map<String, Object>> receive(
            @RequestHeader(name = API_KEY_HEADER, required = false) String apiKey,
            @RequestBody(required = false) String xml) {
        WorkOrderInboundHandler.Result r = handler.receive(apiKey, xml);
        HttpStatus status = switch (r.outcome()) {
            case ACCEPTED -> HttpStatus.ACCEPTED;
            case UNAUTHORIZED -> HttpStatus.UNAUTHORIZED;
            case INVALID -> HttpStatus.BAD_REQUEST;
            case PUBLISH_FAILED -> HttpStatus.SERVICE_UNAVAILABLE;
        };
        Map<String, Object> body = r.ifId() == null
                ? Map.of("result", r.outcome().name())
                : r.error() == null
                ? Map.of("result", r.outcome().name(), "ifId", r.ifId())
                : Map.of("result", r.outcome().name(), "ifId", r.ifId(), "error", r.error());
        return ResponseEntity.status(status).body(body);
    }
}
