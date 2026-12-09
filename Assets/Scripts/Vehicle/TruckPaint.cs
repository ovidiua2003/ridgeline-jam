using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Switches the truck body between its plain material and a glossy paint version, and turns the
    /// truck-following reflection probe on or off, following the graphics setting (live).
    /// </summary>
    public class TruckPaint : MonoBehaviour
    {
        public Renderer[] bodyRenderers;
        public Material[] plain;
        public Material[] glossy;
        [Tooltip("Real-time reflection probe that travels with the truck (Graphics: High and up).")]
        public ReflectionProbe probe;

        void OnEnable()
        {
            GraphicsQuality.Changed += Apply;
            Apply();
        }

        void OnDisable() => GraphicsQuality.Changed -= Apply;

        void Apply()
        {
            if (bodyRenderers != null)
                for (int i = 0; i < bodyRenderers.Length; i++)
                {
                    var r = bodyRenderers[i];
                    if (r == null) continue;
                    bool gloss = GraphicsQuality.GlossyPaint && glossy != null && i < glossy.Length && glossy[i] != null;
                    r.sharedMaterial = gloss ? glossy[i] : plain[i];
                }
            if (probe != null) probe.gameObject.SetActive(GraphicsQuality.Reflections);
        }
    }
}
