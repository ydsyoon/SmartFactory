"use client";

import Link from "next/link";
import { useAtomValue } from "jotai";
import { useMemo } from "react";
import { useQuality } from "@/api/queries";
import { PRIORITY_LABEL, priorityOf } from "@/domain/alarms";
import { zoneName } from "@/domain/factory";
import { formatPercent } from "@/domain/kpi";
import { formatDateTime, kstToday } from "@/domain/time";
import { Badge, Card, DataAge, KpiTile, PageHeader, StatusLamp } from "@/design-system";
import { FactoryMap, MapLegend } from "@/factory-map";
import { useEquipmentRows, useMergedAlarms, useUnackedAlarmCount, useVehicleList } from "@/realtime/hooks";
import { connectionAtom, inspectionFeedAtom, selectedVinAtom } from "@/realtime/store";
import { useSetAtom } from "jotai";
import { useRouter } from "next/navigation";

export function Overview() {
  const today = kstToday();
  const router = useRouter();
  const vehicles = useVehicleList();
  const { rows: equipments } = useEquipmentRows();
  const { alarms } = useMergedAlarms(100);
  const quality = useQuality(today);
  const inspections = useAtomValue(inspectionFeedAtom);
  const connection = useAtomValue(connectionAtom);
  const setSelected = useSetAtom(selectedVinAtom);

  const unacked = useUnackedAlarmCount();
  const abnormal = equipments.filter((e) => e.status !== "RUN");
  const lastLocationAt = useMemo(() => vehicles.reduce((m, v) => Math.max(m, v.receivedAt), 0) || null, [vehicles]);
  const byZone = useMemo(() => {
    const m: Record<string, number> = {};
    for (const v of vehicles) if (v.zoneId) m[v.zoneId] = (m[v.zoneId] ?? 0) + 1;
    return m;
  }, [vehicles]);
  const q = quality.data;
  const openDefects = q ? q.defects - q.repaired : null;
  const linkStale = connection.state === "offline";

  return (
    <div className="space-y-3">
      <PageHeader title="공장 현황" description="스마트태그 위치·설비·품질·알람을 한 화면에서 확인합니다." />

      <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6">
        <KpiTile testId="kpi-vehicles" label="라인 내 차량" value={vehicles.length} unit="대" hint={<DataAge lastAt={lastLocationAt} />} stale={linkStale} />
        <KpiTile
          label="설비 이상"
          value={abnormal.length}
          unit={`/ ${equipments.length}`}
          tone={abnormal.some((e) => e.status === "ALARM") ? "critical" : abnormal.length ? "caution" : "normal"}
          hint={abnormal.map((e) => e.equipId).join(", ") || "전 설비 가동"}
        />
        <KpiTile testId="kpi-unacked" label="미확인 알람" value={`${unacked.count}${unacked.capped ? "+" : ""}`} unit="건" tone={unacked.critical ? "critical" : unacked.count ? "caution" : "normal"} />
        <KpiTile testId="kpi-ng-rate" label="검사 NG율(오늘)" value={q ? formatPercent(q.ngRate) : "-"} hint={q ? `검사 ${q.inspected}건 · NG ${q.ngCount}건` : undefined} tone={q && q.ngRate > 0.3 ? "warning" : "normal"} />
        <KpiTile label="직행률(오늘)" value={q ? formatPercent(q.firstPassYield) : "-"} hint={q ? `직행 ${q.firstPassVehicles}대` : undefined} />
        <KpiTile label="미결 결함" value={openDefects ?? "-"} unit="건" tone={openDefects ? "caution" : "normal"} hint="수리 대기" />
      </div>

      <Card
        title="공장 맵 (BODY → PAINT → TRIM → INSP, NG 시 REPAIR 경유 재검사)"
        actions={
          <>
            <MapLegend />
            <DataAge lastAt={lastLocationAt} />
          </>
        }
        stale={linkStale}
      >
        <FactoryMap
          height={300}
          onSelect={(vin) => {
            if (!vin) return;
            setSelected(vin);
            router.push(`/tracking?vin=${vin}`);
          }}
        />
        <div className="mt-2 flex flex-wrap gap-2 text-xs text-muted">
          {["BODY", "PAINT", "TRIM", "INSP", "REPAIR"].map((z) => (
            <span key={z}>
              {zoneName(z)} <b className="text-text">{byZone[z] ?? 0}</b>대
            </span>
          ))}
        </div>
      </Card>

      <div className="grid gap-3 lg:grid-cols-3">
        <Card title="설비 상태" actions={<Link className="text-xs text-accent" href="/equipment">상세</Link>}>
          <ul className="divide-y divide-border">
            {equipments.map((e) => (
              <li key={e.equipId} className="flex items-center justify-between py-1.5 text-sm" data-testid={`equip-${e.equipId}`}>
                <span className="font-mono">{e.equipId}</span>
                <StatusLamp status={e.status} />
                <span className="w-16 text-right text-muted">{e.counter ?? "-"}</span>
                <DataAge lastAt={e.receivedAt} compact />
              </li>
            ))}
          </ul>
        </Card>

        <Card title="최근 알람" actions={<Link className="text-xs text-accent" href="/alarms">알람 센터</Link>}>
          <ul className="space-y-1" data-testid="recent-alarms">
            {alarms.slice(0, 8).map((a) => {
              const p = priorityOf(a.level, a.source);
              return (
                <li key={a.key} className="flex items-start gap-2 text-sm">
                  <Badge tone={p === 1 ? "critical" : p === 2 ? "caution" : "normal"}>{PRIORITY_LABEL[p]}</Badge>
                  <span className="min-w-0 flex-1 truncate" title={a.message}>
                    <b className="font-mono text-xs">{a.source}</b> {a.message}
                  </span>
                  {a.acked && <span className="text-xs text-muted">확인</span>}
                </li>
              );
            })}
            {alarms.length === 0 && <li className="text-sm text-muted">알람 없음</li>}
          </ul>
        </Card>

        <Card title="검사 판정(실시간)" actions={<Link className="text-xs text-accent" href="/quality">품질</Link>}>
          <ul className="space-y-1" data-testid="inspection-feed">
            {inspections.slice(0, 8).map((i) => (
              <li key={`${i.vin}-${i.judgedAt}`} className="flex items-center gap-2 text-sm">
                <Badge tone={i.result === "NG" ? "critical" : "normal"}>{i.result === "NG" ? "▲ NG" : "OK"}</Badge>
                <span className="font-mono text-xs">{i.vin}</span>
                {i.defectCode && <span className="text-xs text-critical">{i.defectCode}</span>}
                <span className="ml-auto text-xs text-muted">{formatDateTime(i.judgedAt).slice(-8)}</span>
              </li>
            ))}
            {inspections.length === 0 && <li className="text-sm text-muted">판정 대기 중</li>}
          </ul>
        </Card>
      </div>
    </div>
  );
}
