using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Plays one-shot sound effects from a small pool of 2D voices, panned left/right by where
    /// the sound happens on screen. Call SfxPlayer.Play(clip, volume, pitch, worldPosition).
    /// </summary>
    public class SfxPlayer : MonoBehaviour
    {
        public static SfxPlayer Instance { get; private set; }

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(4, 32)] public int voices = 16;
        [Tooltip("How strongly sounds pan with their screen position.")]
        [Range(0f, 1f)] public float panAmount = 0.7f;

        AudioSource[] pool;
        int next;
        Camera cam;

        public static float Master => Instance != null ? Instance.masterVolume : 1f;

        void Awake()
        {
            Instance = this;
            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var go = new GameObject("Voice " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                pool[i] = s;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public static AudioClip Pick(AudioClip[] clips) =>
            clips == null || clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        public static void Play(AudioClip clip, float volume = 1f, float pitch = 1f) =>
            Play(clip, volume, pitch, null);

        public static void Play(AudioClip clip, float volume, float pitch, Vector3? worldPos)
        {
            if (Instance == null || clip == null || volume <= 0.001f) return;
            Instance.PlayInternal(clip, volume, pitch, worldPos);
        }

        void PlayInternal(AudioClip clip, float volume, float pitch, Vector3? worldPos)
        {
            // Prefer a free voice; otherwise steal the oldest.
            AudioSource s = pool[next];
            for (int i = 0; i < pool.Length; i++)
            {
                var c = pool[(next + i) % pool.Length];
                if (!c.isPlaying) { s = c; next = (next + i) % pool.Length; break; }
            }
            next = (next + 1) % pool.Length;

            if (cam == null) cam = Camera.main;
            float pan = 0f;
            if (worldPos.HasValue && cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(worldPos.Value);
                pan = Mathf.Clamp((vp.x - 0.5f) * 2f * panAmount, -panAmount, panAmount);
            }

            s.Stop();
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * masterVolume);
            s.pitch = pitch * Mathf.Lerp(1f, Time.timeScale, 0.5f); // slow-mo lowers pitch a little
            s.panStereo = pan;
            s.Play();
        }
    }
}
