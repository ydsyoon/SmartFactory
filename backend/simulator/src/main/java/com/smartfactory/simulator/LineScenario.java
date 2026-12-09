package com.smartfactory.simulator;

import java.util.List;
import java.util.function.DoubleSupplier;

/**
 * 차량 이동 시나리오 (네트워크와 분리된 순수 로직).
 * <pre>
 * 라인(y=25) 이동 → 검사 구역 중앙(x=350)에서 정차 → 작업자 단말 판정
 *   OK : 1틱 대기 후 라인 이동 재개 → x>400 라인 이탈 (완료)
 *   NG : 1틱 대기 후 수리 구역(y=65, RD-05) 이동 → 수리 → 검사 구역 복귀 → 재검사 OK → 라인 이동 재개
 * </pre>
 * 판정(JD)과 위치(TR)는 서로 다른 큐로 처리되므로, 판정 직후 같은 틱에 구역을 벗어나지 않도록 1틱 간격을 둔다.
 */
final class LineScenario {

    static final double INSPECTION_X = 350;
    static final double LINE_Y = 25;
    static final double REPAIR_Y = 65;
    static final String REPAIR_READER = "RD-05";
    static final String[] DEFECT_CODES = {"PT01", "BD02", "AS03", "EL04"};

    enum Stage { LINE, INSPECTING, JUDGED, TO_REPAIR, REPAIRING, REINSPECTING }

    interface Sink {
        void read(String readerId, VehicleFleet.Vehicle v);

        void judge(VehicleFleet.Vehicle v, String result, String defectCode);
    }

    private final int readerCount;
    private final double step;
    private final double ngProbability;
    private final int judgeDelayTicks;
    private final int repairTicks;
    private final DoubleSupplier random;

    LineScenario(int readerCount, double step, double ngProbability, int judgeDelayTicks, int repairTicks,
                 DoubleSupplier random) {
        this.readerCount = readerCount;
        this.step = step;
        this.ngProbability = ngProbability;
        this.judgeDelayTicks = Math.max(1, judgeDelayTicks);
        this.repairTicks = Math.max(1, repairTicks);
        this.random = random;
    }

    void tick(List<VehicleFleet.Vehicle> vehicles, Sink sink) {
        for (VehicleFleet.Vehicle v : vehicles) {
            if (v.x > VehicleFleet.LINE_END) {
                continue;
            }
            advance(v, sink);
            if (v.onLine()) {
                sink.read(readerId(v), v);
            }
        }
    }

    private void advance(VehicleFleet.Vehicle v, Sink sink) {
        switch (v.stage) {
            case LINE -> {
                double next = v.x + step;
                if (!v.inspected && v.x < INSPECTION_X && next >= INSPECTION_X) {
                    v.x = INSPECTION_X;
                    enter(v, Stage.INSPECTING, judgeDelayTicks);
                } else {
                    v.x = next;
                }
            }
            case INSPECTING -> {
                if (--v.wait > 0) {
                    return;
                }
                if (random.getAsDouble() < ngProbability) {
                    String code = DEFECT_CODES[(int) (random.getAsDouble() * DEFECT_CODES.length) % DEFECT_CODES.length];
                    sink.judge(v, "NG", code);
                    v.ngCount++;
                    enter(v, Stage.TO_REPAIR, 1);
                } else {
                    sink.judge(v, "OK", null);
                    enter(v, Stage.JUDGED, 1);
                }
            }
            case TO_REPAIR -> {
                if (--v.wait <= 0) {
                    v.y = REPAIR_Y;
                    enter(v, Stage.REPAIRING, repairTicks);
                }
            }
            case REPAIRING -> {
                if (--v.wait <= 0) {
                    v.y = LINE_Y;
                    enter(v, Stage.REINSPECTING, judgeDelayTicks);
                }
            }
            case REINSPECTING -> {
                if (--v.wait <= 0) {
                    sink.judge(v, "OK", null);
                    enter(v, Stage.JUDGED, 1);
                }
            }
            case JUDGED -> {
                if (--v.wait <= 0) {
                    v.inspected = true;
                    v.stage = Stage.LINE;
                }
            }
        }
    }

    private static void enter(VehicleFleet.Vehicle v, Stage stage, int wait) {
        v.stage = stage;
        v.wait = wait;
    }

    String readerId(VehicleFleet.Vehicle v) {
        if (v.y >= REPAIR_Y) {
            return REPAIR_READER;
        }
        return String.format("RD-%02d", Math.min((int) (v.x / 100), readerCount - 1) + 1);
    }
}
