package com.smartfactory.core.config;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.Mockito.mock;

import com.nimbusds.jose.jwk.source.ImmutableSecret;
import com.smartfactory.core.security.SecurityConfig;
import java.nio.charset.StandardCharsets;
import java.time.Instant;
import java.util.List;
import javax.crypto.SecretKey;
import javax.crypto.spec.SecretKeySpec;
import org.junit.jupiter.api.Test;
import org.springframework.messaging.Message;
import org.springframework.messaging.MessageChannel;
import org.springframework.messaging.MessageDeliveryException;
import org.springframework.messaging.simp.stomp.StompCommand;
import org.springframework.messaging.simp.stomp.StompHeaderAccessor;
import org.springframework.messaging.support.MessageBuilder;
import org.springframework.messaging.support.MessageHeaderAccessor;
import org.springframework.security.core.Authentication;
import org.springframework.security.oauth2.jose.jws.MacAlgorithm;
import org.springframework.security.oauth2.jwt.JwsHeader;
import org.springframework.security.oauth2.jwt.JwtClaimsSet;
import org.springframework.security.oauth2.jwt.JwtEncoderParameters;
import org.springframework.security.oauth2.jwt.NimbusJwtDecoder;
import org.springframework.security.oauth2.jwt.NimbusJwtEncoder;

class StompAuthInterceptorTest {

    static final SecretKey KEY = new SecretKeySpec("stomp-test-secret-0123456789abcdefghij".getBytes(StandardCharsets.UTF_8), "HmacSHA256");

    final MessageChannel channel = mock(MessageChannel.class);
    final StompAuthInterceptor secured = interceptor(true);

    @Test
    void connectRequiresValidBearerToken() {
        assertThatThrownBy(() -> secured.preSend(connect(null), channel)).isInstanceOf(MessageDeliveryException.class);
        assertThatThrownBy(() -> secured.preSend(connect("Bearer not-a-jwt"), channel)).isInstanceOf(MessageDeliveryException.class);

        Message<?> ok = secured.preSend(connect("Bearer " + token()), channel);
        Authentication user = (Authentication) MessageHeaderAccessor.getAccessor(ok, StompHeaderAccessor.class).getUser();
        assertThat(user.getName()).isEqualTo("operator");
        assertThat(user.getAuthorities()).extracting(Object::toString).contains("ROLE_OPERATOR").doesNotContain("ROLE_ADMIN");
    }

    @Test
    void anonymousSubscribeAllowedOnlyWhenAuthDisabled() {
        StompAuthInterceptor open = interceptor(false);
        assertThat(open.preSend(connect(null), channel)).isNotNull();
        assertThat(open.preSend(frame(StompCommand.SUBSCRIBE, "/topic/locations"), channel)).isNotNull();
        assertThatThrownBy(() -> secured.preSend(frame(StompCommand.SUBSCRIBE, "/topic/locations"), channel))
                .isInstanceOf(MessageDeliveryException.class);
    }

    @Test
    void rejectsClientSendAndNonTopicSubscriptions() {
        StompAuthInterceptor open = interceptor(false);
        assertThatThrownBy(() -> open.preSend(frame(StompCommand.SEND, "/topic/alarms"), channel))
                .isInstanceOf(MessageDeliveryException.class);
        assertThatThrownBy(() -> open.preSend(frame(StompCommand.SUBSCRIBE, "/app/anything"), channel))
                .isInstanceOf(MessageDeliveryException.class);
    }

    private static StompAuthInterceptor interceptor(boolean requireAuth) {
        return new StompAuthInterceptor(NimbusJwtDecoder.withSecretKey(KEY).macAlgorithm(MacAlgorithm.HS256).build(),
                new SecurityConfig().jwtAuthenticationConverter(), requireAuth);
    }

    private static String token() {
        Instant now = Instant.now();
        JwtClaimsSet claims = JwtClaimsSet.builder().subject("operator").issuedAt(now).expiresAt(now.plusSeconds(60))
                .claim(SecurityConfig.ROLES_CLAIM, List.of("OPERATOR")).build();
        return new NimbusJwtEncoder(new ImmutableSecret<>(KEY))
                .encode(JwtEncoderParameters.from(JwsHeader.with(MacAlgorithm.HS256).build(), claims)).getTokenValue();
    }

    private static Message<byte[]> connect(String authorization) {
        StompHeaderAccessor accessor = StompHeaderAccessor.create(StompCommand.CONNECT);
        if (authorization != null) {
            accessor.addNativeHeader("Authorization", authorization);
        }
        accessor.setLeaveMutable(true);
        return MessageBuilder.createMessage(new byte[0], accessor.getMessageHeaders());
    }

    private static Message<byte[]> frame(StompCommand command, String destination) {
        StompHeaderAccessor accessor = StompHeaderAccessor.create(command);
        accessor.setDestination(destination);
        accessor.setLeaveMutable(true);
        return MessageBuilder.createMessage(new byte[0], accessor.getMessageHeaders());
    }
}
