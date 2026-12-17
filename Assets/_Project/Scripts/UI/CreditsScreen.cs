using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Credits button in the bottom-right corner that opens a scrollable panel listing every
    /// third-party attribution from <see cref="CreditsList"/>. Builds its own uGUI at runtime and
    /// adds an EventSystem (Input System UI module) if the scene has none.
    /// </summary>
    public class CreditsScreen : MonoBehaviour
    {
        [SerializeField] private CreditsList credits;

        // Reference resolution 1920x1080, matched on height.
        private const float ButtonWidth = 190f;
        private const float ButtonHeight = 72f;
        private const float EdgeMargin = 24f;
        private const int ButtonFontSize = 30;
        private const int TitleFontSize = 52;
        private const int BodyFontSize = 30;
        private const float PanelWidth = 1400f;

        private static readonly Color Ink = new Color(0.04f, 0.045f, 0.05f, 0.9f);
        private static readonly Color Cream = new Color(0.91f, 0.875f, 0.784f);   // #E8DFC8 body text
        private static readonly Color Amber = new Color(1f, 0.682f, 0.322f);       // #FFAE52 accent, from the visual bible
        private static readonly Color Sage = new Color(0.62f, 0.69f, 0.54f);       // #9EB08A section headings

        private GameObject _panel;
        private GameObject _openButton;
        private RectTransform _safeRoot;
        private Rect _appliedSafeArea;

        private void Awake()
        {
            EnsureEventSystem();
            BuildUi();
            SetOpen(false);
        }

        private void Update()
        {
            if (Screen.safeArea != _appliedSafeArea) ApplySafeArea();
        }

        /// <summary>Shows or hides the credits panel.</summary>
        public void SetOpen(bool open)
        {
            _panel.SetActive(open);
            _openButton.SetActive(!open && _cornerButton);
        }

        private bool _cornerButton = true;

        /// <summary>
        /// Whether the corner Credits button shows. A running shift turns it off and opens the credits from its
        /// pause menu instead, so the button never sits over the game.
        /// </summary>
        public bool CornerButton
        {
            get => _cornerButton;
            set
            {
                _cornerButton = value;
                if (_openButton != null) _openButton.SetActive(value && !_panel.activeSelf);
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("CreditsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            _safeRoot = NewRect("SafeArea", canvasGo.transform);
            Stretch(_safeRoot);
            ApplySafeArea();

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Corner button.
            var button = NewRect("CreditsButton", _safeRoot);
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(1f, 0f);
            button.anchoredPosition = new Vector2(-EdgeMargin, EdgeMargin);
            button.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            button.gameObject.AddComponent<Image>().color = Ink;
            button.gameObject.AddComponent<Button>().onClick.AddListener(() => SetOpen(true));
            _openButton = button.gameObject;
            var buttonLabel = AddText(button, font, "Credits", ButtonFontSize, Amber, TextAnchor.MiddleCenter);
            Stretch(buttonLabel.rectTransform);

            // Full-screen panel; it blocks taps to the game while open.
            _panel = new GameObject("CreditsPanel", typeof(RectTransform), typeof(Image));
            var panelRect = (RectTransform)_panel.transform;
            panelRect.SetParent(_safeRoot, false);
            Stretch(panelRect);
            _panel.GetComponent<Image>().color = Ink;

            var title = AddText(panelRect, font, "Credits", TitleFontSize, Cream, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            var titleRect = title.rectTransform;
            titleRect.anchorMin = titleRect.anchorMax = titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.sizeDelta = new Vector2(PanelWidth, 80f);
            titleRect.anchoredPosition = new Vector2(0f, -40f);

            var close = NewRect("CloseButton", panelRect);
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
            close.anchoredPosition = new Vector2(-EdgeMargin, -EdgeMargin);
            close.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            close.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.08f);
            close.gameObject.AddComponent<Button>().onClick.AddListener(() => SetOpen(false));
            Stretch(AddText(close, font, "Close", ButtonFontSize, Amber, TextAnchor.MiddleCenter).rectTransform);

            // Scrolling body.
            var view = NewRect("Viewport", panelRect);
            view.anchorMin = new Vector2(0.5f, 0f);
            view.anchorMax = new Vector2(0.5f, 1f);
            view.pivot = new Vector2(0.5f, 1f);
            view.sizeDelta = new Vector2(PanelWidth, -170f);
            view.anchoredPosition = new Vector2(0f, -130f);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear; // catches drags in the gaps between lines

            var body = AddText(view, font, Compose(), BodyFontSize, Cream, TextAnchor.UpperLeft);
            body.supportRichText = true;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.15f;
            var bodyRect = body.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.sizeDelta = Vector2.zero;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = bodyRect;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
        }

        private string Compose()
        {
            if (credits == null) return "Credits are missing from this build.";
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(credits.licenceNote)) sb.Append(credits.licenceNote).Append("\n\n");
            string section = null;
            string sage = ColorUtility.ToHtmlStringRGB(Sage);
            foreach (var e in credits.entries)
            {
                if (e.section != section)
                {
                    if (section != null) sb.Append('\n');
                    section = e.section;
                    sb.Append("<color=#").Append(sage).Append("><b>").Append(section).Append("</b></color>\n");
                }
                sb.Append(e.work).Append(" by ").Append(e.author).Append('\n');
                sb.Append("<size=").Append(BodyFontSize - 6).Append('>').Append(e.source).Append("</size>\n");
            }
            if (!string.IsNullOrEmpty(credits.footer)) sb.Append('\n').Append(credits.footer).Append('\n');
            return sb.ToString();
        }

        private void ApplySafeArea()
        {
            _appliedSafeArea = Screen.safeArea;
            if (_safeRoot == null || Screen.width <= 0 || Screen.height <= 0) return;
            _safeRoot.anchorMin = new Vector2(_appliedSafeArea.xMin / Screen.width, _appliedSafeArea.yMin / Screen.height);
            _safeRoot.anchorMax = new Vector2(_appliedSafeArea.xMax / Screen.width, _appliedSafeArea.yMax / Screen.height);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Text AddText(Transform parent, Font font, string content, int size, Color color, TextAnchor anchor)
        {
            var rect = NewRect("Text", parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            return text;
        }
    }
}
