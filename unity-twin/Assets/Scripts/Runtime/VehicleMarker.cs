using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartFactory.Twin
{
    public sealed class VehicleMarker : MonoBehaviour
    {
        public static readonly Color NormalColor = new Color(0.12f, 0.42f, 0.8f);
        public static readonly Color DefectColor = new Color(0.86f, 0.16f, 0.16f);
        public static readonly Color UnmappedColor = new Color(0.6f, 0.6f, 0.6f);
        public static readonly Color StaleColor = new Color(0.32f, 0.3f, 0.38f);

        private const float SmoothTime = 0.35f;
        private const float TurnRate = 260f;

        private Material bodyMaterial;
        private GameObject beacon;
        private Material beaconMaterial;
        private TextMesh label;
        private GameObject selectionRing;
        private Vector3 target;
        private Vector3 velocity;
        private Vector3 pendingVelocity;
        private float heldFor;
        private bool ng;
        private bool stale;
        private VehicleState last;
        private string lastVin;
        private readonly HeadingTracker tracker = new HeadingTracker();

        private bool realistic;
        private CarModel model;
        private Transform body;
        private MeshRenderer paint, outfit, glass, trim, chrome, head, drl, tail, plate, under, brake, skid, stand;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<MeshRenderer> wheelRenderers = new List<MeshRenderer>();
        private readonly Dictionary<Renderer, Material[]> baseMaterials = new Dictionary<Renderer, Material[]>();
        private BuildStage stage = (BuildStage)(-1);
        private float heading = 90f;
        private float targetHeading = 90f;
        private float targetLift;
        private float wheelAngle;

        public string TagId { get; private set; }
        public BuildStage Stage => stage;

        public static VehicleMarker Create(Transform parent, string tagId)
        {
            var root = new GameObject("Vehicle " + tagId);
            root.transform.SetParent(parent, false);
            var marker = root.AddComponent<VehicleMarker>();
            marker.TagId = tagId;
            marker.realistic = TwinVisuals.Realistic;
            if (marker.realistic) marker.BuildRealistic();
            else marker.BuildSimple();
            return marker;
        }

        private void BuildSimple()
        {
            bodyMaterial = TwinVisuals.NewMaterial(NormalColor);
            var dark = TwinVisuals.SharedMaterial(new Color(0.12f, 0.12f, 0.14f));
            var glassMat = TwinVisuals.SharedMaterial(new Color(0.55f, 0.75f, 0.9f));

            TwinVisuals.Box("Body", transform, new Vector3(0, 0.85f, 0), new Vector3(1.9f, 0.9f, 4.6f), bodyMaterial);
            TwinVisuals.Box("Cabin", transform, new Vector3(0, 1.6f, -0.3f), new Vector3(1.7f, 0.7f, 2.4f), bodyMaterial);
            TwinVisuals.Box("Windshield", transform, new Vector3(0, 1.6f, 0.92f), new Vector3(1.6f, 0.55f, 0.05f), glassMat);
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

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.2f, 0);
            col.size = new Vector3(3f, 2.6f, 5.5f);
        }

        private void BuildRealistic()
        {
            model = CarMeshFactory.Get(VehicleAppearance.StyleFor(null, TagId));
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            paint = Part("Paint", body, model.Paint, CarLook.Steel);
            outfit = Part("Outfit", body, model.Outfit, CarLook.Steel);
            glass = Part("Glass", body, model.Glass, CarLook.Glass);
            trim = Part("Trim", body, model.Trim, CarLook.Trim);
            chrome = Part("Chrome", body, model.Chrome, CarLook.Chrome, ShadowCastingMode.Off);
            head = Part("Head", body, model.Head, CarLook.HeadOff, ShadowCastingMode.Off);
            drl = Part("Drl", body, model.Drl, CarLook.Drl, ShadowCastingMode.Off);
            tail = Part("Tail", body, model.Tail, CarLook.TailOff, ShadowCastingMode.Off);
            plate = Part("Plate", body, model.Plate, CarLook.Plate, ShadowCastingMode.Off);
            under = Part("Under", body, model.Under, CarLook.Under);
            brake = Part("Brake", body, model.Brake, CarLook.Brake, ShadowCastingMode.Off);
            skid = Part("Skid", transform, model.Skid, CarLook.Skid);
            stand = Part("Stand", transform, model.Stand, CarLook.Stand);

            for (int i = 0; i < model.WheelPositions.Length; i++)
            {
                var w = new GameObject("Wheel" + i).transform;
                w.SetParent(body, false);
                w.localPosition = model.WheelPositions[i];
                w.localRotation = model.WheelPositions[i].x < 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity;
                w.gameObject.AddComponent<MeshFilter>().sharedMesh = model.Wheel;
                var r = w.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { CarLook.Tire, CarLook.Rim };
                baseMaterials[r] = r.sharedMaterials;
                wheels.Add(w);
                wheelRenderers.Add(r);
            }

            beacon = new GameObject("Beacon");
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = new Vector3(0, model.Height + 1.1f, 0);
            beacon.AddComponent<MeshFilter>().sharedMesh = CarLook.BeaconMesh;
            var br = beacon.AddComponent<MeshRenderer>();
            br.sharedMaterial = CarLook.Beacon;
            br.shadowCastingMode = ShadowCastingMode.Off;
            beacon.SetActive(false);

            selectionRing = new GameObject("Selection");
            selectionRing.transform.SetParent(transform, false);
            selectionRing.transform.localPosition = new Vector3(0, 0.03f, 0);
            selectionRing.transform.localScale = new Vector3(0.75f, 1f, 1.1f);
            selectionRing.AddComponent<MeshFilter>().sharedMesh = CarLook.RingMesh;
            var sr = selectionRing.AddComponent<MeshRenderer>();
            sr.sharedMaterial = CarLook.Selection;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            selectionRing.SetActive(false);

            label = TwinVisuals.Text("Label", transform, new Vector3(0, model.Height + 2.2f, 0), TagId, 0.1f, Color.white);
            label.gameObject.AddComponent<Billboard>();

            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.1f, 0);
            col.size = new Vector3(model.Width + 0.8f, 2.4f, model.Length + 0.8f);

            var lod = gameObject.AddComponent<LODGroup>();
            var main = new List<Renderer> { paint, outfit, glass, trim, head, tail, under, skid, stand };
            main.AddRange(wheelRenderers);
            var all = new List<Renderer>(main) { chrome, drl, plate, brake };
            lod.SetLODs(new[] { new LOD(0.045f, all.ToArray()), new LOD(0.006f, main.ToArray()) });
            lod.RecalculateBounds();
            ApplyStage(BuildStage.BodyInWhite, null);
        }

        private MeshRenderer Part(string name, Transform parent, Mesh mesh, Material material,
                                  ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            baseMaterials[r] = new[] { material };
            return r;
        }

        private void SetBase(Renderer r, Material m)
        {
            baseMaterials[r] = new[] { m };
        }

        private void ApplyStage(BuildStage next, VehicleState s)
        {
            stage = next;
            var color = VehicleAppearance.PaintFor(s?.Vin, TagId);
            Material paintMat = next == BuildStage.BodyInWhite ? CarLook.Steel
                : next == BuildStage.Primer ? CarLook.Ecoat
                : CarLook.Paint(color);
            SetBase(paint, paintMat);
            SetBase(outfit, paintMat);
            SetBase(glass, VehicleAppearance.HasGlass(next) ? CarLook.Glass : CarLook.Cavity);
            bool complete = next == BuildStage.Complete;
            SetBase(head, complete ? CarLook.HeadOn : CarLook.HeadOff);
            SetBase(tail, complete ? CarLook.TailOn : CarLook.TailOff);

            bool trimmed = next >= BuildStage.Trimmed;
            outfit.gameObject.SetActive(trimmed);
            trim.gameObject.SetActive(trimmed);
            chrome.gameObject.SetActive(trimmed);
            head.gameObject.SetActive(trimmed);
            tail.gameObject.SetActive(trimmed);
            plate.gameObject.SetActive(complete);
            drl.gameObject.SetActive(complete);
            bool hasWheels = VehicleAppearance.HasWheels(next);
            foreach (var w in wheels) w.gameObject.SetActive(hasWheels);
            brake.gameObject.SetActive(hasWheels);
            bool onSkid = VehicleAppearance.OnSkid(next);
            skid.gameObject.SetActive(onSkid);
            stand.gameObject.SetActive(next == BuildStage.Trimmed);
            targetLift = onSkid ? model.SkidLift : 0f;
            ApplyMaterials();
        }

        private void ApplyMaterials()
        {
            foreach (var pair in baseMaterials)
            {
                var mats = pair.Value;
                if (!stale)
                {
                    pair.Key.sharedMaterials = mats;
                    continue;
                }
                var ghost = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++) ghost[i] = TwinMaterials.Ghost(mats[i]);
                pair.Key.sharedMaterials = ghost;
            }
        }

        public void Apply(VehicleState s, Vector3 worldPos, bool snap)
        {
            if (realistic)
            {
                targetHeading = tracker.Update(s.X, s.Y);
                var nextStage = VehicleAppearance.StageFor(s.ZoneId, s.X, s.Y);
                if (nextStage != stage || last == null || lastVin != s.Vin) ApplyStage(nextStage, s);
            }
            last = s;
            lastVin = s.Vin;
            ng = s.Ng;
            Refresh();

            if (snap)
            {
                transform.localPosition = worldPos;
                velocity = Vector3.zero;
                heldFor = 0f;
                if (realistic)
                {
                    heading = targetHeading;
                    transform.localRotation = Quaternion.Euler(0, heading, 0);
                    body.localPosition = new Vector3(0, targetLift, 0);
                }
            }
            target = worldPos;
        }

        public void SetStale(bool value)
        {
            if (stale == value) return;
            stale = value;
            if (realistic) ApplyMaterials();
            Refresh();
        }

        private void Refresh()
        {
            if (last == null) return;
            if (!realistic)
            {
                var baseColor = last.Ng ? DefectColor : string.IsNullOrEmpty(last.Vin) ? UnmappedColor : NormalColor;
                bodyMaterial.color = stale ? Color.Lerp(baseColor, StaleColor, 0.75f) : baseColor;
            }
            beacon.SetActive(last.Ng && !stale);
            string name = string.IsNullOrEmpty(last.Vin) ? last.TagId : Short(last.Vin);
            string text = last.Ng ? $"{name}\nNG {last.DefectCode}" : name;
            label.text = stale ? text + "\nSTALE" : text;
            label.color = stale ? new Color(0.75f, 0.72f, 0.85f) : last.Ng ? new Color(1f, 0.55f, 0.55f) : Color.white;
        }

        public void SetSelected(bool selected) => selectionRing.SetActive(selected);

        public Vector3 Position => transform.localPosition;
        public Vector3 Target => target;
        public bool Stale => stale;
        public bool Released => heldFor > VehicleSpacing.HoldLimit;

        public Vector3 Propose(float dt)
        {
            pendingVelocity = velocity;
            return dt > 0f
                ? Vector3.SmoothDamp(transform.localPosition, target, ref pendingVelocity, SmoothTime, Mathf.Infinity, dt)
                : transform.localPosition;
        }

        public void Commit(Vector3 next, bool held, float dt)
        {
            Vector3 before = transform.localPosition;
            transform.localPosition = next;
            velocity = held ? Vector3.zero : pendingVelocity;
            if (held) heldFor += dt;
            else if (!Released || (target - next).sqrMagnitude < 0.01f) heldFor = 0f;
            Animate(next - before);
        }

        public void Teleport(Vector3 position)
        {
            transform.localPosition = position;
            velocity = Vector3.zero;
            heldFor = 0f;
            Animate(Vector3.zero);
        }

        private void Animate(Vector3 move)
        {
            if (realistic)
            {
                UpdateRealistic(move);
                return;
            }

            move.y = 0;
            if (move.sqrMagnitude > 1e-6f)
            {
                var look = Quaternion.LookRotation(move.normalized, Vector3.up);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, look, Time.deltaTime * 6f);
            }

            if (ng && !stale)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                beaconMaterial.color = Color.Lerp(new Color(0.4f, 0.02f, 0.02f), new Color(1f, 0.2f, 0.2f), pulse);
                beacon.transform.localScale = Vector3.one * (0.6f + 0.25f * pulse);
            }
        }

        private void UpdateRealistic(Vector3 move)
        {
            float dt = Time.deltaTime;
            heading = Mathf.MoveTowardsAngle(heading, targetHeading, TurnRate * dt);
            transform.localRotation = Quaternion.Euler(0, heading, 0);

            var lp = body.localPosition;
            lp.y = Mathf.MoveTowards(lp.y, targetLift, 0.8f * dt);
            body.localPosition = lp;

            if (wheels.Count > 0 && wheels[0].gameObject.activeSelf && dt > 0f)
            {
                Vector3 forward = transform.localRotation * Vector3.forward;
                float distance = Vector3.Dot(move, forward);
                wheelAngle = (wheelAngle + distance / model.WheelRadius * Mathf.Rad2Deg) % 360f;
                for (int i = 0; i < wheels.Count; i++)
                {
                    bool left = model.WheelPositions[i].x < 0;
                    wheels[i].localRotation = left
                        ? Quaternion.Euler(0, 180f, 0) * Quaternion.Euler(-wheelAngle, 0, 0)
                        : Quaternion.Euler(wheelAngle, 0, 0);
                }
            }

            if (ng && !stale)
            {
                float t = Time.time;
                beacon.transform.localPosition = new Vector3(0, model.Height + 1.1f + Mathf.Sin(t * 3f) * 0.12f, 0);
                beacon.transform.localRotation = Quaternion.Euler(0, t * 120f, 0);
                beacon.transform.localScale = Vector3.one * (0.9f + 0.15f * Mathf.Sin(t * 8f));
            }
        }

        private void OnDestroy()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (beaconMaterial != null) Destroy(beaconMaterial);
        }

        public static string Short(string vin) => vin.Length > 6 ? "…" + vin.Substring(vin.Length - 6) : vin;
    }
}
