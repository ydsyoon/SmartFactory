using UnityEngine;

namespace SmartFactory.Twin
{
    public static class TwinTextures
    {
        private static Texture2D softDot, concrete, concreteNormal, epoxy, panel, panelNormal, asphalt, metal, rubber;

        public static Texture2D SoftDot => softDot != null ? softDot : softDot = MakeSoftDot();
        public static Texture2D Concrete => concrete != null ? concrete : concrete = MakeConcrete();
        public static Texture2D ConcreteNormal => concreteNormal != null ? concreteNormal : concreteNormal = MakeConcreteNormal();
        public static Texture2D Epoxy => epoxy != null ? epoxy : epoxy = MakeSpeckle(256, 0.93f, 0.05f, 7);
        public static Texture2D Panel => panel != null ? panel : panel = MakePanel();
        public static Texture2D PanelNormal => panelNormal != null ? panelNormal : panelNormal = MakePanelNormal();
        public static Texture2D Asphalt => asphalt != null ? asphalt : asphalt = MakeSpeckle(256, 0.55f, 0.25f, 11);
        public static Texture2D BrushedMetal => metal != null ? metal : metal = MakeBrushed();
        public static Texture2D Rubber => rubber != null ? rubber : rubber = MakeSpeckle(128, 0.85f, 0.12f, 5);

        private static Texture2D New(int size, bool linear)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            return t;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int ax = ((x0 % period) + period) % period, ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period, by = (ay + 1) % period;
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(u * period, v * period, period, seed + o * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / norm;
        }

        private static Texture2D MakeSoftDot()
        {
            const int s = 64;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2 - 1, dy = (y + 0.5f) / s * 2 - 1;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a = a * a;
                byte b = (byte)(a * 255);
                px[y * s + x] = new Color32(255, 255, 255, b);
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        private static float JointMask(float u, float v, float width)
        {
            float du = Mathf.Min(u, 1f - u), dv = Mathf.Min(v, 1f - v);
            float d = Mathf.Min(du, dv);
            return Mathf.Clamp01(1f - d / width);
        }

        private static Texture2D MakeConcrete()
        {
            const int s = 512;
            var t = New(s, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float n = Fbm(u, v, 4, 6, 3);
                float stain = Fbm(u, v, 2, 3, 17);
                float grain = Hash(x, y, 5) * 0.06f;
                float val = 0.62f + (n - 0.5f) * 0.22f - Mathf.Max(0, stain - 0.6f) * 0.35f + grain;
                val *= 1f - JointMask(u, v, 0.006f) * 0.55f;
                px[y * s + x] = new Color(val * 0.99f, val * 0.98f, val * 0.95f, 1f);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static Texture2D NormalFromHeight(float[] h, int s, float strength)
        {
            var t = New(s, true);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float l = h[y * s + (x - 1 + s) % s], r = h[y * s + (x + 1) % s];
                float d = h[((y - 1 + s) % s) * s + x], u = h[((y + 1) % s) * s + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                px[y * s + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static Texture2D MakeConcreteNormal()
        {
            const int s = 512;
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                h[y * s + x] = Fbm(u, v, 16, 4, 9) * 0.25f - JointMask(u, v, 0.005f);
            }
            return NormalFromHeight(h, s, 6f);
        }

        private static Texture2D MakeSpeckle(int s, float baseValue, float range, int seed)
        {
            var t = New(s, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float n = Fbm(u, v, 8, 4, seed);
                float speck = Hash(x, y, seed + 1) > 0.985f ? 0.15f : 0f;
                float val = Mathf.Clamp01(baseValue + (n - 0.5f) * range + speck - Hash(x, y, seed + 2) * range * 0.3f);
                px[y * s + x] = new Color(val, val, val, 1f);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static float Rib(float u)
        {
            float p = u * 8f % 1f;
            if (p < 0.12f) return Mathf.SmoothStep(0, 1, p / 0.12f);
            if (p < 0.38f) return 1f;
            if (p < 0.5f) return Mathf.SmoothStep(1, 0, (p - 0.38f) / 0.12f);
            return 0f;
        }

        private static Texture2D MakePanel()
        {
            const int s = 256;
            var t = New(s, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (float)x / s, v = (float)y / s;
                float dirt = Fbm(u, v, 2, 4, 23);
                float val = 0.9f - Rib(u) * 0.04f - Mathf.Max(0, dirt - 0.55f) * 0.25f * (1f - v);
                px[y * s + x] = new Color(val, val, val * 1.01f, 1f);
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        private static Texture2D MakePanelNormal()
        {
            const int s = 256;
            var h = new float[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                h[y * s + x] = Rib((float)x / s);
            }
            return NormalFromHeight(h, s, 3f);
        }

        private static Texture2D MakeBrushed()
        {
            const int s = 256;
            var t = New(s, false);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float line = Hash(0, y, 41) * 0.08f;
                for (int x = 0; x < s; x++)
                {
                    float val = 0.88f + line + (ValueNoise(x / 64f, y * 2f, 4, 43) - 0.5f) * 0.06f;
                    px[y * s + x] = new Color(val, val, val, 1f);
                }
            }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
