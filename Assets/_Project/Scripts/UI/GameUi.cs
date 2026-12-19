using System.Text;
using BorderCheck.Core;
using BorderCheck.Inspection;
using BorderCheck.Player;
using BorderCheck.Shift;
using BorderCheck.Vehicle;
using TMPro;
using UnityEngine;

namespace BorderCheck.UI
{
    /// <summary>
    /// The shift's screens: top bar, radio subtitles, verdict banners, the papers clipboard with its stamps, and the
    /// briefing, radio log and summary sheets. Sets the TextMeshPro faces for every runtime-built view, opens the
    /// shift at the booth desk with the decree, and stops the officer walking while a full-screen panel is up.
    /// </summary>
    public class GameUi : MonoBehaviour
    {
        [Header("Faces")]
        [SerializeField] private TMP_FontAsset hudFont;
        [SerializeField] private TMP_FontAsset hudFontBold;
        [SerializeField] private TMP_FontAsset paperFont;
        [SerializeField] private TMP_FontAsset paperFontBold;

        [Header("Game")]
        [SerializeField] private ShiftController shift;
        [SerializeField] private CameraModeDirector director;
        [SerializeField] private OfficerMotor officer;
        [SerializeField] private CreditsScreen credits;

        private HudView _hud;
        private RadioView _radio;
        private ToastView _toast;
        private DocumentsView _documents;
        private SheetView _sheet;
        private QuestionsView _questions;
        private bool _running;

        public bool PanelOpen => (_documents != null && _documents.IsOpen) || (_sheet != null && _sheet.IsOpen) ||
                                 (_questions != null && _questions.IsOpen);

        /// <summary>The questioning card, for automated play-throughs.</summary>
        public QuestionsView Questions => _questions;

        /// <summary>The clipboard, for automated play-throughs that stamp through the same paths as the buttons.</summary>
        public DocumentsView Documents => _documents;

        public bool SheetOpen => _sheet != null && _sheet.IsOpen;

        /// <summary>Presses the open sheet's button (OPEN THE POST, CLOSE, NEXT SHIFT).</summary>
        public void PressSheetButton()
        {
            if (SheetOpen) _sheet.Press();
        }

        private void Awake()
        {
            UiTheme.HudFont = hudFont;
            UiTheme.HudFontBold = hudFontBold;
            UiTheme.PaperFont = paperFont;
            UiTheme.PaperFontBold = paperFontBold;
        }

        private void Start()
        {
            if (shift == null || !shift.isActiveAndEnabled) return;
            _running = true;

            var hudRoot = UiTheme.CreateCanvas("HudCanvas", transform, sortingOrder: 60);
            _hud = new HudView(hudRoot, () => { if (InspectionTorch.Instance != null) InspectionTorch.Instance.Cycle(); }, () => OpenPapers(DocumentsView.Page.Passport), () => OpenPapers(DocumentsView.Page.Decree), ShowRadioLog, ShowMenu);
            // During a shift the credits live in the pause menu, not in a corner over the game.
            if (credits != null) credits.CornerButton = false;
            _radio = new RadioView(hudRoot);
            _toast = new ToastView(hudRoot);

            var modalRoot = UiTheme.CreateCanvas("PanelCanvas", transform, sortingOrder: 70);
            _documents = new DocumentsView(modalRoot, shift, this, null);
            _sheet = new SheetView(modalRoot, "Sheet");
            _questions = new QuestionsView(modalRoot);

            shift.StateChanged += OnStateChanged;
            shift.BulletinAired += b => _radio.Broadcast(b.message);
            shift.Decided += OnDecided;
            // No count of what is still aboard: finding the rest is the player's job.
            shift.Seized += (c, left) => _toast.Show($"SEIZED: {c.type.ToString().ToUpperInvariant()}", true);
            shift.TravellerArrived += (t, spot) => _documents.Refresh();

            ShowBriefing();
        }

        private void Update()
        {
            if (!_running) return;
            _documents.Tick();
            _sheet.Tick();
            _questions.Tick();
            _radio.Tick();
            _toast.Tick();
            officer.Blocked = PanelOpen;
            // Nothing moves behind a full-screen panel, so the frame rate can drop there (keeps the phone cooler).
            // (The questions card leaves the driver in view, so it does not count.)
            ThermalGovernor.PanelCovering = _documents.IsOpen || _sheet.IsOpen;
            bool hasPapers = shift.TravellerAt(CarSpot.Stop) != null || shift.TravellerAt(CarSpot.Pit) != null;
            _hud.SetVisible(shift.State != ShiftState.Summary);
            var torchMode = InspectionTorch.Instance != null ? InspectionTorch.Instance.Mode : TorchMode.Off;
            _hud.SetTorch(torchMode == TorchMode.Uv ? "UV" : torchMode == TorchMode.Torch ? "TORCH ON" : "TORCH", torchMode != TorchMode.Off);
            _hud.Refresh(shift.Day, GameCalendar.Format(shift.Decree.date), shift.CarsDecided, shift.CarsTotal, shift.Money, hasPapers);
        }

        /// <summary>Opens the questioning card for the driver at the stop.</summary>
        public void OpenQuestions()
        {
            if (!_running || _sheet.IsOpen || _documents.IsOpen) return;
            _questions.Open(shift.TravellerAt(CarSpot.Stop));
        }

        /// <summary>Opens the clipboard on <paramref name="page"/> for the car at <paramref name="spot"/> (or whichever is there).</summary>
        public void OpenPapers(DocumentsView.Page page, CarSpot? spot = null)
        {
            if (!_running || _sheet.IsOpen) return;
            // From questioning straight to the papers: the card is put away first.
            _questions.Close();
            _documents.Open(page, spot);
        }

        private void ShowBriefing()
        {
            director.EnterInspect(InspectionCameraPreset.Desk);
            var d = shift.Decree;
            var sb = new StringBuilder();
            for (int i = 0; i < d.rules.Count; i++) sb.Append($"{i + 1}.<pos=5%>{d.rules[i]}\n");
            sb.Append("\n<size=30><i>");
            sb.Append($"{shift.CarsTotal} cars are waiting. Lift the entry barrier to wave each one in, ");
            if (d.questioning) sb.Append("question the driver, ");
            sb.Append(d.permitsRequired ? "read the passport, card and permit, " : "read the papers, ");
            if (d.sealRequired) sb.Append("check the seal under the UV lamp, ");
            if (!d.searchesAllowed) sb.Append("check the plate on the car, ");
            else if (d.day >= NPCDataGenerator.CabinFromDay)
                sb.Append("search the bonnet, boot and back seat place by place (the UV torch shows smugglers' chalk), ");
            else sb.Append("search the bonnet and boot place by place (the UV torch shows smugglers' chalk), ");
            sb.Append("then stamp your decision.");
            if (d.bulletins.Count > 0) sb.Append(" Listen to the radio for wanted smugglers.");
            sb.Append("</i></size>");
            _sheet.Show($"DECREE No. {d.day}<pos=56%><size=32>{GameCalendar.Format(d.date)}</size>", sb.ToString(), "OPEN THE POST", () =>
            {
                _sheet.Hide();
                shift.BeginShift();
                director.ExitInspect();
            });
        }

        private void ShowRadioLog()
        {
            if (_documents.IsOpen) return;
            var sb = new StringBuilder();
            if (_radio.Log.Count == 0) sb.Append("Nothing on the radio yet today.");
            foreach (var line in _radio.Log) sb.Append(line).Append("\n\n");
            _sheet.Show("RADIO LOG", sb.ToString(), "CLOSE", _sheet.Hide);
        }

        private void ShowMenu()
        {
            if (_documents.IsOpen || _sheet.IsOpen) return;
            // Game time stops while the menu is up; the sheet animates on unscaled time.
            Time.timeScale = 0f;
            string body = $"Day {shift.Day}, {GameCalendar.Format(shift.Decree.date)}.\n\n{shift.CarsDecided} of {shift.CarsTotal} cars decided so far.";
            _sheet.Show("PAUSED", body, "RESUME", () =>
            {
                Time.timeScale = 1f;
                _sheet.Hide();
            }, "CREDITS", () =>
            {
                Time.timeScale = 1f;
                _sheet.Hide();
                if (credits != null) credits.SetOpen(true);
            });
        }

        private void OnDecided(InspectionResult r)
        {
            string money = r.moneyDelta >= 0 ? $"+${r.moneyDelta}" : $"-${-r.moneyDelta}";
            if (r.Correct) _toast.Show($"RIGHT CALL  {money}", true);
            else _toast.Show($"WRONG: {TravellerRules.Describe(r.violations).ToUpperInvariant()}  {money}", false);
            _documents.Refresh();
        }

        private void OnStateChanged(ShiftState state)
        {
            if (state != ShiftState.Summary) return;
            _documents.Close();
            _questions.Close();
            if (director.Mode == CameraMode.Inspect) director.ExitInspect();
            var sb = new StringBuilder();
            sb.Append("<size=26><color=#1F1C1999><b>DRIVER<pos=36%>YOUR CALL<pos=56%>RIGHT CALL<pos=82%>PAY</b></color></size>\n");
            foreach (var r in shift.Results)
            {
                string mark = r.Correct ? "" : "<color=#A82B24>";
                string end = r.Correct ? "" : "</color>";
                string pay = r.moneyDelta >= 0 ? $"+${r.moneyDelta}" : $"-${-r.moneyDelta}";
                sb.Append($"{r.travellerName}<pos=36%>{mark}{Word(r.playerDecision)}{end}<pos=56%>{Word(r.expectedDecision)}<pos=82%>{pay}\n");
            }
            string total = shift.MoneyEarned >= 0 ? $"+${shift.MoneyEarned}" : $"-${-shift.MoneyEarned}";
            sb.Append($"\n<b>{shift.CountCorrect()} of {shift.CarsTotal} right</b><pos=56%>Shift pay <b>{total}</b>\n");
            sb.Append($"<pos=56%>Balance <b>${shift.Money}</b>");
            _sheet.Show($"END OF SHIFT - DAY {shift.Day}", sb.ToString(), "NEXT SHIFT", shift.NextDay);
        }

        private static string Word(InspectionDecision d) => d switch
        {
            InspectionDecision.Approve => "Approve",
            InspectionDecision.Deny => "Deny",
            InspectionDecision.Arrest => "Arrest",
            _ => "-"
        };
    }
}
