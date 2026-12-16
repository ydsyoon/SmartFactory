using System;
using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class CarModel
    {
        public BodyStyle Style;
        public Mesh Paint, Outfit, Glass, Trim, Chrome, Head, Drl, Tail, Plate, Under, Brake, Skid, Stand, Wheel;
        public Vector3[] WheelPositions;
        public float WheelRadius;
        public float Length, Width, Height;
        public float SkidLift;
    }

    public static class CarMeshFactory
    {
        public const float SkidLift = 0.5f;
        public const float RollerTop = 0.4f;

        private const float P = 5f;
        private static readonly Dictionary<BodyStyle, CarModel> cache = new Dictionary<BodyStyle, CarModel>();

        public static CarModel Get(BodyStyle style)
        {
            if (cache.TryGetValue(style, out var model)) return model;
            model = new Builder(Spec(style)).Build(style);
            cache[style] = model;
            return model;
        }

        private sealed class CarSpec
        {
            public float L, W, Wheelbase, FrontAxle, WheelR, RimR, TireW, Track, Tumble, Crown;
            public float Za, Zc, ZRoofF, ZRoofR, ZB, ZCp;
            public float[] TopKeys, BottomKeys, RoofKeys;
            public bool Cladding;
            public float RearAxle => FrontAxle - Wheelbase;
            public float HalfL => L * 0.5f;
        }

        private static CarSpec Spec(BodyStyle style)
        {
            switch (style)
            {
                case BodyStyle.Hatchback:
                    return new CarSpec
                    {
                        L = 4.3f, W = 1.8f, Wheelbase = 2.65f, FrontAxle = 1.32f, WheelR = 0.32f, RimR = 0.215f,
                        TireW = 0.225f, Track = 1.56f, Tumble = 0.36f, Crown = 0.035f,
                        Za = 0.85f, Zc = -1.98f, ZRoofF = -0.05f, ZRoofR = -1.72f, ZB = -0.22f, ZCp = -1.25f,
                        TopKeys = new[] { -2.15f, 0.98f, -2.05f, 1.0f, -1.9f, 1.01f, -1.0f, 0.99f, 0f, 0.96f, 0.85f, 0.93f, 1.45f, 0.86f, 1.95f, 0.8f, 2.15f, 0.74f },
                        BottomKeys = new[] { -2.15f, 0.36f, -1.95f, 0.24f, -1.6f, 0.17f, 0f, 0.15f, 1.7f, 0.19f, 2.0f, 0.25f, 2.15f, 0.3f },
                        RoofKeys = new[] { 0.85f, 0.93f, 0.4f, 1.2f, -0.05f, 1.43f, -0.6f, 1.465f, -1.3f, 1.445f, -1.72f, 1.38f, -1.98f, 1.0f },
                    };
                case BodyStyle.Suv:
                    return new CarSpec
                    {
                        L = 4.68f, W = 1.9f, Wheelbase = 2.755f, FrontAxle = 1.4f, WheelR = 0.37f, RimR = 0.245f,
                        TireW = 0.245f, Track = 1.64f, Tumble = 0.3f, Crown = 0.04f, Cladding = true,
                        Za = 0.82f, Zc = -2.2f, ZRoofF = 0.02f, ZRoofR = -2.02f, ZB = -0.32f, ZCp = -1.72f,
                        TopKeys = new[] { -2.34f, 1.06f, -2.25f, 1.1f, -2.05f, 1.12f, -1.0f, 1.12f, 0f, 1.1f, 0.82f, 1.08f, 1.5f, 1.03f, 2.05f, 0.98f, 2.34f, 0.93f },
                        BottomKeys = new[] { -2.34f, 0.46f, -2.1f, 0.32f, -1.8f, 0.22f, 0f, 0.21f, 1.8f, 0.24f, 2.1f, 0.32f, 2.34f, 0.4f },
                        RoofKeys = new[] { 0.82f, 1.08f, 0.4f, 1.38f, 0.02f, 1.64f, -0.8f, 1.69f, -1.7f, 1.68f, -2.02f, 1.62f, -2.2f, 1.12f },
                    };
                default:
                    return new CarSpec
                    {
                        L = 4.75f, W = 1.86f, Wheelbase = 2.85f, FrontAxle = 1.455f, WheelR = 0.335f, RimR = 0.235f,
                        TireW = 0.235f, Track = 1.62f, Tumble = 0.36f, Crown = 0.035f,
                        Za = 0.95f, Zc = -1.45f, ZRoofF = 0.05f, ZRoofR = -0.75f, ZB = -0.12f, ZCp = -0.98f,
                        TopKeys = new[] { -2.375f, 0.96f, -2.3f, 1.0f, -1.9f, 1.01f, -1.45f, 1.0f, -0.5f, 0.98f, 0.5f, 0.95f, 0.95f, 0.93f, 1.6f, 0.86f, 2.2f, 0.8f, 2.375f, 0.74f },
                        BottomKeys = new[] { -2.375f, 0.36f, -2.2f, 0.28f, -1.9f, 0.2f, 0f, 0.16f, 1.9f, 0.2f, 2.2f, 0.24f, 2.375f, 0.3f },
                        RoofKeys = new[] { 0.95f, 0.93f, 0.5f, 1.2f, 0.05f, 1.415f, -0.35f, 1.445f, -0.75f, 1.41f, -1.1f, 1.22f, -1.45f, 1.0f },
                    };
            }
        }

        private sealed class Curve
        {
            private readonly float[] xs, ys, ms;

            public Curve(float[] keys)
            {
                int n = keys.Length / 2;
                var pairs = new List<Vector2>();
                for (int i = 0; i < n; i++) pairs.Add(new Vector2(keys[i * 2], keys[i * 2 + 1]));
                pairs.Sort((a, b) => a.x.CompareTo(b.x));
                xs = new float[n];
                ys = new float[n];
                for (int i = 0; i < n; i++)
                {
                    xs[i] = pairs[i].x;
                    ys[i] = pairs[i].y;
                }
                var d = new float[n - 1];
                for (int i = 0; i < n - 1; i++) d[i] = (ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]);
                ms = new float[n];
                ms[0] = d[0];
                ms[n - 1] = d[n - 2];
                for (int i = 1; i < n - 1; i++) ms[i] = d[i - 1] * d[i] <= 0 ? 0 : (d[i - 1] + d[i]) * 0.5f;
                for (int i = 0; i < n - 1; i++)
                {
                    if (Mathf.Abs(d[i]) < 1e-6f)
                    {
                        ms[i] = 0;
                        ms[i + 1] = 0;
                        continue;
                    }
                    float a = ms[i] / d[i], b = ms[i + 1] / d[i];
                    float s = a * a + b * b;
                    if (s > 9f)
                    {
                        float tau = 3f / Mathf.Sqrt(s);
                        ms[i] = tau * a * d[i];
                        ms[i + 1] = tau * b * d[i];
                    }
                }
            }

            public float Eval(float x)
            {
                int n = xs.Length;
                if (x <= xs[0]) return ys[0];
                if (x >= xs[n - 1]) return ys[n - 1];
                int i = 0;
                while (x > xs[i + 1]) i++;
                float h = xs[i + 1] - xs[i];
                float t = (x - xs[i]) / h;
                float t2 = t * t, t3 = t2 * t;
                return (2 * t3 - 3 * t2 + 1) * ys[i] + (t3 - 2 * t2 + t) * h * ms[i] + (-2 * t3 + 3 * t2) * ys[i + 1] +
                       (t3 - t2) * h * ms[i + 1];
            }
        }

        private sealed class Builder
        {
            private static readonly float[,] Side =
            {
                { 0.80f, 0f, 0.00f },
                { 0.95f, 0f, 0.03f },
                { 0.99f, 0f, 0.10f },
                { 1.00f, 1f, 0.42f },
                { 0.995f, 1f, 0.28f },
                { 0.975f, 1f, 0.17f },
                { 0.93f, 1f, 0.06f },
                { 0.85f, 1f, 0.00f },
            };

            private readonly CarSpec s;
            private readonly Curve top, bottom, roof;
            private readonly float archR;

            public Builder(CarSpec spec)
            {
                s = spec;
                top = new Curve(spec.TopKeys);
                bottom = new Curve(spec.BottomKeys);
                var roofKeys = (float[])spec.RoofKeys.Clone();
                roofKeys[1] = top.Eval(roofKeys[0]);
                roofKeys[roofKeys.Length - 1] = top.Eval(roofKeys[roofKeys.Length - 2]);
                roof = new Curve(roofKeys);
                archR = spec.WheelR + 0.065f;
            }

            private float HalfWidth(float z)
            {
                float u = Mathf.Clamp01(Mathf.Abs(z) / s.HalfL);
                return s.W * 0.5f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, P)), 1f / P);
            }

            private float Bottom(float z)
            {
                float y = bottom.Eval(z);
                foreach (float axle in new[] { s.FrontAxle, s.RearAxle })
                {
                    float dz = z - axle;
                    if (Mathf.Abs(dz) < archR) y = Mathf.Max(y, s.WheelR + Mathf.Sqrt(archR * archR - dz * dz));
                }
                return y;
            }

            private float Top(float z) => top.Eval(z);

            private static float EndZ(float theta, float halfL) => halfL * Mathf.Pow(Mathf.Cos(theta), 2f / P);

            private Func<float, float> Front => t => EndZ(t * Mathf.Deg2Rad, s.HalfL);
            private Func<float, float> Rear => t => -EndZ(t * Mathf.Deg2Rad, s.HalfL);
            private static Func<float, float> Linear => t => t;

            private Vector3[] Ring(float z)
            {
                float hw = HalfWidth(z);
                float yb = Bottom(z);
                float ys = Top(z);
                var pts = new Vector3[20];
                float prev = yb;
                for (int i = 0; i < 8; i++)
                {
                    float y = Side[i, 1] < 0.5f ? yb + Side[i, 2] : ys - Side[i, 2];
                    y = Mathf.Clamp(y, i == 0 ? yb : prev + 0.002f, ys);
                    if (i == 7) y = ys;
                    prev = y;
                    pts[i] = new Vector3(Side[i, 0] * hw, y, z);
                    pts[18 - i] = new Vector3(-Side[i, 0] * hw, y, z);
                }
                pts[8] = new Vector3(0.45f * hw, ys + s.Crown * 0.8f, z);
                pts[9] = new Vector3(0f, ys + s.Crown, z);
                pts[10] = new Vector3(-0.45f * hw, ys + s.Crown * 0.8f, z);
                pts[19] = new Vector3(0f, yb, z);
                return pts;
            }

            private Vector3[] GreenRing(float z)
            {
                float belt = Top(z);
                float yt = Mathf.Max(belt, roof.Eval(z));
                float hgt = yt - belt;
                float baseHalf = 0.85f * HalfWidth(z);
                float roofHalf = baseHalf - hgt * s.Tumble;
                float k = Mathf.Clamp01(hgt / 0.12f);
                float crown = s.Crown * k;
                var pts = new Vector3[9];
                pts[0] = new Vector3(baseHalf, belt, z);
                pts[1] = new Vector3(Mathf.Lerp(baseHalf, roofHalf, 0.9f), belt + hgt * 0.9f, z);
                pts[2] = new Vector3(roofHalf - 0.05f * k, yt + crown * 0.15f, z);
                pts[3] = new Vector3(roofHalf * 0.5f, yt + crown * 0.75f, z);
                pts[4] = new Vector3(0f, yt + crown, z);
                for (int i = 0; i < 4; i++) pts[8 - i] = new Vector3(-pts[i].x, pts[i].y, z);
                return pts;
            }

            private static Vector3 Sample(Vector3[] ring, float sIndex, bool closed)
            {
                int n = ring.Length;
                float max = closed ? n : n - 1;
                sIndex = Mathf.Clamp(sIndex, 0f, max);
                int i = Mathf.Min(Mathf.FloorToInt(sIndex), closed ? n - 1 : n - 2);
                float f = sIndex - i;
                return Vector3.Lerp(ring[i], ring[(i + 1) % n], f);
            }

            private Vector3 BodyOutward(Vector3 p)
            {
                float zc = Mathf.Clamp(p.z, -s.HalfL + 0.9f, s.HalfL - 0.9f);
                return p - new Vector3(0f, 0.55f, zc);
            }

            private Vector3 GreenOutward(Vector3 p)
            {
                float zc = Mathf.Clamp(p.z, s.Zc + 0.4f, s.Za - 0.4f);
                return p - new Vector3(0f, Top(zc) - 0.3f, zc);
            }

            private void Patch(MeshKit kit, bool green, Func<float, float> zOf, float t0, float t1, int nt, float s0,
                               float s1, int ns, float offset)
            {
                var grid = new List<Vector3[]>();
                for (int i = 0; i <= nt; i++)
                {
                    float z = zOf(Mathf.Lerp(t0, t1, (float)i / nt));
                    var ring = green ? GreenRing(z) : Ring(z);
                    var row = new Vector3[ns + 1];
                    for (int j = 0; j <= ns; j++) row[j] = Sample(ring, Mathf.Lerp(s0, s1, (float)j / ns), !green);
                    grid.Add(row);
                }
                int mi = Mathf.Max(1, nt / 2) - 1, mj = ns / 2;
                Vector3 a = grid[mi][Mathf.Min(mj, ns - 1)];
                Vector3 tn = Vector3.Cross(grid[mi][Mathf.Min(mj, ns - 1) + 1] - a, grid[mi + 1][Mathf.Min(mj, ns - 1)] - a);
                Vector3 outward = green ? GreenOutward(a) : BodyOutward(a);
                bool flip = Vector3.Dot(tn, outward) < 0f;
                var shifted = new List<Vector3[]>();
                for (int i = 0; i <= nt; i++)
                {
                    var row = new Vector3[ns + 1];
                    for (int j = 0; j <= ns; j++)
                    {
                        Vector3 ds = grid[i][Mathf.Min(j + 1, ns)] - grid[i][Mathf.Max(j - 1, 0)];
                        Vector3 dt = grid[Mathf.Min(i + 1, nt)][j] - grid[Mathf.Max(i - 1, 0)][j];
                        Vector3 n = Vector3.Cross(ds, dt);
                        if (n.sqrMagnitude < 1e-12f) n = green ? GreenOutward(grid[i][j]) : BodyOutward(grid[i][j]);
                        else if (flip) n = -n;
                        row[j] = grid[i][j] + n.normalized * offset;
                    }
                    shifted.Add(row);
                }
                kit.AddLoft(shifted, false, flip);
            }

            private void PatchPair(MeshKit kit, bool green, Func<float, float> zOf, float t0, float t1, int nt, float s0,
                                   float s1, int ns, float offset)
            {
                Patch(kit, green, zOf, t0, t1, nt, s0, s1, ns, offset);
                float m = green ? 8f : 18f;
                Patch(kit, green, zOf, t0, t1, nt, m - s1, m - s0, ns, offset);
            }

            private List<float> BodyStations()
            {
                var zs = new List<float>();
                const float uEnd = 0.85f;
                float thetaMax = Mathf.Acos(Mathf.Pow(uEnd, P / 2f));
                const int nT = 18;
                for (int k = 0; k <= nT; k++)
                {
                    float z = EndZ(thetaMax * k / nT, s.HalfL);
                    zs.Add(z);
                    zs.Add(-z);
                }
                for (float z = -uEnd * s.HalfL; z <= uEnd * s.HalfL; z += 0.04f) zs.Add(z);
                zs.Sort();
                var result = new List<float>();
                foreach (float z in zs)
                {
                    if (result.Count == 0 || z - result[result.Count - 1] > 1e-3f) result.Add(z);
                }
                return result;
            }

            public CarModel Build(BodyStyle style)
            {
                var paint = new MeshKit();
                var outfit = new MeshKit();
                var glass = new MeshKit();
                var trim = new MeshKit();
                var chrome = new MeshKit();
                var head = new MeshKit();
                var drl = new MeshKit();
                var tail = new MeshKit();
                var plate = new MeshKit();
                var under = new MeshKit();
                var brake = new MeshKit();
                var skid = new MeshKit();
                var stand = new MeshKit();

                var rings = new List<Vector3[]>();
                foreach (float z in BodyStations()) rings.Add(Ring(z));
                paint.AddLoft(rings, true, false);

                var green = new List<Vector3[]>();
                for (float z = s.Zc; z < s.Za; z += 0.04f) green.Add(GreenRing(z));
                green.Add(GreenRing(s.Za));
                glass.AddLoft(green, false, false);

                Patch(paint, true, Linear, s.ZRoofR, s.ZRoofF, 24, 1.5f, 6.5f, 10, 0.006f);
                PatchPair(paint, true, Linear, s.ZRoofF - 0.02f, s.Za - 0.01f, 24, 0.7f, 2.4f, 4, 0.007f);
                PatchPair(paint, true, Linear, s.Zc + 0.01f, s.ZCp, 16, 0.02f, 2.4f, 5, 0.007f);
                PatchPair(trim, true, Linear, s.ZB - 0.06f, s.ZB + 0.06f, 2, 0.04f, 1.1f, 4, 0.008f);
                PatchPair(trim, true, Linear, s.ZCp, s.ZRoofF, 20, 0.88f, 1.08f, 2, 0.008f);
                PatchPair(chrome, true, Linear, s.ZCp + 0.02f, s.Za - 0.12f, 24, 0.0f, 0.06f, 1, 0.008f);

                PatchPair(head, false, Front, 20f, 46f, 14, 4.8f, 6.5f, 5, 0.004f);
                PatchPair(drl, false, Front, 21f, 45f, 14, 6.0f, 6.3f, 1, 0.007f);
                PatchPair(trim, false, Front, 0f, 18.5f, 10, 3.2f, 5.6f, 6, 0.004f);
                PatchPair(chrome, false, Front, 0f, 19f, 10, 5.55f, 5.75f, 1, 0.006f);
                PatchPair(trim, false, Front, 0f, 34f, 14, 1.0f, 2.7f, 5, 0.004f);
                PatchPair(plate, false, Front, 0f, 4f, 2, 1.5f, 2.5f, 3, 0.009f);

                PatchPair(tail, false, Rear, 0f, 36f, 18, 4.5f, 6.1f, 4, 0.004f);
                PatchPair(plate, false, Rear, 0f, 4f, 2, 2.6f, 3.9f, 3, 0.007f);
                PatchPair(trim, false, Rear, 0f, 40f, 14, 0.4f, 2.2f, 4, 0.004f);

                if (s.Cladding)
                {
                    float zr = s.RearAxle - archR - 0.25f, zf = s.FrontAxle + archR + 0.25f;
                    PatchPair(trim, false, Linear, zr, zf, 80, 0.0f, 2.3f, 4, 0.005f);
                }
                else
                {
                    PatchPair(trim, false, Linear, s.RearAxle + archR + 0.02f, s.FrontAxle - archR - 0.02f, 20, 0.2f, 1.3f, 2, 0.004f);
                }

                float frontDoor = s.FrontAxle - archR - 0.12f;
                float rearDoor = style == BodyStyle.Sedan ? s.RearAxle + archR + 0.05f : s.ZCp + 0.05f;
                foreach (float seam in new[] { frontDoor, s.ZB, rearDoor })
                {
                    PatchPair(trim, false, Linear, seam - 0.003f, seam + 0.003f, 1, 1.5f, 7.0f, 6, 0.0025f);
                }
                foreach (float handle in new[] { s.ZB + 0.28f, rearDoor + 0.28f })
                {
                    PatchPair(chrome, false, Linear, handle - 0.11f, handle + 0.11f, 3, 5.12f, 5.42f, 2, 0.01f);
                }

                AddMirrors(outfit, trim);
                AddWipers(trim);
                AddUnder(under);
                AddBrakes(brake);
                AddSkid(skid);
                AddStand(stand);

                var wheels = new Vector3[4];
                float wx = s.Track * 0.5f;
                wheels[0] = new Vector3(wx, s.WheelR, s.FrontAxle);
                wheels[1] = new Vector3(-wx, s.WheelR, s.FrontAxle);
                wheels[2] = new Vector3(wx, s.WheelR, s.RearAxle);
                wheels[3] = new Vector3(-wx, s.WheelR, s.RearAxle);

                string prefix = "Car " + style + " ";
                return new CarModel
                {
                    Style = style,
                    Paint = paint.ToMesh(prefix + "Paint"),
                    Outfit = outfit.ToMesh(prefix + "Outfit"),
                    Glass = glass.ToMesh(prefix + "Glass"),
                    Trim = trim.ToMesh(prefix + "Trim"),
                    Chrome = chrome.ToMesh(prefix + "Chrome"),
                    Head = head.ToMesh(prefix + "Head"),
                    Drl = drl.ToMesh(prefix + "Drl"),
                    Tail = tail.ToMesh(prefix + "Tail"),
                    Plate = plate.ToMesh(prefix + "Plate"),
                    Under = under.ToMesh(prefix + "Under"),
                    Brake = brake.ToMesh(prefix + "Brake"),
                    Skid = skid.ToMesh(prefix + "Skid"),
                    Stand = stand.ToMesh(prefix + "Stand"),
                    Wheel = BuildWheel(),
                    WheelPositions = wheels,
                    WheelRadius = s.WheelR,
                    Length = s.L,
                    Width = s.W,
                    Height = roof.Eval((s.ZRoofF + s.ZRoofR) * 0.5f),
                    SkidLift = SkidLift,
                };
            }

            private void AddMirrors(MeshKit outfit, MeshKit trim)
            {
                float z = s.Za - 0.2f;
                float belt = Top(z);
                float half = 0.85f * HalfWidth(z);
                foreach (float side in new[] { 1f, -1f })
                {
                    var root = new Vector3(side * (half + 0.01f), belt + 0.06f, z);
                    var headPos = new Vector3(side * (half + 0.17f), belt + 0.12f, z - 0.04f);
                    var rot = Quaternion.Euler(0f, side * -8f, side * 4f);
                    outfit.AddBox(headPos + new Vector3(0, 0, 0.02f), new Vector3(0.2f, 0.12f, 0.09f), rot);
                    outfit.AddBox(headPos + new Vector3(side * 0.012f, 0.004f, 0.06f), new Vector3(0.17f, 0.1f, 0.04f), rot);
                    trim.AddBox(headPos + new Vector3(0, 0, -0.028f), new Vector3(0.18f, 0.1f, 0.012f), rot);
                    trim.AddBeam(root, headPos + new Vector3(-side * 0.07f, -0.02f, 0.02f), 0.05f, 0.04f);
                }
            }

            private void AddWipers(MeshKit trim)
            {
                float z = s.Za - 0.1f;
                float y = Top(z) + 0.06f;
                trim.AddBeam(new Vector3(-0.62f, y, z), new Vector3(0.02f, y + 0.035f, z - 0.12f), 0.018f, 0.012f);
                trim.AddBeam(new Vector3(0.06f, y, z + 0.01f), new Vector3(0.62f, y + 0.025f, z - 0.1f), 0.018f, 0.012f);
                float fin = s.ZRoofR + 0.18f;
                trim.AddBox(new Vector3(0f, roof.Eval(fin) + s.Crown + 0.035f, fin), new Vector3(0.07f, 0.06f, 0.18f),
                    Quaternion.identity);
            }

            private void AddUnder(MeshKit under)
            {
                float inner = s.Track * 0.5f - s.TireW * 0.5f - 0.04f;
                float zr = s.RearAxle - archR, zf = s.FrontAxle + archR;
                float yb = bottom.Eval(0f) + 0.02f;
                under.AddBox(new Vector3(0f, (yb + s.WheelR * 2f + 0.06f) * 0.5f, (zr + zf) * 0.5f),
                    new Vector3(inner * 2f, s.WheelR * 2f + 0.06f - yb, zf - zr));
                foreach (float axle in new[] { s.FrontAxle, s.RearAxle })
                {
                    foreach (float side in new[] { 1f, -1f })
                    {
                        float x0 = side * (inner - 0.01f);
                        float x1 = side * (s.W * 0.5f - 0.015f);
                        var rings = new List<Vector3[]>();
                        foreach (float x in new[] { Mathf.Min(x0, x1), Mathf.Max(x0, x1) })
                        {
                            var ring = new Vector3[17];
                            for (int i = 0; i <= 16; i++)
                            {
                                float a = Mathf.Lerp(-15f, 195f, i / 16f) * Mathf.Deg2Rad;
                                ring[i] = new Vector3(x, s.WheelR + Mathf.Sin(a) * (archR - 0.006f),
                                    axle + Mathf.Cos(a) * (archR - 0.006f));
                            }
                            rings.Add(ring);
                        }
                        under.AddLoft(rings, false, false);
                    }
                }
            }

            private void AddBrakes(MeshKit brake)
            {
                foreach (float axle in new[] { s.FrontAxle, s.RearAxle })
                {
                    foreach (float side in new[] { 1f, -1f })
                    {
                        var c = new Vector3(side * s.Track * 0.5f, s.WheelR, axle);
                        var axis = new Vector3(side, 0, 0);
                        brake.AddCylinder(c - axis * 0.03f, c + axis * 0.01f, s.RimR - 0.045f, 24);
                        var cal = c + axis * 0.0f + new Vector3(0, Mathf.Sin(1.1f), -Mathf.Cos(1.1f)) * (s.RimR - 0.075f);
                        brake.AddBox(cal, new Vector3(0.07f, 0.13f, 0.07f), Quaternion.Euler(-(90f - 63f), 0, 0));
                    }
                }
            }

            private void AddSkid(MeshKit skid)
            {
                float len = s.L * 0.82f;
                const float y0 = RollerTop, y1 = RollerTop + 0.12f;
                foreach (float x in new[] { -0.55f, 0.55f })
                {
                    skid.AddBox(new Vector3(x, (y0 + y1) * 0.5f, 0f), new Vector3(0.09f, y1 - y0, len));
                    foreach (float z in new[] { s.FrontAxle - 0.55f, s.RearAxle + 0.55f })
                    {
                        float top = bottom.Eval(z) + SkidLift + 0.02f;
                        skid.AddBox(new Vector3(x, (y1 + top) * 0.5f, z), new Vector3(0.07f, top - y1, 0.07f));
                        skid.AddBox(new Vector3(x, top, z), new Vector3(0.12f, 0.025f, 0.12f));
                    }
                }
                foreach (float z in new[] { len * 0.5f - 0.1f, 0f, -len * 0.5f + 0.1f })
                {
                    skid.AddBox(new Vector3(0f, y1 - 0.03f, z), new Vector3(1.2f, 0.06f, 0.08f));
                }
            }

            private void AddStand(MeshKit stand)
            {
                float len = s.L * 0.7f;
                foreach (float x in new[] { -0.5f, 0.5f })
                {
                    stand.AddBox(new Vector3(x, 0.03f, 0f), new Vector3(0.12f, 0.06f, len));
                    foreach (float z in new[] { s.FrontAxle - 0.5f, s.RearAxle + 0.5f })
                    {
                        float top = bottom.Eval(z);
                        stand.AddBox(new Vector3(x, top * 0.5f + 0.03f, z), new Vector3(0.08f, top - 0.06f, 0.08f));
                    }
                }
                stand.AddBox(new Vector3(0f, 0.03f, len * 0.5f), new Vector3(1.12f, 0.06f, 0.1f));
                stand.AddBox(new Vector3(0f, 0.03f, -len * 0.5f), new Vector3(1.12f, 0.06f, 0.1f));
            }

            private Mesh BuildWheel()
            {
                float R = s.WheelR, rr = s.RimR, w = s.TireW;
                var tire = new MeshKit();
                var rim = new MeshKit();
                var axis = Vector3.right;
                var profile = new List<Vector2>
                {
                    new Vector2(rr + 0.01f, -0.46f * w), new Vector2(rr + 0.05f, -0.5f * w),
                    new Vector2(R - 0.05f, -0.52f * w), new Vector2(R - 0.015f, -0.47f * w),
                    new Vector2(R, -0.4f * w), new Vector2(R, -0.15f * w), new Vector2(R - 0.008f, -0.13f * w),
                    new Vector2(R - 0.008f, -0.09f * w), new Vector2(R, -0.07f * w), new Vector2(R, 0.07f * w),
                    new Vector2(R - 0.008f, 0.09f * w), new Vector2(R - 0.008f, 0.13f * w), new Vector2(R, 0.15f * w),
                    new Vector2(R, 0.4f * w), new Vector2(R - 0.015f, 0.47f * w), new Vector2(R - 0.05f, 0.52f * w),
                    new Vector2(rr + 0.05f, 0.5f * w), new Vector2(rr + 0.01f, 0.46f * w),
                };
                tire.AddLathe(Vector3.zero, axis, profile, 40);
                tire.AddLathe(Vector3.zero, axis, new List<Vector2> { new Vector2(rr - 0.005f, -0.45f * w), new Vector2(rr - 0.005f, 0.38f * w) }, 32, false);

                rim.AddLathe(Vector3.zero, axis, new List<Vector2>
                {
                    new Vector2(rr + 0.015f, 0.44f * w), new Vector2(rr + 0.012f, 0.475f * w),
                    new Vector2(rr - 0.005f, 0.475f * w), new Vector2(rr - 0.03f, 0.42f * w),
                    new Vector2(rr - 0.035f, 0.35f * w),
                }, 40);
                for (int i = 0; i < 5; i++)
                {
                    float baseAngle = i * Mathf.PI * 2f / 5f;
                    foreach (float off in new[] { -0.11f, 0.11f })
                    {
                        float a = baseAngle + off;
                        var dirIn = new Vector3(0, Mathf.Sin(baseAngle), Mathf.Cos(baseAngle));
                        var dirOut = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                        var p0 = axis * (0.44f * w) + dirIn * 0.075f;
                        var p1 = axis * (0.39f * w) + dirOut * (rr - 0.028f);
                        rim.AddBeam(p0, p1, 0.026f, 0.03f, axis);
                    }
                }
                rim.AddCylinder(axis * (0.36f * w), axis * (0.46f * w), 0.09f, 24);
                rim.AddCylinder(axis * (0.46f * w), axis * (0.48f * w), 0.05f, 20);
                for (int i = 0; i < 5; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / 5f;
                    var p = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)) * 0.062f;
                    rim.AddCylinder(axis * (0.46f * w) + p, axis * (0.485f * w) + p, 0.011f, 6);
                }

                var tireMesh = tire.ToMesh("tire");
                var rimMesh = rim.ToMesh("rim");
                var mesh = new Mesh { name = "Car Wheel " + s.WheelR.ToString("0.000") };
                mesh.CombineMeshes(new[]
                {
                    new CombineInstance { mesh = tireMesh, transform = Matrix4x4.identity },
                    new CombineInstance { mesh = rimMesh, transform = Matrix4x4.identity },
                }, false, true);
                mesh.RecalculateBounds();
                UnityEngine.Object.Destroy(tireMesh);
                UnityEngine.Object.Destroy(rimMesh);
                return mesh;
            }
        }
    }
}
