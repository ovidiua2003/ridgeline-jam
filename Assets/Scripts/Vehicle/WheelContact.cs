using UnityEngine;

namespace Ridgeline
{
    /// <summary>Tracks whether a wheel is touching the world (track, logs, rocks) and the ground normal under it.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class WheelContact : MonoBehaviour
    {
        public Rigidbody2D Body { get; private set; }
        public Vector2 GroundNormal { get; private set; } = Vector2.up;
        public Vector2 GroundPoint { get; private set; }
        /// <summary>Friction of the surface under the wheel (mud is low). 1 if the surface has no physics material.</summary>
        public float GroundFriction { get; private set; } = 1f;

        float lastGroundTime = -10f;

        /// <summary>True if the wheel touched something during the last physics step.</summary>
        public bool IsGrounded => Time.fixedTime - lastGroundTime <= Time.fixedDeltaTime * 1.5f;

        void Awake() => Body = GetComponent<Rigidbody2D>();

        void OnCollisionEnter2D(Collision2D c) => Note(c);
        void OnCollisionStay2D(Collision2D c) => Note(c);

        void Note(Collision2D c)
        {
            if (TruckController.IsOwnPart(c.collider)) return;
            if (c.contactCount == 0) return;

            var contact = c.GetContact(0);
            Vector2 n = contact.normal;
            // Make sure the normal points from the ground toward the wheel centre.
            if (Vector2.Dot(n, (Vector2)transform.position - contact.point) < 0f) n = -n;

            GroundNormal = n;
            GroundPoint = contact.point;
            var mat = c.collider.sharedMaterial;
            GroundFriction = mat != null ? mat.friction : 1f;
            lastGroundTime = Time.fixedTime;
        }
    }
}
