import { groupBySource, isFlood, priorityOf, pruneShelved } from "../alarms";
import { locateZone, isValidVin } from "../factory";
import { findBottleneck, pareto } from "../kpi";
import { forecastBattery } from "../prediction";
import { RingBuffer } from "../ringBuffer";
import { freshnessOf } from "../time";

describe("locateZone", () => {
  it.each([
    [0, 0, "BODY"],
    [99.99, 49.99, "BODY"],
    [100, 10, "PAINT"],
    [350, 49.9, "INSP"],
    [350, 50, "REPAIR"],
    [400, 80, "REPAIR"],
    [250, 60, null],
    [-1, 10, null],
  ])("(%d, %d) → %s", (x, y, zone) => {
    expect(locateZone(x, y)).toBe(zone);
  });
});

it("isValidVin rejects I/O/Q and wrong length", () => {
  expect(isValidVin("KMHPSH00000000001")).toBe(true);
  expect(isValidVin("KMHPSH0000000000I")).toBe(false);
  expect(isValidVin("KMH")).toBe(false);
});

describe("findBottleneck", () => {
  const stat = (processCode: string, p95Seconds: number, count = 5) => ({ processCode, count, avgSeconds: p95Seconds / 2, p95Seconds, maxSeconds: p95Seconds });

  it("flags a process whose p95 is at least 1.5x the average", () => {
    expect(findBottleneck([stat("BODY", 20), stat("PAINT", 80), stat("TRIM", 20), stat("INSP", 20)])).toBe("PAINT");
  });

  it("ignores REPAIR and returns null when balanced", () => {
    expect(findBottleneck([stat("BODY", 20), stat("PAINT", 22), stat("REPAIR", 500)])).toBeNull();
  });
});

it("pareto sorts by count and accumulates ratio", () => {
  expect(pareto({ PT01: 2, EL04: 6, BD02: 2, AS03: 0 })).toEqual([
    { code: "EL04", count: 6, cumulativeRatio: 0.6 },
    { code: "BD02", count: 2, cumulativeRatio: 0.8 },
    { code: "PT01", count: 2, cumulativeRatio: 1 },
  ]);
});

describe("forecastBattery", () => {
  const hour = 3_600_000;

  it("extrapolates a linear drain to the threshold", () => {
    const samples = [0, 1, 2, 3].map((h) => ({ at: h * hour, battery: 80 - h * 10 }));
    const f = forecastBattery(samples, 20)!;
    expect(f.drainPerHour).toBeCloseTo(10);
    expect(f.thresholdAt).toBeCloseTo(6 * hour);
  });

  it("needs enough samples and span", () => {
    expect(forecastBattery([{ at: 0, battery: 50 }, { at: 1, battery: 49 }])).toBeNull();
    expect(forecastBattery([0, 1, 2].map((i) => ({ at: i * 1000, battery: 50 - i })))).toBeNull();
  });

  it("returns no ETA when the battery is not draining", () => {
    const samples = [0, 1, 2].map((h) => ({ at: h * hour, battery: 60 }));
    expect(forecastBattery(samples)).toEqual({ drainPerHour: 0, thresholdAt: null });
  });
});

describe("alarm rules", () => {
  it("raises equipment warnings to top priority", () => {
    expect(priorityOf("CRITICAL", "PROMETHEUS")).toBe(1);
    expect(priorityOf("WARN", "EQ-PAINT-01")).toBe(1);
    expect(priorityOf("WARN", "EAI-ERP")).toBe(2);
    expect(priorityOf("INFO", "EQ-PAINT-01")).toBe(3);
  });

  it("detects a flood of more than 10 alarms in 10 minutes", () => {
    const now = 10_000_000;
    const recent = Array.from({ length: 11 }, (_, i) => ({ source: "X", at: now - i * 1000 }));
    expect(isFlood(recent, now)).toBe(true);
    expect(isFlood(recent.slice(0, 10), now)).toBe(false);
    expect(isFlood(recent.map((a) => ({ ...a, at: a.at - 700_000 })), now)).toBe(false);
  });

  it("groups by source with the latest group first", () => {
    const groups = groupBySource([
      { source: "A", at: 1 },
      { source: "B", at: 5 },
      { source: "A", at: 3 },
    ]);
    expect(groups.map((g) => [g.source, g.items.length, g.latestAt])).toEqual([
      ["B", 1, 5],
      ["A", 2, 3],
    ]);
  });

  it("prunes expired shelving", () => {
    expect(pruneShelved({ a: 100, b: 300 }, 200)).toEqual({ b: 300 });
  });
});

it("RingBuffer keeps only the newest items in order", () => {
  const buf = new RingBuffer<number>(3);
  [1, 2, 3, 4, 5].forEach((n) => buf.push(n));
  expect(buf.toArray()).toEqual([3, 4, 5]);
  expect(buf.size).toBe(3);
  expect(buf.last()).toBe(5);
});

it("freshnessOf classifies data age", () => {
  expect(freshnessOf(null, 1000)).toBe("none");
  expect(freshnessOf(1000, 6000)).toBe("live");
  expect(freshnessOf(1000, 7000)).toBe("delayed");
  expect(freshnessOf(1000, 40_000)).toBe("stale");
});
