using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Shared look for runtime-built uGUI: palette (from the visual bible), type sizes at the 1920x1080 reference
    /// (matched on height), and small builders for canvases, rects and text.
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Ink = new Color(0.04f, 0.045f, 0.05f, 0.9f);
        public static readonly Color Cream = new Color(0.91f, 0.875f, 0.784f);   // #E8DFC8 body text
        public static readonly Color CreamMuted = new Color(0.91f, 0.875f, 0.784f, 0.72f);
        public static readonly Color Amber = new Color(1f, 0.682f, 0.322f);       // #FFAE52 accent and primary action
        public static readonly Color Sage = new Color(0.62f, 0.69f, 0.54f);       // #9EB08A headings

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
