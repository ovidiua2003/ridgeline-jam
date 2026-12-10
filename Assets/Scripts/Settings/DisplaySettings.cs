using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ridgeline
{
    /// <summary>
    /// Window and frame options: display mode, resolution, VSync and a frame-rate limit. Unity remembers the
    /// window mode and resolution itself; VSync and the limit are stored here and applied at startup.
    /// Desktop only (the browser decides these for the web build).
    /// </summary>
    public static class DisplaySettings
    {
        const string VSyncKey = "Ridgeline.Display.VSync";
        const string FpsKey = "Ridgeline.Display.FpsLimit";

        /// <summary>Frame-rate limits; 0 = unlimited.</summary>
        public static readonly int[] FpsLimits = { 30, 60, 120, 144, 165, 240, 0 };
        const int DefaultFpsIndex = 6;

        public static bool Supported => !WebBridge.IsWeb && !Application.isMobilePlatform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => ApplyFrameRate();

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(VSyncKey, 1) == 1;
            set { PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0); PlayerPrefs.Save(); ApplyFrameRate(); }
        }

        public static int FpsLimitIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(FpsKey, DefaultFpsIndex), 0, FpsLimits.Length - 1);
            set { PlayerPrefs.SetInt(FpsKey, value); PlayerPrefs.Save(); ApplyFrameRate(); }
        }

        static void ApplyFrameRate()
        {
            if (!Supported || Application.isEditor) return; // the editor keeps its own VSync; don't touch project settings
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int limit = FpsLimits[FpsLimitIndex];
            Application.targetFrameRate = VSync || limit == 0 ? -1 : limit;
        }

        /// <summary>Window modes offered on this platform (exclusive fullscreen is Windows only).</summary>
        public static FullScreenMode[] Modes =>
            Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor
                ? new[] { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed }
                : new[] { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

        public static string ModeName(FullScreenMode m) =>
            m == FullScreenMode.ExclusiveFullScreen ? "Fullscreen" : m == FullScreenMode.FullScreenWindow ? "Borderless" : "Windowed";

        /// <summary>Distinct screen sizes the monitor supports, smallest first.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct()
                .Where(r => r.x >= 800 && r.y >= 600).OrderBy(r => r.x).ThenBy(r => r.y).ToList();
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!list.Contains(current)) { list.Add(current); list = list.OrderBy(r => r.x).ThenBy(r => r.y).ToList(); }
            return list;
        }

        public static void SetMode(FullScreenMode mode)
        {
            var r = new Vector2Int(Screen.width, Screen.height);
            if (mode != FullScreenMode.Windowed && Screen.fullScreenMode == FullScreenMode.Windowed)
                r = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height); // fill the monitor
            Screen.SetResolution(r.x, r.y, mode);
        }

        public static void SetResolution(Vector2Int r) => Screen.SetResolution(r.x, r.y, Screen.fullScreenMode);
    }
}
