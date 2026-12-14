package com.smartfactory.core.messaging;

import com.smartfactory.common.message.Queues;
import org.springframework.amqp.core.Binding;
import org.springframework.amqp.core.BindingBuilder;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.DirectExchange;
import org.springframework.amqp.core.Queue;
import org.springframework.amqp.core.QueueBuilder;
import org.springframework.amqp.core.TopicExchange;
import org.springframework.amqp.support.converter.JacksonJsonMessageConverter;
import org.springframework.amqp.support.converter.MessageConverter;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/** sf.events 토픽 Exchange 와 core-api/eai-hub 큐 토폴로지 선언 (재선언 시 동일 인자 유지 필요). */
@Configuration
public class AmqpConfig {

    @Bean
    public MessageConverter jsonMessageConverter() {
        return new JacksonJsonMessageConverter();
    }

    @Bean
    public Declarables topology() {
        TopicExchange events = new TopicExchange(Queues.EXCHANGE, true, false);
        DirectExchange dlx = new DirectExchange(Queues.DLX, true, false);
        Queue tagRead = QueueBuilder.durable(Queues.CORE_TAG_READ).build();
        Queue equipment = QueueBuilder.durable(Queues.CORE_EQUIPMENT_STATUS).build();
        Queue judge = QueueBuilder.durable(Queues.CORE_TERMINAL_JUDGE).build();
        Queue tagStatus = QueueBuilder.durable(Queues.CORE_TAG_STATUS).build();
        Queue workOrder = QueueBuilder.durable(Queues.CORE_WORK_ORDER).build();
        Queue plcCommand = QueueBuilder.durable(Queues.PLC_COMMAND_QUEUE).build();
        Queue eai = QueueBuilder.durable(Queues.EAI_PROCESS_COMPLETED)
                .deadLetterExchange(Queues.DLX)
                .deadLetterRoutingKey(Queues.EAI_PROCESS_COMPLETED_DLQ)
                .build();
        Queue eaiDlq = QueueBuilder.durable(Queues.EAI_PROCESS_COMPLETED_DLQ).build();
        Binding b1 = BindingBuilder.bind(tagRead).to(events).with(Queues.TAG_READ);
        Binding b2 = BindingBuilder.bind(equipment).to(events).with(Queues.EQUIPMENT_STATUS);
        Binding b3 = BindingBuilder.bind(eai).to(events).with(Queues.PROCESS_COMPLETED);
        Binding b4 = BindingBuilder.bind(eaiDlq).to(dlx).with(Queues.EAI_PROCESS_COMPLETED_DLQ);
        Binding b5 = BindingBuilder.bind(judge).to(events).with(Queues.TERMINAL_JUDGE);
        Binding b6 = BindingBuilder.bind(tagStatus).to(events).with(Queues.TAG_STATUS);
        Binding b7 = BindingBuilder.bind(workOrder).to(events).with(Queues.WORK_ORDER_RECEIVED);
        Binding b8 = BindingBuilder.bind(plcCommand).to(events).with(Queues.PLC_COMMAND);
        return new Declarables(events, dlx, tagRead, equipment, judge, tagStatus, workOrder, plcCommand, eai, eaiDlq,
                b1, b2, b3, b4, b5, b6, b7, b8);
    }
}
