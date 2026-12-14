package com.smartfactory.eai;

import com.smartfactory.common.message.Queues;
import org.springframework.amqp.core.Declarables;
import org.springframework.amqp.core.BindingBuilder;
import org.springframework.amqp.core.DirectExchange;
import org.springframework.amqp.core.Queue;
import org.springframework.amqp.core.QueueBuilder;
import org.springframework.amqp.core.TopicExchange;
import org.springframework.amqp.rabbit.connection.ConnectionFactory;
import org.springframework.amqp.support.converter.JacksonJsonMessageConverter;
import org.springframework.amqp.support.converter.MessageConverter;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.integration.amqp.dsl.Amqp;
import org.springframework.integration.dsl.IntegrationFlow;
import org.springframework.integration.dsl.Transformers;

/**
 * 공정 완료 EAI 흐름.
 * <pre>
 * MQ(sf.eai.process-completed) → JSON 변환 → Recipient Router
 *    ├─ 전체 공정   → XML 파일 (MES 아카이브, SFTP Mock)
 *    └─ 최종 공정   → ERP HTTP (재시도 후 실패 시 DLQ, if_message_log 기록)
 * </pre>
 */
@Configuration
public class EaiFlowConfig {

    /** core-api 와 동일한 인자로 선언 (먼저 기동된 쪽이 생성) */
    @Bean
    public Declarables eaiTopology() {
        TopicExchange events = new TopicExchange(Queues.EXCHANGE, true, false);
        DirectExchange dlx = new DirectExchange(Queues.DLX, true, false);
        Queue queue = QueueBuilder.durable(Queues.EAI_PROCESS_COMPLETED)
                .deadLetterExchange(Queues.DLX)
                .deadLetterRoutingKey(Queues.EAI_PROCESS_COMPLETED_DLQ)
                .build();
        Queue dlq = QueueBuilder.durable(Queues.EAI_PROCESS_COMPLETED_DLQ).build();
        Queue workOrder = QueueBuilder.durable(Queues.CORE_WORK_ORDER).build();
        return new Declarables(events, dlx, queue, dlq, workOrder,
                BindingBuilder.bind(queue).to(events).with(Queues.PROCESS_COMPLETED),
                BindingBuilder.bind(dlq).to(dlx).with(Queues.EAI_PROCESS_COMPLETED_DLQ),
                BindingBuilder.bind(workOrder).to(events).with(Queues.WORK_ORDER_RECEIVED));
    }

    /** 인바운드 작업지시 발행용 JSON 변환기 (RabbitTemplate 에 적용; Amqp.inboundAdapter 는 자체 변환기 사용) */
    @Bean
    public MessageConverter jsonMessageConverter() {
        return new JacksonJsonMessageConverter();
    }

    @Bean
    public IntegrationFlow processCompletedFlow(ConnectionFactory connectionFactory, ProcessCompletedHandler handler) {
        return IntegrationFlow
                .from(Amqp.inboundAdapter(connectionFactory, Queues.EAI_PROCESS_COMPLETED)
                        .configureContainer(c -> c.defaultRequeueRejected(false).concurrentConsumers(1)))
                .transform(Transformers.objectToString("UTF-8"))
                .transform(handler, "parse")
                .routeToRecipients(r -> r
                        .applySequence(false)
                        .recipientFlow(f -> f.handle(handler, "writeXml"))
                        .recipientFlow(handler::isErpTarget, f -> f.handle(handler, "sendErp")))
                .get();
    }
}
