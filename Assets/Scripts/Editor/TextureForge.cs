using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ridgeline.EditorTools
{
    public enum SurfaceKind
    {
        Grass, Dirt, Leaves, Mud, Rock, Sand, Snow, Ice, Asphalt, AsphaltLines, WetAsphalt, WetPatch,
        Pavement, Concrete, Regolith, Turf, Track,
    }

    /// <summary>
    /// Generates seamless (tiling) surface textures in the editor, coloured from a material's base colour:
    /// an albedo map whose alpha is smoothness, and a normal map. One texture tile covers 4 x 4 m of ground.
    /// Road textures have tyre tracks where the truck's wheels run (z = ±0.6 m).
    /// </summary>
    public static class TextureForge
    {
        public const int Size = 512;
        public const string Dir = "Assets/Textures/Generated";

        // ------------------------------------------------------------ tileable noise

        static int Mod(int a, int m) => ((a % m) + m) % m;

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Value noise that repeats every 1.0 in u and v (periodU/periodV cells per tile).</summary>
        static float Value(float u, float v, int periodU, int periodV, int seed)
        {
            float x = u * periodU, y = v * periodV;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = Mod(x0, periodU), bx = Mod(x0 + 1, periodU);
            int ay = Mod(y0, periodV), by = Mod(y0 + 1, periodV);
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int period, int octaves, int seed, float gain = 0.5f, int stretchV = 1)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int p = period;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(u, v, p, p * stretchV, seed + o * 31) * amp;
                norm += amp;
                amp *= gain;
                p *= 2;
            }
            return sum / norm;
        }

        /// <summary>Thin crack-like lines (0..1, 1 = on a crack).</summary>
        static float Cracks(float u, float v, int period, int seed, float width = 0.06f)
        {
            float n = Fbm(u, v, period, 3, seed, 0.55f);
            float ridge = 1f - Mathf.Abs(n * 2f - 1f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - width, 1f, ridge));
        }

        static float Specks(float u, float v, int period, int seed, float threshold)
        {
            float n = Value(u, v, period, period, seed);
            return Mathf.Clamp01((n - threshold) / (1f - threshold));
        }

        /// <summary>Distance from v to the nearest of the two tyre tracks (v = 0.15, 0.85 → z = ±0.6 m).</summary>
        static float TrackMask(float v, float halfWidth = 0.035f)
        {
            float d = Mathf.Min(Mathf.Abs(v - 0.15f), Mathf.Abs(v - 0.85f));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth * 0.6f, halfWidth * 1.4f, d));
        }

        /// <summary>Tyre tracks that fade in and out along the road so they don't look painted on.</summary>
        static float Tracks(float u, float v, int seed, float halfWidth = 0.035f) =>
            TrackMask(v, halfWidth) * (0.55f + 0.45f * Fbm(u, v, 3, 3, seed + 77));

        // ------------------------------------------------------------ surfaces

        struct Px { public Color color; public float height, smooth; }

        static Color Tone(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);

        static Px Sample(SurfaceKind kind, float u, float v, Color c, float sm, int seed)
        {
            var p = new Px { smooth = sm };
            switch (kind)
            {
                case SurfaceKind.Grass:
                {
                    float clumps = Fbm(u, v, 6, 4, seed);
                    float blades = Value(u, v, 160, 40, seed + 7);
                    float k = Mathf.Lerp(0.78f, 1.18f, clumps) * Mathf.Lerp(0.85f, 1.1f, blades);
                    p.color = Color.Lerp(Tone(c, k), Tone(new Color(c.r * 1.25f + 0.05f, c.g * 1.1f, c.b * 0.7f), k), Mathf.Clamp01(clumps - 0.55f) * 1.5f);
                    p.height = clumps * 0.6f + blades * 0.4f;
                    p.smooth = sm * 0.6f;
                    break;
                }
                case SurfaceKind.Leaves:
                {
                    float clumps = Fbm(u, v, 6, 4, seed);
                    p.color = Tone(c, Mathf.Lerp(0.75f, 1.15f, clumps));
                    float leaf = Specks(u, v, 96, seed + 3, 0.62f);
                    if (leaf > 0f)
                    {
                        float pick = Hash(Mathf.FloorToInt(u * 96), Mathf.FloorToInt(v * 96), seed + 9);
                        var lc = pick < 0.33f ? new Color(0.85f, 0.42f, 0.10f) : pick < 0.66f ? new Color(0.68f, 0.18f, 0.08f) : new Color(0.90f, 0.72f, 0.18f);
                        p.color = Color.Lerp(p.color, lc, Mathf.Clamp01(leaf * 2.5f));
                    }
                    p.height = clumps * 0.5f + leaf * 0.5f;
                    break;
                }
                case SurfaceKind.Dirt:
                {
                    float n = Fbm(u, v, 8, 5, seed);
                    float gravel = Specks(u, v, 140, seed + 5, 0.78f);
                    float track = Tracks(u, v, seed);
                    float tread = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 96f);
                    float k = Mathf.Lerp(0.8f, 1.15f, n) - track * 0.16f + gravel * 0.22f * (1f - track) - track * tread * 0.04f;
                    p.color = Tone(c, k);
                    p.height = n * 0.7f + gravel * 0.5f * (1f - track) - track * 0.35f + track * tread * 0.05f;
                    p.smooth = sm + track * 0.12f;
                    break;
                }
                case SurfaceKind.Mud:
                {
                    float lumps = Fbm(u, v, 5, 5, seed, 0.55f);
                    float wet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.3f, lumps));
                    float track = Tracks(u, v, seed, 0.045f);
                    p.color = Tone(c, Mathf.Lerp(0.75f, 1.2f, lumps) * (1f - wet * 0.25f) * (1f - track * 0.1f));
                    p.height = lumps - track * 0.3f;
                    p.smooth = Mathf.Lerp(sm * 0.8f, 0.85f, Mathf.Max(wet, track * 0.6f));
                    break;
                }
                case SurfaceKind.Rock:
                {
                    float warp = Fbm(u, v, 4, 3, seed + 2);
                    float strata = 0.5f + 0.5f * Mathf.Sin((v * 7f + warp * 1.2f) * Mathf.PI * 2f);
                    float n = Fbm(u, v, 8, 5, seed);
                    float crack = Cracks(u, v, 5, seed + 11, 0.014f);
                    p.color = Tone(c, Mathf.Lerp(0.78f, 1.15f, strata * 0.5f + n * 0.5f) * (1f - crack * 0.35f));
                    p.height = strata * 0.5f + n * 0.5f - crack * 0.6f;
                    p.smooth = sm * 0.7f;
                    break;
                }
                case SurfaceKind.Sand:
                {
                    float warp = Fbm(u, v, 3, 3, seed);
                    float ripple = 0.5f + 0.5f * Mathf.Sin((u * 14f + warp * 1.8f) * Mathf.PI * 2f);
                    float grain = Value(u, v, 256, 256, seed + 4);
                    p.color = Tone(c, Mathf.Lerp(0.9f, 1.08f, ripple) * Mathf.Lerp(0.95f, 1.04f, grain));
                    p.height = ripple * 0.7f + grain * 0.3f;
                    p.smooth = sm * 0.5f;
                    break;
                }
                case SurfaceKind.Snow:
                {
                    float soft = Fbm(u, v, 4, 4, seed);
                    float track = Tracks(u, v, seed, 0.04f);
                    float sparkle = Specks(u, v, 220, seed + 6, 0.93f);
                    p.color = Tone(c, Mathf.Lerp(0.93f, 1.04f, soft) - track * 0.07f);
                    p.height = soft - track * 0.4f;
                    p.smooth = Mathf.Clamp01(sm + sparkle * 0.6f + track * 0.2f);
                    break;
                }
                case SurfaceKind.Ice:
                {
                    float n = Fbm(u, v, 4, 4, seed);
                    float crack = Cracks(u, v, 4, seed + 13, 0.015f);
                    p.color = Color.Lerp(Tone(c, Mathf.Lerp(0.9f, 1.08f, n)), Color.white, crack * 0.6f);
                    p.height = n * 0.3f - crack * 0.4f;
                    p.smooth = Mathf.Lerp(0.95f, 0.6f, crack);
                    break;
                }
                case SurfaceKind.Asphalt:
                case SurfaceKind.AsphaltLines:
                case SurfaceKind.WetAsphalt:
                {
                    float grain = Value(u, v, 256, 256, seed);
                    float agg = Specks(u, v, 180, seed + 1, 0.8f);
                    float patches = Fbm(u, v, 5, 4, seed + 2);
                    float crack = Cracks(u, v, 4, seed + 8, 0.012f);
                    float track = Tracks(u, v, seed, 0.05f);
                    float k = Mathf.Lerp(0.85f, 1.15f, patches) * Mathf.Lerp(0.92f, 1.08f, grain) + agg * 0.25f - track * 0.06f;
                    p.color = Tone(c, k) * (1f - crack * 0.45f);
                    p.color.a = 1f;
                    p.height = grain * 0.4f + agg * 0.4f - crack * 0.7f;
                    p.smooth = sm * 0.8f + track * 0.1f;
                    if (kind == SurfaceKind.AsphaltLines)
                    {
                        float dv = Mathf.Min(v, 1f - v);
                        float dash = (u * 2f) % 1f < 0.5f ? 1f : 0f;
                        float line = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.010f, 0.016f, dv))) * dash;
                        p.color = Color.Lerp(p.color, new Color(0.85f, 0.82f, 0.7f), line * Mathf.Lerp(0.55f, 0.85f, patches));
                    }
                    if (kind == SurfaceKind.WetAsphalt)
                    {
                        float puddle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.68f, Fbm(u, v, 4, 4, seed + 21)));
                        p.color = Color.Lerp(p.color, Tone(c, 0.55f), puddle);
                        p.height = Mathf.Lerp(p.height, 0.2f, puddle);
                        p.smooth = Mathf.Lerp(0.55f, 0.97f, puddle);
                    }
                    break;
                }
                case SurfaceKind.WetPatch:
                {
                    float n = Fbm(u, v, 4, 4, seed);
                    p.color = Tone(c, Mathf.Lerp(0.85f, 1.1f, n));
                    p.height = n * 0.15f;
                    p.smooth = Mathf.Lerp(0.85f, 0.98f, n);
                    break;
                }
                case SurfaceKind.Pavement:
                {
                    int cx = Mathf.FloorToInt(u * 4f), cy = Mathf.FloorToInt(v * 4f);
                    float fu = u * 4f - cx, fv = v * 4f - cy;
                    float seam = Mathf.Max(1f - Mathf.InverseLerp(0f, 0.03f, Mathf.Min(fu, 1f - fu)), 1f - Mathf.InverseLerp(0f, 0.03f, Mathf.Min(fv, 1f - fv)));
                    float slab = Hash(Mod(cx, 4), Mod(cy, 4), seed);
                    float n = Fbm(u, v, 8, 4, seed + 3);
                    float stain = Mathf.Clamp01((Fbm(u, v, 3, 3, seed + 9) - 0.6f) * 3f);
                    p.color = Tone(c, Mathf.Lerp(0.88f, 1.1f, slab) * Mathf.Lerp(0.94f, 1.05f, n) * (1f - seam * 0.35f) * (1f - stain * 0.2f));
                    p.height = 1f - seam + n * 0.2f;
                    break;
                }
                case SurfaceKind.Concrete:
                {
                    float n = Fbm(u, v, 6, 5, seed);
                    float pits = Specks(u, v, 160, seed + 2, 0.88f);
                    float streak = Fbm(u, v, 12, 3, seed + 5, 0.5f, 6);
                    p.color = Tone(c, Mathf.Lerp(0.85f, 1.12f, n) * (1f - pits * 0.3f) * Mathf.Lerp(0.92f, 1.04f, streak));
                    p.height = n * 0.5f - pits * 0.5f;
                    break;
                }
                case SurfaceKind.Regolith:
                {
                    float n = Fbm(u, v, 8, 5, seed);
                    float grain = Value(u, v, 256, 256, seed + 1);
                    // small craters: one per cell of an 6x6 grid, random centre and size
                    float rim = 0f, bowl = 0f;
                    int g = 6;
                    for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int cx = Mathf.FloorToInt(u * g) + ox, cy = Mathf.FloorToInt(v * g) + oy;
                        float hx = Hash(Mod(cx, g), Mod(cy, g), seed + 40), hy = Hash(Mod(cx, g), Mod(cy, g), seed + 41);
                        float r = Mathf.Lerp(0.15f, 0.4f, Hash(Mod(cx, g), Mod(cy, g), seed + 42)) / g;
                        float dx = u - (cx + hx) / g, dy = v - (cy + hy) / g;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                        if (d < 1.3f)
                        {
                            bowl = Mathf.Max(bowl, 1f - Mathf.Clamp01(d));
                            rim = Mathf.Max(rim, 1f - Mathf.Abs(d - 1f) / 0.3f);
                        }
                    }
                    float track = Tracks(u, v, seed, 0.045f);
                    p.color = Tone(c, Mathf.Lerp(0.85f, 1.1f, n) * Mathf.Lerp(0.94f, 1.05f, grain) * (1f - bowl * 0.15f) * (1f + rim * 0.1f) * (1f - track * 0.08f));
                    p.height = n * 0.4f + grain * 0.2f - bowl * 0.6f + Mathf.Clamp01(rim) * 0.4f - track * 0.3f;
                    p.smooth = sm * 0.5f;
                    break;
                }
                case SurfaceKind.Turf:
                {
                    float stripe = Mathf.FloorToInt(u * 8f) % 2 == 0 ? 1.06f : 0.94f;
                    float blades = Value(u, v, 200, 50, seed);
                    float n = Fbm(u, v, 6, 3, seed + 2);
                    p.color = Tone(c, stripe * Mathf.Lerp(0.88f, 1.08f, blades) * Mathf.Lerp(0.95f, 1.04f, n));
                    p.height = blades * 0.6f + n * 0.4f;
                    p.smooth = sm * 0.6f;
                    break;
                }
                case SurfaceKind.Track:
                {
                    float grain = Value(u, v, 256, 256, seed);
                    float skid = Fbm(u, v, 4, 3, seed + 2, 0.5f, 8);
                    float track = Tracks(u, v, seed, 0.05f);
                    p.color = Tone(c, Mathf.Lerp(0.9f, 1.08f, grain) * Mathf.Lerp(0.85f, 1.05f, skid) * (1f - track * 0.12f));
                    p.height = grain * 0.5f;
                    p.smooth = sm + track * 0.1f;
                    break;
                }
                default:
                    p.color = c;
                    p.height = 0.5f;
                    break;
            }
            p.smooth = Mathf.Clamp01(p.smooth);
            return p;
        }

        static float NormalStrength(SurfaceKind k)
        {
            switch (k)
            {
                case SurfaceKind.Rock: case SurfaceKind.Mud: case SurfaceKind.Regolith: return 5f;
                case SurfaceKind.Pavement: case SurfaceKind.Dirt: case SurfaceKind.Leaves: return 3.5f;
                case SurfaceKind.Ice: case SurfaceKind.WetPatch: return 1.2f;
                default: return 2.5f;
            }
        }

        // ------------------------------------------------------------ output

        /// <summary>Returns (albedo with smoothness in alpha, normal map); generates them if missing or if forced.</summary>
        public static (Texture2D albedo, Texture2D normal) Get(string name, SurfaceKind kind, Color baseColor, float smoothness, int seed, bool force)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Textures", "Generated");
            string aPath = $"{Dir}/{name}_A.png", nPath = $"{Dir}/{name}_N.png";

            if (force || !File.Exists(aPath) || !File.Exists(nPath))
            {
                var heights = new float[Size * Size];
                var albedo = new Color32[Size * Size];
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                    var p = Sample(kind, u, v, baseColor, smoothness, seed);
                    int i = y * Size + x;
                    heights[i] = p.height;
                    albedo[i] = new Color32((byte)(Mathf.Clamp01(p.color.r) * 255f), (byte)(Mathf.Clamp01(p.color.g) * 255f),
                        (byte)(Mathf.Clamp01(p.color.b) * 255f), (byte)(p.smooth * 255f));
                }

                float s = NormalStrength(kind);
                var normal = new Color32[Size * Size];
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float hl = heights[y * Size + Mod(x - 1, Size)], hr = heights[y * Size + Mod(x + 1, Size)];
                    float hd = heights[Mod(y - 1, Size) * Size + x], hu = heights[Mod(y + 1, Size) * Size + x];
                    var n = new Vector3((hl - hr) * s, (hd - hu) * s, 1f).normalized;
                    normal[y * Size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }

                Save(aPath, albedo, false);
                Save(nPath, normal, true);
            }
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(aPath), AssetDatabase.LoadAssetAtPath<Texture2D>(nPath));
        }

        static void Save(string path, Color32[] pixels, bool isNormal)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, isNormal);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !isNormal;
            ti.alphaSource = isNormal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.filterMode = FilterMode.Trilinear;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = Size;
            ti.SaveAndReimport();
        }
    }
}
