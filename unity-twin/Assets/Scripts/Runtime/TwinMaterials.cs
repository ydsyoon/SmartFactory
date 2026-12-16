using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartFactory.Twin
{
    public static class TwinMaterials
    {
        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> templates = new Dictionary<string, Material>();

        public static bool IsUrp => GraphicsSettings.currentRenderPipeline != null;

        private static Material Template(string name, string urpShader, string builtinShader)
        {
            if (templates.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Material>("TwinMaterials/" + name);
            if (t == null)
            {
                var shader = Shader.Find(IsUrp ? urpShader : builtinShader);
                if (shader == null) shader = Shader.Find("Standard");
                t = new Material(shader);
            }
            templates[name] = t;
            return t;
        }

        private static Material LitTemplate => Template("Lit", "Universal Render Pipeline/Lit", "Standard");
        private static Material NormalTemplate => Template("LitNormal", "Universal Render Pipeline/Lit", "Standard");
        private static Material EmissiveTemplate => Template("LitEmissive", "Universal Render Pipeline/Lit", "Standard");
        private static Material GlassTemplate => Template("LitTransparent", "Universal Render Pipeline/Lit", "Standard");
        private static Material AdditiveTemplate =>
            Template("ParticlesAdditive", "Universal Render Pipeline/Particles/Unlit", "Legacy Shaders/Particles/Additive");

        public static Material Lit(string name, Color color, float metallic, float smoothness, Texture2D albedo = null,
                                   Vector2? tiling = null, Texture2D normal = null, float normalScale = 1f)
        {
            string key = "lit:" + name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = NewLit(name, color, metallic, smoothness, albedo, tiling, normal, normalScale);
            cache[key] = m;
            return m;
        }

        public static Material NewLit(string name, Color color, float metallic, float smoothness, Texture2D albedo = null,
                                      Vector2? tiling = null, Texture2D normal = null, float normalScale = 1f)
        {
            var m = new Material(normal != null ? NormalTemplate : LitTemplate) { name = name };
            SetColor(m, color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat(IsUrp ? "_Smoothness" : "_Glossiness", smoothness);
            if (albedo != null)
            {
                SetTexture(m, IsUrp ? "_BaseMap" : "_MainTex", albedo, tiling);
                if (IsUrp) SetTexture(m, "_MainTex", albedo, tiling);
            }
            if (normal != null)
            {
                SetTexture(m, "_BumpMap", normal, tiling);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        public static Material CarPaint(string name, Color color, float metallic, float smoothness)
        {
            string key = "paint:" + name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Template("CarPaint", "Universal Render Pipeline/Complex Lit", "Standard")) { name = name };
            SetColor(m, color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat(IsUrp ? "_Smoothness" : "_Glossiness", smoothness);
            if (m.HasProperty("_ClearCoatMask"))
            {
                m.SetFloat("_ClearCoatMask", 1f);
                m.SetFloat("_ClearCoatSmoothness", 0.96f);
                m.EnableKeyword("_CLEARCOAT");
            }
            cache[key] = m;
            return m;
        }

        public static Material Emissive(string name, Color color, Color emission)
        {
            string key = "emi:" + name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = NewEmissive(name, color, emission);
            cache[key] = m;
            return m;
        }

        public static Material NewEmissive(string name, Color color, Color emission)
        {
            var m = new Material(EmissiveTemplate) { name = name };
            SetColor(m, color);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat(IsUrp ? "_Smoothness" : "_Glossiness", 0.6f);
            SetEmission(m, emission);
            return m;
        }

        public static void SetEmission(Material m, Color emission)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission);
        }

        public static Material Glass(string name, Color tint, float smoothness = 0.95f)
        {
            string key = "glass:" + name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(GlassTemplate) { name = name };
            SetColor(m, tint);
            m.SetFloat("_Metallic", 0.1f);
            m.SetFloat(IsUrp ? "_Smoothness" : "_Glossiness", smoothness);
            MakeTransparent(m);
            cache[key] = m;
            return m;
        }

        public static Material Additive(string name, Color color)
        {
            string key = "add:" + name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(AdditiveTemplate) { name = name };
            SetColor(m, color);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", color);
            if (IsUrp)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ADD");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            var tex = TwinTextures.SoftDot;
            SetTexture(m, IsUrp ? "_BaseMap" : "_MainTex", tex, null);
            if (IsUrp) SetTexture(m, "_MainTex", tex, null);
            cache[key] = m;
            return m;
        }

        public static Material Ghost(Material source)
        {
            if (source == null) return null;
            string key = "ghost:" + source.name;
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(GlassTemplate) { name = source.name + " Ghost" };
            Color c = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
            float g = c.grayscale * 0.6f + 0.25f;
            SetColor(m, new Color(g, g, g * 1.05f, 0.45f));
            m.SetFloat("_Metallic", 0f);
            m.SetFloat(IsUrp ? "_Smoothness" : "_Glossiness", 0.3f);
            MakeTransparent(m);
            cache[key] = m;
            return m;
        }

        public static void SetColor(Material m, Color color)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        }

        private static void SetTexture(Material m, string prop, Texture tex, Vector2? tiling)
        {
            if (!m.HasProperty(prop)) return;
            m.SetTexture(prop, tex);
            if (tiling.HasValue) m.SetTextureScale(prop, tiling.Value);
        }

        public static void MakeTransparent(Material m)
        {
            if (IsUrp)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
