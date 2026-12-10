using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>
    /// 차량 마커. 프리미티브로 차체를 만들고, 이산적으로 들어오는 RTLS 좌표 사이를 부드럽게 보간 이동한다.
    /// 검사 NG(수리 대기) 차량은 빨간 차체 + 경광등, 태그만 있고 VIN 매핑이 없는 차량은 회색.
    /// </summary>
    public sealed class VehicleMarker : MonoBehaviour
    {
        public static readonly Color NormalColor = new Color(0.12f, 0.42f, 0.8f);
        public static readonly Color DefectColor = new Color(0.86f, 0.16f, 0.16f);
        public static readonly Color UnmappedColor = new Color(0.6f, 0.6f, 0.6f);

        private const float SmoothTime = 0.35f;

        private Material bodyMaterial;
        private GameObject beacon;
        private Material beaconMaterial;
        private TextMesh label;
        private GameObject selectionRing;
        private Vector3 target;
        private Vector3 velocity;
        private bool ng;

        public string TagId { get; private set; }

        public static VehicleMarker Create(Transform parent, string tagId)
        {
            var root = new GameObject("Vehicle " + tagId);
            root.transform.SetParent(parent, false);
            var marker = root.AddComponent<VehicleMarker>();
            marker.TagId = tagId;
            marker.Build();
            return marker;
        }

        private void Build()
        {
            // 차량 길이 방향 = 로컬 +z (진행 방향)
            bodyMaterial = TwinVisuals.NewMaterial(NormalColor);
            var dark = TwinVisuals.SharedMaterial(new Color(0.12f, 0.12f, 0.14f));
            var glass = TwinVisuals.SharedMaterial(new Color(0.55f, 0.75f, 0.9f));

            TwinVisuals.Box("Body", transform, new Vector3(0, 0.85f, 0), new Vector3(1.9f, 0.9f, 4.6f), bodyMaterial);
            TwinVisuals.Box("Cabin", transform, new Vector3(0, 1.6f, -0.3f), new Vector3(1.7f, 0.7f, 2.4f), bodyMaterial);
            TwinVisuals.Box("Windshield", transform, new Vector3(0, 1.6f, 0.92f), new Vector3(1.6f, 0.55f, 0.05f), glass);
            foreach (var (x, z) in new[] { (-0.95f, 1.5f), (0.95f, 1.5f), (-0.95f, -1.5f), (0.95f, -1.5f) })
            {
                var wheel = TwinVisuals.Primitive(PrimitiveType.Cylinder, "Wheel", transform, new Vector3(x, 0.4f, z),
                    new Vector3(0.8f, 0.15f, 0.8f), dark);
                wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }

            beaconMaterial = TwinVisuals.NewMaterial(DefectColor);
            beacon = TwinVisuals.Primitive(PrimitiveType.Sphere, "Beacon", transform, new Vector3(0, 2.4f, -0.3f),
                Vector3.one * 0.7f, beaconMaterial);
            beacon.SetActive(false);

            selectionRing = TwinVisuals.Primitive(PrimitiveType.Cylinder, "Selection", transform, new Vector3(0, 0.06f, 0),
                new Vector3(7f, 0.02f, 7f), TwinVisuals.SharedMaterial(new Color(1f, 0.85f, 0.1f)));
            selectionRing.SetActive(false);

            label = TwinVisuals.Text("Label", transform, new Vector3(0, 4.2f, 0), TagId, 0.12f, Color.white);
            label.gameObject.AddComponent<Billboard>();

            // 클릭 선택용 collider 는 루트 하나만 둔다.
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.2f, 0);
            col.size = new Vector3(3f, 2.6f, 5.5f);
        }

        public void Apply(VehicleState s, Vector3 worldPos, bool snap)
        {
            ng = s.Ng;
            bodyMaterial.color = s.Ng ? DefectColor : string.IsNullOrEmpty(s.Vin) ? UnmappedColor : NormalColor;
            beacon.SetActive(s.Ng);

            string name = string.IsNullOrEmpty(s.Vin) ? s.TagId : Short(s.Vin);
            label.text = s.Ng ? $"{name}\nNG {s.DefectCode}" : name;
            label.color = s.Ng ? new Color(1f, 0.55f, 0.55f) : Color.white;

            if (snap)
            {
                transform.localPosition = worldPos;
                velocity = Vector3.zero;
            }
            target = worldPos;
        }

        public void SetSelected(bool selected) => selectionRing.SetActive(selected);

        private void Update()
        {
            Vector3 before = transform.localPosition;
            Vector3 next = Vector3.SmoothDamp(before, target, ref velocity, SmoothTime);
            transform.localPosition = next;

            Vector3 move = next - before;
            move.y = 0;
            if (move.sqrMagnitude > 1e-6f)
            {
                var look = Quaternion.LookRotation(move.normalized, Vector3.up);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, look, Time.deltaTime * 6f);
            }

            if (ng)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                beaconMaterial.color = Color.Lerp(new Color(0.4f, 0.02f, 0.02f), new Color(1f, 0.2f, 0.2f), pulse);
                beacon.transform.localScale = Vector3.one * (0.6f + 0.25f * pulse);
            }
        }

        private void OnDestroy()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (beaconMaterial != null) Destroy(beaconMaterial);
        }

        /// <summary>VIN 17자리 중 뒤 6자리(생산 일련번호)만 라벨에 쓴다.</summary>
        public static string Short(string vin) => vin.Length > 6 ? "…" + vin.Substring(vin.Length - 6) : vin;
    }
}
