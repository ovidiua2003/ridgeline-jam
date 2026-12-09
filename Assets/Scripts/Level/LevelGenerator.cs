using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Builds a level from a seed by chaining pieces: rolling hills, bump runs, climbs, descents,
    /// mud climbs, log piles, tabletops and gap jumps. The same seed + difficulty always gives the
    /// same level. Gap widths are worked out from the truck's expected launch speed so every jump
    /// is clearable.
    ///
    /// Changing anything here changes existing codes' levels: bump <see cref="Version"/> when you do,
    /// so old best times and ghosts don't get mixed with the new layout.
    /// </summary>
    public static class LevelGenerator
    {
        public const int Version = 1;

        const float Step = 0.5f;               // ground point spacing (m)
        const float BaseGravity = 9.81f * 1.6f;  // matches the truck's gravity scale (themes can scale it)

        class Params
        {
            public float length, maxSlope, bumpH, hillA, maxGap, vLaunch, vLaunchDescent, heightScale;
            public int checkpoints;
            public float wHills, wBumps, wClimb, wDescent, wJump, wLogs, wMud, wTable;
        }

        static Params For(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy:
                    return new Params
                    {
                        length = 320, maxSlope = 0.35f, bumpH = 0.45f, hillA = 1.8f, maxGap = 7f,
                        vLaunch = 12.5f, vLaunchDescent = 14.5f, heightScale = 0.7f, checkpoints = 3,
                        wHills = 3, wBumps = 2, wClimb = 2, wDescent = 2, wJump = 1.6f, wLogs = 1.2f, wMud = 1f, wTable = 1f,
                    };
                case Difficulty.Hard:
                    return new Params
                    {
                        length = 540, maxSlope = 0.58f, bumpH = 0.85f, hillA = 3.4f, maxGap = 18f,
                        vLaunch = 14.5f, vLaunchDescent = 18.5f, heightScale = 1.3f, checkpoints = 4,
                        wHills = 2, wBumps = 2.2f, wClimb = 2, wDescent = 2, wJump = 3.6f, wLogs = 1.6f, wMud = 1.8f, wTable = 1.8f,
                    };
                default:
                    return new Params
                    {
                        length = 430, maxSlope = 0.48f, bumpH = 0.65f, hillA = 2.6f, maxGap = 12.5f,
                        vLaunch = 13.5f, vLaunchDescent = 16.5f, heightScale = 1f, checkpoints = 3,
                        wHills = 2.5f, wBumps = 2, wClimb = 2, wDescent = 2, wJump = 2.6f, wLogs = 1.4f, wMud = 1.4f, wTable = 1.4f,
                    };
            }
        }

        class Ctx
        {
            public System.Random rnd;
            public Params p;
            public LevelData data;
            public StripData strip;
            public float x, y, par;
            public float gravity = BaseGravity;
            public float gapScale = 1f;
            public string last = "";

            public float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            public bool Chance(float c) => rnd.NextDouble() < c;

            /// <summary>Adds ground of the given length; f(t) is the height change at fraction t (f(0) must be 0).</summary>
            public void Line(float len, Func<float, float> f, float speed)
            {
                float x0 = x, y0 = y;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / Step));
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n;
                    strip.points.Add(new Vector2(x0 + len * t, y0 + f(t)));
                }
                x = x0 + len;
                y = y0 + f(1f);
                par += len / speed;
            }

            public void Flat(float len, float speed = 13f) => Line(len, t => 0f, speed);

            public void SetSurface(Surface s)
            {
                if (strip.surface == s) return;
                var shared = strip.points[strip.points.Count - 1];
                strip = new StripData { surface = s };
                strip.points.Add(shared);
                data.strips.Add(strip);
            }

            public void Gap(float width, float newY)
            {
                x += width;
                y = newY;
                strip = new StripData { surface = Surface.Ground };
                strip.points.Add(new Vector2(x, y));
                data.strips.Add(strip);
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        public static LevelData Generate(LevelId id)
        {
            var p = For(id.difficulty);
            // Forest keeps the original formula, so pre-theme codes build exactly the same levels.
            int seed = unchecked((int)id.seed * 7919 + (int)id.difficulty * 104729 + Version * 15485863
                                 + (id.theme == ThemeId.Forest ? 0 : (int)id.theme * 7368787));
            var c = new Ctx
            {
                rnd = new System.Random(seed),
                p = p,
                data = new LevelData { title = id.Title, scenerySeed = seed },
            };
            float g = ThemeInfo.Gravity(id.theme);
            c.gravity = BaseGravity * g;
            c.gapScale = g < 1f ? 1.6f : 1f; // low gravity: wider gaps (still sized to the launch speed)
            c.strip = new StripData { surface = Surface.Ground };
            c.data.strips.Add(c.strip);

            // Start: flat run-up from behind the start line
            c.x = -20f; c.y = 0f;
            c.strip.points.Add(new Vector2(c.x, c.y));
            c.Flat(45f, 10f);

            float length = p.length * c.R(0.92f, 1.08f);
            float cpSpacing = length / (p.checkpoints + 1);
            float nextCp = cpSpacing;
            bool setPieceDone = id.difficulty == Difficulty.Easy;

            int guard = 0;
            while ((c.x < length || c.data.checkpoints.Count < p.checkpoints) && guard++ < 200)
            {
                if (c.data.checkpoints.Count < p.checkpoints && c.x >= nextCp)
                {
                    CheckpointPad(c);
                    nextCp += cpSpacing;
                    continue;
                }
                if (!setPieceDone && c.x > length * 0.62f)
                {
                    SetPiece(c);
                    setPieceDone = true;
                    continue;
                }
                RunPiece(c, Pick(c));
            }

            // Finish straight
            c.Flat(14f, 14f);
            c.data.finishX = c.x;
            c.Flat(45f, 14f);

            var d = c.data;
            d.ComputeBounds();
            float gold = Mathf.Round(c.par * 1.02f);
            d.gold = gold;
            d.silver = Mathf.Round(gold * 1.15f);
            d.bronze = Mathf.Round(gold * 1.35f);
            return d;
        }

        // ---------------------------------------------------------------- picking

        static string Pick(Ctx c)
        {
            var p = c.p;
            // Keep the course inside a comfortable height band.
            if (c.y > 16f * p.heightScale + 4f) return c.Chance(0.5f) ? "descent" : "jumpDescent";
            if (c.y < -4f) return "climb";

            var options = new List<(string name, float w)>
            {
                ("hills", p.wHills), ("bumps", p.wBumps), ("climb", p.wClimb), ("descent", p.wDescent),
                ("jump", p.wJump), ("logs", p.wLogs), ("mud", p.wMud), ("table", p.wTable),
            };
            float total = 0f;
            foreach (var o in options) if (o.name != c.last) total += o.w;
            float r = c.R(0f, total);
            foreach (var o in options)
            {
                if (o.name == c.last) continue;
                r -= o.w;
                if (r <= 0f) return o.name;
            }
            return "hills";
        }

        static void RunPiece(Ctx c, string name)
        {
            c.last = name == "jumpDescent" ? "jump" : name;
            switch (name)
            {
                case "hills": Hills(c); break;
                case "bumps": Bumps(c); break;
                case "climb": Climb(c, c.R(3f, 8f) * c.p.heightScale, Surface.Ground); break;
                case "descent": Descent(c, c.R(3f, 8f) * c.p.heightScale); break;
                case "jump": Jump(c, false, c.Chance(0.35f)); break;
                case "jumpDescent": Jump(c, false, true); break;
                case "logs": Logs(c); break;
                case "mud": MudClimb(c); break;
                case "table": Tabletop(c); break;
            }
        }

        // ---------------------------------------------------------------- pieces

        static void CheckpointPad(Ctx c)
        {
            c.data.checkpoints.Add(c.x + 3f);
            c.Flat(14f, 12f);
            c.last = "pad";
        }

        static void Hills(Ctx c)
        {
            int n = c.rnd.Next(2, 4);
            float period = c.R(18f, 30f);
            float a = c.R(0.5f, 1f) * c.p.hillA;
            a = Mathf.Min(a, c.p.maxSlope * period / Mathf.PI); // max slope of the cosine hump
            c.Line(n * period, t => a * (1f - Mathf.Cos(2f * Mathf.PI * n * t)) * 0.5f, 13f);
        }

        static void Bumps(Ctx c)
        {
            int n = c.rnd.Next(5, 10);
            float w = c.R(4.5f, 7f);
            float h = c.R(0.6f, 1f) * c.p.bumpH;
            c.Line(n * w, t => { float s = Mathf.Sin(Mathf.PI * n * t); return h * s * s; }, 9f);
            c.Flat(4f);
        }

        static void Climb(Ctx c, float dh, Surface surface)
        {
            float slope = surface == Surface.Mud ? c.p.maxSlope * 0.7f : c.p.maxSlope;
            float len = 1.5f * dh / slope * c.R(1.05f, 1.5f);
            c.Line(len, t => dh * Smooth(t), surface == Surface.Mud ? 6f : 8.5f);
            c.Flat(6f);
        }

        static void Descent(Ctx c, float dh)
        {
            float len = 1.5f * dh / c.p.maxSlope * c.R(1.05f, 1.5f);
            c.Line(len, t => -dh * Smooth(t), 16f);
            c.Flat(5f);
        }

        static void MudClimb(Ctx c)
        {
            c.SetSurface(Surface.Mud);
            c.Flat(c.R(6f, 12f), 7f);
            float dh = c.R(2f, 5f) * c.p.heightScale;
            float slope = c.p.maxSlope * 0.7f;
            float len = 1.5f * dh / slope * c.R(1.05f, 1.4f);
            c.Line(len, t => dh * Smooth(t), 6f);
            c.Flat(3f, 7f);
            c.SetSurface(Surface.Ground);
            c.Flat(6f);
        }

        static void Logs(Ctx c)
        {
            c.Flat(8f);
            float x0 = c.x + 2f;
            int count = LogsFor(c.p);
            // Bottom row, then one or two stacked on top
            int bottom = Mathf.Max(2, count - 1);
            for (int i = 0; i < bottom; i++) c.data.logs.Add(new Vector2(x0 + i * 0.65f, c.y + 0.31f));
            for (int i = 0; i < count - bottom; i++) c.data.logs.Add(new Vector2(x0 + 0.33f + i * 0.65f, c.y + 0.88f));
            c.data.logStacks.Add(x0 + 5f);
            c.Flat(16f, 8f);
        }

        static int LogsFor(Params p) => p.maxGap > 15f ? 5 : p.maxGap > 10f ? 4 : 3;

        static void Tabletop(Ctx c)
        {
            float h = c.R(1.2f, 2.4f) * Mathf.Lerp(0.8f, 1.2f, c.p.heightScale - 0.7f);
            float up = Mathf.Max(4f, 1.5f * h / (c.p.maxSlope * 1.2f));
            c.Flat(6f);
            c.Line(up, t => h * Smooth(t), 9f);
            c.Flat(c.R(8f, 14f), 11f);
            float down = Mathf.Max(3.5f, up * c.R(0.6f, 0.9f));
            c.Line(down, t => -h * Smooth(t), 12f);
            c.Flat(6f);
        }

        /// <summary>Run-up, optional descent for speed, kicker, gap sized to the expected launch speed, downhill landing.</summary>
        static void Jump(Ctx c, bool big, bool withDescent)
        {
            var p = c.p;
            c.Flat(10f, 12f);
            float vLaunch = p.vLaunch;
            if (withDescent)
            {
                float dh = c.R(5f, 9f) * Mathf.Max(0.8f, p.heightScale);
                float len = 1.5f * dh / p.maxSlope * c.R(1.1f, 1.3f);
                c.Line(len, t => -dh * Smooth(t), 15f);
                c.Flat(4f, 16f);
                vLaunch = p.vLaunchDescent;
            }

            // Kicker: y = kh * t^2 over kl metres, lip slope = 2kh/kl
            float kh = c.R(1.4f, 2.4f) * (big ? 1.15f : 1f);
            float kl = c.R(7f, 9f);
            c.Line(kl, t => kh * t * t, 13f);
            float angle = Mathf.Atan(2f * kh / kl);

            // Landing starts a little lower than the lip
            float drop = c.R(0.5f, 2f);
            float vx = vLaunch * Mathf.Cos(angle), vy = vLaunch * Mathf.Sin(angle);
            float tAir = (vy + Mathf.Sqrt(vy * vy + 2f * c.gravity * drop)) / c.gravity;
            float reach = vx * tAir;
            float maxGap = p.maxGap * c.gapScale * (big ? 1f : c.R(0.5f, 0.85f));
            float gap = Mathf.Max(4f, Mathf.Min(maxGap, reach * 0.72f));

            c.Gap(gap, c.y - drop);
            c.par += gap / Mathf.Max(1f, vx);

            // Downhill landing ramp: steep at the start, flat at the end
            float landDrop = c.R(2f, 4f);
            c.Line(c.R(18f, 24f), t => -landDrop * (1f - (1f - t) * (1f - t)), 14f);
            c.Flat(6f);
        }

        /// <summary>Medium/Hard: a big climb to a summit, then a descent into the biggest jump of the level.</summary>
        static void SetPiece(Ctx c)
        {
            float dh = c.R(7f, 11f) * c.p.heightScale;
            Climb(c, dh, Surface.Ground);
            c.Flat(c.R(6f, 10f), 10f);
            Jump(c, true, true);
            c.last = "jump";
        }
    }
}
