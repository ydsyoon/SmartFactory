"use client";

import dynamic from "next/dynamic";
import { useAtom, useAtomValue } from "jotai";
import { zoneName } from "@/domain/factory";
import { Badge, Button, Card, DataAge, PageHeader, StatusLamp } from "@/design-system";
import { FactoryMap } from "@/factory-map";
import { useEquipmentRows, useVehicleList } from "@/realtime/hooks";
import { ngVinsAtom, selectedVinAtom } from "@/realtime/store";

const TwinScene = dynamic(() => import("@/twin3d/TwinScene"), {
  ssr: false,
  loading: () => <div className="h-[520px] animate-pulse rounded border border-border bg-surface-2" />,
});

export function Twin() {
  const [selected, setSelected] = useAtom(selectedVinAtom);
  const vehicles = useVehicleList();
  const ng = useAtomValue(ngVinsAtom);
  const { rows } = useEquipmentRows();
  const vehicle = vehicles.find((v) => v.vin === selected);

  return (
    <div className="space-y-3">
      <PageHeader
        title="3D 디지털 트윈"
        description="웹 3D(React Three Fiber). 3D 또는 2D 맵에서 차량을 선택하면 두 화면의 선택이 함께 바뀝니다. Unity 트윈(unity-twin)과 같은 STOMP 데이터를 사용합니다."
      />
      <div className="grid gap-3 xl:grid-cols-[1fr_300px]">
        <TwinScene />
        <div className="space-y-3">
          <Card title="선택 차량" actions={selected && <Button size="sm" variant="ghost" onClick={() => setSelected(null)}>해제</Button>}>
            {vehicle ? (
              <dl className="grid grid-cols-[64px_1fr] gap-y-1 text-sm" data-testid="twin-selection">
                <dt className="text-muted">VIN</dt>
                <dd className="font-mono text-xs">{vehicle.vin}</dd>
                <dt className="text-muted">태그</dt>
                <dd className="font-mono text-xs">{vehicle.tagId}</dd>
                <dt className="text-muted">구역</dt>
                <dd>
                  {zoneName(vehicle.zoneId)} {vehicle.vin && ng[vehicle.vin] && <Badge tone="critical">▲ NG</Badge>}
                </dd>
                <dt className="text-muted">좌표</dt>
                <dd className="font-mono text-xs">
                  {vehicle.x.toFixed(1)}, {vehicle.y.toFixed(1)} m
                </dd>
                <dt className="text-muted">수신</dt>
                <dd>
                  <DataAge lastAt={vehicle.receivedAt} />
                </dd>
              </dl>
            ) : (
              <p className="text-sm text-muted">{selected ? "라인에서 벗어난 차량입니다." : "3D 차량 또는 아래 2D 맵을 클릭하세요."}</p>
            )}
          </Card>
          <Card title="설비 스택 램프">
            <ul className="space-y-1">
              {rows.map((r) => (
                <li key={r.equipId} className="flex items-center justify-between text-sm">
                  <span className="font-mono text-xs">{r.equipId}</span>
                  <StatusLamp status={r.status} />
                </li>
              ))}
            </ul>
          </Card>
          <Card title="2D 동기화 맵">
            <FactoryMap height={150} selectedVin={selected} onSelect={(vin) => vin && setSelected(vin)} showLabels={false} />
          </Card>
        </div>
      </div>
    </div>
  );
}
