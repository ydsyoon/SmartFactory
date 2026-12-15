using SmartFactory.Twin.Core;
using UnityEngine;

namespace SmartFactory.Twin
{
    public sealed class HeatmapOverlay : MonoBehaviour
    {
        private HeatmapGrid grid;
        private Texture2D texture;
        private Color32[] pixels;
        private Material material;
        private GameObject quad;
        private float nextUpload;

        public static HeatmapOverlay Create(Transform parent, HeatmapGrid grid, float scale)
        {
            var go = new GameObject("Heatmap");
            go.transform.SetParent(parent, false);
            var overlay = go.AddComponent<HeatmapOverlay>();
            overlay.Build(grid, scale);
            return overlay;
        }

        private void Build(HeatmapGrid g, float scale)
        {
            grid = g;
            texture = new Texture2D(grid.Columns, grid.Rows, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            pixels = new Color32[grid.Columns * grid.Rows];

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            material = new Material(shader) { mainTexture = texture, renderQueue = 3100 };

            quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "HeatmapQuad";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            float w = grid.Columns * grid.CellSize * scale;
            float d = grid.Rows * grid.CellSize * scale;
            quad.transform.localPosition = new Vector3(w / 2f, 0.15f, -d / 2f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(w, d, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Upload();
        }

        public bool Visible
        {
            get => quad != null && quad.activeSelf;
            set
            {
                if (quad == null) return;
                quad.SetActive(value);
                if (value) Upload();
            }
        }

        private void Update()
        {
            if (!Visible || Time.unscaledTime < nextUpload) return;
            nextUpload = Time.unscaledTime + 0.5f;
            Upload();
        }

        private void Upload()
        {
            for (int row = 0; row < grid.Rows; row++)
            {
                int texRow = grid.Rows - 1 - row;
                for (int col = 0; col < grid.Columns; col++)
                {
                    float v = Mathf.Sqrt(grid.Normalized(col, row));
                    pixels[texRow * grid.Columns + col] = Ramp(v);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private static Color32 Ramp(float v)
        {
            if (v <= 0.02f) return new Color32(26, 102, 255, 0);
            Color c = v < 0.5f
                ? Color.Lerp(new Color(0.1f, 0.4f, 1f), new Color(1f, 0.95f, 0.1f), v * 2f)
                : Color.Lerp(new Color(1f, 0.95f, 0.1f), new Color(1f, 0.1f, 0.05f), (v - 0.5f) * 2f);
            c.a = Mathf.Lerp(0.45f, 0.85f, v);
            return c;
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (material != null) Destroy(material);
        }
    }
}