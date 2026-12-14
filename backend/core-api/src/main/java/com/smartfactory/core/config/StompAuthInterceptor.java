package com.smartfactory.core.config;

import java.util.List;
import org.springframework.core.convert.converter.Converter;
import org.springframework.messaging.Message;
import org.springframework.messaging.MessageChannel;
import org.springframework.messaging.MessageDeliveryException;
import org.springframework.messaging.simp.stomp.StompCommand;
import org.springframework.messaging.simp.stomp.StompHeaderAccessor;
import org.springframework.messaging.support.ChannelInterceptor;
import org.springframework.messaging.support.MessageHeaderAccessor;
import org.springframework.security.authentication.AbstractAuthenticationToken;
import org.springframework.security.oauth2.jwt.Jwt;
import org.springframework.security.oauth2.jwt.JwtDecoder;
import org.springframework.security.oauth2.jwt.JwtException;

/**
 * STOMP 인바운드 보안.
 * <ul>
 *   <li>CONNECT: {@code Authorization: Bearer <JWT>} 를 REST 와 같은 키로 검증 (requireAuth=true 면 필수)</li>
 *   <li>SUBSCRIBE: {@code /topic/**} 만 허용</li>
 *   <li>SEND: 서버 → 클라이언트 단방향 푸시이므로 거부 (클라이언트가 /topic 으로 가짜 알람을 브로드캐스트하는 것을 차단)</li>
 * </ul>
 */
public class StompAuthInterceptor implements ChannelInterceptor {

    private static final String BEARER = "Bearer ";

    private final JwtDecoder jwtDecoder;
    private final Converter<Jwt, AbstractAuthenticationToken> authConverter;
    private final boolean requireAuth;

    public StompAuthInterceptor(JwtDecoder jwtDecoder, Converter<Jwt, AbstractAuthenticationToken> authConverter,
                                boolean requireAuth) {
        this.jwtDecoder = jwtDecoder;
        this.authConverter = authConverter;
        this.requireAuth = requireAuth;
    }

    @Override
    public Message<?> preSend(Message<?> message, MessageChannel channel) {
        StompHeaderAccessor accessor = MessageHeaderAccessor.getAccessor(message, StompHeaderAccessor.class);
        if (accessor == null || accessor.getCommand() == null) {
            return message;
        }
        StompCommand command = accessor.getCommand();
        switch (command) {
            case CONNECT, STOMP -> authenticate(accessor);
            case SUBSCRIBE -> {
                String destination = accessor.getDestination();
                if (destination == null || !destination.startsWith("/topic/")) {
                    throw new MessageDeliveryException("구독할 수 없는 destination: " + destination);
                }
                if (requireAuth && accessor.getUser() == null) {
                    throw new MessageDeliveryException("인증되지 않은 STOMP 세션");
                }
            }
            case SEND -> throw new MessageDeliveryException("클라이언트 SEND 는 허용되지 않습니다.");
            default -> {
            }
        }
        return message;
    }

    private void authenticate(StompHeaderAccessor accessor) {
        String header = firstHeader(accessor, "Authorization", "authorization");
        if (header == null) {
            if (requireAuth) {
                throw new MessageDeliveryException("STOMP CONNECT 에 Authorization: Bearer <JWT> 헤더가 필요합니다.");
            }
            return;
        }
        if (!header.startsWith(BEARER)) {
            throw new MessageDeliveryException("Authorization 헤더는 Bearer 토큰이어야 합니다.");
        }
        try {
            Jwt jwt = jwtDecoder.decode(header.substring(BEARER.length()).trim());
            accessor.setUser(authConverter.convert(jwt));
        } catch (JwtException e) {
            throw new MessageDeliveryException("유효하지 않은 토큰: " + e.getMessage());
        }
    }

    private static String firstHeader(StompHeaderAccessor accessor, String... names) {
        for (String name : names) {
            List<String> values = accessor.getNativeHeader(name);
            if (values != null && !values.isEmpty() && values.get(0) != null && !values.get(0).isBlank()) {
                return values.get(0);
            }
        }
        return null;
    }
}
