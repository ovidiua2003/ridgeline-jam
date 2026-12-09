using UnityEngine;

namespace Ridgeline
{
    [RequireComponent(typeof(Collider2D))]
    public class FinishLine : MonoBehaviour
    {
        void OnTriggerEnter2D(Collider2D other)
        {
            var rb = other.attachedRigidbody;
            if (rb == null || !rb.TryGetComponent<TruckController>(out _)) return;
            if (RaceManager.Instance != null) RaceManager.Instance.Finish();
        }
    }
}
