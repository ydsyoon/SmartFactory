package com.smartfactory.core.security;

import com.nimbusds.jose.jwk.source.ImmutableSecret;
import com.smartfactory.common.security.Secrets;
import java.nio.charset.StandardCharsets;
import javax.crypto.SecretKey;
import javax.crypto.spec.SecretKeySpec;
import org.springframework.boot.context.properties.EnableConfigurationProperties;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.annotation.Order;
import org.springframework.http.HttpMethod;
import org.springframework.security.authentication.AuthenticationManager;
import org.springframework.security.authentication.ProviderManager;
import org.springframework.security.authentication.dao.DaoAuthenticationProvider;
import org.springframework.security.config.annotation.web.builders.HttpSecurity;
import org.springframework.security.config.http.SessionCreationPolicy;
import org.springframework.security.core.userdetails.User;
import org.springframework.security.core.userdetails.UserDetailsService;
import org.springframework.security.crypto.factory.PasswordEncoderFactories;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.security.oauth2.jose.jws.MacAlgorithm;
import org.springframework.security.oauth2.jwt.JwtDecoder;
import org.springframework.security.oauth2.jwt.JwtEncoder;
import org.springframework.security.oauth2.jwt.NimbusJwtDecoder;
import org.springframework.security.oauth2.jwt.NimbusJwtEncoder;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationConverter;
import org.springframework.security.oauth2.server.resource.authentication.JwtGrantedAuthoritiesConverter;
import org.springframework.security.provisioning.InMemoryUserDetailsManager;
import org.springframework.security.web.SecurityFilterChain;

/**
 * JWT(HS256) 무상태 인증. POST /api/auth/token 으로 토큰을 발급받아 Authorization: Bearer 로 호출한다.
 * 운영 지표/헬스체크/API 문서/대시보드 정적 파일/WebSocket 핸드셰이크는 공개하고,
 * WebSocket 은 STOMP CONNECT 단계에서 같은 JWT 로 인증한다 (StompAuthInterceptor).
 * Alertmanager webhook 은 JWT 대신 고정 토큰으로 인증하므로 별도 필터 체인에서 처리한다.
 */
@Configuration
@EnableConfigurationProperties({SecurityProperties.class, AlertProperties.class})
public class SecurityConfig {

    public static final String ROLES_CLAIM = "roles";
    public static final String ALERT_WEBHOOK_PATH = "/api/alerts/webhook";
    static final int MIN_PASSWORD_LENGTH = 12;

    /** 고정 토큰 검증은 AlertWebhookController 가 수행한다 (Bearer 헤더가 JWT 디코더로 가지 않도록 분리). */
    @Bean
    @Order(1)
    public SecurityFilterChain alertWebhookFilterChain(HttpSecurity http) throws Exception {
        return http
                .securityMatcher(ALERT_WEBHOOK_PATH)
                .csrf(csrf -> csrf.disable())
                .sessionManagement(s -> s.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(auth -> auth.requestMatchers(HttpMethod.POST, ALERT_WEBHOOK_PATH).permitAll()
                        .anyRequest().denyAll())
                .build();
    }

    @Bean
    @Order(2)
    public SecurityFilterChain securityFilterChain(HttpSecurity http, JwtAuthenticationConverter converter) throws Exception {
        return http
                .csrf(csrf -> csrf.disable())
                .sessionManagement(s -> s.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(auth -> auth
                        .requestMatchers("/actuator/health/**", "/actuator/info", "/actuator/prometheus").permitAll()
                        .requestMatchers("/swagger-ui/**", "/swagger-ui.html", "/v3/api-docs/**").permitAll()
                        .requestMatchers("/", "/index.html", "/favicon.ico", "/ws/**", "/error").permitAll()
                        .requestMatchers(HttpMethod.POST, "/api/auth/token").permitAll()
                        .requestMatchers(HttpMethod.POST, "/api/work-orders", "/api/tags").hasRole("ADMIN")
                        .requestMatchers(HttpMethod.GET, "/api/**").authenticated()
                        .requestMatchers("/api/**").hasRole("OPERATOR")
                        .anyRequest().denyAll())
                .oauth2ResourceServer(o -> o.jwt(jwt -> jwt.jwtAuthenticationConverter(converter)))
                .build();
    }

    /** JWT roles 클레임 → ROLE_* 권한 (REST 와 STOMP CONNECT 인증에서 공용) */
    @Bean
    public JwtAuthenticationConverter jwtAuthenticationConverter() {
        JwtGrantedAuthoritiesConverter authorities = new JwtGrantedAuthoritiesConverter();
        authorities.setAuthoritiesClaimName(ROLES_CLAIM);
        authorities.setAuthorityPrefix("ROLE_");
        JwtAuthenticationConverter converter = new JwtAuthenticationConverter();
        converter.setJwtGrantedAuthoritiesConverter(authorities);
        return converter;
    }

    @Bean
    public PasswordEncoder passwordEncoder() {
        return PasswordEncoderFactories.createDelegatingPasswordEncoder();
    }

    /** 계정 비밀번호는 기본값 없이 환경변수로만 주입하며, 미설정·약한 값이면 기동을 중단한다. */
    @Bean
    public UserDetailsService userDetailsService(SecurityProperties props, PasswordEncoder encoder) {
        String admin = Secrets.require("app.security.admin-password(APP_ADMIN_PASSWORD)", props.adminPassword(), MIN_PASSWORD_LENGTH);
        String operator = Secrets.require("app.security.operator-password(APP_OPERATOR_PASSWORD)", props.operatorPassword(),
                MIN_PASSWORD_LENGTH);
        return new InMemoryUserDetailsManager(
                User.withUsername("admin").password(encoder.encode(admin)).roles("ADMIN", "OPERATOR").build(),
                User.withUsername("operator").password(encoder.encode(operator)).roles("OPERATOR").build());
    }

    @Bean
    public AuthenticationManager authenticationManager(UserDetailsService users, PasswordEncoder encoder) {
        DaoAuthenticationProvider provider = new DaoAuthenticationProvider(users);
        provider.setPasswordEncoder(encoder);
        return new ProviderManager(provider);
    }

    @Bean
    public SecretKey jwtKey(SecurityProperties props) {
        byte[] bytes = Secrets.require("app.security.jwt-secret(JWT_SECRET)", props.jwtSecret(), 32)
                .getBytes(StandardCharsets.UTF_8);
        return new SecretKeySpec(bytes, "HmacSHA256");
    }

    @Bean
    public JwtEncoder jwtEncoder(SecretKey jwtKey) {
        return new NimbusJwtEncoder(new ImmutableSecret<>(jwtKey));
    }

    @Bean
    public JwtDecoder jwtDecoder(SecretKey jwtKey) {
        return NimbusJwtDecoder.withSecretKey(jwtKey).macAlgorithm(MacAlgorithm.HS256).build();
    }
}
