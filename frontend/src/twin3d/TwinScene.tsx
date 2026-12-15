"use client";

import { Html, OrbitControls } from "@react-three/drei";
import { Canvas, type ThreeEvent } from "@react-three/fiber";
import { useAtom, useAtomValue } from "jotai";
import { useMemo } from "react";
import { EQUIPMENTS, ZONES } from "@/domain/factory";
import type { EquipmentStatus } from "@/domain/schemas";
import { useEquipmentRows, useVehicleList } from "@/realtime/hooks";
import { ngVinsAtom, selectedVinAtom } from "@/realtime/store";

/** 1m = 0.1 유닛. 공장 중심을 원점으로 둔다. */
const S = 0.1;
const CX = 200;
const CZ = 40;
const pos = (x: number, y: number): [number, number] => [(x - CX) * S, (y - CZ) * S];

const ZONE_COLOR: Record<string, string> = {
  BODY: "#9aa4b1",
  PAINT: "#a3a9b3",
  TRIM: "#98a1ad",
  INSP: "#a7adb6",
  REPAIR: "#b39a9a",
};

const LAMP_COLOR: Record<EquipmentStatus, string> = { RUN: "#7c8591", STOP: "#e0a422", ALARM: "#ff2d2d", UNKNOWN: "#4b5563" };

function Zones() {
  return (
    <>
      {ZONES.map((z) => {
        const [x, zPos] = pos(z.x + z.width / 2, z.y + z.height / 2);
        return (
          <group key={z.id} position={[x, 0, zPos]}>
            <mesh rotation={[-Math.PI / 2, 0, 0]} receiveShadow>
              <planeGeometry args={[z.width * S - 0.1, z.height * S - 0.1]} />
              <meshStandardMaterial color={ZONE_COLOR[z.id]} />
            </mesh>
            <Html position={[-(z.width * S) / 2 + 0.6, 0.05, -(z.height * S) / 2 + 0.4]} center style={{ pointerEvents: "none" }}>
              <span className="whitespace-nowrap rounded bg-black/50 px-1 text-[11px] text-white">
                {z.name} {z.id}
              </span>
            </Html>
          </group>
        );
      })}
    </>
  );
}

function StackLamps() {
  const { rows } = useEquipmentRows();
  return (
    <>
      {EQUIPMENTS.map((e) => {
        const zone = ZONES.find((z) => z.id === e.processCode)!;
        const status = rows.find((r) => r.equipId === e.equipId)?.status ?? "UNKNOWN";
        const [x, z] = pos(zone.x + zone.width - 4, zone.y + 3);
        return (
          <group key={e.equipId} position={[x, 0, z]}>
            <mesh position={[0, 0.5, 0]}>
              <cylinderGeometry args={[0.06, 0.06, 1, 12]} />
              <meshStandardMaterial color="#3a4049" />
            </mesh>
            <mesh position={[0, 1.1, 0]}>
              <cylinderGeometry args={[0.18, 0.18, 0.3, 16]} />
              <meshStandardMaterial color={LAMP_COLOR[status]} emissive={LAMP_COLOR[status]} emissiveIntensity={status === "ALARM" ? 1.5 : 0.3} />
            </mesh>
          </group>
        );
      })}
    </>
  );
}

function Vehicles() {
  const vehicles = useVehicleList();
  const ng = useAtomValue(ngVinsAtom);
  const [selected, setSelected] = useAtom(selectedVinAtom);
  return (
    <>
      {vehicles.map((v) => {
        const [x, z] = pos(v.x, v.y);
        const isNg = !!(v.vin && ng[v.vin]);
        const isSel = !!v.vin && v.vin === selected;
        const color = isSel ? "#f5c542" : isNg ? "#e02424" : v.vin ? "#3b6fb6" : "#8a919b";
        return (
          <group key={v.tagId} position={[x, 0.18, z]}>
            <mesh
              castShadow
              onClick={(e: ThreeEvent<MouseEvent>) => {
                e.stopPropagation();
                setSelected(v.vin);
              }}
            >
              <boxGeometry args={[0.45, 0.25, 0.22]} />
              <meshStandardMaterial color={color} />
            </mesh>
            {isNg && (
              <mesh position={[0, 0.25, 0]}>
                <sphereGeometry args={[0.07, 12, 12]} />
                <meshStandardMaterial color="#ff2d2d" emissive="#ff2d2d" emissiveIntensity={2} />
              </mesh>
            )}
            {isSel && (
              <Html position={[0, 0.5, 0]} center style={{ pointerEvents: "none" }}>
                <span className="whitespace-nowrap rounded bg-black/70 px-1 font-mono text-[11px] text-white">{v.vin}</span>
              </Html>
            )}
          </group>
        );
      })}
    </>
  );
}

export default function TwinScene({ height = 520 }: { height?: number }) {
  const camera = useMemo(() => ({ position: [0, 26, 30] as [number, number, number], fov: 45 }), []);
  return (
    <div style={{ height }} className="overflow-hidden rounded border border-border bg-[#1b1f24]" data-testid="twin-canvas">
      <Canvas shadows="percentage" camera={camera} dpr={[1, 2]}>
        <color attach="background" args={["#1b1f24"]} />
        <hemisphereLight intensity={0.6} />
        <directionalLight position={[10, 20, 10]} intensity={1.2} castShadow />
        <Zones />
        <StackLamps />
        <Vehicles />
        <OrbitControls makeDefault maxPolarAngle={Math.PI / 2.1} minDistance={8} maxDistance={70} />
      </Canvas>
    </div>
  );
}
