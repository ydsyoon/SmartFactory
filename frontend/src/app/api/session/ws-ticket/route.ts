import { serverConfig } from "@/server/config";
import { getServerSession, problemJson } from "@/server/session";

export const dynamic = "force-dynamic";

/**
 * STOMP CONNECT 용 자격 증명.
 * core-api 는 아직 단기 WebSocket 티켓을 발급하지 않으므로 세션 토큰을 그대로 돌려준다.
 * 응답은 캐시 금지이며 메모리에만 보관한다(frontend/README.md "설계 대비 범위").
 */
export async function GET() {
  const session = await getServerSession();
  if (!session) return problemJson(401, "로그인이 필요합니다.");
  if (serverConfig.mode === "demo") return problemJson(409, "데모 모드는 SSE 스트림을 사용합니다.");
  return Response.json(
    { url: serverConfig.wsUrl, token: session.token },
    { headers: { "cache-control": "no-store" } },
  );
}
