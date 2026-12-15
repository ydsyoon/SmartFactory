"use client";

import { useAtomValue } from "jotai";
import { Badge, type Tone } from "@/design-system";
import { connectionAtom } from "@/realtime/store";

const STATE: Record<string, { label: string; tone: Tone }> = {
  idle: { label: "대기", tone: "offline" },
  connecting: { label: "연결 중", tone: "caution" },
  live: { label: "실시간", tone: "ok" },
  polling: { label: "Polling 대체", tone: "warning" },
  offline: { label: "끊김", tone: "critical" },
};

const TRANSPORT: Record<string, string> = { stomp: "WebSocket", sse: "SSE(데모)", polling: "REST Polling" };

export function ConnectionStatus() {
  const c = useAtomValue(connectionAtom);
  const s = STATE[c.state] ?? STATE.idle!;
  return (
    <div className="flex items-center gap-2 text-xs" data-testid="connection-status" data-state={c.state}>
      <Badge tone={s.tone}>
        <span aria-hidden>{c.state === "live" ? "●" : c.state === "offline" ? "✕" : "◐"}</span>
        {s.label}
      </Badge>
      {c.transport && <span className="text-muted">{TRANSPORT[c.transport]}</span>}
      {c.state === "live" && (
        <span className="hidden text-muted md:inline" title="이벤트 수신부터 화면 반영까지(최근 배치)">
          반영 {c.latencyMs ?? "-"}ms · {c.eventsPerSec} ev/s
        </span>
      )}
    </div>
  );
}
