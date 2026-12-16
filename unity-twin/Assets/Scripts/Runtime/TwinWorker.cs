using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class TwinWorker : MonoBehaviour
    {
        private static Mesh bodyMesh, armMesh, headMesh, chestMesh;
        private Transform torso, armL, armR, head;
        private StationActivity station;
        private float phase;

        private static Material Uniform => TwinMaterials.Lit("Uniform Navy", new Color(0.1f, 0.13f, 0.22f), 0f, 0.25f);
        private static Material Vest => TwinMaterials.Lit("Hi-Vis Vest", new Color(0.85f, 0.95f, 0.1f), 0f, 0.45f);
        private static Material Skin => TwinMaterials.Lit("Skin", new Color(0.78f, 0.6f, 0.48f), 0f, 0.35f);
        private static Material Helmet => TwinMaterials.Lit("Helmet White", new Color(0.92f, 0.92f, 0.9f), 0f, 0.75f);
        private static Material Boots => TwinMaterials.Lit("Safety Boots", new Color(0.08f, 0.08f, 0.08f), 0f, 0.3f);
        private static Material Gloves => TwinMaterials.Lit("Gloves", new Color(0.2f, 0.22f, 0.25f), 0f, 0.3f);

        public static TwinWorker Create(Transform parent, Vector3 position, float yaw, StationActivity station, float phase)
        {
            Build();
            var root = new GameObject("Worker");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var w = root.AddComponent<TwinWorker>();
            w.station = station;
            w.phase = phase;

            Part(root.transform, "Legs", bodyMesh, new[] { Uniform, Boots });
            w.torso = new GameObject("Torso").transform;
            w.torso.SetParent(root.transform, false);
            w.torso.localPosition = new Vector3(0, 0.95f, 0);
            Part(w.torso, "Chest", chestMesh, new[] { Vest, Uniform });
            w.armL = Part(w.torso, "Arm L", armMesh, new[] { Uniform, Vest, Gloves });
            w.armL.localPosition = new Vector3(-0.22f, 0.5f, 0);
            w.armR = Part(w.torso, "Arm R", armMesh, new[] { Uniform, Vest, Gloves });
            w.armR.localPosition = new Vector3(0.22f, 0.5f, 0);
            w.head = Part(w.torso, "Head", headMesh, new[] { Skin, Helmet });
            w.head.localPosition = new Vector3(0, 0.56f, 0);
            return w;
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go.transform;
        }

        private void Update()
        {
            float activity = station != null ? station.Activity : 1f;
            float t = Time.time * 0.9f + phase;
            float reach = (0.5f + 0.5f * Mathf.Sin(t * 1.7f)) * activity;
            torso.localRotation = Quaternion.Euler(6f + 16f * reach, 8f * Mathf.Sin(t * 0.6f), 0);
            armL.localRotation = Quaternion.Euler(-20f - 55f * reach + 6f * Mathf.Sin(t * 3.1f), 0, -6f);
            armR.localRotation = Quaternion.Euler(-15f - 60f * reach * (0.6f + 0.4f * Mathf.Sin(t * 2.3f)), 0, 6f);
            head.localRotation = Quaternion.Euler(10f * reach, 20f * Mathf.Sin(t * 0.45f + 1f), 0);
        }

        private static void Build()
        {
            if (bodyMesh != null) return;
            var cloth = new MeshKit();
            var boot = new MeshKit();
            cloth.AddFrustum(new Vector3(-0.1f, 0.1f, 0), new Vector3(-0.11f, 0.95f, 0), 0.075f, 0.1f, 12);
            cloth.AddFrustum(new Vector3(0.1f, 0.1f, 0), new Vector3(0.11f, 0.95f, 0), 0.075f, 0.1f, 12);
            cloth.AddBox(new Vector3(0, 0.95f, 0), new Vector3(0.38f, 0.16f, 0.22f));
            boot.AddBox(new Vector3(-0.1f, 0.05f, 0.04f), new Vector3(0.12f, 0.1f, 0.28f));
            boot.AddBox(new Vector3(0.1f, 0.05f, 0.04f), new Vector3(0.12f, 0.1f, 0.28f));
            bodyMesh = MeshKit.Combine("Worker Legs", cloth, boot);

            var sleeve = new MeshKit();
            var vest = new MeshKit();
            var glove = new MeshKit();
            sleeve.AddFrustum(Vector3.zero, new Vector3(0, -0.3f, 0.02f), 0.055f, 0.05f, 10);
            sleeve.AddFrustum(new Vector3(0, -0.3f, 0.02f), new Vector3(0, -0.56f, 0.08f), 0.048f, 0.04f, 10);
            vest.AddCylinder(new Vector3(0, -0.1f, 0), new Vector3(0, -0.16f, 0.005f), 0.058f, 10);
            glove.AddBox(new Vector3(0, -0.62f, 0.09f), new Vector3(0.07f, 0.12f, 0.05f));
            armMesh = MeshKit.Combine("Worker Arm", sleeve, vest, glove);

            var skin = new MeshKit();
            var helmet = new MeshKit();
            var sphere = new Vector2[9];
            for (int i = 0; i < sphere.Length; i++)
            {
                float a = -Mathf.PI / 2 + Mathf.PI * i / (sphere.Length - 1);
                sphere[i] = new Vector2(Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.12f);
            }
            skin.AddLathe(new Vector3(0, 0.12f, 0), Vector3.up, sphere, 14);
            skin.AddCylinder(new Vector3(0, -0.06f, 0), new Vector3(0, 0.04f, 0), 0.05f, 10);
            var dome = new Vector2[7];
            for (int i = 0; i < dome.Length; i++)
            {
                float a = Mathf.PI / 2 * i / (dome.Length - 1);
                dome[i] = new Vector2(Mathf.Cos(a) * 0.13f, Mathf.Sin(a) * 0.125f);
            }
            helmet.AddLathe(new Vector3(0, 0.15f, 0), Vector3.up, dome, 16);
            helmet.AddBox(new Vector3(0, 0.155f, 0.12f), new Vector3(0.2f, 0.015f, 0.1f));
            headMesh = MeshKit.Combine("Worker Head", skin, helmet);

            var chest = new MeshKit();
            var shirt = new MeshKit();
            chest.AddFrustum(new Vector3(0, 0.02f, 0), new Vector3(0, 0.46f, 0), 0.17f, 0.2f, 14);
            chest.AddBox(new Vector3(0, 0.46f, 0), new Vector3(0.46f, 0.1f, 0.22f));
            shirt.AddBox(new Vector3(0, -0.02f, 0), new Vector3(0.36f, 0.12f, 0.22f));
            chestMesh = MeshKit.Combine("Worker Chest", chest, shirt);
        }
    }
}
