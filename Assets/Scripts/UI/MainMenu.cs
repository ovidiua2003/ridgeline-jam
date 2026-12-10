using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// Title screen: random level (Easy / Medium / Hard), play a level code, saved levels, Test Track, quit.
    /// Builds its own UI on a Canvas at startup.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public string gameScene = "Game";

        RectTransform main, enterCode, saved;
        InputField codeInput;
        Text codeError;
        RectTransform savedList;
        Button themeButton;
        SettingsMenu settings;

        void Start()
        {
            Time.timeScale = 1f;
            BuildMain();
            BuildEnterCode();
            BuildSaved();
            settings = SettingsMenu.Create(transform);
            Show(main);
        }

        void Show(RectTransform panel)
        {
            foreach (var p in new[] { main, enterCode, saved }) p.gameObject.SetActive(p == panel);
            if (panel == saved) RefreshSaved();
            var first = panel.GetComponentInChildren<Selectable>();
            Ui.Select(panel == enterCode ? codeInput : first);
        }

        static void Play(LevelId id)
        {
            LevelSession.Current = id;
            SceneLoader.Load("Game");
        }

        // ---------------------------------------------------------------- panels

        void BuildMain()
        {
            main = Ui.Panel(transform, "Main", 620f);
            var logo = SceneLoader.LogoImage(main, 548f);
            var le = logo.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 308f;
            le.minHeight = 308f;
            Ui.Label(main, "Random level", 30);
            var themeRow = Ui.Row(main, 60f);
            var prev = Ui.Button(themeRow, "<", () => CycleTheme(-1), 60f, 30);
            themeButton = Ui.Button(themeRow, "", () => CycleTheme(1), 60f, 28);
            var next = Ui.Button(themeRow, ">", () => CycleTheme(1), 60f, 30);
            prev.GetComponent<LayoutElement>().flexibleWidth = 1f;
            themeButton.GetComponent<LayoutElement>().flexibleWidth = 5f;
            next.GetComponent<LayoutElement>().flexibleWidth = 1f;
            RefreshTheme();
            var row = Ui.Row(main, 72f);
            Ui.Button(row, "Easy", () => Play(LevelId.Random(Difficulty.Easy, LevelSession.NextTheme())));
            Ui.Button(row, "Medium", () => Play(LevelId.Random(Difficulty.Medium, LevelSession.NextTheme())));
            Ui.Button(row, "Hard", () => Play(LevelId.Random(Difficulty.Hard, LevelSession.NextTheme())));
            Ui.Button(main, "Enter level code", () => Show(enterCode));
            Ui.Button(main, "Saved levels", () => Show(saved));
            Ui.Button(main, "Test Track", () => Play(LevelId.TestTrack));
            Ui.Button(main, "Settings", OpenSettings, 56f, 26);
            if (!WebBridge.IsWeb) Ui.Button(main, "Quit", Quit, 56f, 26); // a browser tab can't quit itself
        }

        void OpenSettings()
        {
            main.gameObject.SetActive(false);
            settings.Open(() => Show(main));
        }

        void CycleTheme(int dir)
        {
            // -1 = any theme, then 0..Count-1
            int n = ThemeInfo.Count + 1;
            int v = (LevelSession.ThemeChoice + 1 + dir + n) % n;
            LevelSession.ThemeChoice = v - 1;
            RefreshTheme();
        }

        void RefreshTheme()
        {
            string name = LevelSession.ThemeChoice < 0 ? "Any theme" : ThemeInfo.Name((ThemeId)LevelSession.ThemeChoice);
            Ui.SetLabel(themeButton, $"Theme:  <b>{name}</b>");
        }

        void BuildEnterCode()
        {
            enterCode = Ui.Panel(transform, "Enter Code", 620f);
            Ui.Label(enterCode, "<b>Play a level code</b>", 44);
            Ui.Label(enterCode, "Codes look like RJ-M-7F3K2Q or RJ-MC-7F3K2Q", 26, color: new Color(1f, 1f, 1f, 0.7f));
            codeInput = Ui.Input(enterCode, "RJ-M-XXXXXX");
            codeInput.onEndEdit.AddListener(_ => { if (UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true) TryPlayCode(); });
            codeError = Ui.Label(enterCode, "", 26, color: new Color(1f, 0.45f, 0.4f));
            var row = Ui.Row(enterCode, 64f);
            Ui.Button(row, "Back", () => Show(main));
            Ui.Button(row, "Play", TryPlayCode, color: new Color(0.25f, 0.45f, 0.25f));
        }

        void TryPlayCode()
        {
            if (LevelId.TryParse(codeInput.text, out var id)) Play(id);
            else codeError.text = "That doesn't look like a level code.";
        }

        void BuildSaved()
        {
            saved = Ui.Panel(transform, "Saved", 760f);
            Ui.Label(saved, "<b>Saved levels</b>", 44);
            savedList = Ui.Rect("List", saved);
            var v = savedList.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Ui.Button(saved, "Back", () => Show(main), 56f, 26);
        }

        void RefreshSaved()
        {
            for (int i = savedList.childCount - 1; i >= 0; i--) Destroy(savedList.GetChild(i).gameObject);

            var all = SavedLevels.All;
            if (all.Count == 0)
            {
                Ui.Label(savedList, "Nothing saved yet.\nFinish or pause a random level and press <b>Save level</b>.", 26,
                    color: new Color(1f, 1f, 1f, 0.7f));
                return;
            }

            int shown = 0;
            foreach (var e in all)
            {
                if (shown++ >= 9) break;
                if (!LevelId.TryParse(e.code, out var id)) continue;
                float best = RaceManager.BestTimeFor(id);
                string label = best > 0f ? $"{e.title}     best {RaceHud.FormatTime(best)}" : e.title;

                var row = Ui.Row(savedList, 56f, 8f);
                var play = Ui.Button(row, label, () => Play(id), 56f, 24);
                play.GetComponent<LayoutElement>().flexibleWidth = 6f;
                string code = e.code;
                var del = Ui.Button(row, "X", () => { SavedLevels.Remove(code); RefreshSaved(); }, 56f, 26,
                    new Color(0.45f, 0.2f, 0.2f));
                del.GetComponent<LayoutElement>().flexibleWidth = 1f;
            }
            if (all.Count > 9) Ui.Label(savedList, $"+{all.Count - 9} more", 22, color: new Color(1f, 1f, 1f, 0.6f));
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
