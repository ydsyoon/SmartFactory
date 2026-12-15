"use client";

import clsx from "clsx";
import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { ApiError } from "@/api/client";
import { judgeRequest } from "@/api/queries";
import { DEFECT_CODES, isValidVin } from "@/domain/factory";
import { Button, inputClass } from "@/design-system";
import { ConnectionStatus } from "@/features/shell/ConnectionStatus";
import { useVehicleList } from "@/realtime/hooks";
import { enqueue, flushQueue, loadQueue, saveQueue, type QueuedJudge, type SendOutcome } from "./offlineQueue";

async function send(item: QueuedJudge): Promise<SendOutcome> {
  try {
    await judgeRequest({ vin: item.vin, result: item.result, defectCode: item.defectCode });
    return { status: "sent" };
  } catch (e) {
    if (e instanceof ApiError && e.status >= 400 && e.status < 500 && e.status !== 401) return { status: "rejected", reason: e.message };
    return { status: "retry" };
  }
}

/** 이벤트 핸들러에서만 호출한다. */
const timestamp = () => Date.now();

interface LogEntry {
  at: number;
  text: string;
  tone: "ok" | "critical" | "caution";
}

/** 현장 태블릿/PDA: 큰 터치 영역, 한 손 조작, 통신 장애 시 판정을 기기에 보관했다가 복구 후 전송. */
export function Terminal() {
  const vehicles = useVehicleList();
  const [vin, setVin] = useState("");
  const [ngMode, setNgMode] = useState(false);
  const [queue, setQueue] = useState<QueuedJudge[]>([]);
  const [log, setLog] = useState<LogEntry[]>([]);
  const [busy, setBusy] = useState(false);
  const candidates = vehicles.filter((v) => v.zoneId === "INSP" && v.vin).map((v) => v.vin!).sort();

  const addLog = useCallback((text: string, tone: LogEntry["tone"]) => setLog((l) => [{ at: Date.now(), text, tone }, ...l].slice(0, 20)), []);

  const flush = useCallback(async (current: QueuedJudge[]) => {
    if (!current.length) return current;
    const result = await flushQueue(current, send);
    result.sent.forEach((s) => addLog(`전송 완료(대기열): ${s.vin} ${s.result}`, "ok"));
    result.rejected.forEach((r) => addLog(`거부: ${r.item.vin} - ${r.reason}`, "critical"));
    saveQueue(result.remaining);
    setQueue(result.remaining);
    return result.remaining;
  }, [addLog]);

  useEffect(() => {
    const stored = loadQueue();
    // eslint-disable-next-line react-hooks/set-state-in-effect -- localStorage 는 마운트 후에만 읽을 수 있다
    setQueue(stored);
    const retry = () => void flush(loadQueue());
    window.addEventListener("online", retry);
    const timer = setInterval(retry, 15_000);
    return () => {
      window.removeEventListener("online", retry);
      clearInterval(timer);
    };
  }, [flush]);

  const submit = async (result: "OK" | "NG", defectCode?: string) => {
    const target = vin.trim().toUpperCase();
    if (!isValidVin(target)) {
      addLog("VIN 형식이 올바르지 않습니다(17자).", "critical");
      return;
    }
    setBusy(true);
    const item: QueuedJudge = { id: crypto.randomUUID(), vin: target, result, defectCode: defectCode ?? null, queuedAt: timestamp(), attempts: 0 };
    const outcome = navigator.onLine ? await send(item) : ({ status: "retry" } as const);
    if (outcome.status === "sent") addLog(`판정 전송: ${target} ${result}${defectCode ? ` (${defectCode})` : ""}`, "ok");
    else if (outcome.status === "rejected") addLog(`거부: ${target} - ${outcome.reason}`, "critical");
    else {
      const next = enqueue(loadQueue(), item, timestamp(), item.id);
      saveQueue(next);
      setQueue(next);
      addLog(`통신 장애: ${target} 판정을 기기에 보관했습니다(복구 후 자동 전송).`, "caution");
    }
    setVin("");
    setNgMode(false);
    setBusy(false);
  };

  return (
    <div className="mx-auto flex min-h-screen max-w-xl flex-col gap-4 p-4 text-lg">
      <header className="flex items-center justify-between">
        <div>
          <h1 className="text-xl font-bold">검사 판정 단말</h1>
          <ConnectionStatus />
        </div>
        <Link href="/" className="text-sm text-accent">
          콘솔로
        </Link>
      </header>

      <section aria-label="차량 선택" className="space-y-2">
        <input
          className={`${inputClass} w-full py-3 font-mono text-xl`}
          placeholder="VIN 입력 또는 아래에서 선택"
          value={vin}
          maxLength={17}
          onChange={(e) => setVin(e.target.value)}
          aria-label="VIN"
        />
        <div className="flex flex-wrap gap-2" data-testid="terminal-candidates">
          {candidates.map((c) => (
            <button
              key={c}
              type="button"
              onClick={() => setVin(c)}
              className={clsx("min-h-12 rounded border px-3 font-mono text-sm", vin === c ? "border-accent bg-accent text-white" : "border-border bg-surface")}
            >
              {c.slice(-6)}
            </button>
          ))}
          {candidates.length === 0 && <span className="text-sm text-muted">검사 구역에 차량이 없습니다.</span>}
        </div>
      </section>

      {!ngMode ? (
        <div className="grid grid-cols-2 gap-3">
          <Button size="lg" variant="primary" disabled={busy || !vin} onClick={() => submit("OK")} className="min-h-24 text-2xl">
            OK 합격
          </Button>
          <Button size="lg" variant="danger" disabled={busy || !vin} onClick={() => setNgMode(true)} className="min-h-24 text-2xl">
            NG 불합격
          </Button>
        </div>
      ) : (
        <section aria-label="결함코드 선택" className="space-y-2">
          <p className="text-base font-semibold text-critical">결함코드를 선택하세요</p>
          <div className="grid grid-cols-2 gap-3">
            {Object.entries(DEFECT_CODES).map(([code, name]) => (
              <Button key={code} size="lg" variant="danger" disabled={busy} onClick={() => submit("NG", code)} className="min-h-20">
                {code} {name}
              </Button>
            ))}
          </div>
          <Button size="lg" onClick={() => setNgMode(false)} className="w-full">
            취소
          </Button>
        </section>
      )}

      <section className="rounded border border-border bg-surface p-3 text-sm">
        <div className="mb-1 flex items-center justify-between">
          <b>전송 대기 {queue.length}건</b>
          <Button size="sm" disabled={!queue.length} onClick={() => void flush(queue)}>
            지금 전송
          </Button>
        </div>
        <ul className="space-y-0.5" data-testid="terminal-log">
          {log.map((l) => (
            <li key={l.at + l.text} className={l.tone === "ok" ? "text-ok" : l.tone === "critical" ? "text-critical" : "text-caution"}>
              {l.text}
            </li>
          ))}
        </ul>
      </section>
    </div>
  );
}
