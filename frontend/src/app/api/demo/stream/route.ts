import { serverConfig } from "@/server/config";
import { getDemoPlant, type DemoEvent } from "@/server/demo/plant";
import { getServerSession, problemJson } from "@/server/session";

export const dynamic = "force-dynamic";
export const runtime = "nodejs";

/**
 * 데모 실시간 스트림(SSE). id 가 전역 순번(seq)이라 EventSource 가 재연결 시 Last-Event-ID 로
 * 놓친 이벤트를 이어 받는다. 버퍼에서 밀려나면 resync 이벤트로 스냅샷 재조회를 요청한다.
 */
export async function GET(request: Request) {
  if (serverConfig.mode !== "demo") return problemJson(404, "데모 모드에서만 사용할 수 있습니다.");
  const session = await getServerSession();
  if (!session) return problemJson(401, "로그인이 필요합니다.");

  const plant = getDemoPlant();
  const url = new URL(request.url);
  const lastId = Number(request.headers.get("last-event-id") ?? url.searchParams.get("since") ?? NaN);
  const encoder = new TextEncoder();

  let cleanup = () => {};
  const stream = new ReadableStream<Uint8Array>({
    start(controller) {
      const send = (text: string) => {
        try {
          controller.enqueue(encoder.encode(text));
        } catch {
          cleanup();
        }
      };
      const write = (e: DemoEvent) => send(`id: ${e.seq}\nevent: ${e.topic}\ndata: ${JSON.stringify(e.data)}\n\n`);

      send("retry: 2000\n\n");
      if (Number.isFinite(lastId)) {
        const missed = plant.eventsSince(lastId);
        if (missed) missed.forEach(write);
        else send(`id: ${plant.lastSeq}\nevent: resync\ndata: {}\n\n`);
      } else {
        send(`id: ${plant.lastSeq}\nevent: hello\ndata: {}\n\n`);
      }
      const unsubscribe = plant.subscribe(write);
      const heartbeat = setInterval(() => send(": ping\n\n"), 15_000);
      cleanup = () => {
        unsubscribe();
        clearInterval(heartbeat);
      };
      request.signal.addEventListener("abort", () => {
        cleanup();
        try {
          controller.close();
        } catch {
          /* already closed */
        }
      });
    },
    cancel() {
      cleanup();
    },
  });

  return new Response(stream, {
    headers: {
      "content-type": "text/event-stream; charset=utf-8",
      "cache-control": "no-store, no-transform",
      connection: "keep-alive",
      "x-accel-buffering": "no",
    },
  });
}
