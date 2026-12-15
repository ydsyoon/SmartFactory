package com.smartfactory.core.twin;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import com.smartfactory.core.twin.TwinHub.Change;
import com.smartfactory.core.twin.TwinHub.DeltaFrame;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;

class TwinHubTest {

    static final Instant T0 = Instant.parse("2026-01-01T00:00:00Z");

    final MutableClock clock = new MutableClock(T0);
    final List<DeltaFrame> sent = new ArrayList<>();

    TwinHub hub(int ring) {
        return new TwinHub(new TwinProperties(ring, 5_000, 30, 30, 300, 200), clock, sent::add);
    }

    static List<Change> vehicle(String tag, String x, Instant ts) {
        return List.of(Change.of("vehicle:" + tag, TwinHub.VEHICLE, "vin", "VIN-" + tag, ts),
                Change.of("vehicle:" + tag, TwinHub.VEHICLE, "x", x, ts));
    }

    @Test
    void assignsMonotonicSeqAndEmitsOnlyChangedProps() {
        TwinHub hub = hub(100);
        hub.apply("locations", vehicle("T1", "10", T0));
        clock.advance(Duration.ofSeconds(1));
        DeltaFrame second = hub.apply("locations", vehicle("T1", "11", T0.plusSeconds(1))).orElseThrow();

        assertThat(sent).extracting(DeltaFrame::seq).containsExactly(1L, 2L);
        assertThat(second.changes()).extracting(Change::prop).containsExactly("x");
        assertThat(hub.apply("locations", vehicle("T1", "11", T0.plusSeconds(2)))).isEmpty();
        assertThat(hub.headSeq()).isEqualTo(2);
    }

    @Test
    void reEmitsUnchangedValueAsHeartbeatAfterLateThreshold() {
        TwinHub hub = hub(100);
        hub.apply("locations", vehicle("T1", "10", T0));
        clock.advance(Duration.ofSeconds(6));
        DeltaFrame beat = hub.apply("locations", vehicle("T1", "10", T0.plusSeconds(6))).orElseThrow();
        assertThat(beat.changes()).extracting(Change::prop).containsExactly("vin", "x");
    }

    @Test
    void ignoresOutOfOrderSourceAndFlagsLateData() {
        TwinHub hub = hub(100);
        hub.apply("locations", vehicle("T1", "10", T0));
        assertThat(hub.apply("locations", vehicle("T1", "5", T0.minusSeconds(1)))).isEmpty();

        clock.advance(Duration.ofSeconds(20));
        DeltaFrame late = hub.apply("locations", vehicle("T1", "12", T0.plusSeconds(1))).orElseThrow();
        assertThat(late.changes()).allMatch(c -> c.quality().equals(TwinHub.UNCERTAIN));
        assertThat(hub.entity("vehicle:T1").orElseThrow().prop("x").orElseThrow().value()).isEqualTo("12");
    }

    @Test
    void snapshotAndDeltaPagingWithGoneWhenEvicted() {
        TwinHub hub = hub(3);
        for (int i = 0; i < 5; i++) {
            clock.advance(Duration.ofSeconds(1));
            hub.apply("locations", vehicle("T1", String.valueOf(i), clock.instant()));
        }
        TwinHub.Snapshot snap = hub.snapshot();
        assertThat(snap.seq()).isEqualTo(5);
        assertThat(snap.oldestSeq()).isEqualTo(3);
        assertThat(snap.entities()).singleElement()
                .satisfies(e -> assertThat(e.prop("x").orElseThrow().value()).isEqualTo("4"));

        assertThat(hub.deltas(4, 10).frames()).extracting(DeltaFrame::seq).containsExactly(4L, 5L);
        assertThat(hub.deltas(3, 1).frames()).extracting(DeltaFrame::seq).containsExactly(3L);
        assertThat(hub.deltas(6, 10).frames()).isEmpty();
        assertThatThrownBy(() -> hub.deltas(2, 10)).isInstanceOf(TwinHub.DeltaGoneException.class);
    }

    @Test
    void prunesSilentVehiclesWithRemovalDelta() {
        TwinHub hub = hub(100);
        hub.apply("locations", vehicle("T1", "10", T0));
        hub.apply("equipments", List.of(Change.of("equipment:EQ-1", TwinHub.EQUIPMENT, "status", "RUN", T0)));
        clock.advance(Duration.ofSeconds(31));
        hub.pruneStaleVehicles();

        DeltaFrame last = sent.get(sent.size() - 1);
        assertThat(last.changes()).singleElement().satisfies(c -> {
            assertThat(c.entityId()).isEqualTo("vehicle:T1");
            assertThat(c.prop()).isEqualTo(TwinHub.REMOVED);
        });
        assertThat(hub.entity("vehicle:T1")).isEmpty();
        assertThat(hub.entity("equipment:EQ-1")).isPresent();
    }

    @Test
    void sinkFailureDoesNotBreakIngest() {
        TwinHub hub = new TwinHub(TwinProperties.defaults(), clock, f -> {
            throw new IllegalStateException("down");
        });
        assertThat(hub.apply("locations", vehicle("T1", "1", T0))).isPresent();
        assertThat(hub.headSeq()).isEqualTo(1);
    }
}
