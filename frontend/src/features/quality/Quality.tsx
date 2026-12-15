"use client";

import { useAtomValue } from "jotai";
import { useMemo, useState, type FormEvent } from "react";
import { hasRole, useDefects, useJudge, useQuality, useRepairDefect, useSession } from "@/api/queries";
import { DEFECT_CODES } from "@/domain/factory";
import { formatDuration, formatPercent, pareto, trendOf } from "@/domain/kpi";
import type { Defect } from "@/domain/schemas";
import { formatDateTime, kstToday, shiftDate } from "@/domain/time";
import { Badge, Button, Card, Field, inputClass, KpiTile, PageHeader, QueryState } from "@/design-system";
import { ConfirmCommand } from "@/design-system/ConfirmCommand";
import { DataTable, type Column } from "@/design-system/DataTable";
import { EChart } from "@/design-system/EChart";
import { useVehicleList } from "@/realtime/hooks";
import { inspectionFeedAtom } from "@/realtime/store";

const ARROW = { up: "▲", down: "▼", flat: "－" } as const;

function Delta({ current, previous, lowerIsBetter, format }: { current: number; previous?: number; lowerIsBetter?: boolean; format: (v: number) => string }) {
  if (previous == null) return null;
  const t = trendOf(current, previous);
  const bad = t !== "flat" && (t === "up") === !!lowerIsBetter;
  return (
    <span className={bad ? "text-warning" : "text-muted"}>
      전일 {format(previous)} {ARROW[t]}
    </span>
  );
}

function JudgeForm() {
  const vehicles = useVehicleList();
  const judge = useJudge();
  const [vin, setVin] = useState("");
  const [result, setResult] = useState<"OK" | "NG">("OK");
  const [code, setCode] = useState("PT01");
  const candidates = vehicles.filter((v) => v.zoneId === "INSP" && v.vin).map((v) => v.vin!);

  const submit = (e: FormEvent) => {
    e.preventDefault();
    judge.mutate({ vin, result, defectCode: result === "NG" ? code : null });
  };

  return (
    <form onSubmit={submit} className="flex flex-wrap items-end gap-2" aria-label="검사 판정 대체 입력">
      <Field label="검사 중 차량">
        <select className={`${inputClass} font-mono`} value={vin} onChange={(e) => setVin(e.target.value)} required>
          <option value="">선택</option>
          {candidates.map((v) => (
            <option key={v} value={v}>
              {v}
            </option>
          ))}
        </select>
      </Field>
      <Field label="판정">
        <select className={inputClass} value={result} onChange={(e) => setResult(e.target.value as "OK" | "NG")}>
          <option value="OK">OK</option>
          <option value="NG">NG</option>
        </select>
      </Field>
      {result === "NG" && (
        <Field label="결함코드">
          <select className={inputClass} value={code} onChange={(e) => setCode(e.target.value)}>
            {Object.entries(DEFECT_CODES).map(([c, n]) => (
              <option key={c} value={c}>
                {c} {n}
              </option>
            ))}
          </select>
        </Field>
      )}
      <Button type="submit" variant="primary" disabled={!vin || judge.isPending}>
        판정 입력
      </Button>
      {judge.error && <span className="text-sm text-critical">{judge.error.message}</span>}
      {judge.data && <span className="text-sm text-ok">입력됨 ({judge.data.woNo})</span>}
    </form>
  );
}

export function Quality() {
  const [date, setDate] = useState(kstToday());
  const [status, setStatus] = useState<"OPEN" | "REPAIRED" | undefined>("OPEN");
  const { data: session } = useSession();
  const quality = useQuality(date);
  const previous = useQuality(shiftDate(date, -1));
  const defects = useDefects(date, status);
  const repair = useRepairDefect();
  const feed = useAtomValue(inspectionFeedAtom);
  const q = quality.data;
  const p = previous.data;

  const paretoItems = useMemo(() => pareto(q?.defectsByCode ?? {}), [q]);
  const option = useMemo(
    () => ({
      aria: { enabled: true },
      tooltip: { trigger: "axis" },
      grid: { left: 40, right: 40, top: 24, bottom: 28 },
      xAxis: { type: "category", data: paretoItems.map((i) => `${i.code} ${DEFECT_CODES[i.code] ?? ""}`) },
      yAxis: [
        { type: "value", name: "건" },
        { type: "value", name: "누적%", max: 100, axisLabel: { formatter: "{value}%" } },
      ],
      series: [
        { name: "건수", type: "bar", data: paretoItems.map((i) => i.count), itemStyle: { color: "#5b636e" } },
        {
          name: "누적",
          type: "line",
          yAxisIndex: 1,
          data: paretoItems.map((i) => Math.round(i.cumulativeRatio * 1000) / 10),
          itemStyle: { color: "#c2410c" },
          markLine: { silent: true, data: [{ yAxis: 80 }], lineStyle: { type: "dashed", color: "#a86b00" } },
        },
      ],
    }),
    [paretoItems],
  );

  const columns: Column<Defect>[] = [
    { key: "id", header: "ID", cell: (d) => d.defectId },
    { key: "vin", header: "VIN", cell: (d) => <span className="font-mono text-xs">{d.vin}</span> },
    { key: "code", header: "결함", cell: (d) => `${d.defectCode} ${DEFECT_CODES[d.defectCode] ?? ""}` },
    { key: "term", header: "단말", cell: (d) => d.terminalId ?? "-" },
    { key: "status", header: "상태", cell: (d) => <Badge tone={d.status === "OPEN" ? "caution" : "normal"}>{d.status === "OPEN" ? "수리 대기" : "수리 완료"}</Badge> },
    { key: "at", header: "검출", cell: (d) => <span className="text-xs">{formatDateTime(d.detectedAt)}</span> },
    {
      key: "act",
      header: "",
      cell: (d) =>
        d.status === "OPEN" && hasRole(session, "OPERATOR") ? (
          <ConfirmCommand
            label="수동 수리 완료"
            title={`결함 #${d.defectId} 수동 수리 완료`}
            description={<>수리 공정을 거치지 않은 결함을 수리 완료로 처리하고, 미결 결함이 없으면 검사 경광등(PLC 40010)을 끕니다.</>}
            requireReason
            onConfirm={() => repair.mutateAsync(d.defectId)}
          />
        ) : null,
    },
  ];

  return (
    <div className="space-y-3">
      <PageHeader
        title="품질"
        description="검사 NG율·직행률, 결함 파레토, 수리 대기, 실시간 판정"
        actions={
          <Field label="기준일">
            <input type="date" className={inputClass} value={date} onChange={(e) => e.target.value && setDate(e.target.value)} />
          </Field>
        }
      />
      <QueryState isLoading={quality.isLoading} error={quality.error}>
        {q && (
          <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-5">
            <KpiTile label="검사 수" value={q.inspected} unit="건" hint={<Delta current={q.inspected} previous={p?.inspected} format={String} />} />
            <KpiTile
              testId="kpi-quality-ng"
              label="NG율"
              value={formatPercent(q.ngRate)}
              tone={q.ngRate > 0.3 ? "warning" : "normal"}
              hint={<Delta current={q.ngRate} previous={p?.ngRate} lowerIsBetter format={(v) => formatPercent(v)} />}
            />
            <KpiTile label="직행률" value={formatPercent(q.firstPassYield)} hint={<Delta current={q.firstPassYield} previous={p?.firstPassYield} format={(v) => formatPercent(v)} />} />
            <KpiTile label="결함 / 수리" value={`${q.defects} / ${q.repaired}`} tone={q.defects - q.repaired > 0 ? "caution" : "normal"} />
            <KpiTile label="평균 수리시간" value={formatDuration(q.avgRepairMinutes * 60)} />
          </div>
        )}
      </QueryState>
      <div className="grid gap-3 xl:grid-cols-[1fr_360px]">
        <Card title="결함코드 파레토">
          {paretoItems.length ? <EChart option={option} height={260} ariaLabel="결함코드별 건수와 누적 비율 파레토 차트" /> : <p className="text-sm text-muted">결함 없음</p>}
        </Card>
        <Card title="실시간 판정">
          <ul className="max-h-[260px] space-y-1 overflow-auto">
            {feed.slice(0, 40).map((i) => (
              <li key={`${i.vin}-${i.judgedAt}`} className="flex items-center gap-2 text-sm">
                <Badge tone={i.result === "NG" ? "critical" : "normal"}>{i.result === "NG" ? "▲ NG" : "OK"}</Badge>
                <span className="font-mono text-xs">{i.vin}</span>
                {i.defectCode && <span className="text-xs text-critical">{i.defectCode}</span>}
                <span className="ml-auto text-xs text-muted">{i.terminalId}</span>
              </li>
            ))}
            {feed.length === 0 && <li className="text-sm text-muted">판정 대기 중</li>}
          </ul>
        </Card>
      </div>
      <Card
        title="결함 목록"
        actions={
          <>
            {(
              [
                ["OPEN", "수리 대기"],
                ["REPAIRED", "수리 완료"],
                [undefined, "전체"],
              ] as const
            ).map(([s, label]) => (
              <Button key={label} size="sm" variant={status === s ? "primary" : "secondary"} onClick={() => setStatus(s)}>
                {label}
              </Button>
            ))}
          </>
        }
      >
        <QueryState isLoading={defects.isLoading} error={defects.error}>
          <DataTable columns={columns} rows={defects.data ?? []} rowKey={(d) => d.defectId} maxHeight={380} testId="defect-table" />
        </QueryState>
      </Card>
      {hasRole(session, "OPERATOR") && (
        <Card title="검사 판정 대체 입력 (작업자 단말 장애 시)">
          <JudgeForm />
        </Card>
      )}
    </div>
  );
}
