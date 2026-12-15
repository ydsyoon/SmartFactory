import { DemoError, getDemoPlant } from "./plant";

export interface DemoResponse {
  status: number;
  body?: unknown;
}

const VIN = /^[A-HJ-NPR-Z0-9]{17}$/;

function intParam(q: URLSearchParams, name: string, fallback: number, max = 1000): number {
  const v = Number(q.get(name));
  return Number.isInteger(v) && v > 0 ? Math.min(v, max) : fallback;
}

function todayKst(): string {
  return new Intl.DateTimeFormat("sv-SE", { timeZone: "Asia/Seoul" }).format(new Date());
}

function problem(status: number, detail: string): DemoResponse {
  return { status, body: { type: "about:blank", title: status === 404 ? "Not Found" : "Error", status, detail } };
}

/** core-api REST 를 데모 공장으로 흉내 낸다. path 는 /api/... 형식. */
export function handleDemoRequest(
  method: string,
  path: string,
  query: URLSearchParams,
  body: unknown,
  user: { username: string; roles: string[] },
): DemoResponse {
  const plant = getDemoPlant();
  const seg = path.replace(/^\/api\//, "").split("/");
  const date = query.get("date") ?? todayKst();
  const isAdmin = user.roles.includes("ADMIN");
  const b = (body ?? {}) as Record<string, unknown>;

  try {
    switch (`${method} ${seg[0]}`) {
      case "GET equipments":
        return { status: 200, body: plant.listEquipments() };
      case "GET alarms":
        return { status: 200, body: plant.listAlarms(query.get("ackYn"), intParam(query, "limit", 100)) };
      case "PATCH alarms":
        plant.ackAlarm(Number(seg[1]));
        return { status: 204 };
      case "GET tags":
        return { status: 200, body: plant.listTags() };
      case "POST tags":
        if (seg.length === 1) {
          if (!isAdmin) return problem(403, "ADMIN 권한이 필요합니다.");
          const tagType = b.tagType === "RFID" ? "RFID" : "UWB";
          plant.registerTag(String(b.tagId ?? ""), tagType, typeof b.battery === "number" ? b.battery : null);
          return { status: 201 };
        }
        if (!VIN.test(String(b.vin ?? ""))) return problem(400, "VIN 형식 오류(17자)");
        plant.mapTag(seg[1]!, String(b.vin));
        return { status: 204 };
      case "DELETE tags":
        plant.unmapTag(seg[1]!);
        return { status: 204 };
      case "GET vehicles": {
        const vin = seg[1]!;
        if (seg[2] === "location") return { status: 200, body: plant.vehicleLocation(vin) };
        const to = query.get("to") ? Date.parse(query.get("to")!) : Date.now();
        const from = query.get("from") ? Date.parse(query.get("from")!) : to - 3_600_000;
        if (!(from < to) || to - from > 7 * 86_400_000) return problem(400, "조회 기간은 from < to, 최대 7일입니다.");
        return { status: 200, body: plant.vehicleHistory(vin, from, to) };
      }
      case "GET work-orders":
        return { status: 200, body: plant.listWorkOrders(query.get("planDate")) };
      case "GET process-results":
        return { status: 200, body: plant.listProcessResults(date) };
      case "POST process-results": {
        const result = b.result === "NG" ? "NG" : b.result === "OK" ? "OK" : null;
        if (!result || !VIN.test(String(b.vin ?? ""))) return problem(400, "판정 입력 형식 오류");
        const code = typeof b.defectCode === "string" && b.defectCode ? b.defectCode : null;
        return { status: 200, body: plant.judgeManual(String(b.vin), result, code, user.username) };
      }
      case "GET defects":
        return { status: 200, body: plant.listDefects(date, query.get("status")) };
      case "PATCH defects":
        return { status: 200, body: plant.repairDefect(Number(seg[1])) };
      case "GET inventories":
        return { status: 200, body: plant.listInventory(query.get("location") ?? "YARD") };
      case "POST inventories":
        return { status: 200, body: plant.ship(seg[1]!) };
      case "GET kpi":
        return { status: 200, body: seg[1] === "dwell" ? plant.dwell(date) : plant.quality(date) };
      case "GET interfaces":
        return { status: 200, body: plant.listIfLogs(query.get("status"), intParam(query, "limit", 100)) };
      case "POST interfaces":
        plant.resend(Number(seg[1]));
        return { status: 202 };
      case "GET inspections":
        return { status: 200, body: plant.listInspections(date, query.get("period")) };
      case "POST inspections":
        plant.runInspection(query.get("type") === "WEEKLY" ? "WEEKLY" : "DAILY");
        return { status: 200, body: { result: "COMPLETED" } };
      default:
        return problem(404, `지원하지 않는 데모 API: ${method} ${path}`);
    }
  } catch (e) {
    if (e instanceof DemoError) return problem(e.status, e.message);
    throw e;
  }
}
