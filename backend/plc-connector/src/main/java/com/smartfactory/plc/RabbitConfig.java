package com.smartfactory.plc;

import com.smartfactory.common.message.Queues;
import org.springframework.amqp.core.BindingBuilder;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.Queue;
import org.springframework.amqp.core.QueueBuilder;
import org.springframework.amqp.core.TopicExchange;
import org.springframework.amqp.support.converter.JacksonJsonMessageConverter;
import org.springframework.amqp.support.converter.MessageConverter;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

@Configuration
public class RabbitConfig {

    @Bean
    public TopicExchange eventsExchange() {
        return new TopicExchange(Queues.EXCHANGE, true, false);
    }

    /** core-api 와 동일한 인자로 선언 (먼저 기동된 쪽이 생성) */
    @Bean
    public Declarables plcCommandTopology(TopicExchange eventsExchange) {
        Queue queue = QueueBuilder.durable(Queues.PLC_COMMAND_QUEUE).build();
        return new Declarables(queue, BindingBuilder.bind(queue).to(eventsExchange).with(Queues.PLC_COMMAND));
    }

    @Bean
    public MessageConverter jsonMessageConverter() {
        return new JacksonJsonMessageConverter();
    }
}
