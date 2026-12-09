using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ridgeline
{
    /// <summary>
    /// Builds the selected level when the Game scene loads: ground strips with a dirt/mud road,
    /// walls, checkpoints, finish, loose logs and seeded scenery. Runs before everything else so
    /// the race is configured before it starts.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelLoader : MonoBehaviour
    {
        public LevelKit kit;
        public RaceManager race;
        [Tooltip("Height above the ground the truck body spawns at (start and checkpoints).")]
        public float spawnHeight = 1.6f;

        public LevelId Id { get; private set; }
        public LevelData Data { get; private set; }

        void Awake()
        {
            Id = LevelSession.Current;
            Data = Id.isTestTrack ? TestTrackLevel.Build() : LevelGenerator.Generate(Id);
            if (race != null && race.truck != null) spawnHeight = race.truck.transform.position.y;
            Build(Data);
            if (race != null) race.Configure(Id, Data);
        }

        void Build(LevelData d)
        {
            var root = new GameObject("Level").transform;
            float bottom = d.minY - 25f;

            foreach (var s in d.strips) Ground(root, s, bottom);

            Wall(root, d.startX - 0.5f, d);
            Wall(root, d.endX + 0.5f, d);

            for (int i = 0; i < d.checkpoints.Count; i++)
            {
                float x = d.checkpoints[i];
                var go = Instantiate(kit.checkpointPrefab, new Vector3(x, d.HeightAt(x), 0f), Quaternion.identity, root);
                go.name = $"Checkpoint {i + 1}";
                var cp = go.GetComponent<Checkpoint>();
                cp.order = i + 1;
                cp.spawnOffset = new Vector2(0f, spawnHeight);
            }

            Instantiate(kit.finishPrefab, new Vector3(d.finishX, d.HeightAt(d.finishX), 0f), Quaternion.identity, root).name = "Finish";

            var logs = new GameObject("Logs").transform;
            logs.SetParent(root, false);
            foreach (var p in d.logs) Instantiate(kit.logPrefab, p, Quaternion.identity, logs);

            BuildScenery(root, d);
        }

        // ---------------------------------------------------------------- ground

        void Ground(Transform parent, StripData s, float bottom)
        {
            bool mud = s.surface == Surface.Mud;
            float depth = kit.groundBackZ - kit.groundFrontZ;

            var g = MakeStrip(mud ? "Mud" : "Ground", parent, s.points, kit.grassTop, kit.cliff, true, depth, bottom);
            g.surfaceMaterial = mud ? kit.mudPhysics : kit.groundPhysics;
            g.transform.position = new Vector3(0f, 0f, (kit.groundBackZ + kit.groundFrontZ) * 0.5f);
            g.Rebuild();

            var roadMat = mud ? kit.mudRoad : kit.road;
            var road = MakeStrip("Road", g.transform, s.points, roadMat, roadMat, false, kit.roadWidth, MinY(s.points) - 2f);
            road.transform.position = new Vector3(0f, 0.03f, 0f);
            road.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static float MinY(List<Vector2> pts)
        {
            float m = float.MaxValue;
            foreach (var p in pts) m = Mathf.Min(m, p.y);
            return m;
        }

        static TrackStrip MakeStrip(string name, Transform parent, List<Vector2> pts, Material top, Material side, bool drivable, float depth, float bottom)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ts = go.AddComponent<TrackStrip>();
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { top, side };
            ts.points = new List<Vector2>(pts);
            ts.depth = depth;
            ts.bottomY = bottom;
            ts.drivable = drivable;
            ts.Rebuild();
            return ts;
        }

        static void Wall(Transform parent, float x, LevelData d)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, (d.minY + d.maxY) * 0.5f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(1f, d.maxY - d.minY + 80f);
        }

        // ---------------------------------------------------------------- scenery

        void BuildScenery(Transform parent, LevelData d)
        {
            if (kit.trees == null || kit.trees.Length == 0) return;
            var root = new GameObject("Scenery").transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(d.scenerySeed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            GameObject Pick(GameObject[] arr) => arr != null && arr.Length > 0 ? arr[rnd.Next(arr.Length)] : null;
            bool Solid(float x) => x > d.startX + 1f && x < d.endX - 1f &&
                                   !float.IsNaN(d.HeightAt(x - 1.5f)) && !float.IsNaN(d.HeightAt(x + 1.5f));
            void Put(GameObject[] set, float x, float z, float h, float sink)
            {
                var p = Pick(set);
                if (p != null) Place(p, root, new Vector3(x, d.HeightAt(x) - sink, z), h, R(0f, 360f));
            }

            float back = kit.groundBackZ;
            for (float x = d.startX + 2f; x < d.endX - 2f; x += R(1.2f, 3f))
            {
                if (!Solid(x)) continue;
                float z = R(5.5f, back - 1.5f);
                double p = rnd.NextDouble();
                if (p < 0.62) Put(kit.trees, x, z, R(6f, 12f) * (z > 15f ? 1.15f : 1f), 0.25f);
                else if (p < 0.80) Put(kit.rocksBig, x, z, R(1.2f, 2.8f), 0.3f);
                else if (p < 0.88) Put(kit.rocksTall, x, z, R(2f, 4.5f), 0.3f);
                else Put(kit.bushes, x, z, R(0.8f, 1.6f), 0.1f);
            }
            for (float x = d.startX + 2f; x < d.endX - 2f; x += R(1.5f, 4f))
                if (Solid(x)) Put(kit.smallProps, x, R(3.4f, 5.2f), R(0.3f, 0.9f), 0.1f);
            for (float x = d.startX + 2f; x < d.endX - 2f; x += R(2f, 5f))
                if (Solid(x)) Put(kit.lowProps, x, R(kit.groundFrontZ + 0.15f, kit.groundFrontZ + 0.7f), R(0.2f, 0.45f), 0.05f);

            if (kit.logStack != null)
                foreach (float x in d.logStacks)
                    if (Solid(x)) Place(kit.logStack, root, new Vector3(x, d.HeightAt(x), 4.3f), 1.3f, 12f);
        }

        static Bounds PropBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Places a model with its base at pos.y, scaled to the given height.</summary>
        static void Place(GameObject prefab, Transform parent, Vector3 pos, float height, float yaw)
        {
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            var b = PropBounds(go);
            if (b.size.y > 0.001f) go.transform.localScale *= height / b.size.y;
            b = PropBounds(go);
            go.transform.position += Vector3.up * (pos.y - b.min.y);
        }
    }
}
