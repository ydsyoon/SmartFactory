package com.smartfactory.gateway;

import org.springframework.boot.context.properties.ConfigurationProperties;

@ConfigurationProperties("app.gateway")
public record GatewayProperties(int tcpPort, int duplicateWindowSeconds, double duplicateDistanceMeters,
                                int idleTimeoutSeconds, int workerThreads) {
}