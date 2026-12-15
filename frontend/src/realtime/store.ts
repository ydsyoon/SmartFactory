import { atom, type createStore } from "jotai";
import { FACTORY_EXTENT } from "@/domain/factory";
import type { BatterySample } from "@/domain/prediction";
import type { AlarmMessage, EquipmentStatus, JudgeMessage } from "@/domain/schemas";
import type { Batch, ConnectionState, RealtimeSink, Transport } from "./types";

type Store = ReturnType<typeof createStore>;

export interface VehicleState {
  tagId: string;
  vin: string | null;
  x: number;
  y: number;
  zoneId: string | null;
  readAt: string;
  receivedAt: number;
}

export interface EquipmentState {
  equipId: string;
  status: EquipmentStatus;
  /** Polling 대체 중에는 카운터를 알 수 없어 null 일 수 있다. */
  counter: number | null;
  collectedAt: string;
  receivedAt: number;
  transitions: { status: EquipmentStatus; at: number }[];
}

export interface TagLive {
  tagId: string;
  battery: number;
  temperature: number;
  measuredAt: string;
  receivedAt: number;
  samples: BatterySample[];
}

export interface AlarmEntry extends AlarmMessage {
  key: string;
  receivedAt: number;
}

export interface InspectionEntry extends JudgeMessage {
  receivedAt: number;
}

export interface ConnectionInfo {
  state: ConnectionState;
  transport: Transport["name"] | null;
  lastEventAt: number | null;
  /** 이벤트 수신부터 화면 반영까지 지연(ms), 최근 배치 기준 */
  latencyMs: number | null;
  eventsPerSec: number;
}

export const HEAT_CELL = 5;
export const HEAT_COLS = Math.ceil((FACTORY_EXTENT.maxX - FACTORY_EXTENT.minX) / HEAT_CELL);
export const HEAT_ROWS = Math.ceil((FACTORY_EXTENT.maxY - FACTORY_EXTENT.minY) / HEAT_CELL);

export const vehiclesAtom = atom<Record<string, VehicleState>>({});
export const equipmentsAtom = atom<Record<string, EquipmentState>>({});
export const tagLiveAtom = atom<Record<string, TagLive>>({});
export const alarmFeedAtom = atom<AlarmEntry[]>([]);
export const inspectionFeedAtom = atom<InspectionEntry[]>([]);
export const ngVinsAtom = atom<Record<string, true>>({});
export const heatAtom = atom<number[]>(new Array<number>(HEAT_COLS * HEAT_ROWS).fill(0));
export const connectionAtom = atom<ConnectionInfo>({
  state: "idle",
  transport: null,
  lastEventAt: null,
  latencyMs: null,
  eventsPerSec: 0,
});
/** 1초마다 갱신되는 시계(데이터 나이 표시용) */
export const nowAtom = atom<number>(0);
/** 2D 맵·3D 트윈·추적 화면이 공유하는 선택 차량 */
export const selectedVinAtom = atom<string | null>(null);

const FEED_ALARMS = 300;
const FEED_INSPECTIONS = 200;
const VEHICLE_EXPIRE_MS = 120_000;
const TRANSITIONS = 50;
const BATTERY_SAMPLES = 120;

/** 엔진 배치를 Jotai atom 에 반영한다. 배치당 atom 마다 한 번만 set 한다. */
export class JotaiSink implements RealtimeSink {
  private windowStart = 0;
  private windowCount = 0;
  private alarmSerial = 0;
  private lastPrune = 0;

  constructor(
    private readonly store: Store,
    private readonly onBatch?: (batch: Batch) => void,
  ) {}

  apply(batch: Batch, now: number): void {
    const { store } = this;

    if (batch.locations.size || now - this.lastPrune > 5000) {
      this.lastPrune = now;
      store.set(vehiclesAtom, (prev) => {
        const next: Record<string, VehicleState> = {};
        for (const [k, v] of Object.entries(prev)) if (now - v.receivedAt < VEHICLE_EXPIRE_MS) next[k] = v;
        for (const [tagId, { data, receivedAt }] of batch.locations) {
          next[tagId] = { tagId, vin: data.vin, x: data.x, y: data.y, zoneId: data.zoneId, readAt: data.readAt, receivedAt };
        }
        return next;
      });
    }

    if (batch.locations.size) {
      store.set(heatAtom, (prev) => {
        const next = prev.slice();
        for (const { data } of batch.locations.values()) {
          const col = Math.floor((data.x - FACTORY_EXTENT.minX) / HEAT_CELL);
          const row = Math.floor((data.y - FACTORY_EXTENT.minY) / HEAT_CELL);
          if (col >= 0 && col < HEAT_COLS && row >= 0 && row < HEAT_ROWS) next[row * HEAT_COLS + col]! += 1;
        }
        return next;
      });
    }

    if (batch.equipments.size) {
      store.set(equipmentsAtom, (prev) => {
        const next = { ...prev };
        for (const [equipId, { data, receivedAt }] of batch.equipments) {
          const before = prev[equipId];
          let transitions = before?.transitions ?? [];
          if (!before || before.status !== data.status) {
            transitions = [...transitions, { status: data.status, at: receivedAt }].slice(-TRANSITIONS);
          }
          // Polling 은 카운터를 모르므로 0 이면 이전 값을 유지한다.
          const counter = data.counter || before?.counter || null;
          next[equipId] = { equipId, status: data.status, counter, collectedAt: data.collectedAt, receivedAt, transitions };
        }
        return next;
      });
    }

    if (batch.tagStatuses.size) {
      store.set(tagLiveAtom, (prev) => {
        const next = { ...prev };
        for (const [tagId, { data, receivedAt }] of batch.tagStatuses) {
          const at = Date.parse(data.measuredAt) || receivedAt;
          const samples = [...(prev[tagId]?.samples ?? []), { at, battery: data.battery }].slice(-BATTERY_SAMPLES);
          next[tagId] = { tagId, battery: data.battery, temperature: data.temperature, measuredAt: data.measuredAt, receivedAt, samples };
        }
        return next;
      });
    }

    if (batch.alarms.length) {
      const entries = batch.alarms
        .map(({ data, receivedAt }) => ({ ...data, receivedAt, key: data.alarmId != null ? `a${data.alarmId}` : `l${++this.alarmSerial}` }))
        .reverse();
      store.set(alarmFeedAtom, (prev) => [...entries, ...prev].slice(0, FEED_ALARMS));
    }

    if (batch.inspections.length) {
      const entries = batch.inspections.map(({ data, receivedAt }) => ({ ...data, receivedAt })).reverse();
      store.set(inspectionFeedAtom, (prev) => [...entries, ...prev].slice(0, FEED_INSPECTIONS));
      store.set(ngVinsAtom, (prev) => {
        const next = { ...prev };
        for (const { data } of batch.inspections) {
          if (data.result === "NG") next[data.vin] = true;
          else delete next[data.vin];
        }
        return next;
      });
    }

    if (now - this.windowStart >= 1000) {
      const elapsed = Math.max(1, now - this.windowStart);
      const rate = this.windowStart ? Math.round((this.windowCount * 1000) / elapsed) : batch.eventCount;
      this.windowStart = now;
      this.windowCount = 0;
      store.set(connectionAtom, (prev) => ({ ...prev, eventsPerSec: rate }));
    }
    this.windowCount += batch.eventCount;
    store.set(connectionAtom, (prev) => ({
      ...prev,
      lastEventAt: now,
      latencyMs: Number.isFinite(batch.oldestReceivedAt) ? Math.max(0, now - batch.oldestReceivedAt) : prev.latencyMs,
    }));

    this.onBatch?.(batch);
  }
}
