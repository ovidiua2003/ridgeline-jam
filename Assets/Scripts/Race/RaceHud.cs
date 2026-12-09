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
        public Text levelText;
        public Text damageText;

        float damage01;
        bool destroyed;

        /// <summary>Truck condition readout: green when healthy, through yellow and orange, red and flashing when critical.</summary>
        public void SetDamage(float d01, string stage, bool isDestroyed)
        {
            damage01 = d01;
            destroyed = isDestroyed;
            if (damageText) damageText.text = isDestroyed ? "Truck  DESTROYED" : $"Truck  {Mathf.RoundToInt((1f - d01) * 100f)}%   <size=26>{stage}</size>";
        }

        void UpdateDamageColor()
        {
            if (!damageText) return;
            Color c = damage01 < 0.3f ? new Color(0.55f, 1f, 0.55f) : damage01 < 0.6f ? new Color(1f, 0.92f, 0.4f)
                    : damage01 < 0.85f ? new Color(1f, 0.6f, 0.2f) : new Color(1f, 0.3f, 0.25f);
            if (destroyed || damage01 >= 0.85f) c = Color.Lerp(c, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f));
            damageText.color = c;
        }

        const float PopupDuration = 1.3f;
        float popupStart = -10f;
        Color popupColor = Color.white;

        public static string FormatTime(float t)
        {
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return $"{m}:{s:00.00}";
        }

        public void SetLevelName(string name) { if (levelText) levelText.text = name; }

        public void SetTimer(float t) { if (timerText) timerText.text = FormatTime(t); }

        bool cargoWarning;
        int lastRemaining = -1;
        float cargoDropFlash = -10f;

        public void SetCargo(int remaining, int total)
        {
            if (!cargoText) return;
            if (lastRemaining >= 0 && remaining < lastRemaining) cargoDropFlash = Time.unscaledTime;
            lastRemaining = remaining;
            cargoText.text = $"Cargo  {remaining}/{total}";
        }

        /// <summary>Flash the cargo counter while a crate is bouncing loose.</summary>
        public void SetCargoWarning(bool atRisk) => cargoWarning = atRisk;

        void UpdateCargoColor()
        {
            if (!cargoText) return;
            float sinceDrop = Time.unscaledTime - cargoDropFlash;
            if (sinceDrop < 1.2f)
            {
                cargoText.color = new Color(1f, 0.3f, 0.25f);
                cargoText.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Max(0f, 1f - sinceDrop / 0.25f));
                return;
            }
            cargoText.rectTransform.localScale = Vector3.one;
            if (cargoWarning)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f);
                cargoText.color = Color.Lerp(Color.white, new Color(1f, 0.6f, 0.15f), pulse);
            }
            else cargoText.color = Color.white;
        }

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
            UpdateCargoColor();
            UpdateDamageColor();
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
