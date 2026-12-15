export interface TokenClaims {
  sub: string;
  roles: string[];
  exp: number;
}

function base64UrlDecode(input: string): string {
  const padded = input.replace(/-/g, "+").replace(/_/g, "/").padEnd(Math.ceil(input.length / 4) * 4, "=");
  return Buffer.from(padded, "base64").toString("utf8");
}

/**
 * JWT 페이로드를 읽는다(서명 검증은 core-api 가 매 요청마다 수행).
 * BFF 는 화면 표시와 만료 판단에만 사용하므로 검증 없이 읽어도 권한 상승이 생기지 않는다.
 */
export function readClaims(token: string): TokenClaims | null {
  const parts = token.split(".");
  if (parts.length !== 3 || !parts[1]) return null;
  try {
    const payload = JSON.parse(base64UrlDecode(parts[1])) as Record<string, unknown>;
    const sub = typeof payload.sub === "string" ? payload.sub : null;
    const exp = typeof payload.exp === "number" ? payload.exp : null;
    const roles = Array.isArray(payload.roles)
      ? payload.roles.filter((r): r is string => typeof r === "string" && !r.startsWith("FACTOR_"))
      : [];
    if (!sub || !exp) return null;
    return { sub, roles, exp };
  } catch {
    return null;
  }
}

export function isExpired(claims: TokenClaims, nowMs = Date.now()): boolean {
  return claims.exp * 1000 <= nowMs;
}

/** 데모 모드용 서명 없는 토큰(core-api 로 전달되지 않는다). */
export function createDemoToken(sub: string, roles: string[], ttlSeconds: number, nowMs = Date.now()): string {
  const enc = (o: object) => Buffer.from(JSON.stringify(o)).toString("base64url");
  return `${enc({ alg: "none", typ: "JWT" })}.${enc({ sub, roles, exp: Math.floor(nowMs / 1000) + ttlSeconds })}.demo`;
}
