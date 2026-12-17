using System.Text;
using BorderCheck.Core;
using BorderCheck.Inspection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Questioning at the driver's window: a paper card on the right of the screen, so the driver stays in view on
    /// the left. Three questions (purpose, length of stay, anything to declare) each add the officer's line and the
    /// driver's answer to a typed transcript; DONE puts the card away. What the driver says comes from
    /// <see cref="Interview"/>; the transcript belongs to the traveller and is kept if the card is opened again.
    /// </summary>
    public class QuestionsView
    {
        private const float Width = 900f;
        private const float Height = 860f;
        private const float Pad = 40f;

        private readonly GameObject _root;
        private readonly CanvasGroup _group;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _transcript;
        private readonly StringBuilder _lines = new StringBuilder();
        private readonly System.Collections.Generic.HashSet<Question> _asked = new System.Collections.Generic.HashSet<Question>();
        private Traveller _for;

        public bool IsOpen => _root.activeSelf;

        public QuestionsView(RectTransform parent)
        {
            var card = UiTheme.NewRect("Questions", parent);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(1f, 0.5f);
            card.sizeDelta = new Vector2(Width, Height);
            card.anchoredPosition = new Vector2(-UiTheme.EdgeMargin, -40f);
            UiTheme.AddPanel(card, UiTheme.Paper);
            _root = card.gameObject;
            _group = _root.AddComponent<CanvasGroup>();

            _title = UiTheme.AddTmp(card, "", UiTheme.PaperTitle, UiTheme.PaperInk, TextAlignmentOptions.MidlineLeft, UiTheme.PaperFontBold, "Title");
            Place(_title.rectTransform, Pad, -Pad, Width - 2f * Pad - 220f, 80f);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 30f;
            _title.fontSizeMax = UiTheme.PaperTitle;

            var done = UiTheme.AddButton(card, "DONE", true, Close, 200f, name: "Done").button.transform as RectTransform;
            done.anchorMin = done.anchorMax = done.pivot = new Vector2(1f, 1f);
            done.anchoredPosition = new Vector2(-Pad, -Pad + 26f);

            _transcript = UiTheme.AddTmp(card, "", 32f, UiTheme.PaperInk, TextAlignmentOptions.BottomLeft, UiTheme.PaperFont, "Transcript");
            float buttonsTop = Height - Pad - UiTheme.ButtonHeight;
            Place(_transcript.rectTransform, Pad, -(Pad + 110f), Width - 2f * Pad, buttonsTop - (Pad + 110f) - UiTheme.Gap * 2f);
            _transcript.richText = true;
            _transcript.overflowMode = TextOverflowModes.Truncate;
            _transcript.lineSpacing = 4f;

            var row = UiTheme.NewRect("Questions", card);
            Place(row, Pad, -buttonsTop, Width - 2f * Pad, UiTheme.ButtonHeight);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = UiTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            float w = (Width - 2f * Pad - 2f * UiTheme.Gap) / 3f;
            foreach (Question q in System.Enum.GetValues(typeof(Question)))
            {
                var asked = q;
                UiTheme.AddButton(row, Interview.ButtonLabel(q), false, () => Ask(asked), w, name: q.ToString());
            }

            _root.SetActive(false);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>Opens the card for <paramref name="t"/>; a new driver starts a fresh transcript.</summary>
        public void Open(Traveller t)
        {
            if (t == null) return;
            if (t != _for)
            {
                _for = t;
                _lines.Clear();
                _asked.Clear();
            }
            _title.text = $"QUESTIONING  <size=70%><color=#1F1C199E>{t.passportName.ToUpperInvariant()}</color></size>";
            _transcript.text = _lines.Length > 0 ? _lines.ToString() : "<i><color=#1F1C1999>Ask the driver. Their answers should match their papers.</color></i>";
            if (!_root.activeSelf) _group.alpha = 0f;
            _root.SetActive(true);
        }

        /// <summary>Asks <paramref name="q"/> of the driver on the card, as its button does.</summary>
        public void Ask(Question q)
        {
            // A question already asked gets the same answer, which is already on the card.
            if (_for == null || !_asked.Add(q)) return;
            Haptics.Tick();
            _lines.Append($"<color=#1F1C199E>OFFICER:</color> {Interview.Asked(q)}\n");
            _lines.Append($"<b>DRIVER:</b> {Interview.Answer(_for, q)}\n\n");
            _transcript.text = _lines.ToString();
        }

        public void Close() => _root.SetActive(false);

        public void Tick()
        {
            if (IsOpen && _group.alpha < 1f) _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime / MotionTokens.Normal);
        }
    }
}
