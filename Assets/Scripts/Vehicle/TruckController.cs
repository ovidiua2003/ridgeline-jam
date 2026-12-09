using System;
using UnityEngine;

namespace Ridgeline
{
    public struct LandingInfo
    {
        public bool clean;        // both wheels down, body lined up with the slope
        public bool bigAir;       // long airtime
        public float airTime;     // seconds in the air
        public float impactSpeed; // downward speed at touchdown (m/s)
        public float landingAngle;
    }

    /// <summary>
    /// 2.5D truck: 2D physics (body + two suspension wheels) with 3D visuals.
    /// Drive torque goes to both wheels. Tilt input (left/right) pitches the body, strongly in the air.
    /// Detects landings, flips and crashes and raises events for the race and camera.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TruckController : MonoBehaviour
    {
        [Header("Wheels (rear first)")]
        public WheelContact[] wheels;

        [Header("Engine")]
        [Tooltip("Torque per wheel. Higher = stronger acceleration and climbing.")]
        public float driveTorque = 40f;
        [Tooltip("Top wheel spin in degrees/second (wheel radius 0.5 → 2400 ≈ 21 m/s).")]
        public float maxWheelSpeed = 2400f;
        [Range(0f, 1f)] public float reverseFactor = 0.45f;
        public float brakeTorque = 70f;

        [Header("Speed loss")]
        [Tooltip("Engine braking torque per wheel when off the gas, at top speed (scales down with wheel speed).")]
        public float engineBrakeTorque = 6f;
        [Tooltip("Air drag: force = coefficient × speed². 0.03 ≈ noticeable at top speed, small at low speed.")]
        public float airDrag = 0.03f;
        [Tooltip("Fraction of air drag applied while airborne (lower keeps jump distances predictable).")]
        [Range(0f, 1f)] public float airborneDragFactor = 0.3f;
        [Tooltip("Constant rolling resistance force while on the ground.")]
        public float rollingResistance = 3f;

        [Header("Handling")]
        [Tooltip("Local centre of mass. Lower = more stable, harder to flip.")]
        public Vector2 centerOfMass = new Vector2(0.1f, -0.45f);
        [Tooltip("Pitch torque from tilt input while on the ground (wheelies / stoppies).")]
        public float groundPitchTorque = 20f;
        [Tooltip("Pitch torque from tilt input in the air (air control).")]
        public float airPitchTorque = 90f;
        public float maxAirSpin = 320f;

        [Header("Landings")]
        public float minAirTime = 0.35f;
        public float bigAirTime = 1.1f;
        [Tooltip("Max angle between truck and slope for a clean landing.")]
        public float cleanLandingMaxAngle = 20f;
        [Tooltip("Speed boost (m/s-ish) for a clean landing.")]
        public float cleanLandingBoost = 5f;
        [Tooltip("Both wheels must be down within this many seconds of the first touchdown.")]
        public float landingWindow = 0.12f;

        [Header("Big jump apex")]
        [Tooltip("Apex event fires only if the truck rose for at least this long after takeoff...")]
        public float apexMinRiseTime = 0.5f;
        [Tooltip("...and is at least this high above the ground below (or over a gap).")]
        public float apexMinHeight = 4f;

        [Header("Crash")]
        [Tooltip("Seconds on the roof/side before an automatic respawn.")]
        public float crashDelay = 1.2f;

        public event Action<LandingInfo> Landed;
        public event Action<int> FlipCompleted;
        public event Action Crashed;
        /// <summary>Top of a big jump (height above ground passed in). Used for slow-mo.</summary>
        public event Action<float> Apex;

        /// <summary>True when a grounded wheel is on a low-grip surface such as mud.</summary>
        public bool OnSlipperySurface
        {
            get
            {
                foreach (var w in wheels) if (w != null && w.IsGrounded && w.GroundFriction < 0.5f) return true;
                return false;
            }
        }

        public Rigidbody2D Body { get; private set; }
        public bool ControlsEnabled { get; set; } = true;
        /// <summary>Engine power and top speed scaling (damage lowers these).</summary>
        [System.NonSerialized] public float powerMultiplier = 1f;
        [System.NonSerialized] public float topSpeedMultiplier = 1f;
        public float Throttle { get; private set; }
        public float BrakeInput { get; private set; }
        public float TiltInput { get; private set; }
        public float Speed => Body.linearVelocity.magnitude;
        public bool IsAirborne => airborne;

        public bool IsGrounded
        {
            get
            {
                foreach (var w in wheels) if (w != null && w.IsGrounded) return true;
                return false;
            }
        }

        Vector2[] wheelOffsets;
        bool airborne;
        float airTime;
        float spinAccum;
        int flipsThisJump;
        Vector2 lastAirVelocity;
        bool pendingLanding;
        float pendingSince, pendingAirTime, pendingImpact;
        float lastBodyContact = -10f;
        float flippedTimer;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Body.centerOfMass = centerOfMass;
            wheelOffsets = new Vector2[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
                wheelOffsets[i] = (Vector2)wheels[i].transform.position - (Vector2)transform.position;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Throttle = ControlsEnabled ? TruckInput.Throttle : 0f;
            BrakeInput = ControlsEnabled ? TruckInput.Brake : 0f;
            TiltInput = ControlsEnabled ? TruckInput.Tilt : 0f;
            bool grounded = IsGrounded;

            Drive(Throttle, BrakeInput);
            ApplyResistance(grounded);
            if (!ControlsEnabled)
                foreach (var w in wheels) w.Body.angularVelocity *= 0.9f; // handbrake after the finish

            // Positive torque = counter-clockwise = nose up (truck faces +X). Tilt right = nose down.
            float pitch = -TiltInput;
            if (grounded)
            {
                Body.AddTorque(pitch * groundPitchTorque);
            }
            else
            {
                Body.AddTorque(pitch * airPitchTorque);
                Body.angularVelocity = Mathf.Clamp(Body.angularVelocity, -maxAirSpin, maxAirSpin);
            }

            TrackAirborne(grounded, dt);
            if (pendingLanding && Time.fixedTime - pendingSince >= landingWindow) EvaluateLanding();
            CrashCheck(grounded, dt);
        }

        void Drive(float throttle, float brake)
        {
            foreach (var w in wheels)
            {
                var rb = w.Body;
                float spin = -rb.angularVelocity; // forward (clockwise) spin is negative in 2D
                if (throttle > 0.01f)
                {
                    if (spin < maxWheelSpeed * topSpeedMultiplier) rb.AddTorque(-driveTorque * powerMultiplier * throttle);
                }
                else if (brake > 0.01f)
                {
                    if (spin > 60f) rb.AddTorque(brakeTorque * brake);                       // brake
                    else if (spin > -maxWheelSpeed * reverseFactor) rb.AddTorque(driveTorque * powerMultiplier * reverseFactor * brake); // reverse
                }
                else
                {
                    // Off the gas: engine braking, stronger the faster the wheel spins (works in reverse too).
                    rb.AddTorque(engineBrakeTorque * Mathf.Clamp(spin / maxWheelSpeed, -1f, 1f));
                }
            }
        }

        void ApplyResistance(bool grounded)
        {
            Vector2 v = Body.linearVelocity;
            float speed = v.magnitude;
            if (speed < 0.01f) return;

            float force = airDrag * speed * speed * (grounded ? 1f : airborneDragFactor);
            if (grounded) force += rollingResistance * Mathf.Clamp01(speed); // fades out near standstill to avoid jitter
            Body.AddForce(-v / speed * force);
        }

        void TrackAirborne(bool grounded, float dt)
        {
            if (!grounded)
            {
                if (!airborne)
                {
                    airborne = true;
                    airTime = 0f;
                    spinAccum = 0f;
                    flipsThisJump = 0;
                    pendingLanding = false;
                    lastAirVelocity = Body.linearVelocity;
                }
                airTime += dt;
                float vy = Body.linearVelocity.y;
                if (lastAirVelocity.y > 0f && vy <= 0f && airTime >= apexMinRiseTime)
                {
                    float h = HeightAboveGround();
                    if (h >= apexMinHeight) Apex?.Invoke(h);
                }
                lastAirVelocity = Body.linearVelocity;
                spinAccum += Body.angularVelocity * dt;
                if (Mathf.Abs(spinAccum) >= 360f)
                {
                    spinAccum -= Mathf.Sign(spinAccum) * 360f;
                    flipsThisJump++;
                    FlipCompleted?.Invoke(flipsThisJump);
                }
            }
            else if (airborne)
            {
                airborne = false;
                if (airTime >= minAirTime)
                {
                    pendingLanding = true;
                    pendingSince = Time.fixedTime;
                    pendingAirTime = airTime;
                    pendingImpact = Mathf.Max(0f, -lastAirVelocity.y);
                }
            }
        }

        void EvaluateLanding()
        {
            pendingLanding = false;
            bool allDown = true;
            Vector2 n = Vector2.zero;
            foreach (var w in wheels)
            {
                if (w.IsGrounded) n += w.GroundNormal;
                else allDown = false;
            }
            if (n == Vector2.zero) n = Vector2.up;
            n.Normalize();

            float angle = Vector2.Angle(n, transform.up);
            var info = new LandingInfo
            {
                airTime = pendingAirTime,
                impactSpeed = pendingImpact,
                landingAngle = angle,
                bigAir = pendingAirTime >= bigAirTime,
                clean = allDown && angle <= cleanLandingMaxAngle,
            };

            bool movingForward = Vector2.Dot(Body.linearVelocity, transform.right) > 0f;
            if (info.clean && ControlsEnabled && movingForward)
                Body.AddForce((Vector2)transform.right * cleanLandingBoost * Body.mass, ForceMode2D.Impulse);

            Landed?.Invoke(info);
        }

        void CrashCheck(bool grounded, float dt)
        {
            bool bodyTouching = Time.fixedTime - lastBodyContact <= dt * 1.5f;
            bool onRoofOrSide = Vector2.Dot(transform.up, Vector2.up) < 0.25f; // tipped past ~75°
            if (onRoofOrSide && bodyTouching && !grounded && Speed < 4f) flippedTimer += dt;
            else flippedTimer = 0f;

            if (flippedTimer >= crashDelay)
            {
                flippedTimer = 0f;
                Crashed?.Invoke();
            }
        }

        void OnCollisionEnter2D(Collision2D c) => NoteBodyContact(c);
        void OnCollisionStay2D(Collision2D c) => NoteBodyContact(c);

        void NoteBodyContact(Collision2D c)
        {
            if (IsOwnPart(c.collider)) return;
            lastBodyContact = Time.fixedTime;
        }

        /// <summary>Teleports the truck upright to a position with zero velocity.</summary>
        public void ResetTo(Vector2 pos)
        {
            Body.position = pos;
            Body.rotation = 0f;
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
            transform.SetPositionAndRotation(pos, Quaternion.identity);

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                Vector2 wp = pos + wheelOffsets[i];
                w.Body.position = wp;
                w.Body.rotation = 0f;
                w.Body.linearVelocity = Vector2.zero;
                w.Body.angularVelocity = 0f;
                w.transform.SetPositionAndRotation(wp, Quaternion.identity);
            }

            airborne = false;
            pendingLanding = false;
            flippedTimer = 0f;
        }

        /// <summary>Distance straight down to the ground, or 100 over a gap.</summary>
        public float HeightAboveGround()
        {
            var hits = Physics2D.RaycastAll(Body.position, Vector2.down, 100f);
            foreach (var hit in hits)
            {
                if (hit.collider.isTrigger || IsOwnPart(hit.collider)) continue;
                return hit.distance;
            }
            return 100f;
        }

        /// <summary>True for colliders that belong to the truck itself or its cargo.</summary>
        public static bool IsOwnPart(Collider2D col)
        {
            var rb = col.attachedRigidbody;
            if (rb == null) return false;
            return rb.TryGetComponent<TruckController>(out _)
                || rb.TryGetComponent<WheelContact>(out _)
                || rb.TryGetComponent<CargoCrate>(out _);
        }
    }
}
