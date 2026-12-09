package com.smartfactory.simulator;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;

class LineScenarioTest {

    record Event(String kind, String value, double x, double y) {
    }

    static final class Recorder implements LineScenario.Sink {
        final List<Event> events = new ArrayList<>();

        @Override
        public void read(String readerId, VehicleFleet.Vehicle v) {
            events.add(new Event("TR", readerId, v.x, v.y));
        }

        @Override
        public void judge(VehicleFleet.Vehicle v, String result, String defectCode) {
            events.add(new Event("JD", result + (defectCode == null ? "" : ":" + defectCode), v.x, v.y));
        }
    }

    private static List<Event> run(double ngProbability) {
        VehicleFleet.Vehicle v = new VehicleFleet.Vehicle("T1", "KMHSF260101090001", "WO-1", "GV80", 0, 25);
        LineScenario scenario = new LineScenario(4, 50, ngProbability, 2, 3, () -> 0.1);
        Recorder recorder = new Recorder();
        for (int i = 0; i < 40 && v.x <= VehicleFleet.LINE_END; i++) {
            scenario.tick(List.of(v), recorder);
        }
        assertThat(v.x).isGreaterThan(VehicleFleet.LINE_END);
        return recorder.events;
    }

    @Test
    void okVehicleStopsAtInspectionThenLeavesLine() {
        List<Event> events = run(0);

        assertThat(events).filteredOn(e -> e.kind().equals("JD")).extracting(Event::value).containsExactly("OK");
        assertThat(events).noneMatch(e -> e.value().equals(LineScenario.REPAIR_READER));
        // 판정은 검사 구역 정차 중에, 판정 다음 틱까지 구역에 머문다
        int judged = indexOfJudge(events, "OK");
        assertThat(events.get(judged).x()).isEqualTo(LineScenario.INSPECTION_X);
        assertThat(events.get(judged + 1)).extracting(Event::x).isEqualTo(LineScenario.INSPECTION_X);
    }

    @Test
    void ngVehicleDetoursToRepairAndIsReinspected() {
        List<Event> events = run(0.5);

        assertThat(events).filteredOn(e -> e.kind().equals("JD")).extracting(Event::value)
                .containsExactly("NG:" + LineScenario.DEFECT_CODES[0], "OK");
        int ng = indexOfJudge(events, "NG:PT01");
        int ok = indexOfJudge(events, "OK");
        List<Event> between = events.subList(ng, ok);
        // NG 판정 직후 틱은 검사 구역에 머물고, 이후 수리 구역 리더로 인식된 뒤 검사 구역으로 복귀
        assertThat(between.get(1)).extracting(Event::value).isEqualTo("RD-04");
        assertThat(between).filteredOn(e -> e.value().equals(LineScenario.REPAIR_READER)).hasSize(3)
                .allMatch(e -> e.y() == LineScenario.REPAIR_Y && e.x() == LineScenario.INSPECTION_X);
        assertThat(events.get(ok).y()).isEqualTo(LineScenario.LINE_Y);
        assertThat(events.subList(ok, events.size())).noneMatch(e -> e.value().equals(LineScenario.REPAIR_READER));
    }

    private static int indexOfJudge(List<Event> events, String value) {
        for (int i = 0; i < events.size(); i++) {
            if (events.get(i).kind().equals("JD") && events.get(i).value().equals(value)) {
                return i;
            }
        }
        throw new AssertionError("판정 없음: " + value);
    }
}
