package com.smartfactory.core.config;

import java.util.List;
import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;

/**
 * @param allowedOrigins 브라우저 WebSocket 핸드셰이크를 허용할 Origin (패턴 가능, 예: {@code https://*.example.com}).
 *                       Origin 헤더를 보내지 않는 네이티브 클라이언트(Unity 데스크톱)는 영향받지 않는다.
 * @param requireAuth    STOMP CONNECT 에 {@code Authorization: Bearer <JWT>} 를 요구할지 여부
 */
@ConfigurationProperties("app.websocket")
public record WebSocketProperties(@DefaultValue({"http://localhost:8080", "http://127.0.0.1:8080", "http://localhost:3100", "http://127.0.0.1:3100"}) List<String> allowedOrigins,
                                  @DefaultValue("true") boolean requireAuth) {
}
