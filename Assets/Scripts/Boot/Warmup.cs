using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ridgeline
{
    /// <summary>
    /// Renders every prop, obstacle and material the game can use once, off screen, so shaders are
    /// compiled and textures uploaded before play. Without this, objects can pop in untextured the
    /// first time a theme or graphics setting shows them.
    /// </summary>
    public static class Warmup
    {
        const int PerBatch = 16;
        static readonly Vector3 Origin = new Vector3(0f, -2000f, 0f);

        public static IEnumerator Run(LevelKit kit, Action<float> progress)
        {
            if (kit == null) { progress?.Invoke(1f); yield break; }

            // Everything to show: models and prefabs, then materials on simple quads.
            var objects = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            void AddObj(GameObject g) { if (g != null && seen.Add(g)) objects.Add(g); }
            void AddObjs(IEnumerable<GameObject> gs) { if (gs != null) foreach (var g in gs) AddObj(g); }

            var materials = new List<Material>();
            var seenMat = new HashSet<Material>();
            void AddMat(Material m) { if (m != null && seenMat.Add(m)) materials.Add(m); }
            void AddMats(IEnumerable<Material> ms) { if (ms != null) foreach (var m in ms) AddMat(m); }

            AddObj(kit.logPrefab); AddObj(kit.checkpointPrefab); AddObj(kit.finishPrefab); AddObj(kit.logStack);
            AddObjs(kit.warmupObjects);
            AddMats(kit.flatMaterials); AddMats(kit.hdMaterials); AddMats(kit.warmupMaterials);
            if (kit.themes != null)
                foreach (var t in kit.themes)
                {
                    if (t == null) continue;
                    AddObj(t.obstaclePrefab);
                    if (t.scenery != null) foreach (var s in t.scenery) if (s != null) AddObjs(s.prefabs);
                    AddMats(new[] { t.groundTop, t.road, t.slipperyRoad, t.cliff, t.hills, t.hillsSide, t.mountains });
                    AddMats(t.neonMaterials);
                }

            // Off-screen stage: camera, lights (main light with shadows + a point light for extra-light variants).
            var root = new GameObject("Warmup Stage");
            root.transform.position = Origin;
            var rt = new RenderTexture(256, 256, 24) { name = "Warmup RT" };
            var camGO = new GameObject("Warmup Camera");
            camGO.transform.SetParent(root.transform, false);
            camGO.transform.localPosition = new Vector3(0f, 0f, -9f);
            var cam = camGO.AddComponent<Camera>();
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 60f;
            cam.farClipPlane = 50f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var sunGO = new GameObject("Warmup Sun");
            sunGO.transform.SetParent(root.transform, false);
            sunGO.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            var pointGO = new GameObject("Warmup Point");
            pointGO.transform.SetParent(root.transform, false);
            pointGO.transform.localPosition = new Vector3(0f, 1f, -3f);
            var point = pointGO.AddComponent<Light>();
            point.type = LightType.Point;
            point.range = 12f;

            var quadMesh = BuildQuad();
            int total = objects.Count + materials.Count, done = 0;

            for (int start = 0; start < total; start += PerBatch)
            {
                var batch = new GameObject("Batch");
                batch.transform.SetParent(root.transform, false);
                int count = Mathf.Min(PerBatch, total - start);
                for (int k = 0; k < count; k++)
                {
                    int i = start + k;
                    var cell = new Vector3((k % 4 - 1.5f) * 2.2f, (k / 4 - 1.5f) * 2.2f, 0f);
                    if (i < objects.Count)
                    {
                        var go = UnityEngine.Object.Instantiate(objects[i], batch.transform);
                        foreach (var c in go.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
                        foreach (var rb in go.GetComponentsInChildren<Rigidbody2D>(true)) rb.simulated = false;
                        foreach (var au in go.GetComponentsInChildren<AudioSource>(true)) au.enabled = false;
                        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                        Fit(go, root.transform.position + cell);
                    }
                    else
                    {
                        var q = new GameObject("Quad");
                        q.transform.SetParent(batch.transform, false);
                        q.transform.position = root.transform.position + cell;
                        q.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                        q.AddComponent<MeshRenderer>().sharedMaterial = materials[i - objects.Count];
                    }
                }
                // Two rendered frames per batch: one to compile, one to settle uploads.
                yield return null;
                yield return null;
                UnityEngine.Object.Destroy(batch);
                done += count;
                progress?.Invoke(done / (float)total);
            }

            cam.targetTexture = null;
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(quadMesh);
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            progress?.Invoke(1f);
        }

        static void Fit(GameObject go, Vector3 center)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { go.transform.position = center; return; }
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (size > 0.001f) go.transform.localScale *= 1.8f / size;
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += center - b.center;
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "Warmup Quad" };
            m.vertices = new[] { new Vector3(-0.9f, -0.9f, 0f), new Vector3(0.9f, -0.9f, 0f), new Vector3(-0.9f, 0.9f, 0f), new Vector3(0.9f, 0.9f, 0f) };
            m.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }
    }
}
