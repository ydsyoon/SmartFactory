import "server-only";
import { serverConfig } from "./config";
import { handleDemoRequest } from "./demo/handlers";
import type { ServerSession } from "./session";

/** Server Component 에서 초기 스냅샷을 가져온다(실패하면 null → 클라이언트가 다시 조회). */
export async function coreFetch(session: ServerSession, path: string, query: Record<string, string> = {}): Promise<unknown> {
  const params = new URLSearchParams(query);
  if (serverConfig.mode === "demo") {
    const res = handleDemoRequest("GET", path, params, null, { username: session.claims.sub, roles: session.claims.roles });
    return res.status === 200 ? res.body : null;
  }
  try {
    const qs = params.toString();
    const res = await fetch(`${serverConfig.coreApiUrl}${path}${qs ? `?${qs}` : ""}`, {
      headers: { authorization: `Bearer ${session.token}`, accept: "application/json" },
      cache: "no-store",
      signal: AbortSignal.timeout(3000),
    });
    return res.ok ? await res.json() : null;
  } catch {
    return null;
  }
}
