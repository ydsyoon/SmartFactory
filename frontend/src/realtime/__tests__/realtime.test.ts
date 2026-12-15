import { createStore } from "jotai";
import { ConnectionManager } from "../connection";
import { RealtimeEngine } from "../engine";
import { equipmentsAtom, JotaiSink, ngVinsAtom, vehiclesAtom } from "../store";
import type { Batch, RealtimeEvent, Transport, TransportHandlers } from "../types";
import { decodeEvent } from "../types";

const loc = (tagId: string, x: number, seq?: number): RealtimeEvent => ({
  topic: "location",
  seq,
  data: { tagId, vin: `VIN-${tagId}`, x, y: 10, zoneId: "BODY", readAt: "2026-12-15T00:00:00Z" },
});

const alarm = (alarmId: number | null, message = "m"): RealtimeEvent => ({
  topic: "alarm",
  data: { alarmId, level: "WARN", source: "EQ-BODY-01", message },
});

function setup(sinkApply: (b: Batch) => void = () => {}, onGap?: (expected: number, received: number) => void) {
  let pending: (() => void) | null = null;
  const engine = new RealtimeEngine({
    sink: { apply: sinkApply },
    now: () => 1000,
    schedule: (cb) => {
      pending = cb;
    },
    onGap,
  });
  const frame = () => {
    const cb = pending;
    pending = null;
    cb?.();
  };
  return { engine, frame };
}

describe("RealtimeEngine", () => {
  it("coalesces state events per key into one frame and keeps the latest value", () => {
    const batches: Batch[] = [];
    const { engine, frame } = setup((b) => batches.push(b));
    engine.ingest(loc("T1", 1));
    engine.ingest(loc("T1", 2));
    engine.ingest(loc("T2", 5));
    frame();
    expect(batches).toHaveLength(1);
    expect(batches[0]!.locations.size).toBe(2);
    expect(batches[0]!.locations.get("T1")!.data.x).toBe(2);
    expect(batches[0]!.eventCount).toBe(3);
  });

  it("never drops alarms but de-duplicates by alarmId", () => {
    const batches: Batch[] = [];
    const { engine, frame } = setup((b) => batches.push(b));
    engine.markAlarmsSeen([1]);
    engine.ingest(alarm(1));
    engine.ingest(alarm(2));
    engine.ingest(alarm(2));
    engine.ingest(alarm(null, "a"));
    engine.ingest(alarm(null, "b"));
    frame();
    expect(batches[0]!.alarms.map((a) => a.data.alarmId ?? a.data.message)).toEqual([2, "a", "b"]);
  });

  it("detects sequence gaps and drops duplicates", () => {
    const batches: Batch[] = [];
    const onGap = jest.fn();
    const { engine, frame } = setup((b) => batches.push(b), onGap);
    engine.ingest(loc("T1", 1, 10));
    engine.ingest(loc("T1", 2, 10));
    engine.ingest(loc("T2", 3, 13));
    frame();
    expect(onGap).toHaveBeenCalledWith(11, 13);
    expect(batches[0]!.eventCount).toBe(2);
  });
});

it("decodeEvent validates and normalizes payloads", () => {
  const e = decodeEvent("location", { tagId: "T", vin: null, x: "1.5", y: 2, zoneId: null, readAt: "t" });
  expect(e).toMatchObject({ topic: "location", data: { x: 1.5, vin: null } });
  expect(decodeEvent("equipment", { equipId: "E" })).toBeNull();
  // core-api 는 tag_db.zone_id(Z-INSP)를 보낸다
  const live = decodeEvent("location", { tagId: "T", vin: "V", x: 340, y: 25, zoneId: "Z-INSP", readAt: "t" });
  expect(live).toMatchObject({ data: { zoneId: "INSP" } });
});

it("JotaiSink tracks NG vehicles, status transitions and keeps the counter during polling", () => {
  const store = createStore();
  const sink = new JotaiSink(store);
  const { engine, frame } = setup((b) => sink.apply(b, 5000));

  engine.ingest(loc("T1", 3));
  engine.ingest({ topic: "equipment", data: { equipId: "EQ-1", status: "RUN", counter: 42, collectedAt: "t" } });
  engine.ingest({ topic: "inspection", data: { vin: "VIN-T1", result: "NG", defectCode: "PT01", terminalId: "PDA-01", judgedAt: "t" } });
  frame();
  expect(store.get(ngVinsAtom)).toEqual({ "VIN-T1": true });

  engine.ingest({ topic: "equipment", data: { equipId: "EQ-1", status: "ALARM", counter: 0, collectedAt: "t" } });
  engine.ingest({ topic: "inspection", data: { vin: "VIN-T1", result: "OK", defectCode: null, terminalId: "PDA-01", judgedAt: "t2" } });
  frame();

  expect(store.get(vehiclesAtom).T1!.x).toBe(3);
  expect(store.get(ngVinsAtom)).toEqual({});
  const eq = store.get(equipmentsAtom)["EQ-1"]!;
  expect(eq.counter).toBe(42);
  expect(eq.transitions.map((t) => t.status)).toEqual(["RUN", "ALARM"]);
});

class FakeTransport implements Transport {
  handlers: TransportHandlers | null = null;
  started = 0;
  stopped = 0;
  constructor(readonly name: Transport["name"]) {}
  start(h: TransportHandlers) {
    this.handlers = h;
    this.started++;
  }
  stop() {
    this.stopped++;
  }
}

describe("ConnectionManager", () => {
  beforeEach(() => jest.useFakeTimers());
  afterEach(() => jest.useRealTimers());

  it("falls back to polling when the primary does not open, and returns when it recovers", () => {
    const primary = new FakeTransport("stomp");
    const fallback = new FakeTransport("polling");
    const states: string[] = [];
    const onResync = jest.fn();
    const manager = new ConnectionManager({ primary, fallback, onEvent: () => {}, onState: (s) => states.push(s), onResync, fallbackAfterMs: 5000 });

    manager.start();
    jest.advanceTimersByTime(4999);
    expect(fallback.started).toBe(0);
    jest.advanceTimersByTime(1);
    expect(fallback.started).toBe(1);
    fallback.handlers!.onOpen();
    expect(states.at(-1)).toBe("polling");

    primary.handlers!.onOpen();
    expect(states.at(-1)).toBe("live");
    expect(fallback.stopped).toBe(1);
    expect(onResync).toHaveBeenCalledTimes(1);

    primary.handlers!.onClose();
    expect(states.at(-1)).toBe("connecting");
    jest.advanceTimersByTime(5000);
    expect(fallback.started).toBe(2);
  });

  it("ignores fallback events once the primary is back", () => {
    const primary = new FakeTransport("sse");
    const fallback = new FakeTransport("polling");
    const onEvent = jest.fn();
    const manager = new ConnectionManager({ primary, fallback, onEvent, onState: () => {}, fallbackAfterMs: 10 });
    manager.start();
    jest.advanceTimersByTime(10);
    const fallbackHandlers = fallback.handlers!;
    primary.handlers!.onOpen();
    fallbackHandlers.onEvent(loc("T1", 1));
    expect(onEvent).not.toHaveBeenCalled();
  });
});
