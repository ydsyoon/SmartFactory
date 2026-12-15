package com.smartfactory.core.twin;

import java.time.Clock;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.boot.context.properties.EnableConfigurationProperties;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.messaging.simp.SimpMessagingTemplate;
import tools.jackson.databind.json.JsonMapper;

@Configuration
@EnableConfigurationProperties(TwinProperties.class)
public class TwinConfig {

    public static final String DELTA_TOPIC = "/topic/twin/delta";

    @Bean
    public TwinHub twinHub(TwinProperties props, ObjectProvider<SimpMessagingTemplate> messaging) {
        return new TwinHub(props, Clock.systemUTC(), frame -> messaging.getObject().convertAndSend(DELTA_TOPIC, frame));
    }

    @Bean
    public TwinIngestInterceptor twinIngestInterceptor(ObjectProvider<TwinHub> hub, JsonMapper json) {
        return new TwinIngestInterceptor(hub, json);
    }
}
