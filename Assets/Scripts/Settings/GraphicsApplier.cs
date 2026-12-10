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
        static int origCascades, origMsaa;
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
            if (capturedAo != null) capturedAo.SetActive(origAo);
            captured = false;
        }

        public void Apply()
        {
            Capture();
            var level = GraphicsQuality.Level;
            var urp = Urp;
            if (urp != null)
            {
                switch (level)
                {
                    case GraphicsLevel.Low: urp.shadowDistance = 45f; urp.shadowCascadeCount = 1; SetShadowRes(urp, 1024); break;
                    case GraphicsLevel.Medium: urp.shadowDistance = 70f; urp.shadowCascadeCount = 2; SetShadowRes(urp, 2048); break;
                    case GraphicsLevel.High: urp.shadowDistance = 110f; urp.shadowCascadeCount = 4; SetShadowRes(urp, 2048); break;
                    default: urp.shadowDistance = 160f; urp.shadowCascadeCount = 4; SetShadowRes(urp, 4096); break;
                }
                urp.msaaSampleCount = level == GraphicsLevel.Ultra && !WebBridge.IsWeb ? 4 : 1; // MSAA can black out WebGL in Unity 6
            }

            if (ambientOcclusion != null) ambientOcclusion.SetActive(GraphicsQuality.AmbientOcclusion);

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.antialiasing = level <= GraphicsLevel.Medium
                    ? AntialiasingMode.FastApproximateAntialiasing
                    : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = level == GraphicsLevel.Ultra ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            }

            if (depthOfField != null) depthOfField.weight = GraphicsQuality.DepthOfField ? 1f : 0f;
            if (motionBlur != null && !GraphicsQuality.MotionBlur) motionBlur.weight = blurWeight = 0f;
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
