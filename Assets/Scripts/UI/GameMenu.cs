using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>
    /// In-game pause menu (Esc / Start) and results screen: Retry, Next random level, Save level,
    /// Copy code and Menu. Builds its own UI under the HUD canvas.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        public static bool Paused { get; private set; }

        public RaceManager race;
        public string menuScene = "Menu";

        RectTransform pausePanel, resultsPanel;
        Text pauseTitle, resultsText;
        Button resumeButton, retryButton, nextButton, savePause, saveResults, copyPause, copyResults;
        SettingsMenu settings;

        void Awake()
        {
            Paused = false;
            BuildPause();
            BuildResults();
            settings = SettingsMenu.Create(transform);
            pausePanel.gameObject.SetActive(false);
            resultsPanel.gameObject.SetActive(false);
        }

        void OnDestroy() { Paused = false; }

        void Update()
        {
            bool settingsBusy = SettingsMenu.IsOpen || SettingsMenu.ClosedFrame == Time.frameCount; // its Esc is its own
            if (TruckInput.PausePressed && !resultsPanel.gameObject.activeSelf && !settingsBusy)
            {
                if (Paused) Resume(); else Pause();
            }
            if (Paused) Time.timeScale = 0f; // stays frozen even if a slow-mo effect tries to restore time
        }

        // ---------------------------------------------------------------- panels

        void BuildPause()
        {
            pausePanel = Ui.Panel(transform, "Pause", 560f);
            pauseTitle = Ui.Label(pausePanel, "Paused", 48);
            resumeButton = Ui.Button(pausePanel, "Resume", Resume);
            Ui.Button(pausePanel, "Restart", Retry);
            var row = Ui.Row(pausePanel);
            savePause = Ui.Button(row, "Save level", ToggleSave);
            copyPause = Ui.Button(row, "Copy code", () => Copy(copyPause));
            Ui.Button(pausePanel, "Settings", OpenSettings, 56f, 26);
            Ui.Button(pausePanel, "Main menu", ToMenu);
        }

        void BuildResults()
        {
            resultsPanel = Ui.Panel(transform, "Results", 760f);
            resultsText = Ui.Label(resultsPanel, "", 40);
            var row1 = Ui.Row(resultsPanel, 72f);
            retryButton = Ui.Button(row1, "Retry  (R)", Retry, 72f);
            nextButton = Ui.Button(row1, "Next random level", NextRandom, 72f, 28, new Color(0.25f, 0.45f, 0.25f));
            var row2 = Ui.Row(resultsPanel);
            saveResults = Ui.Button(row2, "Save level", ToggleSave);
            copyResults = Ui.Button(row2, "Copy code", () => Copy(copyResults));
            Ui.Button(row2, "Main menu", ToMenu);
            // Results sit on the right; the finish camera frames the truck on the left.
            resultsPanel.anchorMin = resultsPanel.anchorMax = new Vector2(1f, 0.5f);
            resultsPanel.pivot = new Vector2(1f, 0.5f);
            resultsPanel.sizeDelta = new Vector2(680f, resultsPanel.sizeDelta.y);
            resultsPanel.anchoredPosition = new Vector2(-50f, -20f);
        }

        // ---------------------------------------------------------------- actions

        public void Pause()
        {
            Paused = true;
            Time.timeScale = 0f;
            pauseTitle.text = $"<b>Paused</b>\n<size=28>{race.Id.Title}</size>";
            RefreshButtons();
            pausePanel.gameObject.SetActive(true);
            Ui.Select(resumeButton);
        }

        public void Resume()
        {
            Paused = false;
            Time.timeScale = 1f;
            pausePanel.gameObject.SetActive(false);
        }

        public void ShowResults(string text)
        {
            resultsText.text = text;
            RefreshButtons();
            resultsPanel.gameObject.SetActive(true);
            Ui.Select(race.IsRandomLevel ? nextButton : retryButton);
        }

        void RefreshButtons()
        {
            bool random = race.IsRandomLevel;
            nextButton.gameObject.SetActive(random);
            foreach (var b in new[] { savePause, saveResults, copyPause, copyResults }) b.gameObject.SetActive(random);
            string save = SavedLevels.Contains(race.Id) ? "Saved!" : "Save level";
            Ui.SetLabel(savePause, save);
            Ui.SetLabel(saveResults, save);
            Ui.SetLabel(copyPause, "Copy code");
            Ui.SetLabel(copyResults, "Copy code");
        }

        void OpenSettings()
        {
            pausePanel.gameObject.SetActive(false);
            settings.Open(() =>
            {
                pausePanel.gameObject.SetActive(true);
                Ui.Select(resumeButton);
            });
        }

        void ToggleSave()
        {
            SavedLevels.Toggle(race.Id);
            RefreshButtons();
        }

        void Copy(Button b)
        {
            WebBridge.CopyText(race.LevelCode);
            Ui.SetLabel(b, "Copied!");
        }

        void Retry()
        {
            Paused = false;
            race.Restart();
        }

        void NextRandom()
        {
            Paused = false;
            Time.timeScale = 1f;
            LevelSession.Current = LevelId.Random(race.Id.difficulty, LevelSession.NextTheme());
            SceneLoader.Reload();
        }

        void ToMenu()
        {
            Paused = false;
            Time.timeScale = 1f;
            SceneLoader.Load(menuScene);
        }
    }
}
