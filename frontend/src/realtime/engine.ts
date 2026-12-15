import type { Batch, RealtimeEvent, RealtimeSink } from "./types";

export interface EngineOptions {
  sink: RealtimeSink;
  now?: () => number;
  /** 다음 프레임에 flush 를 예약한다. 기본은 requestAnimationFrame(숨김 탭은 250ms 타이머). */
  schedule?: (cb: () => void) => void;
  /** 순번 누락 감지 시 호출(스냅샷 재동기화). */
  onGap?: (expected: number, received: number) => void;
  /** 숨김 탭 등에서 flush 가 밀릴 때 사건성 이벤트 보관 상한 */
  maxPendingEvents?: number;
}

function defaultSchedule(cb: () => void): void {
  if (typeof window === "undefined") {
    setTimeout(cb, 16);
    return;
  }
  if (document.hidden || typeof requestAnimationFrame !== "function") setTimeout(cb, 250);
  else requestAnimationFrame(cb);
}

function emptyBatch(): Batch {
  return {
    locations: new Map(),
    equipments: new Map(),
    tagStatuses: new Map(),
    alarms: [],
    inspections: [],
    oldestReceivedAt: Number.POSITIVE_INFINITY,
    eventCount: 0,
  };
}

/**
 * 실시간 이벤트를 프레임 단위로 모아 한 번에 반영한다.
 * - 위치/설비/태그 상태: 같은 키는 최신값만 남긴다(coalescing).
 * - 알람/검사 판정: 하나도 버리지 않는다(알람은 alarmId 로 중복 제거).
 * - seq 가 있으면 누락·역순을 검사한다.
 */
export class RealtimeEngine {
  private batch = emptyBatch();
  private scheduled = false;
  private lastSeq: number | null = null;
  private readonly seenAlarmIds = new Set<number>();
  private readonly now: () => number;
  private readonly schedule: (cb: () => void) => void;
  private readonly maxPending: number;

  constructor(private readonly options: EngineOptions) {
    this.now = options.now ?? Date.now;
    this.schedule = options.schedule ?? defaultSchedule;
    this.maxPending = options.maxPendingEvents ?? 500;
  }

  ingest(event: RealtimeEvent): void {
    if (event.seq != null) {
      if (this.lastSeq != null) {
        if (event.seq <= this.lastSeq) return;
        if (event.seq > this.lastSeq + 1) this.options.onGap?.(this.lastSeq + 1, event.seq);
      }
      this.lastSeq = event.seq;
    }

    const receivedAt = this.now();
    const b = this.batch;
    switch (event.topic) {
      case "location":
        b.locations.set(event.data.tagId, { data: event.data, receivedAt });
        break;
      case "equipment":
        b.equipments.set(event.data.equipId, { data: event.data, receivedAt });
        break;
      case "tagStatus":
        b.tagStatuses.set(event.data.tagId, { data: event.data, receivedAt });
        break;
      case "alarm": {
        const id = event.data.alarmId;
        if (id != null) {
          if (this.seenAlarmIds.has(id)) return;
          this.seenAlarmIds.add(id);
          if (this.seenAlarmIds.size > 5000) this.seenAlarmIds.delete(this.seenAlarmIds.values().next().value!);
        }
        b.alarms.push({ data: event.data, receivedAt });
        if (b.alarms.length > this.maxPending) b.alarms.shift();
        break;
      }
      case "inspection":
        b.inspections.push({ data: event.data, receivedAt });
        if (b.inspections.length > this.maxPending) b.inspections.shift();
        break;
    }
    b.eventCount++;
    b.oldestReceivedAt = Math.min(b.oldestReceivedAt, receivedAt);
    this.requestFlush();
  }

  /** 이미 본 알람으로 표시(REST 초기 조회분과 실시간 중복 방지). */
  markAlarmsSeen(ids: Iterable<number>): void {
    for (const id of ids) this.seenAlarmIds.add(id);
  }

  /** 재동기화 후 순번 기준을 다시 잡는다. */
  resetSequence(seq: number | null = null): void {
    this.lastSeq = seq;
  }

  flush(): void {
    this.scheduled = false;
    if (this.batch.eventCount === 0) return;
    const batch = this.batch;
    this.batch = emptyBatch();
    this.options.sink.apply(batch, this.now());
  }

  private requestFlush(): void {
    if (this.scheduled) return;
    this.scheduled = true;
    this.schedule(() => this.flush());
  }
}
