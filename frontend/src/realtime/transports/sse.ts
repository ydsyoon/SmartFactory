import { decodeEvent, type Topic, type Transport, type TransportHandlers } from "../types";

const TOPICS: Topic[] = ["location", "equipment", "inspection", "alarm", "tagStatus"];

/** 데모 모드 SSE. EventSource 가 Last-Event-ID 로 자동 이어받기·재연결한다. */
export class SseTransport implements Transport {
  readonly name = "sse" as const;
  private source: EventSource | null = null;

  constructor(private readonly url = "/api/demo/stream") {}

  start(handlers: TransportHandlers): void {
    const source = new EventSource(this.url);
    this.source = source;
    source.onopen = () => handlers.onOpen();
    source.onerror = () => handlers.onClose("error");
    source.addEventListener("resync", () => handlers.onResync?.());
    for (const topic of TOPICS) {
      source.addEventListener(topic, (e) => {
        const message = e as MessageEvent<string>;
        try {
          const seq = Number(message.lastEventId);
          const event = decodeEvent(topic, JSON.parse(message.data), Number.isFinite(seq) ? seq : undefined);
          if (event) handlers.onEvent(event);
        } catch {
          /* 잘못된 JSON 은 무시 */
        }
      });
    }
  }

  stop(): void {
    this.source?.close();
    this.source = null;
  }
}
