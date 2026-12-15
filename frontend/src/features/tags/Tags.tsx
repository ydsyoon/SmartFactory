"use client";

import { useAtomValue } from "jotai";
import { useMemo, useState, type FormEvent } from "react";
import { hasRole, useMapTag, useRegisterTag, useSession, useTags, useUnmapTag } from "@/api/queries";
import { isValidVin } from "@/domain/factory";
import { forecastBattery } from "@/domain/prediction";
import type { TagView } from "@/domain/schemas";
import { formatDateTime, TAG_STATUS_FRESHNESS } from "@/domain/time";
import { Badge, Button, Card, DataAge, Field, inputClass, KpiTile, PageHeader, QueryState } from "@/design-system";
import { ConfirmCommand } from "@/design-system/ConfirmCommand";
import { DataTable, type Column } from "@/design-system/DataTable";
import { nowAtom, tagLiveAtom, type TagLive } from "@/realtime/store";

type Filter = "all" | "low" | "hot" | "unmapped";

interface Row extends TagView {
  live?: TagLive;
  batteryNow: number | null;
  forecastAt: number | null;
  drainPerHour: number | null;
}

const LOW_BATTERY = 30;
const HOT = 60;

function BatteryBar({ value }: { value: number | null }) {
  if (value == null) return <span className="text-muted">-</span>;
  const tone = value < 15 ? "bg-critical" : value < LOW_BATTERY ? "bg-caution" : "bg-normal";
  return (
    <span className="flex items-center gap-1.5" aria-label={`배터리 ${value}%`}>
      <span className="h-2 w-16 overflow-hidden rounded bg-surface-2">
        <span className={`block h-full ${tone}`} style={{ width: `${Math.max(0, Math.min(100, value))}%` }} />
      </span>
      <span className={value < LOW_BATTERY ? "font-semibold text-caution" : ""}>{value}%</span>
    </span>
  );
}

function MapTagForm({ tagId }: { tagId: string }) {
  const [vin, setVin] = useState("");
  const map = useMapTag();
  const submit = (e: FormEvent) => {
    e.preventDefault();
    map.mutate({ tagId, vin: vin.trim().toUpperCase() }, { onSuccess: () => setVin("") });
  };
  const valid = isValidVin(vin.trim().toUpperCase());
  return (
    <form onSubmit={submit} className="flex items-center gap-1">
      <input
        className={`${inputClass} w-44 py-0.5 font-mono text-xs`}
        placeholder="VIN 17자"
        value={vin}
        maxLength={17}
        onChange={(e) => setVin(e.target.value)}
        aria-label={`${tagId} 매핑 VIN`}
      />
      <Button size="sm" type="submit" disabled={!valid || map.isPending}>
        매핑
      </Button>
      {map.error && <span className="text-xs text-critical">{map.error.message}</span>}
    </form>
  );
}

function RegisterTagForm() {
  const register = useRegisterTag();
  const [tagId, setTagId] = useState("");
  const [tagType, setTagType] = useState<"UWB" | "RFID">("UWB");
  const submit = (e: FormEvent) => {
    e.preventDefault();
    register.mutate({ tagId: tagId.trim(), tagType, battery: 100 }, { onSuccess: () => setTagId("") });
  };
  return (
    <form onSubmit={submit} className="flex flex-wrap items-end gap-2">
      <Field label="태그 ID (16자 이하)">
        <input className={inputClass} value={tagId} maxLength={16} onChange={(e) => setTagId(e.target.value)} required />
      </Field>
      <Field label="유형">
        <select className={inputClass} value={tagType} onChange={(e) => setTagType(e.target.value as "UWB" | "RFID")}>
          <option value="UWB">UWB</option>
          <option value="RFID">RFID</option>
        </select>
      </Field>
      <Button type="submit" variant="primary" disabled={!tagId.trim() || register.isPending}>
        등록
      </Button>
      {register.error && <span className="text-sm text-critical">{register.error.message}</span>}
      {register.isSuccess && <span className="text-sm text-ok">등록됨</span>}
    </form>
  );
}

export function Tags() {
  const { data: session } = useSession();
  const tags = useTags();
  const live = useAtomValue(tagLiveAtom);
  const now = useAtomValue(nowAtom);
  const unmap = useUnmapTag();
  const [filter, setFilter] = useState<Filter>("all");
  const canOperate = hasRole(session, "OPERATOR");

  const rows: Row[] = useMemo(
    () =>
      (tags.data ?? []).map((t) => {
        const l = live[t.tagId];
        const forecast = l ? forecastBattery(l.samples) : null;
        return {
          ...t,
          live: l,
          batteryNow: l?.battery ?? t.battery,
          forecastAt: forecast?.thresholdAt ?? null,
          drainPerHour: forecast?.drainPerHour ?? null,
        };
      }),
    [tags.data, live],
  );

  const counts = {
    total: rows.length,
    mapped: rows.filter((r) => r.vin).length,
    low: rows.filter((r) => r.batteryNow != null && r.batteryNow < LOW_BATTERY).length,
    hot: rows.filter((r) => (r.live?.temperature ?? 0) > HOT).length,
  };

  const filtered = rows
    .filter((r) => {
      if (filter === "low") return r.batteryNow != null && r.batteryNow < LOW_BATTERY;
      if (filter === "hot") return (r.live?.temperature ?? 0) > HOT;
      if (filter === "unmapped") return !r.vin;
      return true;
    })
    .sort((a, b) => (a.forecastAt ?? Infinity) - (b.forecastAt ?? Infinity) || (a.batteryNow ?? 101) - (b.batteryNow ?? 101));

  const replacePlan = rows.filter((r) => r.forecastAt != null && r.forecastAt - now < 24 * 3_600_000);

  const columns: Column<Row>[] = [
    { key: "tag", header: "태그", cell: (r) => <span className="font-mono text-xs">{r.tagId}</span> },
    { key: "type", header: "유형", cell: (r) => r.tagType },
    { key: "vin", header: "매핑 VIN", cell: (r) => (r.vin ? <span className="font-mono text-xs">{r.vin}</span> : <Badge tone="offline">미매핑</Badge>) },
    { key: "battery", header: "배터리", cell: (r) => <BatteryBar value={r.batteryNow} /> },
    {
      key: "forecast",
      header: "20% 도달 예상",
      cell: (r) =>
        r.forecastAt ? (
          <span title={`시간당 ${r.drainPerHour?.toFixed(1)}% 소모`}>{formatDateTime(new Date(r.forecastAt).toISOString())}</span>
        ) : (
          <span className="text-muted">{r.live ? "추세 수집 중" : "-"}</span>
        ),
    },
    {
      key: "temp",
      header: "온도",
      cell: (r) =>
        r.live ? <span className={r.live.temperature > HOT ? "font-bold text-critical" : ""}>{r.live.temperature.toFixed(1)}℃</span> : "-",
    },
    { key: "seen", header: "수신", cell: (r) => (r.live ? <DataAge lastAt={r.live.receivedAt} policy={TAG_STATUS_FRESHNESS} compact /> : <span className="text-xs text-muted">{formatDateTime(r.lastSeenAt)}</span>) },
    {
      key: "action",
      header: "작업",
      cell: (r) =>
        !canOperate ? null : r.vin ? (
          <ConfirmCommand
            label="매핑 해제"
            title="태그 매핑 해제"
            description={
              <>
                태그 <b className="font-mono">{r.tagId}</b> 와 차량 <b className="font-mono">{r.vin}</b> 의 매핑을 해제합니다. 해제 후 이 태그의 위치는 차량에 기록되지 않습니다.
              </>
            }
            requireReason
            onConfirm={() => unmap.mutateAsync(r.tagId)}
          />
        ) : (
          <MapTagForm tagId={r.tagId} />
        ),
    },
  ];

  return (
    <div className="space-y-3">
      <PageHeader title="스마트태그 관제" description="태그-VIN 매핑, 배터리·온도 실시간 상태와 배터리 소진 예측(선형회귀)." />
      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        <KpiTile label="등록 태그" value={counts.total} unit="개" />
        <KpiTile label="매핑됨" value={counts.mapped} unit="개" />
        <KpiTile label={`저배터리(<${LOW_BATTERY}%)`} value={counts.low} unit="개" tone={counts.low ? "caution" : "normal"} />
        <KpiTile label={`과열(>${HOT}℃)`} value={counts.hot} unit="개" tone={counts.hot ? "critical" : "normal"} />
      </div>

      {replacePlan.length > 0 && (
        <Card title="교체 작업 목록 (24시간 내 20% 도달 예상)">
          <ul className="flex flex-wrap gap-2 text-sm" data-testid="replace-plan">
            {replacePlan.map((r) => (
              <li key={r.tagId}>
                <Badge tone="caution">
                  {r.tagId} · {r.batteryNow}% · {formatDateTime(new Date(r.forecastAt!).toISOString())}
                </Badge>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <Card
        title="태그 목록"
        actions={
          <div role="group" aria-label="필터" className="flex gap-1">
            {(
              [
                ["all", "전체"],
                ["low", "저배터리"],
                ["hot", "과열"],
                ["unmapped", "미매핑"],
              ] as const
            ).map(([k, label]) => (
              <Button key={k} size="sm" variant={filter === k ? "primary" : "secondary"} onClick={() => setFilter(k)} aria-pressed={filter === k}>
                {label}
              </Button>
            ))}
          </div>
        }
      >
        <QueryState isLoading={tags.isLoading} error={tags.error}>
          <DataTable columns={columns} rows={filtered} rowKey={(r) => r.tagId} maxHeight={520} testId="tag-table" />
        </QueryState>
      </Card>

      {hasRole(session, "ADMIN") && (
        <Card title="태그 등록 (관리자)">
          <RegisterTagForm />
        </Card>
      )}
    </div>
  );
}
