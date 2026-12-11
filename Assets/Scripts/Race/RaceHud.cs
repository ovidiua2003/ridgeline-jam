using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// In-race HUD, built from code on Awake in the title-art palette (dark brown panels, orange edges, cream text, Inter):
    /// top-left cargo crates + truck health bar, top-centre timer with checkpoint splits, top-right level code and
    /// medal targets, bottom track progress (checkpoints, ghost, finish), popups, a centre message card and a
    /// controls hint that fades once the race is under way and follows keyboard / controller.
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        static readonly Color HealthGood = new Color(0.47f, 0.80f, 0.32f);
        static readonly Color HealthWorn = new Color(0.97f, 0.80f, 0.25f);
        static readonly Color HealthBad = new Color(0.95f, 0.52f, 0.15f);
        static readonly Color HealthCritical = new Color(0.92f, 0.27f, 0.22f);
        static readonly Color LostRed = new Color(0.92f, 0.30f, 0.25f);
        static readonly Color TruckGreen = new Color(0.25f, 0.55f, 0.27f);
        static readonly Color CrateSlat = new Color(0.55f, 0.30f, 0.08f, 0.9f);
        static readonly Color Gold = new Color(1f, 0.835f, 0.29f);
        static readonly Color Silver = new Color(0.85f, 0.88f, 0.91f);
        static readonly Color Bronze = new Color(0.82f, 0.54f, 0.31f);
        static Color FrameColor => new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.85f);

        RectTransform root;
        CanvasGroup rootGroup;
        float rootAlphaTarget = 1f;

        // Cargo + truck
        RectTransform cargoPanel, pipRow, healthTrack, healthFill;
        Image cargoFrame, healthFillImg;
        Text stageText;
        readonly List<Image> pips = new List<Image>();
        int pipsFilled = -1;

        // Timer + splits
        Image timerBg;
        RectTransform timerRow;
        readonly List<Text> timerCells = new List<Text>();
        string timerShown = "";
        Image splitPill;
        Text splitText;
        CanvasGroup splitGroup;
        float splitShownAt = -10f;

        // Level info
        Text codeText, subText;
        readonly Text[] medalTimes = new Text[3];

        // Messages
        Text popupText;
        RectTransform centerCard;
        Text centerText;

        // Progress
        RectTransform progBar, progTrack, progFill, truckMarker, ghostMarker;
        readonly List<(int order, Image tick)> ticks = new List<(int, Image)>();
        float progStart, progEnd = 1f;
        bool hasProgress;

        // Controls hint
        Text controlsText;
        CanvasGroup controlsGroup;
        bool usingPad, controlsBuilt;
        float runStart = -1f;

        const float ControlsVisibleSeconds = 6f;
        const float SplitVisibleSeconds = 3f;

        void Awake() => Build();

        // ================================================================ public API (called by RaceManager)

        public static string FormatTime(float t)
        {
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return $"{m}:{s:00.00}";
        }

        static string FormatShort(float t)
        {
            int total = Mathf.RoundToInt(t);
            return $"{total / 60}:{total % 60:00}";
        }

        /// <summary>Top-right panel: level code, difficulty and theme, medal target times.</summary>
        public void SetLevelInfo(LevelId id, float gold, float silver, float bronze)
        {
            codeText.text = id.isTestTrack ? "Test Track" : id.Code;
            subText.text = id.isTestTrack ? "Hand-built course" : $"{id.difficulty}  ·  {ThemeInfo.Name(id.theme)}";
            medalTimes[0].text = FormatShort(gold);
            medalTimes[1].text = FormatShort(silver);
            medalTimes[2].text = FormatShort(bronze);
        }

        public void SetLevelName(string name) { if (codeText) codeText.text = name; }

        public void SetTimer(float t)
        {
            string s = FormatTime(t);
            if (s == timerShown) return;
            if (s.Length != timerShown.Length) BuildTimerCells(s);
            for (int i = 0; i < s.Length; i++) timerCells[i].text = s[i].ToString();
            timerShown = s;
        }

        /// <summary>Shows a short line under the timer (checkpoint split) for a few seconds.</summary>
        public void ShowSplit(string text, Color color)
        {
            splitText.text = text;
            splitText.color = color;
            splitPill.rectTransform.sizeDelta = new Vector2(splitText.preferredWidth + 40f, 40f);
            splitShownAt = Time.unscaledTime;
        }

        bool cargoWarning;
        int lastRemaining = -1;
        float cargoDropFlash = -10f;

        public void SetCargo(int remaining, int total)
        {
            EnsurePips(total);
            if (lastRemaining >= 0 && remaining < lastRemaining) cargoDropFlash = Time.unscaledTime;
            lastRemaining = remaining;
            if (remaining == pipsFilled) return;
            pipsFilled = remaining;
            for (int i = 0; i < pips.Count; i++)
            {
                bool full = i < remaining;
                pips[i].sprite = full ? Ui.Rounded : Ui.Ring;
                pips[i].color = full ? Ui.Accent : LostRed;
                pips[i].transform.GetChild(0).gameObject.SetActive(full);
            }
        }

        /// <summary>Pulse the cargo panel while a crate is bouncing loose.</summary>
        public void SetCargoWarning(bool atRisk) => cargoWarning = atRisk;

        float damage01;
        bool destroyed;

        /// <summary>Truck health bar: green, yellow, orange, then red and flashing when critical.</summary>
        public void SetDamage(float d01, string stage, bool isDestroyed)
        {
            damage01 = d01;
            destroyed = isDestroyed;
            float health = isDestroyed ? 0f : 1f - d01;
            healthFill.anchorMax = new Vector2(Mathf.Clamp01(health), 1f);
            healthFillImg.enabled = health > 0.01f;
            stageText.text = isDestroyed ? "DESTROYED" : $"{stage}  {Mathf.RoundToInt(health * 100f)}%";
        }

        /// <summary>Lays out the bottom progress bar: start, checkpoint ticks (by order), finish.</summary>
        public void SetupProgress(float startX, float finishX, IList<(int order, float x)> checkpoints)
        {
            progStart = startX;
            progEnd = Mathf.Max(finishX, startX + 1f);
            foreach (var t in ticks) Destroy(t.tick.gameObject);
            ticks.Clear();
            foreach (var cp in checkpoints)
            {
                var tick = Ui.Box(progTrack, "Checkpoint " + cp.order, Ui.Cream, 10f);
                float f = Mathf.InverseLerp(progStart, progEnd, cp.x);
                var rt = tick.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(5f, 22f);
                rt.anchoredPosition = Vector2.zero;
                ticks.Add((cp.order, tick));
            }
            ghostMarker.SetAsLastSibling();
            truckMarker.SetAsLastSibling();
            hasProgress = true;
            progTrack.parent.gameObject.SetActive(true);
        }

        /// <summary>Moves the truck and ghost markers. Pass NaN for the ghost when it's hidden or absent.</summary>
        public void SetProgress(float truckX, float ghostX)
        {
            if (!hasProgress) return;
            float f = Mathf.InverseLerp(progStart, progEnd, truckX);
            truckMarker.anchorMin = truckMarker.anchorMax = new Vector2(f, 0.5f);
            progFill.anchorMax = new Vector2(f, 1f);
            bool showGhost = !float.IsNaN(ghostX);
            if (ghostMarker.gameObject.activeSelf != showGhost) ghostMarker.gameObject.SetActive(showGhost);
            if (showGhost)
            {
                float g = Mathf.InverseLerp(progStart, progEnd, ghostX);
                ghostMarker.anchorMin = ghostMarker.anchorMax = new Vector2(g, 0.5f);
            }
        }

        public void CheckpointReached(int order)
        {
            foreach (var t in ticks)
            {
                if (t.order != order) continue;
                t.tick.color = Ui.Accent;
                t.tick.rectTransform.sizeDelta = new Vector2(7f, 26f);
            }
        }

        /// <summary>The race has started: the controls hint fades out after a few seconds.</summary>
        public void SetRunning() => runStart = Time.unscaledTime;

        /// <summary>Fades the whole race HUD in or out (out for the finish cinematic and results).</summary>
        public void SetRaceUiVisible(bool visible) => rootAlphaTarget = visible ? 1f : 0f;

        const float PopupDuration = 1.3f;
        float popupStart = -10f;
        Color popupColor = Color.white;

        public void Popup(string msg, Color color)
        {
            popupText.text = msg;
            popupColor = color;
            popupStart = Time.unscaledTime;
        }

        public void ShowCenter(string msg)
        {
            centerText.text = msg;
            centerCard.gameObject.SetActive(true);
        }

        public void HideCenter() { if (centerCard) centerCard.gameObject.SetActive(false); }

        // ================================================================ per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, rootAlphaTarget, dt * 3f);

            UpdateCargo();
            UpdateHealthColor();
            UpdateSplit();
            UpdatePopup();
            UpdateControls();
        }

        void UpdateCargo()
        {
            float sinceDrop = Time.unscaledTime - cargoDropFlash;
            if (sinceDrop < 1.2f)
            {
                cargoFrame.color = LostRed;
                cargoPanel.localScale = Vector3.one * (1f + 0.12f * Mathf.Max(0f, 1f - sinceDrop / 0.25f));
                return;
            }
            cargoPanel.localScale = Vector3.one;
            if (cargoWarning)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
                cargoFrame.color = Color.Lerp(FrameColor, LostRed, pulse);
            }
            else cargoFrame.color = FrameColor;
        }

        void UpdateHealthColor()
        {
            Color c = damage01 < 0.3f ? HealthGood : damage01 < 0.6f ? HealthWorn : damage01 < 0.85f ? HealthBad : HealthCritical;
            float flash = destroyed || damage01 >= 0.85f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f) : 0f;
            healthFillImg.color = Color.Lerp(c, Color.white, flash * 0.45f);
            stageText.color = destroyed || damage01 >= 0.85f ? Color.Lerp(HealthCritical, Ui.Cream, flash) : Ui.Cream;
        }

        void UpdateSplit()
        {
            float age = Time.unscaledTime - splitShownAt;
            splitGroup.alpha = age < SplitVisibleSeconds ? 1f : Mathf.Clamp01(1f - (age - SplitVisibleSeconds) / 0.5f);
        }

        void UpdatePopup()
        {
            float age = Time.unscaledTime - popupStart;
            if (age >= PopupDuration) { popupText.enabled = false; return; }
            popupText.enabled = true;
            float alpha = 1f - Mathf.Clamp01((age - 0.8f) / 0.5f);
            popupText.color = new Color(popupColor.r, popupColor.g, popupColor.b, alpha);
            float punch = 1f + 0.3f * Mathf.Max(0f, 1f - age / 0.15f);
            popupText.rectTransform.localScale = Vector3.one * punch;
        }

        void UpdateControls()
        {
            bool pad = usingPad;
            var g = Gamepad.current;
            if (g != null && (g.leftStick.ReadValue().sqrMagnitude > 0.1f || g.dpad.ReadValue().sqrMagnitude > 0.1f ||
                              g.rightTrigger.ReadValue() > 0.2f || g.leftTrigger.ReadValue() > 0.2f ||
                              g.buttonSouth.isPressed || g.buttonNorth.isPressed || g.startButton.isPressed || g.selectButton.isPressed))
                pad = true;
            var k = Keyboard.current;
            if (k != null && k.anyKey.isPressed) pad = false;
            if (pad != usingPad || !controlsBuilt)
            {
                usingPad = pad;
                controlsBuilt = true;
                controlsText.text = pad ? ControlsPad : ControlsKeyboard;
            }

            // Touch: the on-screen buttons replace the hint, and the progress bar narrows to fit between them.
            progBar.sizeDelta = new Vector2(TouchControls.Active ? 900f : 1340f, progBar.sizeDelta.y);
            if (TouchControls.Active) controlsGroup.alpha = 0f;
            else if (runStart < 0f) controlsGroup.alpha = 1f;
            else controlsGroup.alpha = 1f - Mathf.Clamp01((Time.unscaledTime - runStart - ControlsVisibleSeconds) / 1f);
        }

        static string Key(string k) => $"<color=#FAC775>{k}</color>";
        static readonly string ControlsKeyboard =
            $"{Key("W")} gas      {Key("S")} brake / reverse      {Key("A  D")} tilt      {Key("Backspace")} respawn      {Key("R")} restart      {Key("G")} ghost      {Key("Esc")} menu";
        static readonly string ControlsPad =
            $"{Key("RT")} gas      {Key("LT")} brake / reverse      {Key("Left stick")} tilt      {Key("Y")} respawn      {Key("Back")} ghost      {Key("Start")} menu";

        // ================================================================ building

        void Build()
        {
            root = Ui.Stretch(Ui.Rect("Race HUD", transform));
            root.SetAsFirstSibling(); // pause and results menus draw on top
            rootGroup = root.gameObject.AddComponent<CanvasGroup>();
            rootGroup.blocksRaycasts = false;
            rootGroup.interactable = false;

            BuildCargoPanel();
            BuildTimer();
            BuildLevelPanel();
            BuildProgress();
            BuildMessages();
            BuildControls();
            TouchControls.Build(root);
        }

        static Image HudPanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, out Image frame)
        {
            var bg = Ui.Box(parent, name, Ui.HudPanel);
            Ui.Place(bg.rectTransform, anchor, pos, size);
            frame = Ui.Box(bg.transform, "Frame", FrameColor, 1f, true);
            Ui.Stretch(frame.rectTransform);
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return bg;
        }

        static Text PanelText(Transform parent, string name, Font f, int size, TextAnchor align, Color color, Vector2 anchor, Vector2 pos, Vector2 boxSize)
        {
            var t = Ui.HudText(parent, name, f, size, align, color);
            Ui.Place(t.rectTransform, anchor, pos, boxSize);
            return t;
        }

        void BuildCargoPanel()
        {
            var tl = new Vector2(0f, 1f);
            var bg = HudPanel(root, "Cargo and Truck", tl, new Vector2(32f, -28f), new Vector2(300f, 124f), out cargoFrame);
            cargoPanel = bg.rectTransform;

            PanelText(cargoPanel, "Cargo Label", Ui.FontHeavy, 17, TextAnchor.UpperLeft, Ui.Sand, tl, new Vector2(22f, -14f), new Vector2(200f, 24f)).text = "CARGO";
            pipRow = Ui.Place(Ui.Rect("Crates", cargoPanel), tl, new Vector2(22f, -42f), new Vector2(256f, 30f));

            PanelText(cargoPanel, "Truck Label", Ui.FontHeavy, 17, TextAnchor.UpperLeft, Ui.Sand, tl, new Vector2(22f, -82f), new Vector2(120f, 24f)).text = "TRUCK";
            stageText = PanelText(cargoPanel, "Truck Stage", Ui.Font, 17, TextAnchor.UpperRight, Ui.Cream, new Vector2(1f, 1f), new Vector2(-22f, -82f), new Vector2(200f, 24f));

            var track = Ui.Box(cargoPanel, "Health", new Color(1f, 1f, 1f, 0.15f), 4f);
            healthTrack = Ui.Place(track.rectTransform, tl, new Vector2(22f, -106f), new Vector2(256f, 10f));
            healthFillImg = Ui.Box(healthTrack, "Fill", HealthGood, 4f);
            healthFill = healthFillImg.rectTransform;
            healthFill.anchorMin = Vector2.zero;
            healthFill.anchorMax = Vector2.one;
            healthFill.offsetMin = healthFill.offsetMax = Vector2.zero;
            stageText.text = "Fine  100%";
        }

        void EnsurePips(int total)
        {
            if (pips.Count == total) return;
            foreach (var p in pips) Destroy(p.gameObject);
            pips.Clear();
            pipsFilled = -1;
            var tl = new Vector2(0f, 1f);
            for (int i = 0; i < total; i++)
            {
                var p = Ui.Box(pipRow, "Crate " + i, Ui.Accent, 3f);
                Ui.Place(p.rectTransform, tl, new Vector2(i * 38f, 0f), new Vector2(30f, 30f));
                var slat = Ui.Box(p.transform, "Slat", CrateSlat, 8f);
                Ui.Place(slat.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 4f));
                pips.Add(p);
            }
            float w = Mathf.Max(300f, 44f + total * 38f - 8f);
            cargoPanel.sizeDelta = new Vector2(w, cargoPanel.sizeDelta.y);
            healthTrack.sizeDelta = new Vector2(w - 44f, healthTrack.sizeDelta.y);
        }

        void BuildTimer()
        {
            var top = new Vector2(0.5f, 1f);
            timerBg = Ui.Box(root, "Timer", Ui.HudPanel);
            Ui.Place(timerBg.rectTransform, top, new Vector2(0f, -24f), new Vector2(260f, 84f));
            timerRow = Ui.Stretch(Ui.Rect("Digits", timerBg.transform));
            var h = timerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.spacing = 0f;
            SetTimer(0f);

            splitPill = Ui.Box(root, "Split", Ui.HudPanel);
            Ui.Place(splitPill.rectTransform, top, new Vector2(0f, -118f), new Vector2(240f, 40f));
            splitGroup = splitPill.gameObject.AddComponent<CanvasGroup>();
            splitGroup.alpha = 0f;
            splitText = Ui.HudText(splitPill.transform, "Text", Ui.Font, 22, TextAnchor.MiddleCenter, Ui.Cream);
            Ui.Stretch(splitText.rectTransform);
        }

        /// <summary>The timer uses one fixed-width cell per character so the digits don't jiggle as they change.</summary>
        void BuildTimerCells(string s)
        {
            foreach (var c in timerCells) Destroy(c.gameObject);
            timerCells.Clear();
            float width = 0f;
            foreach (char ch in s)
            {
                bool digit = char.IsDigit(ch);
                var t = Ui.HudText(timerRow, "Cell", Ui.FontHeavy, 56, TextAnchor.MiddleCenter, Ui.Cream);
                var le = t.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.minWidth = digit ? 36f : 16f;
                width += le.preferredWidth;
                timerCells.Add(t);
            }
            timerBg.rectTransform.sizeDelta = new Vector2(width + 56f, timerBg.rectTransform.sizeDelta.y);
        }

        void BuildLevelPanel()
        {
            var tr = new Vector2(1f, 1f);
            var bg = HudPanel(root, "Level", tr, new Vector2(-32f, -28f), new Vector2(340f, 116f), out var frame);
            frame.color = new Color(FrameColor.r, FrameColor.g, FrameColor.b, 0.35f);
            var p = bg.rectTransform;
            codeText = PanelText(p, "Code", Ui.Font, 26, TextAnchor.UpperRight, Ui.Cream, tr, new Vector2(-22f, -14f), new Vector2(300f, 32f));
            subText = PanelText(p, "Info", Ui.Font, 19, TextAnchor.UpperRight, Ui.Sand, tr, new Vector2(-22f, -50f), new Vector2(300f, 26f));

            var row = Ui.Place(Ui.Rect("Medals", p), tr, new Vector2(-22f, -82f), new Vector2(300f, 24f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleRight;
            h.childControlWidth = true;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.spacing = 7f;
            Color[] colors = { Gold, Silver, Bronze };
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) Ui.Rect("Gap", row).gameObject.AddComponent<LayoutElement>().preferredWidth = 8f;
                var dot = Ui.Rect("Medal", row).gameObject.AddComponent<Image>();
                dot.sprite = Ui.Disc;
                dot.color = colors[i];
                dot.raycastTarget = false;
                dot.rectTransform.sizeDelta = new Vector2(14f, 14f);
                dot.gameObject.AddComponent<LayoutElement>().preferredWidth = 14f;
                var t = Ui.HudText(row, "Time", Ui.FontRegular, 19, TextAnchor.MiddleLeft, Ui.Cream);
                t.rectTransform.sizeDelta = new Vector2(60f, 24f);
                medalTimes[i] = t;
            }
        }

        void BuildProgress()
        {
            var bottom = new Vector2(0.5f, 0f);
            var bar = Ui.Box(root, "Progress", new Color(Ui.HudPanel.r, Ui.HudPanel.g, Ui.HudPanel.b, 0.6f));
            Ui.Place(bar.rectTransform, bottom, new Vector2(0f, 62f), new Vector2(1340f, 40f));
            progBar = bar.rectTransform;

            var track = Ui.Box(bar.transform, "Track", new Color(1f, 1f, 1f, 0.22f), 5f);
            progTrack = track.rectTransform;
            progTrack.anchorMin = new Vector2(0f, 0.5f);
            progTrack.anchorMax = new Vector2(1f, 0.5f);
            progTrack.offsetMin = new Vector2(34f, -4f);
            progTrack.offsetMax = new Vector2(-62f, 4f);

            var fill = Ui.Box(progTrack, "Fill", Ui.Accent, 5f);
            progFill = fill.rectTransform;
            progFill.anchorMin = Vector2.zero;
            progFill.anchorMax = new Vector2(0f, 1f);
            progFill.offsetMin = progFill.offsetMax = Vector2.zero;

            var start = Marker(progTrack, "Start", Ui.Disc, Ui.Cream, 12f);
            start.anchorMin = start.anchorMax = new Vector2(0f, 0.5f);

            var flag = Ui.Rect("Finish", bar.transform).gameObject.AddComponent<Image>();
            flag.sprite = Ui.Checker;
            flag.raycastTarget = false;
            Ui.Place(flag.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(26f, 20f));
            flag.rectTransform.pivot = new Vector2(1f, 0.5f);
            var o = flag.gameObject.AddComponent<Outline>();
            o.effectColor = Ui.Cream;
            o.effectDistance = new Vector2(2f, -2f);

            ghostMarker = Marker(progTrack, "Ghost", Ui.DiscRing, new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, 0.85f), 24f);
            ghostMarker.gameObject.SetActive(false);

            truckMarker = Marker(progTrack, "Truck", Ui.Disc, Ui.Cream, 28f);
            Marker(truckMarker, "Paint", Ui.Disc, TruckGreen, 21f).anchorMin = new Vector2(0.5f, 0.5f);

            bar.gameObject.SetActive(false); // shown once SetupProgress knows the course
        }

        static RectTransform Marker(Transform parent, string name, Sprite sprite, Color color, float size)
        {
            var img = Ui.Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        void BuildMessages()
        {
            popupText = PanelText(root, "Popup", Ui.FontHeavy, 62, TextAnchor.MiddleCenter, Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(1400f, 100f));
            var outline = popupText.gameObject.AddComponent<Outline>();
            outline.effectColor = Ui.DarkBrown;
            outline.effectDistance = new Vector2(2f, -2f);
            popupText.enabled = false;

            var card = HudPanel(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1080f, 100f), out _);
            card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            card.color = new Color(Ui.HudPanel.r, Ui.HudPanel.g, Ui.HudPanel.b, 0.9f);
            centerCard = card.rectTransform;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(56, 56, 40, 40);
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            centerText = Ui.Label(card.transform, "", 42, TextAnchor.MiddleCenter, Ui.Cream);
            centerText.lineSpacing = 1.1f;
            centerCard.gameObject.SetActive(false);
        }

        void BuildControls()
        {
            controlsText = PanelText(root, "Controls", Ui.FontRegular, 20, TextAnchor.MiddleCenter, new Color(Ui.Cream.r, Ui.Cream.g, Ui.Cream.b, 0.85f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1800f, 30f));
            controlsGroup = controlsText.gameObject.AddComponent<CanvasGroup>();
        }
    }
}
