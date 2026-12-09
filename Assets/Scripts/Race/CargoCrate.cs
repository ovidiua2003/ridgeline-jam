using UnityEngine;

namespace Ridgeline
{
    /// <summary>A loose crate in the truck bed. Crates still aboard at the finish take time off your run.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class CargoCrate : MonoBehaviour
    {
        public bool Lost { get; set; }
        public Vector2 LocalSlot { get; private set; }

        Rigidbody2D rb;

        void Awake() => rb = GetComponent<Rigidbody2D>();

        /// <summary>Remember where this crate sits relative to the truck body.</summary>
        public void CaptureSlot(Transform truckBody) => LocalSlot = truckBody.InverseTransformPoint(transform.position);

        public void ResetTo(Vector2 pos)
        {
            rb.position = pos;
            rb.rotation = 0f;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, transform.position.z), Quaternion.identity);
        }
    }
}
