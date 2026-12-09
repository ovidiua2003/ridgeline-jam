using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>Small helpers that build flat-styled uGUI elements from code (works at runtime, no sprites needed).</summary>
    public static class Ui
    {
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.88f);
        public static readonly Color ButtonColor = new Color(0.22f, 0.25f, 0.27f, 1f);
        public static readonly Color Accent = new Color(0.95f, 0.62f, 0.18f, 1f);

        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>A centred panel with a vertical layout.</summary>
        public static RectTransform Panel(Transform parent, string name, float width, Color? color = null)
        {
            var rt = Rect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, 100f);
            rt.gameObject.AddComponent<Image>().color = color ?? PanelColor;
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(36, 36, 30, 30);
            v.spacing = 12f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var fit = rt.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public static Text Label(Transform parent, string text, int size = 32, TextAnchor align = TextAnchor.MiddleCenter, Color? color = null)
        {
            var rt = Rect("Label", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color ?? Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = size * 1.3f;
            return t;
        }

        public static Button Button(Transform parent, string label, Action onClick, float height = 64f, int size = 30, Color? color = null)
        {
            var rt = Rect("Button " + label, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            var baseColor = color ?? ButtonColor;
            c.normalColor = baseColor;
            c.highlightedColor = Color.Lerp(baseColor, Accent, 0.45f);
            c.selectedColor = Color.Lerp(baseColor, Accent, 0.6f);
            c.pressedColor = Accent;
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.06f;
            b.colors = c;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height; le.preferredHeight = height;

            var t = Label(rt, label, size);
            Stretch((RectTransform)t.transform);
            UnityEngine.Object.Destroy(t.GetComponent<LayoutElement>());
            return b;
        }

        public static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }

        /// <summary>Horizontal row that children (buttons) share equally.</summary>
        public static RectTransform Row(Transform parent, float height = 64f, float spacing = 12f)
        {
            var rt = Rect("Row", parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height; le.preferredHeight = height;
            return rt;
        }

        public static InputField Input(Transform parent, string placeholder, float height = 64f)
        {
            var rt = Rect("Input", parent);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(0.95f, 0.95f, 0.95f, 1f);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height; le.preferredHeight = height;

            var text = Label(rt, "", 32, TextAnchor.MiddleCenter, new Color(0.1f, 0.1f, 0.1f));
            UnityEngine.Object.Destroy(text.GetComponent<LayoutElement>());
            Stretch((RectTransform)text.transform).offsetMin = new Vector2(12, 0);
            ((RectTransform)text.transform).offsetMax = new Vector2(-12, 0);
            text.supportRichText = false;

            var ph = Label(rt, placeholder, 28, TextAnchor.MiddleCenter, new Color(0.45f, 0.45f, 0.45f));
            UnityEngine.Object.Destroy(ph.GetComponent<LayoutElement>());
            Stretch((RectTransform)ph.transform);
            ph.fontStyle = FontStyle.Italic;

            var input = rt.gameObject.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.textComponent = text;
            input.placeholder = ph;
            input.characterValidation = InputField.CharacterValidation.None;
            input.characterLimit = 20;
            return input;
        }

        public static void Select(Selectable s)
        {
            if (s != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }
    }
}
