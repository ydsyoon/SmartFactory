using UnityEngine;
using UnityEngine.Rendering;
#if TWIN_URP
using UnityEngine.Rendering.Universal;
#endif

namespace SmartFactory.Twin
{
    public static class TwinAtmosphere
    {
        public static void Setup(Transform root, Camera cam, float scale)
        {
            Light sun = null;
#if UNITY_2023_1_OR_NEWER
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
            var lights = Object.FindObjectsOfType<Light>();
#endif
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional) sun = l;
            }
            if (sun == null)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            sun.color = new Color(1f, 0.95f, 0.87f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;

            var sky = Resources.Load<Material>("TwinMaterials/Skybox");
            if (sky == null)
            {
                var shader = Shader.Find("Skybox/Procedural");
                if (shader != null) sky = new Material(shader);
            }
            if (sky != null)
            {
                sky = new Material(sky) { name = "Twin Sky" };
                if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.035f);
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.85f);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.52f, 0.58f, 0.66f));
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.3f, 0.33f, 0.28f));
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.61f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.43f, 0.43f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.18f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0009f / Mathf.Max(0.01f, scale);
            RenderSettings.fogColor = new Color(0.66f, 0.7f, 0.75f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.9f;

            var probeGo = new GameObject("Plant Reflection Probe");
            probeGo.transform.SetParent(root, false);
            probeGo.transform.localPosition = new Vector3(200f, 6f, -35f) * scale;
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(430f, 30f, 130f) * scale;
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.intensity = 1f;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 600f * scale;
            probe.cullingMask = ~0;
            probeGo.AddComponent<ProbeRefresh>().Probe = probe;

            cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.6f, 0.66f, 0.74f);
            cam.allowHDR = true;
            cam.allowMSAA = false;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2500f * scale;
            cam.fieldOfView = 45f;

#if TWIN_URP
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
                data.renderShadows = true;

                var volume = new GameObject("Post Processing").AddComponent<Volume>();
                volume.transform.SetParent(root, false);
                volume.isGlobal = true;
                volume.priority = 10f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Twin Post";
                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1f);
                bloom.intensity.Override(0.5f);
                bloom.scatter.Override(0.65f);
                var color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.3f);
                color.contrast.Override(12f);
                color.saturation.Override(6f);
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(0.22f);
                vignette.smoothness.Override(0.45f);
                var white = profile.Add<WhiteBalance>(true);
                white.temperature.Override(-4f);
                volume.sharedProfile = profile;
            }
#endif
        }

        private sealed class ProbeRefresh : MonoBehaviour
        {
            public ReflectionProbe Probe;
            private int frames;

            private void Update()
            {
                frames++;
                if (frames == 3 || frames == 90)
                {
                    DynamicGI.UpdateEnvironment();
                    Probe.RenderProbe();
                }
                if (frames > 90) enabled = false;
            }
        }
    }
}
