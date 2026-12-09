using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Visual juice: dust (or mud spray) kicked up by each wheel, a dust burst on landing,
    /// and sparks when the truck body scrapes the ground.
    /// </summary>
    [RequireComponent(typeof(TruckController))]
    public class TruckFx : MonoBehaviour
    {
        [Tooltip("One per wheel, same order as TruckController.wheels.")]
        public ParticleSystem[] wheelDust;
        public ParticleSystem sparks;

        [Header("Dust")]
        public Color dustColor = new Color(0.78f, 0.68f, 0.52f, 0.5f);
        public Color mudColor = new Color(0.22f, 0.15f, 0.09f, 0.95f);
        [Tooltip("Particles per second per m/s of speed.")]
        public float dustPerSpeed = 3f;
        [Tooltip("Extra particles per second when the wheel spins faster than the truck moves (wheelspin).")]
        public float dustPerSlip = 4f;
        public float maxDustRate = 70f;
        public float landingBurstMax = 45f;
        public float landingFullImpact = 14f;

        [Header("Sparks")]
        public float sparkMinSpeed = 4f;
        [Tooltip("Sparks spawn on the camera side of the truck so they're visible.")]
        public float sparkZ = -1.25f;

        TruckController truck;
        float lastSpark;

        void Awake()
        {
            truck = GetComponent<TruckController>();
            truck.Landed += OnLanded;
        }

        void OnDestroy() { if (truck != null) truck.Landed -= OnLanded; }

        void Update()
        {
            if (wheelDust == null) return;
            Vector2 v = truck.Body.linearVelocity;
            float dir = Mathf.Abs(v.x) > 0.1f ? Mathf.Sign(v.x) : 1f;

            for (int i = 0; i < wheelDust.Length && i < truck.wheels.Length; i++)
            {
                var ps = wheelDust[i];
                var w = truck.wheels[i];
                if (ps == null || w == null) continue;

                bool mud = w.GroundFriction < 0.5f;
                // Emit from the contact patch, spraying backwards and up.
                Vector2 p = w.IsGrounded ? w.GroundPoint : (Vector2)w.transform.position + Vector2.down * 0.5f;
                ps.transform.position = new Vector3(p.x, p.y + 0.05f, 0f);
                ps.transform.rotation = Quaternion.LookRotation(new Vector3(-dir, mud ? 0.9f : 0.6f, 0f));

                float rate = 0f;
                if (w.IsGrounded)
                {
                    float radius = w.TryGetComponent<CircleCollider2D>(out var cc) ? cc.radius : 0.5f;
                    float wheelSurfaceSpeed = Mathf.Abs(w.Body.angularVelocity) * Mathf.Deg2Rad * radius;
                    float slip = Mathf.Max(0f, wheelSurfaceSpeed - v.magnitude);
                    rate = Mathf.Min(maxDustRate, v.magnitude * dustPerSpeed + slip * dustPerSlip) * GraphicsQuality.ParticleScale;
                    if (mud) rate *= 1.4f;
                }

                var em = ps.emission;
                em.rateOverTime = rate;
                var main = ps.main;
                main.startColor = mud ? mudColor : dustColor;
                main.gravityModifier = mud ? 1.3f : -0.03f;
            }
        }

        void OnLanded(LandingInfo info)
        {
            if (wheelDust == null) return;
            int n = Mathf.RoundToInt(Mathf.Lerp(6f, landingBurstMax, Mathf.Clamp01(info.impactSpeed / landingFullImpact)) * GraphicsQuality.ParticleScale);
            foreach (var ps in wheelDust)
            {
                if (ps == null) continue;
                ps.transform.rotation = Quaternion.LookRotation(Vector3.up);
                ps.Emit(n);
            }
        }

        void OnCollisionStay2D(Collision2D c)
        {
            if (sparks == null || c.contactCount == 0) return;
            if (c.rigidbody != null) return; // only static ground/rock makes sparks, not logs or crates
            if (Time.time - lastSpark < 0.04f) return;
            if (c.relativeVelocity.magnitude < sparkMinSpeed) return;

            lastSpark = Time.time;
            Vector2 p = c.GetContact(0).point;
            sparks.transform.position = new Vector3(p.x, p.y, sparkZ);
            sparks.Emit(Mathf.Max(1, Mathf.RoundToInt(4 * GraphicsQuality.ParticleScale)));
        }
    }
}
