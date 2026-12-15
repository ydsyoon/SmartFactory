package com.smartfactory.core.twin;

import static org.assertj.core.api.Assertions.assertThat;

import com.smartfactory.core.twin.TwinHub.Change;
import java.time.Instant;
import java.util.List;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.json.JsonMapper;

class TwinTopicMapperTest {

    final JsonMapper json = JsonMapper.builder().build();

    List<Change> map(String destination, String body) {
        return TwinTopicMapper.map(destination, json.readTree(body));
    }

    @Test
    void mapsLocationWithNormalizedNumbersAndSourceTime() {
        List<Change> changes = map("/topic/locations",
                "{\"tagId\":\"T1\",\"vin\":\"V1\",\"x\":12.500,\"y\":25,\"zoneId\":\"Z-BODY\",\"readAt\":\"2026-01-01T00:00:01Z\"}");
        assertThat(changes).extracting(Change::prop).containsExactly("vin", "x", "y", "zone");
        assertThat(changes).extracting(Change::value).containsExactly("V1", "12.5", "25", "Z-BODY");
        assertThat(changes).allMatch(c -> c.entityId().equals("vehicle:T1")
                && c.sourceTs().equals(Instant.parse("2026-01-01T00:00:01Z")));
    }

    @Test
    void parsesEpochSecondTimestampsAndSkipsNulls() {
        List<Change> changes = map("/topic/inspections",
                "{\"vin\":\"V1\",\"result\":\"NG\",\"defectCode\":null,\"terminalId\":\"TM-01\",\"judgedAt\":1767225600.250000000}");
        assertThat(changes).extracting(Change::prop).containsExactly("result", "terminalId");
        assertThat(changes.get(0).sourceTs()).isEqualTo(Instant.parse("2026-01-01T00:00:00.250Z"));
    }

    @Test
    void mapsEquipmentAlarmAndTagStatus() {
        assertThat(map("/topic/equipments", "{\"equipId\":\"EQ-BODY-01\",\"status\":\"RUN\",\"counter\":42}"))
                .extracting(Change::entityId, Change::prop, Change::value)
                .containsExactly(org.assertj.core.groups.Tuple.tuple("equipment:EQ-BODY-01", "status", "RUN"),
                        org.assertj.core.groups.Tuple.tuple("equipment:EQ-BODY-01", "counter", "42"));
        assertThat(map("/topic/alarms", "{\"alarmId\":7,\"level\":\"CRITICAL\",\"source\":\"EQ-1\",\"message\":\"m\"}"))
                .extracting(Change::entityId).containsOnly("alarm:7");
        assertThat(map("/topic/tag-status", "{\"tagId\":\"T1\",\"battery\":80,\"temperature\":31.20}"))
                .extracting(Change::value).containsExactly("80", "31.2");
    }

    @Test
    void ignoresTwinTopicsUnknownTopicsAndMalformedBodies() {
        assertThat(map("/topic/twin/delta", "{\"tagId\":\"T1\"}")).isEmpty();
        assertThat(map("/topic/unknown", "{\"tagId\":\"T1\"}")).isEmpty();
        assertThat(map("/topic/locations", "[1,2]")).isEmpty();
        assertThat(map("/topic/alarms", "{\"level\":\"WARN\"}")).isEmpty();
        assertThat(TwinTopicMapper.origin("/topic/locations")).isEqualTo("locations");
    }
}
