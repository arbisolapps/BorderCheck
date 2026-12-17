using System.Collections.Generic;
using BorderCheck.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Bottom-centre bar of context buttons for what the officer is next to: a title (the place), an optional hint
    /// line and up to three buttons. The first button is the primary action (amber fill); the rest are quiet.
    /// Pure view: callers pass labels and callbacks and it never reads game state.
    /// </summary>
    public class ActionBarView : MonoBehaviour
    {
        public readonly struct Action
        {
            public readonly string Label;
            public readonly System.Action Run;

            public Action(string label, System.Action run)
            {
                Label = label;
                Run = run;
            }
        }

        private const int MaxButtons = 3;
        private const float ButtonWidth = 330f;

        private CanvasGroup _group;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _hint;
        private RectTransform _pill;
        private readonly Button[] _buttons = new Button[MaxButtons];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[MaxButtons];
        private readonly Image[] _fills = new Image[MaxButtons];
        private readonly System.Action[] _callbacks = new System.Action[MaxButtons];
        private bool _visible;
        private bool _built;

        private void Start() => Build();

        /// <summary>Built on first use rather than in Awake, so the fonts set by <see cref="GameUi"/> are in place.</summary>
        private void Build()
        {
            if (_built) return;
            _built = true;
            var safe = UiTheme.CreateCanvas("ActionBarCanvas", transform, sortingOrder: 50);
            var root = UiTheme.NewRect("ActionBar", safe);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(MaxButtons * ButtonWidth + (MaxButtons - 1) * UiTheme.Gap, 260f);
            root.anchoredPosition = new Vector2(0f, UiTheme.EdgeMargin);
            _group = root.gameObject.AddComponent<CanvasGroup>();

            var row = UiTheme.NewRect("Buttons", root);
            row.anchorMin = new Vector2(0f, 0f);
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.sizeDelta = new Vector2(0f, UiTheme.ButtonHeight);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = UiTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            for (int i = 0; i < MaxButtons; i++)
            {
                int index = i;
                var (button, label, fill) = UiTheme.AddButton(row, "", primary: false, () => _callbacks[index]?.Invoke(), ButtonWidth, name: $"Action_{i}");
                _buttons[i] = button;
                _labels[i] = label;
                _fills[i] = fill;
            }

            // Dark rounded backing behind the title and hint, sized to the text, so they read over any scene.
            _pill = UiTheme.NewRect("Backing", root);
            _pill.anchorMin = _pill.anchorMax = _pill.pivot = new Vector2(0.5f, 0f);
            UiTheme.AddPill(_pill, UiTheme.Ink);

            _hint = UiTheme.AddTmp(root, "", UiTheme.HudSmall, UiTheme.CreamMuted, TextAlignmentOptions.Bottom, UiTheme.HudFont, "Hint");
            PlaceLine(_hint.rectTransform, UiTheme.ButtonHeight + UiTheme.Gap, 40f);
            _title = UiTheme.AddTmp(root, "", UiTheme.HudSize, UiTheme.Cream, TextAlignmentOptions.Bottom, UiTheme.HudFontBold, "Title");
            PlaceLine(_title.rectTransform, UiTheme.ButtonHeight + UiTheme.Gap + 42f, 50f);
            // Text floats over the 3D view, so it gets a firm underlay to stay readable on pale cars and bright sky.
            foreach (var t in new[] { _title, _hint })
            {
                t.fontSharedMaterial = UiTheme.ShadowedMaterial(t.font);
            }

            _group.alpha = 0f;
            _group.blocksRaycasts = false;
        }

        private static void PlaceLine(RectTransform rect, float bottom, float height)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, bottom);
        }

        private void Update()
        {
            if (!_built) return;
            // Appear eases out over Normal; leaving is shorter.
            float target = _visible ? 1f : 0f;
            float duration = _visible ? MotionTokens.Normal : MotionTokens.NormalExit;
            _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime / duration);
        }

        /// <summary>Shows the bar with a title, an optional hint and the given actions (first one primary).</summary>
        public void Show(string title, string hint, IReadOnlyList<Action> actions)
        {
            Build();
            _visible = true;
            _group.blocksRaycasts = true;
            _title.text = title ?? "";
            _hint.text = hint ?? "";
            FitPill();
            for (int i = 0; i < MaxButtons; i++)
            {
                bool used = actions != null && i < actions.Count;
                _buttons[i].gameObject.SetActive(used);
                _callbacks[i] = used ? actions[i].Run : null;
                if (!used) continue;
                _labels[i].text = actions[i].Label;
                bool primary = i == 0;
                _fills[i].color = primary ? UiTheme.Amber : UiTheme.Ink;
                _labels[i].color = primary ? UiTheme.Ink : UiTheme.Amber;
            }
        }

        private void FitPill()
        {
            bool hasHint = !string.IsNullOrEmpty(_hint.text);
            bool hasTitle = !string.IsNullOrEmpty(_title.text);
            _pill.gameObject.SetActive(hasHint || hasTitle);
            if (!hasHint && !hasTitle) return;
            float width = Mathf.Max(hasTitle ? _title.GetPreferredValues(_title.text).x : 0f, hasHint ? _hint.GetPreferredValues(_hint.text).x : 0f);
            float bottom = UiTheme.ButtonHeight + UiTheme.Gap - 8f;
            float top = UiTheme.ButtonHeight + UiTheme.Gap + (hasTitle ? 42f + 50f : 40f) + 6f;
            if (!hasHint && hasTitle) bottom += 42f - 10f;
            _pill.sizeDelta = new Vector2(width + 72f, top - bottom);
            _pill.anchoredPosition = new Vector2(0f, bottom);
        }

        public void Hide()
        {
            Build();
            _visible = false;
            _group.blocksRaycasts = false;
        }
    }
}
