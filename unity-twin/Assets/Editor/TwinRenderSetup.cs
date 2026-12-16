using System;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmartFactory.Twin.Editor
{
    public static class TwinRenderSetup
    {
        private const string SettingsDir = "Assets/Settings";
        private const string HighPath = SettingsDir + "/TwinURP-High.asset";
        private const string WebPath = SettingsDir + "/TwinURP-Web.asset";
        private const string MaterialDir = "Assets/Resources/TwinMaterials";
        private const string PostProcessDataPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("SmartFactory/Setup Realistic Rendering")]
        public static void Setup() => Apply(BuildTarget.StandaloneWindows64);

        public static void Apply(BuildTarget target)
        {
            var high = EnsurePipeline(HighPath, "TwinRenderer-High", true);
            var web = EnsurePipeline(WebPath, "TwinRenderer-Web", false);
            EnsureTemplates();
            Assign(target == BuildTarget.WebGL ? web : high);
            KeepFogVariants();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Twin] URP 설정 적용: {(target == BuildTarget.WebGL ? WebPath : HighPath)}");
        }

        private static UniversalRenderPipelineAsset EnsurePipeline(string path, string rendererName, bool high)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                Directory.CreateDirectory(SettingsDir);
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, $"{SettingsDir}/{rendererName}.asset");
                ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);
                data.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
                if (high) AddSsao(data);
                EditorUtility.SetDirty(data);
                asset = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.shadowDistance = high ? 420f : 280f;
            asset.shadowCascadeCount = high ? 4 : 2;
            asset.supportsHDR = true;
            asset.msaaSampleCount = 1;
            asset.renderScale = 1f;
            asset.supportsCameraDepthTexture = true;
            var so = new SerializedObject(asset);
            SetInt(so, "m_MainLightShadowmapResolution", high ? 4096 : 2048);
            SetBool(so, "m_MainLightShadowsSupported", true);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetInt(so, "m_AdditionalLightsRenderingMode", 1);
            SetInt(so, "m_ColorGradingMode", 1);
            SetBool(so, "m_ReflectionProbeBlending", true);
            SetBool(so, "m_ReflectionProbeBoxProjection", true);
            var split = so.FindProperty("m_Cascade4Split");
            if (split != null) split.vector3Value = new Vector3(0.04f, 0.12f, 0.34f);
            var split2 = so.FindProperty("m_Cascade2Split");
            if (split2 != null) split2.floatValue = 0.2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void AddSsao(UniversalRendererData data)
        {
            var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (type == null) return;
            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "SSAO";
            ResourceReloader.TryReloadAllNullIn(feature, UniversalRenderPipelineAsset.packagePath);
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            data.rendererFeatures.Add(feature);

            var so = new SerializedObject(data);
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = data.rendererFeatures.Count;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();

            var fso = new SerializedObject(feature);
            SetFloat(fso, "m_Settings.Intensity", 1.4f);
            SetFloat(fso, "m_Settings.Radius", 0.45f);
            SetFloat(fso, "m_Settings.DirectLightingStrength", 0.2f);
            SetFloat(fso, "m_Settings.Falloff", 160f);
            SetBool(fso, "m_Settings.Downsample", false);
            SetInt(fso, "m_Settings.Samples", 1);
            fso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(feature);
        }

        private static void Assign(RenderPipelineAsset asset)
        {
            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        private static void KeepFogVariants()
        {
            var gs = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SetInt(gs, "m_FogStripping", 1);
            SetBool(gs, "m_FogKeepLinear", true);
            SetBool(gs, "m_FogKeepExp", true);
            SetBool(gs, "m_FogKeepExp2", true);
            gs.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureTemplates()
        {
            Directory.CreateDirectory(MaterialDir);
            Template("Lit", "Universal Render Pipeline/Lit", m => { }, Lit);
            Template("LitNormal", "Universal Render Pipeline/Lit", m => { }, m =>
            {
                Lit(m);
                m.EnableKeyword("_NORMALMAP");
            });
            Template("LitEmissive", "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }, m =>
            {
                Lit(m);
                m.EnableKeyword("_EMISSION");
            });
            Template("LitTransparent", "Universal Render Pipeline/Lit", m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.3f));
            }, Lit);
            Template("CarPaint", "Universal Render Pipeline/Complex Lit", m =>
            {
                m.SetFloat("_ClearCoat", 1f);
                m.SetFloat("_ClearCoatMask", 1f);
                m.SetFloat("_ClearCoatSmoothness", 0.96f);
            }, Lit);
            Template("ParticlesAdditive", "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
            }, m => BaseShaderGUI.SetMaterialKeywords(m, null, ParticleGUI.SetMaterialKeywords));
            Template("Skybox", "Skybox/Procedural", m => { }, m => { });
        }

        private static void Lit(Material m) => BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);

        private static void Template(string name, string shaderName, Action<Material> props, Action<Material> keywords)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Twin] 셰이더 없음: {shaderName}");
                return;
            }
            string path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            props(m);
            keywords(m);
            EditorUtility.SetDirty(m);
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = value;
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = value;
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = value;
        }
    }
}
