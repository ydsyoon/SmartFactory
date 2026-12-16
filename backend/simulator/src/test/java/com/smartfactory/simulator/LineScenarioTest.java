package com.smartfactory.simulator;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.Random;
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
        for (int i = 0; i < 60 && v.x <= VehicleFleet.LINE_END; i++) {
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
        int judged = indexOfJudge(events, "OK");
        assertThat(events.get(judged).x()).isEqualTo(LineScenario.INSPECTION_X);
        assertThat(events.get(judged + 1)).extracting(Event::x).isEqualTo(LineScenario.INSPECTION_X);
    }

    @Test
    void ngVehicleDrivesThroughRepairLoopAndIsReinspected() {
        List<Event> events = run(0.5);

        assertThat(events).filteredOn(e -> e.kind().equals("JD")).extracting(Event::value)
                .containsExactly("NG:" + LineScenario.DEFECT_CODES[0], "OK");
        int ng = indexOfJudge(events, "NG:PT01");
        int ok = indexOfJudge(events, "OK");
        List<Event> between = events.subList(ng, ok).stream().filter(e -> e.kind().equals("TR")).toList();
        assertThat(between.get(0)).extracting(Event::value).isEqualTo("RD-04");
        assertThat(between.get(0)).extracting(Event::x).isEqualTo(LineScenario.INSPECTION_X);
        assertThat(between).filteredOn(e -> e.x() == LineScenario.INSPECTION_X && e.y() == LineScenario.REPAIR_Y)
                .hasSize(3).allMatch(e -> e.value().equals(LineScenario.REPAIR_READER));
        assertThat(between).filteredOn(e -> e.value().equals(LineScenario.REPAIR_READER))
                .allMatch(e -> e.y() >= LineScenario.REPAIR_ZONE_Y);

        int lift = between.indexOf(between.stream().filter(e -> e.y() == LineScenario.REPAIR_Y).findFirst().orElseThrow());
        assertThat(between.subList(0, lift)).allMatch(e -> e.x() == LineScenario.INSPECTION_X);
        int back = lift;
        while (between.get(back).value().equals(LineScenario.REPAIR_READER)) {
            back++;
        }
        assertThat(between.get(back).x()).isEqualTo(LineScenario.RETURN_X);
        assertThat(between.get(back).value()).isEqualTo("RD-04");

        assertThat(events.get(ok).x()).isEqualTo(LineScenario.INSPECTION_X);
        assertThat(events.get(ok).y()).isEqualTo(LineScenario.LINE_Y);
        assertThat(events.subList(ok, events.size())).noneMatch(e -> e.value().equals(LineScenario.REPAIR_READER));
    }

    @Test
    void vehiclesKeepTheirDistanceAndNeverJumpWhileTheLineKeepsFlowing() {
        Random rnd = new Random(42);
        VehicleFleet fleet = new VehicleFleet(5, 30, LocalDateTime::now);
        LineScenario scenario = new LineScenario(4, 10, 0.5, 3, 5, rnd::nextDouble);
        Recorder recorder = new Recorder();
        int completed = 0;
        for (int t = 0; t < 1500; t++) {
            List<double[]> before = fleet.vehicles().stream().map(v -> new double[] {v.x, v.y}).toList();
            scenario.tick(fleet.vehicles(), recorder);
            for (int i = 0; i < before.size(); i++) {
                VehicleFleet.Vehicle v = fleet.vehicles().get(i);
                assertThat(Math.hypot(v.x - before.get(i)[0], v.y - before.get(i)[1])).isLessThanOrEqualTo(10 + 1e-6);
            }
            List<VehicleFleet.Vehicle> active = fleet.vehicles().stream()
                    .filter(v -> v.x <= VehicleFleet.LINE_END).toList();
            for (int i = 0; i < active.size(); i++) {
                for (int j = i + 1; j < active.size(); j++) {
                    VehicleFleet.Vehicle a = active.get(i);
                    VehicleFleet.Vehicle b = active.get(j);
                    assertThat(Math.hypot(a.x - b.x, a.y - b.y)).as("tick %d", t)
                            .isGreaterThanOrEqualTo(LineScenario.GAP - 1e-6);
                }
            }
            completed += fleet.removeFinished();
            while (fleet.vehicles().size() < 5) {
                fleet.add(fleet.create());
            }
        }
        assertThat(recorder.events).filteredOn(e -> e.value().startsWith("NG")).isNotEmpty();
        assertThat(completed).isGreaterThan(40);
    }

    @Test
    void mergingVehicleYieldsToLineVehicleAlreadyPastTheStopLine() {
        VehicleFleet.Vehicle merging = new VehicleFleet.Vehicle("M", "KMHM", "WO-M", "GV80",
                LineScenario.RETURN_X, LineScenario.MERGE_HOLD_Y);
        merging.stage = LineScenario.Stage.MERGING;
        merging.ngCount = 1;
        VehicleFleet.Vehicle line = new VehicleFleet.Vehicle("L", "KMHL", "WO-L", "GV80",
                LineScenario.RETURN_X - LineScenario.GAP + 1.25, LineScenario.LINE_Y);
        List<VehicleFleet.Vehicle> vehicles = List.of(merging, line);
        LineScenario scenario = new LineScenario(4, 10, 0, 2, 3, () -> 0.9);
        Recorder recorder = new Recorder();
        for (int t = 0; t < 120 && (merging.x <= VehicleFleet.LINE_END || line.x <= VehicleFleet.LINE_END); t++) {
            scenario.tick(vehicles, recorder);
            if (merging.x <= VehicleFleet.LINE_END && line.x <= VehicleFleet.LINE_END) {
                assertThat(Math.hypot(merging.x - line.x, merging.y - line.y)).as("tick %d", t)
                        .isGreaterThanOrEqualTo(LineScenario.GAP - 1e-6);
            }
        }
        assertThat(line.x).isGreaterThan(VehicleFleet.LINE_END);
        assertThat(merging.x).isGreaterThan(VehicleFleet.LINE_END);
    }

    @Test
    void denseLineWithRepairLoopNeverDeadlocks() {
        Random rnd = new Random(7);
        VehicleFleet fleet = new VehicleFleet(30, 25, LocalDateTime::now);
        LineScenario scenario = new LineScenario(4, 10, 0.3, 3, 5, rnd::nextDouble);
        Recorder recorder = new Recorder();
        int completed = 0;
        int idle = 0;
        for (int t = 0; t < 4000; t++) {
            List<double[]> before = fleet.vehicles().stream().map(v -> new double[] {v.x, v.y}).toList();
            scenario.tick(fleet.vehicles(), recorder);
            boolean moved = false;
            for (int i = 0; i < before.size(); i++) {
                VehicleFleet.Vehicle v = fleet.vehicles().get(i);
                moved |= v.x != before.get(i)[0] || v.y != before.get(i)[1];
            }
            idle = moved ? 0 : idle + 1;
            assertThat(idle).as("tick %d", t).isLessThan(20);
            completed += fleet.removeFinished();
            while (fleet.vehicles().size() < 30) {
                fleet.add(fleet.create());
            }
        }
        assertThat(completed).isGreaterThan(300);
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
