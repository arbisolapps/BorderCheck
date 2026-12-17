using BorderCheck.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// A short verdict banner in the upper middle of the screen after each decision or seizure: what happened and
    /// what it paid. Appears over the normal token, holds long enough to read, then fades out.
    /// </summary>
    public class ToastView
    {
        private const float HoldSeconds = 2.6f;

        private readonly GameObject _root;
        private readonly CanvasGroup _group;
        private readonly Image _edge;
        private readonly TextMeshProUGUI _text;
        private float _hold;

        public ToastView(RectTransform parent)
        {
            var box = UiTheme.NewRect("Toast", parent);
            _root = box.gameObject;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(1000f, 120f);
            box.anchoredPosition = new Vector2(0f, 210f);
            UiTheme.AddPanel(box, UiTheme.Ink, raycast: false);
            _group = _root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;

            var edge = UiTheme.NewRect("Edge", box);
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(12f, 0f);
            _edge = UiTheme.AddPanel(edge, UiTheme.Sage, raycast: false);

            _text = UiTheme.AddTmp(box, "", UiTheme.HudSize, UiTheme.Cream, TextAlignmentOptions.Center, UiTheme.HudFontBold, "Text");
            UiTheme.Stretch(_text.rectTransform);
            _text.rectTransform.offsetMin = new Vector2(36f, 6f);
            _text.rectTransform.offsetMax = new Vector2(-24f, -6f);
            _text.enableAutoSizing = true;
            _text.fontSizeMin = 26f;
            _text.fontSizeMax = UiTheme.HudSize;

            _group.alpha = 0f;
            _root.SetActive(false);
        }

        /// <summary>Shows <paramref name="message"/> with a sage (good) or red (bad) edge.</summary>
        public void Show(string message, bool good)
        {
            _text.text = message;
            _edge.color = good ? UiTheme.Sage : UiTheme.StampRed;
            _hold = HoldSeconds;
            _root.SetActive(true);
        }

        public void Tick()
        {
            if (!_root.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            if (_hold > 0f)
            {
                _hold -= dt;
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, dt / MotionTokens.Normal);
                return;
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, 0f, dt / MotionTokens.NormalExit);
            if (_group.alpha <= 0f) _root.SetActive(false);
        }
    }
}

