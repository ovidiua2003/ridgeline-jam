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

        public static GraphicsLevel Level
        {
            get
            {
                if (level == null) level = (GraphicsLevel)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)GraphicsLevel.High), 0, 3);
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

        public static void Cycle() => Level = (GraphicsLevel)(((int)Level + 1) % 4);

        public static string Label => $"Graphics:  <b>{Level}</b>";
    }
}
