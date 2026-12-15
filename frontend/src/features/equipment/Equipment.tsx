"use client";

import { useAtomValue } from "jotai";
import { zoneName } from "@/domain/factory";
import type { EquipmentStatus } from "@/domain/schemas";
import { Card, DataAge, PageHeader, QueryState, StatusLamp } from "@/design-system";
import { useEquipmentRows, type EquipmentRow } from "@/realtime/hooks";
import { nowAtom } from "@/realtime/store";

const WINDOW_MS = 10 * 60_000;
const SEGMENT: Record<EquipmentStatus, string> = {
  RUN: "bg-normal",
  STOP: "bg-caution",
  ALARM: "bg-critical",
  UNKNOWN: "bg-offline",
};

/** 최근 10분 상태 타임라인(간트). 화면을 연 뒤 수신한 상태 전이로 그린다. */
function Timeline({ row, now }: { row: EquipmentRow; now: number }) {
  const start = now - WINDOW_MS;
  const t = row.transitions;
  if (!t.length) return <div className="h-4 rounded bg-surface-2" aria-label="타임라인 수집 중" />;
  const segments = t.map((s, i) => {
    const from = Math.max(start, s.at);
    const to = i + 1 < t.length ? t[i + 1]!.at : now;
    return { status: s.status, from, to };
  }).filter((s) => s.to > start);
  return (
    <div className="relative h-4 overflow-hidden rounded bg-surface-2" role="img" aria-label={`최근 10분 상태: ${segments.map((s) => s.status).join(" → ")}`}>
      {segments.map((s, i) => (
        <span
          key={i}
          className={`absolute top-0 h-full ${SEGMENT[s.status]}`}
          style={{ left: `${((s.from - start) / WINDOW_MS) * 100}%`, width: `${Math.max(0.3, ((s.to - s.from) / WINDOW_MS) * 100)}%` }}
        />
      ))}
    </div>
  );
}

export function Equipment() {
  const { rows, isLoading, error } = useEquipmentRows();
  const now = useAtomValue(nowAtom);
  return (
    <div className="space-y-3">
      <PageHeader title="설비" description="PLC(Modbus) 설비 상태, 생산 카운터, 상태 타임라인. 검사 NG 시 EQ-INSP-01 경광등(40010)이 켜집니다." />
      <QueryState isLoading={isLoading} error={error}>
        <div className="grid gap-3 md:grid-cols-2">
          {rows.map((r) => (
            <Card key={r.equipId} title={<span className="font-mono">{r.equipId}</span>} actions={<DataAge lastAt={r.receivedAt} />} data-testid={`equipment-card-${r.equipId}`}>
              <div className="flex items-center justify-between">
                <StatusLamp status={r.status} size={22} />
                <div className="text-right">
                  <div className="text-xs text-muted">생산 카운터</div>
                  <div className="text-2xl font-bold">{r.counter?.toLocaleString("ko-KR") ?? "-"}</div>
                </div>
              </div>
              <dl className="mt-2 grid grid-cols-2 gap-1 text-xs text-muted">
                <dt>공정</dt>
                <dd className="text-text">{zoneName(r.processCode)}</dd>
                <dt>PLC</dt>
                <dd className="font-mono text-text">{r.plcIp ?? "-"}</dd>
              </dl>
              <div className="mt-2">
                <div className="mb-1 flex justify-between text-xs text-muted">
                  <span>10분 전</span>
                  <span>지금</span>
                </div>
                <Timeline row={r} now={now} />
              </div>
            </Card>
          ))}
        </div>
      </QueryState>
    </div>
  );
}
