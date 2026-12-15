package com.smartfactory.core.twin;

import java.time.Clock;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.Optional;
import java.util.function.Consumer;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.scheduling.annotation.Scheduled;

public class TwinHub {

    private static final Logger log = LoggerFactory.getLogger(TwinHub.class);

    public static final String REMOVED = "_removed";
    public static final String GOOD = "GOOD";
    public static final String UNCERTAIN = "UNCERTAIN";
    public static final String VEHICLE = "VEHICLE";
    public static final String EQUIPMENT = "EQUIPMENT";
    public static final String INSPECTION = "INSPECTION";
    public static final String ALARM = "ALARM";
    public static final String TAG = "TAG";
    public static final String COMMAND = "COMMAND";
    public static final int MAX_PAGE = 5_000;

    public record Change(String entityId, String entityType, String prop, String value, Instant sourceTs,
                         String quality) {

        public static Change of(String entityId, String entityType, String prop, String value, Instant sourceTs) {
            return new Change(entityId, entityType, prop, value, sourceTs, null);
        }

        public static Change removed(String entityId, String entityType) {
            return new Change(entityId, entityType, REMOVED, "true", null, null);
        }
    }

    public record DeltaFrame(long seq, Instant ingestTs, String origin, List<Change> changes) {
    }

    public record PropValue(String prop, String value, Instant sourceTs, String quality) {
    }

    public record EntityView(String entityId, String entityType, Instant sourceTs, List<PropValue> props) {

        public Optional<PropValue> prop(String name) {
            return props.stream().filter(p -> p.prop().equals(name)).findFirst();
        }
    }

    public record Snapshot(long seq, long oldestSeq, Instant ts, List<EntityView> entities) {
    }

    public record DeltaPage(long from, long headSeq, long oldestSeq, List<DeltaFrame> frames) {
    }

    public static class DeltaGoneException extends RuntimeException {

        private final long oldestSeq;
        private final long headSeq;

        public DeltaGoneException(long from, long oldestSeq, long headSeq) {
            super("seq " + from + " 은 이력 버퍼에서 제거됐습니다(보존 " + oldestSeq + "~" + headSeq + "). 스냅샷을 다시 받으세요.");
            this.oldestSeq = oldestSeq;
            this.headSeq = headSeq;
        }

        public long oldestSeq() {
            return oldestSeq;
        }

        public long headSeq() {
            return headSeq;
        }
    }

    private static final class Entity {
        final String type;
        final Map<String, PropValue> props = new LinkedHashMap<>();
        Instant sourceTs;

        Entity(String type) {
            this.type = type;
        }

        EntityView view(String id) {
            return new EntityView(id, type, sourceTs, List.copyOf(props.values()));
        }
    }

    private final TwinProperties props;
    private final Clock clock;
    private final Consumer<DeltaFrame> sink;
    private final Map<String, Entity> entities = new LinkedHashMap<>();
    private final ArrayDeque<DeltaFrame> ring = new ArrayDeque<>();
    private long seq;

    public TwinHub(TwinProperties props, Clock clock, Consumer<DeltaFrame> sink) {
        this.props = props;
        this.clock = clock;
        this.sink = sink;
    }

    public synchronized Optional<DeltaFrame> apply(String origin, List<Change> changes) {
        Instant now = clock.instant();
        List<Change> effective = new ArrayList<>();
        for (Change c : changes) {
            if (c == null || c.entityId() == null || c.prop() == null) {
                continue;
            }
            if (REMOVED.equals(c.prop())) {
                Entity gone = entities.remove(c.entityId());
                if (gone != null) {
                    effective.add(new Change(c.entityId(), gone.type, REMOVED, "true", now, GOOD));
                }
                continue;
            }
            Instant src = c.sourceTs() == null ? now : c.sourceTs();
            String quality = c.quality() != null ? c.quality() : qualityOf(src, now);
            Entity e = entities.computeIfAbsent(c.entityId(), k -> new Entity(c.entityType()));
            PropValue prev = e.props.get(c.prop());
            if (prev != null && src.isBefore(prev.sourceTs())) {
                continue;
            }
            if (e.sourceTs == null || src.isAfter(e.sourceTs)) {
                e.sourceTs = src;
            }
            boolean same = prev != null && Objects.equals(prev.value(), c.value()) && prev.quality().equals(quality);
            if (same && Duration.between(prev.sourceTs(), src).toMillis() < props.lateThresholdMs()) {
                continue;
            }
            e.props.put(c.prop(), new PropValue(c.prop(), c.value(), src, quality));
            effective.add(new Change(c.entityId(), e.type, c.prop(), c.value(), src, quality));
        }
        if (effective.isEmpty()) {
            return Optional.empty();
        }
        DeltaFrame frame = new DeltaFrame(++seq, now, origin, List.copyOf(effective));
        ring.addLast(frame);
        while (ring.size() > props.ringSize()) {
            ring.removeFirst();
        }
        try {
            sink.accept(frame);
        } catch (RuntimeException ex) {
            log.warn("트윈 델타 발행 실패 seq={}: {}", frame.seq(), ex.getMessage());
        }
        return Optional.of(frame);
    }

    private String qualityOf(Instant src, Instant now) {
        return Math.abs(Duration.between(src, now).toMillis()) > props.lateThresholdMs() ? UNCERTAIN : GOOD;
    }

    @Scheduled(fixedDelay = 5_000, initialDelay = 5_000)
    public synchronized void pruneStaleVehicles() {
        Instant limit = clock.instant().minusSeconds(props.vehicleTtlSeconds());
        List<Change> removals = entities.entrySet().stream()
                .filter(en -> VEHICLE.equals(en.getValue().type) && en.getValue().sourceTs.isBefore(limit))
                .map(en -> Change.removed(en.getKey(), VEHICLE))
                .toList();
        if (!removals.isEmpty()) {
            apply("prune", removals);
        }
    }

    public synchronized Snapshot snapshot() {
        List<EntityView> views = entities.entrySet().stream().map(en -> en.getValue().view(en.getKey())).toList();
        return new Snapshot(seq, oldestSeq(), clock.instant(), views);
    }

    public synchronized DeltaPage deltas(long from, int limit) {
        long start = Math.max(from, 1);
        long oldest = oldestSeq();
        boolean evicted = oldest > 1;
        if (evicted && start < oldest) {
            throw new DeltaGoneException(from, oldest, seq);
        }
        int max = Math.max(1, Math.min(limit, MAX_PAGE));
        List<DeltaFrame> frames = ring.stream().filter(f -> f.seq() >= start).limit(max).toList();
        return new DeltaPage(start, seq, oldest, frames);
    }

    public synchronized Optional<EntityView> entity(String entityId) {
        Entity e = entities.get(entityId);
        return e == null ? Optional.empty() : Optional.of(e.view(entityId));
    }

    public synchronized long headSeq() {
        return seq;
    }

    public int ringSize() {
        return props.ringSize();
    }

    public Instant now() {
        return clock.instant();
    }

    private long oldestSeq() {
        return ring.isEmpty() ? seq + 1 : ring.peekFirst().seq();
    }
}
