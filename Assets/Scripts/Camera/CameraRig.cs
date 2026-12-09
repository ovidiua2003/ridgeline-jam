using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Chase-side camera. Seen from above with the truck driving to the right, the camera sits at
    /// roughly 7–8 o'clock: on the viewer's side of the truck but swung back behind it (yaw),
    /// and raised a few degrees (pitch), always looking at a point slightly ahead of the truck.
    /// Pulls back with speed and shakes on hard landings.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public TruckController target;
        [Tooltip("Point on the truck the camera aims at (world offset from the truck body).")]
        public Vector2 framingOffset = new Vector2(0f, 1.5f);

        [Header("Angle")]
        [Tooltip("How far the camera swings behind the truck. 0 = straight side view (6 o'clock), 30 = 7 o'clock, 60 = 8 o'clock.")]
        [Range(0f, 80f)] public float yaw = 40f;
        [Tooltip("How far above the truck the camera looks down from, in degrees.")]
        [Range(-10f, 45f)] public float pitch = 5f;

        [Header("Distance")]
        public float baseDistance = 17f;
        public float distancePerSpeed = 0.35f;
        public float maxDistance = 27f;
        public float zoomSmooth = 0.8f;

        [Header("Follow")]
        public float lookAheadTime = 0.35f;
        public float maxLookAhead = 7f;
        [Range(0f, 1f)] public float verticalLookAhead = 0.4f;
        public float followSmooth = 0.18f;

        [Header("Shake")]
        public float shakeMagnitude = 0.6f;
        public float shakeFrequency = 22f;
        public float shakeDecay = 1.8f;

        Vector3 focus, focusVel;
        Vector2 lookAhead, lookVel;
        float dist, distVel, trauma;

        Quaternion Orientation => Quaternion.Euler(pitch, yaw, 0f);

        void Start()
        {
            dist = baseDistance;
            SnapToTarget();
        }

        public void SnapToTarget()
        {
            if (!target) return;
            lookAhead = Vector2.zero;
            lookVel = Vector2.zero;
            focusVel = Vector3.zero;
            focus = DesiredFocus();
            Apply(Vector3.zero);
        }

        public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        Vector3 DesiredFocus()
        {
            Vector2 p = (Vector2)target.transform.position + framingOffset + lookAhead;
            return new Vector3(p.x, p.y, 0f);
        }

        void Apply(Vector3 shake)
        {
            var rot = Orientation;
            transform.rotation = rot;
            transform.position = focus - rot * Vector3.forward * dist + rot * shake;
        }

        void LateUpdate()
        {
            if (!target) return;
            Vector2 v = target.Body.linearVelocity;

            Vector2 wanted = Vector2.ClampMagnitude(v * lookAheadTime, maxLookAhead);
            wanted.y *= verticalLookAhead;
            lookAhead = Vector2.SmoothDamp(lookAhead, wanted, ref lookVel, 0.5f);

            float targetDist = Mathf.Min(maxDistance, baseDistance + v.magnitude * distancePerSpeed);
            dist = Mathf.SmoothDamp(dist, targetDist, ref distVel, zoomSmooth);

            focus = Vector3.SmoothDamp(focus, DesiredFocus(), ref focusVel, followSmooth);

            Vector3 shake = Vector3.zero;
            if (trauma > 0f)
            {
                float t = Time.time * shakeFrequency;
                float s = trauma * trauma * shakeMagnitude;
                shake = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * 2f * s;
                trauma = Mathf.Max(0f, trauma - shakeDecay * Time.deltaTime);
            }
            Apply(shake);
        }
    }
}
