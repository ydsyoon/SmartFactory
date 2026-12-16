using UnityEngine;
using UnityEngine.Rendering;

namespace SmartFactory.Twin
{
    public enum RobotTool { WeldGun, PaintBell, Gripper }

    public sealed class TwinRobot : MonoBehaviour
    {
        private static Mesh baseMesh, turretMesh, lowerMesh, upperMesh, wristMesh, gunMesh, bellMesh, gripperMesh;

        private Transform j1, j2, j3, j5, tip;
        private StationActivity station;
        private RobotTool tool;
        private ParticleSystem fx;
        private float phase;
        private float period;
        private float clock;
        private float sweep;
        private float nextEmit;

        public static Material Orange => TwinMaterials.Lit("Robot Orange", new Color(0.95f, 0.4f, 0.03f), 0.15f, 0.62f);
        public static Material White => TwinMaterials.Lit("Robot White", new Color(0.9f, 0.9f, 0.88f), 0.1f, 0.72f);
        public static Material Dark => TwinMaterials.Lit("Robot Dark", new Color(0.1f, 0.1f, 0.11f), 0.4f, 0.5f);
        public static Material ToolMetal => TwinMaterials.Lit("Robot Tool", new Color(0.55f, 0.57f, 0.6f), 0.85f, 0.55f);

        public static TwinRobot Create(Transform parent, Vector3 position, Vector3 lookAt, RobotTool tool,
                                       StationActivity station, float phase, float sweep = 32f)
        {
            Build();
            var root = new GameObject("Robot " + tool);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            Vector3 dir = lookAt - position;
            dir.y = 0;
            if (dir.sqrMagnitude > 1e-4f) root.transform.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            var r = root.AddComponent<TwinRobot>();
            r.tool = tool;
            r.station = station;
            r.phase = phase;
            r.sweep = sweep;
            r.period = tool == RobotTool.PaintBell ? 6f : tool == RobotTool.Gripper ? 8f : 4.5f;
            var color = tool == RobotTool.PaintBell ? White : Orange;
            var pair = new[] { color, Dark };

            Part(root.transform, "Base", baseMesh, pair);
            r.j1 = Joint(root.transform, "J1", new Vector3(0, 0.45f), turretMesh, pair);
            r.j2 = Joint(r.j1, "J2", new Vector3(0, 0.7f, 0.3f), lowerMesh, pair);
            r.j3 = Joint(r.j2, "J3", new Vector3(0, 1.25f, 0), upperMesh, pair);
            r.j5 = Joint(r.j3, "J5", new Vector3(0, 0, 1.32f), wristMesh, pair);
            var toolMesh = tool == RobotTool.PaintBell ? bellMesh : tool == RobotTool.Gripper ? gripperMesh : gunMesh;
            Part(r.j5, "Tool", toolMesh, tool == RobotTool.PaintBell ? new[] { White, ToolMetal } : new[] { ToolMetal, Dark });
            r.tip = new GameObject("Tip").transform;
            r.tip.SetParent(r.j5, false);
            r.tip.localPosition = tool == RobotTool.PaintBell ? new Vector3(0, 0, 0.72f)
                : tool == RobotTool.Gripper ? new Vector3(0, 0, 0.6f) : new Vector3(0, -0.15f, 0.85f);
            if (tool != RobotTool.Gripper) r.fx = CreateFx(r.tip, tool);
            r.Pose(0f, 0f);
            return r;
        }

        private static Transform Joint(Transform parent, string name, Vector3 pos, Mesh mesh, Material[] mats)
        {
            var t = Part(parent, name, mesh, mats);
            t.localPosition = pos;
            return t;
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            return go.transform;
        }

        private static ParticleSystem CreateFx(Transform tip, RobotTool tool)
        {
            var go = new GameObject(tool == RobotTool.WeldGun ? "Sparks" : "Mist");
            go.transform.SetParent(tip, false);
            go.transform.localRotation = Quaternion.Euler(tool == RobotTool.WeldGun ? 90f : 0f, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.01f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            if (tool == RobotTool.WeldGun)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
                main.gravityModifier = 1.3f;
                main.startColor = new Color(1f, 0.85f, 0.55f);
                shape.angle = 55f;
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.4f),
                            new GradientColorKey(new Color(0.8f, 0.2f, 0.05f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.035f;
                pr.lengthScale = 1f;
                pr.sharedMaterial = TwinMaterials.Additive("Weld Spark", new Color(4f, 2.4f, 1f));
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
                main.gravityModifier = 0.05f;
                main.startColor = new Color(0.8f, 0.85f, 0.9f);
                shape.angle = 18f;
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.0f, 0f), new GradientAlphaKey(0.18f, 0.2f), new GradientAlphaKey(0f, 1f) });
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                pr.sharedMaterial = TwinMaterials.Additive("Paint Mist", new Color(0.35f, 0.37f, 0.4f));
            }
            col.color = grad;
            ps.Play();
            return ps;
        }

        private void Update()
        {
            float activity = station != null ? station.Activity : 1f;
            bool frozen = station != null && station.Alarm;
            if (!frozen) clock += Time.deltaTime * Mathf.Lerp(0.25f, 1f, activity);
            float u = Mathf.Repeat(clock / period + phase, 1f);
            Pose(u, activity);

            if (fx == null || frozen || activity < 0.9f || Time.time < nextEmit) return;
            float s = 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI * 2f);
            if (tool == RobotTool.WeldGun)
            {
                if (s > 0.8f && Mathf.Repeat(u * 10f, 1f) < 0.3f)
                {
                    fx.Emit(Random.Range(8, 18));
                    nextEmit = Time.time + 0.05f;
                }
            }
            else if (s > 0.45f)
            {
                fx.Emit(2);
                nextEmit = Time.time + 0.04f;
            }
        }

        private void Pose(float u, float activity)
        {
            float w = u * Mathf.PI * 2f;
            float s = 0.5f - 0.5f * Mathf.Cos(w);
            float a1, a2, a3, a5;
            switch (tool)
            {
                case RobotTool.PaintBell:
                    a1 = sweep * Mathf.Sin(w);
                    a2 = 8f + 14f * s + 6f * Mathf.Sin(w * 3f);
                    a3 = 40f - 12f * Mathf.Sin(w * 3f);
                    a5 = 45f + 10f * Mathf.Sin(w * 2f);
                    break;
                case RobotTool.Gripper:
                    a1 = -70f + 140f * s;
                    a2 = 5f + 10f * Mathf.Abs(Mathf.Sin(w));
                    a3 = 50f;
                    a5 = 40f;
                    break;
                default:
                    a1 = sweep * Mathf.Sin(w);
                    a2 = 12f + 16f * s;
                    a3 = 42f - 6f * s;
                    a5 = 30f + 18f * Mathf.Sin(w * 2f);
                    break;
            }
            j1.localRotation = Quaternion.Euler(0, Mathf.LerpAngle(0f, a1, activity), 0);
            j2.localRotation = Quaternion.Euler(Mathf.Lerp(-8f, a2, activity), 0, 0);
            j3.localRotation = Quaternion.Euler(Mathf.Lerp(70f, a3, activity), 0, 0);
            j5.localRotation = Quaternion.Euler(Mathf.Lerp(20f, a5, activity), 0, 0);
        }

        private static void Build()
        {
            if (baseMesh != null) return;
            Vector3 x = Vector3.right;

            var c = new MeshKit();
            var d = new MeshKit();
            d.AddBox(new Vector3(0, 0.12f, 0), new Vector3(1.0f, 0.24f, 1.0f));
            c.AddFrustum(new Vector3(0, 0.24f, 0), new Vector3(0, 0.45f, 0), 0.42f, 0.38f, 24);
            baseMesh = MeshKit.Combine("Robot Base", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddFrustum(Vector3.zero, new Vector3(0, 0.12f, 0), 0.4f, 0.38f, 24);
            c.AddBox(new Vector3(0, 0.3f, 0.05f), new Vector3(0.7f, 0.36f, 0.8f));
            c.AddBox(new Vector3(0, 0.62f, 0.2f), new Vector3(0.52f, 0.42f, 0.55f));
            d.AddCylinder(new Vector3(-0.42f, 0.45f, -0.2f), new Vector3(-0.12f, 0.45f, -0.2f), 0.13f, 16);
            d.AddCylinder(new Vector3(0.12f, 0.35f, -0.3f), new Vector3(0.12f, 0.75f, -0.3f), 0.11f, 16);
            turretMesh = MeshKit.Combine("Robot Turret", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddBox(new Vector3(0, 0.62f, 0), new Vector3(0.28f, 1.1f, 0.34f));
            c.AddCylinder(-x * 0.2f, x * 0.2f, 0.2f, 20);
            c.AddCylinder(new Vector3(-0.17f, 1.25f, 0), new Vector3(0.17f, 1.25f, 0), 0.17f, 20);
            d.AddCylinder(-x * 0.27f, x * 0.27f, 0.13f, 16);
            d.AddCylinder(new Vector3(0.23f, 0.12f, -0.16f), new Vector3(0.23f, 0.9f, -0.05f), 0.07f, 12);
            lowerMesh = MeshKit.Combine("Robot Lower Arm", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddBox(new Vector3(0, 0.04f, 0.02f), new Vector3(0.4f, 0.4f, 0.55f));
            c.AddFrustum(new Vector3(0, 0.04f, 0.25f), new Vector3(0, 0.02f, 1.22f), 0.15f, 0.1f, 16);
            d.AddBox(new Vector3(0, 0.06f, -0.42f), new Vector3(0.28f, 0.28f, 0.32f));
            d.AddCylinder(new Vector3(-0.23f, 0, 0), new Vector3(0.23f, 0, 0), 0.12f, 16);
            upperMesh = MeshKit.Combine("Robot Upper Arm", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddBox(new Vector3(0, 0, 0.11f), new Vector3(0.16f, 0.17f, 0.2f));
            d.AddCylinder(new Vector3(-0.12f, 0, 0), new Vector3(0.12f, 0, 0), 0.09f, 16);
            d.AddCylinder(new Vector3(0, 0, 0.2f), new Vector3(0, 0, 0.26f), 0.075f, 16);
            wristMesh = MeshKit.Combine("Robot Wrist", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddBox(new Vector3(0, 0.08f, 0.42f), new Vector3(0.24f, 0.3f, 0.3f));
            c.AddBeam(new Vector3(0, 0.05f, 0.55f), new Vector3(0, 0.05f, 0.86f), 0.07f, 0.09f);
            c.AddBeam(new Vector3(0, -0.36f, 0.5f), new Vector3(0, -0.36f, 0.86f), 0.07f, 0.09f);
            c.AddBeam(new Vector3(0, 0.05f, 0.55f), new Vector3(0, -0.36f, 0.55f), 0.07f, 0.09f, Vector3.forward);
            d.AddCylinder(new Vector3(0, 0.0f, 0.85f), new Vector3(0, -0.12f, 0.85f), 0.02f, 8);
            d.AddCylinder(new Vector3(0, -0.31f, 0.85f), new Vector3(0, -0.18f, 0.85f), 0.02f, 8);
            d.AddCylinder(new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.1f, 0.2f, 0.6f), 0.03f, 8);
            gunMesh = MeshKit.Combine("Weld Gun", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddCylinder(new Vector3(0, 0, 0.26f), new Vector3(0, 0, 0.58f), 0.075f, 16);
            c.AddBox(new Vector3(0, 0.08f, 0.38f), new Vector3(0.12f, 0.08f, 0.18f));
            d.AddFrustum(new Vector3(0, 0, 0.58f), new Vector3(0, 0, 0.66f), 0.05f, 0.1f, 20);
            d.AddCylinder(new Vector3(0, 0, 0.66f), new Vector3(0, 0, 0.69f), 0.1f, 20);
            bellMesh = MeshKit.Combine("Paint Bell", c, d);

            c = new MeshKit();
            d = new MeshKit();
            c.AddBox(new Vector3(0, 0, 0.3f), new Vector3(0.5f, 0.06f, 0.08f));
            c.AddBox(new Vector3(0, 0, 0.42f), new Vector3(0.9f, 0.05f, 0.05f));
            d.AddBox(new Vector3(-0.42f, -0.05f, 0.48f), new Vector3(0.05f, 0.15f, 0.12f));
            d.AddBox(new Vector3(0.42f, -0.05f, 0.48f), new Vector3(0.05f, 0.15f, 0.12f));
            d.AddCylinder(new Vector3(-0.2f, 0, 0.44f), new Vector3(-0.2f, -0.12f, 0.44f), 0.04f, 10);
            d.AddCylinder(new Vector3(0.2f, 0, 0.44f), new Vector3(0.2f, -0.12f, 0.44f), 0.04f, 10);
            gripperMesh = MeshKit.Combine("Gripper", c, d);
        }
    }
}
