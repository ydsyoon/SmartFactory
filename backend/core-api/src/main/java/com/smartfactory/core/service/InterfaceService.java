package com.smartfactory.core.service;

import com.smartfactory.common.message.Queues;
import com.smartfactory.core.ops.IfMessageLogMapper;
import java.nio.charset.StandardCharsets;
import java.util.NoSuchElementException;
import org.springframework.amqp.core.MessageBuilder;
import org.springframework.amqp.core.MessageDeliveryMode;
import org.springframework.amqp.core.MessageProperties;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.stereotype.Service;

/** EAI 송신 실패 건 수동 재전송. 원본 payload 를 재발행하고 원본 이력은 RESENT 로 바꾼다. */
@Service
public class InterfaceService {

    private final IfMessageLogMapper mapper;
    private final RabbitTemplate rabbitTemplate;

    public InterfaceService(IfMessageLogMapper mapper, RabbitTemplate rabbitTemplate) {
        this.mapper = mapper;
        this.rabbitTemplate = rabbitTemplate;
    }

    public void resend(long ifId) {
        IfMessageLogMapper.IfMessageLog log = mapper.findById(ifId)
                .orElseThrow(() -> new NoSuchElementException("IF 이력 없음: " + ifId));
        if (!"FAIL".equals(log.status())) {
            throw new IllegalStateException("FAIL 상태만 재전송할 수 있습니다: " + log.status());
        }
        if (mapper.changeStatus(ifId, "FAIL", "RESENT") == 0) {
            throw new IllegalStateException("이미 재전송 처리된 이력: " + ifId);
        }
        rabbitTemplate.send(Queues.EXCHANGE, Queues.PROCESS_COMPLETED,
                MessageBuilder.withBody(log.payload().getBytes(StandardCharsets.UTF_8))
                        .setContentType(MessageProperties.CONTENT_TYPE_JSON)
                        .setContentEncoding("UTF-8")
                        .setDeliveryMode(MessageDeliveryMode.PERSISTENT)
                        .setHeader("__TypeId__", "com.smartfactory.common.message.ProcessCompletedEvent")
                        .setHeader(Queues.HEADER_RESEND_OF, ifId)
                        .build());
    }
}
