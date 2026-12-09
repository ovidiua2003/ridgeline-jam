using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// Loading screen for every scene change: fades in a logo + progress bar, loads the scene in the
    /// background, waits until the level has finished building and a few frames have rendered, then
    /// fades out. Lives across scene loads (created on first use).
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        static SceneLoader instance;

        CanvasGroup group;
        RectTransform barFill;
        Text status;
        bool busy;

        public static bool Busy => instance != null && instance.busy;

        public static void Load(string scene)
        {
            var l = Get();
            if (l.busy) return;
            l.StartCoroutine(l.Run(scene));
        }

        public static void Reload() => Load(SceneManager.GetActiveScene().name);

        static SceneLoader Get()
        {
            if (instance != null) return instance;
            var go = new GameObject("Scene Loader");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SceneLoader>();
            instance.BuildUi();
            return instance;
        }

        /// <summary>The game's title art (Resources/RidgelineSplash, 16:9) as a UI image of the given width.</summary>
        public static Image LogoImage(Transform parent, float width)
        {
            var rt = Ui.Rect("Logo", parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Splash;
            img.preserveAspect = true;
            img.raycastTarget = false;
            rt.sizeDelta = new Vector2(width, width * Aspect);
            return img;
        }

        static Sprite splash;
        static Sprite Splash => splash != null ? splash : (splash = Resources.Load<Sprite>("RidgelineSplash"));
        static float Aspect => Splash != null ? Splash.rect.height / Splash.rect.width : 0.5625f;

        /// <summary>
        /// Full-screen title art (cropped to fill any aspect ratio), with a dark band at the bottom holding the
        /// progress bar and status text. Returns the bar fill, the status text and the art image.
        /// </summary>
        public static (RectTransform fill, Text status, Image logo) BuildLoadingLayout(Transform canvas)
        {
            var bg = Ui.Stretch(Ui.Rect("Background", canvas));
            bg.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.07f, 0.06f, 1f);

            // Art fills the screen like a "cover" crop; the canvas is 16:9 at 1920x1080 reference.
            var art = Ui.Rect("Splash Art", canvas);
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            var img = art.gameObject.AddComponent<Image>();
            img.sprite = Splash;
            img.raycastTarget = false;
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1f / Aspect;

            // Darkened band at the bottom so the bar and text read over the art.
            var band = Ui.Rect("Bottom Band", canvas);
            band.anchorMin = Vector2.zero;
            band.anchorMax = new Vector2(1f, 0f);
            band.pivot = new Vector2(0.5f, 0f);
            band.sizeDelta = new Vector2(0f, 150f);
            band.anchoredPosition = Vector2.zero;
            var bandImg = band.gameObject.AddComponent<Image>();
            bandImg.color = new Color(0.05f, 0.04f, 0.03f, 0.55f);
            bandImg.raycastTarget = false;

            var track = Ui.Rect("Bar", canvas);
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0f);
            track.sizeDelta = new Vector2(820f, 14f);
            track.anchoredPosition = new Vector2(0f, 92f);
            track.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.2f);

            var fill = Ui.Rect("Fill", track);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = Ui.Accent;

            var st = Ui.Label(canvas, "", 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            var srt = (RectTransform)st.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f);
            srt.sizeDelta = new Vector2(900f, 40f);
            srt.anchoredPosition = new Vector2(0f, 48f);
            return (fill, st, img);
        }

        public static void SetFill(RectTransform fill, float p)
        {
            if (fill != null) fill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
        }

        void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            (barFill, status, _) = BuildLoadingLayout(transform);
        }

        void Progress(float p, string text)
        {
            SetFill(barFill, p);
            if (status != null) status.text = text;
        }

        IEnumerator Run(string scene)
        {
            busy = true;
            group.blocksRaycasts = true;
            Progress(0f, "Loading...");
            yield return Fade(1f, 0.25f);
            Time.timeScale = 1f;

            var op = SceneManager.LoadSceneAsync(scene);
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                Progress(op.progress / 0.9f * 0.6f, "Loading...");
                yield return null;
            }
            Progress(0.65f, "Building level...");
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;

            // Generated levels build in their first frame; wait for it, then let a few frames render
            // (shader compile, texture upload) behind the loading screen.
            float t0 = Time.realtimeSinceStartup;
            if (FindAnyObjectByType<LevelLoader>() != null)
                while (!LevelLoader.Ready && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            for (int i = 0; i < 6; i++)
            {
                Progress(0.8f + i * 0.04f, "Preparing...");
                yield return null;
            }
            Progress(1f, "");
            yield return Fade(0f, 0.35f);
            group.blocksRaycasts = false;
            busy = false;
        }

        IEnumerator Fade(float to, float duration)
        {
            float from = group.alpha;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            group.alpha = to;
        }
    }
}
