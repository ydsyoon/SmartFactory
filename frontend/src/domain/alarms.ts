import type { AlarmLevel } from "./schemas";

/** ISA-18.2 기반 알람 우선순위. 숫자가 작을수록 높다. */
export type AlarmPriority = 1 | 2 | 3;

export function priorityOf(level: AlarmLevel, source: string): AlarmPriority {
  if (level === "CRITICAL") return 1;
  // 설비·PLC 발 경고는 생산 중단 가능성이 있어 한 단계 높인다.
  if (level === "WARN") return source.startsWith("EQ-") ? 1 : 2;
  return 3;
}

export const PRIORITY_LABEL: Record<AlarmPriority, string> = { 1: "긴급", 2: "주의", 3: "정보" };

export interface TimedAlarm {
  source: string;
  at: number;
}

/** 알람 폭주(flood): 10분 창에서 10건 초과(ISA-18.2 권고 기준). */
export function isFlood(alarms: readonly TimedAlarm[], now: number, windowMs = 600_000, limit = 10): boolean {
  return alarms.filter((a) => now - a.at <= windowMs).length > limit;
}

export interface AlarmGroup<T> {
  source: string;
  items: T[];
  latestAt: number;
}

/** 같은 발생원의 연속 알람을 묶어 원인 단위로 보여준다(최신 그룹 먼저). */
export function groupBySource<T extends TimedAlarm>(alarms: readonly T[]): AlarmGroup<T>[] {
  const groups = new Map<string, AlarmGroup<T>>();
  for (const a of alarms) {
    const g = groups.get(a.source);
    if (g) {
      g.items.push(a);
      g.latestAt = Math.max(g.latestAt, a.at);
    } else {
      groups.set(a.source, { source: a.source, items: [a], latestAt: a.at });
    }
  }
  return [...groups.values()].sort((a, b) => b.latestAt - a.latestAt);
}

/** 보류(shelving) 만료 정리: 만료된 항목을 제거한 새 맵을 반환한다. */
export function pruneShelved(shelved: Readonly<Record<string, number>>, now: number): Record<string, number> {
  return Object.fromEntries(Object.entries(shelved).filter(([, until]) => until > now));
}
