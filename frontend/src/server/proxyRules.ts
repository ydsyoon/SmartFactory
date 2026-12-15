export type Upstream = "core" | "batch";

export interface ProxyTarget {
  upstream: Upstream;
  path: string;
}

/** BFF 가 중계를 허용하는 core-api 리소스(열린 프록시 방지). */
const CORE_RESOURCES = new Set([
  "tags",
  "vehicles",
  "work-orders",
  "process-results",
  "defects",
  "inventories",
  "kpi",
  "equipments",
  "interfaces",
  "inspections",
  "alarms",
]);

const SEGMENT = /^[A-Za-z0-9_.-]+$/;

/**
 * /api/core/{...segments} 요청을 업스트림 경로로 변환한다. 허용되지 않으면 null.
 * - 점검 수동 실행(POST inspections/run)만 batch-monitor 로 보낸다.
 */
export function resolveProxyTarget(method: string, segments: readonly string[]): ProxyTarget | null {
  if (segments.length === 0 || segments.length > 4) return null;
  if (!segments.every((s) => SEGMENT.test(s) && s !== "." && s !== "..")) return null;
  const [resource] = segments as [string, ...string[]];
  if (!CORE_RESOURCES.has(resource)) return null;
  if (method === "POST" && resource === "inspections" && segments[1] === "run" && segments.length === 2) {
    return { upstream: "batch", path: "/api/inspections/run" };
  }
  return { upstream: "core", path: `/api/${segments.join("/")}` };
}

/** 업스트림으로 넘길 쿼리 파라미터만 남긴다. */
export function sanitizeQuery(params: URLSearchParams): URLSearchParams {
  const out = new URLSearchParams();
  for (const [k, v] of params) {
    if (/^[A-Za-z]{1,20}$/.test(k) && v.length <= 64) out.append(k, v);
  }
  return out;
}
