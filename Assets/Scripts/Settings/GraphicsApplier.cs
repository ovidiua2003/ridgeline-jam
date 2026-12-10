using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ridgeline
{
    /// <summary>
    /// Applies the graphics setting to the renderer: shadows (distance, cascades, resolution), ambient
    /// occlusion, anti-aliasing, depth of field and speed-based motion blur. Listens for changes and
    /// updates live. In the editor, renderer settings are put back when Play mode ends so the
    /// project's assets aren't left modified.
    /// </summary>
    public class GraphicsApplier : MonoBehaviour
    {
        public Camera cam;
        [Tooltip("The renderer's Screen Space Ambient Occlusion feature (on for High and Ultra).")]
        public ScriptableRendererFeature ambientOcclusion;
        [Tooltip("Global volume with depth of field (Ultra).")]
        public Volume depthOfField;
        [Tooltip("Global volume with motion blur, faded in with speed (Ultra).")]
        public Volume motionBlur;
        public TruckController truck;
        [Tooltip("Speed where motion blur starts and where it is at full strength (m/s).")]
        public Vector2 blurSpeed = new Vector2(12f, 20f);

        // Original values, restored when Play mode ends (editor) so assets stay clean.
        static bool captured;
        static float origShadowDistance;
        static int origCascades, origMsaa, origMipLimit;
        static float origRenderScale;
        static AnisotropicFiltering origAniso;
        static object origShadowRes;
        static bool origAo;
        static ScriptableRendererFeature capturedAo;

        static readonly FieldInfo ShadowResField =
            typeof(UniversalRenderPipelineAsset).GetField("m_MainLightShadowmapResolution", BindingFlags.Instance | BindingFlags.NonPublic);

        float blurWeight;

        void OnEnable()
        {
            GraphicsQuality.Changed += Apply;
            Apply();
        }

        void OnDisable() => GraphicsQuality.Changed -= Apply;

        static UniversalRenderPipelineAsset Urp => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        void Capture()
        {
            if (captured || Urp == null) return;
            captured = true;
            origShadowDistance = Urp.shadowDistance;
            origCascades = Urp.shadowCascadeCount;
            origMsaa = Urp.msaaSampleCount;
            origShadowRes = ShadowResField?.GetValue(Urp);
            origRenderScale = Urp.renderScale;
            origMipLimit = QualitySettings.globalTextureMipmapLimit;
            origAniso = QualitySettings.anisotropicFiltering;
            capturedAo = ambientOcclusion;
            // Always put AO back on: builds strip its shaders if the saved renderer has it off, and the player
            // then can't create the renderer at all (black/static screen). The setting turns it off at runtime.
            origAo = true;
            Application.quitting += Restore;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

#if UNITY_EDITOR
        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Restore();
        }
#endif

        static void Restore()
        {
            var urp = Urp;
            if (!captured || urp == null) return;
            urp.shadowDistance = origShadowDistance;
            urp.shadowCascadeCount = origCascades;
            urp.msaaSampleCount = origMsaa;
            if (origShadowRes != null) ShadowResField?.SetValue(urp, origShadowRes);
            urp.renderScale = origRenderScale;
            QualitySettings.globalTextureMipmapLimit = origMipLimit;
            QualitySettings.anisotropicFiltering = origAniso;
            if (capturedAo != null) capturedAo.SetActive(origAo);
            captured = false;
        }

        public void Apply()
        {
            Capture();
            var urp = Urp;
            var aa = GraphicsQuality.AntiAliasingMode;
            var shadows = GraphicsQuality.Shadows;
            if (urp != null)
            {
                switch (shadows)
                {
                    case ShadowQuality.Off: urp.shadowDistance = 0f; urp.shadowCascadeCount = 1; break;
                    case ShadowQuality.Low: urp.shadowDistance = 45f; urp.shadowCascadeCount = 1; SetShadowRes(urp, 1024); break;
                    case ShadowQuality.Medium: urp.shadowDistance = 70f; urp.shadowCascadeCount = 2; SetShadowRes(urp, 2048); break;
                    case ShadowQuality.High: urp.shadowDistance = 110f; urp.shadowCascadeCount = 4; SetShadowRes(urp, 2048); break;
                    default: urp.shadowDistance = 160f; urp.shadowCascadeCount = 4; SetShadowRes(urp, 4096); break;
                }
                urp.msaaSampleCount = aa == AntiAliasing.MSAA8x ? 8 : aa == AntiAliasing.MSAA4x ? 4 : aa == AntiAliasing.MSAA2x ? 2 : 1;
                urp.renderScale = GraphicsQuality.RenderScale;
            }
            // Shadows off: the sun stops casting too (a zero shadow distance alone isn't honoured everywhere).
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) l.shadows = shadows == ShadowQuality.Off ? LightShadows.None : LightShadows.Soft;

            QualitySettings.globalTextureMipmapLimit = GraphicsQuality.TextureMipLimit;
            QualitySettings.anisotropicFiltering = GraphicsQuality.Anisotropic ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;

            if (ambientOcclusion != null) ambientOcclusion.SetActive(GraphicsQuality.AmbientOcclusion);

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = aa == AntiAliasing.FXAA ? AntialiasingMode.FastApproximateAntialiasing
                                  : aa == AntiAliasing.SMAA ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                                  : AntialiasingMode.None; // Off, or MSAA (done by the renderer)
                data.antialiasingQuality = AntialiasingQuality.High;
            }

            if (depthOfField != null) depthOfField.weight = GraphicsQuality.DepthOfField ? 1f : 0f;
            if (motionBlur != null && !GraphicsQuality.MotionBlur) motionBlur.weight = blurWeight = 0f;
            ApplyBrightness();
        }

        Volume brightness;
        ColorAdjustments exposure;

        /// <summary>Brightness: a top-priority global volume that only overrides post exposure (theme grading stays).</summary>
        void ApplyBrightness()
        {
            float ev = GraphicsQuality.BrightnessEV;
            if (brightness == null)
            {
                if (Mathf.Approximately(ev, 0f)) return;
                var go = new GameObject("Brightness Volume");
                go.transform.SetParent(transform, false);
                brightness = go.AddComponent<Volume>();
                brightness.isGlobal = true;
                brightness.priority = 1000f;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.DontSave;
                exposure = profile.Add<ColorAdjustments>(false);
                exposure.postExposure.overrideState = true;
                brightness.sharedProfile = profile;
            }
            exposure.postExposure.value = ev;
            brightness.weight = Mathf.Approximately(ev, 0f) ? 0f : 1f;
        }

        static void SetShadowRes(UniversalRenderPipelineAsset urp, int res)
        {
            if (ShadowResField == null) return;
            try { ShadowResField.SetValue(urp, System.Enum.ToObject(ShadowResField.FieldType, res)); }
            catch { /* field layout changed in this URP version: keep the asset's resolution */ }
        }

        void Update()
        {
            if (motionBlur == null || !GraphicsQuality.MotionBlur) return;
            float target = truck != null ? Mathf.InverseLerp(blurSpeed.x, blurSpeed.y, truck.Speed) : 0f;
            blurWeight = Mathf.MoveTowards(blurWeight, target, Time.unscaledDeltaTime * 2f);
            motionBlur.weight = blurWeight;
        }
    }
}
