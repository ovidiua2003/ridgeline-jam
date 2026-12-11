using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ridgeline
{
    /// <summary>Small helpers that build uGUI elements from code (works at runtime; shapes are generated, no sprite assets).</summary>
    public static class Ui
    {
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.88f);
        public static readonly Color ButtonColor = new Color(0.22f, 0.25f, 0.27f, 1f);
        public static readonly Color Accent = new Color(0.95f, 0.62f, 0.18f, 1f);

        // HUD palette, taken from the title art.
        public static readonly Color HudPanel = new Color(0.15f, 0.09f, 0.045f, 0.80f);
        public static readonly Color Cream = new Color(1f, 0.953f, 0.863f, 1f);
        public static readonly Color Sand = new Color(0.98f, 0.78f, 0.46f, 1f);
        public static readonly Color DarkBrown = new Color(0.12f, 0.07f, 0.03f, 0.9f);

        static Font font, fontRegular, fontHeavy;
        /// <summary>Default UI font: Inter SemiBold (Resources/Fonts), falling back to Unity's built-in font.</summary>
        public static Font Font => font != null ? font : (font = LoadFont("Inter-SemiBold"));
        public static Font FontRegular => fontRegular != null ? fontRegular : (fontRegular = LoadFont("Inter-Regular"));
        /// <summary>Inter ExtraBold, for big numbers and callouts.</summary>
        public static Font FontHeavy => fontHeavy != null ? fontHeavy : (fontHeavy = LoadFont("Inter-ExtraBold"));

        static Font LoadFont(string name)
        {
            var f = Resources.Load<Font>("Fonts/" + name);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------------------------------------------------------------- generated shapes

        static Sprite rounded, ring, disc, discRing, checker, triangle;

        /// <summary>Rounded rectangle, 9-sliced (corner radius 20 UI units at multiplier 1).</summary>
        public static Sprite Rounded => rounded != null ? rounded : (rounded = MakeRounded(0f));
        /// <summary>Rounded rectangle outline (3 px line), 9-sliced, to frame a Rounded panel.</summary>
        public static Sprite Ring => ring != null ? ring : (ring = MakeRounded(3f));
        public static Sprite Disc => disc != null ? disc : (disc = MakeDisc(0f));
        public static Sprite DiscRing => discRing != null ? discRing : (discRing = MakeDisc(5f));
        public static Sprite Checker => checker != null ? checker : (checker = MakeChecker());
        /// <summary>A solid triangle pointing right (rotate the image for other directions).</summary>
        public static Sprite Triangle => triangle != null ? triangle : (triangle = MakeTriangle());

        const int ShapeSize = 64;
        const float CornerRadius = 20f;

        static Texture2D NewTex(int w, int h, FilterMode filter)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = filter, hideFlags = HideFlags.DontSave };
            return t;
        }

        /// <summary>Signed distance to a rounded box; line &gt; 0 gives an outline of that width instead of a fill.</summary>
        static Sprite MakeRounded(float line)
        {
            int n = ShapeSize;
            var tex = NewTex(n, n, FilterMode.Bilinear);
            var px = new Color32[n * n];
            float half = n * 0.5f, r = CornerRadius;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - half) - (half - r);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - r);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                float a = Mathf.Clamp01(0.5f - outside);                       // inside the shape
                if (line > 0f) a *= Mathf.Clamp01(outside + line + 0.5f);      // ...but only near its edge
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = r + 2f;
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeDisc(float line)
        {
            int n = ShapeSize;
            var tex = NewTex(n, n, FilterMode.Bilinear);
            var px = new Color32[n * n];
            float c = n * 0.5f, r = c - 1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - c, y + 0.5f - c).magnitude - r;
                float a = Mathf.Clamp01(0.5f - d);
                if (line > 0f) a *= Mathf.Clamp01(d + line + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeTriangle()
        {
            int n = ShapeSize;
            var tex = NewTex(n, n, FilterMode.Bilinear);
            var px = new Color32[n * n];
            // Corners (10, 6), (10, 58), (58, 32): soft edges from the distance to each side.
            Vector2 a = new Vector2(10f, 6f), b = new Vector2(10f, 58f), c = new Vector2(58f, 32f);
            float Side(Vector2 p, Vector2 u, Vector2 v)
            {
                Vector2 d = (v - u).normalized;
                return (p.x - u.x) * d.y - (p.y - u.y) * d.x; // > 0 inside for clockwise order a->b->c
            }
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float inside = Mathf.Min(Side(p, a, b), Mathf.Min(Side(p, b, c), Side(p, c, a)));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(inside + 0.5f) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeChecker()
        {
            const int n = 4;
            var tex = NewTex(n, n, FilterMode.Point);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                tex.SetPixel(x, y, ((x + y) & 1) == 0 ? Color.white : new Color(0.1f, 0.1f, 0.1f));
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A rounded box image. radiusScale 1 = 20-unit corners; 2 = 10-unit corners, and so on.</summary>
        public static Image Box(Transform parent, string name, Color color, float radiusScale = 1f, bool outline = false)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = outline ? Ring : Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = radiusScale;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Places a rect by anchor/pivot (both set to the same point), position and size.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Free-floating (non-layout) HUD text with a soft dark shadow so it reads over any scenery.</summary>
        public static Text HudText(Transform parent, string name, Font f, int size, TextAnchor align, Color color)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.75f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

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
