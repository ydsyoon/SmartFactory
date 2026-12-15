package com.smartfactory.core.twin;

import java.util.List;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.messaging.Message;
import org.springframework.messaging.MessageChannel;
import org.springframework.messaging.simp.SimpMessageHeaderAccessor;
import org.springframework.messaging.support.ChannelInterceptor;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

public class TwinIngestInterceptor implements ChannelInterceptor {

    private static final Logger log = LoggerFactory.getLogger(TwinIngestInterceptor.class);

    private final ObjectProvider<TwinHub> hub;
    private final JsonMapper json;

    public TwinIngestInterceptor(ObjectProvider<TwinHub> hub, JsonMapper json) {
        this.hub = hub;
        this.json = json;
    }

    @Override
    public void postSend(Message<?> message, MessageChannel channel, boolean sent) {
        String destination = SimpMessageHeaderAccessor.getDestination(message.getHeaders());
        if (!sent || destination == null || !destination.startsWith(TwinTopicMapper.TOPIC_PREFIX)
                || destination.startsWith(TwinTopicMapper.TWIN_PREFIX)) {
            return;
        }
        try {
            JsonNode body = switch (message.getPayload()) {
                case byte[] bytes -> json.readTree(bytes);
                case String text -> json.readTree(text);
                default -> json.valueToTree(message.getPayload());
            };
            List<TwinHub.Change> changes = TwinTopicMapper.map(destination, body);
            if (!changes.isEmpty()) {
                hub.getObject().apply(TwinTopicMapper.origin(destination), changes);
            }
        } catch (RuntimeException e) {
            log.warn("트윈 수집 실패 {}: {}", destination, e.getMessage());
        }
    }
}
