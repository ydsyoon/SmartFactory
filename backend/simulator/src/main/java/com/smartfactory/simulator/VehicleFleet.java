package com.smartfactory.simulator;

import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Supplier;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.stereotype.Component;

@Component
public class VehicleFleet {

    public static final double LINE_END = 420;
    static final int MAX_SEQ = 9999;

    public static final class Vehicle {
        final String tagId;
        final String vin;
        final String woNo;
        final String model;
        volatile double x;
        volatile double y;
        LineScenario.Stage stage = LineScenario.Stage.LINE;
        int wait;
        int leg;
        boolean inspected;
        int ngCount;
        int battery = 90;

        Vehicle(String tagId, String vin, String woNo, String model, double x, double y) {
            this.tagId = tagId;
            this.vin = vin;
            this.woNo = woNo;
            this.model = model;
            this.x = x;
            this.y = y;
        }

        public String tagId() { return tagId; }
        public String vin() { return vin; }
        public String woNo() { return woNo; }
        public String model() { return model; }
        public double x() { return x; }
        public double y() { return y; }

        boolean onLine() {
            return x >= 0 && x <= LINE_END;
        }
    }

    private static final String[] MODELS = {"GV80", "G90", "IONIQ5", "SANTAFE"};
    private static final DateTimeFormatter RUN_FORMAT = DateTimeFormatter.ofPattern("yyMMddHHmm");

    private final List<Vehicle> vehicles = new ArrayList<>();
    private final double gap;
    private final Supplier<LocalDateTime> clock;
    private String run;
    private int seq;
    private long created;

    @Autowired
    public VehicleFleet(SimulatorProperties props) {
        this(props.vehicleCount(), props.vehicleGap(), LocalDateTime::now);
    }

    VehicleFleet(int initialCount, double gap, Supplier<LocalDateTime> clock) {
        this.gap = gap;
        this.clock = clock;
        for (int i = 0; i < initialCount; i++) {
            add(create());
        }
    }

    public List<Vehicle> vehicles() {
        return vehicles;
    }

    Vehicle create() {
        if (run == null || seq >= MAX_SEQ) {
            run = clock.get().format(RUN_FORMAT);
            seq = 0;
        }
        seq++;
        String id = run + String.format("%04d", seq);
        return new Vehicle("SM" + id, "KMH" + id, "WO-" + id, MODELS[(int) (created++ % MODELS.length)],
                0, LineScenario.LINE_Y);
    }

    void add(Vehicle v) {
        v.x = vehicles.isEmpty() ? 0 : Math.min(0, vehicles.stream().mapToDouble(Vehicle::x).min().orElse(0)) - gap;
        vehicles.add(v);
    }

    int removeFinished() {
        int before = vehicles.size();
        vehicles.removeIf(v -> v.x > LINE_END);
        return before - vehicles.size();
    }
}
