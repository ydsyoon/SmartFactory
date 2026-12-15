"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useStore } from "jotai";
import { useEffect, type ReactNode } from "react";
import { ConnectionManager } from "./connection";
import { RealtimeEngine } from "./engine";
import { connectionAtom, JotaiSink, nowAtom } from "./store";
import { PollingTransport } from "./transports/polling";
import { SseTransport } from "./transports/sse";
import { StompTransport } from "./transports/stomp";

function throttle(fn: () => void, ms: number): () => void {
  let last = 0;
  let timer: ReturnType<typeof setTimeout> | null = null;
  return () => {
    const wait = last + ms - Date.now();
    if (wait <= 0) {
      last = Date.now();
      fn();
    } else if (!timer) {
      timer = setTimeout(() => {
        timer = null;
        last = Date.now();
        fn();
      }, wait);
    }
  };
}

/** 실시간 연결 수명주기. 이벤트 → 엔진(프레임 병합) → Jotai atom, 그리고 관련 REST 캐시 무효화. */
export function RealtimeProvider({ mode, children }: { mode: "live" | "demo"; children: ReactNode }) {
  const store = useStore();
  const queryClient = useQueryClient();

  useEffect(() => {
    const refreshKpi = throttle(() => {
      void queryClient.invalidateQueries({ queryKey: ["kpi"] });
      void queryClient.invalidateQueries({ queryKey: ["defects"] });
      void queryClient.invalidateQueries({ queryKey: ["process-results"] });
    }, 5000);
    const refreshAlarms = throttle(() => void queryClient.invalidateQueries({ queryKey: ["alarms"] }), 3000);

    const resync = () => {
      engine.resetSequence(null);
      void queryClient.invalidateQueries({ queryKey: ["equipments"] });
      void queryClient.invalidateQueries({ queryKey: ["alarms"] });
      void queryClient.invalidateQueries({ queryKey: ["tags"] });
    };

    const sink = new JotaiSink(store, (batch) => {
      if (batch.inspections.length) refreshKpi();
      if (batch.alarms.length) refreshAlarms();
    });
    const engine = new RealtimeEngine({ sink, onGap: resync });
    const polling = new PollingTransport();
    const manager = new ConnectionManager({
      primary: mode === "demo" ? new SseTransport() : new StompTransport(),
      fallback: polling,
      onEvent: (event) => {
        if (event.topic === "equipment" && event.data.counter) polling.rememberCounter(event.data.equipId, event.data.counter);
        engine.ingest(event);
      },
      onState: (state, transport) => store.set(connectionAtom, (prev) => ({ ...prev, state, transport })),
      onResync: resync,
    });

    store.set(nowAtom, Date.now());
    const clock = setInterval(() => store.set(nowAtom, Date.now()), 1000);
    manager.start();
    return () => {
      clearInterval(clock);
      manager.stop();
    };
  }, [mode, queryClient, store]);

  return <>{children}</>;
}
