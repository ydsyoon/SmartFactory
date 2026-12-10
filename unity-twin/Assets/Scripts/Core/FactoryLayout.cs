using System;

namespace SmartFactory.Twin.Core
{
    public sealed class ZoneDef
    {
        public string ZoneId { get; }
        public string ProcessCode { get; }
        public string Name { get; }
        public float X0 { get; }
        public float Y0 { get; }
        public float Width { get; }
        public float Depth { get; }
        /// <summary>바닥 색 (0xRRGGBB)</summary>
        public int Color { get; }

        public ZoneDef(string zoneId, string processCode, string name, float x0, float y0, float width, float depth, int color)
        {
            ZoneId = zoneId;
            ProcessCode = processCode;
            Name = name;
            X0 = x0;
            Y0 = y0;
            Width = width;
            Depth = depth;
            Color = color;
        }

        public float CenterX => X0 + Width / 2f;
        public float CenterY => Y0 + Depth / 2f;

        public bool Contains(float x, float y) => x >= X0 && x < X0 + Width && y >= Y0 && y < Y0 + Depth;
    }

    public sealed class EquipmentDef
    {
        public string EquipId { get; }
        public string ProcessCode { get; }
        public float X { get; }
        public float Y { get; }

        public EquipmentDef(string equipId, string processCode, float x, float y)
        {
            EquipId = equipId;
            ProcessCode = processCode;
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// 공장 좌표계(단위 m). tag_db.zone 폴리곤(V2/V3 마이그레이션), mes_db.equipment 시드, 웹 대시보드 ZONES 와 같은 값을 유지한다.
    /// x 0~400 을 100m 씩 BODY → PAINT → TRIM → INSP, 검사 NG 차량은 아래쪽 REPAIR(y 50~80) 를 경유해 재검사한다.
    /// </summary>
    public static class FactoryLayout
    {
        public const float Width = 400f;
        public const float Depth = 80f;
        /// <summary>메인 라인 중심선 y</summary>
        public const float LineY = 25f;

        public static readonly ZoneDef[] Zones =
        {
            new ZoneDef("Z-BODY", "BODY", "차체", 0, 0, 100, 50, 0xE3F2FD),
            new ZoneDef("Z-PAINT", "PAINT", "도장", 100, 0, 100, 50, 0xFFF3E0),
            new ZoneDef("Z-TRIM", "TRIM", "의장", 200, 0, 100, 50, 0xE8F5E9),
            new ZoneDef("Z-INSP", "INSP", "검사", 300, 0, 100, 50, 0xF3E5F5),
            new ZoneDef("Z-REPAIR", "REPAIR", "수리", 300, 50, 100, 30, 0xFFEBEE),
        };

        /// <summary>설비는 각 공정 구역 위쪽(라인 옆)에 둔다.</summary>
        public static readonly EquipmentDef[] Equipments =
        {
            new EquipmentDef("EQ-BODY-01", "BODY", 50, 8),
            new EquipmentDef("EQ-PAINT-01", "PAINT", 150, 8),
            new EquipmentDef("EQ-TRIM-01", "TRIM", 250, 8),
            new EquipmentDef("EQ-INSP-01", "INSP", 350, 8),
        };

        /// <summary>zoneId("Z-BODY") 또는 공정코드("BODY")로 구역을 찾는다.</summary>
        public static ZoneDef FindZone(string zoneIdOrProcess)
        {
            if (string.IsNullOrEmpty(zoneIdOrProcess)) return null;
            foreach (var z in Zones)
            {
                if (string.Equals(z.ZoneId, zoneIdOrProcess, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(z.ProcessCode, zoneIdOrProcess, StringComparison.OrdinalIgnoreCase))
                {
                    return z;
                }
            }
            return null;
        }

        /// <summary>좌표가 속한 구역. 어느 구역에도 없으면(라인 이탈) null.</summary>
        public static ZoneDef Locate(float x, float y)
        {
            foreach (var z in Zones)
            {
                if (z.Contains(x, y)) return z;
            }
            return null;
        }

        public static EquipmentDef FindEquipment(string equipId)
        {
            foreach (var e in Equipments)
            {
                if (e.EquipId == equipId) return e;
            }
            return null;
        }

        /// <summary>
        /// 공장 좌표(x, y) → 월드 평면(x, z). 위에서 내려다볼 때 웹 대시보드와 같은 방향(y 가 화면 아래쪽)이 되도록 z = -y.
        /// </summary>
        public static void ToWorld(float x, float y, float scale, out float worldX, out float worldZ)
        {
            worldX = x * scale;
            worldZ = -y * scale;
        }
    }
}
