using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class EquipmentMarker : MonoBehaviour
    {
        private static readonly Color RunColor = new Color(0.18f, 0.8f, 0.3f);
        private static readonly Color StopColor = new Color(0.45f, 0.45f, 0.45f);
        private static readonly Color AlarmColor = new Color(1f, 0.12f, 0.12f);
        private static readonly Color StaleColor = new Color(0.45f, 0.35f, 0.7f);

        private Material lampMaterial;
        private TextMesh label;
        private GameObject selectionRing;
        private string status = "STOP";
        private bool stale;
        private long counter;
        private string extra;

        public string EquipId { get; private set; }

        public static EquipmentMarker Create(Transform parent, EquipmentDef def, Vector3 worldPos)
        {
            var root = new GameObject("Equipment " + def.EquipId);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = worldPos;
            var marker = root.AddComponent<EquipmentMarker>();
            marker.EquipId = def.EquipId;
            marker.Build();
            return marker;
        }

        private void Build()
        {
            var body = TwinVisuals.SharedMaterial(new Color(0.55f, 0.6f, 0.68f));
            var dark = TwinVisuals.SharedMaterial(new Color(0.2f, 0.22f, 0.25f));

            TwinVisuals.Box("Base", transform, new Vector3(0, 1.75f, 0), new Vector3(10f, 3.5f, 6f), body);
            TwinVisuals.Box("Panel", transform, new Vector3(0, 2f, -3.05f), new Vector3(6f, 2f, 0.1f), dark);
            TwinVisuals.Primitive(PrimitiveType.Cylinder, "Pole", transform, new Vector3(4f, 4.5f, 2f),
                new Vector3(0.2f, 1f, 0.2f), dark);

            lampMaterial = TwinVisuals.NewMaterial(StopColor);
            TwinVisuals.Primitive(PrimitiveType.Cylinder, "Lamp", transform, new Vector3(4f, 6f, 2f),
                new Vector3(0.9f, 0.6f, 0.9f), lampMaterial);

            selectionRing = TwinVisuals.Primitive(PrimitiveType.Cylinder, "Selection", transform, new Vector3(0, 0.06f, 0),
                new Vector3(14f, 0.02f, 14f), TwinVisuals.SharedMaterial(new Color(1f, 0.85f, 0.1f)));
            selectionRing.SetActive(false);

            label = TwinVisuals.Text("Label", transform, new Vector3(0, 8.5f, 0), EquipId, 0.14f, Color.white);
            label.gameObject.AddComponent<Billboard>();

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 3f, 0);
            col.size = new Vector3(10f, 6.5f, 6f);
        }

        public void Apply(EquipmentState s)
        {
            status = string.IsNullOrEmpty(s.Status) ? "STOP" : s.Status.ToUpperInvariant();
            counter = s.Counter;
            Refresh();
        }

        public void SetStale(bool value)
        {
            if (stale == value) return;
            stale = value;
            Refresh();
        }

        public void SetExtra(string value)
        {
            if (extra == value) return;
            extra = value;
            Refresh();
        }

        public void SetSelected(bool selected) => selectionRing.SetActive(selected);

        private void Refresh()
        {
            string text = $"{EquipId}\n{status}  #{counter}";
            if (!string.IsNullOrEmpty(extra)) text += "\n" + extra;
            if (stale) text += "\nSTALE";
            label.text = text;
            label.color = stale ? new Color(0.8f, 0.75f, 1f)
                : status == "ALARM" ? new Color(1f, 0.5f, 0.5f) : status == "RUN" ? new Color(0.7f, 1f, 0.7f) : Color.white;
            if (status != "ALARM") lampMaterial.color = stale ? StaleColor : status == "RUN" ? RunColor : StopColor;
        }

        private void Update()
        {
            if (status != "ALARM") return;
            bool on = Mathf.Repeat(Time.time, 0.6f) < 0.3f;
            lampMaterial.color = on ? AlarmColor : new Color(0.3f, 0.03f, 0.03f);
        }

        private void OnDestroy()
        {
            if (lampMaterial != null) Destroy(lampMaterial);
        }
    }
}