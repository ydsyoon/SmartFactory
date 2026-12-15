import { DEFECT_CODES, EQUIPMENTS, locateZone, PROCESS_ORDER, type ZoneId } from "@/domain/factory";

/**
 * 데모 모드용 가상 공장. backend/simulator 와 같은 흐름(BODY→PAINT→TRIM→INSP, NG 시 REPAIR 후 재검사)을
 * Next.js 서버 메모리에서 재현해 REST 와 실시간 스트림(SSE)이 같은 상태를 보도록 한다.
 */

export type DemoTopic = "location" | "equipment" | "inspection" | "alarm" | "tagStatus";

export interface DemoEvent {
  seq: number;
  topic: DemoTopic;
  data: unknown;
}

type Stage = ZoneId | "DONE";

interface Vehicle {
  vin: string;
  tagId: string;
  woNo: string;
  model: string;
  stage: Stage;
  progress: number;
  lane: number;
  ng: boolean;
  openDefectId: number | null;
  currentResultId: number | null;
  judged: boolean;
}

interface ProcessResultRow {
  id: number;
  woNo: string;
  vin: string;
  processCode: string;
  inTime: string;
  outTime: string | null;
  result: string | null;
}

interface DefectRow {
  defectId: number;
  woNo: string;
  vin: string;
  processCode: string;
  defectCode: string;
  terminalId: string | null;
  status: "OPEN" | "REPAIRED";
  detectedAt: string;
  repairedAt: string | null;
}

interface AlarmRow {
  alarmId: number;
  level: "CRITICAL" | "WARN" | "INFO";
  source: string;
  message: string;
  ackYn: "Y" | "N";
  createdAt: string;
}

interface TagRow {
  tagId: string;
  tagType: "UWB" | "RFID";
  battery: number;
  status: string;
  lastSeenAt: string | null;
  vin: string | null;
  drainPerTick: number;
}

interface WorkOrderRow {
  woNo: string;
  vin: string;
  model: string;
  planDate: string;
  status: "PLANNED" | "IN_PROGRESS" | "COMPLETED" | "SHIPPED" | "CANCELED";
}

interface IfLogRow {
  ifId: number;
  direction: "IN" | "OUT";
  targetSystem: string;
  payload: string | null;
  status: "SUCCESS" | "FAIL" | "RESENT";
  retryCnt: number;
  errorMessage: string | null;
  createdAt: string;
}

interface InspectionRow {
  id: number;
  checkDate: string;
  period: "DAILY" | "WEEKLY";
  checkItem: string;
  result: "OK" | "WARN" | "FAIL";
  detail: string;
  createdAt: string;
}

interface EquipmentRow {
  equipId: string;
  processCode: string;
  plcIp: string;
  state: "RUN" | "STOP" | "ALARM";
  counter: number;
  alarmTicks: number;
}

interface TrailPoint {
  tagId: string;
  vin: string;
  x: number;
  y: number;
  zoneId: string | null;
  readAt: string;
}

export class DemoError extends Error {
  constructor(
    readonly status: number,
    message: string,
  ) {
    super(message);
  }
}

const MODELS = ["GV80", "GV70", "G90", "IONIQ5", "SANTAFE"];
const VIN_CHARS = "ABCDEFGHJKLMNPRSTUVWXYZ0123456789";
const STAGE_TICKS = 20;
const REPAIR_TICKS = 25;
const LINE_SIZE = 16;
const EVENT_BUFFER = 5000;
const TRAIL_LIMIT = 7200;

function mulberry32(seed: number): () => number {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function kstDate(ms: number): string {
  return new Intl.DateTimeFormat("sv-SE", { timeZone: "Asia/Seoul" }).format(new Date(ms));
}

function kstLocalDateTime(ms: number): string {
  return new Date(ms + 9 * 3_600_000).toISOString().slice(0, 19);
}

function kstDayStart(date: string): number {
  return Date.parse(`${date}T00:00:00+09:00`);
}

export class DemoPlant {
  private readonly rnd: () => number;
  private now: number;
  private seq = 0;
  private serial = 0;
  private ids = { result: 0, defect: 0, alarm: 0, ifLog: 0, inspection: 0 };

  private readonly vehicles: Vehicle[] = [];
  private readonly results: ProcessResultRow[] = [];
  private readonly defects: DefectRow[] = [];
  private readonly alarms: AlarmRow[] = [];
  private readonly tags = new Map<string, TagRow>();
  private readonly workOrders = new Map<string, WorkOrderRow>();
  private readonly ifLogs: IfLogRow[] = [];
  private readonly inspections: InspectionRow[] = [];
  private readonly inventory = new Map<string, string>();
  private readonly equipments: EquipmentRow[];
  private readonly trails = new Map<string, TrailPoint[]>();
  private readonly events: DemoEvent[] = [];
  private readonly listeners = new Set<(e: DemoEvent) => void>();
  private ticks = 0;
  private timer: ReturnType<typeof setInterval> | null = null;

  constructor(seed = 20261215, startAt = Date.now() - 15 * 60_000) {
    this.rnd = mulberry32(seed);
    this.now = startAt;
    this.equipments = EQUIPMENTS.map((e, i) => ({
      equipId: e.equipId,
      processCode: e.processCode,
      plcIp: `10.10.1.${11 + i}`,
      state: "RUN",
      counter: 1000 + i * 137,
      alarmTicks: 0,
    }));
    for (let i = 0; i < 6; i++) this.addSpareTag();
    for (let i = 0; i < LINE_SIZE; i++) {
      const stageIndex = Math.floor((i / LINE_SIZE) * PROCESS_ORDER.length);
      this.spawnVehicle(PROCESS_ORDER[stageIndex]!, (i * 5) % STAGE_TICKS);
    }
    for (let i = 0; i < 4; i++) this.createWorkOrder("PLANNED");
    this.runInspection("DAILY", kstDate(startAt - 86_400_000), startAt - 86_400_000);
    this.runInspection("WEEKLY", kstDate(startAt - 86_400_000), startAt - 86_400_000);
    this.runInspection("DAILY", kstDate(startAt), startAt);
  }

  // ---------- 시뮬레이션 ----------

  /** 지정 시각까지 1초 단위로 진행한다(과거 이력 사전 생성용). */
  advanceTo(target: number): void {
    while (this.now + 1000 <= target) this.tick(this.now + 1000);
  }

  start(): void {
    if (this.timer) return;
    this.advanceTo(Date.now());
    this.timer = setInterval(() => this.advanceTo(Date.now()), 1000);
    (this.timer as { unref?: () => void }).unref?.();
  }

  tick(at: number): void {
    this.now = at;
    this.ticks++;
    for (const v of [...this.vehicles]) this.moveVehicle(v);
    this.vehicles.splice(0, this.vehicles.length, ...this.vehicles.filter((v) => v.stage !== "DONE"));
    while (this.vehicles.length < LINE_SIZE) this.spawnVehicle("BODY", 0);
    for (const v of this.vehicles) this.emitLocation(v);
    this.updateEquipments();
    if (this.ticks % 15 === 0) this.updateTags();
    if (this.ifLogs.length > 10_000) this.ifLogs.splice(0, this.ifLogs.length - 10_000);
  }

  private spawnVehicle(stage: ZoneId, progress: number): void {
    const wo = this.createWorkOrder("IN_PROGRESS");
    // 예비 태그를 4개 이상 남겨 두고 나머지는 재사용한다(회수 태그 풀).
    const free = [...this.tags.values()].filter((t) => !t.vin);
    const tag = free.length > 4 ? free[0]! : this.addSpareTag();
    if (tag.battery < 15) tag.battery = 100;
    tag.vin = wo.vin;
    const v: Vehicle = {
      vin: wo.vin,
      tagId: tag.tagId,
      woNo: wo.woNo,
      model: wo.model,
      stage,
      progress,
      lane: this.serial % 4,
      ng: false,
      openDefectId: null,
      currentResultId: null,
      judged: false,
    };
    this.enterStage(v, stage);
    this.vehicles.push(v);
  }

  private createWorkOrder(status: WorkOrderRow["status"]): WorkOrderRow {
    this.serial++;
    let vin = "KMH";
    for (let i = 0; i < 14; i++) vin += VIN_CHARS[Math.floor(this.rnd() * VIN_CHARS.length)];
    const wo: WorkOrderRow = {
      woNo: `WO-${kstDate(this.now).replace(/-/g, "")}-${String(this.serial).padStart(4, "0")}`,
      vin,
      model: MODELS[this.serial % MODELS.length]!,
      planDate: kstDate(this.now),
      status,
    };
    this.workOrders.set(wo.woNo, wo);
    return wo;
  }

  private addSpareTag(): TagRow {
    const tagId = `SIM${String(26121500000 + this.tags.size + 1)}`.slice(0, 16);
    const tag: TagRow = {
      tagId,
      tagType: this.tags.size % 3 === 0 ? "RFID" : "UWB",
      battery: 55 + Math.floor(this.rnd() * 45),
      status: "ACTIVE",
      lastSeenAt: null,
      vin: null,
      drainPerTick: 0.02 + this.rnd() * 0.25,
    };
    this.tags.set(tagId, tag);
    return tag;
  }

  private enterStage(v: Vehicle, stage: ZoneId): void {
    v.stage = stage;
    v.judged = false;
    const row: ProcessResultRow = {
      id: ++this.ids.result,
      woNo: v.woNo,
      vin: v.vin,
      processCode: stage,
      inTime: new Date(this.now).toISOString(),
      outTime: null,
      result: null,
    };
    this.results.push(row);
    if (this.results.length > 30_000) this.results.splice(0, this.results.length - 30_000);
    v.currentResultId = row.id;
  }

  private completeStage(v: Vehicle, result: "OK" | "NG"): void {
    const row = this.results.find((r) => r.id === v.currentResultId);
    if (row) {
      row.outTime = new Date(this.now).toISOString();
      row.result = result;
    }
    this.ifLogs.push({
      ifId: ++this.ids.ifLog,
      direction: "OUT",
      targetSystem: "MES_FILE",
      payload: `<ProcessResult vin="${v.vin}" process="${v.stage}" result="${result}"/>`,
      status: "SUCCESS",
      retryCnt: 0,
      errorMessage: null,
      createdAt: kstLocalDateTime(this.now),
    });
  }

  private moveVehicle(v: Vehicle): void {
    if (v.stage === "DONE") return;
    const ticks = v.stage === "REPAIR" ? REPAIR_TICKS : STAGE_TICKS;
    // 검사 구역 끝에서는 판정이 날 때까지 대기한다.
    if (v.stage === "INSP" && v.progress >= ticks - 2 && !v.judged) {
      this.judge(v, this.rnd() < 0.27 ? "NG" : "OK", "PDA-01");
      return;
    }
    v.progress++;
    if (v.progress < ticks) return;
    v.progress = 0;
    if (v.stage === "REPAIR") {
      this.completeStage(v, "OK");
      const defect = this.defects.find((d) => d.defectId === v.openDefectId);
      if (defect) {
        defect.status = "REPAIRED";
        defect.repairedAt = new Date(this.now).toISOString();
      }
      v.openDefectId = null;
      v.ng = false;
      this.enterStage(v, "INSP");
      return;
    }
    if (v.stage === "INSP") {
      // judge() 가 다음 단계를 결정한다.
      return;
    }
    this.completeStage(v, "OK");
    const next = PROCESS_ORDER[PROCESS_ORDER.indexOf(v.stage) + 1]!;
    this.enterStage(v, next);
  }

  private judge(v: Vehicle, result: "OK" | "NG", terminalId: string, defectCode?: string): void {
    v.judged = true;
    const codes = Object.keys(DEFECT_CODES);
    const code = result === "NG" ? (defectCode ?? codes[Math.floor(this.rnd() * codes.length)]!) : null;
    this.completeStage(v, result);
    this.emit("inspection", {
      vin: v.vin,
      result,
      defectCode: code,
      terminalId,
      judgedAt: new Date(this.now).toISOString(),
    });
    if (result === "NG") {
      v.ng = true;
      const defect: DefectRow = {
        defectId: ++this.ids.defect,
        woNo: v.woNo,
        vin: v.vin,
        processCode: "INSP",
        defectCode: code!,
        terminalId,
        status: "OPEN",
        detectedAt: new Date(this.now).toISOString(),
        repairedAt: null,
      };
      this.defects.push(defect);
      v.openDefectId = defect.defectId;
      v.progress = 0;
      this.enterStage(v, "REPAIR");
      return;
    }
    this.finishVehicle(v);
  }

  private finishVehicle(v: Vehicle): void {
    v.stage = "DONE";
    const wo = this.workOrders.get(v.woNo);
    if (wo) wo.status = "COMPLETED";
    this.inventory.set(v.vin, new Date(this.now).toISOString());
    const tag = this.tags.get(v.tagId);
    if (tag) tag.vin = null;
    const fail = this.rnd() < 0.06;
    this.ifLogs.push({
      ifId: ++this.ids.ifLog,
      direction: "OUT",
      targetSystem: "ERP",
      payload: JSON.stringify({ woNo: v.woNo, vin: v.vin, model: v.model, processCode: "INSP", result: "OK" }),
      status: fail ? "FAIL" : "SUCCESS",
      retryCnt: fail ? 2 : 0,
      errorMessage: fail ? (this.rnd() < 0.5 ? "ERP 응답 시간 초과(5000ms)" : "ERP HTTP 503 Service Unavailable") : null,
      createdAt: kstLocalDateTime(this.now),
    });
    if (fail) this.raiseAlarm("WARN", "EAI-ERP", `ERP 실적 송신 실패 ${v.vin}`);
  }

  private positionOf(v: Vehicle): { x: number; y: number } {
    if (v.stage === "DONE") return { x: 400, y: 25 };
    const ticks = v.stage === "REPAIR" ? REPAIR_TICKS : STAGE_TICKS;
    const zoneX = v.stage === "REPAIR" ? 300 : PROCESS_ORDER.indexOf(v.stage) * 100;
    const x = zoneX + 4 + (v.progress / ticks) * 92 + (this.rnd() - 0.5) * 0.6;
    const y = v.stage === "REPAIR" ? 58 + v.lane * 5 : 9 + v.lane * 10 + (this.rnd() - 0.5) * 0.6;
    return { x: Math.round(x * 100) / 100, y: Math.round(y * 100) / 100 };
  }

  private emitLocation(v: Vehicle): void {
    const { x, y } = this.positionOf(v);
    const point: TrailPoint = {
      tagId: v.tagId,
      vin: v.vin,
      x,
      y,
      zoneId: locateZone(x, y),
      readAt: new Date(this.now).toISOString(),
    };
    let trail = this.trails.get(v.vin);
    if (!trail) {
      trail = [];
      this.trails.set(v.vin, trail);
      if (this.trails.size > 400) this.trails.delete(this.trails.keys().next().value!);
    }
    trail.push(point);
    if (trail.length > TRAIL_LIMIT) trail.splice(0, trail.length - TRAIL_LIMIT);
    const tag = this.tags.get(v.tagId);
    if (tag) tag.lastSeenAt = point.readAt;
    this.emit("location", point);
  }

  private updateEquipments(): void {
    for (const eq of this.equipments) {
      const before = eq.state;
      if (eq.alarmTicks > 0) {
        eq.alarmTicks--;
        if (eq.alarmTicks === 0) eq.state = "RUN";
      } else if (this.rnd() < 0.0008) {
        eq.state = "ALARM";
        eq.alarmTicks = 20 + Math.floor(this.rnd() * 40);
        this.raiseAlarm("CRITICAL", eq.equipId, "설비 알람 발생 (PLC state=2)");
      } else if (this.rnd() < 0.002) {
        eq.state = "STOP";
        eq.alarmTicks = 10;
      }
      if (eq.state === "RUN" && this.ticks % 3 === 0) eq.counter++;
      if (before !== eq.state || this.ticks % 5 === 0) {
        this.emit("equipment", {
          equipId: eq.equipId,
          status: eq.state,
          counter: eq.counter,
          collectedAt: new Date(this.now).toISOString(),
        });
      }
    }
  }

  private updateTags(): void {
    for (const tag of this.tags.values()) {
      if (!tag.vin) continue;
      tag.battery = Math.max(0, tag.battery - tag.drainPerTick * 15 * (0.5 + this.rnd()));
      const temperature = Math.round((24 + this.rnd() * 14 + (this.rnd() < 0.01 ? 30 : 0)) * 10) / 10;
      if (temperature > 60) this.raiseAlarm("WARN", tag.tagId, `태그 과열 ${temperature}℃ (임계 60℃)`);
      this.emit("tagStatus", {
        tagId: tag.tagId,
        battery: Math.round(tag.battery),
        temperature,
        measuredAt: new Date(this.now).toISOString(),
      });
    }
  }

  private raiseAlarm(level: AlarmRow["level"], source: string, message: string): void {
    const alarm: AlarmRow = {
      alarmId: ++this.ids.alarm,
      level,
      source,
      message,
      ackYn: "N",
      createdAt: kstLocalDateTime(this.now),
    };
    this.alarms.push(alarm);
    if (this.alarms.length > 2000) this.alarms.splice(0, this.alarms.length - 2000);
    this.emit("alarm", { alarmId: alarm.alarmId, level, source, message });
  }

  private emit(topic: DemoTopic, data: unknown): void {
    const event: DemoEvent = { seq: ++this.seq, topic, data };
    this.events.push(event);
    if (this.events.length > EVENT_BUFFER) this.events.splice(0, this.events.length - EVENT_BUFFER);
    for (const l of this.listeners) l(event);
  }

  // ---------- 스트림 ----------

  subscribe(listener: (e: DemoEvent) => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  /** since 이후 이벤트. 버퍼에서 밀려나 복구가 불가능하면 null(클라이언트는 스냅샷 재동기화). */
  eventsSince(since: number): DemoEvent[] | null {
    const oldest = this.events[0]?.seq ?? this.seq + 1;
    if (since < oldest - 1) return null;
    return this.events.filter((e) => e.seq > since);
  }

  get lastSeq(): number {
    return this.seq;
  }

  // ---------- REST (core-api 와 같은 응답 형태) ----------

  listEquipments() {
    return this.equipments.map((e) => ({
      equipId: e.equipId,
      processCode: e.processCode,
      plcIp: e.plcIp,
      status: e.state,
    }));
  }

  listAlarms(ackYn: string | null, limit: number) {
    return this.alarms
      .filter((a) => !ackYn || a.ackYn === ackYn)
      .slice(-limit)
      .reverse();
  }

  ackAlarm(id: number): void {
    const alarm = this.alarms.find((a) => a.alarmId === id && a.ackYn === "N");
    if (!alarm) throw new DemoError(404, `미확인 알람 없음: ${id}`);
    alarm.ackYn = "Y";
  }

  listTags() {
    return [...this.tags.values()].map((t) => ({
      tagId: t.tagId,
      tagType: t.tagType,
      battery: Math.round(t.battery),
      status: t.status,
      lastSeenAt: t.lastSeenAt,
      vin: t.vin,
    }));
  }

  registerTag(tagId: string, tagType: "UWB" | "RFID", battery: number | null): void {
    if (!/^[A-Za-z0-9-]{1,16}$/.test(tagId)) throw new DemoError(400, "태그 ID 형식 오류");
    if (this.tags.has(tagId)) throw new DemoError(409, `이미 등록된 태그: ${tagId}`);
    this.tags.set(tagId, {
      tagId,
      tagType,
      battery: battery ?? 100,
      status: "ACTIVE",
      lastSeenAt: null,
      vin: null,
      drainPerTick: 0.05,
    });
  }

  mapTag(tagId: string, vin: string): void {
    const tag = this.tags.get(tagId);
    if (!tag) throw new DemoError(404, `태그 없음: ${tagId}`);
    const wo = [...this.workOrders.values()].find((w) => w.vin === vin && (w.status === "PLANNED" || w.status === "IN_PROGRESS"));
    if (!wo) throw new DemoError(409, `활성 작업지시 없음: ${vin}`);
    if ([...this.tags.values()].some((t) => t.vin === vin)) throw new DemoError(409, `이미 매핑된 VIN: ${vin}`);
    tag.vin = vin;
  }

  unmapTag(tagId: string): void {
    const tag = this.tags.get(tagId);
    if (!tag?.vin) throw new DemoError(404, `매핑 없음: ${tagId}`);
    tag.vin = null;
  }

  vehicleLocation(vin: string) {
    const last = this.trails.get(vin)?.at(-1);
    const wo = [...this.workOrders.values()].find((w) => w.vin === vin);
    if (!last || !wo) throw new DemoError(404, `차량 없음: ${vin}`);
    return { vin, model: wo.model, currentZoneId: last.zoneId, x: last.x, y: last.y, readAt: last.readAt };
  }

  vehicleHistory(vin: string, from: number, to: number) {
    return (this.trails.get(vin) ?? [])
      .filter((p) => {
        const t = Date.parse(p.readAt);
        return t >= from && t <= to;
      })
      .map((p) => ({ tagId: p.tagId, vin: p.vin, x: p.x, y: p.y, zoneId: p.zoneId, readAt: p.readAt }));
  }

  activeVins(): string[] {
    return this.vehicles.map((v) => v.vin);
  }

  listWorkOrders(planDate: string | null) {
    return [...this.workOrders.values()].filter((w) => !planDate || w.planDate === planDate).reverse();
  }

  listProcessResults(date: string) {
    const start = kstDayStart(date);
    return this.results
      .filter((r) => {
        const t = Date.parse(r.inTime);
        return t >= start && t < start + 86_400_000;
      })
      .slice()
      .reverse();
  }

  judgeManual(vin: string, result: "OK" | "NG", defectCode: string | null, operator: string) {
    const v = this.vehicles.find((x) => x.vin === vin);
    if (!v || v.stage !== "INSP") throw new DemoError(409, `검사 진행 중인 차량이 아님: ${vin}`);
    if (v.judged) throw new DemoError(409, `이미 판정된 차량: ${vin}`);
    if (result === "NG" && !defectCode) throw new DemoError(400, "NG 판정에는 결함코드가 필요합니다.");
    const resultId = v.currentResultId;
    const defectBefore = this.ids.defect;
    this.judge(v, result, operator.slice(0, 10), defectCode ?? undefined);
    return {
      woNo: v.woNo,
      processResultId: resultId,
      defectId: this.ids.defect > defectBefore ? this.ids.defect : null,
      duplicate: false,
    };
  }

  listDefects(date: string, status: string | null) {
    const start = kstDayStart(date);
    return this.defects
      .filter((d) => {
        const t = Date.parse(d.detectedAt);
        return t >= start && t < start + 86_400_000 && (!status || d.status === status);
      })
      .slice()
      .reverse();
  }

  repairDefect(id: number) {
    const d = this.defects.find((x) => x.defectId === id);
    if (!d) throw new DemoError(404, `결함 없음: ${id}`);
    if (d.status === "REPAIRED") throw new DemoError(409, `이미 수리된 결함: ${id}`);
    d.status = "REPAIRED";
    d.repairedAt = new Date(this.now).toISOString();
    return d;
  }

  listInventory(location: string) {
    if (location !== "YARD") return [];
    return [...this.inventory.entries()].map(([vin, updatedAt]) => ({ locationCode: "YARD", vin, qty: 1, updatedAt })).reverse();
  }

  ship(vin: string) {
    if (!this.inventory.delete(vin)) throw new DemoError(404, `재고 없음: ${vin}`);
    const wo = [...this.workOrders.values()].find((w) => w.vin === vin)!;
    wo.status = "SHIPPED";
    return wo;
  }

  dwell(date: string) {
    const start = kstDayStart(date);
    const byProcess = new Map<string, number[]>();
    for (const r of this.results) {
      if (!r.outTime) continue;
      const out = Date.parse(r.outTime);
      if (out < start || out >= start + 86_400_000) continue;
      const list = byProcess.get(r.processCode) ?? [];
      list.push((out - Date.parse(r.inTime)) / 1000);
      byProcess.set(r.processCode, list);
    }
    return [...PROCESS_ORDER, "REPAIR"]
      .filter((p) => byProcess.has(p))
      .map((p) => {
        const values = byProcess.get(p)!.sort((a, b) => a - b);
        const p95 = values[Math.min(values.length - 1, Math.ceil(values.length * 0.95) - 1)]!;
        return {
          processCode: p,
          count: values.length,
          avgSeconds: values.reduce((a, b) => a + b, 0) / values.length,
          p95Seconds: p95,
          maxSeconds: values[values.length - 1]!,
        };
      });
  }

  quality(date: string) {
    const start = kstDayStart(date);
    const inDay = (iso: string | null) => {
      if (!iso) return false;
      const t = Date.parse(iso);
      return t >= start && t < start + 86_400_000;
    };
    const insp = this.results.filter((r) => r.processCode === "INSP" && r.result && inDay(r.outTime));
    const ngCount = insp.filter((r) => r.result === "NG").length;
    const firstByVin = new Map<string, string>();
    for (const r of insp) if (!firstByVin.has(r.vin)) firstByVin.set(r.vin, r.result!);
    const firstPassVehicles = [...firstByVin.values()].filter((r) => r === "OK").length;
    const defects = this.defects.filter((d) => inDay(d.detectedAt));
    const repaired = defects.filter((d) => d.status === "REPAIRED");
    const defectsByCode: Record<string, number> = {};
    for (const d of defects) defectsByCode[d.defectCode] = (defectsByCode[d.defectCode] ?? 0) + 1;
    const repairMinutes = repaired.map((d) => (Date.parse(d.repairedAt!) - Date.parse(d.detectedAt)) / 60_000);
    return {
      inspected: insp.length,
      ngCount,
      ngRate: insp.length ? ngCount / insp.length : 0,
      firstPassVehicles,
      firstPassYield: firstByVin.size ? firstPassVehicles / firstByVin.size : 0,
      defects: defects.length,
      repaired: repaired.length,
      avgRepairMinutes: repairMinutes.length ? repairMinutes.reduce((a, b) => a + b, 0) / repairMinutes.length : 0,
      defectsByCode,
    };
  }

  listIfLogs(status: string | null, limit: number) {
    return this.ifLogs
      .filter((l) => !status || l.status === status)
      .slice(-limit)
      .reverse();
  }

  resend(ifId: number): void {
    const log = this.ifLogs.find((l) => l.ifId === ifId);
    if (!log) throw new DemoError(404, `연계 이력 없음: ${ifId}`);
    if (log.status !== "FAIL") throw new DemoError(409, `FAIL 상태만 재전송할 수 있습니다: ${ifId}`);
    log.status = "RESENT";
    this.ifLogs.push({ ...log, ifId: ++this.ids.ifLog, status: "SUCCESS", retryCnt: 0, errorMessage: null, createdAt: kstLocalDateTime(this.now) });
  }

  listInspections(date: string, period: string | null) {
    return this.inspections.filter((i) => i.checkDate === date && (!period || i.period === period));
  }

  runInspection(period: "DAILY" | "WEEKLY", date = kstDate(this.now), at = this.now): void {
    for (let i = this.inspections.length - 1; i >= 0; i--) {
      const row = this.inspections[i]!;
      if (row.checkDate === date && row.period === period) this.inspections.splice(i, 1);
    }
    const lowBattery = [...this.tags.values()].filter((t) => t.battery < 30).length;
    const failedIf = this.ifLogs.filter((l) => l.status === "FAIL").length;
    const unacked = this.alarms.filter((a) => a.ackYn === "N").length;
    const items: [string, InspectionRow["result"], string][] =
      period === "DAILY"
        ? [
            ["DB 연결(tag/mes/ops)", "OK", "3/3 정상"],
            ["RabbitMQ 큐 적체", "OK", "최대 적체 3건"],
            ["리더 하트비트", this.rnd() < 0.2 ? "WARN" : "OK", "RD-01~04 수신"],
            ["태그 저배터리(<30%)", lowBattery ? "WARN" : "OK", `${lowBattery}개`],
            ["ERP 연계 실패", failedIf ? "WARN" : "OK", `${failedIf}건`],
            ["미확인 알람", unacked > 20 ? "WARN" : "OK", `${unacked}건`],
          ]
        : [
            ["태그 배터리 교체 계획", lowBattery ? "WARN" : "OK", `교체 대상 ${lowBattery}개`],
            ["파티션 생성(tag_read_history)", "OK", "다음 주 파티션 생성 완료"],
            ["디스크 사용률", "OK", "41%"],
          ];
    for (const [checkItem, result, detail] of items) {
      this.inspections.push({
        id: ++this.ids.inspection,
        checkDate: date,
        period,
        checkItem,
        result,
        detail,
        createdAt: kstLocalDateTime(at),
      });
    }
  }
}

const globalForDemo = globalThis as unknown as { __sfDemoPlant?: DemoPlant };

export function getDemoPlant(): DemoPlant {
  if (!globalForDemo.__sfDemoPlant) {
    globalForDemo.__sfDemoPlant = new DemoPlant();
  }
  globalForDemo.__sfDemoPlant.start();
  return globalForDemo.__sfDemoPlant;
}
