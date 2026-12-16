package com.smartfactory.simulator;

import java.util.List;
import java.util.function.DoubleSupplier;

final class LineScenario {

    static final double INSPECTION_X = 350;
    static final double LINE_Y = 25;
    static final double REPAIR_Y = 65;
    static final double REPAIR_ZONE_Y = 50;
    static final double REPAIR_EXIT_Y = 74.5;
    static final double RETURN_X = 308;
    static final double GAP = 8;
    static final double MERGE_HOLD_Y = LINE_Y + GAP + 1;
    static final String REPAIR_READER = "RD-05";
    static final String[] DEFECT_CODES = {"PT01", "BD02", "AS03", "EL04"};

    private static final double EPS = 1e-6;
    private static final double[][] RETURN_LEGS = {
            {INSPECTION_X, REPAIR_EXIT_Y},
            {RETURN_X, REPAIR_EXIT_Y},
            {RETURN_X, MERGE_HOLD_Y},
    };

    enum Stage { LINE, INSPECTING, JUDGED, TO_REPAIR, REPAIRING, RETURNING, MERGING }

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
    private VehicleFleet.Vehicle liftOwner;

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
        if (liftOwner != null && (!vehicles.contains(liftOwner) || liftOwner.x > VehicleFleet.LINE_END)) {
            liftOwner = null;
        }
        for (VehicleFleet.Vehicle v : vehicles) {
            if (v.x > VehicleFleet.LINE_END) {
                continue;
            }
            advance(v, vehicles, sink);
            if (v.onLine()) {
                sink.read(readerId(v), v);
            }
        }
    }

    private void advance(VehicleFleet.Vehicle v, List<VehicleFleet.Vehicle> all, Sink sink) {
        switch (v.stage) {
            case LINE -> {
                double target = v.inspected ? Double.MAX_VALUE : INSPECTION_X;
                if (moveToward(v, target, LINE_Y, all) && !v.inspected) {
                    enter(v, Stage.INSPECTING, judgeDelayTicks);
                }
            }
            case INSPECTING -> {
                if (--v.wait > 0) {
                    return;
                }
                if (v.ngCount == 0 && random.getAsDouble() < ngProbability) {
                    String code = DEFECT_CODES[(int) (random.getAsDouble() * DEFECT_CODES.length) % DEFECT_CODES.length];
                    sink.judge(v, "NG", code);
                    v.ngCount++;
                    enter(v, Stage.TO_REPAIR, 1);
                } else {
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
            case TO_REPAIR -> {
                if (v.wait > 0 && --v.wait > 0) {
                    return;
                }
                if (liftOwner != null && liftOwner != v) {
                    return;
                }
                liftOwner = v;
                if (moveToward(v, INSPECTION_X, REPAIR_Y, all)) {
                    enter(v, Stage.REPAIRING, repairTicks);
                }
            }
            case REPAIRING -> {
                if (v.wait > 0 && --v.wait > 0) {
                    return;
                }
                if (liftOwner == v) {
                    liftOwner = null;
                }
                v.leg = 0;
                v.stage = Stage.RETURNING;
                returning(v, all);
            }
            case RETURNING -> returning(v, all);
            case MERGING -> {
                if (lineVehicleApproachingMerge(v, all)) {
                    return;
                }
                if (moveToward(v, RETURN_X, LINE_Y, all)) {
                    v.inspected = false;
                    v.stage = Stage.LINE;
                }
            }
        }
    }

    private void returning(VehicleFleet.Vehicle v, List<VehicleFleet.Vehicle> all) {
        double[] leg = RETURN_LEGS[v.leg];
        if (!moveToward(v, leg[0], leg[1], all)) {
            return;
        }
        if (++v.leg >= RETURN_LEGS.length) {
            v.stage = Stage.MERGING;
        }
    }

    private boolean moveToward(VehicleFleet.Vehicle v, double tx, double ty, List<VehicleFleet.Vehicle> all) {
        double dx = tx - v.x;
        double dy = ty - v.y;
        double dist = Math.hypot(dx, dy);
        if (dist <= EPS) {
            v.x = tx;
            v.y = ty;
            return true;
        }
        double limit = mergeLimit(v, all);
        double full = Math.min(step, dist);
        for (int k = 8; k > 0; k--) {
            double d = full * k / 8;
            double nx = v.x + dx / dist * d;
            double ny = v.y + dy / dist * d;
            if (nx > limit) {
                nx = Math.max(v.x, limit);
            }
            if (!clear(v, nx, ny, all)) {
                continue;
            }
            v.x = nx;
            v.y = ny;
            break;
        }
        if (Math.hypot(tx - v.x, ty - v.y) > EPS) {
            return false;
        }
        v.x = tx;
        v.y = ty;
        return true;
    }

    private double mergeLimit(VehicleFleet.Vehicle v, List<VehicleFleet.Vehicle> all) {
        double limit = RETURN_X - GAP;
        if (v.stage != Stage.LINE || Math.abs(v.y - LINE_Y) > EPS || v.x > limit + EPS) {
            return Double.MAX_VALUE;
        }
        for (VehicleFleet.Vehicle o : all) {
            if (o != v && o.stage == Stage.MERGING && o.x <= VehicleFleet.LINE_END) {
                return limit;
            }
        }
        return Double.MAX_VALUE;
    }

    private static boolean lineVehicleApproachingMerge(VehicleFleet.Vehicle v, List<VehicleFleet.Vehicle> all) {
        for (VehicleFleet.Vehicle o : all) {
            if (o != v && o.stage == Stage.LINE && Math.abs(o.y - LINE_Y) <= EPS
                    && o.x > RETURN_X - GAP + EPS && o.x <= RETURN_X + EPS) {
                return true;
            }
        }
        return false;
    }

    private static boolean clear(VehicleFleet.Vehicle v, double nx, double ny, List<VehicleFleet.Vehicle> all) {
        for (VehicleFleet.Vehicle o : all) {
            if (o == v || o.x > VehicleFleet.LINE_END) {
                continue;
            }
            double next = Math.hypot(o.x - nx, o.y - ny);
            if (next >= GAP - EPS) {
                continue;
            }
            if (next < Math.hypot(o.x - v.x, o.y - v.y) - EPS) {
                return false;
            }
        }
        return true;
    }

    private static void enter(VehicleFleet.Vehicle v, Stage stage, int wait) {
        v.stage = stage;
        v.wait = wait;
    }

    String readerId(VehicleFleet.Vehicle v) {
        if (v.y >= REPAIR_ZONE_Y) {
            return REPAIR_READER;
        }
        return String.format("RD-%02d", Math.min((int) (v.x / 100), readerCount - 1) + 1);
    }
}
