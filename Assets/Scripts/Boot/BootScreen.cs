using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// First scene: the title art fades in full screen as a splash (any key skips the wait), then a loading bar runs while
    /// every theme's props and materials are warmed up off screen, then the title menu loads.
    /// </summary>
    public class BootScreen : MonoBehaviour
    {
        public LevelKit kit;
        public string nextScene = "Menu";
        [Tooltip("Seconds the splash logo is held before loading starts (any key skips).")]
        public float splashHold = 1.8f;

        RectTransform fill;
        Text status;
        CanvasGroup barGroup, logoGroup;

        IEnumerator Start()
        {
            Time.timeScale = 1f;

            var (f, s, art) = SceneLoader.BuildLoadingLayout(transform);
            fill = f;
            status = s;
            // The splash art fades in first; the bottom band, bar and text appear once loading starts.
            logoGroup = art.gameObject.AddComponent<CanvasGroup>();
            logoGroup.alpha = 0f;
            var bottom = new GameObject("Loading UI", typeof(RectTransform)).GetComponent<RectTransform>();
            bottom.SetParent(transform, false);
            Ui.Stretch(bottom);
            foreach (var name in new[] { "Bottom Band", "Bar" })
                transform.Find(name).SetParent(bottom, true);
            status.transform.SetParent(bottom, true);
            barGroup = bottom.gameObject.AddComponent<CanvasGroup>();
            barGroup.alpha = 0f;
            status.text = "";

            // Splash: fade the title art in, hold (skippable).
            yield return FadeGroup(logoGroup, 1f, 0.8f);
            for (float t = 0f; t < splashHold && !AnyInput(); t += Time.unscaledDeltaTime) yield return null;

            // Loading: warm up graphics, then load the menu in the background.
            yield return FadeGroup(barGroup, 1f, 0.3f);
            status.text = "Preparing graphics...";
            yield return Warmup.Run(kit, p => SceneLoader.SetFill(fill, p * 0.8f));

            status.text = "Loading...";
            var op = SceneManager.LoadSceneAsync(nextScene);
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                SceneLoader.SetFill(fill, 0.8f + op.progress / 0.9f * 0.2f);
                yield return null;
            }
            SceneLoader.SetFill(fill, 1f);
            status.text = "";
            yield return FadeGroup(barGroup, 0f, 0.25f);
            op.allowSceneActivation = true;
        }

        static bool AnyInput()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            var g = Gamepad.current;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) return true;
            return (k != null && k.anyKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame) ||
                   (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame));
        }

        static IEnumerator FadeGroup(CanvasGroup g, float to, float duration)
        {
            float from = g.alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            g.alpha = to;
        }
    }
}
