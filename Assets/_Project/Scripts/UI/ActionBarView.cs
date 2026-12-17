using System;
using System.Collections.Generic;
using BorderCheck.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Bottom-centre bar of context buttons for where the officer stands: a title (the place), an optional hint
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
        private const float ButtonWidth = 340f;

        private CanvasGroup _group;
        private Text _title;
        private Text _hint;
        private readonly Button[] _buttons = new Button[MaxButtons];
        private readonly Text[] _labels = new Text[MaxButtons];
        private readonly Image[] _fills = new Image[MaxButtons];
        private readonly System.Action[] _callbacks = new System.Action[MaxButtons];
        private bool _visible;

        private void Awake()
        {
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
                var b = UiTheme.NewRect($"Action_{i}", row);
                b.sizeDelta = new Vector2(ButtonWidth, UiTheme.ButtonHeight);
                _fills[i] = b.gameObject.AddComponent<Image>();
                _buttons[i] = b.gameObject.AddComponent<Button>();
                var colors = _buttons[i].colors;
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                colors.fadeDuration = MotionTokens.Fast;
                _buttons[i].colors = colors;
                _buttons[i].onClick.AddListener(() => _callbacks[index]?.Invoke());
                _labels[i] = UiTheme.AddText(b, "", UiTheme.ButtonTextSize, UiTheme.Amber, TextAnchor.MiddleCenter);
                UiTheme.Stretch(_labels[i].rectTransform);
            }

            _hint = UiTheme.AddText(root, "", UiTheme.BodySize, UiTheme.CreamMuted, TextAnchor.LowerCenter);
            PlaceLine(_hint.rectTransform, UiTheme.ButtonHeight + UiTheme.Gap, 40f);
            _title = UiTheme.AddText(root, "", UiTheme.TitleSize, UiTheme.Cream, TextAnchor.LowerCenter);
            _title.fontStyle = FontStyle.Bold;
            PlaceLine(_title.rectTransform, UiTheme.ButtonHeight + UiTheme.Gap + 44f, 48f);
            AddDropShadow(_title);
            AddDropShadow(_hint);

            _group.alpha = 0f;
            _group.blocksRaycasts = false;
        }

        /// <summary>Text floats over the 3D view, so it gets a firm drop shadow to stay readable on pale cars.</summary>
        private static void AddDropShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(2f, -2f);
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
            // Appear eases out over Normal; leaving is shorter.
            float target = _visible ? 1f : 0f;
            float duration = _visible ? MotionTokens.Normal : MotionTokens.NormalExit;
            _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime / duration);
        }

        /// <summary>Shows the bar with a title, an optional hint and the given actions (first one primary).</summary>
        public void Show(string title, string hint, IReadOnlyList<Action> actions)
        {
            _visible = true;
            _group.blocksRaycasts = true;
            _title.text = title ?? "";
            _hint.text = hint ?? "";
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

        public void Hide()
        {
            _visible = false;
            _group.blocksRaycasts = false;
        }
    }
}
