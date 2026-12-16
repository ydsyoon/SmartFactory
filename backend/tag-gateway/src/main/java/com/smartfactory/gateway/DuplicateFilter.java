package com.smartfactory.gateway;

import com.github.benmanes.caffeine.cache.Cache;
import com.github.benmanes.caffeine.cache.Caffeine;
import java.math.BigDecimal;
import java.time.Duration;
import org.springframework.stereotype.Component;

@Component
public class DuplicateFilter {

    private final Cache<String, double[]> recent;
    private final double distance;

    public DuplicateFilter(GatewayProperties props) {
        this.recent = Caffeine.newBuilder()
                .expireAfterWrite(Duration.ofSeconds(props.duplicateWindowSeconds()))
                .maximumSize(100_000)
                .build();
        this.distance = Math.max(0, props.duplicateDistanceMeters());
    }

    public boolean isDuplicate(String readerId, String tagId, BigDecimal x, BigDecimal y) {
        double[] last = recent.getIfPresent(key(readerId, tagId));
        if (last == null) {
            return false;
        }
        if (x == null || y == null || Double.isNaN(last[0])) {
            return true;
        }
        return Math.hypot(x.doubleValue() - last[0], y.doubleValue() - last[1]) < distance;
    }

    public void markAccepted(String readerId, String tagId, BigDecimal x, BigDecimal y) {
        double[] at = x == null || y == null ? new double[] {Double.NaN, Double.NaN}
                : new double[] {x.doubleValue(), y.doubleValue()};
        recent.put(key(readerId, tagId), at);
    }

    private static String key(String readerId, String tagId) {
        return readerId + '|' + tagId;
    }
}