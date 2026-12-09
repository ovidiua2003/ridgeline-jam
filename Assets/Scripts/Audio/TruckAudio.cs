using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Truck sound: engine loop (pitch follows simulated RPM through gears, muffled off-throttle),
    /// tire-on-dirt loop, wind loop with speed, landing thumps and metal clanks when the body hits things.
    /// </summary>
    [RequireComponent(typeof(TruckController))]
    public class TruckAudio : MonoBehaviour
    {
        [Header("Loops")]
        public AudioSource engine;
        public AudioLowPassFilter engineFilter;
        public AudioSource tires;
        public AudioSource wind;

        [Header("One-shots")]
        public AudioClip[] landingClips;
        public AudioClip[] bodyHitClips;

        [Header("Engine")]
        [Range(1, 6)] public int gears = 4;
        [Tooltip("Engine loop pitch at low and high RPM.")]
        public Vector2 rpmPitch = new Vector2(0.75f, 1.45f);
        [Range(0f, 1f)] public float idleVolume = 0.14f;
        [Range(0f, 1f)] public float throttleVolume = 0.38f;
        [Tooltip("Low-pass cutoff off-throttle and on full throttle (Hz).")]
        public Vector2 filterCutoff = new Vector2(500f, 2200f);

        [Header("Tires & wind")]
        public float tiresFullSpeed = 16f;
        [Range(0f, 1f)] public float tiresVolume = 0.5f;
        public float windStartSpeed = 6f;
        public float windFullSpeed = 24f;
        [Range(0f, 1f)] public float windVolume = 0.45f;

        [Header("Impacts")]
        public float landingFullImpact = 14f;
        public float bodyHitMinSpeed = 3f;
        public float bodyHitFullSpeed = 12f;

        TruckController truck;
        TruckDamage damage;
        float rpm, throttleSm, tireSm, windSm, lastBodyHit = -10f;

        void Awake()
        {
            truck = GetComponent<TruckController>();
            damage = GetComponent<TruckDamage>();
            truck.Landed += OnLanded;
        }

        void OnDestroy() { if (truck != null) truck.Landed -= OnLanded; }

        void Start()
        {
            foreach (var s in new[] { engine, tires, wind })
            {
                if (s == null) continue;
                s.loop = true;
                s.volume = 0f;
                s.Play();
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float slow = Mathf.Lerp(1f, Time.timeScale, 0.6f);
            float master = SfxPlayer.Master;

            // ---- Engine: fake gearbox from average wheel spin ----
            float spin = 0f;
            foreach (var w in truck.wheels) spin += Mathf.Abs(w.Body.angularVelocity);
            spin /= Mathf.Max(1, truck.wheels.Length);
            float frac = Mathf.Clamp01(spin / truck.maxWheelSpeed);

            float g = frac * gears;
            int gear = Mathf.Min((int)g, gears - 1);
            float inGear = g - gear;
            float target = gear == 0 ? Mathf.Lerp(0.15f, 1f, inGear) : Mathf.Lerp(0.45f, 1f, inGear);
            if (frac < 0.02f) target = 0.1f + 0.3f * truck.Throttle;           // idle / revving in place
            rpm = Mathf.MoveTowards(rpm, target, dt * (target > rpm ? 2.5f : 4f)); // quick drop on upshift

            float load = Mathf.Max(truck.Throttle, truck.BrakeInput * 0.4f);
            throttleSm = Mathf.MoveTowards(throttleSm, load, dt * 5f);

            if (engine)
            {
                engine.pitch = Mathf.Lerp(rpmPitch.x, rpmPitch.y, rpm) * slow;
                engine.volume = Mathf.Lerp(idleVolume, throttleVolume, throttleSm) * (0.85f + 0.15f * rpm) * master;
                if (damage != null && (damage.Damage01 >= 0.6f || damage.Destroyed))
                {
                    // Damaged engine: wobbling pitch and the odd misfire; dead when destroyed.
                    float t = Time.time;
                    engine.pitch *= 1f + (Mathf.PerlinNoise(t * 6f, 0f) - 0.5f) * 0.15f * damage.Damage01;
                    if (Mathf.PerlinNoise(0f, t * 9f) > 0.78f) engine.volume *= 0.35f;
                    if (damage.Destroyed) engine.volume = 0f;
                }
            }
            if (engineFilter)
                engineFilter.cutoffFrequency = Mathf.Lerp(filterCutoff.x, filterCutoff.y, throttleSm * 0.7f + rpm * 0.3f);

            // ---- Tires ----
            float speed = truck.Speed;
            bool mud = truck.OnSlipperySurface;
            float tireTarget = truck.IsGrounded ? Mathf.Clamp01(speed / tiresFullSpeed) : 0f;
            tireSm = Mathf.MoveTowards(tireSm, tireTarget, dt * 8f);
            if (tires)
            {
                tires.volume = tireSm * tiresVolume * (mud ? 1.2f : 1f) * master;
                tires.pitch = (0.75f + 0.5f * Mathf.Clamp01(speed / tiresFullSpeed)) * (mud ? 0.65f : 1f) * slow;
            }

            // ---- Wind ----
            float w01 = Mathf.Clamp01((speed - windStartSpeed) / (windFullSpeed - windStartSpeed));
            if (truck.IsAirborne) w01 = Mathf.Min(1f, w01 * 1.3f + 0.1f);
            windSm = Mathf.MoveTowards(windSm, w01, dt * 2f);
            if (wind)
            {
                wind.volume = windSm * windVolume * master;
                wind.pitch = (0.8f + 0.4f * windSm) * slow;
            }
        }

        void OnLanded(LandingInfo info)
        {
            float k = Mathf.Clamp01(info.impactSpeed / landingFullImpact);
            SfxPlayer.Play(SfxPlayer.Pick(landingClips), Mathf.Lerp(0.25f, 1f, k), Random.Range(0.92f, 1.08f), transform.position);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (TruckController.IsOwnPart(c.collider)) return;
            if (Time.time - lastBodyHit < 0.12f) return;
            float speed = c.contactCount > 0
                ? Mathf.Abs(Vector2.Dot(c.relativeVelocity, c.GetContact(0).normal))
                : c.relativeVelocity.magnitude;
            if (speed < bodyHitMinSpeed) return;

            lastBodyHit = Time.time;
            float k = Mathf.Clamp01((speed - bodyHitMinSpeed) / (bodyHitFullSpeed - bodyHitMinSpeed));
            Vector2 p = c.contactCount > 0 ? c.GetContact(0).point : (Vector2)transform.position;
            SfxPlayer.Play(SfxPlayer.Pick(bodyHitClips), Mathf.Lerp(0.3f, 1f, k), Random.Range(0.9f, 1.1f), (Vector3)p);
        }
    }
}
