using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ridgeline.EditorTools
{
    /// <summary>
    /// Menu: Ridgeline > Build Test Track.
    /// Generates Assets/Scenes/TestTrack.unity: lighting, post-processing, the truck with cargo,
    /// a gray-box level (hills, small gap jump, bumps, logs, mud climb, summit, ravine jump, finish),
    /// checkpoints, HUD and race logic. Safe to re-run; it rebuilds the scene from scratch.
    /// </summary>
    public static class RidgelineSceneBuilder
    {
        const string BootScenePath = "Assets/Scenes/Boot.unity";
        const string LogoPath = "Assets/Resources/RidgelineSplash.jpg";
        const string GameScenePath = "Assets/Scenes/Game.unity";
        const string MenuScenePath = "Assets/Scenes/Menu.unity";
        const string OldTestTrackPath = "Assets/Scenes/TestTrack.unity";
        const string KitPath = "Assets/Level/LevelKit.asset";
        const string PrefabDir = "Assets/Prefabs";
        const string MatDir = "Assets/Materials";
        const string PhysDir = "Assets/Physics";
        const float Gravity = 1.6f;

        // Built-once assets shared by both scenes
        static Material mGround, mGrass, mCliff, mMud, mHills, mHillsSide, mMountains, mPaint, mGlass, mTrim, mTire, mRim,
            mLight, mCrate, mStrap, mLog, mPole, mFlag, mFinish, mParticle;
        static PhysicsMaterial2D pGround, pMud, pTire, pBody, pCrate, pWood;

        [MenuItem("Ridgeline/Build Game (Menu + Game scenes)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Ridgeline", "Exit Play mode first.", "OK");
                return;
            }
            if ((File.Exists(GameScenePath) || File.Exists(MenuScenePath)) &&
                !EditorUtility.DisplayDialog("Ridgeline", "Rebuild the Menu and Game scenes? Manual changes to them will be replaced.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            foreach (var f in new[] { "Materials", "Physics", "Scenes", "Prefabs", "Level" }) EnsureFolder("Assets", f);
            CreateSharedAssets();
            sAo = ConfigureAmbientOcclusion();
            var kit = BuildKit();
            EnsureLogoSprite();
            BuildGameScene(kit);
            FillWarmup(kit);
            BuildMenuScene();
            BuildBootScene(kit);

            if (File.Exists(OldTestTrackPath)) AssetDatabase.DeleteAsset(OldTestTrackPath); // replaced by the Game scene
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(GameScenePath, true),
            };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(BootScenePath);
            Debug.Log("[Ridgeline] Built Boot, Menu and Game scenes. Press Play in Boot for the full start-up (splash, loading), in Menu for the title screen, or in Game to jump straight into the Test Track.");
        }

        static void CreateSharedAssets()
        {
            mGround = Mat("Ground_Top", new Color(0.55f, 0.45f, 0.32f));   // dirt road
            mGrass = Mat("Grass_Top", new Color(0.34f, 0.46f, 0.23f));
            mCliff = Mat("Ground_Cliff", new Color(0.38f, 0.31f, 0.25f));
            mMud = Mat("Mud_Top", new Color(0.26f, 0.19f, 0.13f), 0.65f);
            mHills = Mat("BG_Hills", new Color(0.36f, 0.42f, 0.30f));
            mHillsSide = Mat("BG_HillsSide", new Color(0.30f, 0.34f, 0.27f));
            mMountains = Mat("BG_Mountains", new Color(0.46f, 0.50f, 0.58f));
            mPaint = Mat("Truck_Paint", new Color(0.62f, 0.12f, 0.10f), 0.6f, 0.25f);
            mGlass = Mat("Truck_Glass", new Color(0.10f, 0.13f, 0.16f), 0.9f);
            mTrim = Mat("Truck_Trim", new Color(0.12f, 0.12f, 0.12f), 0.3f);
            mTire = Mat("Tire", new Color(0.07f, 0.07f, 0.07f), 0.1f);
            mRim = Mat("Rim", new Color(0.75f, 0.75f, 0.75f), 0.7f, 0.8f);
            mLight = Mat("Headlight", new Color(1f, 0.95f, 0.8f), 0.9f);
            mCrate = Mat("Crate_Wood", new Color(0.95f, 0.62f, 0.18f), 0.25f);   // bright so cargo reads at a glance
            mStrap = Mat("Crate_Strap", new Color(0.15f, 0.25f, 0.55f), 0.3f);
            mLog = Mat("Log", new Color(0.40f, 0.28f, 0.18f), 0.15f);
            mPole = PatternMat("Pole_Stripes", 64, 128, (x, y) => (y / 64) % 2 == 0 ? new Color32(205, 32, 30, 255) : new Color32(238, 238, 238, 255),
                new Vector2(1f, 5f), 0.45f);
            mFlag = Mat("Flag_Checkpoint", new Color(1f, 0.78f, 0.1f), 0.3f);
            mFinish = PatternMat("Finish_Checker", 128, 128, (x, y) => ((x / 64) + (y / 64)) % 2 == 0 ? new Color32(240, 240, 240, 255) : new Color32(22, 22, 24, 255),
                new Vector2(8f, 1f), 0.3f);

            pGround = Phys("Ground", 1.0f, 0f);
            pMud = Phys("Mud", 0.35f, 0f);
            pTire = Phys("Tire", 1.3f, 0.05f);
            pBody = Phys("Body", 0.4f, 0.05f);
            pCrate = Phys("Crate", 1.0f, 0f);
            pWood = Phys("Wood", 0.6f, 0.05f);

            sLogHits = Clips("wood_log_hit_", 3);
            sWoodKnocks = Clips("wood_knock_", 4);
            mParticle = ParticleMat("Particle_Soft");
        }

        // ================= Level kit & prefabs =================

        static LevelKit BuildKit()
        {
            var kit = AssetDatabase.LoadAssetAtPath<LevelKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<LevelKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }
            kit.grassTop = mGrass;
            kit.road = mGround;
            kit.mudRoad = mMud;
            kit.cliff = mCliff;
            kit.groundPhysics = pGround;
            kit.mudPhysics = pMud;

            var log = Log(null, Vector2.zero, mLog, pWood);
            kit.logPrefab = SavePrefab(log, "Log");
            kit.checkpointPrefab = SavePrefab(CheckpointObject(mPole, mFlag), "Checkpoint");
            kit.finishPrefab = SavePrefab(FinishObject(mPole, mFinish), "Finish");

            kit.trees = NatureProps("tree_pineTallA", "tree_pineTallB", "tree_pineTallC", "tree_pineTallD", "tree_pineDefaultA",
                "tree_pineDefaultB", "tree_pineRoundA", "tree_pineRoundB", "tree_pineRoundC", "tree_detailed", "tree_oak", "tree_default", "tree_fat");
            kit.rocksBig = NatureProps("rock_largeA", "rock_largeB", "rock_largeC", "rock_largeD", "rock_largeE", "rock_largeF");
            kit.rocksTall = NatureProps("rock_tallA", "rock_tallB", "rock_tallC", "rock_tallD", "rock_tallE");
            kit.bushes = NatureProps("plant_bush", "plant_bushLarge", "plant_bushDetailed");
            kit.smallProps = NatureProps("rock_smallA", "rock_smallB", "rock_smallC", "rock_smallD", "rock_smallE", "rock_smallF",
                "stump_round", "stump_old", "plant_bush", "grass_large");
            kit.lowProps = NatureProps("grass", "grass_large", "rock_smallA", "rock_smallC", "rock_smallE");
            kit.logStack = NatureProp("log_stack");
            kit.themes = BuildThemes(kit.logPrefab);
            BuildHdMaterials(kit);
            if (kit.trees.Length == 0) Debug.LogWarning("[Ridgeline] No nature models found in " + NatureDir + "; levels will have no scenery.");

            EditorUtility.SetDirty(kit);
            return kit;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ================= Boot, logo & warm-up =================

        static void EnsureLogoSprite()
        {
            if (!(AssetImporter.GetAtPath(LogoPath) is TextureImporter ti))
            {
                Debug.LogWarning("[Ridgeline] Logo not found at " + LogoPath);
                return;
            }
            if (ti.textureType == TextureImporterType.Sprite && !ti.mipmapEnabled) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = false;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        /// <summary>Things the boot warm-up should render besides the level kit: the truck, its paint, effects, UI-ish props.</summary>
        static void FillWarmup(LevelKit kit)
        {
            kit.warmupObjects = Ms("Vehicles/truck");
            var mats = new List<Material> { mParticle, GhostMat(), mCrate, mStrap, mPole, mFlag, mFinish };
            foreach (var guid in AssetDatabase.FindAssets("t:Material Truck_", new[] { MatDir + "/HD" }))
                mats.Add(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)));
            kit.warmupMaterials = mats.Where(m => m != null).ToArray();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
        }

        static void BuildBootScene(LevelKit kit)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGO.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.15f, 0.18f);
            camGO.AddComponent<AudioListener>();

            var canvasGO = new GameObject("Boot Canvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var boot = canvasGO.AddComponent<BootScreen>();
            boot.kit = kit;
            EditorSceneManager.SaveScene(scene, BootScenePath);
        }

        // ================= Scenes =================

        static Light envSun;
        static MeshRenderer envHills, envMountains;
        static Volume envVolume;

        static void BuildEnvironment(float backdropLength)
        {
            var sunGO = new GameObject("Sun (golden hour)");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.85f, 0.68f);
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
            RenderSettings.sun = sun;
            envSun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.70f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.52f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.19f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.86f, 0.76f, 0.62f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 220f;

            var volGO = new GameObject("Global Volume");
            var vol = volGO.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            envVolume = vol;

            var bg = new GameObject("Background").transform;
            var hills = Strip("Hills", bg, Sample(-120f, backdropLength, 2f, x => 7f + 5f * Mathf.Sin(x / 23f) + 2.5f * Mathf.Sin(x / 7.3f + 1f)),
                mHills, mHillsSide, null, false, 6f, -60f);
            hills.transform.position = new Vector3(0f, -4f, 32f);
            var mountains = Strip("Mountains", bg, Sample(-300f, backdropLength + 300f, 3f, x => 28f + 16f * Mathf.Sin(x / 41f) + 6f * Mathf.Sin(x / 13f + 2f)),
                mMountains, mMountains, null, false, 4f, -80f);
            mountains.transform.position = new Vector3(0f, -8f, 130f);
            envHills = hills.GetComponent<MeshRenderer>();
            envMountains = mountains.GetComponent<MeshRenderer>();
        }

        static Camera MakeCamera()
        {
            var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 450f;
            camGO.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static void MakeEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        static void BuildGameScene(LevelKit kit)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Audio").AddComponent<SfxPlayer>();
            BuildEnvironment(1000f);

            // ---------- Truck ----------
            var truck = BuildTruck(new Vector2(0f, 1.6f), out var spec, mPaint, mGlass, mTrim, mTire, mRim, mLight, pTire, pBody);
            var crates = BuildCargo(truck.transform, spec, mCrate, mStrap, pCrate);
            AddTruckAudioAndFx(truck, mParticle);
            AddHeadlights(truck.transform, spec);

            // ---------- Camera ----------
            var cam = MakeCamera();
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.target = truck;
            AddGraphicsApplier(cam, truck, true);
            var camRot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            var camFocus = (Vector3)(truck.transform.position) + (Vector3)rig.framingOffset;
            cam.transform.SetPositionAndRotation(camFocus - camRot * Vector3.forward * rig.baseDistance, camRot);

            // ---------- HUD, menus & race ----------
            var hud = BuildHud();
            MakeEventSystem();
            var raceGO = new GameObject("Race");
            var race = raceGO.AddComponent<RaceManager>();
            race.truck = truck;
            race.cameraRig = rig;
            race.hud = hud;
            race.crates = crates;
            race.cargoArea = spec.cargoArea;
            race.cargoRiskHeight = spec.bedFloorY + spec.crateSize * 0.5f + 0.5f;
            race.checkpointClip = Clip("chime_checkpoint");
            race.cleanLandingClip = Clip("chime_clean");
            race.flipClip = Clip("chime_flip");
            race.cargoLostClip = Clip("crate_smash");
            race.finishClip = Clip("finish_jingle");

            var menu = hud.gameObject.AddComponent<GameMenu>();
            menu.race = race;
            race.menu = menu;

            var ghostGO = new GameObject("Ghost");
            var ghost = ghostGO.AddComponent<GhostPlayer>();
            ghost.ghostMaterial = GhostMat();
            ghost.source = truck;
            race.ghost = ghost;

            // ---------- Level (built at runtime from the selected level code) ----------
            var loader = new GameObject("Level Loader").AddComponent<LevelLoader>();
            loader.kit = kit;
            loader.race = race;
            loader.spawnHeight = truck.transform.position.y;
            loader.sun = envSun;
            loader.hills = envHills;
            loader.mountains = envMountains;
            loader.globalVolume = envVolume;

            EditorSceneManager.SaveScene(scene, GameScenePath);
        }

        static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEnvironment(400f);

            // A strip of ground with forest so the title screen isn't empty sky
            var ground = Strip("Ground", null, Sample(-60f, 120f, 1f, x => 1.2f * Mathf.Sin(x / 9f)), mGrass, mCliff, null, false, 29f, -25f);
            ground.transform.position = new Vector3(0f, 0f, 11.5f);
            var trees = NatureProps("tree_pineTallA", "tree_pineTallB", "tree_pineTallC", "tree_pineRoundA", "tree_pineDefaultA");
            var rnd = new System.Random(7);
            if (trees.Length > 0)
                for (float x = -40f; x < 80f; x += 2f + (float)rnd.NextDouble() * 3f)
                {
                    float z = 5f + (float)rnd.NextDouble() * 18f;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(trees[rnd.Next(trees.Length)]);
                    go.transform.SetPositionAndRotation(new Vector3(x, 1.2f * Mathf.Sin(x / 9f) - 0.2f, z), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                    var b = PropBounds(go);
                    if (b.size.y > 0.01f) go.transform.localScale *= (6f + (float)rnd.NextDouble() * 6f) / b.size.y;
                }

            var cam = MakeCamera();
            cam.transform.SetPositionAndRotation(new Vector3(8f, 6f, -14f), Quaternion.Euler(8f, 25f, 0f));
            AddGraphicsApplier(cam, null, false);

            var canvasGO = new GameObject("Menu Canvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGO.AddComponent<GraphicRaycaster>();
            canvasGO.AddComponent<MainMenu>();
            MakeEventSystem();

            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        // ================= Level profile helpers =================

        static List<Vector2> Sample(float x0, float x1, float step, Func<float, float> f)
        {
            var pts = new List<Vector2>();
            for (float x = x0; x < x1 - step * 0.5f; x += step) pts.Add(new Vector2(x, f(x)));
            pts.Add(new Vector2(x1, f(x1)));
            return pts;
        }

        static TrackStrip Strip(string name, Transform parent, List<Vector2> pts, Material top, Material side,
            PhysicsMaterial2D phys, bool drivable = true, float depth = 6f, float bottom = -25f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ts = go.AddComponent<TrackStrip>();
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { top, side };
            ts.points = pts;
            ts.depth = depth;
            ts.bottomY = bottom;
            ts.drivable = drivable;
            ts.surfaceMaterial = phys;
            ts.Rebuild();
            return ts;
        }

        static GameObject Log(Transform parent, Vector2 pos, Material mat, PhysicsMaterial2D phys)
        {
            var go = new GameObject("Log");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.mass = 0.8f;
            rb.gravityScale = Gravity;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var cc = go.AddComponent<CircleCollider2D>();
            cc.radius = 0.3f;
            cc.sharedMaterial = phys;
            if (!LogVisual(go.transform))
                Cyl("Visual", go.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.6f, 1.5f, 0.6f), mat);
            var snd = go.AddComponent<ImpactSound>();
            snd.clips = sLogHits;
            snd.minSpeed = 0.8f;
            snd.fullVolumeSpeed = 7f;
            snd.volume = 0.9f;
            snd.pitchRange = new Vector2(0.85f, 1.1f);
            return go;
        }


        // ================= Ground & scenery =================

        const string NatureDir = "Assets/Art/Nature";
        static GameObject NatureProp(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{NatureDir}/{name}.fbx");

        static GameObject[] NatureProps(params string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names) { var p = NatureProp(n); if (p != null) list.Add(p); }
            return list.ToArray();
        }

        static UnityEngine.Bounds PropBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new UnityEngine.Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Kenney log model as the visual for a physics log (3 m long, 0.6 m thick, centred).</summary>
        static bool LogVisual(Transform log)
        {
            var prefab = NatureProp("log");
            if (prefab == null) return false;
            var v = (GameObject)PrefabUtility.InstantiatePrefab(prefab, log);
            v.name = "Visual";
            v.transform.localPosition = Vector3.zero;
            v.transform.localRotation = Quaternion.identity;
            var b = PropBounds(v);
            if (b.size.x > b.size.z) { v.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); b = PropBounds(v); }
            v.transform.localScale = new Vector3(0.6f / Mathf.Max(0.01f, b.size.x), 0.6f / Mathf.Max(0.01f, b.size.y), 3f / Mathf.Max(0.01f, b.size.z));
            if (Mathf.Abs(v.transform.localEulerAngles.y - 90f) < 1f)
                v.transform.localScale = new Vector3(v.transform.localScale.z, v.transform.localScale.y, v.transform.localScale.x);
            b = PropBounds(v);
            v.transform.position -= b.center - log.position;
            foreach (var c in v.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return true;
        }

        // ================= High-detail (textured) materials =================

        static readonly Dictionary<Material, Material> hdVariants = new Dictionary<Material, Material>();
        static bool forceTextures;

        [MenuItem("Ridgeline/Regenerate Textures and Build")]
        public static void RegenerateTexturesAndBuild()
        {
            forceTextures = true;
            try { Build(); }
            finally { forceTextures = false; }
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s) h = h * 31 + c;
                return Mathf.Abs(h % 100000);
            }
        }

        /// <summary>Textured copy of a flat ground material: generated albedo (smoothness in alpha) + normal map.</summary>
        static Material MakeHd(Material flat, SurfaceKind kind)
        {
            if (flat == null) return null;
            if (hdVariants.TryGetValue(flat, out var existing)) return existing;

            Color c = flat.HasProperty("_BaseColor") ? flat.GetColor("_BaseColor") : Color.grey;
            float sm = flat.HasProperty("_Smoothness") ? flat.GetFloat("_Smoothness") : 0.2f;
            EditorUtility.DisplayProgressBar("Ridgeline", $"Generating {kind} texture for {flat.name}...", hdVariants.Count / 40f);
            var (albedo, normal) = TextureForge.Get(flat.name, kind, c, sm, StableHash(flat.name), forceTextures);

            EnsureFolder(MatDir, "HD");
            string path = $"{MatDir}/HD/{flat.name}_HD.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(flat);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.CopyPropertiesFromMaterial(flat);

            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", albedo);
            m.mainTextureScale = Vector2.one;
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 1f);                 // multiplied by the albedo alpha
            m.SetFloat("_SmoothnessTextureChannel", 1f);   // smoothness from albedo alpha
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(m);
            hdVariants[flat] = m;
            return m;
        }

        static void BuildHdMaterials(LevelKit kit)
        {
            hdVariants.Clear();
            var kinds = new Dictionary<ThemeId, (SurfaceKind top, SurfaceKind road, SurfaceKind slippery, SurfaceKind cliff)>
            {
                { ThemeId.Forest,   (SurfaceKind.Grass,    SurfaceKind.Dirt,         SurfaceKind.Mud,      SurfaceKind.Rock) },
                { ThemeId.Autumn,   (SurfaceKind.Leaves,   SurfaceKind.Dirt,         SurfaceKind.Mud,      SurfaceKind.Rock) },
                { ThemeId.DarkPine, (SurfaceKind.Grass,    SurfaceKind.Dirt,         SurfaceKind.Mud,      SurfaceKind.Rock) },
                { ThemeId.Desert,   (SurfaceKind.Sand,     SurfaceKind.Dirt,         SurfaceKind.Sand,     SurfaceKind.Rock) },
                { ThemeId.Snow,     (SurfaceKind.Snow,     SurfaceKind.Snow,         SurfaceKind.Ice,      SurfaceKind.Rock) },
                { ThemeId.City,     (SurfaceKind.Pavement, SurfaceKind.AsphaltLines, SurfaceKind.WetPatch, SurfaceKind.Concrete) },
                { ThemeId.Neon,     (SurfaceKind.Pavement, SurfaceKind.WetAsphalt,   SurfaceKind.WetPatch, SurfaceKind.Concrete) },
                { ThemeId.Moon,     (SurfaceKind.Regolith, SurfaceKind.Regolith,     SurfaceKind.Regolith, SurfaceKind.Rock) },
                { ThemeId.Stunt,    (SurfaceKind.Turf,     SurfaceKind.Track,        SurfaceKind.WetPatch, SurfaceKind.Concrete) },
            };
            try
            {
                foreach (var t in kit.themes)
                {
                    if (t == null || !kinds.TryGetValue(t.id, out var k)) continue;
                    MakeHd(t.groundTop, k.top);
                    MakeHd(t.road, k.road);
                    MakeHd(t.slipperyRoad, k.slippery);
                    MakeHd(t.cliff, k.cliff);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            kit.flatMaterials = hdVariants.Keys.ToArray();
            kit.hdMaterials = kit.flatMaterials.Select(f => hdVariants[f]).ToArray();
        }

        // ================= Lighting & post-processing quality =================

        static T GetOrAdd<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            c.active = true;
            return c;
        }

        /// <summary>Per-theme post profile: the template's bloom/vignette/tonemapping plus colour grading.</summary>
        static VolumeProfile ThemeProfile(ThemeId id, float exposure, float contrast, float saturation, float temperature, float tint,
            Color? filter = null, float bloom = -1f, float bloomThreshold = 0.9f)
        {
            string path = $"{ThemeDir}/Post_{id}.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) == null)
                AssetDatabase.CopyAsset("Assets/Settings/SampleSceneProfile.asset", path);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) return null;

            var ca = GetOrAdd<ColorAdjustments>(p);
            ca.postExposure.Override(exposure);
            ca.contrast.Override(contrast);
            ca.saturation.Override(saturation);
            ca.colorFilter.Override(filter ?? Color.white);
            var wb = GetOrAdd<WhiteBalance>(p);
            wb.temperature.Override(temperature);
            wb.tint.Override(tint);
            if (bloom >= 0f && p.TryGet(out Bloom b))
            {
                b.intensity.Override(bloom);
                b.threshold.Override(bloomThreshold);
            }
            EditorUtility.SetDirty(p);
            return p;
        }

        static VolumeProfile QualityProfile(string name)
        {
            string path = $"Assets/Level/Quality_{name}.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(p, path);
            }
            return p;
        }

        static (Volume dof, Volume blur) BuildQualityVolumes()
        {
            var dofProfile = QualityProfile("DepthOfField");
            var dof = GetOrAdd<DepthOfField>(dofProfile);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(55f);    // the play area stays sharp
            dof.gaussianEnd.Override(190f);     // far hills and mountains go soft
            dof.gaussianMaxRadius.Override(1.2f);
            dof.highQualitySampling.Override(true);
            EditorUtility.SetDirty(dofProfile);

            var blurProfile = QualityProfile("MotionBlur");
            var mb = GetOrAdd<MotionBlur>(blurProfile);
            mb.intensity.Override(0.35f);
            mb.quality.Override(MotionBlurQuality.Medium);
            mb.clamp.Override(0.05f);
            EditorUtility.SetDirty(blurProfile);

            Volume Make(string name, VolumeProfile prof, float priority)
            {
                var v = new GameObject(name).AddComponent<Volume>();
                v.isGlobal = true;
                v.priority = priority;
                v.sharedProfile = prof;
                v.weight = 0f;
                return v;
            }
            return (Make("Depth Of Field Volume", dofProfile, 5f), Make("Motion Blur Volume", blurProfile, 6f));
        }

        /// <summary>Finds (or adds) the renderer's ambient occlusion feature and tunes it for this game's scale.</summary>
        static ScriptableRendererFeature ConfigureAmbientOcclusion()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");
            if (data == null) { Debug.LogWarning("[Ridgeline] PC_Renderer.asset not found; ambient occlusion not configured."); return null; }

            var ao = data.rendererFeatures.FirstOrDefault(f => f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            if (ao == null)
            {
                var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (type == null) { Debug.LogWarning("[Ridgeline] SSAO feature type not found in this URP version."); return null; }
                ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                ao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ao, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out string _, out long localId);
                var sd = new SerializedObject(data);
                var features = sd.FindProperty("m_RendererFeatures");
                var map = sd.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = ao;
                if (map != null)
                {
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                }
                sd.ApplyModifiedPropertiesWithoutUndo();
            }

            var so = new SerializedObject(ao);
            void SetFloat(string prop, float v) { var p = so.FindProperty("m_Settings." + prop); if (p != null) p.floatValue = v; }
            SetFloat("Intensity", 0.9f);
            SetFloat("Radius", 0.6f);
            SetFloat("DirectLightingStrength", 0.35f);
            SetFloat("Falloff", 60f);
            so.ApplyModifiedPropertiesWithoutUndo();
            ao.SetActive(true);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            return ao;
        }

        static void AddGraphicsApplier(Camera cam, TruckController truck, bool withVolumes)
        {
            var go = new GameObject("Graphics");
            var g = go.AddComponent<GraphicsApplier>();
            g.cam = cam;
            g.truck = truck;
            g.ambientOcclusion = sAo;
            if (withVolumes)
            {
                var (dof, blur) = BuildQualityVolumes();
                g.depthOfField = dof;
                g.motionBlur = blur;
            }
        }

        static ScriptableRendererFeature sAo;

        // ================= Themes =================

        const string ThemeDir = "Assets/Level/Themes";

        static GameObject[] Art(string folder, Func<string, bool> pred)
        {
            string dir = "Assets/Art/" + folder;
            var list = new List<GameObject>();
            if (!Directory.Exists(dir)) return list.ToArray();
            foreach (var f in Directory.GetFiles(dir, "*.fbx"))
            {
                string n = Path.GetFileNameWithoutExtension(f);
                if (!pred(n)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{n}.fbx");
                if (go != null) list.Add(go);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list.ToArray();
        }

        static GameObject[] Starts(string folder, params string[] prefixes) => Art(folder, n => prefixes.Any(p => n.StartsWith(p)));

        static GameObject[] Ms(params string[] rel) =>
            rel.Select(r => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/{r}.fbx")).Where(g => g != null).ToArray();

        static GameObject[] Join(params GameObject[][] sets) => sets.SelectMany(s => s).ToArray();

        static readonly string[] PlatformerColors = { "red", "blue", "green", "yellow" };
        static GameObject[] Plat(params string[] prefixes) => Join(PlatformerColors.Select(c => Starts("Platformer/" + c, prefixes)).ToArray());

        static PropSet Set(string name, GameObject[] prefabs, float z0, float z1, float h0, float h1, float s0, float s1,
            float chance = 1f, float sink = 0.1f, YawMode yaw = YawMode.Random) => new PropSet
        {
            name = name, prefabs = prefabs, z = new Vector2(z0, z1), height = new Vector2(h0, h1),
            spacing = new Vector2(s0, s1), chance = chance, sink = sink, yaw = yaw,
        };

        static PropSet Craters(PropSet s) { s.maxWidth = 7f; return s; }

        static PropSet Lamp(PropSet s, Color c, float intensity, float range)
        {
            s.lightColor = c; s.lightIntensity = intensity; s.lightRange = range;
            return s;
        }

        static LevelTheme NewTheme(ThemeId id)
        {
            string path = $"{ThemeDir}/{id}.asset";
            var t = AssetDatabase.LoadAssetAtPath<LevelTheme>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<LevelTheme>();
                AssetDatabase.CreateAsset(t, path);
            }
            t.id = id;
            t.gravityScale = ThemeInfo.Gravity(id);
            t.fog = true;
            t.postProfile = null;
            t.neonMaterials = null;
            t.headlights = false;
            return t;
        }

        static void SetLight(LevelTheme t, Color sun, float intensity, Vector3 euler, Color sky, Color equator, Color ground,
            Color fog, float fogStart, float fogEnd, Material skybox)
        {
            t.sunColor = sun; t.sunIntensity = intensity; t.sunEuler = euler;
            t.ambientSky = sky; t.ambientEquator = equator; t.ambientGround = ground;
            t.fogColor = fog; t.fogStart = fogStart; t.fogEnd = fogEnd;
            t.skybox = skybox;
        }

        static void SetGround(LevelTheme t, Material top, Material road, Material slippery, Material cliff, PhysicsMaterial2D roadPhys,
            PhysicsMaterial2D slipperyPhys, Material hills, Material hillsSide, Material mountains)
        {
            t.groundTop = top; t.road = road; t.slipperyRoad = slippery; t.cliff = cliff;
            t.roadPhysics = roadPhys; t.slipperyPhysics = slipperyPhys;
            t.hills = hills; t.hillsSide = hillsSide; t.mountains = mountains;
        }

        static Material Sky(string name, Color tint, Color ground, float exposure, float atmosphere, float sunSize = 0.04f)
        {
            string path = $"{ThemeDir}/Sky_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var sh = Shader.Find("Skybox/Procedural");
                if (sh == null) { Debug.LogWarning("[Ridgeline] Skybox/Procedural shader not found; themes keep the default sky."); return null; }
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_SkyTint", tint);
            m.SetColor("_GroundColor", ground);
            m.SetFloat("_Exposure", exposure);
            m.SetFloat("_AtmosphereThickness", atmosphere);
            m.SetFloat("_SunSize", sunSize);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unlit material whose colour is pushed above 1 so bloom turns it into a neon glow.</summary>
        static Material Neon(string name, Color c, float intensity)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || m.shader == null || m.shader.name != "Universal Render Pipeline/Unlit")
            {
                if (m != null) AssetDatabase.DeleteAsset(path);
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) throw new Exception("[Ridgeline] URP Unlit shader not found.");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            var hdr = new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f);
            m.SetColor("_BaseColor", hdr);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Emissive(string name, Color c, float intensity)
        {
            var m = Mat(name, c, 0.5f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static VolumeProfile PostProfile(string name, float bloom, float threshold)
        {
            string path = $"{ThemeDir}/Post_{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) == null)
                AssetDatabase.CopyAsset("Assets/Settings/SampleSceneProfile.asset", path);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null && p.TryGet<Bloom>(out var b))
            {
                b.intensity.Override(bloom);
                b.threshold.Override(threshold);
                EditorUtility.SetDirty(p);
            }
            return p;
        }

        /// <summary>A rolling physics obstacle (0.3 m radius, like the logs) dressed with any model fitted to size.</summary>
        static GameObject ObstacleObject(string name, GameObject model, Vector3 size, Quaternion rot, PhysicsMaterial2D phys,
            AudioClip[] clips, float mass)
        {
            var go = new GameObject(name);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.mass = mass;
            rb.gravityScale = Gravity;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var cc = go.AddComponent<CircleCollider2D>();
            cc.radius = 0.3f;
            cc.sharedMaterial = phys;

            var fit = new GameObject("Visual").transform;
            fit.SetParent(go.transform, false);
            if (model != null)
            {
                var vis = new GameObject("Rotate").transform;
                vis.SetParent(fit, false);
                vis.localRotation = rot;
                var m = (GameObject)PrefabUtility.InstantiatePrefab(model, vis);
                m.transform.localPosition = Vector3.zero;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                var b = PropBounds(m);
                fit.localScale = new Vector3(size.x / Mathf.Max(0.01f, b.size.x), size.y / Mathf.Max(0.01f, b.size.y), size.z / Mathf.Max(0.01f, b.size.z));
                b = PropBounds(m);
                fit.position -= b.center - go.transform.position;
            }
            else Cyl("Fallback", fit, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.6f, size.z * 0.5f, 0.6f), mLog);

            var snd = go.AddComponent<ImpactSound>();
            snd.clips = clips;
            snd.minSpeed = 0.8f;
            snd.fullVolumeSpeed = 7f;
            snd.volume = 0.85f;
            snd.pitchRange = new Vector2(0.85f, 1.1f);
            return go;
        }

        static LevelTheme[] BuildThemes(GameObject logPrefab)
        {
            EnsureFolder("Assets/Level", "Themes");
            var barrel = SavePrefab(ObstacleObject("Barrel", Ms("Space/barrel").FirstOrDefault(), new Vector3(0.6f, 0.6f, 0.9f),
                Quaternion.Euler(90f, 0f, 0f), Phys("Metal", 0.5f, 0.05f), Clips("metal_hit_"), 0.7f), "Obstacle_Barrel");
            var ball = SavePrefab(ObstacleObject("Ball", Ms("Platformer/red/ball_red").FirstOrDefault(), new Vector3(0.6f, 0.6f, 0.6f),
                Quaternion.identity, Phys("Bouncy", 0.4f, 0.55f), Clips("wood_knock_"), 0.35f), "Obstacle_Ball");

            var edgeLow = new Vector2(-2.85f, -2.3f);
            var themes = new List<LevelTheme>();

            // ---------- Forest ----------
            {
                var t = NewTheme(ThemeId.Forest);
                SetGround(t, mGrass, mGround, mMud, mCliff, pGround, pMud, mHills, mHillsSide, mMountains);
                SetLight(t, new Color(1f, 0.85f, 0.68f), 1.8f, new Vector3(28f, -35f, 0f), new Color(0.72f, 0.70f, 0.68f), new Color(0.60f, 0.52f, 0.45f),
                    new Color(0.24f, 0.21f, 0.19f), new Color(0.86f, 0.76f, 0.62f), 35f, 220f,
                    Sky("Forest", new Color(0.5f, 0.5f, 0.5f), new Color(0.37f, 0.35f, 0.34f), 1.3f, 1f));
                t.dustColor = new Color(0.78f, 0.68f, 0.52f, 0.5f); t.slipperyDustColor = new Color(0.22f, 0.15f, 0.09f, 0.95f);
                t.obstaclePrefab = logPrefab;
                t.scenery = new[]
                {
                    Set("Trees", Join(Starts("Nature", "tree_pine"), Ms("Nature/tree_detailed", "Nature/tree_oak", "Nature/tree_default", "Nature/tree_fat"),
                        Starts("KayKitForest", "Tree_1_", "Tree_2_", "Tree_3_", "Tree_4_")), 5.5f, 24.5f, 6f, 12f, 1.4f, 3.2f, 0.8f, 0.25f),
                    Set("Boulders", Join(Starts("Nature", "rock_large"), Starts("KayKitForest", "Rock_1_")), 5f, 24f, 1.2f, 2.8f, 5f, 11f, 1f, 0.3f),
                    Set("Rock spires", Starts("Nature", "rock_tall"), 8f, 24f, 2f, 4.5f, 15f, 35f, 1f, 0.3f),
                    Set("Bushes", Join(Starts("Nature", "plant_bush"), Starts("KayKitForest", "Bush_")), 3.6f, 12f, 0.8f, 1.6f, 3f, 7f),
                    Set("Small", Join(Starts("Nature", "rock_small", "stump_"), Ms("Nature/grass_large"), Starts("KayKitForest", "Grass_1_")), 3.3f, 5.2f, 0.3f, 0.9f, 1.5f, 4f),
                    Set("Edge grass", Join(Ms("Nature/grass", "Nature/grass_large"), Starts("KayKitForest", "Grass_2_")), edgeLow.x, edgeLow.y, 0.2f, 0.45f, 2f, 5f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // ---------- Autumn ----------
            {
                var t = NewTheme(ThemeId.Autumn);
                SetGround(t, Mat("T_Autumn_Grass", new Color(0.58f, 0.45f, 0.20f)), Mat("T_Autumn_Road", new Color(0.47f, 0.33f, 0.20f)), mMud, mCliff,
                    pGround, pMud, Mat("T_Autumn_Hills", new Color(0.62f, 0.42f, 0.22f)), Mat("T_Autumn_HillsSide", new Color(0.50f, 0.34f, 0.20f)),
                    Mat("T_Autumn_Mountains", new Color(0.55f, 0.50f, 0.55f)));
                SetLight(t, new Color(1f, 0.78f, 0.55f), 1.7f, new Vector3(22f, -40f, 0f), new Color(0.75f, 0.65f, 0.55f), new Color(0.60f, 0.48f, 0.36f),
                    new Color(0.25f, 0.20f, 0.15f), new Color(0.90f, 0.70f, 0.50f), 30f, 200f,
                    Sky("Autumn", new Color(0.7f, 0.5f, 0.4f), new Color(0.4f, 0.32f, 0.25f), 1.2f, 1.3f));
                t.dustColor = new Color(0.70f, 0.55f, 0.38f, 0.5f); t.slipperyDustColor = new Color(0.22f, 0.15f, 0.09f, 0.95f);
                t.obstaclePrefab = logPrefab;
                t.scenery = new[]
                {
                    Set("Fall trees", Join(Art("Nature", n => n.StartsWith("tree_") && n.EndsWith("_fall") && !n.Contains("blocks")),
                        Starts("KayKitForest", "Tree_Bare_")), 5.5f, 24.5f, 5.5f, 11f, 1.4f, 3.2f, 0.8f, 0.25f),
                    Set("Boulders", Join(Starts("Nature", "rock_large"), Starts("KayKitForest", "Rock_2_")), 5f, 24f, 1.2f, 2.6f, 6f, 12f, 1f, 0.3f),
                    Set("Bushes", Starts("Nature", "plant_bush"), 3.6f, 12f, 0.7f, 1.4f, 4f, 9f),
                    Set("Forest floor", Starts("Nature", "mushroom_", "stump_", "rock_small"), 3.3f, 6f, 0.3f, 0.9f, 1.5f, 4f),
                    Set("Edge", Join(Starts("Nature", "mushroom_"), Ms("Nature/grass")), edgeLow.x, edgeLow.y, 0.2f, 0.4f, 2.5f, 6f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // ---------- Dark Pine ----------
            {
                var t = NewTheme(ThemeId.DarkPine);
                SetGround(t, Mat("T_Pine_Grass", new Color(0.20f, 0.30f, 0.18f)), Mat("T_Pine_Road", new Color(0.35f, 0.30f, 0.25f)), mMud,
                    Mat("T_Pine_Cliff", new Color(0.30f, 0.30f, 0.32f)), pGround, pMud, Mat("T_Pine_Hills", new Color(0.18f, 0.26f, 0.22f)),
                    Mat("T_Pine_HillsSide", new Color(0.15f, 0.20f, 0.18f)), Mat("T_Pine_Mountains", new Color(0.35f, 0.40f, 0.48f)));
                SetLight(t, new Color(0.78f, 0.86f, 1f), 1.15f, new Vector3(35f, -30f, 0f), new Color(0.50f, 0.58f, 0.65f), new Color(0.38f, 0.42f, 0.45f),
                    new Color(0.12f, 0.13f, 0.14f), new Color(0.55f, 0.62f, 0.68f), 18f, 140f,
                    Sky("Pine", new Color(0.45f, 0.55f, 0.65f), new Color(0.3f, 0.32f, 0.34f), 1.0f, 1.6f));
                t.dustColor = new Color(0.55f, 0.5f, 0.42f, 0.45f); t.slipperyDustColor = new Color(0.18f, 0.13f, 0.08f, 0.95f);
                t.obstaclePrefab = logPrefab;
                t.scenery = new[]
                {
                    Set("Dark pines", Join(Art("Nature", n => n.StartsWith("tree_") && (n.EndsWith("_dark") || n.EndsWith("_darkh")) && !n.Contains("blocks")),
                        Starts("Nature", "tree_pine")), 5.5f, 24.5f, 7f, 14f, 1.2f, 2.8f, 0.85f, 0.25f),
                    Set("Grey boulders", Join(Starts("Nature", "stone_large"), Starts("KayKitForest", "Rock_3_")), 5f, 24f, 1.2f, 3f, 5f, 11f, 1f, 0.3f),
                    Set("Stone spires", Starts("Nature", "stone_tall"), 8f, 24f, 2.5f, 5f, 14f, 30f, 1f, 0.3f),
                    Set("Forest floor", Starts("Nature", "mushroom_", "stump_old", "stone_small"), 3.3f, 6f, 0.3f, 0.9f, 1.5f, 4f),
                    Set("Edge", Join(Ms("Nature/grass"), Starts("KayKitForest", "Grass_2_")), edgeLow.x, edgeLow.y, 0.2f, 0.4f, 2f, 5f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // ---------- Desert Canyon ----------
            {
                var t = NewTheme(ThemeId.Desert);
                SetGround(t, Mat("T_Desert_Sand", new Color(0.86f, 0.72f, 0.48f)), Mat("T_Desert_Road", new Color(0.72f, 0.56f, 0.36f)),
                    Mat("T_Desert_DeepSand", new Color(0.92f, 0.80f, 0.58f), 0.05f), Mat("T_Desert_Cliff", new Color(0.74f, 0.48f, 0.30f)),
                    Phys("Hardpack", 0.95f, 0f), Phys("Sand", 0.55f, 0f), Mat("T_Desert_Hills", new Color(0.82f, 0.60f, 0.40f)),
                    Mat("T_Desert_HillsSide", new Color(0.70f, 0.48f, 0.32f)), Mat("T_Desert_Mountains", new Color(0.75f, 0.60f, 0.55f)));
                SetLight(t, new Color(1f, 0.93f, 0.78f), 2.0f, new Vector3(50f, -30f, 0f), new Color(0.85f, 0.78f, 0.70f), new Color(0.75f, 0.62f, 0.48f),
                    new Color(0.35f, 0.28f, 0.20f), new Color(0.95f, 0.86f, 0.70f), 60f, 320f,
                    Sky("Desert", new Color(0.55f, 0.6f, 0.75f), new Color(0.6f, 0.5f, 0.4f), 1.4f, 0.8f));
                t.dustColor = new Color(0.90f, 0.78f, 0.55f, 0.55f); t.slipperyDustColor = new Color(0.95f, 0.85f, 0.60f, 0.7f);
                t.obstaclePrefab = logPrefab;
                t.scenery = new[]
                {
                    Set("Mesas", Ms("Nature/cliff_large_rock", "Nature/cliff_rock", "Nature/cliff_block_rock", "Nature/cliff_half_rock"),
                        15f, 25f, 6f, 14f, 14f, 30f, 1f, 0.3f, YawMode.Quarter),
                    Set("Rock spires", Starts("Nature", "rock_tall"), 6f, 24f, 3f, 8f, 8f, 18f, 1f, 0.3f),
                    Set("Saguaros", Ms("Nature/cactus_tall"), 4f, 22f, 2.5f, 5.5f, 4f, 9f, 0.9f, 0.1f),
                    Set("Boulders", Join(Starts("Nature", "rock_large"), Starts("KayKitForest", "Rock_3_")), 5f, 24f, 1f, 2.5f, 5f, 10f, 1f, 0.3f),
                    Set("Oasis palms", Starts("Nature", "tree_palm"), 8f, 20f, 5f, 9f, 40f, 90f, 0.6f, 0.2f),
                    Set("Small", Join(Ms("Nature/cactus_short"), Starts("Nature", "rock_small")), 3.3f, 6f, 0.3f, 0.9f, 2f, 5f),
                    Set("Edge pebbles", Starts("Nature", "rock_small"), edgeLow.x, edgeLow.y, 0.15f, 0.3f, 3f, 6f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // ---------- Snow ----------
            {
                var t = NewTheme(ThemeId.Snow);
                SetGround(t, Mat("T_Snow", new Color(0.92f, 0.94f, 0.97f), 0.35f), Mat("T_Snow_Road", new Color(0.74f, 0.77f, 0.82f), 0.3f),
                    Mat("T_Ice", new Color(0.68f, 0.84f, 0.95f), 0.92f), Mat("T_Snow_Cliff", new Color(0.52f, 0.55f, 0.60f)),
                    Phys("PackedSnow", 0.85f, 0f), Phys("Ice", 0.12f, 0f), Mat("T_Snow_Hills", new Color(0.88f, 0.90f, 0.95f)),
                    Mat("T_Snow_HillsSide", new Color(0.60f, 0.63f, 0.68f)), Mat("T_Snow_Mountains", new Color(0.80f, 0.85f, 0.92f)));
                SetLight(t, new Color(0.95f, 0.97f, 1f), 1.5f, new Vector3(30f, -40f, 0f), new Color(0.80f, 0.85f, 0.92f), new Color(0.70f, 0.74f, 0.80f),
                    new Color(0.50f, 0.52f, 0.55f), new Color(0.85f, 0.90f, 0.95f), 30f, 180f,
                    Sky("Snow", new Color(0.6f, 0.65f, 0.75f), new Color(0.7f, 0.72f, 0.75f), 1.3f, 1f));
                t.dustColor = new Color(0.95f, 0.97f, 1f, 0.7f); t.slipperyDustColor = new Color(0.85f, 0.93f, 1f, 0.5f);
                t.obstaclePrefab = logPrefab;
                t.scenery = new[]
                {
                    Set("Snowy firs", Starts("Holiday", "tree-snow"), 5.5f, 24.5f, 5f, 11f, 1.6f, 3.6f, 0.85f, 0.25f),
                    Set("Bare trees", Starts("KayKitForest", "Tree_Bare_"), 6f, 24f, 5f, 9f, 8f, 16f, 0.7f, 0.2f),
                    Set("Rocks", Join(Ms("Holiday/rocks-large", "Holiday/rocks-medium"), Starts("Nature", "stone_large")), 5f, 24f, 1f, 2.5f, 5f, 10f, 1f, 0.3f),
                    Set("Drifts", Ms("Holiday/snow-pile", "Holiday/snow-bunker"), 3.6f, 14f, 0.8f, 1.6f, 4f, 9f, 1f, 0.15f),
                    Set("Camp bits", Ms("Holiday/lantern", "Holiday/bench", "Holiday/bench-short", "Holiday/sled", "Holiday/sled-long"),
                        3.4f, 6f, 0.6f, 1.2f, 12f, 30f, 0.7f),
                    Set("Snowmen", Ms("Holiday/snowman", "Holiday/snowman-hat"), 4f, 10f, 1.4f, 1.9f, 50f, 110f, 0.6f, 0.05f, YawMode.FacingCamera),
                    Set("Edge", Ms("Holiday/rocks-small", "Holiday/snow-pile"), edgeLow.x, edgeLow.y, 0.2f, 0.4f, 3f, 6f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // Shared city sets
            var buildings = Starts("CityIndustrial", "building-");
            var streetLights = Ms("CityRoads/light-curved", "CityRoads/light-square", "CityRoads/light-square-double", "CityRoads/electricity-pole");

            // ---------- Industrial City ----------
            {
                var t = NewTheme(ThemeId.City);
                SetGround(t, Mat("T_City_Pavement", new Color(0.58f, 0.58f, 0.56f)), Mat("T_City_Asphalt", new Color(0.17f, 0.17f, 0.19f), 0.25f),
                    Mat("T_City_Oil", new Color(0.04f, 0.04f, 0.06f), 0.95f, 0.3f), Mat("T_City_Concrete", new Color(0.46f, 0.46f, 0.47f)),
                    Phys("Asphalt", 1.15f, 0f), Phys("Oil", 0.35f, 0f), Mat("T_City_Embankment", new Color(0.42f, 0.44f, 0.46f)),
                    Mat("T_City_EmbankmentSide", new Color(0.36f, 0.37f, 0.39f)), Mat("T_City_Far", new Color(0.55f, 0.60f, 0.68f)));
                SetLight(t, new Color(1f, 0.96f, 0.9f), 1.6f, new Vector3(40f, -35f, 0f), new Color(0.72f, 0.74f, 0.78f), new Color(0.58f, 0.58f, 0.60f),
                    new Color(0.25f, 0.25f, 0.26f), new Color(0.76f, 0.78f, 0.82f), 40f, 260f,
                    Sky("City", new Color(0.5f, 0.55f, 0.6f), new Color(0.42f, 0.42f, 0.43f), 1.25f, 1.2f));
                t.dustColor = new Color(0.7f, 0.7f, 0.7f, 0.4f); t.slipperyDustColor = new Color(0.08f, 0.08f, 0.1f, 0.8f);
                t.obstaclePrefab = barrel;
                var skyline = Set("Skyline", buildings, 38f, 75f, 25f, 45f, 8f, 16f, 1f, 0f, YawMode.Quarter);
                skyline.onGround = false; skyline.baseY = -10f;
                t.scenery = new[]
                {
                    Set("Factories", buildings, 10f, 24f, 8f, 18f, 6f, 11f, 1f, 0.05f, YawMode.Quarter),
                    Set("Landmarks", Ms("CityIndustrial/water-tower", "CityIndustrial/chimney-large", "CityIndustrial/chimney-medium",
                        "CityIndustrial/detail-tank-large", "CityIndustrial/windmill"), 12f, 24f, 9f, 16f, 25f, 55f, 1f, 0.05f, YawMode.Quarter),
                    skyline,
                    Set("Yard", Join(Starts("CityIndustrial", "shipping-container-", "solar-panel-"), Ms("CityIndustrial/detail-tank", "CityRoads/dumpster")),
                        4f, 9f, 1.4f, 3f, 6f, 14f, 1f, 0.02f, YawMode.Quarter),
                    Set("Parked cars", Ms("Vehicles/sedan", "Vehicles/suv", "Vehicles/van", "Vehicles/delivery", "Vehicles/taxi", "Vehicles/police",
                        "Vehicles/garbage-truck", "Vehicles/truck-flat"), 3.7f, 5.5f, 1.5f, 2.4f, 7f, 16f, 0.8f, 0.02f, YawMode.AlongRoad),
                    Set("Street lights", streetLights, 3.25f, 3.35f, 6f, 8f, 16f, 22f, 1f, 0.02f, YawMode.FacingCamera),
                    Set("Roadworks", Ms("CityRoads/construction-barrier", "CityRoads/construction-cone", "CityRoads/construction-light",
                        "CityRoads/construction-fence", "CityRoads/road-sign-stop", "CityRoads/road-sign-warning", "CityRoads/road-sign-street",
                        "CityRoads/traffic-light"), 3.3f, 5f, 0.6f, 1.8f, 8f, 18f, 0.7f, 0.02f, YawMode.Quarter),
                    Set("Edge cones", Ms("CityRoads/construction-cone"), edgeLow.x, edgeLow.y, 0.45f, 0.6f, 10f, 25f, 0.5f, 0.02f),
                };
                themes.Add(t);
            }

            // ---------- Neon City ----------
            {
                var t = NewTheme(ThemeId.Neon);
                SetGround(t, Mat("T_Neon_Pavement", new Color(0.12f, 0.12f, 0.15f), 0.6f), Mat("T_Neon_Asphalt", new Color(0.05f, 0.05f, 0.07f), 0.9f, 0.15f),
                    Mat("T_Neon_Puddle", new Color(0.03f, 0.03f, 0.07f), 0.98f, 0.3f), Mat("T_Neon_Concrete", new Color(0.13f, 0.12f, 0.16f)),
                    Phys("WetAsphalt", 0.95f, 0f), Phys("Puddle", 0.5f, 0f), Mat("T_Neon_Embankment", new Color(0.08f, 0.06f, 0.12f)),
                    Mat("T_Neon_Embankment", new Color(0.08f, 0.06f, 0.12f)), Mat("T_Neon_Far", new Color(0.12f, 0.07f, 0.18f)));
                SetLight(t, new Color(0.55f, 0.6f, 1f), 0.5f, new Vector3(45f, -30f, 0f), new Color(0.36f, 0.26f, 0.55f), new Color(0.26f, 0.16f, 0.36f),
                    new Color(0.08f, 0.06f, 0.12f), new Color(0.22f, 0.07f, 0.28f), 22f, 180f,
                    Sky("Neon", new Color(0.35f, 0.1f, 0.5f), new Color(0.05f, 0.03f, 0.08f), 0.35f, 0.5f, 0f));
                t.postProfile = PostProfile("Neon", 2.2f, 0.9f);
                t.headlights = true;
                t.neonLightChance = 0.5f;
                t.neonLightIntensity = 3f;
                t.neonLightRange = 8f;
                t.neonMaterials = new[]
                {
                    Neon("T_Neon_Magenta", new Color(1f, 0.1f, 0.75f), 4f), Neon("T_Neon_Cyan", new Color(0.1f, 0.85f, 1f), 4f),
                    Neon("T_Neon_Yellow", new Color(1f, 0.8f, 0.15f), 3.5f), Neon("T_Neon_Green", new Color(0.3f, 1f, 0.45f), 3.5f),
                };
                t.dustColor = new Color(0.3f, 0.25f, 0.4f, 0.35f); t.slipperyDustColor = new Color(0.2f, 0.25f, 0.4f, 0.6f);
                t.obstaclePrefab = barrel;
                var towers = Set("Towers", buildings, 10f, 24f, 9f, 20f, 6f, 11f, 1f, 0.05f, YawMode.Quarter);
                towers.neonSigns = true;
                var skyline = Set("Skyline", buildings, 38f, 75f, 28f, 50f, 7f, 14f, 1f, 0f, YawMode.Quarter);
                skyline.onGround = false; skyline.baseY = -10f; skyline.neonSigns = true;
                t.scenery = new[]
                {
                    towers, skyline,
                    Set("Tech pylons", Starts("SciFi", "Column_"), 4f, 12f, 4f, 8f, 14f, 28f, 1f, 0.02f, YawMode.Quarter),
                    Set("Street tech", Ms("SciFi/Prop_Light_Floor", "SciFi/Prop_Vent_Big", "SciFi/Prop_Vent_Wide", "SciFi/Prop_Crate3", "SciFi/Prop_Crate4",
                        "SciFi/Prop_Barrel_Large", "SciFi/Prop_Computer", "SciFi/Prop_AccessPoint"), 3.3f, 6f, 0.6f, 1.6f, 4f, 10f, 1f, 0.02f, YawMode.Quarter),
                    Set("Parked cars", Ms("Vehicles/taxi", "Vehicles/police", "Vehicles/sedan-sports", "Vehicles/suv-luxury", "Vehicles/van"),
                        3.7f, 5.5f, 1.5f, 2.2f, 8f, 18f, 0.8f, 0.02f, YawMode.AlongRoad),
                    Set("Containers", Starts("CityIndustrial", "shipping-container-"), 5f, 10f, 2.3f, 3f, 10f, 20f, 1f, 0.02f, YawMode.Quarter),
                    Lamp(Set("Street lights", Ms("CityRoads/light-square", "CityRoads/light-curved"), 3.25f, 3.35f, 6f, 8f, 16f, 22f, 1f, 0.02f, YawMode.FacingCamera),
                        new Color(1f, 0.8f, 0.55f), 5f, 11f),
                    Set("Edge lights", Ms("SciFi/Prop_Light_Floor"), edgeLow.x, edgeLow.y, 0.25f, 0.4f, 6f, 12f, 0.7f, 0.02f),
                };
                themes.Add(t);
            }

            // ---------- Moon Base ----------
            {
                var t = NewTheme(ThemeId.Moon);
                SetGround(t, Mat("T_Moon_Regolith", new Color(0.50f, 0.50f, 0.52f)), Mat("T_Moon_Track", new Color(0.62f, 0.62f, 0.63f)),
                    Mat("T_Moon_Dust", new Color(0.72f, 0.72f, 0.74f)), Mat("T_Moon_Rock", new Color(0.33f, 0.33f, 0.35f)),
                    pGround, Phys("MoonDust", 0.5f, 0f), Mat("T_Moon_Hills", new Color(0.42f, 0.42f, 0.44f)),
                    Mat("T_Moon_HillsSide", new Color(0.30f, 0.30f, 0.32f)), Mat("T_Moon_Far", new Color(0.36f, 0.36f, 0.38f)));
                SetLight(t, Color.white, 2.3f, new Vector3(32f, -55f, 0f), new Color(0.22f, 0.22f, 0.26f), new Color(0.17f, 0.17f, 0.19f),
                    new Color(0.07f, 0.07f, 0.08f), Color.black, 500f, 2000f,
                    Sky("Moon", Color.black, new Color(0.05f, 0.05f, 0.05f), 0.15f, 0f, 0.03f));
                t.fog = false;
                t.dustColor = new Color(0.75f, 0.75f, 0.78f, 0.6f); t.slipperyDustColor = new Color(0.85f, 0.85f, 0.88f, 0.7f);
                t.obstaclePrefab = barrel;
                t.scenery = new[]
                {
                    Set("Base", Join(Starts("Space", "hangar_"), Ms("Space/structure_detailed", "Space/structure_closed", "Space/satelliteDish_large")),
                        9f, 24f, 5f, 9f, 14f, 30f, 1f, 0.05f, YawMode.Quarter),
                    Set("Pylons", Starts("SciFi", "Column_"), 6f, 22f, 5f, 9f, 18f, 40f, 1f, 0.02f, YawMode.Quarter),
                    Set("Dishes", Ms("Space/satelliteDish", "Space/satelliteDish_detailed", "Space/machine_wireless"), 5f, 14f, 2f, 4f, 15f, 35f, 1f, 0.02f),
                    Set("Craft", Ms("Space/craft_cargoA", "Space/craft_cargoB", "Space/craft_miner", "Space/rover"), 5f, 18f, 1.8f, 4f, 25f, 60f, 0.7f, 0.02f),
                    Set("Rocks", Join(Ms("Space/rock_largeA", "Space/rock_largeB", "Space/meteor", "Space/meteor_detailed", "Space/meteor_half"),
                        Starts("Space", "rock_crystalsLarge")), 5f, 24f, 1.2f, 3.5f, 4f, 9f, 1f, 0.3f),
                    Set("Machines", Ms("Space/machine_generator", "Space/machine_generatorLarge", "Space/machine_barrelLarge", "Space/barrels",
                        "SciFi/Prop_Crate3", "SciFi/Prop_Crate4", "SciFi/Prop_Barrel_Large"), 3.4f, 8f, 0.8f, 2f, 6f, 14f, 1f, 0.02f, YawMode.Quarter),
                    Craters(Set("Craters", Ms("Space/crater", "Space/craterLarge"), 6f, 22f, 0.4f, 1f, 6f, 14f, 1f, 0.15f)),
                    Set("Small rocks", Ms("Space/rocks_smallA", "Space/rocks_smallB", "Space/rock", "Space/rock_crystals"), 3.3f, 6f, 0.3f, 0.8f, 2f, 5f),
                    Set("Astronauts", Ms("Space/astronautA", "Space/astronautB"), 4f, 8f, 1.7f, 1.9f, 80f, 160f, 0.5f, 0.02f, YawMode.FacingCamera),
                    Set("Edge", Ms("Space/rocks_smallA", "Space/crater"), edgeLow.x, edgeLow.y, 0.15f, 0.3f, 3f, 6f, 1f, 0.05f),
                };
                themes.Add(t);
            }

            // ---------- Stunt Park ----------
            {
                var t = NewTheme(ThemeId.Stunt);
                SetGround(t, Mat("T_Stunt_Turf", new Color(0.28f, 0.66f, 0.32f)), Mat("T_Stunt_Track", new Color(0.33f, 0.38f, 0.52f)),
                    Mat("T_Stunt_Grease", new Color(0.95f, 0.80f, 0.25f), 0.8f), Mat("T_Stunt_Concrete", new Color(0.86f, 0.86f, 0.90f)),
                    Phys("Track", 1.1f, 0f), Phys("Grease", 0.35f, 0.05f), Mat("T_Stunt_Hills", new Color(0.35f, 0.62f, 0.38f)),
                    Mat("T_Stunt_HillsSide", new Color(0.28f, 0.50f, 0.30f)), Mat("T_Stunt_Far", new Color(0.55f, 0.65f, 0.85f)));
                SetLight(t, new Color(1f, 0.98f, 0.95f), 1.7f, new Vector3(45f, -30f, 0f), new Color(0.80f, 0.85f, 0.90f), new Color(0.65f, 0.68f, 0.70f),
                    new Color(0.30f, 0.32f, 0.30f), new Color(0.78f, 0.88f, 0.98f), 70f, 320f,
                    Sky("Stunt", new Color(0.45f, 0.6f, 0.85f), new Color(0.45f, 0.5f, 0.45f), 1.35f, 0.9f));
                t.dustColor = new Color(0.6f, 0.7f, 0.6f, 0.4f); t.slipperyDustColor = new Color(1f, 0.9f, 0.4f, 0.6f);
                t.obstaclePrefab = ball;
                t.scenery = new[]
                {
                    Set("Structures", Join(Ms("Platformer/neutral/structure_A", "Platformer/neutral/structure_B", "Platformer/neutral/structure_C",
                        "Platformer/neutral/pillar_2x2x8", "Platformer/neutral/pillar_1x1x8"), Plat("arch_tall_", "arch_wide_")),
                        8f, 24f, 5f, 10f, 8f, 18f, 1f, 0.02f, YawMode.Quarter),
                    Set("Blocks", Plat("platform_4x4x4_", "platform_6x2x4_", "platform_2x2x2_", "platform_decorative_", "bracing_large_"),
                        5f, 24f, 1.5f, 4f, 4f, 9f, 1f, 0.02f, YawMode.Quarter),
                    Set("Flags", Plat("flag_"), 3.4f, 5f, 2.5f, 4f, 7f, 14f, 1f, 0.02f),
                    Set("Barriers", Plat("barrier_", "signage_arrow_stand_", "cone_"), 3.3f, 5.5f, 0.5f, 1.4f, 4f, 10f, 1f, 0.02f, YawMode.Quarter),
                    Set("Hoops", Plat("hoop_"), 6f, 18f, 2.5f, 4f, 25f, 50f, 0.6f, 0.02f),
                    Set("Edge cones", Plat("cone_"), edgeLow.x, edgeLow.y, 0.35f, 0.55f, 6f, 14f, 0.7f, 0.02f),
                };
                themes.Add(t);
            }

            // Colour grading per theme (exposure, contrast, saturation, temperature, tint[, filter][, bloom])
            var grading = new Dictionary<ThemeId, System.Func<VolumeProfile>>
            {
                { ThemeId.Forest,   () => ThemeProfile(ThemeId.Forest,   0f,    8f,   8f,   5f,   0f) },
                { ThemeId.Autumn,   () => ThemeProfile(ThemeId.Autumn,   0f,   10f,  12f,  18f,   0f, new Color(1f, 0.96f, 0.9f)) },
                { ThemeId.DarkPine, () => ThemeProfile(ThemeId.DarkPine, 0f,   12f, -10f, -15f,   5f) },
                { ThemeId.Desert,   () => ThemeProfile(ThemeId.Desert,   0.15f, 12f,  5f,  22f,   0f) },
                { ThemeId.Snow,     () => ThemeProfile(ThemeId.Snow,     0.1f,  6f,  -8f, -20f,   0f) },
                { ThemeId.City,     () => ThemeProfile(ThemeId.City,     0f,   10f, -12f,  -5f,   0f) },
                { ThemeId.Neon,     () => ThemeProfile(ThemeId.Neon,     0f,   15f,  20f, -10f,  15f, null, 2.2f, 0.9f) },
                { ThemeId.Moon,     () => ThemeProfile(ThemeId.Moon,     0f,   18f, -40f,  -5f,   0f) },
                { ThemeId.Stunt,    () => ThemeProfile(ThemeId.Stunt,    0f,    8f,  22f,   0f,   0f) },
            };
            foreach (var t in themes) if (grading.TryGetValue(t.id, out var make)) t.postProfile = make();

            foreach (var t in themes)
            {
                // Props on the camera-side edge stay small so they never hide the truck.
                foreach (var s in t.scenery) if (s.z.y < 0f) s.maxWidth = Mathf.Min(s.maxWidth, 1.5f);
                int missing = t.scenery.Count(s => s.prefabs == null || s.prefabs.Length == 0);
                if (missing > 0) Debug.LogWarning($"[Ridgeline] Theme {t.id}: {missing} scenery set(s) found no models.");
                EditorUtility.SetDirty(t);
            }
            return themes.ToArray();
        }

        // ================= Audio & effects =================

        static AudioClip[] sLogHits, sWoodKnocks;

        static void AddTruckAudioAndFx(TruckController truck, Material particleMat)
        {
            var ta = truck.gameObject.AddComponent<TruckAudio>();
            ta.engine = LoopSource(truck.transform, "Engine Audio", Clip("engine_loop"));
            ta.engineFilter = ta.engine.gameObject.AddComponent<AudioLowPassFilter>();
            // Engine sits under the mix: quiet, muffled, modest pitch range.
            ta.rpmPitch = new Vector2(0.75f, 1.45f);
            ta.idleVolume = 0.14f;
            ta.throttleVolume = 0.38f;
            ta.filterCutoff = new Vector2(500f, 2200f);
            ta.tires = LoopSource(truck.transform, "Tires Audio", Clip("tires_loop"));
            ta.wind = LoopSource(truck.transform, "Wind Audio", Clip("wind_loop"));
            ta.landingClips = Clips("land_thump_", 3);
            ta.bodyHitClips = Clips("metal_hit_", 3);

            var fxRoot = new GameObject("Truck FX").transform;
            fxRoot.SetParent(truck.transform.parent, false);
            var fx = truck.gameObject.AddComponent<TruckFx>();
            fx.wheelDust = new[] { MakeDust(fxRoot, "Dust Rear", particleMat), MakeDust(fxRoot, "Dust Front", particleMat) };
            fx.sparks = MakeSparks(fxRoot, particleMat);

            var dmg = truck.GetComponent<TruckDamage>();
            if (dmg != null)
            {
                dmg.smoke = MakeSmoke(fxRoot, particleMat);
                dmg.fire = MakeFire(fxRoot, particleMat);
                dmg.explosion = MakeExplosion(fxRoot, particleMat);
                dmg.explosionClip = Clip("explosion");
            }
        }

        /// <summary>Two spot lights at the front of the truck, off by default; night themes switch them on.</summary>
        static void AddHeadlights(Transform body, TruckSpec spec)
        {
            var root = new GameObject("Headlights");
            root.transform.SetParent(body, false);
            float front = spec.colliders.Max(c => c.offset.x + c.size.x * 0.5f);
            foreach (float z in new[] { -0.55f, 0.55f })
            {
                var go = new GameObject("Headlight");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(front + 0.05f, 0.05f, z);
                go.transform.localRotation = Quaternion.Euler(8f, 90f, 0f); // forward, angled slightly down
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.95f, 0.85f);
                l.intensity = 8f;
                l.range = 28f;
                l.spotAngle = 60f;
                l.shadows = LightShadows.None;
            }
            root.SetActive(false);
        }

        static AudioSource LoopSource(Transform parent, string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        static ParticleSystem MakeDust(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.78f, 0.68f, 0.52f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2f));
            var vel = ps.limitVelocityOverLifetime;
            vel.enabled = true;
            vel.dampen = 0.15f;
            vel.limit = 0.5f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = 1f;
            ps.Play();
            return ps;
        }

        static ParticleSystem BaseParticles(Transform parent, string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static void FadeAndGrow(ParticleSystem ps, float grow)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, grow));
        }

        static ParticleSystem MakeSmoke(Transform parent, Material mat)
        {
            var ps = BaseParticles(parent, "Damage Smoke", mat, 300);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.25f;
            FadeAndGrow(ps, 3.2f);
            ps.Play();
            return ps;
        }

        static ParticleSystem MakeFire(Transform parent, Material mat)
        {
            var ps = BaseParticles(parent, "Damage Fire", mat, 200);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.05f));
            main.gravityModifier = -0.4f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.3f;
            FadeAndGrow(ps, 0.3f);
            ps.Play();
            return ps;
        }

        static ParticleSystem MakeExplosion(Transform parent, Material mat)
        {
            var ps = BaseParticles(parent, "Explosion", mat, 400);
            var main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.25f), new Color(0.35f, 0.3f, 0.28f));
            main.gravityModifier = 0.25f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;
            var vel = ps.limitVelocityOverLifetime;
            vel.enabled = true;
            vel.dampen = 0.2f;
            vel.limit = 1f;
            FadeAndGrow(ps, 2.5f);
            return ps;
        }

        static ParticleSystem MakeSparks(Transform parent, Material mat)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.5f, 0.1f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 0.05f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1f;
            ps.Play();
            return ps;
        }

        static AudioClip Clip(string name)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/{name}.wav");
            if (c == null) Debug.LogWarning($"[Ridgeline] Missing sound Assets/Audio/{name}.wav");
            return c;
        }

        /// <summary>All clips in Assets/Audio whose file name starts with the prefix (any number of variations).</summary>
        static AudioClip[] Clips(string prefix, int expectedAtLeast = 1)
        {
            var list = new List<AudioClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileNameWithoutExtension(path).StartsWith(prefix)) continue;
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (c != null) list.Add(c);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            if (list.Count < expectedAtLeast) Debug.LogWarning($"[Ridgeline] Expected sounds named Assets/Audio/{prefix}*");
            return list.ToArray();
        }

        static Material GhostMat()
        {
            const string path = MatDir + "/Ghost.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                // Unlit, alpha-blended: reads as a translucent "hologram" truck.
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) throw new Exception("[Ridgeline] Shader 'Sprites/Default' not found.");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = new Color(0.55f, 0.85f, 1f, 0.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        [MenuItem("Ridgeline/Reset Best Times and Ghosts")]
        public static void ResetBests()
        {
            if (!EditorUtility.DisplayDialog("Ridgeline", "Delete all saved best times and ghost runs (Test Track and every generated level)?", "Delete", "Cancel")) return;
            // Every best time has a ghost file named ghost_<key>.bin; use those to find the keys.
            var keys = new HashSet<string> { "TestTrack" };
            foreach (var f in Directory.GetFiles(Application.persistentDataPath, "ghost_*.bin"))
            {
                keys.Add(Path.GetFileNameWithoutExtension(f).Substring("ghost_".Length));
                File.Delete(f);
            }
            foreach (var k in keys) PlayerPrefs.DeleteKey("Ridgeline.Best." + k);
            PlayerPrefs.Save();
            Debug.Log($"[Ridgeline] Cleared {keys.Count} best times and their ghosts.");
        }

        static Material ParticleMat(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            const string texPath = "Assets/Textures/soft_particle.png";
            var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null && (ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }

            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                // Sprites/Default: unlit, alpha-blended, uses particle vertex colour. Renders fine under URP.
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) throw new Exception("[Ridgeline] Shader 'Sprites/Default' not found.");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (m.mainTexture == null) Debug.LogWarning("[Ridgeline] Missing " + texPath + " (particles will be square).");
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================= Truck =================

        const string TruckModelPath = "Assets/Art/Vehicles/truck.fbx";

        /// <summary>Physics layout of the truck (body-local metres). The model spec matches Kenney's pickup scaled to this wheelbase.</summary>
        class TruckSpec
        {
            public float halfWheelbase, wheelY, wheelRadius, bedFloorY, crateSize;
            public float modelWheelY;          // where the model's own wheels sit relative to its body
            public float wheelScale = 1f;      // bigger off-road tyres
            public (Vector2 size, Vector2 offset)[] colliders;
            public float[] crateSlotsX;
            public Rect cargoArea;
        }

        static readonly TruckSpec ModelSpec = new TruckSpec
        {
            // Lift kit: physics wheels 0.34 m lower than the model's stock wheels, tyres 20% bigger -> ~0.7 m clearance.
            halfWheelbase = 1.175f, wheelY = -0.85f, modelWheelY = -0.51f, wheelScale = 1.2f,
            wheelRadius = 0.52f, bedFloorY = -0.22f, crateSize = 0.48f,
            colliders = new[]
            {
                (new Vector2(4.28f, 0.43f), new Vector2(-0.11f, -0.435f)), // chassis + bed floor
                (new Vector2(1.45f, 0.44f), new Vector2(1.305f, 0f)),      // hood
                (new Vector2(1.015f, 1.16f), new Vector2(0.07f, 0.36f)),   // cab
                (new Vector2(0.15f, 0.57f), new Vector2(-2.17f, 0.065f)),  // tailgate (a bit taller than it looks)
            },
            crateSlotsX = new[] { -1.83f, -1.30f, -0.77f },
            cargoArea = new Rect(-2.6f, -0.45f, 2.8f, 2.9f),
        };

        static readonly TruckSpec BoxSpec = new TruckSpec
        {
            halfWheelbase = 1.15f, wheelY = -0.55f, modelWheelY = -0.55f, wheelRadius = 0.5f, bedFloorY = 0.25f, crateSize = 0.55f,
            colliders = new[]
            {
                (new Vector2(3.4f, 0.5f), Vector2.zero),
                (new Vector2(1.2f, 0.9f), new Vector2(1.0f, 0.7f)),
                (new Vector2(0.12f, 0.5f), new Vector2(-1.64f, 0.5f)),
            },
            crateSlotsX = new[] { -1.25f, -0.65f, -0.05f },
            cargoArea = new Rect(-2.2f, -0.3f, 2.8f, 2.8f),
        };

        class TruckModel
        {
            public GameObject root;
            public Transform body;
            public readonly List<Transform> front = new List<Transform>(), back = new List<Transform>();
            public float wheelRadius;
        }

        static Vector3 Avg(List<Transform> ts)
        {
            var v = Vector3.zero;
            foreach (var t in ts) v += t.position;
            return v / ts.Count;
        }

        /// <summary>Instantiates the pickup model, turns it to face +X and scales it to the wheelbase. Null if missing.</summary>
        static TruckModel PrepareTruckModel(float wheelbase)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TruckModelPath);
            if (prefab == null) { Debug.LogWarning("[Ridgeline] " + TruckModelPath + " not found; using the box truck."); return null; }

            var go = Object.Instantiate(prefab);
            go.name = "Truck Model";
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;

            var m = new TruckModel { root = go };
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "body") m.body = t;
                else if (n.StartsWith("wheel-front")) m.front.Add(t);
                else if (n.StartsWith("wheel-back")) m.back.Add(t);
            }
            if (m.body == null || m.front.Count == 0 || m.back.Count == 0)
            {
                Debug.LogWarning("[Ridgeline] Truck model is missing body/wheel parts; using the box truck.");
                Object.DestroyImmediate(go);
                return null;
            }

            Vector3 fwd = Avg(m.front) - Avg(m.back);
            fwd.y = 0f;
            go.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(fwd, Vector3.right, Vector3.up), Vector3.up);
            go.transform.localScale = Vector3.one * (wheelbase / fwd.magnitude);

            var wr = m.front[0].GetComponentInChildren<Renderer>();
            m.wheelRadius = wr != null ? wr.bounds.extents.y : 0.45f;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return m;
        }

        static TruckController BuildTruck(Vector2 start, out TruckSpec spec, Material paint, Material glass, Material trim,
            Material tire, Material rim, Material headlight, PhysicsMaterial2D tirePhys, PhysicsMaterial2D bodyPhys)
        {
            var root = new GameObject("Truck").transform;
            // Damage dents the body mesh at runtime, which needs the model imported Read/Write.
            if (AssetImporter.GetAtPath(TruckModelPath) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
            var model = PrepareTruckModel(ModelSpec.halfWheelbase * 2f);
            spec = model != null ? ModelSpec : BoxSpec;
            DetailedTruck detailed = null;
            float radius = model != null ? model.wheelRadius * spec.wheelScale : spec.wheelRadius;
            start.y = Mathf.Max(start.y, -spec.wheelY + radius + 0.2f); // spawn just above the ground

            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            body.transform.position = start;
            var rb = body.AddComponent<Rigidbody2D>();
            rb.mass = 8f;
            rb.gravityScale = Gravity;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            foreach (var (size, offset) in spec.colliders) AddBox2D(body, size, offset, bodyPhys);

            var rear = BuildWheel(root, body, "Wheel Rear", start, -spec.halfWheelbase, spec.wheelY, radius, tirePhys);
            var front = BuildWheel(root, body, "Wheel Front", start, spec.halfWheelbase, spec.wheelY, radius, tirePhys);

            if (model != null)
            {
                // Line the model's wheels up with the physics wheels, then hand its parts to the physics objects.
                Vector3 mid = (Avg(model.front) + Avg(model.back)) * 0.5f;
                Vector3 target = new Vector3(start.x, start.y + spec.modelWheelY, 0f);
                model.root.transform.position += target - mid;
                // Stock parts live in "Visual Stock" containers so the detailed model can replace them (TruckModelSwap).
                model.body.SetParent(VisualContainer(body.transform, TruckModelSwap.StockName), true);
                foreach (var w in model.back) AttachWheel(w, VisualContainer(rear.transform, TruckModelSwap.StockName), spec.wheelScale);
                foreach (var w in model.front) AttachWheel(w, VisualContainer(front.transform, TruckModelSwap.StockName), spec.wheelScale);
                Object.DestroyImmediate(model.root);

                AddPaintAndReflections(body, model);
                detailed = BuildDetailedTruck(body, rear.transform, front.transform, spec, radius);
                if (detailed != null) spec = FitCargo(spec, detailed);
                var swap = body.AddComponent<TruckModelSwap>();
                swap.roots = new[] { body.transform, rear.transform, front.transform };

                var b = model.body.GetComponentInChildren<Renderer>().bounds;
                Debug.Log($"[Ridgeline] Truck model placed. Body bounds (local): {b.min - body.transform.position} .. {b.max - body.transform.position}, wheel radius {radius:0.000}");
            }
            else
            {
                BoxTruckVisuals(body.transform, paint, glass, trim, headlight);
                BoxWheelVisuals(rear.transform, tire, rim);
                BoxWheelVisuals(front.transform, tire, rim);
            }

            var tc = body.AddComponent<TruckController>();
            tc.wheels = new[] { rear, front };
            tc.centerOfMass = new Vector2(0.1f, spec.wheelY + 0.1f); // stays just above the axles, even with the lift
            // Keep the tuned feel when the wheel size changes: same top speed and same force at the tyre.
            float k = radius / 0.5f;
            tc.maxWheelSpeed = 21f / radius * Mathf.Rad2Deg;
            tc.driveTorque *= k;
            tc.brakeTorque *= k;
            tc.engineBrakeTorque *= k;

            var dmg = body.AddComponent<TruckDamage>();
            dmg.truck = tc;
            if (model != null)
            {
                dmg.bodyMesh = model.body.GetComponentInChildren<MeshFilter>();
                dmg.bodyRenderer = model.body.GetComponentInChildren<Renderer>();
                dmg.enginePoint = new Vector3(1.4f, 0.25f, 0f);
                dmg.maxDent = 0.4f;
                dmg.dentRadius = 0.75f;
                dmg.dentPerDamage = 0.02f;
                dmg.cleanLandingFactor = 0f;
                if (detailed != null)
                {
                    dmg.extraMeshes = detailed.paintMeshes.ToArray();
                    dmg.extraRenderers = detailed.paintRenderers.ToArray();
                }
            }
            else dmg.enginePoint = new Vector3(1.3f, 0.3f, 0f);
            return tc;
        }

        // The truck and its cargo are drawn on this built-in layer so the truck's own reflection probe ignores them.
        const int TruckVisualLayer = 1; // "TransparentFX"

        static void SetLayer(Transform root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Glossy paint variant of the pickup body plus a reflection probe that travels with it.</summary>
        static void AddPaintAndReflections(GameObject body, TruckModel model)
        {
            SetLayer(model.body, TruckVisualLayer);
            foreach (var w in model.front) SetLayer(w, TruckVisualLayer);
            foreach (var w in model.back) SetLayer(w, TruckVisualLayer);

            var renderers = model.body.GetComponentsInChildren<Renderer>();
            var plain = renderers.Select(r => r.sharedMaterial).ToArray();
            EnsureFolder(MatDir, "HD");
            var glossy = plain.Select(src =>
            {
                if (src == null) return null;
                string path = $"{MatDir}/HD/Truck_{src.name}_Gloss.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(src);
                    AssetDatabase.CreateAsset(m, path);
                }
                else m.CopyPropertiesFromMaterial(src);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.78f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.3f);
                if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                EditorUtility.SetDirty(m);
                return m;
            }).ToArray();

            var probeGO = new GameObject("Reflection Probe");
            probeGO.transform.SetParent(body.transform, false);
            probeGO.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var probe = probeGO.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.EveryFrame;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(60f, 30f, 60f);
            probe.hdr = true;
            probe.importance = 2;
            probe.nearClipPlane = 0.5f;
            probe.farClipPlane = 150f;
            probe.shadowDistance = 25f;
            probe.cullingMask = ~(1 << TruckVisualLayer);

            var paint = body.AddComponent<TruckPaint>();
            paint.bodyRenderers = renderers;
            paint.plain = plain;
            paint.glossy = glossy;
            paint.probe = probe;
        }

        static Transform VisualContainer(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ================= Detailed truck (Graphics: High and Ultra) =================

        const string DetailedPrefabPath = "Assets/Pickup/Prefabs/PickUp_Mate.prefab";
        const string DetailedModelPath = "Assets/Pickup/FBX/PickUp.FBX";
        const string DetailedTexDir = "Assets/Pickup/Textures/";
        /// <summary>Paint colour of the detailed truck (its body texture is neutral, the colour comes from here).</summary>
        static readonly Color DetailedPaint = new Color(0.20f, 0.47f, 0.22f);

        class DetailedTruck
        {
            public readonly List<MeshFilter> paintMeshes = new List<MeshFilter>();
            public readonly List<Renderer> paintRenderers = new List<Renderer>();
            public float bedRearX = float.NegativeInfinity, bedFrontX = float.PositiveInfinity; // bed outer ends, body-local x
        }

        /// <summary>
        /// Crate slots that fit inside both trucks' beds (they share the physics crates): the overlap of the stock bed
        /// (tailgate to cab) and the detailed model's bed, split into three evenly spaced crates.
        /// </summary>
        static TruckSpec FitCargo(TruckSpec s, DetailedTruck d)
        {
            const float stockRear = -2.09f, stockFront = -0.44f; // tailgate inner face, back of the cab (colliders)
            const float gap = 0.03f;
            float lo = Mathf.Max(stockRear, d.bedRearX + 0.09f);   // inside the tailgate
            float hi = Mathf.Min(stockFront, d.bedFrontX - 0.06f); // clear of the cab wall
            float size = Mathf.Min(s.crateSize, (hi - lo - 4f * gap) / 3f);
            var fit = new TruckSpec
            {
                halfWheelbase = s.halfWheelbase, wheelY = s.wheelY, wheelRadius = s.wheelRadius, bedFloorY = s.bedFloorY,
                modelWheelY = s.modelWheelY, wheelScale = s.wheelScale, colliders = s.colliders, cargoArea = s.cargoArea,
                crateSize = size,
                crateSlotsX = new[] { 0, 1, 2 }.Select(i => lo + gap + size * 0.5f + i * (size + gap)).ToArray(),
            };
            Debug.Log($"[Ridgeline] Cargo fitted to both beds: {lo:0.00}..{hi:0.00} m, crates {size:0.00} m at " +
                      string.Join(", ", fit.crateSlotsX.Select(x => x.ToString("0.00"))));
            return fit;
        }

        static readonly string[] RunningGear = { "Arm", "Shock", "Spring", "Hub", "Break", "Brake", "Axle", "Stretcher", "TieRod", "SteeringRack", "Cardan", "Shank" };

        /// <summary>
        /// Adds the detailed pickup (Assets/Pickup) in "Visual Detailed" containers: turned to face +X, scaled to the
        /// physics wheelbase, the bed floor lined up with the cargo floor, tyres moved onto and sized to the physics
        /// wheels, and the suspension parts lowered by the same lift. Null if the model isn't in the project.
        /// </summary>
        static DetailedTruck BuildDetailedTruck(GameObject body, Transform rearWheel, Transform frontWheel, TruckSpec spec, float physicsRadius)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DetailedPrefabPath) == null)
            {
                Debug.Log("[Ridgeline] No detailed truck at " + DetailedPrefabPath + "; High and Ultra use the stock truck.");
                return null;
            }
            if (AssetImporter.GetAtPath(DetailedModelPath) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true; // dents
                mi.SaveAndReimport();
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DetailedPrefabPath);
            var mats = DetailedMaterials();

            var go = Object.Instantiate(prefab);
            go.transform.position = Vector3.zero;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);

            var wheels = new List<Transform>();
            Transform nose = null, hood = null, engine = null, bed = null, mainBody = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Wheel") && t.GetComponent<Renderer>() != null) wheels.Add(t);
                else if (t.name == "FrontBumper") nose = t;
                else if (t.name == "HOOD") hood = t;
                else if (t.name == "Engine") engine = t;
                else if (t.name == "Body2") bed = t;
                else if (t.name == "Body") mainBody = t;
            }
            // The engine mesh spans most of the truck, so the bumper (or hood) marks the front more reliably.
            nose = nose != null ? nose : hood != null ? hood : engine;
            if (wheels.Count < 4 || nose == null || mainBody == null)
            {
                Debug.LogWarning($"[Ridgeline] Detailed truck: expected 4 wheels, FrontBumper and Body (found {wheels.Count} wheels). Using the stock truck.");
                Object.DestroyImmediate(go);
                return null;
            }

            Vector3 Centre(Transform t) => t.GetComponent<Renderer>().bounds.center;
            Vector3 AvgCentre(IEnumerable<Transform> ts) { var v = Vector3.zero; int n = 0; foreach (var t in ts) { v += Centre(t); n++; } return v / n; }

            // Front wheels are the pair nearer the front bumper, along whichever horizontal axis the wheels spread most.
            Vector3 all = AvgCentre(wheels);
            float spreadX = wheels.Max(w => Centre(w).x) - wheels.Min(w => Centre(w).x);
            float spreadZ = wheels.Max(w => Centre(w).z) - wheels.Min(w => Centre(w).z);
            Vector3 axis = spreadX > spreadZ ? Vector3.right : Vector3.forward;
            if (Vector3.Dot(Centre(nose) - all, axis) < 0f) axis = -axis;
            var ordered = wheels.OrderByDescending(w => Vector3.Dot(Centre(w), axis)).ToList();
            var front = ordered.Take(2).ToList();
            var back = ordered.Skip(2).Take(2).ToList();

            Vector3 fwd = AvgCentre(front) - AvgCentre(back);
            fwd.y = 0f;
            go.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(fwd, Vector3.right, Vector3.up), Vector3.up) * go.transform.rotation;
            go.transform.localScale *= spec.halfWheelbase * 2f / fwd.magnitude;

            // Bed floor on the cargo floor, wheelbase centred on the body.
            Vector3 mid = (AvgCentre(front) + AvgCentre(back)) * 0.5f;
            float bedBottom = (bed != null ? bed : mainBody).GetComponent<Renderer>().bounds.min.y;
            Vector3 bodyPos = body.transform.position;
            go.transform.position += new Vector3(bodyPos.x - mid.x, bodyPos.y + spec.bedFloorY - 0.04f - bedBottom, bodyPos.z - mid.z);

            mid = (AvgCentre(front) + AvgCentre(back)) * 0.5f;
            float lift = (mid.y - bodyPos.y) - spec.wheelY;   // how far the model's own axles sit above the physics axles
            float tyreRadius = wheels[0].GetComponent<Renderer>().bounds.extents.y;
            float tyreScale = physicsRadius / Mathf.Max(0.01f, tyreRadius);

            var bodyVis = VisualContainer(body.transform, TruckModelSwap.DetailedName);
            var rearVis = VisualContainer(rearWheel, TruckModelSwap.DetailedName);
            var frontVis = VisualContainer(frontWheel, TruckModelSwap.DetailedName);

            // Everything except the tyres goes on the body; suspension parts drop with the lift kit.
            var parts = mainBody.parent.Cast<Transform>().Where(t => !wheels.Contains(t)).ToList();
            foreach (var t in parts)
            {
                t.SetParent(bodyVis, true);
                if (RunningGear.Any(g => t.name.Contains(g))) t.position -= new Vector3(0f, lift, 0f);
            }
            foreach (var w in wheels)
            {
                var target = front.Contains(w) ? frontVis : rearVis;
                w.SetParent(target, true);
                w.localScale *= tyreScale;
                Vector3 c = Centre(w);
                w.position += new Vector3(target.position.x - c.x, target.position.y - c.y, 0f);
            }
            Object.DestroyImmediate(go);

            var result = new DetailedTruck();
            foreach (var vis in new[] { bodyVis, rearVis, frontVis })
            {
                SetLayer(vis, TruckVisualLayer);
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                {
                    var slots = r.sharedMaterials;
                    bool paint = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string n = slots[i] != null ? slots[i].name : "";
                        string key = n.Contains("Window") ? "Glass" : n.Contains("Wheel") ? "Wheel" : n.Contains("Light") ? "Lights"
                                   : n.Contains("Floor") ? "Interior" : n.Contains("Frame") ? "Frame"
                                   : n.Contains("Mate") || n.Contains("Metallic") || n.Contains("Damaged") ? "Body" : "Frame";
                        slots[i] = mats[key];
                        paint |= key == "Body";
                    }
                    r.sharedMaterials = slots;
                    if (paint && vis == bodyVis && r.TryGetComponent<MeshFilter>(out var mf))
                    {
                        result.paintMeshes.Add(mf);
                        result.paintRenderers.Add(r);
                    }
                }
            }
            if (bed != null)
            {
                var bb = bed.GetComponent<Renderer>().bounds;
                result.bedRearX = bb.min.x - bodyPos.x;
                result.bedFrontX = bb.max.x - bodyPos.x;
            }
            Debug.Log($"[Ridgeline] Detailed truck placed: bed {result.bedRearX:0.00}..{result.bedFrontX:0.00} m, lift {lift:0.00} m, tyres x{tyreScale:0.00}, {result.paintMeshes.Count} paint panels.");
            return result;
        }

        static Dictionary<string, Material> DetailedMaterials()
        {
            EnsureFolder(MatDir, "HD");
            string body = DetailedTexDir + "Body/2048/Metallic/Metallic_2048_";
            string frame = DetailedTexDir + "Frame/2048/FrameTextures_Dirt_2048/Frame_Dirt_2048_";
            string wheel = DetailedTexDir + "Wheel/Wheel_Dirt/Wheel_Dirt_";
            string lights = DetailedTexDir + "Lights/Lights/Lights_";
            return new Dictionary<string, Material>
            {
                ["Body"] = TexturedLit("Truck_HD_Body", body + "AlbedoTransparency.png", body + "MetallicSmoothness.png", body + "Normal.png", DetailedPaint),
                ["Frame"] = TexturedLit("Truck_HD_Frame", frame + "AlbedoTransparency.png", frame + "MetallicSmoothness.png", frame + "Normal.png", Color.white),
                ["Wheel"] = TexturedLit("Truck_HD_Wheel", wheel + "AlbedoTransparency.png", wheel + "MetallicSmoothness.png", wheel + "Normal.png", Color.white),
                ["Lights"] = TexturedLit("Truck_HD_Lights", lights + "AlbedoTransparency.png", lights + "MetallicSmoothness.png", lights + "Normal.png", Color.white),
                ["Interior"] = Mat("HD/Truck_HD_Interior", new Color(0.08f, 0.08f, 0.1f), 0.3f),
                ["Glass"] = GlassMat("HD/Truck_HD_Glass", new Color(0.05f, 0.07f, 0.09f, 0.6f)),
            };
        }

        /// <summary>URP Lit with albedo, metallic (R) + smoothness (A) and normal maps, tinted by color.</summary>
        static Material TexturedLit(string name, string albedo, string metallicSmoothness, string normal, Color color)
        {
            var m = Mat("HD/" + name, color, 1f, 1f);
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
            if (a == null) Debug.LogWarning("[Ridgeline] Missing texture " + albedo);
            m.SetTexture("_BaseMap", a);
            if (ImportAs(metallicSmoothness, TextureImporterType.Default, false) is Texture2D ms)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SmoothnessTextureChannel", 0f); // smoothness from the metallic map's alpha
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            if (ImportAs(normal, TextureImporterType.NormalMap, false) is Texture2D n)
            {
                m.SetTexture("_BumpMap", n);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Loads a texture, fixing its import type (normal map) and colour space (data maps are linear).</summary>
        static Texture2D ImportAs(string path, TextureImporterType type, bool srgb)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
            if (ti.textureType != type || ti.sRGBTexture != srgb)
            {
                ti.textureType = type;
                ti.sRGBTexture = srgb;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material GlassMat(string name, Color color)
        {
            var m = Mat(name, color, 0.95f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Moves a model wheel onto its physics wheel (centred on the axle) and enlarges it.</summary>
        static void AttachWheel(Transform w, Transform physicsWheel, float scale)
        {
            w.SetParent(physicsWheel, true);
            w.localPosition = new Vector3(0f, 0f, w.localPosition.z);
            w.localScale *= scale;
        }

        static void BoxTruckVisuals(Transform t, Material paint, Material glass, Material trim, Material headlight)
        {
            Box("Chassis", t, new Vector3(0f, 0f, 0f), new Vector3(3.4f, 0.5f, 1.7f), paint);
            Box("Cab", t, new Vector3(1.0f, 0.7f, 0f), new Vector3(1.2f, 0.9f, 1.6f), paint);
            Box("Windows", t, new Vector3(1.08f, 0.84f, 0f), new Vector3(0.85f, 0.42f, 1.64f), glass);
            Box("Windshield", t, new Vector3(1.58f, 0.82f, 0f), new Vector3(0.06f, 0.42f, 1.4f), glass);
            Box("Bed Side Near", t, new Vector3(-0.65f, 0.4f, -0.82f), new Vector3(2.1f, 0.3f, 0.08f), paint);
            Box("Bed Side Far", t, new Vector3(-0.65f, 0.4f, 0.82f), new Vector3(2.1f, 0.3f, 0.08f), paint);
            Box("Tailgate", t, new Vector3(-1.64f, 0.45f, 0f), new Vector3(0.12f, 0.4f, 1.7f), paint);
            Box("Bumper Front", t, new Vector3(1.74f, -0.08f, 0f), new Vector3(0.14f, 0.3f, 1.8f), trim);
            Box("Bumper Rear", t, new Vector3(-1.74f, -0.08f, 0f), new Vector3(0.14f, 0.3f, 1.8f), trim);
            Box("Headlight Near", t, new Vector3(1.72f, 0.14f, -0.6f), new Vector3(0.06f, 0.14f, 0.3f), headlight);
            Box("Headlight Far", t, new Vector3(1.72f, 0.14f, 0.6f), new Vector3(0.06f, 0.14f, 0.3f), headlight);
        }

        static void BoxWheelVisuals(Transform wheel, Material tire, Material rim)
        {
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                float outward = Mathf.Sign(z);
                Cyl("Tire", wheel, new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f), new Vector3(1f, 0.17f, 1f), tire);
                Cyl("Rim", wheel, new Vector3(0f, 0f, z + outward * 0.03f), new Vector3(90f, 0f, 0f), new Vector3(0.58f, 0.16f, 0.58f), rim);
                Box("Spoke", wheel, new Vector3(0f, 0f, z + outward * 0.2f), new Vector3(0.5f, 0.1f, 0.04f), rim);
            }
        }

        static WheelContact BuildWheel(Transform root, GameObject body, string name, Vector2 start,
            float x, float y, float radius, PhysicsMaterial2D tirePhys)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = start + new Vector2(x, y);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.mass = 1f;
            rb.gravityScale = Gravity;
            rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var cc = go.AddComponent<CircleCollider2D>();
            cc.radius = radius;
            cc.sharedMaterial = tirePhys;

            var joint = body.AddComponent<WheelJoint2D>();
            joint.connectedBody = rb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = new Vector2(x, y);
            joint.connectedAnchor = Vector2.zero;
            joint.enableCollision = false;
            joint.useMotor = false;
            joint.suspension = new JointSuspension2D { angle = 90f, frequency = 4.5f, dampingRatio = 0.6f };

            return go.AddComponent<WheelContact>();
        }

        static CargoCrate[] BuildCargo(Transform truckBody, TruckSpec spec, Material mat, Material strap, PhysicsMaterial2D phys)
        {
            float size = spec.crateSize;
            var root = new GameObject("Cargo").transform;
            float[] xs = spec.crateSlotsX;
            var list = new List<CargoCrate>();
            for (int i = 0; i < xs.Length; i++)
            {
                var go = new GameObject($"Crate {i + 1}");
                go.transform.SetParent(root, false);
                go.transform.position = (Vector2)truckBody.position + new Vector2(xs[i], spec.bedFloorY + size * 0.5f + 0.01f);
                var rb = go.AddComponent<Rigidbody2D>();
                rb.mass = 0.35f;
                rb.gravityScale = 2.1f;      // a little heavier than the world so crates settle instead of floating out
                rb.linearDamping = 0.2f;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(size, size);
                bc.sharedMaterial = phys;
                Box("Visual", go.transform, Vector3.zero, new Vector3(size, size, 1.0f), mat);
                Box("Strap", go.transform, Vector3.zero, new Vector3(0.1f, size + 0.02f, 1.02f), strap);
                Box("Band", go.transform, Vector3.zero, new Vector3(size + 0.02f, 0.08f, 1.02f), strap);
                foreach (Transform child in go.transform) child.gameObject.layer = TruckVisualLayer;
                var snd = go.AddComponent<ImpactSound>();
                snd.clips = sWoodKnocks;
                snd.minSpeed = 0.9f;
                snd.fullVolumeSpeed = 5f;
                snd.volume = 0.55f;
                snd.cooldown = 0.06f;
                snd.pitchRange = new Vector2(0.9f, 1.15f);
                list.Add(go.AddComponent<CargoCrate>());
            }
            return list.ToArray();
        }

        // ================= Checkpoints, finish =================

        static GameObject CheckpointObject(Material pole, Material flag)
        {
            var go = new GameObject("Checkpoint");
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1f, 14f);
            bc.offset = new Vector2(0f, 6f);
            var cp = go.AddComponent<Checkpoint>();
            Cyl("Pole", go.transform, new Vector3(0f, 1.75f, 2.2f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), pole);
            var f = Box("Flag", go.transform, new Vector3(0.45f, 3.1f, 2.2f), new Vector3(0.8f, 0.5f, 0.04f), flag);
            cp.flag = f.GetComponent<Renderer>();
            return go;
        }

        static GameObject FinishObject(Material pole, Material banner)
        {
            var go = new GameObject("Finish");
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1f, 14f);
            bc.offset = new Vector2(0f, 6f);
            go.AddComponent<FinishLine>();
            Cyl("Pole Near", go.transform, new Vector3(0f, 2.2f, -2.6f), Vector3.zero, new Vector3(0.15f, 2.2f, 0.15f), pole);
            Cyl("Pole Far", go.transform, new Vector3(0f, 2.2f, 2.6f), Vector3.zero, new Vector3(0.15f, 2.2f, 0.15f), pole);
            Box("Banner", go.transform, new Vector3(0f, 4.1f, 0f), new Vector3(0.25f, 0.7f, 5.4f), banner);
            return go;
        }

        // ================= HUD =================

        static RaceHud BuildHud()
        {
            var go = new GameObject("HUD");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // The HUD lays itself out from code (RaceHud.Build) in the title-art style.
            var hud = go.AddComponent<RaceHud>();
            return hud;
        }

        static Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = align;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        // ================= Helpers =================

        static void AddBox2D(GameObject go, Vector2 size, Vector2 offset, PhysicsMaterial2D mat)
        {
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = size;
            bc.offset = offset;
            bc.sharedMaterial = mat;
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Cyl(string name, Transform parent, Vector3 localPos, Vector3 euler, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Material Mat(string name, Color color, float smoothness = 0.15f, float metallic = 0f)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var rp = GraphicsSettings.currentRenderPipeline;
                var baseMat = rp != null ? rp.defaultMaterial : null;
                if (baseMat == null)
                    throw new Exception("[Ridgeline] No URP default material. Check Project Settings > Graphics has the URP asset assigned.");
                m = new Material(baseMat);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Lit material with a small generated pattern texture (checkers, stripes), tiled.</summary>
        static Material PatternMat(string name, int w, int h, Func<int, int, Color32> pixel, Vector2 tiling, float smoothness)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
            if (!AssetDatabase.IsValidFolder(TextureForge.Dir)) AssetDatabase.CreateFolder("Assets/Textures", "Generated");
            string texPath = $"{TextureForge.Dir}/{name}.png";
            if (!File.Exists(texPath))
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
                tex.SetPixels32(px);
                tex.Apply();
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            var m = Mat(name, Color.white, smoothness);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.mainTextureScale = tiling;
            EditorUtility.SetDirty(m);
            return m;
        }

        static PhysicsMaterial2D Phys(string name, float friction, float bounciness)
        {
            string path = $"{PhysDir}/{name}.physicsMaterial2D";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (m == null)
            {
                m = new PhysicsMaterial2D(name);
                AssetDatabase.CreateAsset(m, path);
            }
            m.friction = friction;
            m.bounciness = bounciness;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
