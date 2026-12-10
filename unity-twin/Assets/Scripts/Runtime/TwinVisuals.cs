using System.Collections.Generic;
using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>프리팹/에셋 없이 쓰는 머티리얼·폰트·텍스트 헬퍼.</summary>
    public static class TwinVisuals
    {
        private static readonly string[] CjkFonts =
            { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "NanumGothic", "Noto Sans CJK KR", "Noto Sans KR", "Arial" };

        private static Material template;
        private static Font font;
        private static readonly Dictionary<Color, Material> shared = new Dictionary<Color, Material>();

        /// <summary>
        /// 한글 표시용 OS 폰트. WebGL 은 OS 폰트를 못 쓰므로 내장 폰트로 대체된다(한글 미표시).
        /// </summary>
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
            // 2022.2 부터 Arial.ttf 가 LegacyRuntime.ttf 로 바뀌었다.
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

        /// <summary>렌더 파이프라인(Built-in/URP)에 맞는 기본 Lit 셰이더를 기본 프리미티브에서 얻는다.</summary>
        private static Material Template
        {
            get
            {
                if (template != null) return template;
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                template = probe.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(probe);
                return template;
            }
        }

        /// <summary>같은 색은 머티리얼을 공유한다 (색이 자주 바뀌는 오브젝트는 NewMaterial 사용).</summary>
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
            var m = new Material(Template) { color = color };
            return m;
        }

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

        /// <summary>색이 있는 박스. 클릭이 필요 없는 장식은 collider 를 지운다.</summary>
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
                go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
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
