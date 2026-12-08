package com.smartfactory.core.security;

import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param jwtSecret         HS256 서명 키 (32byte 이상)
 * @param tokenTtlMinutes   토큰 유효 시간
 * @param adminPassword     admin 계정 비밀번호 (ADMIN, OPERATOR)
 * @param operatorPassword  operator 계정 비밀번호 (OPERATOR)
 */
@ConfigurationProperties("app.security")
public record SecurityProperties(String jwtSecret, long tokenTtlMinutes, String adminPassword, String operatorPassword) {
}
