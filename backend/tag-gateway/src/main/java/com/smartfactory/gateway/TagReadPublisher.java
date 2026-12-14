package com.smartfactory.gateway;

import com.smartfactory.common.message.InspectionJudgedEvent;
import com.smartfactory.common.message.Queues;
import com.smartfactory.common.message.TagReadEvent;
import com.smartfactory.common.message.TagStatusEvent;
import org.springframework.amqp.rabbit.core.RabbitTemplate;
import org.springframework.stereotype.Component;

@Component
public class TagReadPublisher {

    private final RabbitTemplate rabbitTemplate;

    public TagReadPublisher(RabbitTemplate rabbitTemplate) {
        this.rabbitTemplate = rabbitTemplate;
    }

    public void publish(TagReadEvent event) {
        rabbitTemplate.convertAndSend(Queues.EXCHANGE, Queues.TAG_READ, event);
    }

    public void publishJudgement(InspectionJudgedEvent event) {
        rabbitTemplate.convertAndSend(Queues.EXCHANGE, Queues.TERMINAL_JUDGE, event);
    }

    public void publishStatus(TagStatusEvent event) {
        rabbitTemplate.convertAndSend(Queues.EXCHANGE, Queues.TAG_STATUS, event);
    }
}
