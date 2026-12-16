using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class StationActivity : MonoBehaviour
    {
        public EquipmentMarker Source;
        public Material Beacon;
        private float activity;

        public bool Running => Source == null || (Source.Status == "RUN" && !Source.Stale);
        public bool Alarm => Source != null && Source.Status == "ALARM" && !Source.Stale;
        public float Activity => activity;

        public static StationActivity Create(Transform parent, string name, EquipmentMarker source)
        {
            var go = new GameObject("Station " + name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<StationActivity>();
            s.Source = source;
            s.Beacon = TwinMaterials.NewEmissive("Beacon " + name, new Color(0.9f, 0.45f, 0.05f), Color.black);
            return s;
        }

        private void Update()
        {
            activity = Mathf.MoveTowards(activity, Running ? 1f : 0f, Time.deltaTime * 0.8f);
            if (Beacon == null) return;
            if (Alarm)
            {
                float pulse = Mathf.Repeat(Time.time, 0.7f) < 0.35f ? 1f : 0.05f;
                TwinMaterials.SetEmission(Beacon, new Color(6f, 0.6f, 0.05f) * pulse);
            }
            else
            {
                TwinMaterials.SetEmission(Beacon, Running ? new Color(0.05f, 0.5f, 0.12f) : new Color(0.4f, 0.25f, 0.02f));
            }
        }

        private void OnDestroy()
        {
            if (Beacon != null) Destroy(Beacon);
        }
    }
}
