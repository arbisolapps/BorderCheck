using System.Collections;
using System.Collections.Generic;
using System.Text;
using BorderCheck.Core;
using BorderCheck.Inspection;
using BorderCheck.Shift;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// The papers spread on the booth desk. The driver's passport lies on the left (dark crest header, photo box,
    /// ruled fields, machine-readable lines and a stamp box); the vehicle registration, the entry permit (once the
    /// decree asks for one) or the day's decree lies on the right, so names, dates, model and plate can be compared
    /// side by side. Today's date sits at the top. The UV LAMP button bathes the papers in violet light: a genuine
    /// passport shows the state seal, a forged one shows nothing.
    /// Tapping a passport or registration field rings it in red pen (a note for the player only; it never changes
    /// the judgement). A decision stamp punches a double-bordered rubber-stamp mark into the stamp box with a
    /// haptic thud, holds a beat so it is seen, then the decision is made.
    /// </summary>
    public class DocumentsView
    {
        /// <summary>The page on the right. Passport is kept for callers and shows the registration.</summary>
        public enum Page
        {
            Passport,
            Registration,
            Permit,
            Decree
        }

        private const float BoardWidth = 1820f;
        private const float BoardHeight = 960f;
        private const float PageWidth = 886f;
        private const float PageHeight = 632f;
        private const float HeaderBand = 92f;
        private const float StampWidth = 300f;
        private const float RowHeight = 70f;
        private const float LabelColumn = 200f;

        private static readonly Color Band = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 1f);
        private static readonly Color Pen = new Color(UiTheme.StampRed.r, UiTheme.StampRed.g, UiTheme.StampRed.b, 0.85f);
        private static readonly Color Faint = new Color(UiTheme.PaperInk.r, UiTheme.PaperInk.g, UiTheme.PaperInk.b, 0.62f);

        private sealed class Field
        {
            public string Key;
            public TextMeshProUGUI Value;
            public Image Ring;
        }

        private readonly ShiftController _shift;
        private readonly MonoBehaviour _host;
        private readonly System.Action _onClosed;
        private readonly GameObject _root;
        private readonly CanvasGroup _group;
        private readonly TextMeshProUGUI _today;

        private readonly GameObject _passportFilled;
        private readonly TextMeshProUGUI _passportEmpty;
        private readonly TextMeshProUGUI _country;
        private readonly TextMeshProUGUI _mrz;
        private readonly RawImage _photo;
        private readonly Field _name, _nationality, _born, _number, _expiry;

        private readonly GameObject _registration;
        private readonly GameObject _registrationFilled;
        private readonly TextMeshProUGUI _registrationEmpty;
        private readonly Field _owner, _vehicle, _plate, _purpose;
        private readonly TextMeshProUGUI _registrationNote;

        private readonly GameObject _permit;
        private readonly GameObject _permitFilled;
        private readonly TextMeshProUGUI _permitEmpty;
        private readonly Field _permitHolder, _permitPurpose, _permitValid;

        private readonly GameObject[] _uvTint;
        private readonly GameObject _seal;
        private readonly TextMeshProUGUI _sealCountry;
        private readonly Image _uvFill;
        private readonly TextMeshProUGUI _uvLabel;
        private bool _uv;

        private readonly GameObject _decree;
        private readonly TextMeshProUGUI _decreeTitle;
        private readonly TextMeshProUGUI _decreeBody;

        private readonly RectTransform _stampMark;
        private readonly CanvasGroup _stampGroup;
        private readonly Graphic[] _stampInk;
        private readonly TextMeshProUGUI _stampWord;

        private readonly Image _regFill, _decreeFill, _permitFill;
        private readonly TextMeshProUGUI _regLabel, _decreeLabel, _permitLabel;
        private readonly GameObject _permitTab;
        private readonly Button _stopTab, _pitTab;
        private readonly Image _stopFill, _pitFill;
        private readonly TextMeshProUGUI _stopLabel, _pitLabel;
        private readonly Button _approve, _deny, _pit, _arrest;
        private readonly GameObject _stampRow;

        private readonly List<Field> _fields = new List<Field>();
        private readonly HashSet<string> _marked = new HashSet<string>();
        private Traveller _markedFor;

        private Page _page;
        private CarSpot _spot;
        private bool _slamming;

        public bool IsOpen => _root.activeSelf;

        public DocumentsView(RectTransform parent, ShiftController shift, MonoBehaviour host, System.Action onClosed)
        {
            _shift = shift;
            _host = host;
            _onClosed = onClosed;

            var scrim = UiTheme.NewRect("Documents", parent);
            UiTheme.Stretch(scrim);
            UiTheme.AddPanel(scrim, UiTheme.Scrim);
            _root = scrim.gameObject;
            _group = _root.AddComponent<CanvasGroup>();

            var board = UiTheme.NewRect("Desk", scrim);
            board.sizeDelta = new Vector2(BoardWidth, BoardHeight);
            UiTheme.AddPanel(board, new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.97f));

            // Top row: today's date on the left; car picker, right-hand page and Back on the right.
            var row = Row(board, "Top", -UiTheme.Gap);
            _today = UiTheme.AddTmp(row, "", UiTheme.HudSize + 4f, UiTheme.Amber, TextAlignmentOptions.MidlineLeft, UiTheme.HudFontBold, "Today");
            _today.rectTransform.sizeDelta = new Vector2(300f, UiTheme.ButtonHeight);
            _today.textWrappingMode = TextWrappingModes.NoWrap;
            _today.richText = true;
            var spacer = UiTheme.NewRect("Spacer", row);
            spacer.sizeDelta = new Vector2(10f, 10f);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            (_stopTab, _stopLabel, _stopFill) = UiTheme.AddButton(row, "STOP", false, () => Pick(CarSpot.Stop), 150f, name: "StopCar");
            (_pitTab, _pitLabel, _pitFill) = UiTheme.AddButton(row, "PIT", false, () => Pick(CarSpot.Pit), 150f, name: "PitCar");
            (_, _regLabel, _regFill) = UiTheme.AddButton(row, "REG. CARD", false, () => Show(Page.Registration), 220f, name: "Registration");
            Button permitButton;
            (permitButton, _permitLabel, _permitFill) = UiTheme.AddButton(row, "PERMIT", false, () => Show(Page.Permit), 180f, name: "Permit");
            _permitTab = permitButton.gameObject;
            (_, _decreeLabel, _decreeFill) = UiTheme.AddButton(row, "DECREE", false, () => Show(Page.Decree), 220f, name: "Decree");
            (_, _uvLabel, _uvFill) = UiTheme.AddButton(row, "UV LAMP", false, ToggleUv, 200f, name: "UvLamp");
            UiTheme.AddButton(row, "BACK", true, Close, 170f, name: "Back");

            // The two pages.
            float pagesTop = -(UiTheme.ButtonHeight + UiTheme.Gap * 2f);
            var passport = PageRect(board, "Passport", -(PageWidth + UiTheme.Gap) / 2f, pagesTop);
            var right = PageRect(board, "RightPage", (PageWidth + UiTheme.Gap) / 2f, pagesTop);

            // ---- passport
            var pHeader = Header(passport, "PASSPORT", out _country);
            Crest(pHeader);
            var filled = UiTheme.NewRect("Filled", passport);
            UiTheme.Stretch(filled);
            _passportFilled = filled.gameObject;
            _photo = Portrait(filled);
            float x0 = 276f, w = PageWidth - x0 - 28f, top = HeaderBand + 20f;
            _name = AddField(filled, "p.name", "NAME", x0, -top, w);
            _nationality = AddField(filled, "p.nationality", "NATIONALITY", x0, -(top + RowHeight), w);
            _born = AddField(filled, "p.born", "BORN", x0, -(top + RowHeight * 2f), w);
            _number = AddField(filled, "p.number", "PASSPORT NO.", x0, -(top + RowHeight * 3f), w);
            _expiry = AddField(filled, "p.expiry", "EXPIRES", x0, -(top + RowHeight * 4f), w);
            _mrz = UiTheme.AddTmp(filled, "", 26f, Faint, TextAlignmentOptions.BottomLeft, UiTheme.PaperFont, "MachineLines");
            Place(_mrz.rectTransform, 28f, -(PageHeight - 26f - 80f), 480f, 80f);
            _mrz.textWrappingMode = TextWrappingModes.NoWrap;
            _mrz.overflowMode = TextOverflowModes.Truncate;

            var stampBox = UiTheme.NewRect("StampBox", passport);
            Place(stampBox, PageWidth - 28f - 330f, -(PageHeight - 18f - 146f), 330f, 146f);
            Frame(stampBox, 2f, 0f, UiTheme.PaperRule);
            var boxLabel = UiTheme.AddTmp(stampBox, "FOR OFFICIAL USE", 20f, Faint, TextAlignmentOptions.TopLeft, UiTheme.HudFont, "Label");
            Place(boxLabel.rectTransform, 10f, -6f, 300f, 26f);

            _passportEmpty = UiTheme.AddTmp(passport, "", UiTheme.PaperBody, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Empty");
            Place(_passportEmpty.rectTransform, 40f, -(HeaderBand + 30f), PageWidth - 80f, 400f);
            _passportEmpty.richText = true;

            // Stamp mark: a double-bordered rubber stamp that lands in the stamp box.
            _stampMark = UiTheme.NewRect("StampMark", stampBox);
            _stampMark.sizeDelta = new Vector2(296f, 112f);
            _stampMark.anchoredPosition = new Vector2(0f, -8f);
            _stampGroup = _stampMark.gameObject.AddComponent<CanvasGroup>();
            _stampGroup.blocksRaycasts = false;
            var ink = new List<Graphic>();
            ink.AddRange(Frame(_stampMark, 7f, 0f, Color.white));
            ink.AddRange(Frame(_stampMark, 3f, 13f, Color.white));
            _stampWord = UiTheme.AddTmp(_stampMark, "", 54f, Color.white, TextAlignmentOptions.Center, UiTheme.HudFontBold, "Word");
            UiTheme.Stretch(_stampWord.rectTransform);
            _stampWord.rectTransform.offsetMin = new Vector2(24f, 18f);
            _stampWord.rectTransform.offsetMax = new Vector2(-24f, -18f);
            _stampWord.textWrappingMode = TextWrappingModes.NoWrap;
            _stampWord.enableAutoSizing = true;
            _stampWord.fontSizeMin = 30f;
            _stampWord.fontSizeMax = 54f;
            _stampWord.characterSpacing = 4f;
            ink.Add(_stampWord);
            _stampInk = ink.ToArray();
            _stampMark.gameObject.SetActive(false);

            // ---- registration
            var reg = UiTheme.NewRect("Registration", right);
            UiTheme.Stretch(reg);
            _registration = reg.gameObject;
            Header(reg, "VEHICLE REGISTRATION", out var regSub);
            regSub.text = "ENTRY CARD";
            var stripe = UiTheme.NewRect("Stripe", reg);
            Place(stripe, 0f, -HeaderBand, PageWidth, 6f);
            UiTheme.AddPanel(stripe, UiTheme.Amber, raycast: false);
            var regFilled = UiTheme.NewRect("Filled", reg);
            UiTheme.Stretch(regFilled);
            _registrationFilled = regFilled.gameObject;
            float rw = PageWidth - 64f, rtop = HeaderBand + 34f;
            _owner = AddField(regFilled, "r.owner", "OWNER", 32f, -rtop, rw);
            _vehicle = AddField(regFilled, "r.vehicle", "VEHICLE", 32f, -(rtop + RowHeight * 1.2f), rw);
            _plate = AddField(regFilled, "r.plate", "PLATE", 32f, -(rtop + RowHeight * 2.4f), rw);
            _purpose = AddField(regFilled, "r.purpose", "PURPOSE", 32f, -(rtop + RowHeight * 3.6f), rw);
            _registrationNote = UiTheme.AddTmp(regFilled, "", 30f, Faint, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Note");
            Place(_registrationNote.rectTransform, 32f, -(PageHeight - 150f), rw, 110f);
            _registrationNote.fontStyle = FontStyles.Italic;
            _registrationEmpty = UiTheme.AddTmp(reg, "", UiTheme.PaperBody, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Empty");
            Place(_registrationEmpty.rectTransform, 40f, -(HeaderBand + 30f), PageWidth - 80f, 400f);

            // ---- entry permit
            var permit = UiTheme.NewRect("Permit", right);
            UiTheme.Stretch(permit);
            _permit = permit.gameObject;
            Header(permit, "ENTRY PERMIT", out var permitSub);
            permitSub.text = "ONE ENTRY";
            var permitStripe = UiTheme.NewRect("Stripe", permit);
            Place(permitStripe, 0f, -HeaderBand, PageWidth, 6f);
            UiTheme.AddPanel(permitStripe, UiTheme.Sage, raycast: false);
            var permitFilled = UiTheme.NewRect("Filled", permit);
            UiTheme.Stretch(permitFilled);
            _permitFilled = permitFilled.gameObject;
            _permitHolder = AddField(permitFilled, "m.name", "HOLDER", 32f, -rtop, rw);
            _permitPurpose = AddField(permitFilled, "m.purpose", "PURPOSE", 32f, -(rtop + RowHeight * 1.2f), rw);
            _permitValid = AddField(permitFilled, "m.expiry", "VALID UNTIL", 32f, -(rtop + RowHeight * 2.4f), rw);
            var permitNote = UiTheme.AddTmp(permitFilled, "The holder must be the passport holder, and the permit valid today.", 30f, Faint,
                TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Note");
            Place(permitNote.rectTransform, 32f, -(PageHeight - 150f), rw, 110f);
            permitNote.fontStyle = FontStyles.Italic;
            _permitEmpty = UiTheme.AddTmp(permit, "", UiTheme.PaperBody, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Empty");
            Place(_permitEmpty.rectTransform, 40f, -(HeaderBand + 30f), PageWidth - 80f, 400f);

            // ---- decree
            var dec = UiTheme.NewRect("Decree", right);
            UiTheme.Stretch(dec);
            _decree = dec.gameObject;
            Header(dec, "DECREE", out _decreeTitle);
            _decreeBody = UiTheme.AddTmp(dec, "", 34f, UiTheme.PaperInk, TextAlignmentOptions.TopLeft, UiTheme.PaperFont, "Body");
            Place(_decreeBody.rectTransform, 32f, -(HeaderBand + 24f), PageWidth - 64f, PageHeight - HeaderBand - 44f);
            _decreeBody.richText = true;
            _decreeBody.enableAutoSizing = true;
            _decreeBody.fontSizeMin = 28f;
            _decreeBody.fontSizeMax = 34f;
            _decreeBody.lineSpacing = 4f;

            // ---- UV lamp: violet light over both pages, and the state seal it shows on a genuine passport
            _uvTint = new[] { UvTint(passport), UvTint(right) };
            (_seal, _sealCountry) = Seal(passport);

            // ---- stamps
            var stamps = UiTheme.NewRect("Stamps", board);
            _stampRow = stamps.gameObject;
            stamps.anchorMin = new Vector2(0f, 0f);
            stamps.anchorMax = new Vector2(1f, 0f);
            stamps.pivot = new Vector2(0.5f, 0f);
            stamps.sizeDelta = new Vector2(0f, UiTheme.ButtonHeight);
            stamps.anchoredPosition = new Vector2(0f, UiTheme.Gap);
            var stampLayout = stamps.gameObject.AddComponent<HorizontalLayoutGroup>();
            stampLayout.spacing = UiTheme.Gap * 2f;
            stampLayout.childAlignment = TextAnchor.MiddleCenter;
            stampLayout.childControlWidth = stampLayout.childControlHeight = false;
            stampLayout.childForceExpandWidth = stampLayout.childForceExpandHeight = false;
            _approve = StampButton(stamps, "APPROVE", UiTheme.StampGreen, () => Slam(InspectionDecision.Approve));
            _deny = StampButton(stamps, "DENY", UiTheme.StampRed, () => Slam(InspectionDecision.Deny));
            _pit = StampButton(stamps, "TO PIT", UiTheme.Ink, SlamPit);
            _arrest = StampButton(stamps, "ARREST", UiTheme.PaperInk, () => Slam(InspectionDecision.Arrest));

            _root.SetActive(false);
        }

        // ------------------------------------------------------------------ building

        /// <summary>The UV lamp's violet wash over a page, above the paper and below the seal.</summary>
        private static GameObject UvTint(RectTransform page)
        {
            var tint = UiTheme.NewRect("UvTint", page);
            UiTheme.Stretch(tint);
            UiTheme.AddPanel(tint, UvWash, raycast: false);
            tint.gameObject.SetActive(false);
            return tint.gameObject;
        }

        private static readonly Color UvWash = new Color(0.2f, 0.06f, 0.42f, 0.62f);
        private static readonly Color UvGlow = new Color(0.62f, 1f, 0.42f, 0.92f);

        /// <summary>
        /// The state seal printed in UV ink across the passport fields: a glowing ring, the crest and the country,
        /// invisible on the page until the lamp is on.
        /// </summary>
        private static (GameObject seal, TextMeshProUGUI country) Seal(RectTransform page)
        {
            var seal = UiTheme.NewRect("UvSeal", page);
            Place(seal, PageWidth - 28f - 300f, -(HeaderBand + 150f), 300f, 300f);
            seal.localRotation = Quaternion.Euler(0f, 0f, -12f);
            var ring = UiTheme.NewRect("Ring", seal);
            UiTheme.Stretch(ring);
            UiTheme.AddPanel(ring, UvGlow, raycast: false).sprite = UiTheme.Ring;
            void Diamond(string name, float size, Color color)
            {
                var d = UiTheme.NewRect(name, seal);
                d.anchorMin = d.anchorMax = d.pivot = new Vector2(0.5f, 0.5f);
                d.sizeDelta = new Vector2(size, size);
                d.anchoredPosition = new Vector2(0f, 26f);
                d.localRotation = Quaternion.Euler(0f, 0f, 45f);
                UiTheme.AddPanel(d, color, raycast: false);
            }
            Diamond("Crest", 86f, UvGlow);
            Diamond("Inset", 58f, UvWash);
            var country = UiTheme.AddTmp(seal, "", 30f, UvGlow, TextAlignmentOptions.Center, UiTheme.HudFontBold, "Country");
            Place(country.rectTransform, 30f, -190f, 240f, 44f);
            country.textWrappingMode = TextWrappingModes.NoWrap;
            country.enableAutoSizing = true;
            country.fontSizeMin = 18f;
            country.fontSizeMax = 30f;
            var word = UiTheme.AddTmp(seal, "STATE SEAL", 22f, UvGlow, TextAlignmentOptions.Center, UiTheme.HudFont, "Word");
            Place(word.rectTransform, 30f, -228f, 240f, 32f);
            word.characterSpacing = 6f;
            seal.gameObject.SetActive(false);
            return (seal.gameObject, country);
        }

        private void ToggleUv() => SetUv(!_uv);

        /// <summary>Switches the desk UV lamp over the papers, as its button does.</summary>
        public void SetUv(bool on)
        {
            _uv = on;
            Haptics.Tick();
            if (IsOpen) Show(_page);
        }

        private static RectTransform Row(RectTransform board, string name, float y)
        {
            var row = UiTheme.NewRect(name, board);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(-2f * UiTheme.Gap * 1.5f, UiTheme.ButtonHeight);
            row.anchoredPosition = new Vector2(0f, y);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = UiTheme.Gap;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return row;
        }

        private static RectTransform PageRect(RectTransform board, string name, float x, float top)
        {
            var page = UiTheme.NewRect(name, board);
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 1f);
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(PageWidth, PageHeight);
            page.anchoredPosition = new Vector2(x, top);
            UiTheme.AddPanel(page, UiTheme.Paper);
            return page;
        }

        /// <summary>Top-left anchored rect at (<paramref name="x"/>, <paramref name="y"/>) from the parent's top-left.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static RectTransform Header(RectTransform page, string title, out TextMeshProUGUI right)
        {
            var band = UiTheme.NewRect("Header", page);
            Place(band, 0f, 0f, PageWidth, HeaderBand);
            UiTheme.AddPanel(band, Band, raycast: false);
            var t = UiTheme.AddTmp(band, title, 40f, UiTheme.Cream, TextAlignmentOptions.MidlineLeft, UiTheme.HudFontBold, "Title");
            Place(t.rectTransform, 96f, 0f, 460f, HeaderBand);
            t.characterSpacing = 6f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            right = UiTheme.AddTmp(band, "", 28f, UiTheme.CreamMuted, TextAlignmentOptions.MidlineRight, UiTheme.HudFont, "Sub");
            Place(right.rectTransform, PageWidth - 28f - 420f, 0f, 420f, HeaderBand);
            right.textWrappingMode = TextWrappingModes.NoWrap;
            return band;
        }

        /// <summary>A small state crest: an amber diamond with an ink inset and an amber heart.</summary>
        private static void Crest(RectTransform band)
        {
            var crest = UiTheme.NewRect("Crest", band);
            Place(crest, 22f, -(HeaderBand - 56f) / 2f, 56f, 56f);
            void Diamond(string name, float size, Color color, float angle)
            {
                var d = UiTheme.NewRect(name, crest);
                d.anchorMin = d.anchorMax = d.pivot = new Vector2(0.5f, 0.5f);
                d.sizeDelta = new Vector2(size, size);
                d.localRotation = Quaternion.Euler(0f, 0f, angle);
                UiTheme.AddPanel(d, color, raycast: false);
            }
            Diamond("Outer", 38f, UiTheme.Amber, 45f);
            Diamond("Inset", 26f, Band, 45f);
            Diamond("Heart", 11f, UiTheme.Amber, 0f);
        }

        /// <summary>
        /// Photo box: a plain head-and-shoulders silhouette, covered by the traveller's real photo when the photo
        /// booth can take one. Returns the photo image (hidden until it has a picture).
        /// </summary>
        private static RawImage Portrait(RectTransform page)
        {
            var box = UiTheme.NewRect("Photo", page);
            Place(box, 28f, -(HeaderBand + 24f), 220f, 272f);
            UiTheme.AddPanel(box, new Color(UiTheme.PaperInk.r, UiTheme.PaperInk.g, UiTheme.PaperInk.b, 0.1f), raycast: false);
            box.gameObject.AddComponent<RectMask2D>();
            var tone = new Color(UiTheme.PaperInk.r, UiTheme.PaperInk.g, UiTheme.PaperInk.b, 0.42f);
            var shoulders = UiTheme.NewRect("Shoulders", box);
            shoulders.anchorMin = shoulders.anchorMax = shoulders.pivot = new Vector2(0.5f, 0f);
            shoulders.sizeDelta = new Vector2(196f, 150f);
            shoulders.anchoredPosition = new Vector2(0f, -66f);
            UiTheme.AddPanel(shoulders, tone, raycast: false).sprite = UiTheme.Disc;
            var head = UiTheme.NewRect("Head", box);
            head.anchorMin = head.anchorMax = head.pivot = new Vector2(0.5f, 0f);
            head.sizeDelta = new Vector2(96f, 116f);
            head.anchoredPosition = new Vector2(0f, 92f);
            UiTheme.AddPanel(head, tone, raycast: false).sprite = UiTheme.Disc;
            var print = UiTheme.NewRect("PhotoPrint", box);
            UiTheme.Stretch(print);
            var photo = print.gameObject.AddComponent<RawImage>();
            // A touch warm and dim, like a print on the page rather than a screen.
            photo.color = new Color(0.93f, 0.9f, 0.84f);
            photo.raycastTarget = false;
            photo.enabled = false;
            Frame(box, 2f, 0f, UiTheme.PaperRule);
            return photo;
        }

        /// <summary>A rectangular border of <paramref name="thickness"/>, <paramref name="inset"/> in from the edges.</summary>
        private static Graphic[] Frame(RectTransform rect, float thickness, float inset, Color color)
        {
            var bars = new Graphic[4];
            for (int i = 0; i < 4; i++)
            {
                var bar = UiTheme.NewRect($"Frame_{inset}_{i}", rect);
                bool horizontal = i < 2;
                bar.anchorMin = horizontal ? new Vector2(0f, i == 0 ? 1f : 0f) : new Vector2(i == 2 ? 0f : 1f, 0f);
                bar.anchorMax = horizontal ? new Vector2(1f, i == 0 ? 1f : 0f) : new Vector2(i == 2 ? 0f : 1f, 1f);
                bar.pivot = horizontal ? new Vector2(0.5f, i == 0 ? 1f : 0f) : new Vector2(i == 2 ? 0f : 1f, 0.5f);
                bar.sizeDelta = horizontal ? new Vector2(-2f * inset, thickness) : new Vector2(thickness, -2f * inset);
                bar.anchoredPosition = horizontal ? new Vector2(0f, i == 0 ? -inset : inset) : new Vector2(i == 2 ? inset : -inset, 0f);
                bars[i] = UiTheme.AddPanel(bar, color, raycast: false);
            }
            return bars;
        }

        /// <summary>A ruled field row: small label, typed value, and a tap target that rings the value in red pen.</summary>
        private Field AddField(RectTransform page, string key, string label, float x, float y, float width)
        {
            var row = UiTheme.NewRect(key, page);
            Place(row, x, y, width, RowHeight);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var rule = UiTheme.NewRect("Rule", row);
            rule.anchorMin = new Vector2(0f, 0f);
            rule.anchorMax = new Vector2(1f, 0f);
            rule.pivot = new Vector2(0.5f, 0f);
            rule.sizeDelta = new Vector2(0f, 2f);
            UiTheme.AddPanel(rule, UiTheme.PaperRule, raycast: false);
            var l = UiTheme.AddTmp(row, label, UiTheme.PaperLabel, Faint, TextAlignmentOptions.MidlineLeft, UiTheme.HudFontBold, "Label");
            Place(l.rectTransform, 0f, 0f, LabelColumn - 8f, RowHeight);
            l.characterSpacing = 4f;
            l.textWrappingMode = TextWrappingModes.NoWrap;

            var ring = UiTheme.NewRect("Pen", row);
            ring.anchorMin = ring.anchorMax = new Vector2(0f, 0.5f);
            ring.pivot = new Vector2(0f, 0.5f);
            var ringImage = UiTheme.AddPanel(ring, Pen, raycast: false);
            ringImage.sprite = UiTheme.Ring;
            ring.gameObject.SetActive(false);

            var v = UiTheme.AddTmp(row, "", UiTheme.PaperBody, UiTheme.PaperInk, TextAlignmentOptions.MidlineLeft, UiTheme.PaperFontBold, "Value");
            Place(v.rectTransform, LabelColumn, 0f, width - LabelColumn, RowHeight);
            v.textWrappingMode = TextWrappingModes.NoWrap;
            v.enableAutoSizing = true;
            v.fontSizeMin = 28f;
            v.fontSizeMax = UiTheme.PaperBody;

            var field = new Field { Key = key, Value = v, Ring = ringImage };
            var button = row.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => TogglePen(field.Key));
            _fields.Add(field);
            return field;
        }

        private static Button StampButton(RectTransform parent, string label, Color ink, System.Action onClick)
        {
            var (button, text, fill) = UiTheme.AddButton(parent, label, false, onClick, StampWidth, name: label);
            fill.color = ink;
            text.color = UiTheme.Cream;
            text.fontSize = UiTheme.StampLabel;
            var outline = button.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.35f);
            outline.effectDistance = new Vector2(3f, -3f);
            return button;
        }

        // ------------------------------------------------------------------ open / show

        /// <summary>Opens with <paramref name="page"/> on the right, for the car at <paramref name="spot"/> (else whichever car is waiting).</summary>
        public void Open(Page page, CarSpot? spot = null)
        {
            _spot = spot ?? (_shift.TravellerAt(CarSpot.Stop) != null || _shift.TravellerAt(CarSpot.Pit) == null ? CarSpot.Stop : CarSpot.Pit);
            _root.SetActive(true);
            _group.alpha = 0f;
            _slamming = false;
            _stampMark.gameObject.SetActive(false);
            Show(page);
        }

        public void Close()
        {
            if (_slamming || !IsOpen) return;
            _root.SetActive(false);
            _onClosed?.Invoke();
        }

        /// <summary>Fades in over the normal token; called every frame by <see cref="GameUi"/>.</summary>
        public void Tick()
        {
            if (IsOpen && _group.alpha < 1f) _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime / MotionTokens.Normal);
        }

        /// <summary>Redraws the spread (the car at the stop may have changed while it was open).</summary>
        public void Refresh()
        {
            if (IsOpen && !_slamming) Show(_page);
        }

        private void Pick(CarSpot spot)
        {
            _spot = spot;
            Show(_page);
        }

        /// <summary>Puts <paramref name="page"/> on the right and fills both pages for the chosen car.</summary>
        public void Show(Page page)
        {
            _page = page == Page.Passport ? Page.Registration : page;
            if (_page == Page.Permit && !_shift.Decree.permitsRequired) _page = Page.Registration;
            var stop = _shift.TravellerAt(CarSpot.Stop);
            var pit = _shift.TravellerAt(CarSpot.Pit);
            if (_spot == CarSpot.Pit && pit == null) _spot = CarSpot.Stop;
            if (_spot == CarSpot.Stop && stop == null && pit != null) _spot = CarSpot.Pit;
            var t = _spot == CarSpot.Stop ? stop : pit;
            var decree = _shift.Decree;

            if (t != _markedFor)
            {
                _marked.Clear();
                _markedFor = t;
            }

            _today.text = $"<size=70%><color=#E8DFC8B8>TODAY</color></size>  {GameCalendar.Format(decree.date)}";
            SetTab(_regFill, _regLabel, _page == Page.Registration);
            SetTab(_decreeFill, _decreeLabel, _page == Page.Decree);
            SetTab(_permitFill, _permitLabel, _page == Page.Permit);
            SetTab(_uvFill, _uvLabel, _uv);
            _permitTab.SetActive(decree.permitsRequired);
            bool both = stop != null && pit != null;
            _stopTab.gameObject.SetActive(both);
            _pitTab.gameObject.SetActive(both);
            SetTab(_stopFill, _stopLabel, _spot == CarSpot.Stop);
            SetTab(_pitFill, _pitLabel, _spot == CarSpot.Pit);

            FillPassport(t);
            _registration.SetActive(_page == Page.Registration);
            _permit.SetActive(_page == Page.Permit);
            _decree.SetActive(_page == Page.Decree);
            FillRegistration(t);
            FillPermit(t);
            foreach (var tint in _uvTint) tint.SetActive(_uv);
            _seal.SetActive(_uv && t != null && t.passportSealed);
            if (t != null) _sealCountry.text = t.country.ToUpperInvariant();
            _decreeTitle.text = $"No. {decree.day}";
            _decreeBody.text = DecreeText(decree);
            foreach (var f in _fields) DrawPen(f);

            bool open = _shift.State == ShiftState.Open && t != null;
            _stampRow.SetActive(open);
            _approve.interactable = _deny.interactable = open;
            _pit.gameObject.SetActive(_spot == CarSpot.Stop);
            _pit.interactable = open && _spot == CarSpot.Stop && _shift.CanSendToPit;
            _arrest.gameObject.SetActive(decree.arrestsAllowed);
            _arrest.interactable = open;
        }

        private static void SetTab(Image fill, TextMeshProUGUI label, bool selected)
        {
            fill.color = selected ? UiTheme.Amber : UiTheme.Ink;
            label.color = selected ? UiTheme.Ink : UiTheme.Amber;
        }

        private void FillPassport(Traveller t)
        {
            _passportFilled.SetActive(t != null);
            _passportEmpty.gameObject.SetActive(t == null);
            if (t == null)
            {
                _country.text = "";
                _passportEmpty.text = "<b>NO PAPERS</b>\n\nNo car is waiting for a decision.\n\nTap Lift barrier to wave the next car in.";
                return;
            }
            _country.text = $"REPUBLIC OF {t.country.ToUpperInvariant()}";
            _name.Value.text = t.passportName;
            _nationality.Value.text = NPCDataGenerator.Demonym(t.country);
            _born.Value.text = t.birthYear.ToString();
            _number.Value.text = t.passportNumber;
            _expiry.Value.text = GameCalendar.Format(t.passportExpiry);
            _mrz.text = MachineLines(t);
            var picture = PassportPhotoBooth.Instance != null ? PassportPhotoBooth.Instance.Shoot(t) : null;
            _photo.texture = picture;
            _photo.enabled = picture != null;
        }

        private void FillRegistration(Traveller t)
        {
            _registrationFilled.SetActive(t != null);
            _registrationEmpty.gameObject.SetActive(t == null);
            if (t == null)
            {
                _registrationEmpty.text = "No vehicle at the post.";
                return;
            }
            _owner.Value.text = t.registrationName;
            _vehicle.Value.text = t.vehicleModel;
            _plate.Value.text = t.documentPlate;
            _purpose.Value.text = NPCDataGenerator.ReasonText(t.reason);
            _registrationNote.text = $"Compare with the plates on the car{(_spot == CarSpot.Pit ? " in the pit bay" : "")}, front and back.";
        }

        private void FillPermit(Traveller t)
        {
            _permitFilled.SetActive(t != null);
            _permitEmpty.gameObject.SetActive(t == null);
            if (t == null)
            {
                _permitEmpty.text = "No permit on the desk.";
                return;
            }
            _permitHolder.Value.text = t.permitName;
            _permitPurpose.Value.text = NPCDataGenerator.ReasonText(t.reason);
            _permitValid.Value.text = GameCalendar.Format(t.permitExpiry);
        }

        /// <summary>Two passport-style machine-readable lines from the holder's details (decoration; never judged).</summary>
        private static string MachineLines(Traveller t)
        {
            static string Clean(string s) => s.ToUpperInvariant().Replace(' ', '<').Replace('-', '<');
            string code = (t.country.Length >= 3 ? t.country.Substring(0, 3) : t.country).ToUpperInvariant();
            var parts = t.passportName.Split(' ');
            string surname = parts.Length > 1 ? parts[parts.Length - 1] : t.passportName;
            string given = parts.Length > 1 ? string.Join("<", parts, 0, parts.Length - 1) : "";
            string line1 = $"P<{code}{Clean(surname)}<<{Clean(given)}".PadRight(30, '<');
            string line2 = $"{t.passportNumber.Replace(" ", "")}<{code}{t.birthYear % 100:00}".PadRight(30, '<');
            return line1.Substring(0, 30) + "\n" + line2.Substring(0, 30);
        }

        private static string DecreeText(DailyDecree d)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < d.rules.Count; i++) sb.Append($"{i + 1}.<indent=6%>{d.rules[i]}</indent>\n");
            if (d.bulletins.Count > 0)
            {
                sb.Append("\n<size=80%><color=#1F1C199E><b>WANTED (RADIO)</b></color></size>\n");
                foreach (var b in d.bulletins)
                    sb.Append($"<b>{b.name}</b>, {NPCDataGenerator.Demonym(b.country)}, plate ending {b.plateEnding[0]}-{b.plateEnding[1]}\n");
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ red pen

        /// <summary>
        /// Rings (or un-rings) a passport or registration field in red pen. Keys: p.name, p.nationality, p.born,
        /// p.number, p.expiry, r.owner, r.vehicle, r.plate, r.purpose, m.name, m.purpose, m.expiry. Marks belong to the
        /// traveller on the desk.
        /// </summary>
        public void TogglePen(string key)
        {
            if (_slamming || _markedFor == null) return;
            if (!_marked.Remove(key)) _marked.Add(key);
            Haptics.Tick();
            foreach (var f in _fields)
                if (f.Key == key) DrawPen(f);
        }

        private void DrawPen(Field f)
        {
            bool on = _marked.Contains(f.Key);
            f.Ring.gameObject.SetActive(on);
            if (!on) return;
            f.Value.ForceMeshUpdate();
            float width = Mathf.Min(f.Value.preferredWidth, f.Value.rectTransform.rect.width) + 44f;
            var r = f.Ring.rectTransform;
            r.sizeDelta = new Vector2(width, RowHeight - 4f);
            r.anchoredPosition = new Vector2(LabelColumn - 22f, 0f);
            r.localRotation = Quaternion.Euler(0f, 0f, f.Key.Length % 2 == 0 ? 1.5f : -1.5f);
        }

        // ------------------------------------------------------------------ stamping

        /// <summary>Slams the stamp for <paramref name="decision"/> on the open papers, as its button does.</summary>
        public void Slam(InspectionDecision decision)
        {
            if (_slamming || !IsOpen) return;
            // Mirrors the hidden Arrest button: a stamp the shift would refuse must not land and close the papers.
            if (decision == InspectionDecision.Arrest && !_shift.Decree.arrestsAllowed) return;
            var spot = _spot;
            string word = decision switch
            {
                InspectionDecision.Approve => "APPROVED",
                InspectionDecision.Deny => "ENTRY DENIED",
                _ => "ARRESTED"
            };
            Color ink = decision == InspectionDecision.Approve ? UiTheme.StampGreen : UiTheme.StampRed;
            _host.StartCoroutine(SlamRoutine(word, ink, () => _shift.Decide(spot, decision)));
        }

        /// <summary>Slams the TO PIT stamp, as its button does.</summary>
        public void SlamPit()
        {
            if (_slamming || !IsOpen || !_shift.CanSendToPit) return;
            _host.StartCoroutine(SlamRoutine("TO PIT", UiTheme.PaperInk, _shift.SendToPit));
        }

        private IEnumerator SlamRoutine(string word, Color ink, System.Action act)
        {
            _slamming = true;
            foreach (var b in new[] { _approve, _deny, _pit, _arrest }) b.interactable = false;
            _stampWord.text = word;
            foreach (var g in _stampInk) g.color = new Color(ink.r, ink.g, ink.b, 1f);
            _stampGroup.alpha = 0f;
            _stampMark.gameObject.SetActive(true);
            float tilt = MotionTokens.StampTilt + Random.Range(-2f, 2f);

            // Punch: drops from above the paper and over-presses (scale 1.7 to 0.92), then springs back to 1.
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / MotionTokens.StampDrop);
                float e = 1f - (1f - t) * (1f - t);
                _stampMark.localScale = Vector3.one * Mathf.Lerp(1.7f, 0.92f, e);
                _stampMark.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, tilt, e));
                _stampGroup.alpha = Mathf.Lerp(0f, 0.9f, e);
                yield return null;
            }
            Haptics.Thud();
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / MotionTokens.Fast);
                _stampMark.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, t * (2f - t));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(MotionTokens.StampHold);

            _slamming = false;
            _root.SetActive(false);
            act?.Invoke();
            _onClosed?.Invoke();
        }
    }
}
