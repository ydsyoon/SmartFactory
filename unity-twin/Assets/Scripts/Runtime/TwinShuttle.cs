using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class TwinShuttle : MonoBehaviour
    {
        private Vector3 a, b;
        private float speed;
        private float t;
        private int dir = 1;
        private float wait;
        private StationActivity station;

        public static TwinShuttle Create(Transform parent, Vector3 from, Vector3 to, StationActivity station)
        {
            var c = new MeshKit();
            var d = new MeshKit();
            var g = new MeshKit();
            var tote = new MeshKit();
            var glow = new MeshKit();
            c.AddBox(new Vector3(0, 0.2f, 0), new Vector3(0.9f, 0.3f, 1.5f));
            d.AddBox(new Vector3(0, 0.04f, 0), new Vector3(0.86f, 0.08f, 1.46f));
            d.AddBox(new Vector3(0, 0.38f, 0.66f), new Vector3(0.3f, 0.08f, 0.12f));
            g.AddBox(new Vector3(0, 0.37f, 0), new Vector3(0.84f, 0.04f, 1.2f));
            foreach (var x in new[] { -0.4f, 0.4f })
            foreach (var z in new[] { -0.58f, 0.58f })
                g.AddBox(new Vector3(x, 0.8f, z), new Vector3(0.04f, 0.86f, 0.04f));
            g.AddBox(new Vector3(0, 0.82f, 0), new Vector3(0.84f, 0.03f, 1.2f));
            g.AddBox(new Vector3(0, 1.22f, 0), new Vector3(0.84f, 0.03f, 1.2f));
            for (int i = 0; i < 2; i++)
            for (int k = 0; k < 2; k++)
            {
                tote.AddBox(new Vector3(0, 0.58f + k * 0.42f, -0.3f + i * 0.6f), new Vector3(0.6f, 0.36f, 0.55f));
            }
            glow.AddBox(new Vector3(0, 0.25f, 0.751f), new Vector3(0.6f, 0.05f, 0.01f));
            glow.AddBox(new Vector3(0, 0.25f, -0.751f), new Vector3(0.6f, 0.05f, 0.01f));
            var go = new GameObject("AGV");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = from;
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.Combine("AGV", c, d, g, tote, glow);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                SceneryLook.Agv, SceneryLook.SteelDark, SceneryLook.Galvanized, SceneryLook.ToteBlue, SceneryLook.OkGreen
            };
            var s = go.AddComponent<TwinShuttle>();
            s.a = from;
            s.b = to;
            s.speed = 1.1f / Mathf.Max(1f, Vector3.Distance(from, to));
            s.station = station;
            s.Place(0f);
            return s;
        }

        private void Place(float u)
        {
            transform.localPosition = Vector3.Lerp(a, b, u);
            Vector3 d = (b - a) * dir;
            d.y = 0;
            if (d.sqrMagnitude > 1e-4f) transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private void Update()
        {
            if (station != null && station.Alarm) return;
            if (wait > 0f)
            {
                wait -= Time.deltaTime;
                return;
            }
            float ease = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 25f + 0.15f);
            t += dir * speed * ease * Time.deltaTime;
            if (t >= 1f || t <= 0f)
            {
                t = Mathf.Clamp01(t);
                dir = -dir;
                wait = 4f;
            }
            Place(t);
        }
    }
}
