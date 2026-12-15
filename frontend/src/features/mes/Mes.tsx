"use client";

import { useMemo, useState } from "react";
import { hasRole, useDwell, useInventories, useProcessResults, useSession, useShipVehicle, useWorkOrders } from "@/api/queries";
import { zoneName } from "@/domain/factory";
import { findBottleneck, formatDuration } from "@/domain/kpi";
import type { Inventory, ProcessResult, WorkOrder } from "@/domain/schemas";
import { formatDateTime, kstToday } from "@/domain/time";
import { Badge, Card, Field, inputClass, PageHeader, QueryState } from "@/design-system";
import { ConfirmCommand } from "@/design-system/ConfirmCommand";
import { DataTable, type Column } from "@/design-system/DataTable";
import { EChart } from "@/design-system/EChart";

const WO_TONE = { PLANNED: "normal", IN_PROGRESS: "accent", COMPLETED: "ok", SHIPPED: "normal", CANCELED: "offline" } as const;

export function Mes() {
  const [date, setDate] = useState(kstToday());
  const { data: session } = useSession();
  const dwell = useDwell(date);
  const workOrders = useWorkOrders(date);
  const results = useProcessResults(date);
  const inventories = useInventories();
  const ship = useShipVehicle();
  const bottleneck = findBottleneck(dwell.data ?? []);

  const option = useMemo(() => {
    const data = dwell.data ?? [];
    return {
      aria: { enabled: true },
      tooltip: { trigger: "axis" },
      legend: { data: ["평균", "p95"] },
      grid: { left: 48, right: 16, top: 32, bottom: 28 },
      xAxis: { type: "category", data: data.map((d) => zoneName(d.processCode)) },
      yAxis: { type: "value", name: "초" },
      series: [
        { name: "평균", type: "bar", data: data.map((d) => Math.round(d.avgSeconds)), itemStyle: { color: "#8c95a1" } },
        {
          name: "p95",
          type: "bar",
          data: data.map((d) => ({
            value: Math.round(d.p95Seconds),
            itemStyle: { color: d.processCode === bottleneck ? "#c2410c" : "#5b636e" },
          })),
        },
      ],
    };
  }, [dwell.data, bottleneck]);

  const progress = useMemo(() => {
    const wo = workOrders.data ?? [];
    const done = wo.filter((w) => w.status === "COMPLETED" || w.status === "SHIPPED").length;
    return { total: wo.length, done, inProgress: wo.filter((w) => w.status === "IN_PROGRESS").length };
  }, [workOrders.data]);

  const woColumns: Column<WorkOrder>[] = [
    { key: "wo", header: "작업지시", cell: (w) => <span className="font-mono text-xs">{w.woNo}</span> },
    { key: "vin", header: "VIN", cell: (w) => <span className="font-mono text-xs">{w.vin}</span> },
    { key: "model", header: "모델", cell: (w) => w.model },
    { key: "status", header: "상태", cell: (w) => <Badge tone={WO_TONE[w.status as keyof typeof WO_TONE] ?? "normal"}>{w.status}</Badge> },
  ];

  const resultColumns: Column<ProcessResult>[] = [
    { key: "vin", header: "VIN", cell: (r) => <span className="font-mono text-xs">{r.vin}</span> },
    { key: "proc", header: "공정", cell: (r) => zoneName(r.processCode) },
    { key: "in", header: "In", cell: (r) => <span className="text-xs">{formatDateTime(r.inTime)}</span> },
    { key: "out", header: "Out", cell: (r) => <span className="text-xs">{formatDateTime(r.outTime)}</span> },
    {
      key: "res",
      header: "결과",
      cell: (r) => (r.result ? <Badge tone={r.result === "NG" ? "critical" : "normal"}>{r.result}</Badge> : <span className="text-xs text-muted">진행 중</span>),
    },
  ];

  const invColumns: Column<Inventory>[] = [
    { key: "vin", header: "VIN", cell: (i) => <span className="font-mono text-xs">{i.vin}</span> },
    { key: "at", header: "입고", cell: (i) => <span className="text-xs">{formatDateTime(i.updatedAt)}</span> },
    {
      key: "act",
      header: "",
      cell: (i) =>
        hasRole(session, "OPERATOR") ? (
          <ConfirmCommand
            label="출고"
            title="차량 출고"
            description={<>YARD 재고에서 <b className="font-mono">{i.vin}</b> 를 차감하고 작업지시를 SHIPPED 로 바꿉니다.</>}
            onConfirm={() => ship.mutateAsync(i.vin)}
          />
        ) : null,
    },
  ];

  return (
    <div className="space-y-3">
      <PageHeader
        title="MES 생산"
        description="작업지시·공정실적·체류시간(병목)·출고 대기 재고"
        actions={
          <Field label="기준일">
            <input type="date" className={inputClass} value={date} onChange={(e) => e.target.value && setDate(e.target.value)} />
          </Field>
        }
      />
      <div className="grid gap-3 xl:grid-cols-2">
        <Card
          title="공정별 체류시간"
          actions={bottleneck ? <Badge tone="warning">병목: {zoneName(bottleneck)}</Badge> : <Badge>병목 없음</Badge>}
        >
          <QueryState isLoading={dwell.isLoading} error={dwell.error}>
            <EChart option={option} height={240} ariaLabel="공정별 평균·p95 체류시간 막대그래프" />
            <table className="mt-2 w-full text-xs">
              <thead className="text-muted">
                <tr>
                  <th className="text-left">공정</th>
                  <th className="text-right">건수</th>
                  <th className="text-right">평균</th>
                  <th className="text-right">p95</th>
                  <th className="text-right">최대</th>
                </tr>
              </thead>
              <tbody>
                {(dwell.data ?? []).map((d) => (
                  <tr key={d.processCode} className={d.processCode === bottleneck ? "font-semibold text-warning" : ""}>
                    <td>{zoneName(d.processCode)}</td>
                    <td className="text-right">{d.count}</td>
                    <td className="text-right">{formatDuration(d.avgSeconds)}</td>
                    <td className="text-right">{formatDuration(d.p95Seconds)}</td>
                    <td className="text-right">{formatDuration(d.maxSeconds)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </QueryState>
        </Card>
        <Card title={`작업지시 (완료 ${progress.done}/${progress.total} · 진행 ${progress.inProgress})`}>
          <div className="mb-2 h-2 overflow-hidden rounded bg-surface-2" aria-label="작업지시 진행률">
            <div className="h-full bg-normal" style={{ width: `${progress.total ? (progress.done / progress.total) * 100 : 0}%` }} />
          </div>
          <QueryState isLoading={workOrders.isLoading} error={workOrders.error}>
            <DataTable columns={woColumns} rows={workOrders.data ?? []} rowKey={(w) => w.woNo} maxHeight={300} />
          </QueryState>
        </Card>
      </div>
      <div className="grid gap-3 xl:grid-cols-[2fr_1fr]">
        <Card title="공정실적">
          <QueryState isLoading={results.isLoading} error={results.error}>
            <DataTable columns={resultColumns} rows={(results.data ?? []).slice(0, 300)} rowKey={(r) => r.id} maxHeight={420} />
          </QueryState>
        </Card>
        <Card title={`출고 대기 YARD (${inventories.data?.length ?? 0})`}>
          <QueryState isLoading={inventories.isLoading} error={inventories.error}>
            <DataTable columns={invColumns} rows={inventories.data ?? []} rowKey={(i) => i.vin} maxHeight={420} testId="inventory-table" />
          </QueryState>
        </Card>
      </div>
    </div>
  );
}
