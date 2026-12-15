package com.smartfactory.core.twin;

import com.smartfactory.core.twin.TwinHub.Change;
import java.math.BigDecimal;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import tools.jackson.databind.JsonNode;

public final class TwinTopicMapper {

    public static final String TOPIC_PREFIX = "/topic/";
    public static final String TWIN_PREFIX = "/topic/twin/";

    private TwinTopicMapper() {
    }

    public static List<Change> map(String destination, JsonNode body) {
        if (destination == null || body == null || !body.isObject() || destination.startsWith(TWIN_PREFIX)) {
            return List.of();
        }
        return switch (destination) {
            case "/topic/locations" -> location(body);
            case "/topic/equipments" -> equipment(body);
            case "/topic/inspections" -> inspection(body);
            case "/topic/alarms" -> alarm(body);
            case "/topic/tag-status" -> tagStatus(body);
            default -> List.of();
        };
    }

    public static String origin(String destination) {
        return destination.startsWith(TOPIC_PREFIX) ? destination.substring(TOPIC_PREFIX.length()) : destination;
    }

    private static List<Change> location(JsonNode b) {
        String tagId = text(b, "tagId");
        if (tagId == null) {
            return List.of();
        }
        String id = "vehicle:" + tagId;
        Instant ts = instant(b.path("readAt"));
        List<Change> out = new ArrayList<>();
        add(out, id, TwinHub.VEHICLE, "vin", text(b, "vin"), ts);
        add(out, id, TwinHub.VEHICLE, "x", text(b, "x"), ts);
        add(out, id, TwinHub.VEHICLE, "y", text(b, "y"), ts);
        add(out, id, TwinHub.VEHICLE, "zone", text(b, "zoneId"), ts);
        return out;
    }

    private static List<Change> equipment(JsonNode b) {
        String equipId = text(b, "equipId");
        if (equipId == null) {
            return List.of();
        }
        String id = "equipment:" + equipId;
        Instant ts = instant(b.path("collectedAt"));
        List<Change> out = new ArrayList<>();
        add(out, id, TwinHub.EQUIPMENT, "status", text(b, "status"), ts);
        add(out, id, TwinHub.EQUIPMENT, "counter", text(b, "counter"), ts);
        return out;
    }

    private static List<Change> inspection(JsonNode b) {
        String vin = text(b, "vin");
        if (vin == null) {
            return List.of();
        }
        String id = "inspection:" + vin;
        Instant ts = instant(b.path("judgedAt"));
        List<Change> out = new ArrayList<>();
        add(out, id, TwinHub.INSPECTION, "result", text(b, "result"), ts);
        add(out, id, TwinHub.INSPECTION, "defectCode", text(b, "defectCode"), ts);
        add(out, id, TwinHub.INSPECTION, "terminalId", text(b, "terminalId"), ts);
        return out;
    }

    private static List<Change> alarm(JsonNode b) {
        String alarmId = text(b, "alarmId");
        String level = text(b, "level");
        if (alarmId == null || level == null) {
            return List.of();
        }
        String id = "alarm:" + alarmId;
        List<Change> out = new ArrayList<>();
        add(out, id, TwinHub.ALARM, "level", level, null);
        add(out, id, TwinHub.ALARM, "source", text(b, "source"), null);
        add(out, id, TwinHub.ALARM, "message", text(b, "message"), null);
        return out;
    }

    private static List<Change> tagStatus(JsonNode b) {
        String tagId = text(b, "tagId");
        if (tagId == null) {
            return List.of();
        }
        String id = "tag:" + tagId;
        Instant ts = instant(b.path("measuredAt"));
        List<Change> out = new ArrayList<>();
        add(out, id, TwinHub.TAG, "battery", text(b, "battery"), ts);
        add(out, id, TwinHub.TAG, "temperature", text(b, "temperature"), ts);
        return out;
    }

    private static void add(List<Change> out, String id, String type, String prop, String value, Instant ts) {
        if (value != null) {
            out.add(Change.of(id, type, prop, value, ts));
        }
    }

    static String text(JsonNode b, String field) {
        JsonNode n = b.path(field);
        if (n.isMissingNode() || n.isNull()) {
            return null;
        }
        if (n.isNumber()) {
            BigDecimal d = n.decimalValue().stripTrailingZeros();
            return d.scale() < 0 ? d.setScale(0).toPlainString() : d.toPlainString();
        }
        String s = n.asString();
        return s == null || s.isBlank() ? null : s;
    }

    static Instant instant(JsonNode n) {
        try {
            if (n.isNumber()) {
                BigDecimal sec = n.decimalValue();
                return Instant.ofEpochSecond(sec.longValue(), sec.remainder(BigDecimal.ONE).movePointRight(9).longValue());
            }
            if (n.isString()) {
                return Instant.parse(n.asString());
            }
        } catch (RuntimeException ignored) {
            return null;
        }
        return null;
    }
}
