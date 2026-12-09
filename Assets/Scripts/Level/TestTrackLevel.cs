using System.Collections.Generic;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>The hand-made Test Track: rolling hills, small gap, bumps, logs, mud climb, summit, ravine, finish.</summary>
    public static class TestTrackLevel
    {
        public const float GapSmallStart = 88f, GapSmallEnd = 96f;
        public const float RavineStart = 301f, RavineEnd = 319f;
        public const float FinishX = 360f, TrackEnd = 410f, TrackStart = -20f;

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Ground height along the level. Gaps return NaN.</summary>
        public static float H(float x)
        {
            if (x < 10f) return 0f;
            if (x < 70f) return 2.5f * (1f - Mathf.Cos(2f * Mathf.PI * (x - 10f) / 30f)) * 0.5f;
            if (x < 80f) return 0f;
            if (x <= GapSmallStart) { float t = (x - 80f) / 8f; return 2.2f * t * t; }
            if (x < GapSmallEnd) return float.NaN;
            if (x < 108f) { float t = (x - GapSmallEnd) / 12f; return 1.4f * (1f - t) * (1f - t); }
            if (x < 114f) return 0f;
            if (x < 162f) { float s = Mathf.Sin(Mathf.PI * (x - 114f) / 6f); return 0.7f * s * s; }
            if (x < 185f) return 0f;
            if (x <= 210f) return 3.5f * Smooth((x - 185f) / 25f);
            if (x < 220f) return 3.5f;
            if (x < 250f) return 3.5f + 10.5f * Smooth((x - 220f) / 30f);
            if (x < 262f) return 14f;
            if (x < 292f) return 14f - 10f * Smooth((x - 262f) / 30f);
            if (x <= RavineStart) { float t = (x - 292f) / (RavineStart - 292f); return 4f + 2.5f * t * t; }
            if (x < RavineEnd) return float.NaN;
            if (x < 343f) { float t = (x - RavineEnd) / 24f; return -1f + 4f * (1f - t) * (1f - t); }
            return -1f;
        }

        static StripData Strip(float x0, float x1, Surface surface)
        {
            var s = new StripData { surface = surface };
            const float step = 0.5f;
            for (float x = x0; x < x1 - step * 0.5f; x += step) s.points.Add(new Vector2(x, H(x)));
            s.points.Add(new Vector2(x1, H(x1)));
            return s;
        }

        public static LevelData Build()
        {
            var d = new LevelData { title = "Test Track", scenerySeed = 20261209 };
            d.strips.Add(Strip(TrackStart, GapSmallStart, Surface.Ground));
            d.strips.Add(Strip(GapSmallEnd, 185f, Surface.Ground));
            d.strips.Add(Strip(185f, 210f, Surface.Mud));
            d.strips.Add(Strip(210f, RavineStart, Surface.Ground));
            d.strips.Add(Strip(RavineEnd, TrackEnd, Surface.Ground));
            d.checkpoints.AddRange(new[] { 40f, 165f, 256f });
            d.logs.AddRange(new List<Vector2> { new Vector2(172.0f, 0.31f), new Vector2(172.65f, 0.31f), new Vector2(172.33f, 0.88f) });
            d.logStacks.Add(177f);
            d.finishX = FinishX;
            d.gold = 45f; d.silver = 55f; d.bronze = 70f;
            d.ComputeBounds();
            return d;
        }
    }
}
