using BorderCheck.Core;
using TMPro;
using UnityEngine;

namespace BorderCheck.UI
{
    /// <summary>
    /// A full-screen paper sheet over a dim scrim: typed title and body, and one primary button. Used for the shift
    /// briefing (the decree), the radio log and the end-of-shift summary.
    /// </summary>
    public class SheetView
    {
        private const float Width = 1240f;
        private const float Height = 860f;

        private readonly GameObject _root;
        private readonly CanvasGroup _group;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _body;
        private readonly TextMeshProUGUI _buttonLabel;
        private readonly RectTransform _primary;
        private readonly GameObject _secondary;
        private readonly TextMeshProUGUI _secondaryLabel;
        private System.Action _onButton;
        private System.Action _onSecondary;

        public bool IsOpen => _root.activeSelf;

        public SheetView(RectTransform parent, string name)
        {
            var scrim = UiTheme.NewRect(name, parent);
            UiTheme.Stretch(scrim);
            UiTheme.AddPanel(scrim, UiTheme.Scrim);
            _root = scrim.gameObject;
            _group = _root.AddComponent<CanvasGroup>();

            var sheet = UiTheme.NewRect("Sheet", scrim);
            sheet.sizeDelta = new Vector2(Width, Height);
            sheet.anchoredPosition = new Vector2(0f, -40f);
            UiTheme.AddPanel(sheet, UiTheme.Paper);

            _title = UiTheme.AddTmp(sheet, "", UiTheme.PaperTitle, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFontBold, "Title");
            var tr = _title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.sizeDelta = new Vector2(-112f, 70f);
            tr.anchoredPosition = new Vector2(0f, -44f);

            _body = UiTheme.AddTmp(sheet, "", UiTheme.PaperBody, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Body");
            var br = _body.rectTransform;
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(56f, UiTheme.ButtonHeight + 64f);
            br.offsetMax = new Vector2(-56f, -132f);
            _body.lineSpacing = 6f;
            _body.enableAutoSizing = true;
            _body.fontSizeMin = 30f;
            _body.fontSizeMax = UiTheme.PaperBody;

            var (_, label, _) = UiTheme.AddButton(sheet, "", true, () => _onButton?.Invoke(), 420f, name: "Primary");
            _buttonLabel = label;
            var btn = label.transform.parent as RectTransform;
            btn.anchorMin = btn.anchorMax = btn.pivot = new Vector2(0.5f, 0f);
            btn.anchoredPosition = new Vector2(0f, 40f);
            _primary = btn;

            var (_, second, _) = UiTheme.AddButton(sheet, "", false, () => _onSecondary?.Invoke(), 420f, name: "Secondary");
            _secondaryLabel = second;
            var sb = second.transform.parent as RectTransform;
            sb.anchorMin = sb.anchorMax = sb.pivot = new Vector2(0.5f, 0f);
            sb.anchoredPosition = new Vector2(-(210f + UiTheme.Gap), 40f);
            _secondary = sb.gameObject;
            _secondary.SetActive(false);

            _root.SetActive(false);
        }

        public void Show(string title, string body, string button, System.Action onButton) =>
            Show(title, body, button, onButton, null, null);

        /// <summary>As <see cref="Show(string,string,string,System.Action)"/>, with a quiet second button on the left.</summary>
        public void Show(string title, string body, string button, System.Action onButton, string secondary, System.Action onSecondary)
        {
            bool two = !string.IsNullOrEmpty(secondary);
            _secondary.SetActive(two);
            _secondaryLabel.text = secondary ?? "";
            _onSecondary = onSecondary;
            _primary.anchoredPosition = new Vector2(two ? 210f + UiTheme.Gap : 0f, 40f);
            _title.text = title;
            _body.text = body;
            _buttonLabel.text = button;
            _onButton = onButton;
            if (!_root.activeSelf) _group.alpha = 0f;
            _root.SetActive(true);
        }

        public void Hide() => _root.SetActive(false);

        public void Press() => _onButton?.Invoke();

        public void Tick()
        {
            if (IsOpen && _group.alpha < 1f) _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime / MotionTokens.Slow);
        }
    }
}
