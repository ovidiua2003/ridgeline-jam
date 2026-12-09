using UnityEngine;

namespace Ridgeline
{
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Checkpoints must be reached in increasing order.")]
        public int order;
        [Tooltip("Where the truck body respawns, relative to this object.")]
        public Vector2 spawnOffset = new Vector2(0f, 1.6f);
        public Renderer flag;
        public Color reachedColor = new Color(0.3f, 0.9f, 0.35f);

        public Vector2 SpawnPosition => (Vector2)transform.position + spawnOffset;

        void OnTriggerEnter2D(Collider2D other)
        {
            var rb = other.attachedRigidbody;
            if (rb == null || !rb.TryGetComponent<TruckController>(out _)) return;
            if (RaceManager.Instance != null && RaceManager.Instance.ReachCheckpoint(this))
                MarkReached();
        }

        void MarkReached()
        {
            if (flag == null) return;
            var mpb = new MaterialPropertyBlock();
            flag.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", reachedColor);
            flag.SetPropertyBlock(mpb);
        }
    }
}
