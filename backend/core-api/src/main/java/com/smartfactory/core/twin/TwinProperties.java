package com.smartfactory.core.twin;

import org.springframework.boot.context.properties.ConfigurationProperties;

@ConfigurationProperties("app.twin")
public record TwinProperties(int ringSize, long lateThresholdMs, long vehicleTtlSeconds, long equipmentFreshSeconds,
                             long commandTtlSeconds, int commandHistory) {

    public TwinProperties {
        ringSize = ringSize > 0 ? ringSize : 20_000;
        lateThresholdMs = lateThresholdMs > 0 ? lateThresholdMs : 5_000;
        vehicleTtlSeconds = vehicleTtlSeconds > 0 ? vehicleTtlSeconds : 30;
        equipmentFreshSeconds = equipmentFreshSeconds > 0 ? equipmentFreshSeconds : 30;
        commandTtlSeconds = commandTtlSeconds > 0 ? commandTtlSeconds : 300;
        commandHistory = commandHistory > 0 ? commandHistory : 200;
    }

    public static TwinProperties defaults() {
        return new TwinProperties(0, 0, 0, 0, 0, 0);
    }
}
