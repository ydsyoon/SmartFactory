"use client";

import { useAtomValue } from "jotai";
import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { useQuality } from "@/api/queries";
import { PRIORITY_LABEL, priorityOf } from "@/domain/alarms";
import { zoneName } from "@/domain/factory";
import { formatPercent } from "@/domain/kpi";
import { kstToday } from "@/domain/time";
import { Badge, KpiTile, StatusLamp } from "@/design-system";
import { FactoryMap, MapLegend } from "@/factory-map";
import { ConnectionStatus } from "@/features/shell/ConnectionStatus";
import { useEquipmentRows, useMergedAlarms, useUnackedAlarmCount, useVehicleList } from "@/realtime/hooks";
import { inspectionFeedAtom, nowAtom } from "@/realtime/store";

const PANELS = ["현황", "품질", "설비·알람"] as const;
const ROTATE_MS = 15_000;

/** 관제실 대형 화면: 조작 없이 패널 자동 순환, 번인 방지를 위한 미세 화면 이동. */
export function Wall() {
  const [panel, setPanel] = useState(0);
  const [paused, setPaused] = useState(false);
  const now = useAtomValue(nowAtom);
  const vehicles = useVehicleList();
  const { rows } = useEquipmentRows();
  const { alarms } = useMergedAlarms(50);
  const quality = useQuality(kstToday());
  const feed = useAtomValue(inspectionFeedAtom);

  useEffect(() => {
    if (paused) return;
    const t = setInterval(() => setPanel((p) => (p + 1) % PANELS.length), ROTATE_MS);
    return () => clearInterval(t);
  }, [paused]);

  // 1분마다 최대 4px 이동(번인 방지)
  const shift = useMemo(() => {
    const step = Math.floor(now / 60_000) % 4;
    return [
      [0, 0],
      [4, 0],
      [4, 4],
      [0, 4],
    ][step]!;
  }, [now]);

  const unacked = alarms.filter((a) => !a.acked);
  const unackedCount = useUnackedAlarmCount();
  const q = quality.data;
  const byZone = vehicles.reduce<Record<string, number>>((m, v) => (v.zoneId ? { ...m, [v.zoneId]: (m[v.zoneId] ?? 0) + 1 } : m), {});

  return (
    <div className="min-h-screen p-6 text-xl" style={{ transform: `translate(${shift[0]}px, ${shift[1]}px)` }} data-testid="wall">
      <header className="mb-4 flex items-center justify-between">
        <div>
          <h1 className="text-3xl font-bold">SmartFactory 관제</h1>
          <ConnectionStatus />
        </div>
        <div className="flex items-center gap-4">
          <nav className="flex gap-2" aria-label="패널">
            {PANELS.map((p, i) => (
              <button key={p} type="button" onClick={() => setPanel(i)} className={`rounded px-3 py-1 text-base ${i === panel ? "bg-accent text-white" : "bg-surface-2"}`}>
                {p}
              </button>
            ))}
          </nav>
          <button type="button" className="text-base text-muted" onClick={() => setPaused((p) => !p)}>
            {paused ? "순환 재개" : "순환 일시정지"}
          </button>
          <span className="font-mono text-3xl" suppressHydrationWarning>
            {now ? new Date(now).toLocaleTimeString("ko-KR", { timeZone: "Asia/Seoul", hour12: false }) : ""}
          </span>
          <Link href="/" className="text-base text-accent">
            콘솔
          </Link>
        </div>
      </header>

      {panel === 0 && (
        <div className="space-y-4">
          <div className="grid grid-cols-4 gap-4">
            <KpiTile label="라인 내 차량" value={vehicles.length} unit="대" />
            <KpiTile label="설비 이상" value={rows.filter((r) => r.status !== "RUN").length} tone={rows.some((r) => r.status === "ALARM") ? "critical" : "normal"} />
            <KpiTile label="미확인 알람" value={`${unackedCount.count}${unackedCount.capped ? "+" : ""}`} tone={unackedCount.critical ? "critical" : unackedCount.count ? "caution" : "normal"} />
            <KpiTile label="NG율" value={q ? formatPercent(q.ngRate) : "-"} />
          </div>
          <FactoryMap height={480} />
          <div className="flex justify-between">
            <MapLegend />
            <div className="flex gap-4 text-base">
              {["BODY", "PAINT", "TRIM", "INSP", "REPAIR"].map((z) => (
                <span key={z}>
                  {zoneName(z)} <b>{byZone[z] ?? 0}</b>
                </span>
              ))}
            </div>
          </div>
        </div>
      )}

      {panel === 1 && (
        <div className="grid grid-cols-2 gap-6">
          <div className="grid grid-cols-2 gap-4">
            <KpiTile label="검사 수" value={q?.inspected ?? "-"} />
            <KpiTile label="NG율" value={q ? formatPercent(q.ngRate) : "-"} tone={q && q.ngRate > 0.3 ? "warning" : "normal"} />
            <KpiTile label="직행률" value={q ? formatPercent(q.firstPassYield) : "-"} />
            <KpiTile label="미결 결함" value={q ? q.defects - q.repaired : "-"} />
          </div>
          <ul className="space-y-2">
            {feed.slice(0, 10).map((i) => (
              <li key={`${i.vin}-${i.judgedAt}`} className="flex items-center gap-3">
                <Badge tone={i.result === "NG" ? "critical" : "normal"} className="text-lg">
                  {i.result === "NG" ? "▲ NG" : "OK"}
                </Badge>
                <span className="font-mono">{i.vin}</span>
                {i.defectCode && <span className="text-critical">{i.defectCode}</span>}
              </li>
            ))}
          </ul>
        </div>
      )}

      {panel === 2 && (
        <div className="grid grid-cols-2 gap-6">
          <ul className="space-y-3">
            {rows.map((r) => (
              <li key={r.equipId} className="flex items-center justify-between rounded border border-border bg-surface p-4">
                <span className="font-mono">{r.equipId}</span>
                <StatusLamp status={r.status} size={28} />
                <span className="text-muted">{r.counter ?? "-"}</span>
              </li>
            ))}
          </ul>
          <ul className="space-y-2">
            {unacked.slice(0, 10).map((a) => {
              const p = priorityOf(a.level, a.source);
              return (
                <li key={a.key} className="flex items-center gap-3">
                  <Badge tone={p === 1 ? "critical" : p === 2 ? "caution" : "normal"} className="text-lg">
                    {PRIORITY_LABEL[p]}
                  </Badge>
                  <span className="font-mono text-base">{a.source}</span>
                  <span className="truncate">{a.message}</span>
                </li>
              );
            })}
            {unacked.length === 0 && <li className="text-muted">미확인 알람 없음</li>}
          </ul>
        </div>
      )}
    </div>
  );
}
