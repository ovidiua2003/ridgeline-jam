using System;
using UnityEngine;

namespace Ridgeline
{
    public enum GraphicsLevel { Low, Medium, High, Ultra }
    public enum AntiAliasing { Off, FXAA, SMAA, MSAA2x, MSAA4x, MSAA8x }
    public enum ShadowQuality { Off, Low, Medium, High, Ultra }

    /// <summary>
    /// The player's graphics options, remembered between sessions. A preset (Low..Ultra) fills in every option;
    /// changing a single option afterwards makes the setup "Custom". Things that depend on an option (ground
    /// textures, truck paint, reflections, renderer settings...) listen to <see cref="Changed"/> and update live.
    /// </summary>
    public static class GraphicsQuality
    {
        public enum Option
        {
            RenderScale, AntiAliasing, Shadows, TextureQuality, Anisotropic, GroundDetail, GlossyPaint,
            Reflections, DetailedTruck, AmbientOcclusion, DepthOfField, MotionBlur, Particles
        }

        const string PresetKey = "Ridgeline.Graphics"; // last chosen preset (kept from the old single setting)
        const string Prefix = "Ridgeline.Gfx.";
        const string BrightnessKey = "Ridgeline.Gfx.Brightness";

        public static event Action Changed;

        /// <summary>Render scale steps (resolution the 3D scene is drawn at, relative to the screen).</summary>
        public static readonly float[] RenderScales = { 0.5f, 0.67f, 0.75f, 0.85f, 1f, 1.25f, 1.5f };
        /// <summary>Particle amount per Particles step.</summary>
        static readonly float[] ParticleScales = { 0.5f, 0.8f, 1f, 1.5f };
        public const int BrightnessSteps = 4; // -4..+4, a quarter stop each

        static int[] values;
        static GraphicsLevel? level;

        /// <summary>First-run preset: High on desktop, Medium in a desktop browser, Low on phones and tablets.</summary>
        static GraphicsLevel DefaultLevel =>
            Application.isMobilePlatform ? GraphicsLevel.Low : WebBridge.IsWeb ? GraphicsLevel.Medium : GraphicsLevel.High;

        /// <summary>Every option's value for a preset.</summary>
        public static int[] PresetValues(GraphicsLevel l)
        {
            const int Scale100 = 4;
            switch (l)
            {
                //                       scale     AA                          shadows                      tex aniso ground gloss refl truck AO DoF blur particles
                case GraphicsLevel.Low:    return new[] { Scale100, (int)AntiAliasing.FXAA, (int)ShadowQuality.Low,    1, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
                case GraphicsLevel.Medium: return new[] { Scale100, (int)AntiAliasing.FXAA, (int)ShadowQuality.Medium, 0, 1, 1, 1, 0, 0, 0, 0, 0, 1 };
                case GraphicsLevel.High:   return new[] { Scale100, (int)AntiAliasing.SMAA, (int)ShadowQuality.High,   0, 1, 1, 1, 1, 1, 1, 0, 0, 2 };
                default:
                    var ultraAa = WebBridge.IsWeb ? AntiAliasing.SMAA : AntiAliasing.MSAA4x; // MSAA can black out WebGL
                    return new[] { Scale100, (int)ultraAa, (int)ShadowQuality.Ultra, 0, 1, 1, 1, 1, 1, 1, 1, 1, 3 };
            }
        }

        static void Load()
        {
            if (values != null) return;
            level = (GraphicsLevel)Mathf.Clamp(PlayerPrefs.GetInt(PresetKey, (int)DefaultLevel), 0, 3);
            values = PresetValues(level.Value);
            if (PlayerPrefs.HasKey(Prefix + Option.Shadows))
                for (int i = 0; i < values.Length; i++)
                    values[i] = PlayerPrefs.GetInt(Prefix + (Option)i, values[i]);
        }

        static void Save()
        {
            PlayerPrefs.SetInt(PresetKey, (int)level.Value);
            for (int i = 0; i < values.Length; i++) PlayerPrefs.SetInt(Prefix + (Option)i, values[i]);
            PlayerPrefs.Save();
        }

        /// <summary>The last preset chosen. Setting it applies the preset to every option.</summary>
        public static GraphicsLevel Level
        {
            get { Load(); return level.Value; }
            set
            {
                Load();
                level = value;
                values = PresetValues(value);
                Save();
                Changed?.Invoke();
            }
        }

        /// <summary>True when some option differs from the chosen preset.</summary>
        public static bool IsCustom
        {
            get
            {
                Load();
                var p = PresetValues(level.Value);
                for (int i = 0; i < p.Length; i++) if (p[i] != values[i]) return true;
                return false;
            }
        }

        public static int Get(Option o) { Load(); return values[(int)o]; }

        public static void Set(Option o, int v)
        {
            Load();
            if (values[(int)o] == v) return;
            values[(int)o] = v;
            Save();
            Changed?.Invoke();
        }

        static bool On(Option o) => Get(o) != 0;

        public static float RenderScale => RenderScales[Mathf.Clamp(Get(Option.RenderScale), 0, RenderScales.Length - 1)];
        public static AntiAliasing AntiAliasingMode
        {
            get
            {
                var aa = (AntiAliasing)Get(Option.AntiAliasing);
                return WebBridge.IsWeb && aa >= AntiAliasing.MSAA2x ? AntiAliasing.SMAA : aa;
            }
        }
        public static ShadowQuality Shadows => (ShadowQuality)Get(Option.Shadows);
        /// <summary>Texture mipmap limit: 0 full resolution, 1 half, 2 quarter.</summary>
        public static int TextureMipLimit => Mathf.Clamp(Get(Option.TextureQuality), 0, 2);
        public static bool Anisotropic => On(Option.Anisotropic);

        /// <summary>Textured ground, roads and cliffs.</summary>
        public static bool Textures => On(Option.GroundDetail);
        /// <summary>Glossy paint on the truck.</summary>
        public static bool GlossyPaint => On(Option.GlossyPaint);
        /// <summary>Real-time reflection probe that follows the truck.</summary>
        public static bool Reflections => On(Option.Reflections);
        /// <summary>The detailed truck model instead of the low-poly one.</summary>
        public static bool DetailedTruck => On(Option.DetailedTruck);
        /// <summary>Screen-space ambient occlusion (contact shadows).</summary>
        public static bool AmbientOcclusion => On(Option.AmbientOcclusion);
        /// <summary>Soft focus on the far background.</summary>
        public static bool DepthOfField => On(Option.DepthOfField);
        /// <summary>Motion blur at high speed.</summary>
        public static bool MotionBlur => On(Option.MotionBlur);
        /// <summary>Multiplier for dust, mud and spark particles.</summary>
        public static float ParticleScale => ParticleScales[Mathf.Clamp(Get(Option.Particles), 0, ParticleScales.Length - 1)];

        /// <summary>Brightness step, -4..+4 (a quarter stop of exposure each). Not part of the presets.</summary>
        public static int Brightness
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(BrightnessKey, 0), -BrightnessSteps, BrightnessSteps);
            set
            {
                value = Mathf.Clamp(value, -BrightnessSteps, BrightnessSteps);
                if (value == Brightness) return;
                PlayerPrefs.SetInt(BrightnessKey, value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
        public static float BrightnessEV => Brightness * 0.25f;

        public static void Cycle() => Level = (GraphicsLevel)(((int)Level + 1) % 4);
        public static string PresetName => IsCustom ? "Custom" : Level.ToString();
        public static string Label => $"Graphics:  <b>{PresetName}</b>";
    }
}
