"use client";

import clsx from "clsx";
import { useAtomValue } from "jotai";
import { useMemo, useState } from "react";
import { apiSend } from "@/api/client";
import { hasRole, useIfLogs, useResendInterface, useSession } from "@/api/queries";
import { useQueryClient } from "@tanstack/react-query";
import type { IfMessageLog } from "@/domain/schemas";
import { formatDateTime } from "@/domain/time";
import { Badge, Button, Card, KpiTile, PageHeader, QueryState, type Tone } from "@/design-system";
import { ConfirmCommand } from "@/design-system/ConfirmCommand";
import { DataTable, type Column } from "@/design-system/DataTable";
import { formatPercent } from "@/domain/kpi";
import { useEquipmentRows } from "@/realtime/hooks";
import { connectionAtom, vehiclesAtom, nowAtom } from "@/realtime/store";
import { freshnessOf } from "@/domain/time";

type NodeState = "ok" | "warn" | "down" | "unknown";

const NODE_TONE: Record<NodeState, string> = {
  ok: "border-border",
  warn: "border-caution text-caution",
  down: "border-critical text-critical sf-blink",
  unknown: "border-dashed border-offline text-offline",
};
const NODE_LABEL: Record<NodeState, string> = { ok: "정상", warn: "주의", down: "장애", unknown: "미확인" };

function FlowNode({ name, detail, state }: { name: string; detail: string; state: NodeState }) {
  return (
    <div className={clsx("min-w-28 rounded border-2 bg-surface px-2 py-1.5 text-center", NODE_TONE[state])} data-state={state}>
      <div className="text-sm font-semibold">{name}</div>
      <div className="text-xs text-muted">{detail}</div>
      <div className="text-xs font-semibold">{NODE_LABEL[state]}</div>
    </div>
  );
}

const Arrow = ({ label }: { label: string }) => (
  <div className="flex flex-col items-center px-1 text-xs text-muted">
    <span>{label}</span>
    <span aria-hidden>──▶</span>
  </div>
);

const STATUS_TONE: Record<string, Tone> = { SUCCESS: "normal", FAIL: "critical", RESENT: "caution" };

export function Interfaces() {
  const { data: session } = useSession();
  const [status, setStatus] = useState<string | undefined>(undefined);
  const logs = useIfLogs(status);
  const all = useIfLogs(undefined);
  const resend = useResendInterface();
  const queryClient = useQueryClient();
  const connection = useAtomValue(connectionAtom);
  const vehicles = useAtomValue(vehiclesAtom);
  const now = useAtomValue(nowAtom);
  const { rows: equipments } = useEquipmentRows();
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const canOperate = hasRole(session, "OPERATOR");

  const stats = useMemo(() => {
    const data = all.data ?? [];
    const erp = data.filter((l) => l.targetSystem === "ERP");
    const count = (s: string) => data.filter((l) => l.status === s).length;
    const patterns = new Map<string, number>();
    for (const l of data) if (l.status === "FAIL") patterns.set(l.errorMessage ?? "(메시지 없음)", (patterns.get(l.errorMessage ?? "(메시지 없음)") ?? 0) + 1);
    return {
      success: count("SUCCESS"),
      fail: count("FAIL"),
      resent: count("RESENT"),
      erpFailRate: erp.length ? erp.filter((l) => l.status === "FAIL").length / erp.length : 0,
      patterns: [...patterns.entries()].sort((a, b) => b[1] - a[1]),
    };
  }, [all.data]);

  const lastLocation = Object.values(vehicles).reduce((m, v) => Math.max(m, v.receivedAt), 0) || null;
  const readerState: NodeState = (() => {
    const f = freshnessOf(lastLocation, now);
    return f === "live" ? "ok" : f === "delayed" ? "warn" : f === "stale" ? "down" : "unknown";
  })();
  const plcState: NodeState = equipments.some((e) => e.status === "ALARM") ? "warn" : equipments.every((e) => e.receivedAt) ? "ok" : "unknown";
  const coreState: NodeState = connection.state === "live" ? "ok" : connection.state === "polling" || connection.state === "connecting" ? "warn" : "down";
  const erpState: NodeState = stats.erpFailRate > 0.3 ? "down" : stats.erpFailRate > 0.05 ? "warn" : all.data ? "ok" : "unknown";

  const failedSelected = (logs.data ?? []).filter((l) => selected.has(l.ifId) && l.status === "FAIL");

  const resendBulk = async () => {
    const errors: string[] = [];
    for (const l of failedSelected) {
      try {
        await apiSend("POST", `interfaces/${l.ifId}/resend`);
      } catch (e) {
        errors.push(`${l.ifId}: ${e instanceof Error ? e.message : "실패"}`);
      }
    }
    setSelected(new Set());
    await queryClient.invalidateQueries({ queryKey: ["interfaces"] });
    if (errors.length) throw new Error(`일부 실패 - ${errors.join(", ")}`);
  };

  const toggle = (id: number) =>
    setSelected((s) => {
      const next = new Set(s);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });

  const columns: Column<IfMessageLog>[] = [
    {
      key: "sel",
      header: <span className="sr-only">선택</span>,
      cell: (l) =>
        l.status === "FAIL" && canOperate ? (
          <input type="checkbox" aria-label={`${l.ifId} 선택`} checked={selected.has(l.ifId)} onChange={() => toggle(l.ifId)} />
        ) : null,
    },
    { key: "id", header: "ID", cell: (l) => l.ifId },
    { key: "dir", header: "방향", cell: (l) => (l.direction === "IN" ? "수신" : "송신") },
    { key: "target", header: "대상", cell: (l) => l.targetSystem },
    { key: "status", header: "상태", cell: (l) => <Badge tone={STATUS_TONE[l.status] ?? "normal"}>{l.status}</Badge> },
    { key: "retry", header: "재시도", cell: (l) => l.retryCnt ?? 0 },
    { key: "error", header: "오류", cell: (l) => <span className="text-xs text-critical">{l.errorMessage}</span> },
    { key: "at", header: "시각", cell: (l) => <span className="text-xs">{formatDateTime(l.createdAt)}</span> },
    {
      key: "act",
      header: "",
      cell: (l) =>
        l.status === "FAIL" && canOperate ? (
          <ConfirmCommand
            label="재전송"
            title={`연계 재전송 #${l.ifId}`}
            description={<>대상 {l.targetSystem} 으로 원본 메시지를 다시 보냅니다(x-resend-of 헤더). 수신 측은 eventId 로 중복을 막습니다.</>}
            onConfirm={() => resend.mutateAsync(l.ifId)}
          />
        ) : null,
    },
  ];

  return (
    <div className="space-y-3">
      <PageHeader title="인터페이스 관제" description="리더(Socket)·PLC(Modbus)·EAI(ERP) 연계 상태와 실패 건 재전송." />

      <Card title="연계 흐름">
        <div className="flex flex-wrap items-center gap-1 overflow-x-auto" data-testid="interface-flow">
          <FlowNode name="리더 RD-01~04" detail="TCP 9000 · TR/HB/TS" state={readerState} />
          <Arrow label="Socket" />
          <FlowNode name="tag-gateway" detail="중복 제거·디코딩" state={readerState} />
          <Arrow label="AMQP" />
          <FlowNode name="core-api" detail={`STOMP ${connection.state}`} state={coreState} />
          <Arrow label="Outbox" />
          <FlowNode name="eai-hub" detail="재시도·DLQ" state={stats.fail ? "warn" : all.data ? "ok" : "unknown"} />
          <Arrow label="HTTP" />
          <FlowNode name="ERP" detail={`실패율 ${formatPercent(stats.erpFailRate)}`} state={erpState} />
          <span className="mx-3 h-10 border-l border-border" aria-hidden />
          <FlowNode name="PLC x4" detail="Modbus 5020" state={plcState} />
          <Arrow label="폴링 1s" />
          <FlowNode name="plc-connector" detail="경광등 40010" state={plcState} />
        </div>
      </Card>

      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        <KpiTile label="성공" value={stats.success} unit="건" />
        <KpiTile label="실패(미처리)" value={stats.fail} unit="건" tone={stats.fail ? "critical" : "normal"} testId="kpi-if-fail" />
        <KpiTile label="재전송됨" value={stats.resent} unit="건" />
        <KpiTile label="ERP 실패율" value={formatPercent(stats.erpFailRate)} tone={erpState === "down" ? "critical" : erpState === "warn" ? "caution" : "normal"} />
      </div>

      <div className="grid gap-3 xl:grid-cols-[1fr_320px]">
        <Card
          title="연계 이력"
          actions={
            <>
              {(["", "FAIL", "RESENT", "SUCCESS"] as const).map((s) => (
                <Button key={s || "all"} size="sm" variant={(status ?? "") === s ? "primary" : "secondary"} onClick={() => setStatus(s || undefined)}>
                  {s || "전체"}
                </Button>
              ))}
              {canOperate && (
                <ConfirmCommand
                  label={`선택 일괄 재전송(${failedSelected.length})`}
                  title="일괄 재전송"
                  description={<>FAIL 상태 {failedSelected.length}건을 순서대로 재전송합니다.</>}
                  requireReason
                  disabled={failedSelected.length === 0}
                  disabledReason="FAIL 건을 선택하세요"
                  variant="primary"
                  onConfirm={resendBulk}
                />
              )}
            </>
          }
        >
          <QueryState isLoading={logs.isLoading} error={logs.error}>
            <DataTable columns={columns} rows={logs.data ?? []} rowKey={(l) => l.ifId} maxHeight={520} testId="if-table" />
          </QueryState>
        </Card>
        <Card title="실패 패턴">
          {stats.patterns.length === 0 ? (
            <p className="text-sm text-muted">미처리 실패 없음</p>
          ) : (
            <ul className="space-y-1 text-sm">
              {stats.patterns.map(([msg, n]) => (
                <li key={msg} className="flex justify-between gap-2">
                  <span className="text-critical">{msg}</span>
                  <b>{n}</b>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
    </div>
  );
}
