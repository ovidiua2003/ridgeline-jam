using UnityEngine;
using UnityEngine.Rendering;

namespace Ridgeline
{
    /// <summary>
    /// Shows the best run as a see-through truck. Builds its visuals at runtime by copying the
    /// real truck's meshes and swapping in a translucent material.
    /// </summary>
    public class GhostPlayer : MonoBehaviour
    {
        public TruckController source;
        public Material ghostMaterial;
        [Tooltip("Ghost drives this far behind the real truck (along Z, away from the camera) so they don't overlap.")]
        public float zOffset = 1.8f;

        Transform body;
        Transform[] wheels;
        GhostData data;
        bool userVisible = true;

        public bool HasGhost => data != null && data.FrameCount > 1;
        public bool IsShown => userVisible && HasGhost;

        public void Build()
        {
            if (body != null || source == null) return;
            body = new GameObject("Ghost Body").transform;
            body.SetParent(transform, false);
            CloneVisuals(source.transform, body);

            wheels = new Transform[source.wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                var wt = new GameObject("Ghost Wheel " + i).transform;
                wt.SetParent(transform, false);
                CloneVisuals(source.wheels[i].transform, wt);
                wheels[i] = wt;
            }
            Refresh();
        }

        void CloneVisuals(Transform from, Transform to)
        {
            foreach (Transform child in from)
            {
                if (child.GetComponent<MeshRenderer>() == null) continue; // skip audio/fx objects
                var copy = Instantiate(child.gameObject, to, false);
                copy.name = child.name;
                foreach (var r in copy.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = ghostMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        public void Load(GhostData d)
        {
            data = d;
            Refresh();
            if (HasGhost) Pose(0f);
        }

        public void SetTime(float t)
        {
            if (HasGhost) Pose(t);
        }

        public void ToggleVisible()
        {
            userVisible = !userVisible;
            Refresh();
        }

        void Refresh()
        {
            bool show = IsShown;
            if (body) body.gameObject.SetActive(show);
            if (wheels != null) foreach (var w in wheels) if (w) w.gameObject.SetActive(show);
        }

        void Pose(float t)
        {
            float f = Mathf.Clamp(t / data.sampleInterval, 0f, data.FrameCount - 1);
            int i = (int)f;
            int j = Mathf.Min(i + 1, data.FrameCount - 1);
            float a = f - i;
            int s = data.Stride;
            Apply(body, i * s, j * s, a, 0);
            for (int w = 0; w < wheels.Length && w < data.wheelCount; w++)
                Apply(wheels[w], i * s, j * s, a, 3 + w * 3);
        }

        void Apply(Transform tr, int i0, int i1, float a, int o)
        {
            var F = data.frames;
            float x = Mathf.Lerp(F[i0 + o], F[i1 + o], a);
            float y = Mathf.Lerp(F[i0 + o + 1], F[i1 + o + 1], a);
            float r = Mathf.LerpAngle(F[i0 + o + 2], F[i1 + o + 2], a);
            tr.SetPositionAndRotation(new Vector3(x, y, zOffset), Quaternion.Euler(0f, 0f, r));
        }
    }
}
