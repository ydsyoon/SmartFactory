"use client";

import { useMemo, useState } from "react";
import { hasRole, useInspections, useRunInspection, useSession } from "@/api/queries";
import type { InspectionResult } from "@/domain/schemas";
import { formatDateTime, kstToday, shiftDate } from "@/domain/time";
import { Badge, Button, Card, Field, inputClass, PageHeader, QueryState, type Tone } from "@/design-system";
import { ConfirmCommand } from "@/design-system/ConfirmCommand";
import { DataTable, type Column } from "@/design-system/DataTable";

const RESULT_TONE: Record<string, Tone> = { OK: "normal", WARN: "caution", FAIL: "critical" };

interface Row extends InspectionResult {
  previous?: string;
}

export function Inspections() {
  const [date, setDate] = useState(kstToday());
  const [period, setPeriod] = useState<"DAILY" | "WEEKLY">("DAILY");
  const { data: session } = useSession();
  const current = useInspections(date, period);
  const previous = useInspections(shiftDate(date, period === "DAILY" ? -1 : -7), period);
  const run = useRunInspection();

  const rows: Row[] = useMemo(() => {
    const prev = new Map((previous.data ?? []).map((p) => [p.checkItem, p.result]));
    return (current.data ?? []).map((c) => ({ ...c, previous: prev.get(c.checkItem) }));
  }, [current.data, previous.data]);

  const summary = rows.reduce<Record<string, number>>((acc, r) => ({ ...acc, [r.result]: (acc[r.result] ?? 0) + 1 }), {});

  const columns: Column<Row>[] = [
    { key: "item", header: "점검 항목", cell: (r) => r.checkItem },
    { key: "result", header: "결과", cell: (r) => <Badge tone={RESULT_TONE[r.result] ?? "normal"}>{r.result}</Badge> },
    { key: "detail", header: "상세", cell: (r) => r.detail },
    {
      key: "change",
      header: period === "DAILY" ? "전일 대비" : "전주 대비",
      cell: (r) =>
        !r.previous ? (
          <span className="text-xs text-muted">이전 없음</span>
        ) : r.previous === r.result ? (
          <span className="text-xs text-muted">변화 없음</span>
        ) : (
          <span className={r.result === "OK" ? "text-xs text-ok" : "text-xs font-semibold text-warning"}>
            {r.previous} → {r.result}
          </span>
        ),
    },
    { key: "at", header: "실행", cell: (r) => <span className="text-xs">{formatDateTime(r.createdAt)}</span> },
  ];

  return (
    <div className="space-y-3">
      <PageHeader
        title="점검 센터"
        description="batch-monitor 일일·주간 점검 결과와 이전 결과 대비 변화. 수동 실행은 batch-monitor 로 전달됩니다."
        actions={
          <>
            <Field label="기준일">
              <input type="date" className={inputClass} value={date} onChange={(e) => e.target.value && setDate(e.target.value)} />
            </Field>
            {hasRole(session, "OPERATOR") && (
              <ConfirmCommand
                label={`${period === "DAILY" ? "일일" : "주간"} 점검 실행`}
                title="점검 수동 실행"
                description={<>batch-monitor 에서 {period} 점검 Job 을 즉시 실행합니다. 같은 날짜의 결과는 새 결과로 바뀝니다.</>}
                variant="primary"
                onConfirm={() => run.mutateAsync(period)}
              />
            )}
          </>
        }
      />
      <Card
        title={
          <span className="flex items-center gap-2">
            점검 결과
            {Object.entries(summary).map(([k, n]) => (
              <Badge key={k} tone={RESULT_TONE[k] ?? "normal"}>
                {k} {n}
              </Badge>
            ))}
          </span>
        }
        actions={
          <div role="tablist" className="flex gap-1">
            {(["DAILY", "WEEKLY"] as const).map((p) => (
              <Button key={p} role="tab" aria-selected={period === p} size="sm" variant={period === p ? "primary" : "secondary"} onClick={() => setPeriod(p)}>
                {p === "DAILY" ? "일일" : "주간"}
              </Button>
            ))}
          </div>
        }
      >
        <QueryState isLoading={current.isLoading} error={current.error}>
          <DataTable columns={columns} rows={rows} rowKey={(r) => r.id} empty="해당 날짜의 점검 결과가 없습니다." testId="inspection-table" />
        </QueryState>
      </Card>
    </div>
  );
}
