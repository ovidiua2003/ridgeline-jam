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

        public void Shake(float amount) { if (!cinematic) trauma = Mathf.Clamp01(trauma + amount); }

        // ---------------------------------------------------------------- finish cinematic

        enum Shot { Orbit, PushIn, Crane, RollIn, WheelCloseUp }

        [Header("Finish cinematic")]
        [Tooltip("Seconds per shot (random in range).")]
        public Vector2 shotLength = new Vector2(5f, 7.5f);
        [Tooltip("How far right of the truck the camera aims, so the truck sits left of the results panel.")]
        public float cinematicFrameOffset = 1.6f;
        public float cinematicFov = 40f;

        bool cinematic, firstShot;
        Shot shot;
        float shotTime, shotDuration, shotAngle, shotSpeed, shotRadius, shotHeight;
        Vector3 shotAnchor, camVel;
        Camera cam;
        float gameplayFov;

        public bool InCinematic => cinematic;

        /// <summary>Starts the end-of-level camera: random shots around the truck, cutting every few seconds.</summary>
        public void StartCinematic()
        {
            if (cinematic || !target) return;
            cinematic = true;
            firstShot = true;
            trauma = 0f;
            cam = GetComponent<Camera>();
            if (cam != null) gameplayFov = cam.fieldOfView;
            NextShot();
        }

        public void StopCinematic()
        {
            cinematic = false;
            if (cam != null) cam.fieldOfView = gameplayFov;
            SnapToTarget();
        }

        Vector3 TruckFocus() => target.transform.position + Vector3.up * 0.6f;

        /// <summary>Direction around the truck: angle 0 = straight towards the camera side (-Z), ±90 = ahead/behind.</summary>
        static Vector3 Around(float angleDeg)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
        }

        void NextShot()
        {
            Shot next;
            do next = (Shot)Random.Range(0, 5); while (!firstShot && next == shot);
            shot = next;
            shotTime = 0f;
            shotDuration = Random.Range(shotLength.x, shotLength.y);
            float side = Random.value < 0.5f ? -1f : 1f;
            switch (shot)
            {
                case Shot.Orbit:
                    shotAngle = Random.Range(-70f, 70f);
                    shotSpeed = Random.Range(9f, 16f) * side;
                    shotRadius = Random.Range(7f, 10f);
                    shotHeight = Random.Range(1.2f, 3f);
                    break;
                case Shot.PushIn:
                    shotAngle = Random.Range(-60f, 60f);
                    break;
                case Shot.Crane:
                    shotAngle = Random.Range(-50f, 50f);
                    break;
                case Shot.RollIn:
                    // Fixed camera ahead of the truck on the camera side; the truck rolls in and stops.
                    shotAnchor = TruckFocus() + new Vector3(Random.Range(9f, 13f), Random.Range(0.6f, 1.8f), -Random.Range(4f, 6.5f));
                    break;
                case Shot.WheelCloseUp:
                    shotAngle = Random.Range(65f, 100f) * side;
                    shotRadius = Random.Range(3.4f, 4.4f);
                    shotSpeed = Random.Range(3f, 6f) * -side;
                    break;
            }
            if (!firstShot) transform.position = ShotPosition(0f); // hard cut between shots
        }

        Vector3 ShotPosition(float t01)
        {
            Vector3 f = TruckFocus();
            Vector3 p;
            switch (shot)
            {
                case Shot.Orbit:
                {
                    float a = Mathf.Clamp(shotAngle + shotSpeed * shotTime, -105f, 105f);
                    p = f + Around(a) * shotRadius + Vector3.up * shotHeight;
                    break;
                }
                case Shot.PushIn:
                {
                    float e = Mathf.SmoothStep(0f, 1f, t01);
                    p = f + Around(shotAngle) * Mathf.Lerp(14f, 6f, e) + Vector3.up * Mathf.Lerp(0.4f, 1.3f, e);
                    break;
                }
                case Shot.Crane:
                {
                    float e = Mathf.SmoothStep(0f, 1f, t01);
                    p = f + Around(shotAngle) * Mathf.Lerp(5f, 12f, e) + Vector3.up * Mathf.Lerp(0.4f, 7f, e);
                    break;
                }
                case Shot.RollIn:
                    p = shotAnchor;
                    break;
                default: // WheelCloseUp
                {
                    float a = shotAngle + shotSpeed * shotTime;
                    p = f + Around(a) * shotRadius + Vector3.down * 0.15f;
                    break;
                }
            }
            return KeepAboveGround(p);
        }

        /// <summary>Never let the camera sink into the terrain (ground is 2D, so a downward ray at the camera's x finds it).</summary>
        Vector3 KeepAboveGround(Vector3 p)
        {
            var hits = Physics2D.RaycastAll(new Vector2(p.x, p.y + 60f), Vector2.down, 200f);
            foreach (var h in hits)
            {
                if (h.collider.isTrigger || TruckController.IsOwnPart(h.collider)) continue;
                p.y = Mathf.Max(p.y, h.point.y + 0.45f);
                break;
            }
            return p;
        }

        void UpdateCinematic()
        {
            float dt = Time.unscaledDeltaTime;
            shotTime += dt;
            if (shotTime >= shotDuration) { firstShot = false; NextShot(); }

            Vector3 desired = ShotPosition(Mathf.Clamp01(shotTime / shotDuration));
            if (firstShot) transform.position = Vector3.SmoothDamp(transform.position, desired, ref camVel, 0.9f, Mathf.Infinity, dt);
            else transform.position = desired;

            // Aim a little right of the truck so it sits left of the results panel.
            Vector3 focusPoint = TruckFocus();
            Vector3 toTruck = focusPoint - transform.position;
            Vector3 right = Vector3.Cross(Vector3.up, toTruck).normalized;
            Vector3 look = focusPoint + right * cinematicFrameOffset;
            var rot = Quaternion.LookRotation(look - transform.position, Vector3.up);
            transform.rotation = firstShot ? Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-dt * 4f)) : rot;

            if (cam != null) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, cinematicFov, 1f - Mathf.Exp(-dt * 2f));
        }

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
            if (cinematic) { UpdateCinematic(); return; }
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
