using System.Collections.Generic;
using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    public static class CarLook
    {
        private static readonly Dictionary<int, Material> paints = new Dictionary<int, Material>();
        private static readonly Dictionary<BodyStyle, Mesh> parked = new Dictionary<BodyStyle, Mesh>();
        private static Mesh beaconMesh, ringMesh;

        public static GameObject Parked(Transform parent, BodyStyle style, PaintColor color, Vector3 position, float yaw,
                                        float lift = 0f)
        {
            var model = CarMeshFactory.Get(style);
            if (!parked.TryGetValue(style, out var mesh))
            {
                var parts = new List<CombineInstance>();
                foreach (var m in new[] { model.Paint, model.Outfit, model.Glass, model.Trim, model.Chrome, model.Head,
                                          model.Drl, model.Tail, model.Plate, model.Under, model.Brake })
                {
                    parts.Add(new CombineInstance { mesh = m, subMeshIndex = 0, transform = Matrix4x4.identity });
                }
                foreach (var p in model.WheelPositions)
                {
                    var tr = Matrix4x4.TRS(p, p.x < 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity, Vector3.one);
                    for (int s = 0; s < model.Wheel.subMeshCount; s++)
                        parts.Add(new CombineInstance { mesh = model.Wheel, subMeshIndex = s, transform = tr });
                }
                mesh = new Mesh { name = "Parked " + style, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(parts.ToArray(), false, true);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                parked[style] = mesh;
            }

            var paint = Paint(color);
            var mats = new List<Material> { paint, paint, Glass, Trim, Chrome, HeadOff, HeadOff, TailOff, Plate, Under, Brake };
            for (int i = 0; i < model.WheelPositions.Length; i++)
            {
                mats.Add(Tire);
                if (model.Wheel.subMeshCount > 1) mats.Add(Rim);
            }

            var go = new GameObject("Parked " + style);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position + Vector3.up * lift;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            return go;
        }

        public static Material Paint(PaintColor color)
        {
            if (paints.TryGetValue(color.Rgb, out var m)) return m;
            var c = TwinVisuals.Hex(color.Rgb);
            m = TwinMaterials.CarPaint("Paint " + color.Name, c, color.Metallic ? 0.7f : 0.05f, color.Metallic ? 0.82f : 0.88f);
            paints[color.Rgb] = m;
            return m;
        }

        public static Material Steel => TwinMaterials.Lit("Car BIW Steel", new Color(0.6f, 0.61f, 0.62f), 0.85f, 0.55f,
            TwinTextures.BrushedMetal, new Vector2(2f, 2f));
        public static Material Ecoat => TwinMaterials.Lit("Car E-Coat", new Color(0.2f, 0.21f, 0.23f), 0.1f, 0.62f);
        public static Material Glass => TwinMaterials.Lit("Car Glass", new Color(0.025f, 0.035f, 0.042f), 0.25f, 0.97f);
        public static Material Cavity => TwinMaterials.Lit("Car Cavity", new Color(0.1f, 0.1f, 0.105f), 0.4f, 0.25f);
        public static Material Trim => TwinMaterials.Lit("Car Trim", new Color(0.035f, 0.035f, 0.04f), 0f, 0.5f);
        public static Material Chrome => TwinMaterials.Lit("Car Chrome", new Color(0.92f, 0.92f, 0.94f), 1f, 0.93f);
        public static Material HeadOff => TwinMaterials.Lit("Car Head Off", new Color(0.62f, 0.64f, 0.68f), 0.7f, 0.95f);
        public static Material HeadOn => TwinMaterials.Emissive("Car Head On", new Color(0.85f, 0.88f, 0.92f),
            new Color(0.9f, 0.95f, 1.05f));
        public static Material Drl => TwinMaterials.Emissive("Car DRL", Color.white, new Color(5f, 5.3f, 6f));
        public static Material TailOff => TwinMaterials.Lit("Car Tail Off", new Color(0.32f, 0.03f, 0.035f), 0.2f, 0.92f);
        public static Material TailOn => TwinMaterials.Emissive("Car Tail On", new Color(0.45f, 0.02f, 0.02f),
            new Color(2.6f, 0.08f, 0.05f));
        public static Material Plate => TwinMaterials.Lit("Car Plate", new Color(0.9f, 0.9f, 0.88f), 0f, 0.55f);
        public static Material Under => TwinMaterials.Lit("Car Under", new Color(0.025f, 0.025f, 0.028f), 0f, 0.2f);
        public static Material Brake => TwinMaterials.Lit("Car Brake", new Color(0.36f, 0.36f, 0.37f), 0.9f, 0.5f);
        public static Material Skid => TwinMaterials.Lit("Car Skid", new Color(0.5f, 0.52f, 0.55f), 0.7f, 0.42f,
            TwinTextures.BrushedMetal);
        public static Material Stand => TwinMaterials.Lit("Car Stand", new Color(0.95f, 0.7f, 0.05f), 0f, 0.55f);
        public static Material Tire => TwinMaterials.Lit("Car Tire", new Color(0.04f, 0.04f, 0.042f), 0f, 0.32f,
            TwinTextures.Rubber, new Vector2(6f, 1f));
        public static Material Rim => TwinMaterials.Lit("Car Rim", new Color(0.72f, 0.73f, 0.75f), 1f, 0.82f);
        public static Material Beacon => TwinMaterials.Emissive("Car NG Beacon", new Color(0.8f, 0.05f, 0.05f),
            new Color(6f, 0.25f, 0.2f));
        public static Material Selection => TwinMaterials.Emissive("Selection", new Color(1f, 0.8f, 0.1f),
            new Color(3f, 2.2f, 0.2f));

        public static Mesh BeaconMesh
        {
            get
            {
                if (beaconMesh != null) return beaconMesh;
                var kit = new MeshKit();
                kit.AddFrustum(new Vector3(0, -0.45f, 0), Vector3.zero, 0f, 0.3f, 4, false);
                kit.AddFrustum(Vector3.zero, new Vector3(0, 0.25f, 0), 0.3f, 0f, 4, false);
                beaconMesh = kit.ToMesh("NG Beacon");
                return beaconMesh;
            }
        }

        public static Mesh RingMesh
        {
            get
            {
                if (ringMesh != null) return ringMesh;
                var kit = new MeshKit();
                kit.AddLathe(Vector3.zero, Vector3.up,
                    new List<Vector2> { new Vector2(3.6f, 0f), new Vector2(3.45f, 0.02f), new Vector2(3.2f, 0f) }, 64);
                ringMesh = kit.ToMesh("Selection Ring");
                return ringMesh;
            }
        }
    }
}
