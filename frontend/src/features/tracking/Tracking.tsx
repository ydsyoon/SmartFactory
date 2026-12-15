"use client";

import { useAtom, useAtomValue } from "jotai";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import { useVehicleHistory, useVehicleLocation } from "@/api/queries";
import { zoneName } from "@/domain/factory";
import { formatAge, formatDateTime } from "@/domain/time";
import { Badge, Button, Card, DataAge, Field, inputClass, PageHeader, QueryState } from "@/design-system";
import { FactoryMap, MapLegend } from "@/factory-map";
import { useVehicleList } from "@/realtime/hooks";
import { ngVinsAtom, nowAtom, selectedVinAtom } from "@/realtime/store";
import { useReplay, REPLAY_SPEEDS } from "./useReplay";

const RANGES = [
  { label: "최근 10분", minutes: 10 },
  { label: "최근 1시간", minutes: 60 },
  { label: "최근 6시간", minutes: 360 },
];

export function Tracking() {
  const router = useRouter();
  const params = useSearchParams();
  const [selected, setSelected] = useAtom(selectedVinAtom);
  const vehicles = useVehicleList();
  const ngVins = useAtomValue(ngVinsAtom);
  const now = useAtomValue(nowAtom);
  const [search, setSearch] = useState("");
  const [rangeMinutes, setRangeMinutes] = useState(10);
  const [heatmap, setHeatmap] = useState(false);
  const [range, setRange] = useState<{ from: string; to: string } | null>(null);

  // URL ?vin= 과 선택 상태 동기화(공유 링크)
  const urlVin = params.get("vin");
  useEffect(() => {
    if (urlVin) setSelected(urlVin);
  }, [urlVin, setSelected]);

  const select = (vin: string | null) => {
    setSelected(vin);
    setRange(null);
    router.replace(vin ? `/tracking?vin=${vin}` : "/tracking", { scroll: false });
  };

  const location = useVehicleLocation(selected);
  const history = useVehicleHistory(selected, range?.from ?? "", range?.to ?? "");
  const points = useMemo(() => (range ? (history.data ?? []) : []), [history.data, range]);
  const replay = useReplay(points);

  const list = useMemo(() => {
    const q = search.trim().toUpperCase();
    return vehicles
      .filter((v) => v.vin && (!q || v.vin.includes(q) || v.tagId.toUpperCase().includes(q)))
      .sort((a, b) => (a.zoneId ?? "").localeCompare(b.zoneId ?? "") || (a.vin ?? "").localeCompare(b.vin ?? ""));
  }, [vehicles, search]);

  const live = vehicles.find((v) => v.vin === selected);

  const loadHistory = () => {
    const to = new Date();
    const from = new Date(to.getTime() - rangeMinutes * 60_000);
    setRange({ from: from.toISOString(), to: to.toISOString() });
  };

  return (
    <div className="space-y-3">
      <PageHeader
        title="차량 위치추적"
        description="실시간 위치, 이동 궤적, 시점 재생(Time-travel). 맵에서 차량을 클릭하거나 VIN 으로 검색하세요."
        actions={
          <label className="flex items-center gap-1 text-sm">
            <input type="checkbox" checked={heatmap} onChange={(e) => setHeatmap(e.target.checked)} /> 체류 열지도
          </label>
        }
      />
      <div className="grid gap-3 xl:grid-cols-[260px_1fr_320px]">
        <Card title={`라인 차량 ${list.length}대`}>
          <input
            className={`${inputClass} mb-2 w-full`}
            placeholder="VIN / 태그 검색"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            aria-label="VIN 또는 태그 검색"
          />
          <ul className="max-h-[420px] overflow-auto" data-testid="vehicle-list">
            {list.map((v) => (
              <li key={v.tagId}>
                <button
                  type="button"
                  onClick={() => select(v.vin)}
                  className={`flex w-full items-center gap-2 rounded px-1.5 py-1 text-left text-xs hover:bg-surface-2 ${v.vin === selected ? "bg-surface-2 font-semibold" : ""}`}
                >
                  <span className="w-10 text-muted">{zoneName(v.zoneId)}</span>
                  <span className="flex-1 truncate font-mono">{v.vin}</span>
                  {v.vin && ngVins[v.vin] && <span className="text-critical">▲NG</span>}
                </button>
              </li>
            ))}
          </ul>
        </Card>

        <Card title="공장 맵" actions={<MapLegend />}>
          <FactoryMap
            height={460}
            selectedVin={selected}
            onSelect={(vin) => vin && select(vin)}
            trail={replay.trail}
            replayPoint={replay.current}
            showHeatmap={heatmap}
          />
        </Card>

        <div className="space-y-3">
          <Card title="선택 차량" actions={selected && <Button size="sm" variant="ghost" onClick={() => select(null)}>해제</Button>}>
            {!selected ? (
              <p className="text-sm text-muted">차량을 선택하세요.</p>
            ) : (
              <dl className="grid grid-cols-[80px_1fr] gap-y-1 text-sm" data-testid="vehicle-detail">
                <dt className="text-muted">VIN</dt>
                <dd className="font-mono">{selected}</dd>
                <dt className="text-muted">모델</dt>
                <dd>{location.data?.model ?? "-"}</dd>
                <dt className="text-muted">현재 구역</dt>
                <dd>
                  {zoneName(live?.zoneId ?? location.data?.currentZoneId)}{" "}
                  {ngVins[selected] && <Badge tone="critical">▲ 검사 NG</Badge>}
                </dd>
                <dt className="text-muted">좌표</dt>
                <dd className="font-mono">
                  {live ? `${live.x.toFixed(1)}, ${live.y.toFixed(1)} m` : location.data?.x != null ? `${location.data.x}, ${location.data.y} m` : "-"}
                </dd>
                <dt className="text-muted">수신</dt>
                <dd className="flex items-center gap-2">
                  <DataAge lastAt={live?.receivedAt} compact />
                  <span className="text-xs text-muted">{live ? formatAge(live.receivedAt, now) : formatDateTime(location.data?.readAt)}</span>
                </dd>
              </dl>
            )}
          </Card>

          <Card title="시점 재생">
            <div className="flex items-end gap-2">
              <Field label="구간">
                <select className={inputClass} value={rangeMinutes} onChange={(e) => setRangeMinutes(Number(e.target.value))}>
                  {RANGES.map((r) => (
                    <option key={r.minutes} value={r.minutes}>
                      {r.label}
                    </option>
                  ))}
                </select>
              </Field>
              <Button variant="primary" disabled={!selected} onClick={loadHistory}>
                이력 불러오기
              </Button>
            </div>
            {range && (
              <div className="mt-3 space-y-2">
                <QueryState isLoading={history.isLoading} error={history.error}>
                  {points.length < 2 ? (
                    <p className="text-sm text-muted">해당 구간 이력이 없습니다.</p>
                  ) : (
                    <>
                      <input
                        type="range"
                        className="w-full"
                        min={0}
                        max={points.length - 1}
                        value={replay.index}
                        onChange={(e) => replay.seek(Number(e.target.value))}
                        aria-label="재생 위치"
                      />
                      <div className="flex items-center justify-between text-xs text-muted">
                        <span data-testid="replay-time">{formatDateTime(replay.current?.readAt)}</span>
                        <span>
                          {zoneName(replay.current?.zoneId)} · {replay.index + 1}/{points.length}
                        </span>
                      </div>
                      <div className="flex items-center gap-2">
                        <Button size="sm" variant="primary" onClick={replay.toggle}>
                          {replay.playing ? "일시정지" : "재생"}
                        </Button>
                        <select
                          className={inputClass}
                          value={replay.speed}
                          onChange={(e) => replay.setSpeed(Number(e.target.value))}
                          aria-label="재생 속도"
                        >
                          {REPLAY_SPEEDS.map((s) => (
                            <option key={s} value={s}>
                              {s}배속
                            </option>
                          ))}
                        </select>
                      </div>
                    </>
                  )}
                </QueryState>
              </div>
            )}
          </Card>
        </div>
      </div>
    </div>
  );
}
