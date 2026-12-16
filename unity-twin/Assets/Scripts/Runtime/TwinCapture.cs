using System.Collections;
using System.IO;
using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class TwinCapture : MonoBehaviour
    {
        public string Directory;
        public float WarmupSeconds = 45f;

        private struct Shot
        {
            public string Name;
            public Vector3 Pivot;
            public float Yaw, Pitch, Distance;
            public bool Hud, Labels;

            public Shot(string name, Vector3 pivot, float yaw, float pitch, float distance, bool hud = false,
                        bool labels = true)
            {
                Name = name;
                Pivot = pivot;
                Yaw = yaw;
                Pitch = pitch;
                Distance = distance;
                Hud = hud;
                Labels = labels;
            }
        }

        private static readonly Shot[] Shots =
        {
            new Shot("01-overview", new Vector3(200f, 0f, -35f), -12f, 40f, 250f),
            new Shot("02-body-shop", new Vector3(45f, 1f, -25f), -18f, 21f, 24f),
            new Shot("03-paint-shop", new Vector3(140f, 1.5f, -25f), 28f, 19f, 26f),
            new Shot("04-trim-line", new Vector3(250f, 1f, -25f), -35f, 20f, 24f),
            new Shot("05-inspection-repair", new Vector3(352f, 0.5f, -48f), 22f, 17f, 32f),
            new Shot("06-car-closeup", new Vector3(234f, 0.9f, -25f), -55f, 12f, 8f, false, false),
            new Shot("07-yard", new Vector3(428f, 0f, 2f), -60f, 22f, 36f),
            new Shot("08-dashboard", new Vector3(200f, 0f, -40f), 0f, 38f, 300f, true),
        };

        private IEnumerator Start()
        {
            System.IO.Directory.CreateDirectory(Directory);
            yield return new WaitForSecondsRealtime(WarmupSeconds);
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            var twin = FactoryTwin.Instance;
            float scale = twin != null ? twin.scale : 1f;
            foreach (var shot in Shots)
            {
                if (twin != null) twin.HudVisible = shot.Hud;
                foreach (var tm in FindObjectsOfType<TextMesh>())
                    if (tm.name == "Label") tm.GetComponent<Renderer>().enabled = shot.Labels;
                if (rig != null) rig.SetView(shot.Pivot * scale, shot.Yaw, shot.Pitch, shot.Distance * scale);
                yield return new WaitForSecondsRealtime(1.2f);
                string path = Path.Combine(Directory, shot.Name + ".png");
                yield return new WaitForEndOfFrame();
                var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                yield return new WaitForSecondsRealtime(0.3f);
                Debug.Log("[TwinCapture] " + path);
            }
            if (twin != null) twin.HudVisible = true;
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }
    }
}
