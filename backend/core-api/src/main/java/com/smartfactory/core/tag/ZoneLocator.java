package com.smartfactory.core.tag;

import java.math.BigDecimal;
import java.util.List;
import java.util.Optional;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/** 좌표 → 공정 구역 판정 (zone.polygon, Point-in-Polygon). 구역 정보는 1분마다 갱신한다. */
@Component
public class ZoneLocator {

    public record Zone(String zoneId, String processCode, double[][] polygon) {
        boolean contains(double x, double y) {
            boolean inside = false;
            for (int i = 0, j = polygon.length - 1; i < polygon.length; j = i++) {
                double xi = polygon[i][0], yi = polygon[i][1], xj = polygon[j][0], yj = polygon[j][1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) {
                    inside = !inside;
                }
            }
            return inside;
        }
    }

    private final JdbcClient jdbc;
    private final JsonMapper json;
    private volatile List<Zone> zones = List.of();
    private volatile List<Zone> allZones = List.of();

    public ZoneLocator(@Qualifier("tagJdbcClient") JdbcClient jdbc, JsonMapper json) {
        this.jdbc = jdbc;
        this.json = json;
        reload();
    }

    @Scheduled(fixedDelay = 60_000, initialDelay = 60_000)
    public void reload() {
        List<Zone> loaded = jdbc.sql("SELECT zone_id, process_code, polygon::text AS polygon FROM zone")
                .query((rs, n) -> {
                    String p = rs.getString("polygon");
                    return new Zone(rs.getString("zone_id"), rs.getString("process_code"),
                            p == null ? null : json.readValue(p, double[][].class));
                })
                .list();
        allZones = loaded;
        zones = loaded.stream().filter(z -> z.polygon() != null && z.polygon().length >= 3).toList();
    }

    /** 폴리곤이 설정돼 있으면 좌표로 판정(구역 밖이면 empty), 없으면 empty. */
    public Optional<Zone> locate(BigDecimal x, BigDecimal y) {
        double px = x.doubleValue();
        double py = y.doubleValue();
        return zones.stream().filter(z -> z.contains(px, py)).findFirst();
    }

    /** 폴리곤 구역이 하나라도 있으면 좌표 기반 판정을 사용한다. */
    public boolean hasPolygons() {
        return !zones.isEmpty();
    }

    public Optional<Zone> byId(String zoneId) {
        return allZones.stream().filter(z -> z.zoneId().equals(zoneId)).findFirst();
    }
}
