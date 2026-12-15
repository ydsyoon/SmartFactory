package com.smartfactory.simulator;

import static org.assertj.core.api.Assertions.assertThat;

import com.smartfactory.common.protocol.TagFrame;
import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.Set;
import org.junit.jupiter.api.Test;

class VehicleFleetTest {

    private static final LocalDateTime START = LocalDateTime.of(2026, 12, 15, 19, 30);

    @Test
    void finishedVehicleIsReplacedBehindTheTail() {
        VehicleFleet fleet = new VehicleFleet(3, 30, () -> START);
        assertThat(fleet.vehicles()).extracting(VehicleFleet.Vehicle::x).containsExactly(0.0, -30.0, -60.0);

        fleet.vehicles().get(0).x = VehicleFleet.LINE_END + 1;
        fleet.vehicles().get(1).x = 200;
        fleet.vehicles().get(2).x = 120;

        assertThat(fleet.removeFinished()).isEqualTo(1);
        VehicleFleet.Vehicle next = fleet.create();
        fleet.add(next);

        assertThat(fleet.vehicles()).hasSize(3).last().isSameAs(next);
        assertThat(next.x()).isEqualTo(-30.0);
        assertThat(next.vin()).isEqualTo("KMH26121519300004").hasSize(TagFrame.VIN_LEN);
        assertThat(next.tagId()).isEqualTo("SM26121519300004").hasSizeLessThanOrEqualTo(TagFrame.TAG_ID_LEN);
        assertThat(next.woNo()).isEqualTo("WO-26121519300004");
    }

    @Test
    void sequenceOverflowStartsNewRunWithoutDuplicates() {
        LocalDateTime[] now = {START};
        VehicleFleet fleet = new VehicleFleet(0, 30, () -> now[0]);
        Set<String> vins = new HashSet<>();
        for (int i = 0; i < VehicleFleet.MAX_SEQ; i++) {
            vins.add(fleet.create().vin());
        }
        now[0] = START.plusHours(5);

        VehicleFleet.Vehicle next = fleet.create();

        assertThat(next.vin()).isEqualTo("KMH26121600300001");
        assertThat(vins).hasSize(VehicleFleet.MAX_SEQ).doesNotContain(next.vin());
    }
}
