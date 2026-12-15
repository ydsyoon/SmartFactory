import "server-only";
import { cookies } from "next/headers";
import { SESSION_COOKIE, serverConfig } from "./config";
import { isExpired, readClaims, type TokenClaims } from "./token";

export interface ServerSession {
  token: string;
  claims: TokenClaims;
}

export async function getServerSession(): Promise<ServerSession | null> {
  const token = (await cookies()).get(SESSION_COOKIE)?.value;
  if (!token) return null;
  const claims = readClaims(token);
  if (!claims || isExpired(claims)) return null;
  return { token, claims };
}

export function sessionCookieOptions(maxAgeSeconds: number) {
  return {
    httpOnly: true,
    sameSite: "strict" as const,
    secure: serverConfig.secureCookie,
    path: "/",
    maxAge: maxAgeSeconds,
  };
}

export function problemJson(status: number, detail: string): Response {
  return Response.json({ type: "about:blank", title: "Error", status, detail }, {
    status,
    headers: { "content-type": "application/problem+json" },
  });
}
