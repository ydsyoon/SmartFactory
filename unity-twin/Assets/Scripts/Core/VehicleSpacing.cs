using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public sealed class VehicleSpacing
    {
        public const float DefaultGap = 6f;
        public const float TeleportDistance = 30f;
        public const float HoldLimit = 12f;
        private const int Steps = 8;
        private const float Epsilon = 1e-4f;

        private readonly List<float> xs = new List<float>();
        private readonly List<float> ys = new List<float>();
        private readonly List<bool> solid = new List<bool>();

        public VehicleSpacing(float gap = DefaultGap)
        {
            Gap = gap;
        }

        public float Gap { get; set; }
        public int Count => xs.Count;

        public void Clear()
        {
            xs.Clear();
            ys.Clear();
            solid.Clear();
        }

        public int Add(float x, float y, bool blocks)
        {
            xs.Add(x);
            ys.Add(y);
            solid.Add(blocks);
            return xs.Count - 1;
        }

        public float X(int i) => xs[i];
        public float Y(int i) => ys[i];

        public void Place(int i, float x, float y)
        {
            xs[i] = x;
            ys[i] = y;
        }

        public bool IsFree(int i, float x, float y)
        {
            float g2 = Gap * Gap;
            for (int j = 0; j < xs.Count; j++)
            {
                if (j == i || !solid[j]) continue;
                if (Sq(xs[j] - x, ys[j] - y) < g2 - Epsilon) return false;
            }
            return true;
        }

        public bool Step(int i, float tx, float ty)
        {
            float fx = xs[i], fy = ys[i];
            float dx = tx - fx, dy = ty - fy;
            if (Sq(dx, dy) <= Epsilon * Epsilon)
            {
                Place(i, tx, ty);
                return true;
            }
            for (int k = Steps; k > 0; k--)
            {
                float nx = fx + dx * k / Steps;
                float ny = fy + dy * k / Steps;
                if (!Clear(i, nx, ny)) continue;
                Place(i, nx, ny);
                return k == Steps;
            }
            return false;
        }

        private bool Clear(int i, float nx, float ny)
        {
            float g2 = Gap * Gap;
            for (int j = 0; j < xs.Count; j++)
            {
                if (j == i || !solid[j]) continue;
                float next = Sq(xs[j] - nx, ys[j] - ny);
                if (next >= g2 - Epsilon) continue;
                if (next < Sq(xs[j] - xs[i], ys[j] - ys[i]) - Epsilon) return false;
            }
            return true;
        }

        private static float Sq(float dx, float dy) => dx * dx + dy * dy;
    }
}
