/**
 * @jest-environment node
 */
import { DemoPlant } from "../demo/plant";
import { resolveProxyTarget, sanitizeQuery } from "../proxyRules";
import { createDemoToken, isExpired, readClaims } from "../token";

describe("resolveProxyTarget", () => {
  it("maps allowed resources to core-api", () => {
    expect(resolveProxyTarget("GET", ["kpi", "quality"])).toEqual({ upstream: "core", path: "/api/kpi/quality" });
    expect(resolveProxyTarget("PATCH", ["alarms", "12", "ack"])).toEqual({ upstream: "core", path: "/api/alarms/12/ack" });
  });

  it("routes manual inspection runs to batch-monitor only for POST", () => {
    expect(resolveProxyTarget("POST", ["inspections", "run"])).toEqual({ upstream: "batch", path: "/api/inspections/run" });
    expect(resolveProxyTarget("GET", ["inspections", "run"])?.upstream).toBe("core");
  });

  it("rejects unknown resources and path tricks", () => {
    expect(resolveProxyTarget("GET", ["auth", "token"])).toBeNull();
    expect(resolveProxyTarget("GET", ["alerts", "webhook"])).toBeNull();
    expect(resolveProxyTarget("GET", ["tags", ".."])).toBeNull();
    expect(resolveProxyTarget("GET", ["tags", "a%2F..%2Fb"])).toBeNull();
    expect(resolveProxyTarget("GET", [])).toBeNull();
  });

  it("keeps only simple query parameters", () => {
    const q = sanitizeQuery(new URLSearchParams({ date: "2026-12-15", "bad-key": "x", limit: "1".repeat(65) }));
    expect(q.toString()).toBe("date=2026-12-15");
  });
});

describe("token claims", () => {
  it("reads subject, roles and expiry", () => {
    const token = createDemoToken("admin", ["ADMIN", "OPERATOR"], 60, 1_000_000);
    const claims = readClaims(token)!;
    expect(claims).toEqual({ sub: "admin", roles: ["ADMIN", "OPERATOR"], exp: 1060 });
    expect(isExpired(claims, 1_059_000)).toBe(false);
    expect(isExpired(claims, 1_060_000)).toBe(true);
  });

  it("returns null for malformed tokens", () => {
    expect(readClaims("not-a-jwt")).toBeNull();
    expect(readClaims("a.b.c")).toBeNull();
  });

  it("drops Spring Security factor authorities from roles", () => {
    const token = createDemoToken("admin", ["ADMIN", "OPERATOR", "FACTOR_PASSWORD"], 60);
    expect(readClaims(token)!.roles).toEqual(["ADMIN", "OPERATOR"]);
  });
});

describe("DemoPlant", () => {
  const start = Date.parse("2026-12-15T01:00:00Z");

  function runFor(minutes: number) {
    const plant = new DemoPlant(42, start);
    plant.advanceTo(start + minutes * 60_000);
    return plant;
  }

  it("routes NG vehicles through REPAIR and keeps KPIs consistent", () => {
    const plant = runFor(30);
    const date = "2026-12-15";
    const q = plant.quality(date);
    expect(q.inspected).toBeGreaterThan(10);
    expect(q.ngCount).toBeGreaterThan(0);
    expect(q.ngRate).toBeCloseTo(q.ngCount / q.inspected);
    expect(Object.values(q.defectsByCode).reduce((a, b) => a + b, 0)).toBe(q.defects);

    const results = plant.listProcessResults(date);
    const repairedVin = results.find((r) => r.processCode === "REPAIR" && r.outTime)?.vin;
    expect(repairedVin).toBeDefined();
    const inspFor = results.filter((r) => r.vin === repairedVin && r.processCode === "INSP").map((r) => r.result);
    expect(inspFor).toContain("NG");
    expect(inspFor.length).toBeGreaterThanOrEqual(2);
  });

  it("replays missed events and asks for resync when the buffer is gone", () => {
    const plant = runFor(1);
    const last = plant.lastSeq;
    expect(plant.eventsSince(last - 3)?.map((e) => e.seq)).toEqual([last - 2, last - 1, last]);
    const longer = runFor(20);
    expect(longer.eventsSince(1)).toBeNull();
  });

  it("enforces manual judge rules like core-api", () => {
    const plant = runFor(5);
    expect(() => plant.judgeManual("KMH00000000000000", "OK", null, "op")).toThrow(/검사 진행 중/);
    const inInsp = plant.activeVins().find((vin) => plant.vehicleLocation(vin).currentZoneId === "INSP");
    expect(inInsp).toBeDefined();
    expect(() => plant.judgeManual(inInsp!, "NG", null, "op")).toThrow(/결함코드/);
    expect(plant.judgeManual(inInsp!, "OK", null, "op")).toMatchObject({ duplicate: false, defectId: null });
    expect(() => plant.judgeManual(inInsp!, "OK", null, "op")).toThrow();
  });
});
