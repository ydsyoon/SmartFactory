package com.smartfactory.core.security;

import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param webhookToken Alertmanager webhook 호출 시 Authorization: Bearer 로 전달되는 고정 토큰 (16자 이상)
 */
@ConfigurationProperties("app.alert")
public record AlertProperties(String webhookToken) {
}
