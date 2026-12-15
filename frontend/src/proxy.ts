import { NextResponse, type NextRequest } from "next/server";

const SESSION_COOKIE = "sf_session";
const PUBLIC_PATHS = ["/login", "/api/session"];

/** 인증 게이트: 세션 쿠키가 없으면 화면은 /login 으로, API 는 401 로 응답한다. 권한 검증은 core-api 가 수행한다. */
export function proxy(request: NextRequest) {
  const { pathname, search } = request.nextUrl;
  if (PUBLIC_PATHS.some((p) => pathname === p || pathname.startsWith(`${p}/`))) return NextResponse.next();
  if (request.cookies.has(SESSION_COOKIE)) return NextResponse.next();

  if (pathname.startsWith("/api/")) {
    return NextResponse.json(
      { type: "about:blank", title: "Unauthorized", status: 401, detail: "로그인이 필요합니다." },
      { status: 401 },
    );
  }
  const login = new URL("/login", request.url);
  if (pathname !== "/") login.searchParams.set("next", `${pathname}${search}`);
  return NextResponse.redirect(login);
}

export const config = {
  matcher: ["/((?!_next/static|_next/image|favicon.ico|.*\\.(?:svg|png|ico|webmanifest|js)$).*)"],
};
