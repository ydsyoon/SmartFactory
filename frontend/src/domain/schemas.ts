import { z } from "zod";
import { normalizeZoneId } from "./factory";

/** core-api 응답/STOMP 메시지 스키마. 문서/인터페이스정의서.md IF-09, IF-10 과 1:1 대응한다. */

const num = z.union([z.number(), z.string()]).transform(Number);
const nullableStr = z.string().nullable().optional().transform((v) => v ?? null);
const zoneId = nullableStr.transform(normalizeZoneId);

export const LocationMessage = z.object({
  tagId: z.string(),
  vin: nullableStr,
  x: num,
  y: num,
  zoneId,
  readAt: z.string(),
});
export type LocationMessage = z.output<typeof LocationMessage>;

export type EquipmentStatus = "RUN" | "STOP" | "ALARM" | "UNKNOWN";

const equipmentStatus = z.string().transform((s): EquipmentStatus =>
  s === "RUN" || s === "STOP" || s === "ALARM" ? s : "UNKNOWN",
);

export const EquipmentMessage = z.object({
  equipId: z.string(),
  status: equipmentStatus,
  counter: num,
  collectedAt: z.string(),
});
export type EquipmentMessage = z.output<typeof EquipmentMessage>;

export const JudgeMessage = z.object({
  vin: z.string(),
  result: z.enum(["OK", "NG"]),
  defectCode: nullableStr,
  terminalId: nullableStr,
  judgedAt: z.string(),
});
export type JudgeMessage = z.output<typeof JudgeMessage>;

export type AlarmLevel = "CRITICAL" | "WARN" | "INFO";
const alarmLevel = z.string().transform((l): AlarmLevel => (l === "CRITICAL" || l === "WARN" ? l : "INFO"));

export const AlarmMessage = z.object({
  alarmId: z.number().nullable().optional().transform((v) => v ?? null),
  level: alarmLevel,
  source: z.string(),
  message: z.string(),
  ackYn: z.string().optional(),
  createdAt: z.string().optional(),
});
export type AlarmMessage = z.output<typeof AlarmMessage>;

export const TagStatusMessage = z.object({
  tagId: z.string(),
  battery: num,
  temperature: num,
  measuredAt: z.string(),
});
export type TagStatusMessage = z.output<typeof TagStatusMessage>;

// ---- REST ----

export const EquipmentView = z.object({
  equipId: z.string(),
  processCode: z.string(),
  plcIp: nullableStr,
  status: equipmentStatus,
});
export type EquipmentView = z.output<typeof EquipmentView>;

export const Alarm = z.object({
  alarmId: z.number(),
  level: alarmLevel,
  source: z.string(),
  message: z.string(),
  ackYn: z.string(),
  createdAt: z.string(),
});
export type Alarm = z.output<typeof Alarm>;

export const TagView = z.object({
  tagId: z.string(),
  tagType: z.string(),
  battery: z.number().nullable(),
  status: z.string(),
  lastSeenAt: nullableStr,
  vin: nullableStr,
});
export type TagView = z.output<typeof TagView>;

export const VehicleLocation = z.object({
  vin: z.string(),
  model: nullableStr,
  currentZoneId: zoneId,
  x: num.nullable().optional(),
  y: num.nullable().optional(),
  readAt: nullableStr,
});
export type VehicleLocation = z.output<typeof VehicleLocation>;

export const WorkOrder = z.object({
  woNo: z.string(),
  vin: z.string(),
  model: z.string(),
  planDate: z.string(),
  status: z.string(),
});
export type WorkOrder = z.output<typeof WorkOrder>;

export const ProcessResult = z.object({
  id: z.number(),
  woNo: z.string(),
  vin: z.string(),
  processCode: z.string(),
  inTime: nullableStr,
  outTime: nullableStr,
  result: nullableStr,
});
export type ProcessResult = z.output<typeof ProcessResult>;

export const Defect = z.object({
  defectId: z.number(),
  woNo: z.string(),
  vin: z.string(),
  processCode: z.string(),
  defectCode: z.string(),
  terminalId: nullableStr,
  status: z.enum(["OPEN", "REPAIRED"]),
  detectedAt: z.string(),
  repairedAt: nullableStr,
});
export type Defect = z.output<typeof Defect>;

export const Inventory = z.object({
  locationCode: z.string(),
  vin: z.string(),
  qty: z.number(),
  updatedAt: z.string(),
});
export type Inventory = z.output<typeof Inventory>;

export const DwellStat = z.object({
  processCode: z.string(),
  count: z.number(),
  avgSeconds: z.number(),
  p95Seconds: z.number(),
  maxSeconds: z.number(),
});
export type DwellStat = z.output<typeof DwellStat>;

export const QualityKpi = z.object({
  inspected: z.number(),
  ngCount: z.number(),
  ngRate: z.number(),
  firstPassVehicles: z.number(),
  firstPassYield: z.number(),
  defects: z.number(),
  repaired: z.number(),
  avgRepairMinutes: z.number(),
  defectsByCode: z.record(z.string(), z.number()),
});
export type QualityKpi = z.output<typeof QualityKpi>;

export const IfMessageLog = z.object({
  ifId: z.number(),
  direction: z.string(),
  targetSystem: z.string(),
  payload: nullableStr,
  status: z.string(),
  retryCnt: z.number().nullable(),
  errorMessage: nullableStr,
  createdAt: z.string(),
});
export type IfMessageLog = z.output<typeof IfMessageLog>;

export const InspectionResult = z.object({
  id: z.number(),
  checkDate: z.string(),
  period: z.string(),
  checkItem: z.string(),
  result: z.string(),
  detail: nullableStr,
  createdAt: z.string(),
});
export type InspectionResult = z.output<typeof InspectionResult>;

export const JudgeOutcome = z.object({
  woNo: z.string(),
  processResultId: z.number().nullable(),
  defectId: z.number().nullable(),
  duplicate: z.boolean(),
});
export type JudgeOutcome = z.output<typeof JudgeOutcome>;

export const Session = z.object({
  username: z.string(),
  roles: z.array(z.string()),
  expiresAt: z.number(),
  mode: z.enum(["live", "demo"]),
});
export type Session = z.output<typeof Session>;
