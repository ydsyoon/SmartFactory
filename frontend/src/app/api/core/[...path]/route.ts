import { serverConfig } from "@/server/config";
import { handleDemoRequest } from "@/server/demo/handlers";
import { resolveProxyTarget, sanitizeQuery } from "@/server/proxyRules";
import { getServerSession, problemJson } from "@/server/session";

export const dynamic = "force-dynamic";

type Context = { params: Promise<{ path: string[] }> };

const MAX_BODY = 64 * 1024;

async function handle(request: Request, { params }: Context): Promise<Response> {
  const session = await getServerSession();
  if (!session) return problemJson(401, "로그인이 필요합니다.");

  const { path } = await params;
  const method = request.method.toUpperCase();
  const target = resolveProxyTarget(method, path);
  if (!target) return problemJson(404, "허용되지 않은 API 경로입니다.");

  const url = new URL(request.url);
  const query = sanitizeQuery(url.searchParams);
  const raw = method === "GET" || method === "HEAD" ? null : await request.text();
  if (raw && raw.length > MAX_BODY) return problemJson(413, "요청 본문이 너무 큽니다.");

  if (serverConfig.mode === "demo") {
    let body: unknown = null;
    if (raw) {
      try {
        body = JSON.parse(raw);
      } catch {
        return problemJson(400, "JSON 형식 오류");
      }
    }
    const result = handleDemoRequest(method, target.path, query, body, {
      username: session.claims.sub,
      roles: session.claims.roles,
    });
    if (result.body === undefined) return new Response(null, { status: result.status });
    return Response.json(result.body, { status: result.status });
  }

  const base = target.upstream === "batch" ? serverConfig.batchApiUrl : serverConfig.coreApiUrl;
  const qs = query.toString();
  let upstream: Response;
  try {
    upstream = await fetch(`${base}${target.path}${qs ? `?${qs}` : ""}`, {
      method,
      headers: {
        authorization: `Bearer ${session.token}`,
        accept: "application/json",
        ...(raw ? { "content-type": "application/json" } : {}),
      },
      body: raw || undefined,
      cache: "no-store",
      signal: AbortSignal.timeout(10_000),
    });
  } catch {
    return problemJson(502, `${target.upstream === "batch" ? "batch-monitor" : "core-api"} 에 연결할 수 없습니다.`);
  }

  const headers = new Headers({ "cache-control": "no-store" });
  const contentType = upstream.headers.get("content-type");
  if (contentType) headers.set("content-type", contentType);
  return new Response(upstream.status === 204 ? null : upstream.body, { status: upstream.status, headers });
}

export const GET = handle;
export const POST = handle;
export const PATCH = handle;
export const DELETE = handle;
