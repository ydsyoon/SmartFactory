import type { z } from "zod";

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

async function toApiError(res: Response): Promise<ApiError> {
  let message = `요청 실패(${res.status})`;
  try {
    const body = (await res.json()) as { detail?: string; title?: string; message?: string };
    message = body.detail ?? body.message ?? body.title ?? message;
  } catch {
    /* 본문 없음 */
  }
  if (res.status === 401 && typeof window !== "undefined" && !window.location.pathname.startsWith("/login")) {
    const next = encodeURIComponent(window.location.pathname + window.location.search);
    // 세션 만료: 클라이언트 상태를 모두 버리도록 전체 페이지 이동
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination
    window.location.assign(`/login?next=${next}`);
  }
  return new ApiError(res.status, message);
}

type Query = Record<string, string | number | null | undefined>;

function buildUrl(path: string, query?: Query): string {
  const params = new URLSearchParams();
  for (const [k, v] of Object.entries(query ?? {})) if (v != null && v !== "") params.set(k, String(v));
  const qs = params.toString();
  return `/api/core/${path.replace(/^\//, "")}${qs ? `?${qs}` : ""}`;
}

/** BFF(/api/core/*) 를 통해 core-api 를 호출하고 응답을 Zod 로 검증한다. */
export async function apiGet<S extends z.ZodType>(path: string, schema: S, query?: Query): Promise<z.output<S>> {
  const res = await fetch(buildUrl(path, query), { headers: { accept: "application/json" }, cache: "no-store" });
  if (!res.ok) throw await toApiError(res);
  return schema.parse(await res.json());
}

export async function apiSend<T = undefined>(
  method: "POST" | "PATCH" | "DELETE",
  path: string,
  options: { body?: unknown; query?: Query; schema?: z.ZodType<T> } = {},
): Promise<T | undefined> {
  const res = await fetch(buildUrl(path, options.query), {
    method,
    headers: { accept: "application/json", ...(options.body !== undefined ? { "content-type": "application/json" } : {}) },
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
  });
  if (!res.ok) throw await toApiError(res);
  if (!options.schema || res.status === 204 || res.status === 202) return undefined;
  return options.schema.parse(await res.json());
}
