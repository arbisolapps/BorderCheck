using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Top tactical bar: day and date on the left, cars decided in the middle, money and the TORCH / PAPERS / DECREE /
    /// RADIO buttons on the right. The torch button shows its setting (TORCH, TORCH ON, UV) and fills amber while lit.
    /// Pure view; <see cref="GameUi"/> feeds it.
    /// </summary>
    public class HudView
    {
        private const float BarHeight = UiTheme.ButtonHeight;
        private const float ToolWidth = 196f;
        private const int Tools = 4;
        private const float MenuWidth = 132f;

        private readonly TextMeshProUGUI _day;
        private readonly TextMeshProUGUI _cars;
        private readonly TextMeshProUGUI _money;
        private readonly Button _papers;
        private readonly TextMeshProUGUI _torchLabel;
        private readonly Image _torchFill;
        private string _torchShown;
        private readonly GameObject _root;

        public HudView(RectTransform parent, System.Action onTorch, System.Action onPapers, System.Action onDecree, System.Action onRadio, System.Action onMenu)
        {
            var bar = UiTheme.NewRect("Hud", parent);
            _root = bar.gameObject;
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(-2f * UiTheme.EdgeMargin, BarHeight);
            bar.anchoredPosition = new Vector2(0f, -UiTheme.EdgeMargin * 0.5f);

            var strip = UiTheme.NewRect("Strip", bar);
            strip.anchorMin = new Vector2(0f, 0f);
            strip.anchorMax = new Vector2(1f, 1f);
            strip.offsetMin = Vector2.zero;
            strip.offsetMax = new Vector2(-(Tools * ToolWidth + MenuWidth + (Tools + 1) * UiTheme.Gap), 0f);
            UiTheme.AddPanel(strip, UiTheme.Ink, raycast: false);

            _day = UiTheme.AddTmp(strip, "", UiTheme.HudSize, UiTheme.Cream, TextAlignmentOptions.MidlineLeft, UiTheme.HudFontBold, "Day");
            Place(_day.rectTransform, 0f, 0.45f, 28f);
            _cars = UiTheme.AddTmp(strip, "", UiTheme.HudSize, UiTheme.Amber, TextAlignmentOptions.Center, UiTheme.HudFontBold, "Cars");
            Place(_cars.rectTransform, 0.45f, 0.72f, 0f);
            _money = UiTheme.AddTmp(strip, "", UiTheme.HudSize, UiTheme.Sage, TextAlignmentOptions.MidlineRight, UiTheme.HudFontBold, "Money");
            Place(_money.rectTransform, 0.72f, 1f, -28f);

            var tools = UiTheme.NewRect("Tools", bar);
            tools.anchorMin = new Vector2(1f, 0f);
            tools.anchorMax = new Vector2(1f, 1f);
            tools.pivot = new Vector2(1f, 0.5f);
            tools.sizeDelta = new Vector2(Tools * ToolWidth + MenuWidth + Tools * UiTheme.Gap, 0f);
            var layout = tools.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = UiTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            (_, _torchLabel, _torchFill) = UiTheme.AddButton(tools, "TORCH", primary: false, onTorch, ToolWidth, name: "Torch");
            _papers = UiTheme.AddButton(tools, "PAPERS", primary: false, onPapers, ToolWidth, name: "Papers").button;
            UiTheme.AddButton(tools, "DECREE", primary: false, onDecree, ToolWidth, name: "Decree");
            UiTheme.AddButton(tools, "RADIO", primary: false, onRadio, ToolWidth, name: "Radio");
            UiTheme.AddButton(tools, "II", primary: false, onMenu, MenuWidth, name: "Menu");
        }

        private static void Place(RectTransform rect, float from, float to, float inset)
        {
            rect.anchorMin = new Vector2(from, 0f);
            rect.anchorMax = new Vector2(to, 1f);
            rect.offsetMin = new Vector2(Mathf.Max(0f, inset), 0f);
            rect.offsetMax = new Vector2(Mathf.Min(0f, inset), 0f);
        }

        public void SetVisible(bool visible) => _root.SetActive(visible);

        /// <summary>Shows the torch setting: <paramref name="label"/> on the button, amber fill while it is lit.</summary>
        public void SetTorch(string label, bool lit)
        {
            if (label == _torchShown) return;
            _torchShown = label;
            _torchLabel.text = label;
            _torchFill.color = lit ? UiTheme.Amber : UiTheme.Ink;
            _torchLabel.color = lit ? UiTheme.Ink : UiTheme.Amber;
        }

        public void Refresh(int day, string date, int decided, int total, int money, bool papersAvailable)
        {
            _day.text = $"DAY {day}  <size=70%><color=#E8DFC8B8>{date}</color></size>";
            _cars.text = $"CARS {decided}/{total}";
            _money.text = $"${money}";
            _papers.interactable = papersAvailable;
        }
    }
}
