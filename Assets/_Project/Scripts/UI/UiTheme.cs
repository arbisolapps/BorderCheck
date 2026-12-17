using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Shared look for runtime-built uGUI: palette (from the visual bible), type sizes at the 1920x1080 reference
    /// (matched on height), the TextMeshPro faces (Barlow Condensed for the HUD, Courier Prime for papers) and small
    /// builders for canvases, rects and text.
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Ink = new Color(0.04f, 0.045f, 0.05f, 0.9f);
        public static readonly Color Cream = new Color(0.91f, 0.875f, 0.784f);   // #E8DFC8 body text
        public static readonly Color CreamMuted = new Color(0.91f, 0.875f, 0.784f, 0.72f);
        public static readonly Color Amber = new Color(1f, 0.682f, 0.322f);       // #FFAE52 accent and primary action
        public static readonly Color Sage = new Color(0.62f, 0.69f, 0.54f);       // #9EB08A headings

        /// <summary>Document paper is the cream text colour; typed text on it is the ink panel colour, opaque.</summary>
        public static readonly Color Paper = new Color(0.91f, 0.875f, 0.784f);
        public static readonly Color PaperInk = new Color(0.12f, 0.11f, 0.1f);
        public static readonly Color PaperRule = new Color(0.12f, 0.11f, 0.1f, 0.25f);

        /// <summary>Stamp inks: approve is a deep sage, deny a barrier-paint red.</summary>
        public static readonly Color StampGreen = new Color(0.27f, 0.42f, 0.22f);
        public static readonly Color StampRed = new Color(0.66f, 0.17f, 0.14f);

        /// <summary>Dim behind full-screen panels.</summary>
        public static readonly Color Scrim = new Color(0.02f, 0.025f, 0.03f, 0.72f);

        // TextMeshPro sizes at the 1080-tall reference. Papers are read at arm's length on a phone, so body
        // text never goes below 34.
        public const float HudSize = 40f;
        public const float HudSmall = 30f;
        public const float PaperBody = 36f;
        public const float PaperLabel = 26f;
        public const float PaperTitle = 46f;
        public const float StampLabel = 38f;

        /// <summary>Set once by <see cref="GameUi"/> from the built font assets.</summary>
        public static TMP_FontAsset HudFont, HudFontBold, PaperFont, PaperFontBold;

        public const int TitleSize = 34;
        public const int BodySize = 28;
        public const int ButtonTextSize = 34;

        /// <summary>Touch targets: 132 px at 1080 tall is about 50 dp on a 420 dpi phone.</summary>
        public const float ButtonHeight = 132f;
        public const float EdgeMargin = 24f;
        public const float Gap = 16f;

        private static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Screen-space canvas scaled from the 1920x1080 reference, with a safe-area root to build into.</summary>
        public static RectTransform CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var safe = NewRect("SafeArea", go.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaRect>();
            return safe;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static TextMeshProUGUI AddTmp(Transform parent, string content, float size, Color color,
            TextAlignmentOptions align, TMP_FontAsset font, string name = "Text")
        {
            var rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        /// <summary>
        /// A tappable button with a centred label. Primary buttons are amber with ink text; quiet ones are ink with
        /// amber text. Pressing dims it for the fast token.
        /// </summary>
        public static (Button button, TextMeshProUGUI label, Image fill) AddButton(Transform parent, string label,
            bool primary, System.Action onClick, float width, float height = ButtonHeight, string name = "Button")
        {
            var rect = NewRect(name, parent);
            rect.sizeDelta = new Vector2(width, height);
            var fill = rect.gameObject.AddComponent<Image>();
            fill.color = primary ? Amber : Ink;
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            // Disabled keeps the fill opaque (so the sky never shows through) and dims the label instead.
            colors.disabledColor = Color.white;
            colors.fadeDuration = Core.MotionTokens.Fast;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var text = AddTmp(rect, label, ButtonTextSize, primary ? Ink : Amber, TextAlignmentOptions.Center, HudFontBold, "Label");
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 24f;
            text.fontSizeMax = ButtonTextSize;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(16f, 0f);
            text.rectTransform.offsetMax = new Vector2(-16f, 0f);
            rect.gameObject.AddComponent<ButtonLabelDim>().Bind(button, text);
            return (button, text, fill);
        }

        private static Sprite _disc, _ring;

        /// <summary>A soft-edged filled circle (stretch it for ellipses and pills).</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = MakeRound(128, 1f));

        /// <summary>An ellipse outline, like a pen circle; stretch it round a word.</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeRound(256, 0.09f));

        private static Sprite MakeRound(int size, float thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = thickness >= 1f ? "Disc" : "Ring" };
            float r = size * 0.5f, edge = 1.5f / r;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude / r;
                float outer = Mathf.Clamp01((1f - d) / edge);
                float inner = thickness >= 1f ? 1f : Mathf.Clamp01((d - (1f - thickness)) / edge);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * outer * inner));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            // Borders at the radius, so a sliced disc stretches into a pill with round ends.
            float b = size * 0.5f - 1f;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        /// <summary>A rounded dark pill behind floating text over the 3D view.</summary>
        public static Image AddPill(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Disc;
            image.type = Image.Type.Sliced;
            // The disc's 63-unit radius shrunk to fit a text line, so the ends stay round.
            image.pixelsPerUnitMultiplier = 2.4f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static readonly System.Collections.Generic.Dictionary<TMP_FontAsset, Material> Shadowed =
            new System.Collections.Generic.Dictionary<TMP_FontAsset, Material>();

        /// <summary>
        /// The font's material with a soft dark underlay, for text drawn straight over the 3D view. One shared
        /// instance per font, so every floating label batches together.
        /// </summary>
        public static Material ShadowedMaterial(TMP_FontAsset font)
        {
            if (font == null) return null;
            if (Shadowed.TryGetValue(font, out var m) && m != null) return m;
            m = new Material(font.material) { name = font.name + " Shadowed" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
            m.SetFloat("_UnderlayOffsetX", 0.5f);
            m.SetFloat("_UnderlayOffsetY", -0.5f);
            m.SetFloat("_UnderlayDilate", 0.4f);
            m.SetFloat("_UnderlaySoftness", 0.35f);
            Shadowed[font] = m;
            return m;
        }

        /// <summary>A flat panel image, optionally catching taps (so taps behind it never reach the world).</summary>
        public static Image AddPanel(RectTransform rect, Color color, bool raycast = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Text AddText(Transform parent, string content, int size, Color color, TextAnchor anchor)
        {
            var rect = NewRect("Text", parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            return text;
        }
    }
}
