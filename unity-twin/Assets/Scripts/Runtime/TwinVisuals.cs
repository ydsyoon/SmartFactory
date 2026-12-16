using System.Collections.Generic;
using UnityEngine;

namespace SmartFactory.Twin
{
    public static class TwinVisuals
    {
        private static readonly string[] CjkFonts =
            { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "NanumGothic", "Noto Sans CJK KR", "Noto Sans KR", "Arial" };

        public static bool Realistic = true;
        private static Font font;
        private static readonly Dictionary<Color, Material> shared = new Dictionary<Color, Material>();

        public static Font Font
        {
            get
            {
                if (font != null) return font;
#if !UNITY_WEBGL || UNITY_EDITOR
                font = Font.CreateDynamicFontFromOSFont(CjkFonts, 32);
#endif
                if (font == null) font = LoadBuiltinFont();
                return font;
            }
        }

        private static Font LoadBuiltinFont()
        {
            foreach (var name in new[] { "LegacyRuntime.ttf", "Arial.ttf" })
            {
                try
                {
                    var f = Resources.GetBuiltinResource<Font>(name);
                    if (f != null) return f;
                }
                catch (System.ArgumentException)
                {
                }
            }
            return null;
        }

        public static Material SharedMaterial(Color color)
        {
            if (!shared.TryGetValue(color, out var m))
            {
                m = NewMaterial(color);
                shared[color] = m;
            }
            return m;
        }

        public static Material NewMaterial(Color color)
        {
            var m = TwinMaterials.NewLit("Simple", color, 0f, 0.3f);
            return m;
        }

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material material,
                                     bool keepCollider = false)
        {
            return Primitive(PrimitiveType.Cube, name, parent, localPos, size, material, keepCollider);
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
                                           Vector3 scale, Material material, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static Material textMaterial;
        private static Font textMaterialFont;

        private static Material TextMaterial(Font f)
        {
            if (textMaterial != null && textMaterialFont == f) return textMaterial;
            var shader = Shader.Find("SmartFactory/WorldText");
            if (shader == null) return f.material;
            textMaterial = new Material(shader) { name = "WorldText", mainTexture = f.material.mainTexture };
            textMaterialFont = f;
            Font.textureRebuilt += rebuilt =>
            {
                if (rebuilt == textMaterialFont && textMaterial != null)
                    textMaterial.mainTexture = rebuilt.material.mainTexture;
            };
            return textMaterial;
        }

        public static TextMesh Text(string name, Transform parent, Vector3 localPos, string text, float characterSize,
                                    Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            var f = Font;
            if (f != null)
            {
                tm.font = f;
                go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(f);
            }
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = characterSize;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            return tm;
        }
    }
}
