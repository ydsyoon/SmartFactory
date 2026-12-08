package com.smartfactory.core.messaging;

import com.smartfactory.common.message.Queues;
import com.smartfactory.core.ops.OutboxMapper;
import java.nio.charset.StandardCharsets;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.amqp.core.Message;
import org.springframework.amqp.core.MessageBuilder;
import org.springframework.amqp.core.MessageDeliveryMode;
import org.springframework.amqp.core.MessageProperties;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** Outbox 릴레이: 미발행 outbox_event 를 MQ 로 발행한다 (At-least-once, 소비자는 eventId 로 중복 판단). */
@Component
public class OutboxRelay {

    private static final Logger log = LoggerFactory.getLogger(OutboxRelay.class);

    private final OutboxMapper outboxMapper;
    private final RabbitTemplate rabbitTemplate;

    public OutboxRelay(OutboxMapper outboxMapper, RabbitTemplate rabbitTemplate) {
        this.outboxMapper = outboxMapper;
        this.rabbitTemplate = rabbitTemplate;
    }

    @Scheduled(fixedDelayString = "${app.outbox.relay-interval-ms:1000}")
    public void relay() {
        for (OutboxMapper.OutboxEvent event : outboxMapper.findUnpublished(100)) {
            Message message = MessageBuilder.withBody(event.payload().getBytes(StandardCharsets.UTF_8))
                    .setContentType(MessageProperties.CONTENT_TYPE_JSON)
                    .setContentEncoding("UTF-8")
                    .setMessageId(event.eventId())
                    .setDeliveryMode(MessageDeliveryMode.PERSISTENT)
                    .setHeader("__TypeId__", "com.smartfactory.common.message.ProcessCompletedEvent")
                    .build();
            try {
                rabbitTemplate.send(Queues.EXCHANGE, routingKey(event.aggregateType()), message);
            } catch (RuntimeException e) {
                log.warn("Outbox 발행 실패, 다음 주기에 재시도: {}", e.getMessage());
                return;
            }
            outboxMapper.markPublished(event.eventId());
        }
    }

    private static String routingKey(String aggregateType) {
        return switch (aggregateType) {
            case "PROCESS_COMPLETED" -> Queues.PROCESS_COMPLETED;
            default -> throw new IllegalArgumentException("알 수 없는 aggregate_type: " + aggregateType);
        };
    }
}
