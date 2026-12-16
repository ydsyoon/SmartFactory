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

        private Material towerGreen, towerAmber, towerRed, screen;

        public string EquipId { get; private set; }
        public string Status => status;
        public bool Stale => stale;

        public static EquipmentMarker Create(Transform parent, EquipmentDef def, Vector3 worldPos)
        {
            var root = new GameObject("Equipment " + def.EquipId);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = worldPos;
            var marker = root.AddComponent<EquipmentMarker>();
            marker.EquipId = def.EquipId;
            if (TwinVisuals.Realistic) marker.BuildRealistic();
            else marker.Build();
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

        private void BuildRealistic()
        {
            var batch = new MeshBatch();
            var plinth = batch[SceneryLook.SteelDark];
            var cab = batch[SceneryLook.Cabinet];
            var seam = batch[TwinRobot.Dark];
            var chrome = batch[CarLook.Chrome];
            var tray = batch[SceneryLook.Galvanized];
            var yellow = batch[SceneryLook.Guard];
            var plate = batch[SceneryLook.LineWhite];

            plinth.AddBox(new Vector3(0, 0.06f, 1.2f), new Vector3(10f, 0.12f, 3.4f));
            for (int i = 0; i < 5; i++)
            {
                float x = -3.84f + i * 1.92f;
                cab.AddBox(new Vector3(x, 1.22f, 2.3f), new Vector3(1.88f, 2.2f, 0.8f));
                seam.AddBox(new Vector3(x, 1.22f, 1.895f), new Vector3(0.03f, 2.1f, 0.02f));
                seam.AddBox(new Vector3(x - 0.45f, 0.42f, 1.895f), new Vector3(0.5f, 0.22f, 0.02f));
                seam.AddBox(new Vector3(x + 0.45f, 0.42f, 1.895f), new Vector3(0.5f, 0.22f, 0.02f));
                chrome.AddBox(new Vector3(x - 0.12f, 1.25f, 1.88f), new Vector3(0.03f, 0.22f, 0.03f));
                chrome.AddBox(new Vector3(x + 0.12f, 1.25f, 1.88f), new Vector3(0.03f, 0.22f, 0.03f));
                plate.AddBox(new Vector3(x - 0.5f, 1.95f, 1.893f), new Vector3(0.32f, 0.12f, 0.01f));
                seam.AddBox(new Vector3(x, 2.36f, 2.3f), new Vector3(1.9f, 0.08f, 0.82f));
            }

            cab.AddBox(new Vector3(2.4f, 1.35f, -0.6f), new Vector3(3.6f, 2.5f, 2.4f));
            seam.AddBox(new Vector3(2.4f, 0.12f, -0.6f), new Vector3(3.7f, 0.12f, 2.5f));
            seam.AddBox(new Vector3(2.4f, 1.6f, -1.805f), new Vector3(2.2f, 1.2f, 0.02f));
            yellow.AddBox(new Vector3(2.4f, 2.64f, -0.6f), new Vector3(3.62f, 0.08f, 2.42f));
            for (int i = 0; i < 6; i++) seam.AddBox(new Vector3(0.8f, 0.6f + i * 0.14f, -0.6f), new Vector3(0.02f, 0.06f, 1.6f));

            for (int i = 0; i < 3; i++)
            {
                float x = -4f + i * 4f;
                tray.AddBox(new Vector3(x, 3.6f, 2.3f), new Vector3(0.08f, 1.2f, 0.08f));
            }
            tray.AddBox(new Vector3(0, 4.2f, 2.3f), new Vector3(9.4f, 0.06f, 0.5f));
            tray.AddBox(new Vector3(0, 4.28f, 2.06f), new Vector3(9.4f, 0.12f, 0.02f));
            tray.AddBox(new Vector3(0, 4.28f, 2.54f), new Vector3(9.4f, 0.12f, 0.02f));
            seam.AddCylinder(new Vector3(-3.5f, 4.26f, 2.25f), new Vector3(3.5f, 4.26f, 2.25f), 0.05f, 8);
            seam.AddCylinder(new Vector3(-3.5f, 4.26f, 2.38f), new Vector3(3.5f, 4.26f, 2.38f), 0.04f, 8);

            plinth.AddCylinder(new Vector3(-2.5f, 0f, -2.3f), new Vector3(-2.5f, 1.05f, -2.3f), 0.07f, 12);
            plinth.AddBox(new Vector3(-2.5f, 0.02f, -2.3f), new Vector3(0.5f, 0.04f, 0.5f));
            seam.AddBox(new Vector3(-2.5f, 1.22f, -2.3f), new Vector3(0.62f, 0.44f, 0.08f),
                Quaternion.Euler(-20f, 180f, 0));

            plinth.AddCylinder(new Vector3(4.2f, 2.4f, 2.4f), new Vector3(4.2f, 2.9f, 2.4f), 0.025f, 8);
            seam.AddCylinder(new Vector3(4.2f, 3.36f, 2.4f), new Vector3(4.2f, 3.42f, 2.4f), 0.095f, 16);
            batch.Build(transform, "Cabinet");

            screen = TwinMaterials.NewEmissive("HMI " + EquipId, new Color(0.03f, 0.05f, 0.08f), Color.black);
            var scr = new MeshKit();
            scr.AddBox(new Vector3(-2.5f, 1.22f, -2.3f) + Quaternion.Euler(-20f, 180f, 0) * new Vector3(0, 0, 0.045f),
                new Vector3(0.54f, 0.36f, 0.01f), Quaternion.Euler(-20f, 180f, 0));
            Renderer(transform, "Screen", scr.ToMesh("HMI Screen"), screen);

            towerGreen = TwinMaterials.NewEmissive("Tower G " + EquipId, new Color(0.1f, 0.45f, 0.15f), Color.black);
            towerAmber = TwinMaterials.NewEmissive("Tower A " + EquipId, new Color(0.55f, 0.35f, 0.05f), Color.black);
            towerRed = TwinMaterials.NewEmissive("Tower R " + EquipId, new Color(0.55f, 0.06f, 0.05f), Color.black);
            var mats = new[] { towerGreen, towerAmber, towerRed };
            for (int i = 0; i < 3; i++)
            {
                var k = new MeshKit();
                k.AddCylinder(new Vector3(4.2f, 2.92f + i * 0.145f, 2.4f), new Vector3(4.2f, 3.06f + i * 0.145f, 2.4f), 0.09f, 16);
                Renderer(transform, "Tower " + i, k.ToMesh("Signal Tower " + i), mats[i]);
            }

            selectionRing = new GameObject("Selection");
            selectionRing.transform.SetParent(transform, false);
            selectionRing.transform.localPosition = new Vector3(0, 0.04f, 0);
            selectionRing.transform.localScale = new Vector3(1.9f, 1f, 1.4f);
            selectionRing.AddComponent<MeshFilter>().sharedMesh = CarLook.RingMesh;
            var sr = selectionRing.AddComponent<MeshRenderer>();
            sr.sharedMaterial = CarLook.Selection;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            selectionRing.SetActive(false);

            label = TwinVisuals.Text("Label", transform, new Vector3(0, 6.2f, 0), EquipId, 0.12f, Color.white);
            label.gameObject.AddComponent<Billboard>();

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 3f, 0);
            col.size = new Vector3(10f, 6.5f, 6f);
            RefreshTower(false);
        }

        private static void Renderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            if (lampMaterial != null && status != "ALARM")
                lampMaterial.color = stale ? StaleColor : status == "RUN" ? RunColor : StopColor;
            if (towerGreen != null) RefreshTower(false);
        }

        private void RefreshTower(bool flashOn)
        {
            bool alarm = status == "ALARM" && !stale;
            TwinMaterials.SetEmission(towerGreen, !stale && status == "RUN" ? new Color(0.4f, 4f, 0.8f) : Color.black);
            TwinMaterials.SetEmission(towerAmber, stale || status == "STOP" ? new Color(3.5f, 2f, 0.2f) * (stale ? 0.3f : 1f) : Color.black);
            TwinMaterials.SetEmission(towerRed, alarm && flashOn ? new Color(5f, 0.3f, 0.2f) : Color.black);
            TwinMaterials.SetEmission(screen,
                stale ? new Color(0.15f, 0.12f, 0.25f)
                : alarm ? (flashOn ? new Color(1.6f, 0.15f, 0.1f) : new Color(0.4f, 0.05f, 0.03f))
                : status == "RUN" ? new Color(0.25f, 0.65f, 1.2f) : new Color(0.9f, 0.55f, 0.1f));
        }

        private void Update()
        {
            if (status != "ALARM") return;
            bool on = Mathf.Repeat(Time.time, 0.6f) < 0.3f;
            if (lampMaterial != null) lampMaterial.color = on ? AlarmColor : new Color(0.3f, 0.03f, 0.03f);
            if (towerGreen != null) RefreshTower(on);
        }

        private void OnDestroy()
        {
            if (lampMaterial != null) Destroy(lampMaterial);
            if (towerGreen != null) Destroy(towerGreen);
            if (towerAmber != null) Destroy(towerAmber);
            if (towerRed != null) Destroy(towerRed);
            if (screen != null) Destroy(screen);
        }
    }
}