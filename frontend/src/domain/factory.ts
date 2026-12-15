/** 공장 레이아웃·코드 마스터. 좌표는 tag_db.zone 폴리곤(미터)과 동일하다. */

export type ZoneId = "BODY" | "PAINT" | "TRIM" | "INSP" | "REPAIR";

export interface Zone {
  id: ZoneId;
  name: string;
  x: number;
  y: number;
  width: number;
  height: number;
}

export const ZONES: readonly Zone[] = [
  { id: "BODY", name: "차체", x: 0, y: 0, width: 100, height: 50 },
  { id: "PAINT", name: "도장", x: 100, y: 0, width: 100, height: 50 },
  { id: "TRIM", name: "의장", x: 200, y: 0, width: 100, height: 50 },
  { id: "INSP", name: "검사", x: 300, y: 0, width: 100, height: 50 },
  { id: "REPAIR", name: "수리", x: 300, y: 50, width: 100, height: 30 },
];

export const FACTORY_EXTENT = { minX: 0, minY: 0, maxX: 400, maxY: 80 } as const;

export const PROCESS_ORDER: readonly ZoneId[] = ["BODY", "PAINT", "TRIM", "INSP"];

export const EQUIPMENTS = [
  { equipId: "EQ-BODY-01", processCode: "BODY" },
  { equipId: "EQ-PAINT-01", processCode: "PAINT" },
  { equipId: "EQ-TRIM-01", processCode: "TRIM" },
  { equipId: "EQ-INSP-01", processCode: "INSP" },
] as const;

export const DEFECT_CODES: Record<string, string> = {
  PT01: "도장",
  BD02: "차체",
  AS03: "조립",
  EL04: "전장",
};

export function locateZone(x: number, y: number): ZoneId | null {
  // 경계는 하한 포함/상한 제외. 마지막 구역의 오른쪽·아래 끝은 포함한다.
  for (const z of ZONES) {
    const inX = x >= z.x && (x < z.x + z.width || (x === z.x + z.width && x === FACTORY_EXTENT.maxX));
    const inY = y >= z.y && (y < z.y + z.height || (y === z.y + z.height && y === FACTORY_EXTENT.maxY));
    if (inX && inY) return z.id;
  }
  return null;
}

export function zoneName(id: string | null | undefined): string {
  const code = normalizeZoneId(id ?? null);
  return ZONES.find((z) => z.id === code)?.name ?? id ?? "-";
}

/** tag_db.zone 의 zone_id(`Z-INSP`)를 공정 코드(`INSP`)로 맞춘다. 이미 공정 코드면 그대로 둔다. */
export function normalizeZoneId(id: string | null): string | null {
  return id ? id.replace(/^Z-/, "") : null;
}

const VIN_PATTERN = /^[A-HJ-NPR-Z0-9]{17}$/;

export function isValidVin(vin: string): boolean {
  return VIN_PATTERN.test(vin);
}
