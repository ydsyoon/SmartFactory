import { z } from "zod";
import { Alarm, EquipmentView } from "@/domain/schemas";
import type { Transport, TransportHandlers } from "../types";

type Fetcher = (path: string) => Promise<unknown>;

const defaultFetcher: Fetcher = async (path) => {
  const res = await fetch(`/api/core/${path}`, { cache: "no-store" });
  if (!res.ok) throw new Error(`${path} ${res.status}`);
  return res.json();
};

/**
 * WebSocket 장애 시 대체 전송. REST 로 설비 상태와 미확인 알람을 주기적으로 가져온다.
 * 차량 위치는 REST 일괄 조회가 없어 갱신되지 않으며, 화면은 데이터 나이(지연/끊김)로 이를 표시한다.
 */
export class PollingTransport implements Transport {
  readonly name = "polling" as const;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private stopped = true;
  private counters = new Map<string, number>();

  constructor(
    private readonly intervalMs = 3000,
    private readonly fetcher: Fetcher = defaultFetcher,
  ) {}

  start(handlers: TransportHandlers): void {
    this.stopped = false;
    let opened = false;
    const poll = async () => {
      if (this.stopped) return;
      try {
        const [equipments, alarms] = await Promise.all([
          this.fetcher("equipments/status").then((d) => z.array(EquipmentView).parse(d)),
          this.fetcher("alarms?ackYn=N&limit=50").then((d) => z.array(Alarm).parse(d)),
        ]);
        if (this.stopped) return;
        if (!opened) {
          opened = true;
          handlers.onOpen();
        }
        const now = new Date().toISOString();
        for (const e of equipments) {
          handlers.onEvent({
            topic: "equipment",
            data: { equipId: e.equipId, status: e.status, counter: this.counters.get(e.equipId) ?? 0, collectedAt: now },
          });
        }
        for (const a of [...alarms].reverse()) {
          handlers.onEvent({
            topic: "alarm",
            data: { alarmId: a.alarmId, level: a.level, source: a.source, message: a.message, createdAt: a.createdAt },
          });
        }
      } catch {
        if (opened) handlers.onClose("poll-failed");
        opened = false;
      }
      if (!this.stopped) this.timer = setTimeout(poll, this.intervalMs);
    };
    void poll();
  }

  /** 마지막으로 본 생산 카운터를 유지해 Polling 중에도 값이 0으로 떨어지지 않게 한다. */
  rememberCounter(equipId: string, counter: number): void {
    this.counters.set(equipId, counter);
  }

  stop(): void {
    this.stopped = true;
    if (this.timer) clearTimeout(this.timer);
    this.timer = null;
  }
}
