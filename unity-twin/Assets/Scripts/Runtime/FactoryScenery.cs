using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartFactory.Twin
{
    public static class FactoryScenery
    {
        private const float L = FactoryLayout.LineY;
        private static MeshBatch solid;
        private static MeshBatch flat;

        private static Vector3 P(float fx, float h, float fy) => new Vector3(fx, h, -fy);

        private static void Box(MeshKit k, float x0, float x1, float h0, float h1, float y0, float y1)
        {
            k.AddBox(P((x0 + x1) * 0.5f, (h0 + h1) * 0.5f, (y0 + y1) * 0.5f),
                new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(h1 - h0), Mathf.Abs(y1 - y0)));
        }

        private static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        public static Dictionary<string, EquipmentMarker> Build(Transform root, float scale)
        {
            var env = new GameObject("Environment").transform;
            env.SetParent(root, false);
            env.localScale = Vector3.one * scale;

            var markers = new Dictionary<string, EquipmentMarker>();
            var eqRoot = new GameObject("Equipments").transform;
            eqRoot.SetParent(root, false);
            foreach (var def in FactoryLayout.Equipments)
            {
                markers[def.EquipId] = EquipmentMarker.Create(eqRoot, def, FactoryBuilder.ToWorld(def.X, def.Y, scale));
            }

            var dyn = new GameObject("Stations").transform;
            dyn.SetParent(env, false);
            StationActivity Station(string process)
            {
                EquipmentMarker source = null;
                foreach (var def in FactoryLayout.Equipments)
                {
                    if (def.ProcessCode == process && markers.TryGetValue(def.EquipId, out var m)) source = m;
                }
                return StationActivity.Create(dyn, process, source);
            }

            solid = new MeshBatch();
            flat = new MeshBatch();
            Ground(env);
            Floor();
            Structure();
            Conveyor();
            Body(dyn, Station("BODY"));
            Paint(dyn, Station("PAINT"));
            Trim(dyn, Station("TRIM"));
            var insp = Station("INSP");
            Inspection(dyn, insp);
            Repair(dyn);
            Yard(dyn);
            solid.Build(env, "Plant");
            flat.Build(env, "Plant Flat", ShadowCastingMode.Off);
            solid = null;
            flat = null;
            Labels(env);
            return markers;
        }

        private static void Ground(Transform env)
        {
            Box(flat[SceneryLook.Grass], -1100, 1500, -0.6f, -0.08f, -1000, 1100);
            Box(flat[SceneryLook.Asphalt], -60, 460, -0.4f, -0.02f, -60, 140);
            Box(flat[SceneryLook.Concrete], -10, 410, -0.3f, 0f, -20, 90);
            Box(solid[SceneryLook.Curb], -10.3f, 410.3f, -0.3f, 0.18f, 90f, 90.5f);
            for (int i = 0; i < 84; i++)
            {
                float x = -10f + i * 5f;
                Box(flat[i % 2 == 0 ? SceneryLook.LineYellow : SceneryLook.LineBlack], x, x + 5f, 0.18f, 0.185f, 90f, 90.5f);
            }

            var floor = new GameObject("Ground");
            floor.transform.SetParent(env, false);
            var col = floor.AddComponent<BoxCollider>();
            col.center = P(200, -0.25f, 40);
            col.size = new Vector3(520f, 0.5f, 200f);
        }

        private static void Floor()
        {
            foreach (var z in FactoryLayout.Zones)
            {
                var c = TwinVisuals.Hex(z.Color);
                var tint = Color.Lerp(new Color(0.5f, 0.53f, 0.55f), c * 0.82f, 0.3f);
                var m = TwinMaterials.Lit("Epoxy " + z.ZoneId, tint, 0f, 0.8f, TwinTextures.Epoxy, new Vector2(0.25f, 0.25f));
                Box(flat[m], z.X0 + 0.25f, z.X0 + z.Width - 0.25f, 0f, 0.02f, z.Y0 + 0.25f, z.Y0 + z.Depth - 0.25f);
            }

            var y = flat[SceneryLook.LineYellow];
            var w = flat[SceneryLook.LineWhite];
            const float h0 = 0.02f, h1 = 0.035f;
            foreach (var fy in new[] { L - 5f, L + 5f, 0.2f, 49.8f })
                Box(y, 0, 400, h0, h1, fy - 0.07f, fy + 0.07f);
            foreach (var fx in new[] { 0.2f, 100f, 200f, 300f, 399.8f })
            {
                Box(y, fx - 0.07f, fx + 0.07f, h0, h1, 0.2f, L - 5f);
                Box(y, fx - 0.07f, fx + 0.07f, h0, h1, L + 5f, 49.8f);
            }
            Box(y, 300, 400, h0, h1, 79.7f, 79.84f);
            Box(y, 300.1f, 300.24f, h0, h1, 50f, 80f);
            Box(y, 399.76f, 399.9f, h0, h1, 50f, 80f);

            var walk = flat[SceneryLook.Walkway];
            Box(walk, 0, 346, h0, 0.03f, 39.5f, 42.5f);
            Box(walk, 354, 400, h0, 0.03f, 39.5f, 42.5f);
            foreach (var fy in new[] { 39.45f, 42.55f })
            {
                Box(w, 0, 346, h0, h1, fy - 0.06f, fy + 0.06f);
                Box(w, 354, 400, h0, h1, fy - 0.06f, fy + 0.06f);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = 346.6f + i * 1.3f;
                Box(w, x, x + 0.65f, h0, h1, 39.5f, 42.5f);
            }
            for (int i = 0; i < 45; i++)
            {
                float x = 206f + i * 2f;
                Box(w, x, x + 1f, h0, h1, 35.95f, 36.05f);
            }
            foreach (var fx in new[] { 348.7f, 351.3f })
            {
                Box(w, fx - 0.06f, fx + 0.06f, 0.036f, 0.045f, L + 5.2f, 39.3f);
                Box(w, fx - 0.06f, fx + 0.06f, 0.036f, 0.045f, 42.7f, 59f);
            }
            for (int i = 0; i < 5; i++)
            {
                float fy = 45f + i * 3f;
                flat[SceneryLook.LineWhite].AddBeam(P(349, 0.04f, fy + 0.9f), P(350, 0.04f, fy + 1.6f), 0.12f, 0.01f);
                flat[SceneryLook.LineWhite].AddBeam(P(351, 0.04f, fy + 0.9f), P(350, 0.04f, fy + 1.6f), 0.12f, 0.01f);
            }

            float rx = DemoFeed.ReturnLaneX;
            for (int i = 0; i < 6; i++)
            {
                float x = rx - 3.9f + i * 1.3f;
                Box(w, x, x + 0.65f, h0, h1, 39.5f, 42.5f);
            }
            foreach (var fx in new[] { rx - 1.3f, rx + 1.3f })
            {
                Box(w, fx - 0.06f, fx + 0.06f, 0.036f, 0.045f, L + 5.2f, 39.3f);
                Box(w, fx - 0.06f, fx + 0.06f, 0.036f, 0.045f, 42.7f, fx < rx ? 75.8f : 73.2f);
            }
            Box(w, rx - 1.3f, 351.3f, 0.036f, 0.045f, 75.74f, 75.86f);
            Box(w, rx + 1.3f, 348.7f, 0.036f, 0.045f, 73.14f, 73.26f);
            foreach (var fx in new[] { 348.7f, 351.3f })
                Box(w, fx - 0.06f, fx + 0.06f, 0.036f, 0.045f, 71.1f, fx < 350f ? 73.2f : 75.8f);
            for (int i = 0; i < 5; i++)
            {
                float fy = 45f + i * 5f;
                w.AddBeam(P(rx - 1f, 0.04f, fy + 1.6f), P(rx, 0.04f, fy + 0.9f), 0.12f, 0.01f);
                w.AddBeam(P(rx + 1f, 0.04f, fy + 1.6f), P(rx, 0.04f, fy + 0.9f), 0.12f, 0.01f);
            }
            for (int i = 0; i < 4; i++)
            {
                float fx = 316f + i * 8f;
                w.AddBeam(P(fx + 1.6f, 0.04f, 73.5f), P(fx + 0.9f, 0.04f, 74.5f), 0.12f, 0.01f);
                w.AddBeam(P(fx + 1.6f, 0.04f, 75.5f), P(fx + 0.9f, 0.04f, 74.5f), 0.12f, 0.01f);
            }
        }

        private static void Structure()
        {
            var steel = solid[SceneryLook.Steel];
            var dark = solid[SceneryLook.SteelDark];
            var guard = solid[SceneryLook.Guard];
            var black = solid[SceneryLook.LineBlack];
            float[] rows = { -19.8f, 45f, 89.6f };
            for (int i = 0; i <= 20; i++)
            {
                float fx = i * 20f;
                foreach (var fy in rows)
                {
                    Box(steel, fx - 0.2f, fx + 0.2f, 0, 13.9f, fy - 0.2f, fy - 0.17f);
                    Box(steel, fx - 0.2f, fx + 0.2f, 0, 13.9f, fy + 0.17f, fy + 0.2f);
                    Box(steel, fx - 0.015f, fx + 0.015f, 0, 13.9f, fy - 0.17f, fy + 0.17f);
                    Box(dark, fx - 0.38f, fx + 0.38f, 0, 0.04f, fy - 0.38f, fy + 0.38f);
                    if (fy > -19f)
                    {
                        Box(guard, fx - 0.3f, fx + 0.3f, 0, 1.1f, fy - 0.3f, fy + 0.3f);
                        Box(black, fx - 0.305f, fx + 0.305f, 0.3f, 0.42f, fy - 0.305f, fy + 0.305f);
                        Box(black, fx - 0.305f, fx + 0.305f, 0.7f, 0.82f, fy - 0.305f, fy + 0.305f);
                    }
                }

                var top = P(fx, 13.8f, -20f);
                steel.AddBeam(P(fx, 13.8f, -20f), P(fx, 13.8f, 90f), 0.22f, 0.25f);
                steel.AddBeam(P(fx, 12.0f, -20f), P(fx, 12.0f, 90f), 0.2f, 0.2f);
                const int panels = 40;
                for (int k = 0; k < panels; k++)
                {
                    float a = -20f + k * 110f / panels;
                    float b = a + 110f / panels;
                    bool up = k % 2 == 0;
                    steel.AddBeam(P(fx, up ? 12.0f : 13.8f, a), P(fx, up ? 13.8f : 12.0f, b), 0.1f, 0.1f, Vector3.right);
                }
            }

            foreach (var fy in rows)
                steel.AddBeam(P(-10, 13.6f, fy), P(410, 13.6f, fy), 0.3f, 0.5f);
            for (int k = 0; k <= 20; k++)
            {
                float fy = -20f + k * 5.5f;
                steel.AddBeam(P(-10, 13.98f, fy), P(410, 13.98f, fy), 0.1f, 0.16f);
            }
            for (int k = 0; k < 10; k++)
            {
                float fy = -14.5f + k * 11f;
                solid[SceneryLook.Sprinkler].AddCylinder(P(-10, 12.9f, fy), P(410, 12.9f, fy), 0.05f, 6);
            }

            var galv = solid[SceneryLook.Galvanized];
            galv.AddCylinder(P(-10, 11.6f, 8), P(410, 11.6f, 8), 0.55f, 18);
            galv.AddCylinder(P(-10, 11.2f, 60), P(410, 11.2f, 60), 0.4f, 14);
            for (int i = 0; i <= 42; i++)
            {
                float fx = -10f + i * 10f;
                galv.AddCylinder(P(fx - 0.2f, 11.6f, 8), P(fx + 0.2f, 11.6f, 8), 0.59f, 18);
                Box(dark, fx - 0.03f, fx + 0.03f, 12.1f, 12.9f, 7.97f, 8.03f);
            }
            for (int i = 0; i < 21; i++)
            {
                float fx = 10f + i * 20f - 10f;
                galv.AddFrustum(P(fx, 11.2f, 60), P(fx, 10.2f, 60), 0.25f, 0.4f, 12);
                galv.AddFrustum(P(fx + 10f, 11.6f, 8), P(fx + 10f, 10.6f, 8), 0.3f, 0.5f, 12);
            }

            var housing = solid[SceneryLook.LampHousing];
            var glow = flat[SceneryLook.HighBay];
            foreach (var fy in new[] { -6f, 13f, L, 37f, 55f, 70f, 82f })
            {
                for (int i = 0; i < 20; i++)
                {
                    float fx = 10f + i * 20f;
                    dark.AddCylinder(P(fx, 11.0f, fy), P(fx, 12.0f, fy), 0.012f, 4, false);
                    housing.AddCylinder(P(fx, 11.25f, fy), P(fx, 11.0f, fy), 0.12f, 12);
                    housing.AddFrustum(P(fx, 11.0f, fy), P(fx, 10.6f, fy), 0.2f, 0.42f, 18);
                    glow.AddCylinder(P(fx, 10.62f, fy), P(fx, 10.58f, fy), 0.38f, 18);
                }
            }

            var wall = solid[SceneryLook.Wall];
            var blue = solid[SceneryLook.WallBlue];
            Box(wall, -10.3f, 410.3f, 0, 14, -20.4f, -20.15f);
            Box(blue, -10.3f, 410.3f, 0, 2.8f, -20.15f, -20.1f);
            Box(blue, -10.3f, 410.3f, 14f, 15f, -20.5f, -20.1f);
            for (int i = 0; i < 20; i++)
            {
                float x0 = i * 20f + 1.2f, x1 = i * 20f + 18.8f;
                Box(flat[SceneryLook.Window], x0, x1, 8.2f, 10.4f, -20.15f, -20.1f);
                for (int k = 0; k <= 8; k++)
                {
                    float x = x0 + (x1 - x0) * k / 8f;
                    Box(dark, x - 0.04f, x + 0.04f, 8.2f, 10.4f, -20.12f, -20.05f);
                }
                Box(dark, x0, x1, 8.15f, 8.25f, -20.12f, -20.04f);
                Box(dark, x0, x1, 9.27f, 9.33f, -20.12f, -20.05f);
                Box(dark, x0, x1, 10.35f, 10.45f, -20.12f, -20.04f);
            }
            foreach (var fx in new[] { 70f, 230f })
            {
                Box(solid[SceneryLook.Shutter], fx - 2.5f, fx + 2.5f, 0, 5f, -20.12f, -20.02f);
                for (int k = 0; k < 25; k++)
                    Box(dark, fx - 2.5f, fx + 2.5f, k * 0.2f + 0.08f, k * 0.2f + 0.1f, -20.03f, -20.0f);
                Box(guard, fx - 2.8f, fx - 2.5f, 0, 5.3f, -20.12f, -19.9f);
                Box(guard, fx + 2.5f, fx + 2.8f, 0, 5.3f, -20.12f, -19.9f);
                Box(guard, fx - 2.8f, fx + 2.8f, 5f, 5.3f, -20.12f, -19.9f);
            }
            Box(solid[SceneryLook.Sign], 176f, 224f, 11.2f, 12.8f, -20.1f, -19.95f);

            foreach (var side in new[] { -1, 1 })
            {
                float x0 = side < 0 ? -10.3f : 410.05f, x1 = x0 + 0.25f;
                float bx0 = side < 0 ? x1 : x0 - 0.05f, bx1 = bx0 + 0.05f;
                Box(wall, x0, x1, 0, 14, -20.4f, L - 5f);
                Box(wall, x0, x1, 0, 14, L + 5f, 90f);
                Box(wall, x0, x1, 6f, 14, L - 5f, L + 5f);
                Box(blue, bx0, bx1, 0, 2.8f, -20.1f, L - 5f);
                Box(blue, bx0, bx1, 0, 2.8f, L + 5f, 90f);
                Box(guard, bx0 - 0.1f, bx1 + 0.1f, 0, 6f, L - 5.3f, L - 5f);
                Box(guard, bx0 - 0.1f, bx1 + 0.1f, 0, 6f, L + 5f, L + 5.3f);
                Box(guard, bx0 - 0.1f, bx1 + 0.1f, 5.7f, 6f, L - 5f, L + 5f);
                Box(solid[SceneryLook.Shutter], x0, x1, 5.2f, 5.7f, L - 5f, L + 5f);
            }
        }

        private static void Conveyor()
        {
            var frame = solid[SceneryLook.Frame];
            var roller = solid[SceneryLook.Roller];
            var dark = solid[SceneryLook.SteelDark];
            foreach (var s in new[] { -1f, 1f })
            {
                Box(frame, 0, 200, 0.24f, 0.43f, L + s * 0.82f, L + s * 0.92f);
                Box(dark, 0, 200, 0.2f, 0.32f, L + s * 0.95f, L + s * 1.05f);
            }
            for (int i = 0; i <= 66; i++)
            {
                float x = i * 3f + 0.5f;
                Box(dark, x - 0.04f, x + 0.04f, 0.24f, 0.28f, L - 0.82f, L + 0.82f);
                foreach (var s in new[] { -1f, 1f })
                {
                    Box(frame, x - 0.04f, x + 0.04f, 0, 0.24f, L + s * 0.83f, L + s * 0.91f);
                    Box(dark, x - 0.1f, x + 0.1f, 0, 0.015f, L + s * 0.78f, L + s * 0.96f);
                }
            }
            for (int i = 0; i < 571; i++)
            {
                float x = 0.2f + i * 0.35f;
                roller.AddCylinder(P(x, 0.34f, L - 0.8f), P(x, 0.34f, L + 0.8f), 0.06f, 10, false);
            }

            Box(flat[SceneryLook.Slat], 200, 400, -0.02f, 0.025f, L - 1.3f, L + 1.3f);
            foreach (var s in new[] { -1f, 1f })
            {
                Box(flat[SceneryLook.Checker], 200, 400, -0.02f, 0.03f, L + s * 1.3f, L + s * 1.7f);
                Box(flat[SceneryLook.LineYellow], 200, 400, 0.03f, 0.034f, L + s * 1.62f, L + s * 1.7f);
            }

            Box(flat[SceneryLook.Pit], 198, 202, -0.02f, 0.03f, L - 1.2f, L + 1.2f);
            foreach (var s in new[] { -1f, 1f })
            {
                Box(solid[SceneryLook.Guard], 198, 202, 0, 0.9f, L + s * 1.3f, L + s * 1.45f);
                Box(dark, 198.1f, 198.3f, 0.9f, 2.6f, L + s * 1.3f, L + s * 1.45f);
                Box(dark, 201.7f, 201.9f, 0.9f, 2.6f, L + s * 1.3f, L + s * 1.45f);
            }
            Box(dark, 198.1f, 201.9f, 2.5f, 2.7f, L - 1.45f, L + 1.45f);
        }

        private static void Fence(float x0, float x1, float fy, params float[] gaps)
        {
            var post = solid[SceneryLook.FencePost];
            var mesh = flat[SceneryLook.FenceMesh];
            float x = x0;
            while (x < x1 - 0.01f)
            {
                float next = Mathf.Min(x + 2f, x1);
                bool gap = false;
                foreach (var g in gaps) if (g >= x && g < next) gap = true;
                Box(post, x - 0.04f, x + 0.04f, 0, 2.2f, fy - 0.04f, fy + 0.04f);
                if (!gap)
                {
                    Box(post, x, next, 2.12f, 2.2f, fy - 0.025f, fy + 0.025f);
                    Box(post, x, next, 0.12f, 0.18f, fy - 0.025f, fy + 0.025f);
                    Box(mesh, x + 0.04f, next - 0.04f, 0.18f, 2.12f, fy - 0.008f, fy + 0.008f);
                }
                x = next;
            }
            Box(post, x1 - 0.04f, x1 + 0.04f, 0, 2.2f, fy - 0.04f, fy + 0.04f);
        }

        private static void FenceAcross(float fx, float y0, float y1)
        {
            var post = solid[SceneryLook.FencePost];
            var mesh = flat[SceneryLook.FenceMesh];
            Box(post, fx - 0.04f, fx + 0.04f, 0, 2.2f, y0 - 0.04f, y0 + 0.04f);
            Box(post, fx - 0.04f, fx + 0.04f, 0, 2.2f, y1 - 0.04f, y1 + 0.04f);
            Box(post, fx - 0.025f, fx + 0.025f, 2.12f, 2.2f, y0, y1);
            Box(mesh, fx - 0.008f, fx + 0.008f, 0.18f, 2.12f, y0 + 0.04f, y1 - 0.04f);
        }

        private static void Beacon(Transform dyn, StationActivity st, float fx, float h, float fy)
        {
            var k = new MeshKit();
            k.AddCylinder(Vector3.zero, new Vector3(0, 0.22f, 0), 0.09f, 16);
            var cap = new MeshKit();
            cap.AddCylinder(new Vector3(0, -0.05f, 0), Vector3.zero, 0.1f, 16);
            var go = new GameObject("Beacon");
            go.transform.SetParent(dyn, false);
            go.transform.localPosition = P(fx, h, fy);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.Combine("Station Beacon", k, cap);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { st.Beacon, SceneryLook.SteelDark };
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Body(Transform dyn, StationActivity st)
        {
            var dark = solid[SceneryLook.SteelDark];
            var guard = solid[SceneryLook.Guard];
            int n = 0;
            foreach (var c in new[] { 20f, 50f, 80f })
            {
                for (int i = 0; i < 4; i++)
                {
                    float fx = c + (i % 2 == 0 ? -2.4f : 2.4f);
                    float fy = L + (i < 2 ? -2.6f : 2.6f);
                    Box(dark, fx - 0.55f, fx + 0.55f, 0, 0.5f, fy - 0.55f, fy + 0.55f);
                    Box(guard, fx - 0.56f, fx + 0.56f, 0.44f, 0.5f, fy - 0.56f, fy + 0.56f);
                    TwinRobot.Create(dyn, P(fx, 0.5f, fy), P(fx, 0, L), RobotTool.WeldGun, st, n++ * 0.137f, 30f);
                    float cy = fy + (i < 2 ? -1.4f : 1.4f);
                    Box(solid[SceneryLook.Cabinet], fx - 0.35f, fx + 0.35f, 0, 1.6f, cy - 0.3f, cy + 0.3f);
                    Box(dark, fx - 0.36f, fx + 0.36f, 1.6f, 1.66f, cy - 0.31f, cy + 0.31f);
                }

                if (c == 50f)
                {
                    foreach (var x in new[] { 47.4f, 52.6f })
                    foreach (var s in new[] { -1f, 1f })
                        Box(dark, x - 0.15f, x + 0.15f, 0, 3.0f, L + s * 1.55f, L + s * 1.85f);
                    foreach (var s in new[] { -1f, 1f })
                    {
                        Box(dark, 47.25f, 52.75f, 2.8f, 3.1f, L + s * 1.55f, L + s * 1.85f);
                        for (int k = 0; k < 4; k++)
                        {
                            float x = 48.2f + k * 1.2f;
                            Box(guard, x - 0.12f, x + 0.12f, 1.2f, 1.5f, L + s * 1.2f, L + s * 1.55f);
                            Box(guard, x - 0.06f, x + 0.06f, 1.5f, 2.8f, L + s * 1.62f, L + s * 1.78f);
                        }
                    }
                    Box(dark, 47.25f, 47.55f, 2.8f, 3.1f, L - 1.85f, L + 1.85f);
                    Box(dark, 52.45f, 52.75f, 2.8f, 3.1f, L - 1.85f, L + 1.85f);
                }
                else
                {
                    foreach (var x in new[] { c - 1.6f, c + 1.6f })
                    foreach (var s in new[] { -1f, 1f })
                    {
                        Box(guard, x - 0.15f, x + 0.15f, 0, 0.9f, L + s * 1.0f, L + s * 1.3f);
                        Box(dark, x - 0.08f, x + 0.08f, 0.9f, 1.1f, L + s * 1.0f, L + s * 1.15f);
                    }
                }
            }

            Fence(1, 99, 19.2f, 35f, 65f);
            Fence(1, 99, 30.8f, 34f, 66f);
            foreach (var fx in new[] { 35f, 65f })
            {
                FenceAcross(fx, 19.2f, L - 2.0f);
                FenceAcross(fx, L + 2.0f, 30.8f);
            }

            int p = 0;
            foreach (var fx in new[] { 6f, 12f, 26f, 32f, 60f, 68f, 86f, 93f })
            {
                float h = 0.25f + Hash(p++, 3) * 0.45f;
                Box(solid[SceneryLook.Pallet], fx - 0.6f, fx + 0.6f, 0, 0.14f, 14.5f, 15.5f);
                Box(solid[SceneryLook.SheetMetal], fx - 0.55f, fx + 0.55f, 0.14f, 0.14f + h, 14.55f, 15.45f);
                for (int k = 0; k < 5; k++)
                {
                    float y = 0.14f + h * (k + 1) / 6f;
                    Box(dark, fx - 0.556f, fx + 0.556f, y - 0.004f, y + 0.004f, 14.55f, 15.45f);
                }
            }
            Beacon(dyn, st, 1f, 2.2f, 19.2f);
            Beacon(dyn, st, 99f, 2.2f, 30.8f);
        }

        private static void Paint(Transform dyn, StationActivity st)
        {
            var frame = solid[SceneryLook.BoothFrame];
            var glass = flat[SceneryLook.BoothGlass];
            var light = flat[SceneryLook.BoothLight];
            const float x0 = 110f, x1 = 160f, y0 = 19f, y1 = 31f, h = 5f;
            for (float x = x0; x <= x1 + 0.01f; x += 5f)
            {
                foreach (var fy in new[] { y0, y1 })
                    Box(frame, x - 0.1f, x + 0.1f, 0, h, fy - 0.1f, fy + 0.1f);
                Box(frame, x - 0.08f, x + 0.08f, h - 0.25f, h, y0, y1);
            }
            foreach (var fy in new[] { y0, y1 })
            {
                Box(frame, x0, x1, h - 0.25f, h, fy - 0.12f, fy + 0.12f);
                Box(frame, x0, x1, 0, 0.6f, fy - 0.05f, fy + 0.05f);
                Box(glass, x0, x1, 0.6f, h - 0.25f, fy - 0.015f, fy + 0.015f);
            }
            Box(glass, x0, x1, h - 0.03f, h, y0, y1);
            foreach (var fx in new[] { x0, x1 })
            {
                Box(frame, fx - 0.12f, fx + 0.12f, 3.0f, h, y0, y1);
                Box(glass, fx - 0.015f, fx + 0.015f, 0.6f, 3.0f, y0, L - 2.2f);
                Box(glass, fx - 0.015f, fx + 0.015f, 0.6f, 3.0f, L + 2.2f, y1);
            }
            foreach (var fy in new[] { 20.5f, 23f, 27f, 29.5f })
                Box(light, x0 + 0.5f, x1 - 0.5f, h - 0.32f, h - 0.26f, fy - 0.12f, fy + 0.12f);
            Box(flat[SceneryLook.Checker], x0, x1, -0.02f, 0.03f, y0, L - 1.1f);
            Box(flat[SceneryLook.Checker], x0, x1, -0.02f, 0.03f, L + 1.1f, y1);

            int n = 0;
            foreach (var s in new[] { -1f, 1f })
            {
                float fy = L + s * 3.0f;
                Box(frame, 112f, 158f, 1.0f, 1.2f, fy - 0.28f, fy + 0.28f);
                Box(solid[SceneryLook.SteelDark], 112f, 158f, 1.2f, 1.24f, fy - 0.1f, fy + 0.1f);
                for (float x = 112f; x <= 158.1f; x += 4f)
                    Box(frame, x - 0.12f, x + 0.12f, 0, 1.0f, fy - 0.12f, fy + 0.12f);
                foreach (var fx in new[] { 118f, 132f, 146f })
                {
                    TwinRobot.Create(dyn, P(fx + s * 0.5f, 1.2f, fy), P(fx + s * 0.5f, 0, L), RobotTool.PaintBell, st,
                        n++ * 0.19f, 26f);
                }
            }

            var oven = solid[SceneryLook.Oven];
            var dark = solid[SceneryLook.SteelDark];
            var galv = solid[SceneryLook.Galvanized];
            Box(oven, 168, 196, 0, 4.5f, 19, 31);
            for (float x = 168f; x <= 196.1f; x += 4f)
                Box(dark, x - 0.05f, x + 0.05f, 0, 4.52f, 18.98f, 31.02f);
            Box(dark, 167.9f, 196.1f, 0, 0.3f, 18.95f, 31.05f);
            foreach (var fx in new[] { 167.97f, 196.03f })
                Box(flat[SceneryLook.Pit], fx - 0.03f, fx + 0.03f, 0.3f, 2.6f, L - 1.3f, L + 1.3f);
            Box(oven, 175, 179, 4.5f, 6.2f, 20.5f, 24.5f);
            Box(oven, 185, 189, 4.5f, 6.2f, 20.5f, 24.5f);
            foreach (var fx in new[] { 172f, 182f, 192f })
                galv.AddCylinder(P(fx, 4.5f, 28), P(fx, 8.6f, 28), 0.45f, 16);
            galv.AddCylinder(P(170, 8.6f, 28), P(194, 8.6f, 28), 0.55f, 16);
            galv.AddCylinder(P(194, 8.6f, 28), P(194, 14.8f, 28), 0.45f, 16);
            galv.AddCylinder(P(194, 14.8f, 28), P(194, 15.4f, 28), 0.55f, 16);
            foreach (var fx in new[] { 128f, 142f })
            {
                galv.AddCylinder(P(fx, h, L), P(fx, 9.2f, L), 0.6f, 16);
                galv.AddCylinder(P(fx, 9.2f, L), P(fx, 9.2f, 8f), 0.6f, 16);
            }

            int p = 0;
            for (int i = 0; i < 5; i++)
            {
                float px = 113f + i * 2.4f;
                Box(solid[SceneryLook.Pallet], px - 1f, px + 1f, 0, 0.14f, 13.6f, 15.6f);
                for (int a = 0; a < 2; a++)
                for (int b = 0; b < 2; b++)
                {
                    if (Hash(p++, 11) < 0.15f) continue;
                    float dx = px - 0.45f + a * 0.9f, dy = 14.15f + b * 0.9f;
                    solid[SceneryLook.Drum].AddCylinder(P(dx, 0.14f, dy), P(dx, 1.02f, dy), 0.29f, 18);
                    dark.AddCylinder(P(dx, 0.4f, dy), P(dx, 0.44f, dy), 0.295f, 18, false);
                    dark.AddCylinder(P(dx, 0.72f, dy), P(dx, 0.76f, dy), 0.295f, 18, false);
                }
            }
            galv.AddCylinder(P(130, 0, 14.5f), P(130, 2.4f, 14.5f), 0.9f, 24);
            galv.AddCylinder(P(133, 0, 14.5f), P(133, 2.4f, 14.5f), 0.9f, 24);
            dark.AddCylinder(P(130, 2.4f, 14.5f), P(130, 2.9f, 14.5f), 0.18f, 12);
            dark.AddCylinder(P(133, 2.4f, 14.5f), P(133, 2.9f, 14.5f), 0.18f, 12);
            Beacon(dyn, st, x0, h + 0.05f, y0);
            Beacon(dyn, st, x1, h + 0.05f, y1);
        }

        private static void Trim(Transform dyn, StationActivity st)
        {
            var gantry = solid[SceneryLook.Gantry];
            var dark = solid[SceneryLook.SteelDark];
            float[] gx = { 210f, 225f, 240f, 255f, 270f, 285f };
            foreach (var x in gx)
            {
                foreach (var s in new[] { -1f, 1f })
                {
                    Box(gantry, x - 0.15f, x + 0.15f, 0, 4.6f, L + s * 3.05f, L + s * 3.35f);
                    Box(dark, x - 0.3f, x + 0.3f, 0, 0.03f, L + s * 2.9f, L + s * 3.5f);
                }
                Box(gantry, x - 0.2f, x + 0.2f, 4.4f, 4.85f, L - 3.4f, L + 3.4f);
                Box(flat[SceneryLook.BoothLight], x - 0.6f, x + 0.6f, 4.32f, 4.4f, L - 2.4f, L + 2.4f);
                Box(dark, x - 0.65f, x + 0.65f, 4.4f, 4.45f, L - 2.5f, L + 2.5f);
                float ay = L - 1.0f;
                Box(dark, x + 0.7f, x + 0.82f, 2.6f, 4.4f, ay - 0.06f, ay + 0.06f);
                dark.AddBeam(P(x + 0.76f, 2.6f, ay), P(x + 1.6f, 2.5f, L + 0.4f), 0.1f, 0.1f);
                Box(solid[SceneryLook.Guard], x + 1.45f, x + 1.75f, 2.2f, 2.5f, L + 0.25f, L + 0.55f);
            }
            foreach (var s in new[] { -1f, 1f })
                Box(gantry, gx[0] - 0.2f, gx[gx.Length - 1] + 0.2f, 4.45f, 4.8f, L + s * 3.05f, L + s * 3.35f);

            var rack = solid[SceneryLook.Rack];
            var beam = solid[SceneryLook.RackBeam];
            var deck = solid[SceneryLook.Galvanized];
            int t = 0;
            foreach (var side in new[] { -1, 1 })
            {
                float ya = side < 0 ? 17.4f : 31.6f, yb = ya + 1.1f;
                for (int b = 0; b < 32; b++)
                {
                    float x = 205f + b * 2.8f;
                    foreach (var fy in new[] { ya, yb })
                        Box(rack, x - 0.04f, x + 0.04f, 0, 2.4f, fy - 0.04f, fy + 0.04f);
                    if (b == 31) break;
                    foreach (var lv in new[] { 0.12f, 0.95f, 1.78f })
                    {
                        foreach (var fy in new[] { ya, yb })
                            Box(beam, x, x + 2.8f, lv, lv + 0.1f, fy - 0.04f, fy + 0.04f);
                        Box(deck, x, x + 2.8f, lv + 0.1f, lv + 0.12f, ya, yb);
                        for (int k = 0; k < 4; k++)
                        {
                            float r = Hash(t++, 7);
                            if (r < 0.12f) continue;
                            float tx = x + 0.12f + k * 0.66f;
                            bool box = lv > 1.5f && r > 0.6f;
                            var mat = box ? SceneryLook.Cardboard : r > 0.4f ? SceneryLook.ToteBlue : SceneryLook.ToteGray;
                            float th = box ? 0.45f : 0.32f;
                            Box(solid[mat], tx, tx + 0.58f, lv + 0.12f, lv + 0.12f + th, ya + 0.1f, yb - 0.1f);
                        }
                    }
                }
            }

            var workers = new[] { (214f, -1f), (214f, 1f), (231f, 1f), (246f, -1f), (262f, -1f), (262f, 1f), (277f, 1f), (291f, -1f) };
            int w = 0;
            foreach (var (fx, side) in workers)
            {
                float fy = L + side * 1.75f;
                TwinWorker.Create(dyn, P(fx, 0, fy), side < 0 ? 180f : 0f, st, w++ * 1.3f);
            }

            var tire = solid[CarLook.Tire];
            var rim = solid[CarLook.Rim];
            foreach (var fx in new[] { 251.5f, 252.3f, 257.7f, 258.5f })
            {
                int count = 3 + (int)(Hash((int)(fx * 10), 5) * 3f);
                for (int k = 0; k < count; k++)
                {
                    float y = k * 0.24f;
                    tire.AddCylinder(P(fx, y, 21.0f), P(fx, y + 0.23f, 21.0f), 0.33f, 20);
                }
                rim.AddCylinder(P(fx, count * 0.24f - 0.01f, 21.0f), P(fx, count * 0.24f + 0.005f, 21.0f), 0.22f, 20);
            }
            Box(dark, 254.9f, 255.1f, 0, 2.6f, 21.4f, 21.6f);
            dark.AddBeam(P(255, 2.5f, 21.5f), P(255, 2.5f, 23.4f), 0.12f, 0.12f);
            solid[SceneryLook.Galvanized].AddCylinder(P(255, 2.45f, 23.4f), P(255, 1.1f, 23.4f), 0.07f, 12);

            TwinShuttle.Create(dyn, P(207f, 0, 36f), P(294f, 0, 36f), st);
            Beacon(dyn, st, gx[0], 4.85f, L - 3.2f);
            Beacon(dyn, st, gx[gx.Length - 1], 4.85f, L + 3.2f);
        }

        private static void Inspection(Transform dyn, StationActivity st)
        {
            var dark = solid[SceneryLook.SteelDark];
            var galv = solid[SceneryLook.Galvanized];

            Box(flat[SceneryLook.Pit], 321f, 329f, 0.026f, 0.032f, L - 1.25f, L + 1.25f);
            foreach (var ax in new[] { 323.6f, 326.4f })
            foreach (var o in new[] { -0.22f, 0.22f })
                solid[SceneryLook.Roller].AddCylinder(P(ax + o, -0.04f, L - 1.1f), P(ax + o, -0.04f, L + 1.1f), 0.11f, 16);
            Box(solid[SceneryLook.Cabinet], 321f, 326f, 0, 2.6f, 15.5f, 18.5f);
            Box(flat[SceneryLook.Window], 321.5f, 325.5f, 1.1f, 2.2f, 18.5f, 18.55f);
            Box(dark, 321f, 326f, 2.6f, 2.75f, 15.4f, 18.6f);
            Box(dark, 328.9f, 330.3f, 0, 1.5f, L - 2.9f, L - 2.3f);
            galv.AddCylinder(P(329.6f, 0.85f, L - 2.35f), P(329.6f, 0.85f, L - 2.05f), 0.55f, 20);

            var lightMat = flat[SceneryLook.TunnelLight];
            const float gate0 = 346.6f, gate1 = 353.4f;
            for (int i = 0; i <= 20; i++)
            {
                float x = 344f + i * 0.6f;
                Box(lightMat, x - 0.03f, x + 0.03f, 0.25f, 2.75f, L - 2.32f, L - 2.26f);
                if (x < gate0 || x > gate1) Box(lightMat, x - 0.03f, x + 0.03f, 0.25f, 2.75f, L + 2.26f, L + 2.32f);
                Box(lightMat, x - 0.03f, x + 0.03f, 2.75f, 2.81f, L - 2.32f, L + 2.32f);
            }
            foreach (var s in new[] { -1f, 1f })
            {
                if (s < 0)
                {
                    Box(dark, 343.6f, 356.4f, 0, 0.25f, L + s * 2.25f, L + s * 2.45f);
                }
                else
                {
                    Box(dark, 343.6f, gate0, 0, 0.25f, L + 2.25f, L + 2.45f);
                    Box(dark, gate1, 356.4f, 0, 0.25f, L + 2.25f, L + 2.45f);
                    foreach (var x in new[] { gate0, gate1 })
                        Box(dark, x - 0.1f, x + 0.1f, 0, 2.81f, L + 2.25f, L + 2.45f);
                }
                Box(dark, 343.6f, 356.4f, 2.81f, 3.0f, L + s * 2.25f, L + s * 2.45f);
                foreach (var x in new[] { 343.7f, 356.3f })
                    Box(dark, x - 0.1f, x + 0.1f, 0, 3.0f, L + s * 2.25f, L + s * 2.45f);
            }
            Box(dark, 343.6f, 343.8f, 2.81f, 3.0f, L - 2.45f, L + 2.45f);
            Box(dark, 356.2f, 356.4f, 2.81f, 3.0f, L - 2.45f, L + 2.45f);

            var frame = solid[SceneryLook.BoothFrame];
            var glass = flat[SceneryLook.WaterGlass];
            for (float x = 370f; x <= 380.1f; x += 2.5f)
            foreach (var s in new[] { -1f, 1f })
                Box(frame, x - 0.08f, x + 0.08f, 0, 3.4f, L + s * 2.9f, L + s * 3.06f);
            foreach (var s in new[] { -1f, 1f })
            {
                Box(frame, 370f, 380f, 3.3f, 3.45f, L + s * 2.9f, L + s * 3.06f);
                Box(glass, 370f, 380f, 0.1f, 3.3f, L + s * 2.97f, L + s * 3.0f);
            }
            Box(glass, 370f, 380f, 3.4f, 3.43f, L - 2.9f, L + 2.9f);
            for (int i = 0; i < 7; i++)
            {
                float x = 371f + i * 1.33f;
                galv.AddCylinder(P(x, 3.1f, L - 2.7f), P(x, 3.1f, L + 2.7f), 0.04f, 8);
                galv.AddCylinder(P(x, 0.4f, L - 2.75f), P(x, 3.1f, L - 2.75f), 0.03f, 6);
                galv.AddCylinder(P(x, 0.4f, L + 2.75f), P(x, 3.1f, L + 2.75f), 0.03f, 6);
            }

            foreach (var s in new[] { -1f, 1f })
                Box(dark, 397.8f, 398.2f, 0, 4.2f, L + s * 2.8f, L + s * 3.2f);
            Box(dark, 397.8f, 398.2f, 3.8f, 4.2f, L - 3.2f, L + 3.2f);
            Box(flat[SceneryLook.OkGreen], 397.82f, 398.18f, 3.85f, 4.15f, L - 1.4f, L + 1.4f);

            TwinWorker.Create(dyn, P(388f, 0, L - 1.8f), 180f, st, 0.4f);
            TwinWorker.Create(dyn, P(389.5f, 0, L + 1.8f), 0f, st, 2.1f);
            TwinWorker.Create(dyn, P(362f, 0, L + 1.9f), 0f, st, 3.3f);
            Beacon(dyn, st, 343.7f, 3.0f, L - 2.35f);
            Beacon(dyn, st, 356.3f, 3.0f, L + 2.35f);
        }

        private static void Repair(Transform dyn)
        {
            var w = flat[SceneryLook.LineWhite];
            var red = solid[SceneryLook.LiftRed];
            var dark = solid[SceneryLook.SteelDark];
            const float fy = 65f;
            foreach (var (bx, armH) in new[] { (320f, 1.55f), (350f, 0.14f), (380f, 0.14f) })
            {
                Box(w, bx - 3f, bx + 3f, 0.02f, 0.035f, fy - 6.06f, fy - 5.94f);
                Box(w, bx - 3f, bx + 3f, 0.02f, 0.035f, fy + 5.94f, fy + 6.06f);
                Box(w, bx - 3.06f, bx - 2.94f, 0.02f, 0.035f, fy - 6f, fy + 6f);
                Box(w, bx + 2.94f, bx + 3.06f, 0.02f, 0.035f, fy - 6f, fy + 6f);
                foreach (var s in new[] { -1f, 1f })
                {
                    float px = bx + s * 1.75f;
                    Box(red, px - 0.18f, px + 0.18f, 0, 3.7f, fy - 0.22f, fy + 0.22f);
                    Box(dark, px - 0.35f, px + 0.35f, 0, 0.03f, fy - 0.4f, fy + 0.4f);
                    Box(dark, px - 0.26f, px + 0.26f, armH - 0.1f, armH + 0.4f, fy - 0.3f, fy + 0.3f);
                    foreach (var d in new[] { -1f, 1f })
                    {
                        dark.AddBeam(P(px, armH, fy + d * 0.2f), P(bx + s * 0.6f, armH, fy + d * 1.3f), 0.12f, 0.08f);
                        dark.AddCylinder(P(bx + s * 0.6f, armH + 0.04f, fy + d * 1.3f),
                            P(bx + s * 0.6f, armH + 0.12f, fy + d * 1.3f), 0.09f, 12);
                    }
                }
                Box(red, bx - 1.95f, bx + 1.95f, 3.7f, 3.9f, fy - 0.15f, fy + 0.15f);
            }
            CarLook.Parked(dyn, BodyStyle.Sedan, VehicleAppearance.Palette[2], P(320f, 0, fy), 180f, 1.47f);
            CarLook.Parked(dyn, BodyStyle.Suv, VehicleAppearance.Palette[5], P(380f, 0, fy), 180f);

            foreach (var (cx, cy) in new[] { (326f, 61f), (355.5f, 61.5f), (385.5f, 70f) })
            {
                Box(solid[SceneryLook.ToolCart], cx - 0.38f, cx + 0.38f, 0.14f, 1.0f, cy - 0.24f, cy + 0.24f);
                for (int k = 1; k < 5; k++)
                    Box(dark, cx - 0.36f, cx + 0.36f, 0.14f + k * 0.17f, 0.15f + k * 0.17f, cy - 0.245f, cy - 0.24f);
                Box(solid[CarLook.Chrome], cx - 0.3f, cx + 0.3f, 0.9f, 0.92f, cy - 0.3f, cy - 0.28f);
                foreach (var ox in new[] { -0.3f, 0.3f })
                foreach (var oy in new[] { -0.18f, 0.18f })
                    dark.AddCylinder(P(cx + ox - 0.02f, 0.06f, cy + oy), P(cx + ox + 0.02f, 0.06f, cy + oy), 0.06f, 10);
            }

            Box(solid[SceneryLook.Bench], 304f, 336f, 0, 0.85f, 77.4f, 78.2f);
            Box(solid[SceneryLook.Wood], 304f, 336f, 0.85f, 0.9f, 77.35f, 78.25f);
            Box(solid[SceneryLook.SheetMetal], 304f, 336f, 0.9f, 2.1f, 78.2f, 78.25f);
            for (int i = 0; i < 16; i++)
            {
                float x = 305f + i * 1.9f;
                Box(dark, x, x + 0.5f, 0.9f, 0.9f + 0.1f + Hash(i, 9) * 0.25f, 77.6f, 77.95f);
            }
            for (int b = 0; b < 10; b++)
            {
                float x = 365f + b * 3f;
                foreach (var fy2 in new[] { 77.2f, 78.3f })
                    Box(solid[SceneryLook.Rack], x - 0.04f, x + 0.04f, 0, 2.0f, fy2 - 0.04f, fy2 + 0.04f);
                if (b == 9) break;
                foreach (var lv in new[] { 0.2f, 1.0f, 1.8f })
                {
                    Box(solid[SceneryLook.RackBeam], x, x + 3f, lv, lv + 0.08f, 77.16f, 78.34f);
                    for (int k = 0; k < 4; k++)
                    {
                        if (Hash(b * 7 + k, (int)(lv * 10)) < 0.25f) continue;
                        float tx = x + 0.15f + k * 0.7f;
                        Box(solid[SceneryLook.Cardboard], tx, tx + 0.55f, lv + 0.08f, lv + 0.48f, 77.3f, 78.2f);
                    }
                }
            }
            TwinWorker.Create(dyn, P(321.4f, 0, 62.8f), 200f, null, 0.7f);
            TwinWorker.Create(dyn, P(377.6f, 0, 66.5f), 90f, null, 1.9f);
        }

        private static void Yard(Transform dyn)
        {
            var w = flat[SceneryLook.LineWhite];
            int i = 0;
            foreach (var rx in new[] { 421f, 434f })
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    float x0 = rx + side * 0.2f, x1 = rx + side * 5.6f;
                    for (int k = 0; k <= 10; k++)
                    {
                        float fy = -16f + k * 2.9f;
                        Box(w, Mathf.Min(x0, x1), Mathf.Max(x0, x1), -0.02f, -0.008f, fy - 0.06f, fy + 0.06f);
                        if (k == 10) break;
                        if (Hash(i++, 21) < 0.3f) continue;
                        var style = (BodyStyle)(i % 3);
                        var color = VehicleAppearance.Palette[(i * 5) % VehicleAppearance.Palette.Length];
                        float cx = rx + side * 2.9f;
                        CarLook.Parked(dyn, style, color, P(cx, -0.02f, fy + 1.45f), side > 0 ? -90f : 90f);
                    }
                }
            }
            Box(flat[SceneryLook.LineYellow], 410, 460, -0.02f, -0.008f, L - 0.08f, L + 0.08f);
            foreach (var (lx, ly) in new[] { (427.5f, -14f), (427.5f, 14f), (447f, 0f) })
            {
                solid[SceneryLook.Galvanized].AddFrustum(P(lx, 0, ly), P(lx, 10f, ly), 0.14f, 0.08f, 10);
                solid[SceneryLook.LampHousing].AddBox(P(lx, 10.05f, ly), new Vector3(0.9f, 0.15f, 0.45f));
            }
        }

        private static void Labels(Transform env)
        {
            foreach (var z in FactoryLayout.Zones)
            {
                var label = TwinVisuals.Text("ZoneLabel " + z.ZoneId, env, P(z.CenterX, 0.06f, z.Y0 + z.Depth - 3.5f),
                    $"{z.Name} {z.ZoneId}", 0.45f, new Color(0.93f, 0.93f, 0.9f, 0.9f));
                label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var sign = TwinVisuals.Text("Plant Sign", env, P(200f, 12f, -19.9f), "SMART FACTORY  ·  ASSEMBLY PLANT 1", 0.16f,
                new Color(0.95f, 0.96f, 1f));
            sign.transform.localRotation = Quaternion.identity;
        }
    }
}
