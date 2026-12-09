using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Plays a collision sound scaled by impact speed. Put it on any physics prop (logs, crates).
    /// When two ImpactSound objects hit each other, only one of them plays, so log-on-log hits
    /// aren't doubled.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class ImpactSound : MonoBehaviour
    {
        public AudioClip[] clips;
        [Tooltip("Impacts slower than this (m/s, along the contact normal) are silent.")]
        public float minSpeed = 1f;
        [Tooltip("Impact speed that plays at full volume.")]
        public float fullVolumeSpeed = 7f;
        [Range(0f, 1f)] public float volume = 0.8f;
        public Vector2 pitchRange = new Vector2(0.9f, 1.1f);
        [Tooltip("Minimum seconds between sounds from this object.")]
        public float cooldown = 0.08f;

        float lastPlay = -10f;

        // Simple per-object number used to pick which of two colliding props plays the sound.
        static int nextId;
        int id;

        void Awake() => id = ++nextId;

        void OnCollisionEnter2D(Collision2D c)
        {
            if (Time.time - lastPlay < cooldown) return;

            // Two sounding props colliding: let only one of them play.
            if (c.rigidbody != null && c.rigidbody.TryGetComponent<ImpactSound>(out var other) &&
                other.id < id)
                return;

            Vector2 point = c.contactCount > 0 ? c.GetContact(0).point : (Vector2)transform.position;
            float speed = c.contactCount > 0
                ? Mathf.Abs(Vector2.Dot(c.relativeVelocity, c.GetContact(0).normal))
                : c.relativeVelocity.magnitude;
            if (speed < minSpeed) return;

            lastPlay = Time.time;
            float k = Mathf.Clamp01((speed - minSpeed) / Mathf.Max(0.01f, fullVolumeSpeed - minSpeed));
            float pitch = Random.Range(pitchRange.x, pitchRange.y) * Mathf.Lerp(1.05f, 0.92f, k); // harder hits sound lower
            SfxPlayer.Play(SfxPlayer.Pick(clips), volume * Mathf.Lerp(0.2f, 1f, k), pitch, (Vector3)point);
        }
    }
}
