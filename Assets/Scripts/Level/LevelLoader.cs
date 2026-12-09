using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ridgeline
{
    /// <summary>
    /// Builds the selected level when the Game scene loads: applies the theme (light, sky, fog,
    /// gravity, background colours), then builds ground strips with a road, walls, checkpoints,
    /// finish, loose obstacles and seeded scenery. Runs before everything else so the race is
    /// configured before it starts.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelLoader : MonoBehaviour
    {
        public LevelKit kit;
        public RaceManager race;
        [Tooltip("Height above the ground the truck body spawns at (start and checkpoints).")]
        public float spawnHeight = 1.6f;

        [Header("Scene objects the theme restyles")]
        public Light sun;
        public MeshRenderer hills;
        public MeshRenderer mountains;
        public Volume globalVolume;

        public LevelId Id { get; private set; }
        public LevelData Data { get; private set; }
        public LevelTheme Theme { get; private set; }
        /// <summary>True once the level has been built (the loading screen waits for this).</summary>
        public static bool Ready { get; private set; }

        // Ground renderers and their plain materials, so the graphics setting can swap textures live.
        readonly List<(MeshRenderer renderer, Material[] flat)> groundRenderers = new List<(MeshRenderer, Material[])>();

        void OnEnable() => GraphicsQuality.Changed += ApplyGraphics;
        void OnDisable() => GraphicsQuality.Changed -= ApplyGraphics;

        void ApplyGraphics()
        {
            foreach (var (r, flat) in groundRenderers)
            {
                if (r == null) continue;
                var mats = new Material[flat.Length];
                for (int i = 0; i < flat.Length; i++) mats[i] = GraphicsQuality.Textures ? kit.Hd(flat[i]) : flat[i];
                r.sharedMaterials = mats;
            }
        }

        void Awake()
        {
            Ready = false;
            Id = LevelSession.Current;
            Theme = FindTheme(Id.isTestTrack ? ThemeId.Forest : Id.theme);
            Data = Id.isTestTrack ? TestTrackLevel.Build() : LevelGenerator.Generate(Id);
            if (race != null && race.truck != null) spawnHeight = race.truck.transform.position.y;

            ApplyTheme(Theme);
            Build(Data);
            if (race != null) race.Configure(Id, Data);
            Ready = true;
        }

        LevelTheme FindTheme(ThemeId id)
        {
            if (kit.themes != null)
            {
                foreach (var t in kit.themes) if (t != null && t.id == id) return t;
                foreach (var t in kit.themes) if (t != null && t.id == ThemeId.Forest) return t;
            }
            Debug.LogWarning("[Ridgeline] No theme assets in the Level Kit. Rebuild with Ridgeline > Build Game.");
            return null;
        }

        // ---------------------------------------------------------------- theme

        void ApplyTheme(LevelTheme t)
        {
            float g = t != null ? t.gravityScale : 1f;
            Physics2D.gravity = new Vector2(0f, -9.81f * g);
            if (t == null) return;

            if (sun != null)
            {
                sun.color = t.sunColor;
                sun.intensity = t.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(t.sunEuler);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.ambientSky;
            RenderSettings.ambientEquatorColor = t.ambientEquator;
            RenderSettings.ambientGroundColor = t.ambientGround;
            RenderSettings.fog = t.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.fogColor;
            RenderSettings.fogStartDistance = t.fogStart;
            RenderSettings.fogEndDistance = t.fogEnd;
            if (t.skybox != null) RenderSettings.skybox = t.skybox;
            DynamicGI.UpdateEnvironment();

            if (hills != null && t.hills != null) hills.sharedMaterials = new[] { t.hills, t.hillsSide != null ? t.hillsSide : t.hills };
            if (mountains != null && t.mountains != null) mountains.sharedMaterials = new[] { t.mountains, t.mountains };
            if (globalVolume != null && t.postProfile != null) globalVolume.sharedProfile = t.postProfile;

            if (race != null && race.truck != null)
            {
                var lights = race.truck.transform.Find("Headlights");
                if (lights != null) lights.gameObject.SetActive(t.headlights);
            }

            var fx = race != null && race.truck != null ? race.truck.GetComponent<TruckFx>() : null;
            if (fx != null)
            {
                fx.dustColor = t.dustColor;
                fx.mudColor = t.slipperyDustColor;
            }
        }

        // ---------------------------------------------------------------- level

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

            var obstacles = new GameObject("Obstacles").transform;
            obstacles.SetParent(root, false);
            var obstacle = Theme != null && Theme.obstaclePrefab != null ? Theme.obstaclePrefab : kit.logPrefab;
            foreach (var p in d.logs) Instantiate(obstacle, p, Quaternion.identity, obstacles);

            BuildScenery(root, d);
            ApplyGraphics();
        }

        void Ground(Transform parent, StripData s, float bottom)
        {
            bool slippery = s.surface == Surface.Mud;
            var t = Theme;
            var top = t != null ? t.groundTop : kit.grassTop;
            var cliff = t != null ? t.cliff : kit.cliff;
            var roadMat = t != null ? (slippery ? t.slipperyRoad : t.road) : (slippery ? kit.mudRoad : kit.road);
            var phys = t != null ? (slippery ? t.slipperyPhysics : t.roadPhysics) : (slippery ? kit.mudPhysics : kit.groundPhysics);
            float depth = kit.groundBackZ - kit.groundFrontZ;

            var g = MakeStrip(slippery ? "Slippery" : "Ground", parent, s.points, top, cliff, true, depth, bottom);
            g.surfaceMaterial = phys;
            g.transform.position = new Vector3(0f, 0f, (kit.groundBackZ + kit.groundFrontZ) * 0.5f);
            g.Rebuild();

            var road = MakeStrip("Road", g.transform, s.points, roadMat, roadMat, false, kit.roadWidth, MinY(s.points) - 2f);
            road.transform.position = new Vector3(0f, 0.03f, 0f);
            road.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            groundRenderers.Add((g.GetComponent<MeshRenderer>(), new[] { top, cliff }));
            groundRenderers.Add((road.GetComponent<MeshRenderer>(), new[] { roadMat, roadMat }));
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
            if (Theme == null || Theme.scenery == null) return;
            var root = new GameObject("Scenery").transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(d.scenerySeed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            bool Solid(float x) => x > d.startX + 1f && x < d.endX - 1f &&
                                   !float.IsNaN(d.HeightAt(x - 1.5f)) && !float.IsNaN(d.HeightAt(x + 1.5f));

            foreach (var set in Theme.scenery)
            {
                if (set == null || set.prefabs == null || set.prefabs.Length == 0) continue;
                float minStep = Mathf.Max(0.5f, set.spacing.x);
                float from = set.onGround ? d.startX + 2f : d.startX - 60f;
                float to = set.onGround ? d.endX - 2f : d.endX + 60f;
                for (float x = from + R(0f, minStep); x < to; x += R(minStep, Mathf.Max(minStep, set.spacing.y)))
                {
                    if (rnd.NextDouble() > set.chance) continue;
                    if (set.onGround && !Solid(x)) continue;
                    var prefab = set.prefabs[rnd.Next(set.prefabs.Length)];
                    if (prefab == null) continue;
                    float y = set.onGround ? d.HeightAt(x) - set.sink : set.baseY + d.minY;
                    var go = Place(prefab, root, new Vector3(x, y, R(set.z.x, set.z.y)), R(set.height.x, set.height.y), Yaw(set.yaw, rnd), set.maxWidth);
                    KeepOffRoad(go, set.z.y < 0f);
                    if (set.lightIntensity > 0f)
                    {
                        var b = PropBounds(go);
                        AddLight(go.transform, new Vector3(b.center.x, b.max.y - 0.4f, b.min.z - 0.3f), set.lightColor, set.lightIntensity, set.lightRange);
                    }
                    if (set.neonSigns && Theme.neonMaterials != null && Theme.neonMaterials.Length > 0) AddNeon(go, rnd);
                }
            }

            if (kit.logStack != null && Theme.id <= ThemeId.Snow) // log stacks only make sense in nature themes
                foreach (float x in d.logStacks)
                    if (Solid(x)) Place(kit.logStack, root, new Vector3(x, d.HeightAt(x), 4.3f), 1.3f, 12f);
        }

        static float Yaw(YawMode mode, System.Random rnd)
        {
            switch (mode)
            {
                case YawMode.Quarter: return rnd.Next(4) * 90f;
                case YawMode.AlongRoad: return rnd.Next(2) == 0 ? 90f : 270f;
                case YawMode.FacingCamera: return 180f;
                default: return (float)rnd.NextDouble() * 360f;
            }
        }

        /// <summary>Neon City: glowing strips and signs on the camera-facing side of a building.</summary>
        void AddNeon(GameObject building, System.Random rnd)
        {
            var b = PropBounds(building);
            int n = rnd.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(sign.GetComponent<Collider>());
                sign.name = "Neon";
                sign.transform.SetParent(building.transform, true);
                bool vertical = rnd.NextDouble() < 0.35;
                float w = vertical ? 0.35f : Mathf.Lerp(1f, Mathf.Max(1.2f, b.size.x * 0.7f), (float)rnd.NextDouble());
                float h = vertical ? Mathf.Lerp(1.5f, Mathf.Max(2f, b.size.y * 0.5f), (float)rnd.NextDouble()) : Mathf.Lerp(0.25f, 0.7f, (float)rnd.NextDouble());
                float x = Mathf.Lerp(b.min.x + w * 0.5f, b.max.x - w * 0.5f, (float)rnd.NextDouble());
                float y = Mathf.Lerp(b.min.y + b.size.y * 0.35f, b.max.y - h * 0.5f, (float)rnd.NextDouble());
                sign.transform.position = new Vector3(x, y, b.min.z - 0.06f);
                sign.transform.rotation = Quaternion.identity;
                var parentScale = building.transform.lossyScale;
                sign.transform.localScale = new Vector3(w / parentScale.x, h / parentScale.y, 0.08f / parentScale.z);
                var r = sign.GetComponent<MeshRenderer>();
                var mat = Theme.neonMaterials[rnd.Next(Theme.neonMaterials.Length)];
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;

                if (rnd.NextDouble() < Theme.neonLightChance)
                {
                    Color c = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                    float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (m > 0f) c /= m;
                    c.a = 1f;
                    AddLight(building.transform, new Vector3(x, y, b.min.z - 1.2f), c, Theme.neonLightIntensity, Theme.neonLightRange);
                }
            }
        }

        static void AddLight(Transform parent, Vector3 worldPos, Color color, float intensity, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        static Bounds PropBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // The truck drives at z = 0 and the ghost at about z = 1.8; scenery must stay outside this band.
        const float ClearFront = -2.05f, ClearBack = 2.9f;

        /// <summary>Pushes a prop out of the driving lanes if its footprint reaches into them.</summary>
        static void KeepOffRoad(GameObject go, bool cameraSide)
        {
            var b = PropBounds(go);
            if (cameraSide)
            {
                if (b.max.z > ClearFront) go.transform.position += Vector3.back * (b.max.z - ClearFront);
            }
            else if (b.min.z < ClearBack) go.transform.position += Vector3.forward * (ClearBack - b.min.z);
        }

        /// <summary>Places a model with its base at pos.y, scaled to the given height but never wider than maxWidth.</summary>
        static GameObject Place(GameObject prefab, Transform parent, Vector3 pos, float height, float yaw, float maxWidth = 30f)
        {
            var go = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            var b = PropBounds(go);
            if (b.size.y > 0.001f) go.transform.localScale *= height / b.size.y;
            b = PropBounds(go);
            float width = Mathf.Max(b.size.x, b.size.z);
            if (width > maxWidth) go.transform.localScale *= maxWidth / width;
            b = PropBounds(go);
            go.transform.position += Vector3.up * (pos.y - b.min.y);
            return go;
        }
    }
}
