import type { DwellStat, QualityKpi } from "./schemas";

export function formatPercent(ratio: number | null | undefined, digits = 1): string {
  if (ratio == null || Number.isNaN(ratio)) return "-";
  return `${(ratio * 100).toFixed(digits)}%`;
}

export function formatDuration(seconds: number | null | undefined): string {
  if (seconds == null || Number.isNaN(seconds)) return "-";
  const s = Math.round(seconds);
  if (s < 60) return `${s}초`;
  const m = Math.floor(s / 60);
  const rest = s % 60;
  if (m < 60) return rest ? `${m}분 ${rest}초` : `${m}분`;
  const h = Math.floor(m / 60);
  return `${h}시간 ${m % 60}분`;
}

/** p95 체류시간이 공정 평균 p95의 1.5배 이상이거나 최댓값인 공정을 병목으로 본다. */
export function findBottleneck(stats: readonly DwellStat[]): string | null {
  const valid = stats.filter((s) => s.count > 0 && s.processCode !== "REPAIR");
  if (valid.length < 2) return null;
  const avg = valid.reduce((sum, s) => sum + s.p95Seconds, 0) / valid.length;
  const worst = valid.reduce((a, b) => (b.p95Seconds > a.p95Seconds ? b : a));
  return worst.p95Seconds >= avg * 1.5 ? worst.processCode : null;
}

export interface ParetoItem {
  code: string;
  count: number;
  cumulativeRatio: number;
}

/** 결함코드 파레토(건수 내림차순 + 누적 비율). */
export function pareto(defectsByCode: QualityKpi["defectsByCode"]): ParetoItem[] {
  const entries = Object.entries(defectsByCode)
    .filter(([, c]) => c > 0)
    .sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0]));
  const total = entries.reduce((sum, [, c]) => sum + c, 0);
  let acc = 0;
  return entries.map(([code, count]) => {
    acc += count;
    return { code, count, cumulativeRatio: total ? acc / total : 0 };
  });
}

export type Trend = "up" | "down" | "flat";

export function trendOf(current: number, previous: number | null | undefined, epsilon = 1e-9): Trend {
  if (previous == null) return "flat";
  if (current > previous + epsilon) return "up";
  if (current < previous - epsilon) return "down";
  return "flat";
}
