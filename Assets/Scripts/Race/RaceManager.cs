using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ridgeline
{
    /// <summary>
    /// Runs one level: timer (starts on first gas), checkpoints, respawns, cargo tracking,
    /// the finish (time minus cargo bonus, medal, best time) and instant restart.
    /// </summary>
    public class RaceManager : MonoBehaviour
    {
        public enum State { Ready, Running, Finished }

        public static RaceManager Instance { get; private set; }

        [Header("References")]
        public TruckController truck;
        public CameraRig cameraRig;
        public RaceHud hud;
        public GameMenu menu;
        public CargoCrate[] crates;

        [Header("Rules")]
        [Tooltip("Falling below this height respawns at the last checkpoint.")]
        public float killY = -15f;
        [Tooltip("Seconds taken off the final time per crate delivered.")]
        public float crateBonusSeconds = 2f;
        [Tooltip("A crate outside the bed this long is lost for the run (it can bounce back in before that).")]
        public float cargoLostDelay = 1.25f;
        [Tooltip("Area around the bed (truck-body local space) where a crate counts as aboard.")]
        public Rect cargoArea = new Rect(-2.2f, -0.3f, 2.8f, 2.8f);
        [Tooltip("Crate centre above this height (truck-body local) counts as 'at risk' (HUD warning).")]
        public float cargoRiskHeight = 1.0f;
        [Tooltip("Time scale and real-time duration of the slow-mo when a crate is lost.")]
        public float lostSlowMoScale = 0.35f;
        public float lostSlowMoDuration = 0.45f;

        [Header("Repairs")]
        [Tooltip("Seconds added when a respawn repairs a damaged truck: Easy, Medium, Hard.")]
        public Vector3 repairPenalty = new Vector3(5f, 5f, 10f);

        [Header("Medals (final time in seconds)")]
        public float goldTime = 45f;
        public float silverTime = 55f;
        public float bronzeTime = 70f;

        [Header("Ghost")]
        public GhostPlayer ghost;
        [Tooltip("Ghost recording samples per second.")]
        public float ghostSampleRate = 30f;

        [Header("Big jump slow-mo")]
        [Range(0.1f, 1f)] public float apexSlowMoScale = 0.4f;
        public float apexSlowMoDuration = 0.55f;

        [Header("Sounds")]
        public AudioClip checkpointClip;
        public AudioClip cleanLandingClip;
        public AudioClip flipClip;
        public AudioClip cargoLostClip;
        public AudioClip finishClip;

        [Header("Physics")]
        [Tooltip("Physics steps per second. 100 keeps suspension and fast jumps stable.")]
        public float physicsRate = 100f;

        public State CurrentState { get; private set; } = State.Ready;
        public float RaceTime { get; private set; }

        Vector2 startPosition;
        Checkpoint lastCheckpoint;
        float[] crateOutTime;

        static readonly Color Green = new Color(0.45f, 1f, 0.45f);
        static readonly Color Orange = new Color(1f, 0.7f, 0.2f);
        static readonly Color Yellow = new Color(1f, 0.9f, 0.3f);
        static readonly Color Red = new Color(1f, 0.35f, 0.3f);
        static readonly Color Grey = new Color(0.85f, 0.85f, 0.85f);

        public LevelId Id { get; private set; } = LevelId.TestTrack;
        public bool IsRandomLevel => !Id.isTestTrack;
        public string LevelCode => Id.Code;

        string levelKey;
        string LevelKey => levelKey ?? SceneManager.GetActiveScene().name;
        string BestKey => "Ridgeline.Best." + LevelKey;
        string GhostPath => GhostData.PathFor(LevelKey);

        /// <summary>Called by the LevelLoader before Start: per-level save key, medal times and kill height.</summary>
        public void Configure(LevelId id, LevelData data)
        {
            Id = id;
            levelKey = id.SaveKey;
            goldTime = data.gold;
            silverTime = data.silver;
            bronzeTime = data.bronze;
            killY = data.minY - 12f;
        }

        public static float BestTimeFor(LevelId id) => PlayerPrefs.GetFloat("Ridgeline.Best." + id.SaveKey, -1f);

        GhostRecorder recorder;
        GhostData bestGhost;
        TruckDamage damage;
        float repairedPenalty;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 1f / physicsRate;
        }

        void Start()
        {
            startPosition = truck.Body.position;
            crateOutTime = new float[crates.Length];
            foreach (var c in crates) if (c != null) c.CaptureSlot(truck.transform);

            truck.Landed += OnLanded;
            truck.FlipCompleted += OnFlip;
            truck.Crashed += OnCrashed;
            truck.Apex += OnApex;

            damage = truck.GetComponent<TruckDamage>();
            if (damage != null)
            {
                damage.Configure(Id.isTestTrack ? Difficulty.Medium : Id.difficulty);
                damage.Damaged += OnDamaged;
                damage.Exploded += OnExploded;
            }

            recorder = new GhostRecorder(truck, 1f / Mathf.Max(1f, ghostSampleRate));
            bestGhost = GhostData.Load(GhostPath);
            if (ghost != null)
            {
                ghost.source = truck;
                ghost.Build();
                ghost.Load(bestGhost);
            }

            hud.SetLevelInfo(Id, goldTime, silverTime, bronzeTime);
            SetupProgress();
            hud.ShowCenter(
                $"<size=30>{Id.Title}</size>\n" +
                "<b>Deliver the cargo</b>\n" +
                $"<size=34>You're hauling {crates.Length} crates. Each one you bring to the finish\n" +
                $"takes {crateBonusSeconds:0} s off your time. Land smoothly or they'll bounce out!</size>\n\n" +
                "<size=36>Press gas to start</size>");
            UpdateHud();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (truck != null)
            {
                truck.Landed -= OnLanded;
                truck.FlipCompleted -= OnFlip;
                truck.Crashed -= OnCrashed;
                truck.Apex -= OnApex;
            }
            if (damage != null)
            {
                damage.Damaged -= OnDamaged;
                damage.Exploded -= OnExploded;
            }
        }

        void Update()
        {
            if (SceneLoader.Busy) return;
            if (TruckInput.RestartPressed) { Restart(); return; }
            if (GameMenu.Paused || CurrentState == State.Finished) return;

            if (TruckInput.RespawnPressed) Respawn();
            if (TruckInput.GhostTogglePressed && ghost != null)
            {
                ghost.ToggleVisible();
                hud.Popup(ghost.HasGhost ? (ghost.IsShown ? "Ghost on" : "Ghost off") : "No ghost yet: finish a run", Grey);
            }

            if (CurrentState == State.Ready && TruckInput.Throttle > 0.1f)
            {
                CurrentState = State.Running;
                hud.HideCenter();
                hud.SetRunning();
                recorder.Begin();
            }
            if (CurrentState == State.Running)
            {
                RaceTime += Time.deltaTime;
                recorder.Sample(RaceTime);
                if (ghost != null) ghost.SetTime(RaceTime);
            }

            if (truck.Body.position.y < killY) Respawn();
            CheckCargo();
            UpdateHud();
        }

        void UpdateHud()
        {
            hud.SetTimer(RaceTime);
            hud.SetCargo(CratesNotLost(), crates.Length);
            if (damage != null) hud.SetDamage(damage.Damage01, damage.Stage, damage.Destroyed);
            hud.SetProgress(truck.Body.position.x, ghost != null && ghost.IsShown ? ghost.CurrentX : float.NaN);
        }

        readonly List<int> checkpointOrders = new List<int>();

        /// <summary>Feeds the HUD progress bar: start, every checkpoint (by order) and the finish line.</summary>
        void SetupProgress()
        {
            var cps = new List<(int order, float x)>();
            foreach (var cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
                cps.Add((cp.order, cp.transform.position.x));
            cps.Sort((a, b) => a.order.CompareTo(b.order));
            checkpointOrders.Clear();
            foreach (var cp in cps) checkpointOrders.Add(cp.order);
            var finish = FindAnyObjectByType<FinishLine>();
            float finishX = finish != null ? finish.transform.position.x : startPosition.x + 100f;
            hud.SetupProgress(startPosition.x, finishX, cps);
        }

        // ---------- Damage ----------

        void OnCrashed()
        {
            if (damage != null && damage.Destroyed) return; // the player chooses: respawn or restart
            Respawn();
        }

        void OnDamaged(float amount)
        {
            if (cameraRig) cameraRig.Shake(Mathf.Clamp01(amount / 30f) * 0.5f);
            if (amount >= 8f && !damage.Destroyed) hud.Popup($"Truck damaged  -{Mathf.RoundToInt(amount)}%", Orange);
        }

        void OnExploded()
        {
            if (cameraRig) cameraRig.Shake(0.9f);
            SlowMo(0.4f, 0.6f);
            hud.Popup("Truck destroyed!", Red);
            hud.ShowCenter("<b>TRUCK DESTROYED</b>\n<size=32>Backspace / Y: repair and respawn at last checkpoint (time penalty)\nR: restart the level</size>");
        }

        // ---------- Cargo ----------

        bool IsAboard(CargoCrate c)
        {
            Vector2 local = truck.transform.InverseTransformPoint(c.transform.position);
            return cargoArea.Contains(local);
        }

        bool IsAtRisk(CargoCrate c)
        {
            Vector2 local = truck.transform.InverseTransformPoint(c.transform.position);
            return local.y > cargoRiskHeight;
        }

        void CheckCargo()
        {
            bool risk = false;
            for (int i = 0; i < crates.Length; i++)
            {
                var c = crates[i];
                if (c == null || c.Lost) continue;
                if (IsAboard(c))
                {
                    crateOutTime[i] = 0f;
                    if (IsAtRisk(c)) risk = true;
                    continue;
                }

                risk = true;
                crateOutTime[i] += Time.unscaledDeltaTime;
                if (crateOutTime[i] > cargoLostDelay)
                {
                    c.Lost = true;
                    hud.Popup("Cargo lost!", Red);
                    if (cameraRig) cameraRig.Shake(0.2f);
                    SfxPlayer.Play(cargoLostClip, 0.9f, 1f, c.transform.position);
                    SlowMo(lostSlowMoScale, lostSlowMoDuration);
                }
            }
            hud.SetCargoWarning(risk);
        }

        Coroutine slowMo;

        void SlowMo(float scale, float duration)
        {
            if (slowMo != null) StopCoroutine(slowMo);
            slowMo = StartCoroutine(SlowMoRoutine(scale, duration));
        }

        System.Collections.IEnumerator SlowMoRoutine(float scale, float duration)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            // ease back to normal speed
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                Time.timeScale = Mathf.Lerp(scale, 1f, t / 0.2f);
                yield return null;
            }
            Time.timeScale = 1f;
            slowMo = null;
        }

        void OnApex(float height)
        {
            if (CurrentState != State.Running) return;
            SlowMo(apexSlowMoScale, apexSlowMoDuration);
        }

        int CratesNotLost()
        {
            int n = 0;
            foreach (var c in crates) if (c != null && !c.Lost) n++;
            return n;
        }

        int CratesAboard()
        {
            int n = 0;
            foreach (var c in crates) if (c != null && !c.Lost && IsAboard(c)) n++;
            return n;
        }

        // ---------- Checkpoints, respawn, finish ----------

        /// <summary>Returns true if this checkpoint was newly reached.</summary>
        public bool ReachCheckpoint(Checkpoint cp)
        {
            if (CurrentState == State.Finished) return false;
            if (lastCheckpoint != null && cp.order <= lastCheckpoint.order) return false;
            lastCheckpoint = cp;
            recorder?.Split(cp.order, RaceTime);

            hud.CheckpointReached(cp.order);
            int index = checkpointOrders.IndexOf(cp.order) + 1;
            string label = index > 0 ? $"Checkpoint {index}/{checkpointOrders.Count}" : "Checkpoint";
            float ghostSplit = bestGhost != null ? bestGhost.SplitFor(cp.order) : -1f;
            if (ghostSplit >= 0f)
            {
                float d = RaceTime - ghostSplit;
                hud.ShowSplit($"{label}    {(d <= 0f ? "\u2212" : "+")}{Mathf.Abs(d):0.00}s vs best", d <= 0f ? Green : Red);
            }
            else hud.ShowSplit(label, Yellow);
            SfxPlayer.Play(checkpointClip, 0.7f);
            return true;
        }

        public void Respawn()
        {
            if (CurrentState == State.Finished) return;
            Vector2 p = lastCheckpoint != null ? lastCheckpoint.SpawnPosition : startPosition;
            truck.ResetTo(p);
            if (damage != null)
            {
                repairedPenalty = 0f;
                bool wasDestroyed = damage.Destroyed;
                bool wasDamaged = wasDestroyed || damage.Health < 99.5f;
                damage.Repair(100f); // always a fully repaired truck...
                if (wasDestroyed) hud.HideCenter();
                if (wasDamaged && CurrentState == State.Running)
                {
                    // ...but the repair costs time.
                    var d = Id.isTestTrack ? Difficulty.Medium : Id.difficulty;
                    float penalty = d == Difficulty.Hard ? repairPenalty.z : d == Difficulty.Easy ? repairPenalty.x : repairPenalty.y;
                    RaceTime += penalty;
                    repairedPenalty = penalty;
                }
            }

            for (int i = 0; i < crates.Length; i++)
            {
                var c = crates[i];
                if (c == null || c.Lost) continue;
                c.ResetTo(truck.transform.TransformPoint(c.LocalSlot));
                crateOutTime[i] = 0f;
            }

            if (cameraRig) cameraRig.SnapToTarget();
            if (repairedPenalty > 0f) hud.Popup($"Truck repaired   +{repairedPenalty:0}s", Orange);
            else hud.Popup("Respawn", Grey);
        }

        public void Finish()
        {
            if (CurrentState != State.Running) return;
            if (damage != null && damage.Destroyed) return; // a rolling wreck doesn't count
            CurrentState = State.Finished;
            truck.ControlsEnabled = false;
            hud.SetRaceUiVisible(false);
            if (cameraRig) cameraRig.StartCinematic();
            SfxPlayer.Play(finishClip, 0.9f);

            int aboard = CratesAboard();
            float bonus = aboard * crateBonusSeconds;
            float final = Mathf.Max(0f, RaceTime - bonus);

            string medal;
            if (final <= goldTime) medal = "<color=#FFD54A>GOLD</color>";
            else if (final <= silverTime) medal = "<color=#D9E1E8>SILVER</color>";
            else if (final <= bronzeTime) medal = "<color=#D08A4E>BRONZE</color>";
            else medal = $"No medal (bronze is {RaceHud.FormatTime(bronzeTime)})";

            float best = PlayerPrefs.GetFloat(BestKey, float.MaxValue);
            bool newBest = final < best;
            var run = recorder?.Finish(final);
            if (newBest)
            {
                best = final;
                PlayerPrefs.SetFloat(BestKey, best);
                PlayerPrefs.Save();
                if (run != null)
                {
                    try { run.Save(GhostPath); WebBridge.SyncFiles(); }
                    catch (System.Exception e) { Debug.LogWarning("[Ridgeline] Could not save ghost: " + e.Message); }
                }
            }

            string results =
                "<b>FINISH!</b>\n" +
                $"Time  {RaceHud.FormatTime(RaceTime)}\n" +
                $"Cargo  {aboard}/{crates.Length}   (-{bonus:0.0}s)\n" +
                (damage != null ? $"Truck  {Mathf.RoundToInt(damage.Health)}%  ({damage.Stage})\n" : "") +
                $"<b>Final  {RaceHud.FormatTime(final)}</b>   {medal}\n" +
                (newBest ? "<color=#7CFF7C>New best!</color>" : $"Best  {RaceHud.FormatTime(best)}") +
                $"\n<size=26>Gold {RaceHud.FormatTime(goldTime)}  ·  Silver {RaceHud.FormatTime(silverTime)}  ·  Bronze {RaceHud.FormatTime(bronzeTime)}</size>";
            if (menu != null) menu.ShowResults(results);
            else hud.ShowCenter(results + "\n<size=32>Press R to drive again</size>");
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneLoader.Reload();
        }

        // ---------- Feedback ----------

        void OnLanded(LandingInfo info)
        {
            if (cameraRig) cameraRig.Shake(Mathf.Clamp01(info.impactSpeed / 30f) * 0.6f);
            if (CurrentState == State.Finished) return;

            if (info.clean)
            {
                hud.Popup(info.bigAir ? "Big air + clean landing!" : "Clean landing!", Green);
                SfxPlayer.Play(cleanLandingClip, 0.5f);
            }
            else if (info.bigAir) hud.Popup("Big air!", Orange);
        }

        void OnFlip(int count)
        {
            if (CurrentState == State.Finished) return;
            hud.Popup(count > 1 ? $"{count}x Flip!" : "Flip!", Orange);
            SfxPlayer.Play(flipClip, 0.5f, 1f + 0.08f * (count - 1));
        }
    }
}
