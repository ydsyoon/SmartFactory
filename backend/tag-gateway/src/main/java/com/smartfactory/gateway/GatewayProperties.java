package com.smartfactory.gateway;

import org.springframework.boot.context.properties.ConfigurationProperties;

/**
 * @param tcpPort                리더 접속 TCP 포트
 * @param duplicateWindowSeconds 동일 리더·태그 중복 인식 제거 시간
 * @param idleTimeoutSeconds     하트비트/데이터 미수신 시 연결 종료 시간
 * @param workerThreads          MQ 발행 등 비즈니스 처리 스레드 수
 */
@ConfigurationProperties("app.gateway")
public record GatewayProperties(int tcpPort, int duplicateWindowSeconds, int idleTimeoutSeconds, int workerThreads) {
}
