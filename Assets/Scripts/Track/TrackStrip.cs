using System.Collections.Generic;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// A piece of 2.5D ground built from a 2D profile: a 3D mesh (top surface + front face + end caps)
    /// and, if drivable, a matching EdgeCollider2D. Edit the points in the Inspector and it rebuilds.
    /// Material slot 0 = top surface, slot 1 = cliff/front face.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class TrackStrip : MonoBehaviour
    {
        [Tooltip("Surface profile, left to right, in local space.")]
        public List<Vector2> points = new List<Vector2>();
        [Tooltip("How deep the ground is along Z (the truck drives at Z = 0).")]
        public float depth = 6f;
        [Tooltip("How far down the front face goes.")]
        public float bottomY = -25f;
        public bool drivable = true;
        public PhysicsMaterial2D surfaceMaterial;
        public float uvScale = 0.25f;

        Mesh mesh;
        bool dirty = true;

        void OnEnable() { dirty = true; Rebuild(); }
        void OnValidate() { dirty = true; }
        void Update() { if (dirty) Rebuild(); }

        void OnDestroy()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        public void Rebuild()
        {
            dirty = false;
            if (points == null || points.Count < 2) return;

            if (mesh == null) mesh = new Mesh { name = name + " Mesh", hideFlags = HideFlags.DontSave };
            mesh.Clear();

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var top = new List<int>();
            var side = new List<int>();
            float h = depth * 0.5f;
            int n = points.Count;

            // Top surface
            int t0 = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var p = points[i];
                verts.Add(new Vector3(p.x, p.y, -h)); uvs.Add(new Vector2(p.x * uvScale, -h * uvScale));
                verts.Add(new Vector3(p.x, p.y, h));  uvs.Add(new Vector2(p.x * uvScale, h * uvScale));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int f0 = t0 + i * 2, b0 = f0 + 1, f1 = f0 + 2, b1 = f0 + 3;
                top.Add(f0); top.Add(b0); top.Add(b1);
                top.Add(f0); top.Add(b1); top.Add(f1);
            }

            // Front face (towards the camera)
            int s0 = verts.Count;
            for (int i = 0; i < n; i++)
            {
                var p = points[i];
                verts.Add(new Vector3(p.x, p.y, -h));     uvs.Add(new Vector2(p.x * uvScale, p.y * uvScale));
                verts.Add(new Vector3(p.x, bottomY, -h)); uvs.Add(new Vector2(p.x * uvScale, bottomY * uvScale));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = s0 + i * 2, d = a + 1, b = a + 2, c = a + 3;
                side.Add(a); side.Add(b); side.Add(c);
                side.Add(a); side.Add(c); side.Add(d);
            }

            // End caps (cliff edges at gaps)
            AddCap(verts, uvs, side, points[0], h, false);
            AddCap(verts, uvs, side, points[n - 1], h, true);

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(side, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;

            var edge = GetComponent<EdgeCollider2D>();
            if (drivable)
            {
                if (edge == null) edge = gameObject.AddComponent<EdgeCollider2D>();
                edge.SetPoints(points);
                edge.sharedMaterial = surfaceMaterial;
            }
            else if (edge != null)
            {
                if (Application.isPlaying) Destroy(edge);
                else DestroyImmediate(edge);
            }
        }

        void AddCap(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector2 p, float h, bool end)
        {
            int i = verts.Count;
            verts.Add(new Vector3(p.x, p.y, -h));     uvs.Add(new Vector2(-h * uvScale, p.y * uvScale));     // TF
            verts.Add(new Vector3(p.x, p.y, h));      uvs.Add(new Vector2(h * uvScale, p.y * uvScale));      // TB
            verts.Add(new Vector3(p.x, bottomY, h));  uvs.Add(new Vector2(h * uvScale, bottomY * uvScale));  // BB
            verts.Add(new Vector3(p.x, bottomY, -h)); uvs.Add(new Vector2(-h * uvScale, bottomY * uvScale)); // BF
            int tf = i, tb = i + 1, bb = i + 2, bf = i + 3;
            if (end) { tris.Add(tf); tris.Add(tb); tris.Add(bb); tris.Add(tf); tris.Add(bb); tris.Add(bf); }
            else     { tris.Add(tf); tris.Add(bb); tris.Add(tb); tris.Add(tf); tris.Add(bf); tris.Add(bb); }
        }
    }
}
