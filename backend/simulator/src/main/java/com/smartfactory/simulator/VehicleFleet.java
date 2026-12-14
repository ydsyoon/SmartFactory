package com.smartfactory.simulator;

import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.List;
import org.springframework.stereotype.Component;

/** 시뮬레이션 차량 목록. 실행마다 VIN/작업지시 번호가 달라지도록 실행 시각을 넣는다. */
@Component
public class VehicleFleet {

    public static final double LINE_END = 420;

    public static final class Vehicle {
        final String tagId;
        final String vin;
        final String woNo;
        final String model;
        volatile double x;
        volatile double y;
        LineScenario.Stage stage = LineScenario.Stage.LINE;
        int wait;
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

    private final List<Vehicle> vehicles = new ArrayList<>();

    public VehicleFleet(SimulatorProperties props) {
        String run = LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyMMddHHmm"));
        for (int i = 0; i < props.vehicleCount(); i++) {
            String seq = String.format("%02d", i + 1);
            vehicles.add(new Vehicle(
                    "SIM" + run + String.format("%03d", i + 1),
                    "KMHSF" + run + seq,
                    "WO-" + run + seq,
                    MODELS[i % MODELS.length],
                    -i * props.vehicleGap(),
                    25));
        }
    }

    public List<Vehicle> vehicles() {
        return vehicles;
    }

    public boolean finished() {
        return vehicles.stream().allMatch(v -> v.x > LINE_END);
    }
}
