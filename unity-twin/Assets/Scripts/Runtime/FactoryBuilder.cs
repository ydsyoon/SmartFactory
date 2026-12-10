using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>FactoryLayout 으로 공장 바닥·구역·라인·설비를 절차적으로 생성한다 (씬/프리팹 불필요).</summary>
    public static class FactoryBuilder
    {
        public static Vector3 ToWorld(float x, float y, float scale, float height = 0f)
        {
            FactoryLayout.ToWorld(x, y, scale, out float wx, out float wz);
            return new Vector3(wx, height, wz);
        }

        /// <returns>equipId → 마커</returns>
        public static Dictionary<string, EquipmentMarker> Build(Transform root, float scale)
        {
            var env = new GameObject("Environment").transform;
            env.SetParent(root, false);

            float w = FactoryLayout.Width * scale;
            float d = FactoryLayout.Depth * scale;

            // 바닥 (구역 바깥 여유 20m)
            TwinVisuals.Box("Ground", env, new Vector3(w / 2f, -0.3f, -d / 2f), new Vector3(w + 40f * scale, 0.5f, d + 40f * scale),
                TwinVisuals.SharedMaterial(new Color(0.23f, 0.25f, 0.28f)), keepCollider: true);

            foreach (var z in FactoryLayout.Zones) BuildZone(env, z, scale);
            BuildTrack(env, scale);

            var markers = new Dictionary<string, EquipmentMarker>();
            var eqRoot = new GameObject("Equipments").transform;
            eqRoot.SetParent(root, false);
            foreach (var def in FactoryLayout.Equipments)
            {
                markers[def.EquipId] = EquipmentMarker.Create(eqRoot, def, ToWorld(def.X, def.Y, scale));
            }
            return markers;
        }

        private static void BuildZone(Transform env, ZoneDef z, float scale)
        {
            var center = ToWorld(z.CenterX, z.CenterY, scale, 0.02f);
            var size = new Vector3(z.Width * scale - 0.6f, 0.04f, z.Depth * scale - 0.6f);
            var color = TwinVisuals.Hex(z.Color);
            // 밝은 파스텔 색은 조명 아래서 너무 하얗게 보여 약간 어둡게 한다.
            TwinVisuals.Box("Zone " + z.ZoneId, env, center, size, TwinVisuals.SharedMaterial(Color.Lerp(color, Color.black, 0.15f)));

            // 바닥에 눕힌 구역명 (위에서 보기용)
            var label = TwinVisuals.Text("ZoneLabel " + z.ZoneId, env,
                ToWorld(z.CenterX, z.Y0 + z.Depth - 6f, scale, 0.1f),
                $"{z.Name} {z.ZoneId}", 0.6f * scale, new Color(0.15f, 0.15f, 0.2f));
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // 구역 경계선
            var border = TwinVisuals.SharedMaterial(new Color(0.95f, 0.8f, 0.2f));
            float x0 = z.X0, x1 = z.X0 + z.Width, y0 = z.Y0, y1 = z.Y0 + z.Depth;
            Line(env, x0, y0, x1, y0, scale, border);
            Line(env, x0, y1, x1, y1, scale, border);
            Line(env, x0, y0, x0, y1, scale, border);
            Line(env, x1, y0, x1, y1, scale, border);
        }

        private static void BuildTrack(Transform env, float scale)
        {
            var track = TwinVisuals.SharedMaterial(new Color(0.32f, 0.33f, 0.36f));
            // 메인 라인: 레일 두 줄
            for (int side = -1; side <= 1; side += 2)
            {
                float y = FactoryLayout.LineY + side * 1.2f;
                Strip(env, "Rail", -5f, y, FactoryLayout.Width + 10f, y, 0.3f, scale, track);
            }
            // 검사 NG → 수리 → 재검사 분기선
            var repair = FactoryLayout.FindZone("Z-REPAIR");
            if (repair != null)
            {
                Strip(env, "RepairSpur", repair.CenterX, FactoryLayout.LineY, repair.CenterX, repair.CenterY, 1.6f, scale,
                    TwinVisuals.SharedMaterial(new Color(0.75f, 0.3f, 0.3f)));
            }
        }

        private static void Line(Transform env, float x0, float y0, float x1, float y1, float scale, Material m)
            => Strip(env, "Border", x0, y0, x1, y1, 0.3f, scale, m);

        private static void Strip(Transform env, string name, float x0, float y0, float x1, float y1, float width,
                                  float scale, Material m)
        {
            Vector3 a = ToWorld(x0, y0, scale, 0.06f);
            Vector3 b = ToWorld(x1, y1, scale, 0.06f);
            Vector3 dir = b - a;
            var go = TwinVisuals.Box(name, env, (a + b) / 2f, new Vector3(width * scale, 0.04f, dir.magnitude + width * scale), m);
            if (dir.sqrMagnitude > 0f) go.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>씬에 조명이 없으면 방향광을 만든다.</summary>
        public static void EnsureLight()
        {
#if UNITY_2023_1_OR_NEWER
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
            var lights = Object.FindObjectsOfType<Light>();
#endif
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional) return;
            }
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
        }
    }
}
