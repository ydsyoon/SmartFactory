export type Freshness = "live" | "delayed" | "stale" | "none";

export interface FreshnessPolicy {
  /** 이 시간 이내면 LIVE */
  liveMs: number;
  /** 이 시간 이내면 지연, 넘으면 끊김(stale) */
  staleMs: number;
}

export const DEFAULT_FRESHNESS: FreshnessPolicy = { liveMs: 5_000, staleMs: 30_000 };
/** 태그 센서 상태(TS 전문)는 15초 주기라 한 주기 + 여유를 LIVE 로 본다. */
export const TAG_STATUS_FRESHNESS: FreshnessPolicy = { liveMs: 20_000, staleMs: 60_000 };

export function freshnessOf(lastAt: number | null | undefined, now: number, policy = DEFAULT_FRESHNESS): Freshness {
  if (lastAt == null) return "none";
  const age = Math.max(0, now - lastAt);
  if (age <= policy.liveMs) return "live";
  if (age <= policy.staleMs) return "delayed";
  return "stale";
}

export function formatAge(lastAt: number | null | undefined, now: number): string {
  if (lastAt == null) return "수신 없음";
  const s = Math.max(0, Math.floor((now - lastAt) / 1000));
  if (s < 60) return `${s}초 전`;
  const m = Math.floor(s / 60);
  if (m < 60) return `${m}분 전`;
  return `${Math.floor(m / 60)}시간 전`;
}

export function kstToday(now = new Date()): string {
  return new Intl.DateTimeFormat("sv-SE", { timeZone: "Asia/Seoul" }).format(now);
}

export function shiftDate(isoDate: string, days: number): string {
  const d = new Date(`${isoDate}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return "-";
  const d = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(iso) ? iso : `${iso}+09:00`);
  if (Number.isNaN(d.getTime())) return iso;
  return new Intl.DateTimeFormat("ko-KR", {
    timeZone: "Asia/Seoul",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
  }).format(d);
}
