using System;
using UnityEngine;

namespace Ridgeline
{
    public enum GraphicsLevel { Low, Medium, High, Ultra }

    /// <summary>
    /// The player's graphics setting, remembered between sessions. Things that depend on it
    /// (ground textures, truck paint, reflections...) listen to <see cref="Changed"/> and update live.
    /// </summary>
    public static class GraphicsQuality
    {
        const string Key = "Ridgeline.Graphics";
        static GraphicsLevel? level;

        public static event Action Changed;

        /// <summary>First-run setting: High on desktop, Medium in the browser (WebGL is slower).</summary>
        static GraphicsLevel DefaultLevel => WebBridge.IsWeb ? GraphicsLevel.Medium : GraphicsLevel.High;

        public static GraphicsLevel Level
        {
            get
            {
                if (level == null) level = (GraphicsLevel)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)DefaultLevel), 0, 3);
                return level.Value;
            }
            set
            {
                if (level == value) return;
                level = value;
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>Textured ground, roads and cliffs.</summary>
        public static bool Textures => Level >= GraphicsLevel.Medium;
        /// <summary>Glossy paint on the truck.</summary>
        public static bool GlossyPaint => Level >= GraphicsLevel.Medium;
        /// <summary>Real-time reflection probe that follows the truck.</summary>
        public static bool Reflections => Level >= GraphicsLevel.High;
        /// <summary>The detailed truck model instead of the low-poly one.</summary>
        public static bool DetailedTruck => Level >= GraphicsLevel.High;

        /// <summary>Screen-space ambient occlusion (contact shadows).</summary>
        public static bool AmbientOcclusion => Level >= GraphicsLevel.High;
        /// <summary>Soft focus on the far background.</summary>
        public static bool DepthOfField => Level >= GraphicsLevel.Ultra;
        /// <summary>Motion blur at high speed.</summary>
        public static bool MotionBlur => Level >= GraphicsLevel.Ultra;
        /// <summary>Multiplier for dust, mud and spark particles.</summary>
        public static float ParticleScale => Level == GraphicsLevel.Low ? 0.5f : Level == GraphicsLevel.Medium ? 0.8f : Level == GraphicsLevel.High ? 1f : 1.5f;

        public static void Cycle() => Level = (GraphicsLevel)(((int)Level + 1) % 4);

        public static string Label => $"Graphics:  <b>{Level}</b>";
    }
}
