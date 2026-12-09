using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>A recorded run: truck body + wheel poses sampled at a fixed rate, plus checkpoint split times.</summary>
    public class GhostData
    {
        const int Version = 1;

        public float finalTime;
        public float sampleInterval;
        public int wheelCount;
        public List<float> splits = new List<float>();   // race time at checkpoint N is splits[N-1] (-1 = not reached)
        public List<float> frames = new List<float>();   // per frame: body x, y, rotZ, then x, y, rotZ per wheel

        public int Stride => 3 + wheelCount * 3;
        public int FrameCount => Stride > 0 ? frames.Count / Stride : 0;
        public float Duration => Mathf.Max(0, FrameCount - 1) * sampleInterval;

        public float SplitFor(int order) =>
            order >= 1 && order <= splits.Count ? splits[order - 1] : -1f;

        public static string PathFor(string key) =>
            Path.Combine(Application.persistentDataPath, $"ghost_{key}.bin");

        public void Save(string path)
        {
            using var w = new BinaryWriter(File.Create(path));
            w.Write(Version);
            w.Write(finalTime);
            w.Write(sampleInterval);
            w.Write(wheelCount);
            w.Write(splits.Count);
            foreach (var s in splits) w.Write(s);
            w.Write(frames.Count);
            foreach (var f in frames) w.Write(f);
        }

        public static GhostData Load(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var r = new BinaryReader(File.OpenRead(path));
                if (r.ReadInt32() != Version) return null;
                var d = new GhostData
                {
                    finalTime = r.ReadSingle(),
                    sampleInterval = r.ReadSingle(),
                    wheelCount = r.ReadInt32(),
                };
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++) d.splits.Add(r.ReadSingle());
                int m = r.ReadInt32();
                d.frames.Capacity = m;
                for (int i = 0; i < m; i++) d.frames.Add(r.ReadSingle());
                return d.FrameCount > 1 ? d : null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Ridgeline] Could not read ghost file: " + e.Message);
                return null;
            }
        }
    }

    /// <summary>Records the player's truck during a run.</summary>
    public class GhostRecorder
    {
        readonly TruckController truck;
        readonly float interval;
        GhostData data;
        float nextSample;

        public GhostRecorder(TruckController truck, float interval)
        {
            this.truck = truck;
            this.interval = interval;
        }

        public void Begin()
        {
            data = new GhostData { sampleInterval = interval, wheelCount = truck.wheels.Length };
            nextSample = 0f;
        }

        public void Sample(float raceTime)
        {
            if (data == null) return;
            while (raceTime >= nextSample)
            {
                Write();
                nextSample += interval;
            }
        }

        public void Split(int order, float raceTime)
        {
            if (data == null || order < 1) return;
            while (data.splits.Count < order) data.splits.Add(-1f);
            data.splits[order - 1] = raceTime;
        }

        public GhostData Finish(float finalTime)
        {
            if (data == null) return null;
            Write();
            data.finalTime = finalTime;
            return data;
        }

        void Write()
        {
            WritePose(truck.transform);
            foreach (var w in truck.wheels) WritePose(w.transform);
        }

        void WritePose(Transform t)
        {
            data.frames.Add(t.position.x);
            data.frames.Add(t.position.y);
            data.frames.Add(t.eulerAngles.z);
        }
    }
}
