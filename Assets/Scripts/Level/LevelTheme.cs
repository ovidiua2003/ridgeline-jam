using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ridgeline
{
    public enum ThemeId { Forest, Autumn, DarkPine, Desert, Snow, City, Neon, Moon, Stunt }

    /// <summary>Theme facts that don't need assets: names, code letters, gravity (used by the generator and menus).</summary>
    public static class ThemeInfo
    {
        public const int Count = 9;
        static readonly string[] Names = { "Forest", "Autumn", "Dark Pine", "Desert Canyon", "Snow", "Industrial City", "Neon City", "Moon Base", "Stunt Park" };
        static readonly char[] Letters = { 'F', 'A', 'P', 'D', 'S', 'C', 'N', 'M', 'T' };

        public static string Name(ThemeId t) => Names[(int)t];
        public static char Letter(ThemeId t) => Letters[(int)t];
        public static float Gravity(ThemeId t) => t == ThemeId.Moon ? 0.45f : 1f;

        public static bool TryFromLetter(char c, out ThemeId t)
        {
            int i = Array.IndexOf(Letters, c);
            t = i >= 0 ? (ThemeId)i : ThemeId.Forest;
            return i >= 0;
        }

        public static ThemeId Random() => (ThemeId)UnityEngine.Random.Range(0, Count);
    }

    public enum YawMode { Random, Quarter, AlongRoad, FacingCamera }

    /// <summary>A family of scenery props placed along the level (e.g. "trees behind the road").</summary>
    [Serializable]
    public class PropSet
    {
        public string name;
        public GameObject[] prefabs;
        [Tooltip("Depth band (Z). The road is -1.8..1.8; the camera side edge is -3; the ground reaches back to 26.")]
        public Vector2 z = new Vector2(5f, 24f);
        public Vector2 height = new Vector2(1f, 2f);
        [Tooltip("Largest allowed footprint (m). Flat models like craters would otherwise grow huge when scaled to a height.")]
        public float maxWidth = 30f;
        [Tooltip("Distance between placements along the level (random in range).")]
        public Vector2 spacing = new Vector2(2f, 4f);
        [Range(0f, 1f)] public float chance = 1f;
        public float sink = 0.1f;
        public YawMode yaw = YawMode.Random;
        [Tooltip("Off: placed at a fixed height (baseY) instead of on the ground, e.g. a distant skyline.")]
        public bool onGround = true;
        public float baseY = -12f;
        [Tooltip("Add glowing neon strips to the camera-facing side (Neon City).")]
        public bool neonSigns;
        [Tooltip("Point light at the top of each prop (street lamps). 0 = none.")]
        public float lightIntensity;
        public float lightRange = 9f;
        public Color lightColor = new Color(1f, 0.85f, 0.6f);
    }

    /// <summary>Everything that makes a theme look and drive differently.</summary>
    [CreateAssetMenu(menuName = "Ridgeline/Level Theme")]
    public class LevelTheme : ScriptableObject
    {
        public ThemeId id;

        [Header("Ground")]
        public Material groundTop;
        public Material road;
        public Material slipperyRoad;
        public Material cliff;
        public PhysicsMaterial2D roadPhysics;
        public PhysicsMaterial2D slipperyPhysics;

        [Header("Background")]
        public Material hills;
        public Material hillsSide;
        public Material mountains;

        [Header("Light, sky & post")]
        public Color sunColor = new Color(1f, 0.85f, 0.68f);
        public float sunIntensity = 1.8f;
        public Vector3 sunEuler = new Vector3(28f, -35f, 0f);
        public Color ambientSky = new Color(0.72f, 0.70f, 0.68f);
        public Color ambientEquator = new Color(0.60f, 0.52f, 0.45f);
        public Color ambientGround = new Color(0.24f, 0.21f, 0.19f);
        public bool fog = true;
        public Color fogColor = new Color(0.86f, 0.76f, 0.62f);
        public float fogStart = 35f, fogEnd = 220f;
        public Material skybox;
        public VolumeProfile postProfile;

        [Header("Physics")]
        [Tooltip("Multiplies gravity for everything (Moon < 1). Must match ThemeInfo.Gravity so jumps are sized right.")]
        public float gravityScale = 1f;

        [Header("Effects")]
        public Color dustColor = new Color(0.78f, 0.68f, 0.52f, 0.5f);
        public Color slipperyDustColor = new Color(0.22f, 0.15f, 0.09f, 0.95f);

        [Header("Night")]
        [Tooltip("Turn on the truck's headlights.")]
        public bool headlights;
        [Tooltip("Chance that a neon sign also casts coloured light on its surroundings.")]
        [Range(0f, 1f)] public float neonLightChance = 0.5f;
        public float neonLightIntensity = 3f;
        public float neonLightRange = 8f;

        [Header("Props")]
        public GameObject obstaclePrefab;
        public PropSet[] scenery;
        public Material[] neonMaterials;
    }
}
