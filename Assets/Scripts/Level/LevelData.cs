using System.Collections.Generic;
using UnityEngine;

namespace Ridgeline
{
    public enum Surface { Ground, Mud }

    /// <summary>One continuous piece of drivable ground (gaps split strips; surface changes start a new strip).</summary>
    public class StripData
    {
        public Surface surface;
        public List<Vector2> points = new List<Vector2>();
    }

    /// <summary>Everything needed to build a level: ground profile, checkpoints, props, medal times.</summary>
    public class LevelData
    {
        public string title;
        public List<StripData> strips = new List<StripData>();
        public List<float> checkpoints = new List<float>();
        public List<Vector2> logs = new List<Vector2>();
        public List<float> logStacks = new List<float>();
        public float finishX;
        public float startX, endX;
        public float minY, maxY;
        public float gold, silver, bronze;
        public int scenerySeed;

        /// <summary>Ground height at x, or NaN over a gap.</summary>
        public float HeightAt(float x)
        {
            foreach (var s in strips)
            {
                var p = s.points;
                if (p.Count < 2 || x < p[0].x || x > p[p.Count - 1].x) continue;
                int lo = 0, hi = p.Count - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    if (p[mid].x <= x) lo = mid; else hi = mid;
                }
                float t = Mathf.InverseLerp(p[lo].x, p[hi].x, x);
                return Mathf.Lerp(p[lo].y, p[hi].y, t);
            }
            return float.NaN;
        }

        public void ComputeBounds()
        {
            minY = float.MaxValue; maxY = float.MinValue;
            startX = float.MaxValue; endX = float.MinValue;
            foreach (var s in strips)
                foreach (var p in s.points)
                {
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    startX = Mathf.Min(startX, p.x); endX = Mathf.Max(endX, p.x);
                }
        }
    }
}
