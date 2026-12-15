import { cookies } from "next/headers";
import { z } from "zod";
import { SESSION_COOKIE, serverConfig } from "@/server/config";
import { getServerSession, problemJson, sessionCookieOptions } from "@/server/session";
import { createDemoToken, readClaims } from "@/server/token";

export const dynamic = "force-dynamic";

const LoginRequest = z.object({
  username: z.string().min(1).max(50),
  password: z.string().min(1).max(200),
});

const TokenResponse = z.object({ accessToken: z.string(), expiresIn: z.number() });

/** 현재 세션(토큰 자체는 노출하지 않는다). */
export async function GET() {
  const session = await getServerSession();
  if (!session) return problemJson(401, "로그인이 필요합니다.");
  return Response.json({
    username: session.claims.sub,
    roles: session.claims.roles,
    expiresAt: session.claims.exp * 1000,
    mode: serverConfig.mode,
  });
}

/** 로그인: core-api 토큰을 받아 httpOnly 쿠키로 보관한다(BFF 패턴). */
export async function POST(request: Request) {
  const parsed = LoginRequest.safeParse(await request.json().catch(() => null));
  if (!parsed.success) return problemJson(400, "아이디와 비밀번호를 입력하세요.");
  const { username, password } = parsed.data;

  let token: string;
  let expiresIn: number;
  if (serverConfig.mode === "demo") {
    const roles = username === "admin" ? ["ADMIN", "OPERATOR"] : username === "operator" ? ["OPERATOR"] : null;
    if (!roles || password !== "demo") return problemJson(401, "데모 계정은 admin/demo 또는 operator/demo 입니다.");
    expiresIn = 8 * 3600;
    token = createDemoToken(username, roles, expiresIn);
  } else {
    let res: Response;
    try {
      res = await fetch(`${serverConfig.coreApiUrl}/api/auth/token`, {
        method: "POST",
        headers: { "content-type": "application/json" },
        body: JSON.stringify({ username, password }),
        cache: "no-store",
      });
    } catch {
      return problemJson(502, "core-api 에 연결할 수 없습니다.");
    }
    if (res.status === 401 || res.status === 400) return problemJson(401, "아이디 또는 비밀번호가 올바르지 않습니다.");
    if (!res.ok) return problemJson(502, `core-api 오류(${res.status})`);
    const body = TokenResponse.safeParse(await res.json().catch(() => null));
    if (!body.success) return problemJson(502, "core-api 토큰 응답 형식 오류");
    token = body.data.accessToken;
    expiresIn = body.data.expiresIn;
  }

  const claims = readClaims(token);
  if (!claims) return problemJson(502, "토큰을 해석할 수 없습니다.");
  (await cookies()).set(SESSION_COOKIE, token, sessionCookieOptions(expiresIn));
  return Response.json({
    username: claims.sub,
    roles: claims.roles,
    expiresAt: claims.exp * 1000,
    mode: serverConfig.mode,
  });
}

export async function DELETE() {
  (await cookies()).delete(SESSION_COOKIE);
  return new Response(null, { status: 204 });
}
