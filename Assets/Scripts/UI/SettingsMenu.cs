using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Q = Ridgeline.GraphicsQuality;
using O = Ridgeline.GraphicsQuality.Option;

namespace Ridgeline
{
    /// <summary>
    /// Settings screen with two tabs. Display: window mode, resolution, VSync, frame-rate limit, render scale,
    /// brightness. Graphics: quality preset plus every individual option (changing one makes it "Custom").
    /// Opened from the title menu and the pause menu; Esc / B goes back. Everything applies immediately.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        /// <summary>True while open, so other menus ignore Esc / Start.</summary>
        public static bool IsOpen { get; private set; }
        /// <summary>Frame it closed on (the Esc that closed it shouldn't also unpause the game).</summary>
        public static int ClosedFrame { get; private set; } = -1;

        RectTransform panel, displayPage, graphicsPage;
        Button displayTab, graphicsTab, backButton;
        readonly List<OptionRow> rows = new List<OptionRow>();
        Action onClose;
        float refreshAt;

        static readonly string[] OffOn = { "Off", "On" };

        public static SettingsMenu Create(Transform canvas)
        {
            var rt = Ui.Stretch(Ui.Rect("Settings", canvas));
            var menu = rt.gameObject.AddComponent<SettingsMenu>();
            menu.Build();
            rt.gameObject.SetActive(false);
            return menu;
        }

        public void Open(Action closed)
        {
            onClose = closed;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;
            ShowPage(DisplaySettings.Supported ? displayPage : graphicsPage);
        }

        public void Close()
        {
            gameObject.SetActive(false);
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            onClose?.Invoke();
        }

        void OnDestroy() { if (IsOpen && gameObject.activeSelf) IsOpen = false; }

        void Update()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (g != null && (g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)))
            {
                Close();
                return;
            }
            if (g != null && g.leftShoulder.wasPressedThisFrame) ShowPage(displayPage);
            if (g != null && g.rightShoulder.wasPressedThisFrame) ShowPage(graphicsPage);
            // Window mode and resolution change a frame later: keep the rows in step.
            if (Time.unscaledTime >= refreshAt) { refreshAt = Time.unscaledTime + 0.5f; RefreshAll(); }
        }

        void ShowPage(RectTransform page)
        {
            if (page == displayPage && !DisplaySettings.Supported && displayPage.childCount == 0) page = graphicsPage;
            displayPage.gameObject.SetActive(page == displayPage);
            graphicsPage.gameObject.SetActive(page == graphicsPage);
            var active = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 1f);
            SetTabColor(displayTab, page == displayPage ? active : Ui.ButtonColor);
            SetTabColor(graphicsTab, page == graphicsPage ? active : Ui.ButtonColor);
            RefreshAll();
            Ui.Select(page.GetComponentInChildren<Selectable>());
        }

        static void SetTabColor(Button b, Color c)
        {
            var cb = b.colors;
            cb.normalColor = c;
            b.colors = cb;
        }

        void RefreshAll() { foreach (var r in rows) if (r.isActiveAndEnabled) r.Refresh(); }

        // ---------------------------------------------------------------- building

        void Build()
        {
            var dim = Ui.Stretch(Ui.Rect("Dim", transform)).gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.45f);

            panel = Ui.Panel(transform, "Settings Panel", 860f);
            ((VerticalLayoutGroup)panel.GetComponent<LayoutGroup>()).spacing = 6f;
            Ui.Label(panel, "<b>Settings</b>", 44);

            var tabs = Ui.Row(panel, 56f);
            displayTab = Ui.Button(tabs, "Display", () => ShowPage(displayPage), 56f, 26);
            graphicsTab = Ui.Button(tabs, "Graphics", () => ShowPage(graphicsPage), 56f, 26);
            if (!DisplaySettings.Supported) displayTab.GetComponentInChildren<Text>().text = "Screen";

            displayPage = Page("Display");
            graphicsPage = Page("Graphics");
            BuildDisplay();
            BuildGraphics();

            Ui.Label(panel, "Left / right to change   ·   LB / RB switch tabs   ·   Esc / B to go back", 20, color: new Color(1f, 1f, 1f, 0.55f));
            backButton = Ui.Button(panel, "Back", Close, 56f, 26);
        }

        RectTransform Page(string name)
        {
            var rt = Ui.Rect(name, panel);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 4f;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        OptionRow Row(RectTransform page, string name, Func<string[]> choices, Func<int> get, Action<int> set)
        {
            var rt = Ui.Rect("Option " + name, page);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 44f;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = Color.white;
            var row = rt.gameObject.AddComponent<OptionRow>();
            row.targetGraphic = bg;
            var cb = row.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0.05f);
            cb.highlightedColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.25f);
            cb.selectedColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.35f);
            cb.pressedColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.5f);
            cb.fadeDuration = 0.06f;
            row.colors = cb;

            row.label = Ui.Label(rt, name, 24, TextAnchor.MiddleLeft, Ui.Cream);
            var lrt = row.label.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = new Vector2(0.5f, 1f);
            lrt.offsetMin = new Vector2(18f, 0f); lrt.offsetMax = Vector2.zero;
            row.value = Ui.Label(rt, "", 24, TextAnchor.MiddleCenter, Ui.Sand);
            var vrt = row.value.rectTransform;
            vrt.anchorMin = new Vector2(0.5f, 0f); vrt.anchorMax = Vector2.one;
            vrt.offsetMin = Vector2.zero; vrt.offsetMax = new Vector2(-8f, 0f);

            row.choices = choices;
            row.get = get;
            row.set = v => { set(v); RefreshAll(); };
            rows.Add(row);
            return row;
        }

        static string[] Fixed(params string[] s) => s;

        void BuildDisplay()
        {
            if (DisplaySettings.Supported)
            {
                Row(displayPage, "Display mode",
                    () => DisplaySettings.Modes.Select(DisplaySettings.ModeName).ToArray(),
                    () => Math.Max(0, Array.IndexOf(DisplaySettings.Modes, Screen.fullScreenMode == FullScreenMode.MaximizedWindow ? FullScreenMode.Windowed : Screen.fullScreenMode)),
                    v => DisplaySettings.SetMode(DisplaySettings.Modes[v]));
                Row(displayPage, "Resolution",
                    () => DisplaySettings.Resolutions().Select(r => $"{r.x} × {r.y}").ToArray(),
                    () => Math.Max(0, DisplaySettings.Resolutions().IndexOf(new Vector2Int(Screen.width, Screen.height))),
                    v => DisplaySettings.SetResolution(DisplaySettings.Resolutions()[v]));
                Row(displayPage, "VSync", () => OffOn, () => DisplaySettings.VSync ? 1 : 0, v => DisplaySettings.VSync = v == 1);
                Row(displayPage, "Frame rate limit",
                    () => DisplaySettings.FpsLimits.Select(f => f == 0 ? "Unlimited" : f.ToString())
                          .Select(s => DisplaySettings.VSync ? s + " (VSync on)" : s).ToArray(),
                    () => DisplaySettings.FpsLimitIndex, v => DisplaySettings.FpsLimitIndex = v);
            }
            Row(displayPage, "Render scale",
                () => Q.RenderScales.Select(s => $"{Mathf.RoundToInt(s * 100f)}%").ToArray(),
                () => Q.Get(O.RenderScale), v => Q.Set(O.RenderScale, v));
            Row(displayPage, "Touch controls", () => Fixed("Auto", "Always", "Off"),
                () => TouchControls.Mode, v => TouchControls.Mode = v);
            Row(displayPage, "Brightness",
                () => Enumerable.Range(-Q.BrightnessSteps, Q.BrightnessSteps * 2 + 1).Select(b => b == 0 ? "Default" : (b > 0 ? "+" : "−") + Math.Abs(b)).ToArray(),
                () => Q.Brightness + Q.BrightnessSteps, v => Q.Brightness = v - Q.BrightnessSteps);
        }

        void BuildGraphics()
        {
            Row(graphicsPage, "Quality preset",
                () => Q.IsCustom ? Fixed("Low", "Medium", "High", "Ultra", "Custom") : Fixed("Low", "Medium", "High", "Ultra"),
                () => Q.IsCustom ? 4 : (int)Q.Level,
                v => { if (v < 4) Q.Level = (GraphicsLevel)v; });
            Row(graphicsPage, "Anti-aliasing",
                () => WebBridge.IsWeb ? Fixed("Off", "FXAA", "SMAA") : Fixed("Off", "FXAA", "SMAA", "MSAA 2x", "MSAA 4x", "MSAA 8x"),
                () => (int)Q.AntiAliasingMode, v => Q.Set(O.AntiAliasing, v));
            Option("Shadows", O.Shadows, "Off", "Low", "Medium", "High", "Ultra");
            Option("Texture quality", O.TextureQuality, "Full", "Half", "Quarter");
            Option("Anisotropic filtering", O.Anisotropic, OffOn);
            Option("Ground detail", O.GroundDetail, "Simple", "Textured");
            Option("Truck paint", O.GlossyPaint, "Matte", "Glossy");
            Option("Truck model", O.DetailedTruck, "Standard", "Detailed");
            Option("Reflections", O.Reflections, OffOn);
            Option("Ambient occlusion", O.AmbientOcclusion, OffOn);
            Option("Depth of field", O.DepthOfField, OffOn);
            Option("Motion blur", O.MotionBlur, OffOn);
            Option("Particles", O.Particles, "Low", "Medium", "High", "Ultra");
        }

        void Option(string name, O option, params string[] choices) =>
            Row(graphicsPage, name, () => choices, () => Q.Get(option), v => Q.Set(option, v));
    }
}
