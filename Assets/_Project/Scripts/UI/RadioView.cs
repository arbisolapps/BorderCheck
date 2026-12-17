using System.Collections.Generic;
using BorderCheck.Core;
using TMPro;
using UnityEngine;

namespace BorderCheck.UI
{
    /// <summary>
    /// The booth radio's subtitle under the top bar: a RADIO tag and the bulletin typed out as it crackles in, with a
    /// faint flicker while it types. It stays long enough to read, then fades. Every bulletin is kept for the log.
    /// </summary>
    public class RadioView
    {
        private const float CharsPerSecond = 38f;
        private const float ReadSecondsPerChar = 0.06f;
        private const float MinReadSeconds = 4f;

        private readonly GameObject _root;
        private readonly CanvasGroup _group;
        private readonly TextMeshProUGUI _text;
        private readonly Queue<string> _pending = new Queue<string>();
        private readonly List<string> _log = new List<string>();

        private string _current;
        private float _typed;
        private float _readLeft;

        public IReadOnlyList<string> Log => _log;

        public RadioView(RectTransform parent)
        {
            var box = UiTheme.NewRect("Radio", parent);
            _root = box.gameObject;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1f);
            box.sizeDelta = new Vector2(1280f, 112f);
            box.anchoredPosition = new Vector2(-160f, -(UiTheme.ButtonHeight + UiTheme.EdgeMargin * 1.5f));
            UiTheme.AddPanel(box, UiTheme.Ink, raycast: false);
            _group = _root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;

            var tag = UiTheme.AddTmp(box, "RADIO", UiTheme.HudSmall, UiTheme.Amber, TextAlignmentOptions.Center, UiTheme.HudFontBold, "Tag");
            var tr = tag.rectTransform;
            tr.anchorMin = new Vector2(0f, 0f);
            tr.anchorMax = new Vector2(0f, 1f);
            tr.pivot = new Vector2(0f, 0.5f);
            tr.sizeDelta = new Vector2(150f, 0f);

            _text = UiTheme.AddTmp(box, "", UiTheme.HudSmall, UiTheme.Cream, TextAlignmentOptions.MidlineLeft, UiTheme.PaperFont, "Bulletin");
            var r = _text.rectTransform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(150f, 8f);
            r.offsetMax = new Vector2(-24f, -8f);
            _text.enableAutoSizing = true;
            _text.fontSizeMin = 24f;
            _text.fontSizeMax = UiTheme.HudSmall;

            _group.alpha = 0f;
            _root.SetActive(false);
        }

        public void Broadcast(string message)
        {
            _log.Add(message);
            _pending.Enqueue(message);
        }

        public void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            if (_current == null)
            {
                if (_pending.Count == 0) return;
                _current = _pending.Dequeue();
                _typed = 0f;
                _readLeft = Mathf.Max(MinReadSeconds, _current.Length * ReadSecondsPerChar);
                _text.text = _current;
                _text.maxVisibleCharacters = 0;
                _root.SetActive(true);
            }

            if (_typed < _current.Length)
            {
                _typed += dt * CharsPerSecond;
                _text.maxVisibleCharacters = Mathf.Min(_current.Length, Mathf.FloorToInt(_typed));
                // Static on the line: the text flickers slightly while the voice is coming through.
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, dt / MotionTokens.Fast) * (0.88f + 0.12f * Mathf.PerlinNoise(Time.unscaledTime * 18f, 0f));
                return;
            }

            _readLeft -= dt;
            if (_readLeft > 0f)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, dt / MotionTokens.Fast);
                return;
            }
            _group.alpha = Mathf.MoveTowards(_group.alpha, 0f, dt / MotionTokens.SlowExit);
            if (_group.alpha <= 0f)
            {
                _current = null;
                if (_pending.Count == 0) _root.SetActive(false);
            }
        }
    }
}
