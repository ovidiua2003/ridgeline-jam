using System;
using System.Collections.Generic;
using System.IO;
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
        const string ScenePath = "Assets/Scenes/TestTrack.unity";
        const string MatDir = "Assets/Materials";
        const string PhysDir = "Assets/Physics";
        const float Gravity = 1.6f;

        // Key x positions of the level
        const float GapSmallStart = 88f, GapSmallEnd = 96f;
        const float RavineStart = 301f, RavineEnd = 319f;
        const float FinishX = 360f, TrackEnd = 410f, TrackStart = -20f;

        [MenuItem("Ridgeline/Build Test Track")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Ridgeline", "Exit Play mode first.", "OK");
                return;
            }
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Ridgeline", "Rebuild TestTrack? Manual changes to that scene will be replaced.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Physics");
            EnsureFolder("Assets", "Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- Materials ----------
            var mGround = Mat("Ground_Top", new Color(0.47f, 0.44f, 0.27f));
            var mCliff = Mat("Ground_Cliff", new Color(0.38f, 0.31f, 0.25f));
            var mMud = Mat("Mud_Top", new Color(0.26f, 0.19f, 0.13f), 0.65f);
            var mHills = Mat("BG_Hills", new Color(0.36f, 0.42f, 0.30f));
            var mHillsSide = Mat("BG_HillsSide", new Color(0.30f, 0.34f, 0.27f));
            var mMountains = Mat("BG_Mountains", new Color(0.46f, 0.50f, 0.58f));
            var mPaint = Mat("Truck_Paint", new Color(0.62f, 0.12f, 0.10f), 0.6f, 0.25f);
            var mGlass = Mat("Truck_Glass", new Color(0.10f, 0.13f, 0.16f), 0.9f);
            var mTrim = Mat("Truck_Trim", new Color(0.12f, 0.12f, 0.12f), 0.3f);
            var mTire = Mat("Tire", new Color(0.07f, 0.07f, 0.07f), 0.1f);
            var mRim = Mat("Rim", new Color(0.75f, 0.75f, 0.75f), 0.7f, 0.8f);
            var mLight = Mat("Headlight", new Color(1f, 0.95f, 0.8f), 0.9f);
            var mCrate = Mat("Crate_Wood", new Color(0.95f, 0.62f, 0.18f), 0.25f);   // bright so cargo reads at a glance
            var mStrap = Mat("Crate_Strap", new Color(0.15f, 0.25f, 0.55f), 0.3f);
            var mLog = Mat("Log", new Color(0.40f, 0.28f, 0.18f), 0.15f);
            var mPole = Mat("Pole", new Color(0.85f, 0.85f, 0.85f), 0.4f);
            var mFlag = Mat("Flag_Checkpoint", new Color(1f, 0.78f, 0.1f), 0.3f);
            var mFinish = Mat("Flag_Finish", new Color(0.95f, 0.95f, 0.95f), 0.3f);

            // ---------- Physics materials ----------
            var pGround = Phys("Ground", 1.0f, 0f);
            var pMud = Phys("Mud", 0.35f, 0f);
            var pTire = Phys("Tire", 1.3f, 0.05f);
            var pBody = Phys("Body", 0.4f, 0.05f);
            var pCrate = Phys("Crate", 1.0f, 0f);
            var pWood = Phys("Wood", 0.6f, 0.05f);

            // ---------- Audio clips & particle material ----------
            sLogHits = Clips("wood_log_hit_", 3);
            sWoodKnocks = Clips("wood_knock_", 4);
            var mParticle = ParticleMat("Particle_Soft");
            new GameObject("Audio").AddComponent<SfxPlayer>();

            // ---------- Environment ----------
            var sunGO = new GameObject("Sun (golden hour)");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.85f, 0.68f);
            sun.intensity = 1.8f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
            RenderSettings.sun = sun;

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

            // ---------- Level ----------
            var level = new GameObject("Level").transform;
            Strip("Ground A (start, hills, kicker)", level, Sample(TrackStart, GapSmallStart), mGround, mCliff, pGround);
            Strip("Ground B (landing, bumps, logs)", level, Sample(GapSmallEnd, 185f), mGround, mCliff, pGround);
            Strip("Mud climb", level, Sample(185f, 210f), mMud, mCliff, pMud);
            Strip("Ground C (big climb, summit, kicker)", level, Sample(210f, RavineStart), mGround, mCliff, pGround);
            Strip("Ground D (landing, finish)", level, Sample(RavineEnd, TrackEnd), mGround, mCliff, pGround);

            var bg = new GameObject("Background").transform;
            var hills = Strip("Hills", bg, Sample(-80f, 500f, 2f, x => 7f + 5f * Mathf.Sin(x / 23f) + 2.5f * Mathf.Sin(x / 7.3f + 1f)),
                mHills, mHillsSide, null, false, 4f, -60f);
            hills.transform.position = new Vector3(0f, -4f, 40f);
            var mountains = Strip("Mountains", bg, Sample(-250f, 700f, 3f, x => 28f + 16f * Mathf.Sin(x / 41f) + 6f * Mathf.Sin(x / 13f + 2f)),
                mMountains, mMountains, null, false, 4f, -80f);
            mountains.transform.position = new Vector3(0f, -8f, 130f);

            Wall("Start Wall", level, TrackStart - 0.5f);
            Wall("End Wall", level, TrackEnd + 0.5f);

            // Loose logs to plough through
            var logs = new GameObject("Logs").transform;
            Log(logs, new Vector2(172.0f, 0.31f), mLog, pWood);
            Log(logs, new Vector2(172.65f, 0.31f), mLog, pWood);
            Log(logs, new Vector2(172.33f, 0.88f), mLog, pWood);

            // ---------- Truck ----------
            var truck = BuildTruck(new Vector2(0f, 1.6f), mPaint, mGlass, mTrim, mTire, mRim, mLight, pTire, pBody);
            var crates = BuildCargo(truck.transform, mCrate, mStrap, pCrate);
            AddTruckAudioAndFx(truck, mParticle);

            // ---------- Checkpoints & finish ----------
            var cps = new GameObject("Checkpoints").transform;
            MakeCheckpoint(cps, 1, 40f, mPole, mFlag);
            MakeCheckpoint(cps, 2, 165f, mPole, mFlag);
            MakeCheckpoint(cps, 3, 256f, mPole, mFlag);
            MakeFinish(FinishX, mPole, mFinish);

            // ---------- Camera ----------
            var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            camGO.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rig = camGO.AddComponent<CameraRig>();
            rig.target = truck;
            // Place the camera at its gameplay angle so the Scene/Game view matches Play mode.
            var camRot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            var camFocus = (Vector3)(truck.transform.position) + (Vector3)rig.framingOffset;
            camGO.transform.SetPositionAndRotation(camFocus - camRot * Vector3.forward * rig.baseDistance, camRot);

            // ---------- HUD & race ----------
            var hud = BuildHud();
            var raceGO = new GameObject("Race");
            var race = raceGO.AddComponent<RaceManager>();
            race.truck = truck;
            race.cameraRig = rig;
            race.hud = hud;
            race.crates = crates;
            race.checkpointClip = Clip("chime_checkpoint");
            race.cleanLandingClip = Clip("chime_clean");
            race.flipClip = Clip("chime_flip");
            race.cargoLostClip = Clip("crate_smash");
            race.finishClip = Clip("finish_jingle");

            var ghostGO = new GameObject("Ghost");
            var ghost = ghostGO.AddComponent<GhostPlayer>();
            ghost.ghostMaterial = GhostMat();
            ghost.source = truck;
            race.ghost = ghost;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = truck.gameObject;
            Debug.Log("[Ridgeline] Test track built at " + ScenePath + ". Press Play, hold W / ↑ to drive, A / D to tilt.");
        }

        // ================= Level profile =================

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Ground height along the level. Gaps return NaN.</summary>
        public static float H(float x)
        {
            if (x < 10f) return 0f;
            if (x < 70f) return 2.5f * (1f - Mathf.Cos(2f * Mathf.PI * (x - 10f) / 30f)) * 0.5f;   // two rolling hills
            if (x < 80f) return 0f;
            if (x <= GapSmallStart) { float t = (x - 80f) / 8f; return 2.2f * t * t; }             // small kicker
            if (x < GapSmallEnd) return float.NaN;                                                // small gap
            if (x < 108f) { float t = (x - GapSmallEnd) / 12f; return 1.4f * (1f - t) * (1f - t); } // downhill landing
            if (x < 114f) return 0f;
            if (x < 162f) { float s = Mathf.Sin(Mathf.PI * (x - 114f) / 6f); return 0.7f * s * s; } // rhythm bumps
            if (x < 185f) return 0f;                                                              // log pile
            if (x <= 210f) return 3.5f * Smooth((x - 185f) / 25f);                                // mud climb
            if (x < 220f) return 3.5f;
            if (x < 250f) return 3.5f + 10.5f * Smooth((x - 220f) / 30f);                         // big climb
            if (x < 262f) return 14f;                                                             // summit
            if (x < 292f) return 14f - 10f * Smooth((x - 262f) / 30f);                            // descent
            if (x <= RavineStart) { float t = (x - 292f) / (RavineStart - 292f); return 4f + 2.5f * t * t; } // ravine kicker
            if (x < RavineEnd) return float.NaN;                                                  // ravine
            if (x < 343f) { float t = (x - RavineEnd) / 24f; return -1f + 4f * (1f - t) * (1f - t); } // landing slope
            return -1f;                                                                           // finish straight
        }

        static List<Vector2> Sample(float x0, float x1, float step = 0.5f, Func<float, float> f = null)
        {
            f ??= H;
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

        static void Wall(string name, Transform parent, float x)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 20f, 0f);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(1f, 60f);
        }

        static void Log(Transform parent, Vector2 pos, Material mat, PhysicsMaterial2D phys)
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
            Cyl("Visual", go.transform, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.6f, 1.5f, 0.6f), mat);
            var snd = go.AddComponent<ImpactSound>();
            snd.clips = sLogHits;
            snd.minSpeed = 0.8f;
            snd.fullVolumeSpeed = 7f;
            snd.volume = 0.9f;
            snd.pitchRange = new Vector2(0.85f, 1.1f);
        }

        // ================= Audio & effects =================

        static AudioClip[] sLogHits, sWoodKnocks;

        static void AddTruckAudioAndFx(TruckController truck, Material particleMat)
        {
            var ta = truck.gameObject.AddComponent<TruckAudio>();
            ta.engine = LoopSource(truck.transform, "Engine Audio", Clip("engine_loop"));
            ta.engineFilter = ta.engine.gameObject.AddComponent<AudioLowPassFilter>();
            ta.tires = LoopSource(truck.transform, "Tires Audio", Clip("tires_loop"));
            ta.wind = LoopSource(truck.transform, "Wind Audio", Clip("wind_loop"));
            ta.landingClips = Clips("land_thump_", 3);
            ta.bodyHitClips = Clips("metal_hit_", 3);

            var fxRoot = new GameObject("Truck FX").transform;
            fxRoot.SetParent(truck.transform.parent, false);
            var fx = truck.gameObject.AddComponent<TruckFx>();
            fx.wheelDust = new[] { MakeDust(fxRoot, "Dust Rear", particleMat), MakeDust(fxRoot, "Dust Front", particleMat) };
            fx.sparks = MakeSparks(fxRoot, particleMat);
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
            if (!EditorUtility.DisplayDialog("Ridgeline", "Delete all saved best times and ghost runs?", "Delete", "Cancel")) return;
            foreach (var s in EditorBuildSettings.scenes)
            {
                string scene = Path.GetFileNameWithoutExtension(s.path);
                PlayerPrefs.DeleteKey("Ridgeline.Best." + scene);
                string ghost = GhostData.PathFor(scene);
                if (File.Exists(ghost)) File.Delete(ghost);
            }
            PlayerPrefs.Save();
            Debug.Log("[Ridgeline] Best times and ghosts cleared.");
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

        static TruckController BuildTruck(Vector2 start, Material paint, Material glass, Material trim, Material tire,
            Material rim, Material headlight, PhysicsMaterial2D tirePhys, PhysicsMaterial2D bodyPhys)
        {
            var root = new GameObject("Truck").transform;

            var body = new GameObject("Body");
            body.transform.SetParent(root, false);
            body.transform.position = start;
            var rb = body.AddComponent<Rigidbody2D>();
            rb.mass = 8f;
            rb.gravityScale = Gravity;
            rb.angularDamping = 0.3f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            AddBox2D(body, new Vector2(3.4f, 0.5f), Vector2.zero, bodyPhys);              // chassis + bed floor
            AddBox2D(body, new Vector2(1.2f, 0.9f), new Vector2(1.0f, 0.7f), bodyPhys);    // cab
            AddBox2D(body, new Vector2(0.12f, 0.5f), new Vector2(-1.64f, 0.5f), bodyPhys);   // tailgate (collider a bit taller than it looks)

            var t = body.transform;
            Box("Chassis", t, new Vector3(0f, 0f, 0f), new Vector3(3.4f, 0.5f, 1.7f), paint);
            Box("Cab", t, new Vector3(1.0f, 0.7f, 0f), new Vector3(1.2f, 0.9f, 1.6f), paint);
            Box("Windows", t, new Vector3(1.08f, 0.84f, 0f), new Vector3(0.85f, 0.42f, 1.64f), glass);
            Box("Windshield", t, new Vector3(1.58f, 0.82f, 0f), new Vector3(0.06f, 0.42f, 1.4f), glass);
            // Low bed walls so the cargo stays visible from the chase camera.
            Box("Bed Side Near", t, new Vector3(-0.65f, 0.4f, -0.82f), new Vector3(2.1f, 0.3f, 0.08f), paint);
            Box("Bed Side Far", t, new Vector3(-0.65f, 0.4f, 0.82f), new Vector3(2.1f, 0.3f, 0.08f), paint);
            Box("Tailgate", t, new Vector3(-1.64f, 0.45f, 0f), new Vector3(0.12f, 0.4f, 1.7f), paint);
            Box("Bumper Front", t, new Vector3(1.74f, -0.08f, 0f), new Vector3(0.14f, 0.3f, 1.8f), trim);
            Box("Bumper Rear", t, new Vector3(-1.74f, -0.08f, 0f), new Vector3(0.14f, 0.3f, 1.8f), trim);
            Box("Headlight Near", t, new Vector3(1.72f, 0.14f, -0.6f), new Vector3(0.06f, 0.14f, 0.3f), headlight);
            Box("Headlight Far", t, new Vector3(1.72f, 0.14f, 0.6f), new Vector3(0.06f, 0.14f, 0.3f), headlight);

            var rear = BuildWheel(root, body, rb, "Wheel Rear", start, -1.15f, tire, rim, tirePhys);
            var front = BuildWheel(root, body, rb, "Wheel Front", start, 1.15f, tire, rim, tirePhys);

            var tc = body.AddComponent<TruckController>();
            tc.wheels = new[] { rear, front };
            return tc;
        }

        static WheelContact BuildWheel(Transform root, GameObject body, Rigidbody2D bodyRb, string name, Vector2 start,
            float x, Material tire, Material rim, PhysicsMaterial2D tirePhys)
        {
            const float y = -0.55f, radius = 0.5f;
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

            foreach (float z in new[] { -0.75f, 0.75f })
            {
                float outward = Mathf.Sign(z);
                Cyl("Tire", go.transform, new Vector3(0f, 0f, z), new Vector3(90f, 0f, 0f), new Vector3(1f, 0.17f, 1f), tire);
                Cyl("Rim", go.transform, new Vector3(0f, 0f, z + outward * 0.03f), new Vector3(90f, 0f, 0f), new Vector3(0.58f, 0.16f, 0.58f), rim);
                Box("Spoke", go.transform, new Vector3(0f, 0f, z + outward * 0.2f), new Vector3(0.5f, 0.1f, 0.04f), rim);
            }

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

        static CargoCrate[] BuildCargo(Transform truckBody, Material mat, Material strap, PhysicsMaterial2D phys)
        {
            const float size = 0.55f;
            var root = new GameObject("Cargo").transform;
            float[] xs = { -1.25f, -0.65f, -0.05f };
            var list = new List<CargoCrate>();
            for (int i = 0; i < xs.Length; i++)
            {
                var go = new GameObject($"Crate {i + 1}");
                go.transform.SetParent(root, false);
                go.transform.position = (Vector2)truckBody.position + new Vector2(xs[i], 0.25f + size * 0.5f + 0.01f);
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

        static void MakeCheckpoint(Transform parent, int order, float x, Material pole, Material flag)
        {
            var go = new GameObject($"Checkpoint {order}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, H(x), 0f);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1f, 14f);
            bc.offset = new Vector2(0f, 6f);
            var cp = go.AddComponent<Checkpoint>();
            cp.order = order;
            Cyl("Pole", go.transform, new Vector3(0f, 1.75f, 2.2f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), pole);
            var f = Box("Flag", go.transform, new Vector3(0.45f, 3.1f, 2.2f), new Vector3(0.8f, 0.5f, 0.04f), flag);
            cp.flag = f.GetComponent<Renderer>();
        }

        static void MakeFinish(float x, Material pole, Material banner)
        {
            var go = new GameObject("Finish");
            go.transform.position = new Vector3(x, H(x), 0f);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(1f, 14f);
            bc.offset = new Vector2(0f, 6f);
            go.AddComponent<FinishLine>();
            Cyl("Pole Near", go.transform, new Vector3(0f, 2.2f, -2.6f), Vector3.zero, new Vector3(0.15f, 2.2f, 0.15f), pole);
            Cyl("Pole Far", go.transform, new Vector3(0f, 2.2f, 2.6f), Vector3.zero, new Vector3(0.15f, 2.2f, 0.15f), pole);
            Box("Banner", go.transform, new Vector3(0f, 4.1f, 0f), new Vector3(0.25f, 0.7f, 5.4f), banner);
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

            var hud = go.AddComponent<RaceHud>();
            hud.timerText = MakeText(go.transform, "Timer", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 90f), 64, TextAnchor.UpperCenter, Color.white);
            hud.cargoText = MakeText(go.transform, "Cargo", new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(500f, 70f), 40, TextAnchor.UpperLeft, Color.white);
            hud.popupText = MakeText(go.transform, "Popup", new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1400f, 120f), 72, TextAnchor.MiddleCenter, Color.white);
            hud.centerText = MakeText(go.transform, "Center", new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1200f, 560f), 48, TextAnchor.MiddleCenter, Color.white);
            MakeText(go.transform, "Controls", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1800f, 50f), 24, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.75f))
                .text = "W / ↑ / RT: gas     S / ↓ / LT: brake & reverse     A D / ← → / stick: tilt     Backspace / Y: checkpoint     R / Start: restart     G / Back: ghost";
            hud.popupText.enabled = false;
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

        static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
