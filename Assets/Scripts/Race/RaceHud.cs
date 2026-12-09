using UnityEngine;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>Simple uGUI HUD: timer, cargo count, popups ("Clean landing!") and a centre message.</summary>
    public class RaceHud : MonoBehaviour
    {
        public Text timerText;
        public Text cargoText;
        public Text popupText;
        public Text centerText;

        const float PopupDuration = 1.3f;
        float popupStart = -10f;
        Color popupColor = Color.white;

        public static string FormatTime(float t)
        {
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return $"{m}:{s:00.00}";
        }

        public void SetTimer(float t) { if (timerText) timerText.text = FormatTime(t); }

        public void SetCargo(int remaining, int total) { if (cargoText) cargoText.text = $"Cargo  {remaining}/{total}"; }

        public void Popup(string msg, Color color)
        {
            if (!popupText) return;
            popupText.text = msg;
            popupColor = color;
            popupStart = Time.unscaledTime;
        }

        public void ShowCenter(string msg)
        {
            if (!centerText) return;
            centerText.text = msg;
            centerText.enabled = true;
        }

        public void HideCenter() { if (centerText) centerText.enabled = false; }

        void Update()
        {
            if (!popupText) return;
            float age = Time.unscaledTime - popupStart;
            if (age >= PopupDuration) { popupText.enabled = false; return; }

            popupText.enabled = true;
            float alpha = 1f - Mathf.Clamp01((age - 0.8f) / 0.5f);
            popupText.color = new Color(popupColor.r, popupColor.g, popupColor.b, alpha);
            float punch = 1f + 0.35f * Mathf.Max(0f, 1f - age / 0.15f);
            popupText.rectTransform.localScale = Vector3.one * punch;
        }
    }
}
