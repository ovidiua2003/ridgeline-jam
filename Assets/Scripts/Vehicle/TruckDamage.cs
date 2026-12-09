using System;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Truck health. Hard landings and body impacts cost health (scaled by difficulty); damage shows as
    /// smoke, flames, darkened paint and real dents in the body mesh, and saps engine power and top speed.
    /// At 0% the truck explodes and the player has to respawn or restart.
    /// </summary>
    public class TruckDamage : MonoBehaviour
    {
        [Serializable]
        public struct Profile
        {
            [Tooltip("Multiplies all damage.")] public float multiplier;
            [Tooltip("Landings slower than this (downward m/s) are free.")] public float landingSafe;
            [Tooltip("Body impacts slower than this (m/s) are free.")] public float bodySafe;
        }

        public TruckController truck;

        [Header("Difficulty")]
        public Profile easy = new Profile { multiplier = 0.5f, landingSafe = 12f, bodySafe = 6f };
        public Profile medium = new Profile { multiplier = 1f, landingSafe = 9.5f, bodySafe = 4.5f };
        public Profile hard = new Profile { multiplier = 1.5f, landingSafe = 8f, bodySafe = 3.5f };

        [Header("Damage amounts")]
        [Tooltip("Health lost per m/s of landing speed above the safe limit.")]
        public float landingDamage = 6f;
        [Tooltip("Health lost per m/s of body impact speed above the safe limit.")]
        public float bodyDamage = 5f;
        [Tooltip("Clean landings take this fraction of the damage.")]
        [Range(0f, 1f)] public float cleanLandingFactor = 0f;
        [Tooltip("Body hits this soon after being airborne wait for the landing verdict: a clean landing cancels them.")]
        public float landingGrace = 0.4f;
        [Tooltip("Ignore further body hits this soon after one (s).")]
        public float hitCooldown = 0.25f;

        [Header("Visuals")]
        public MeshFilter bodyMesh;
        public Renderer bodyRenderer;
        public ParticleSystem smoke;
        public ParticleSystem fire;
        public ParticleSystem explosion;
        public AudioClip explosionClip;
        [Tooltip("Where smoke and flames come from (truck-body local space, the engine under the hood).")]
        public Vector3 enginePoint = new Vector3(1.3f, 0.25f, 0f);
        [Tooltip("Deepest a dent can get (m).")]
        public float maxDent = 0.4f;
        [Tooltip("Size of the dented area around a hit (m, along the truck's length and height).")]
        public float dentRadius = 0.75f;
        [Tooltip("Dent depth per % of health lost (m).")]
        public float dentPerDamage = 0.02f;

        public float Health { get; private set; } = 100f;
        public float Damage01 => 1f - Health / 100f;
        public bool Destroyed { get; private set; }
        public string Stage => Destroyed ? "Destroyed" : Damage01 >= 0.85f ? "Critical" : Damage01 >= 0.6f ? "Battered" : Damage01 >= 0.3f ? "Scuffed" : "Good";

        public event Action<float> Damaged;
        public event Action Exploded;

        Profile profile;
        float lastHit = -10f;
        float lastAirborne = -10f;
        // Body hits around a touchdown, held until we know whether the landing was clean.
        float pendingAmount, pendingSince;
        Vector3 pendingPoint, pendingDir;
        Mesh dentMesh;
        Vector3[] baseVerts, verts;
        float[] dentDepth;
        MaterialPropertyBlock mpb;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            profile = medium;
            if (truck == null) truck = GetComponent<TruckController>();
        }

        void OnEnable() { if (truck != null) truck.Landed += OnLanded; }
        void OnDisable() { if (truck != null) truck.Landed -= OnLanded; }

        public void Configure(Difficulty d) => profile = d == Difficulty.Easy ? easy : d == Difficulty.Hard ? hard : medium;

        // ---------------------------------------------------------------- damage sources

        void OnLanded(LandingInfo info)
        {
            if (info.clean)
            {
                pendingAmount = 0f; // a clean landing forgives the chassis touching down
                return;
            }
            FlushPending();
            float over = info.impactSpeed - profile.landingSafe;
            if (over <= 0f) return;
            // The end that touched down first takes the hit: nose-down dents the front, tail-down the rear.
            bool noseDown = transform.right.y < 0f;
            var point = transform.TransformPoint(new Vector3(noseDown ? 1.9f : -2.0f, -0.4f, 0f));
            var dir = (transform.right * (noseDown ? -1f : 1f) + transform.up * 0.5f).normalized; // crush lengthwise
            Apply(over * landingDamage * (info.clean ? cleanLandingFactor : 1f), point, dir);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (TruckController.IsOwnPart(c.collider) || Time.time - lastHit < hitCooldown || c.contactCount == 0) return;
            var contact = c.GetContact(0);
            float speed = Mathf.Abs(Vector2.Dot(c.relativeVelocity, contact.normal));
            float over = speed - profile.bodySafe;
            if (over <= 0f) return;
            lastHit = Time.time;
            // Push the metal from the contact point into the body.
            Vector2 into = ((Vector2)transform.position - contact.point).normalized;
            if (Time.time - lastAirborne < landingGrace)
            {
                // Just came down: wait for the landing verdict before counting this.
                if (pendingAmount <= 0f) pendingSince = Time.time;
                pendingAmount += over * bodyDamage;
                pendingPoint = contact.point;
                pendingDir = into;
                return;
            }
            Apply(over * bodyDamage, contact.point, into);
        }

        public void Apply(float amount, Vector3 worldPoint, Vector3 worldDirection)
        {
            if (Destroyed || amount <= 0f) return;
            amount *= profile.multiplier;
            Health = Mathf.Max(0f, Health - amount);
            Dent(worldPoint, worldDirection, amount);
            UpdateImpairment();
            Damaged?.Invoke(amount);
            if (Health <= 0f) Explode();
        }

        // ---------------------------------------------------------------- effects

        void UpdateImpairment()
        {
            float d = Damage01;
            truck.powerMultiplier = d < 0.3f ? 1f : d < 0.6f ? 0.85f : d < 0.85f ? 0.65f : 0.5f;
            truck.topSpeedMultiplier = d < 0.6f ? 1f : d < 0.85f ? 0.8f : 0.65f;
        }

        void Explode()
        {
            Destroyed = true;
            truck.ControlsEnabled = false;
            Vector3 at = transform.TransformPoint(enginePoint);
            if (explosion != null)
            {
                explosion.transform.position = at;
                if (!explosion.isPlaying) explosion.Play();
                explosion.Emit(Mathf.RoundToInt(60 * GraphicsQuality.ParticleScale));
            }
            SfxPlayer.Play(explosionClip, 1f, UnityEngine.Random.Range(0.92f, 1.05f), at);
            truck.Body.AddForce(new Vector2(UnityEngine.Random.Range(-1f, 1f), 1f) * truck.Body.mass * 6f, ForceMode2D.Impulse);
            truck.Body.AddTorque(UnityEngine.Random.Range(-1f, 1f) * truck.Body.mass * 4f, ForceMode2D.Impulse);
            Exploded?.Invoke();
        }

        /// <summary>Back to a given health (used on respawn). Full health also removes the dents.</summary>
        public void Repair(float health)
        {
            pendingAmount = 0f;
            Health = Mathf.Clamp(health, 1f, 100f);
            Destroyed = false;
            truck.ControlsEnabled = true;
            if (Health >= 100f && dentMesh != null && baseVerts != null)
            {
                Array.Copy(baseVerts, verts, verts.Length);
                Array.Clear(dentDepth, 0, dentDepth.Length);
                dentMesh.vertices = verts;
                dentMesh.RecalculateNormals();
            }
            UpdateImpairment();
        }

        void FlushPending()
        {
            if (pendingAmount <= 0f) return;
            float a = pendingAmount;
            pendingAmount = 0f;
            Apply(a, pendingPoint, pendingDir);
        }

        void Update()
        {
            if (truck.IsAirborne) lastAirborne = Time.time;
            // No landing verdict came (e.g. a short hop): count the held hits after all.
            if (pendingAmount > 0f && Time.time - pendingSince > landingGrace + 0.3f) FlushPending();

            float d = Damage01;
            Vector3 engine = transform.TransformPoint(enginePoint);

            if (smoke != null)
            {
                smoke.transform.SetPositionAndRotation(engine, Quaternion.LookRotation(Vector3.up));
                var em = smoke.emission;
                em.rateOverTime = d < 0.3f && !Destroyed ? 0f : Mathf.Lerp(3f, 28f, Mathf.InverseLerp(0.3f, 1f, d)) * GraphicsQuality.ParticleScale;
                var main = smoke.main;
                float k = Mathf.InverseLerp(0.3f, 1f, d);
                main.startColor = Color.Lerp(new Color(0.75f, 0.75f, 0.75f, 0.35f), new Color(0.08f, 0.08f, 0.08f, 0.75f), k);
            }
            if (fire != null)
            {
                fire.transform.SetPositionAndRotation(engine, Quaternion.LookRotation(Vector3.up));
                var em = fire.emission;
                em.rateOverTime = (d >= 0.85f || Destroyed ? 22f : 0f) * GraphicsQuality.ParticleScale;
            }

            if (bodyRenderer != null)
            {
                mpb ??= new MaterialPropertyBlock();
                bodyRenderer.GetPropertyBlock(mpb);
                var tint = Destroyed ? new Color(0.25f, 0.22f, 0.2f) : Color.Lerp(Color.white, new Color(0.62f, 0.56f, 0.5f), d);
                mpb.SetColor(BaseColor, tint);
                bodyRenderer.SetPropertyBlock(mpb);
            }
        }

        /// <summary>
        /// Pushes body vertices near the hit in the direction of the impact. Distance is measured along
        /// the truck's length and height only (physics is 2D, the body is 3D), so a hit dents the whole
        /// cross-section there. Needs the model imported Read/Write.
        /// </summary>
        void Dent(Vector3 worldPoint, Vector3 worldDirection, float amount)
        {
            if (bodyMesh == null) return;
            if (dentMesh == null)
            {
                var src = bodyMesh.sharedMesh;
                if (src == null || !src.isReadable)
                {
                    if (src != null && !src.isReadable) Debug.LogWarning("[Ridgeline] Truck mesh is not Read/Write enabled; dents are off. Rebuild with Ridgeline > Build Game.");
                    bodyMesh = null;
                    return;
                }
                dentMesh = Instantiate(src);
                dentMesh.name = src.name + " (dented)";
                bodyMesh.sharedMesh = dentMesh;
                baseVerts = dentMesh.vertices;
                verts = (Vector3[])baseVerts.Clone();
                dentDepth = new float[verts.Length];
            }

            var t = bodyMesh.transform;
            float scale = Mathf.Max(0.001f, t.lossyScale.x);
            Vector3 localDir = t.InverseTransformDirection(worldDirection.normalized).normalized;
            // Every damaging hit leaves a visible dent (at least 8 cm), bigger hits up to 25 cm.
            float push = Mathf.Clamp(amount * dentPerDamage, 0.08f, 0.25f) / scale;   // local units
            float limit = maxDent / scale;
            bool changed = false;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = t.TransformPoint(verts[i]);
                float dx = w.x - worldPoint.x, dy = w.y - worldPoint.y;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist >= dentRadius || dentDepth[i] >= limit) continue;
                float f = 1f - dist / dentRadius;
                // Crumple: vary the depth per vertex so the metal buckles instead of sinking evenly.
                float crumple = 0.6f + 0.8f * Mathf.Abs(Mathf.Sin(i * 12.9898f) * 43758.5453f % 1f);
                float step = Mathf.Min(push * f * crumple, limit - dentDepth[i]);
                dentDepth[i] += step;
                verts[i] += localDir * step;
                changed = true;
            }
            if (!changed) return;
            dentMesh.vertices = verts;
            dentMesh.RecalculateNormals();
            dentMesh.RecalculateBounds();
        }
    }
}
