using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// On-screen controls for touch screens: lean back / lean forward bottom left, brake and gas pedals bottom
    /// right, Pause / Respawn / Ghost on the left. Shown on phones and tablets from the start, and on any device
    /// as soon as the screen is touched; hidden again when a keyboard or controller is used. Multi-touch, so you
    /// can hold gas and lean at the same time. TruckInput reads the state.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        /// <summary>The on-screen controls are showing (and the keyboard hint is not).</summary>
        public static bool Active => Mode == 1 || (Mode == 0 && detected);
        static bool detected;

        const string ModeKey = "Ridgeline.TouchControls";
        /// <summary>0 Auto (touch shows them, keys / controller hide them), 1 Always, 2 Off.</summary>
        public static int Mode
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 0), 0, 2);
            set { PlayerPrefs.SetInt(ModeKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }
        public static float Gas { get; private set; }
        public static float Brake { get; private set; }
        /// <summary>-1 lean back (nose up), +1 lean forward (nose down).</summary>
        public static float Tilt { get; private set; }

        static int pauseFrame = -10, respawnFrame = -10, ghostFrame = -10;
        public static bool ConsumePause() => Consume(ref pauseFrame);
        public static bool ConsumeRespawn() => Consume(ref respawnFrame);
        public static bool ConsumeGhost() => Consume(ref ghostFrame);

        // A tap counts for this frame and the next, whichever script reads it first (UI events and game scripts
        // run in no fixed order), and only once.
        static bool Consume(ref int frame)
        {
            if (Time.frameCount - frame > 1) return false;
            frame = -10;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            detected = Application.isMobilePlatform;
            Gas = Brake = Tilt = 0f;
        }

        /// <summary>Keeps <see cref="Active"/> up to date: touch shows the controls, keys or a controller hide them.</summary>
        public static void DetectDevice()
        {
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) detected = true;
            var k = Keyboard.current;
            if (k != null && k.anyKey.wasPressedThisFrame) detected = false;
            var g = Gamepad.current;
            if (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame ||
                              g.leftStick.ReadValue().sqrMagnitude > 0.3f || g.rightTrigger.ReadValue() > 0.3f))
                detected = false;
        }

        HoldButton gas, brake, leanBack, leanForward;
        CanvasGroup group, hudGroup;

        public static TouchControls Build(Transform parent)
        {
            var rt = Ui.Stretch(Ui.Rect("Touch Controls", parent));
            var tc = rt.gameObject.AddComponent<TouchControls>();
            // The HUD's own group doesn't take clicks; this one does, and follows the HUD's fade (finish) by hand.
            tc.hudGroup = parent.GetComponentInParent<CanvasGroup>();
            tc.group = rt.gameObject.AddComponent<CanvasGroup>();
            tc.group.ignoreParentGroups = true;
            var bl = new Vector2(0f, 0f);
            var br = new Vector2(1f, 0f);
            var tl = new Vector2(0f, 1f);

            tc.leanBack = Pad(rt, "Lean back", "LEAN BACK", bl, new Vector2(40f, 40f), new Vector2(170f, 170f), 180f);
            tc.leanForward = Pad(rt, "Lean forward", "LEAN FWD", bl, new Vector2(230f, 40f), new Vector2(170f, 170f), 0f);
            tc.brake = Pad(rt, "Brake", "BRAKE", br, new Vector2(-230f, 40f), new Vector2(160f, 190f), -1f);
            tc.gas = Pad(rt, "Gas", "GAS", br, new Vector2(-40f, 40f), new Vector2(170f, 250f), -1f);
            tc.gas.idle = new Color(0.25f, 0.55f, 0.27f, 0.75f);

            Small(rt, "Pause", tl, new Vector2(32f, -172f), () => pauseFrame = Time.frameCount);
            Small(rt, "Respawn", tl, new Vector2(32f, -238f), () => respawnFrame = Time.frameCount);
            Small(rt, "Ghost", tl, new Vector2(32f, -304f), () => ghostFrame = Time.frameCount);
            return tc;
        }

        /// <summary>A big hold-to-use pad. arrowAngle &lt; 0 = no arrow (pedals), else a triangle pointing that way.</summary>
        static HoldButton Pad(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, float arrowAngle)
        {
            var bg = Ui.Box(parent, name, Ui.HudPanel, 1f);
            bg.raycastTarget = true;
            Ui.Place(bg.rectTransform, anchor, pos, size);
            var frame = Ui.Box(bg.transform, "Frame", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.8f), 1f, true);
            Ui.Stretch(frame.rectTransform);
            if (arrowAngle >= 0f)
            {
                var arrow = Ui.Rect("Arrow", bg.transform).gameObject.AddComponent<Image>();
                arrow.sprite = Ui.Triangle;
                arrow.color = Ui.Cream;
                arrow.raycastTarget = false;
                Ui.Place(arrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(64f, 64f));
                arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, arrowAngle);
            }
            var t = Ui.HudText(bg.transform, "Label", Ui.FontHeavy, 22, TextAnchor.LowerCenter, Ui.Cream);
            Ui.Stretch(t.rectTransform).offsetMin = new Vector2(0f, 14f);
            t.text = label;
            var hb = bg.gameObject.AddComponent<HoldButton>();
            hb.target = bg;
            hb.idle = bg.color;
            return hb;
        }

        static void Small(Transform parent, string label, Vector2 anchor, Vector2 pos, Action onPress)
        {
            var bg = Ui.Box(parent, label, Ui.HudPanel, 2f);
            bg.raycastTarget = true;
            Ui.Place(bg.rectTransform, anchor, pos, new Vector2(150f, 56f));
            var t = Ui.HudText(bg.transform, "Label", Ui.Font, 22, TextAnchor.MiddleCenter, Ui.Cream);
            Ui.Stretch(t.rectTransform);
            t.text = label;
            var hb = bg.gameObject.AddComponent<HoldButton>();
            hb.target = bg;
            hb.idle = bg.color;
            hb.onPress = onPress;
        }

        void Update()
        {
            DetectDevice();
            float hud = hudGroup != null ? hudGroup.alpha : 1f;
            bool on = Active && hud > 0.5f;
            group.alpha = Active ? hud : 0f;
            group.blocksRaycasts = on;
            group.interactable = on;
            Gas = on && gas.Held ? 1f : 0f;
            Brake = on && brake.Held ? 1f : 0f;
            Tilt = on ? (leanForward.Held ? 1f : 0f) - (leanBack.Held ? 1f : 0f) : 0f;
        }

        void OnDisable() { Gas = Brake = Tilt = 0f; }
    }

    /// <summary>Pressed while any finger (or the mouse) is down on it; brightens while held.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Image target;
        public Color idle;
        public Action onPress;
        int pointers;

        public bool Held => pointers > 0;

        public void OnPointerDown(PointerEventData e)
        {
            pointers++;
            onPress?.Invoke();
            Refresh();
        }

        public void OnPointerUp(PointerEventData e)
        {
            pointers = Mathf.Max(0, pointers - 1);
            Refresh();
        }

        void OnDisable() { pointers = 0; Refresh(); }

        void Refresh()
        {
            if (target != null) target.color = Held ? Color.Lerp(idle, Ui.Accent, 0.6f) : idle;
        }
    }
}
