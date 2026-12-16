using System;
using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class TwinTour : MonoBehaviour
    {
        public float WarmupSeconds;

        private struct Pose
        {
            public Vector3 Pivot;
            public float Yaw, Pitch, Distance;

            public Pose(Vector3 pivot, float yaw, float pitch, float distance)
            {
                Pivot = pivot;
                Yaw = yaw;
                Pitch = pitch;
                Distance = distance;
            }

            public static Pose Lerp(Pose a, Pose b, float t) =>
                new Pose(Vector3.Lerp(a.Pivot, b.Pivot, t), Mathf.LerpAngle(a.Yaw, b.Yaw, t),
                    Mathf.Lerp(a.Pitch, b.Pitch, t), Mathf.Lerp(a.Distance, b.Distance, t));
        }

        private struct Shot
        {
            public string Name;
            public Pose From, To;
            public float Blend, Seconds;
            public bool Hud;

            public Shot(string name, float blend, Pose from, Pose to, float seconds, bool hud = false)
            {
                Name = name;
                Blend = blend;
                From = from;
                To = to;
                Seconds = seconds;
                Hud = hud;
            }
        }

        private static readonly Shot[] Shots =
        {
            new Shot("overview", 0f, new Pose(new Vector3(205f, 0f, -35f), -30f, 30f, 165f),
                new Pose(new Vector3(205f, 0f, -35f), -16f, 27f, 138f), 4f),
            new Shot("body", 0f, new Pose(new Vector3(38f, 1f, -22f), -30f, 21f, 29f),
                new Pose(new Vector3(54f, 1f, -22f), -12f, 20f, 24f), 4f),
            new Shot("paint", 1f, new Pose(new Vector3(132f, 1.5f, -23f), 18f, 19f, 29f),
                new Pose(new Vector3(150f, 1.5f, -23f), 34f, 18f, 25f), 3.5f),
            new Shot("trim", 1f, new Pose(new Vector3(238f, 1f, -22f), -42f, 20f, 27f),
                new Pose(new Vector3(256f, 1f, -22f), -24f, 19f, 23f), 3.5f),
            new Shot("inspection-repair", 1f, new Pose(new Vector3(344f, 0.5f, -38f), 10f, 19f, 32f),
                new Pose(new Vector3(354f, 0.5f, -42f), 26f, 17f, 27f), 4f),
            new Shot("yard", 0f, new Pose(new Vector3(428f, 0f, 2f), -72f, 23f, 40f),
                new Pose(new Vector3(428f, 0f, 2f), -52f, 21f, 34f), 3f),
            new Shot("inspection-hud", 0f, new Pose(new Vector3(318f, 0.5f, -25f), -44f, 11f, 30f),
                new Pose(new Vector3(318f, 0.5f, -25f), -34f, 11f, 26f), 5f, true),
        };

        public static float TotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (var shot in Shots) total += shot.Blend + shot.Seconds;
                return total;
            }
        }

        private CameraRig rig;
        private FactoryTwin twin;
        private float scale = 1f;
        private float startedAt = -1f;
        private int loggedShot = -1;

        private void Start()
        {
            twin = FactoryTwin.Instance;
            if (twin != null) scale = twin.scale;
            var cam = Camera.main;
            rig = cam != null ? cam.GetComponent<CameraRig>() : null;
        }

        private void Update()
        {
            if (rig == null) return;
            float t = Time.realtimeSinceStartup;
            if (startedAt < 0f)
            {
                Apply(Shots[0].From, Shots[0].Hud);
                if (t < WarmupSeconds) return;
                startedAt = t;
                Debug.Log("[TwinTour] start " + DateTime.UtcNow.ToString("o") + " total " + TotalSeconds + "s");
            }

            float elapsed = t - startedAt;
            for (int i = 0; i < Shots.Length; i++)
            {
                var shot = Shots[i];
                if (i > 0 && elapsed < shot.Blend)
                {
                    float k = Mathf.SmoothStep(0f, 1f, elapsed / shot.Blend);
                    Apply(Pose.Lerp(Shots[i - 1].To, shot.From, k), shot.Hud);
                    return;
                }
                if (i > 0) elapsed -= shot.Blend;
                if (elapsed < shot.Seconds || i == Shots.Length - 1)
                {
                    LogShot(i);
                    Apply(Pose.Lerp(shot.From, shot.To, Mathf.Clamp01(elapsed / shot.Seconds)), shot.Hud);
                    return;
                }
                elapsed -= shot.Seconds;
            }
        }

        private void LogShot(int index)
        {
            if (index == loggedShot) return;
            loggedShot = index;
            Debug.Log("[TwinTour] shot " + Shots[index].Name + " " + DateTime.UtcNow.ToString("o"));
        }

        private void Apply(Pose pose, bool hud)
        {
            if (twin != null) twin.HudVisible = hud;
            rig.SetView(pose.Pivot * scale, pose.Yaw, pose.Pitch, pose.Distance * scale);
        }
    }
}
