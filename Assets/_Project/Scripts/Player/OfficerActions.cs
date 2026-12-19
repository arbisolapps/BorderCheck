using System.Collections.Generic;
using System.Text;
using BorderCheck.Contraband;
using BorderCheck.Core;
using BorderCheck.Shift;
using BorderCheck.UI;
using BorderCheck.Vehicle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BorderCheck.Player
{
    /// <summary>
    /// Snap-to-Inspect hotspots. On foot, the nearest hotspot within reach (entry barrier lever, booth desk, the
    /// stopped car's window, bonnet and boot, the pit bay) offers its actions on the <see cref="ActionBarView"/>.
    /// The entry barrier can be lifted from anywhere on foot or from the desk (the lever works remotely), and when the
    /// car stops the officer's view turns to it, leaving the desk close-up if that is where they were;
    /// a close-up hands the camera to a steady anchor with Back to step away. In the bonnet or boot close-up the lid
    /// opens and closes from the bar or by tapping it; a package has to be spotted and tapped in the 3D view to be
    /// seized, and nothing on the bar says whether one is there. Rebuilds the bar only when what it shows changes.
    /// </summary>
    public class OfficerActions : MonoBehaviour
    {
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private ShiftController shift;
        [SerializeField] private CameraModeDirector director;
        [SerializeField] private OfficerMotor officer;
        [SerializeField] private ActionBarView view;
        [SerializeField] private GameUi ui;
        [SerializeField] private InspectionTorch torch;

        [Header("Fixed hotspots (ground points)")]
        [SerializeField] private Transform entryLever;
        [SerializeField] private Transform deskSpot;
        [SerializeField] private Transform pitSpot;
        [Tooltip("A hotspot offers its actions when the officer stands within this many metres of it.")]
        [SerializeField] private float reach = 2.3f;

        private enum Spot { None, EntryLever, Desk, Window, Bonnet, Boot, Cargo, Pit, BackSeat }

        private const string CargoBoxName = "CargoBox";
        private const string CabinStashId = "Cabin";

        private VehiclePathMover _anchorsFor;
        private Transform _window, _hood, _trunk, _cargo, _backDoor;
        private bool _hasCargoBox;
        private VehiclePathMover _stashesFor;
        private ContrabandStash[] _stashes;

        private readonly List<ActionBarView.Action> _actions = new List<ActionBarView.Action>();
        private readonly StringBuilder _signature = new StringBuilder();
        private string _shown;
        private float _nextRefresh;
        private CameraMode _lastMode;

        // A tap in the 3D view: pressed and released close together, quickly, and not on the interface.
        private const float TapSlop = 30f, TapTime = 0.35f, TapPadding = 36f;
        private bool _pressed, _pressOnUi;
        private Vector2 _pressAt, _dragLast;
        private float _pressTime;
        private bool _wasAtBooth, _wasAtPit;
        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();

        /// <summary>Beyond this distance from the stopped car the view is not turned to it.</summary>
        private const float TurnToCarDistance = 15f;

        private void OnEnable() => queue.OnVehicleArrivedAtBooth += FaceArrivingCar;
        private void OnDisable() => queue.OnVehicleArrivedAtBooth -= FaceArrivingCar;

        private bool CanLiftEntry => queue.VehicleAtEntry && queue.CurrentVehicle == null;

        private void LiftEntry()
        {
            queue.LiftEntryBarrier();
            _nextRefresh = 0f;
        }

        /// <summary>A car waits at the stop, the officer is on foot and not already walking somewhere.</summary>
        public bool CanGoToDriver => director.Mode == CameraMode.Walk && queue.VehicleAtBooth && !officer.Walking &&
                                     RefreshAnchors(queue.CurrentVehicle) && _window != null;

        /// <summary>
        /// Walks the officer round the stopped car to stand at the driver's window, facing the driver. The stick or a
        /// look drag takes over at any time.
        /// </summary>
        public void GoToDriver()
        {
            var car = queue.CurrentVehicle;
            if (car == null || !RefreshAnchors(car) || _window == null) return;
            // The window close-up sits 0.8 m off the glass; stand a little further back, clear of the door.
            var stand = _window.position - _window.forward * 0.6f;
            var driver = _window.position + _window.forward * 1.4f;
            officer.WalkTo(stand, driver, BodyBounds(car), cancellable: true);
            _nextRefresh = 0f;
        }

        /// <summary>The car's solid bounds (its colliders), which a walk steers round.</summary>
        public static Bounds? BodyBounds(VehiclePathMover car)
        {
            Bounds? b = null;
            foreach (var c in car.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled) continue;
                if (b.HasValue) { var e = b.Value; e.Encapsulate(c.bounds); b = e; }
                else b = c.bounds;
            }
            return b;
        }

        /// <summary>The car has pulled up at the stop: turn the officer's view to it.</summary>
        private void FaceArrivingCar(VehiclePathMover car)
        {
            if (car == null || director.Mode == CameraMode.Showcase || (ui != null && ui.PanelOpen)) return;
            if (director.Mode == CameraMode.Inspect)
            {
                // Only the desk close-up looks away from the lane; the others already frame the car.
                if (director.InspectPreset != InspectionCameraPreset.Desk) return;
                director.ExitInspect();
            }
            var at = car.transform.position + Vector3.up * 1.1f;
            var d = at - officer.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > TurnToCarDistance * TurnToCarDistance) return;
            officer.TurnToFace(at);
        }

        private void Update()
        {
            LeaveCloseUpWhenCarLeaves();
            ReadTap();
            // Refresh ten times a second, or at once when the camera mode flips.
            bool flipped = director.Mode != _lastMode;
            if (!flipped && Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.1f;
            _lastMode = director.Mode;

            _actions.Clear();
            string title = null, hint = null;

            if (director.Mode == CameraMode.Showcase || (ui != null && ui.PanelOpen) || (shift != null && shift.State != ShiftState.Open))
            {
                if (_shown != "") view.Hide();
                _shown = "";
                return;
            }

            if (director.Mode == CameraMode.Inspect) DescribeCloseUp(director.InspectPreset, out title, out hint);
            else
            {
                var spot = NearestSpot();
                if (spot != Spot.None) DescribeSpot(spot, out title, out hint);
                // The barrier lifts from wherever the officer stands (the lever spot already offers it), and it comes
                // first: a waiting car is the thing to deal with.
                if (spot != Spot.EntryLever && CanLiftEntry)
                {
                    _actions.Insert(0, new ActionBarView.Action("Lift barrier", LiftEntry));
                    if (title == null) title = "Car at the barrier";
                }
                // A car at the stop and the officer away from it: one tap walks them round to the driver's window.
                if (CanGoToDriver && spot != Spot.Window && spot != Spot.Bonnet && spot != Spot.Boot && spot != Spot.Cargo)
                {
                    _actions.Insert(0, new ActionBarView.Action("Go to driver", GoToDriver));
                    if (title == null) title = "Car at the stop";
                }
                if (_actions.Count > 3) _actions.RemoveRange(3, _actions.Count - 3);
            }

            if (title == null && _actions.Count == 0)
            {
                if (_shown != "") view.Hide();
                _shown = "";
                return;
            }

            _signature.Clear().Append(title).Append('|').Append(hint);
            foreach (var a in _actions) _signature.Append('|').Append(a.Label);
            string signature = _signature.ToString();
            if (signature == _shown) return;
            _shown = signature;
            view.Show(title, hint, _actions);
        }

        // ------------------------------------------------------------------ on foot

        private Spot NearestSpot()
        {
            var here = officer.transform.position;
            Spot best = Spot.None;
            float bestSqr = reach * reach;
            void Consider(Spot s, Transform t)
            {
                if (t == null) return;
                var d = t.position - here;
                d.y = 0f;
                if (d.sqrMagnitude < bestSqr)
                {
                    bestSqr = d.sqrMagnitude;
                    best = s;
                }
            }

            Consider(Spot.EntryLever, entryLever);
            Consider(Spot.Desk, deskSpot);
            if (queue.VehicleAtPit) Consider(Spot.Pit, pitSpot);
            if (queue.VehicleAtBooth && RefreshAnchors(queue.CurrentVehicle))
            {
                Consider(Spot.Window, _window);
                Consider(Spot.Bonnet, _hood);
                if (_hasCargoBox) Consider(Spot.Cargo, _cargo != null ? _cargo : _trunk);
                else Consider(Spot.Boot, _trunk);
                Consider(Spot.BackSeat, _backDoor);
            }
            return best;
        }

        private void DescribeSpot(Spot spot, out string title, out string hint)
        {
            hint = null;
            switch (spot)
            {
                case Spot.EntryLever:
                    title = "Entry barrier";
                    if (CanLiftEntry)
                        _actions.Add(new ActionBarView.Action("Lift barrier", LiftEntry));
                    else if (queue.CurrentVehicle != null) hint = queue.VehicleAtBooth ? "Decide on the car at the stop first" : "Car pulling in";
                    else hint = queue.QueueCount == 0 ? "No more cars this shift" : "Next car pulling up";
                    break;

                case Spot.Desk:
                    title = "Booth desk";
                    _actions.Add(new ActionBarView.Action("Sit at desk", () => director.EnterInspect(InspectionCameraPreset.Desk)));
                    _actions.Add(new ActionBarView.Action("Decree", () => ui.OpenPapers(DocumentsView.Page.Decree)));
                    break;

                case Spot.Window:
                    title = "Driver's window";
                    _actions.Add(new ActionBarView.Action("Take papers", () => ui.OpenPapers(DocumentsView.Page.Passport, CarSpot.Stop)));
                    _actions.Add(new ActionBarView.Action("Question", ui.OpenQuestions));
                    _actions.Add(new ActionBarView.Action("Look in", () => director.EnterInspect(InspectionCameraPreset.DriverWindow)));
                    break;

                case Spot.Bonnet:
                    title = "Bonnet";
                    _actions.Add(new ActionBarView.Action("Check bonnet", () => director.EnterInspect(InspectionCameraPreset.Hood)));
                    break;

                case Spot.Boot:
                    title = "Boot";
                    hint = "Check the plate against the registration";
                    _actions.Add(new ActionBarView.Action("Check boot", () => director.EnterInspect(InspectionCameraPreset.Trunk)));
                    break;

                case Spot.Cargo:
                    title = "Cargo";
                    hint = "Check the plate against the registration";
                    _actions.Add(new ActionBarView.Action("Check cargo", () => director.EnterInspect(InspectionCameraPreset.CargoBay)));
                    break;

                case Spot.BackSeat:
                    title = "Back seat";
                    _actions.Add(new ActionBarView.Action("Search back seat", () => director.EnterInspect(InspectionCameraPreset.Cabin)));
                    break;

                case Spot.Pit:
                    title = "Pit bay";
                    _actions.Add(new ActionBarView.Action("Papers", () => ui.OpenPapers(DocumentsView.Page.Passport, CarSpot.Pit)));
                    _actions.Add(new ActionBarView.Action("Down the pit", () => director.EnterInspect(InspectionCameraPreset.Pit)));
                    break;

                default:
                    title = null;
                    break;
            }
        }

        // ------------------------------------------------------------------ close-ups

        private void DescribeCloseUp(InspectionCameraPreset preset, out string title, out string hint)
        {
            hint = null;
            title = preset switch
            {
                InspectionCameraPreset.Desk => "Booth desk",
                InspectionCameraPreset.DriverWindow => "Driver's window",
                InspectionCameraPreset.Hood => "Bonnet",
                InspectionCameraPreset.Trunk => "Boot",
                InspectionCameraPreset.CargoBay => "Cargo",
                InspectionCameraPreset.Pit => "Under the car",
                InspectionCameraPreset.Cabin => "Back seat",
                _ => null
            };

            switch (preset)
            {
                case InspectionCameraPreset.Desk:
                    if (CanLiftEntry) _actions.Add(new ActionBarView.Action("Lift barrier", LiftEntry));
                    _actions.Add(new ActionBarView.Action("Papers", () => ui.OpenPapers(DocumentsView.Page.Passport)));
                    _actions.Add(new ActionBarView.Action("Decree", () => ui.OpenPapers(DocumentsView.Page.Decree)));
                    break;
                case InspectionCameraPreset.DriverWindow:
                    _actions.Add(new ActionBarView.Action("Take papers", () => ui.OpenPapers(DocumentsView.Page.Passport, CarSpot.Stop)));
                    _actions.Add(new ActionBarView.Action("Question", ui.OpenQuestions));
                    break;
                case InspectionCameraPreset.Hood:
                case InspectionCameraPreset.Trunk:
                    DescribeLid(preset == InspectionCameraPreset.Hood ? "Hood" : "Trunk",
                        preset == InspectionCameraPreset.Hood ? "bonnet" : "boot", ref hint);
                    break;
                case InspectionCameraPreset.CargoBay:
                    DescribeLid(BayStashId(InspectionCameraPreset.CargoBay), "cargo", ref hint);
                    break;
                case InspectionCameraPreset.Pit:
                    _actions.Add(new ActionBarView.Action("Papers", () => ui.OpenPapers(DocumentsView.Page.Passport, CarSpot.Pit)));
                    break;
                case InspectionCameraPreset.Cabin:
                    // Nothing to open: what lies on the seat is in plain view, and only lifting it shows what is under.
                    if (CoversIn(queue.CurrentVehicle, CabinStashId) != null) hint = "Tap each thing to look under it";
                    break;
            }

            // The bar holds three buttons and Back must stay: drop the quietest extras (the decree is also a papers tab).
            if (_actions.Count > 2) _actions.RemoveRange(2, _actions.Count - 2);
            // The torch is the player's to switch (HUD); under the car there is nothing to see without it.
            if (preset == InspectionCameraPreset.Pit && hint == null && torch != null && torch.Mode == TorchMode.Off)
                hint = "Too dark: switch the torch on";
            _actions.Add(new ActionBarView.Action("Back", StepAway));
        }

        private void DescribeLid(string stashId, string part, ref string hint)
        {
            var lid = FindStash(queue.CurrentVehicle, stashId);
            // An open load bed has nothing to lift; what is on it is in plain view.
            if (lid == null || lid.Lidless) return;
            // Whether anything is hidden is for the player to find: the bar only opens and closes the lid.
            if (!lid.IsOpen) hint = $"Tap the {part} to open it";
            else if (CoversIn(queue.CurrentVehicle, stashId) != null) hint = "Tap each place to check under it";
            _actions.Add(new ActionBarView.Action(lid.IsOpen ? $"Close {part}" : $"Open {part}", () =>
            {
                lid.ToggleOpen();
                _nextRefresh = 0f;
            }));
        }

        // ------------------------------------------------------------------ 3D taps

        private void ReadTap()
        {
            var pointer = Pointer.current;
            if (pointer == null || director.Mode != CameraMode.Inspect) return;
            var at = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame)
            {
                _pressed = true;
                _pressAt = at;
                _dragLast = at;
                _pressTime = Time.unscaledTime;
                _pressOnUi = OverUi(at);
            }
            else if (_pressed && !_pressOnUi && pointer.press.isPressed && torch != null && torch.Mode != TorchMode.Off)
            {
                // A drag swings the torch beam over the close-up; a tap (below) still checks what is under it.
                if ((at - _pressAt).sqrMagnitude >= TapSlop * TapSlop)
                    torch.AimBy((at - _dragLast) / Mathf.Max(1f, Screen.height));
                _dragLast = at;
            }
            if (pointer.press.wasReleasedThisFrame && _pressed)
            {
                _pressed = false;
                if (!_pressOnUi && (at - _pressAt).sqrMagnitude < TapSlop * TapSlop && Time.unscaledTime - _pressTime < TapTime)
                    TapAt(at);
            }
        }

        private static bool OverUi(Vector2 at)
        {
            var events = EventSystem.current;
            if (events == null) return false;
            UiHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = at }, UiHits);
            return UiHits.Count > 0;
        }

        /// <summary>
        /// A tap at <paramref name="screen"/> in a bonnet, boot or cargo close-up: a package in an open bay is seized,
        /// otherwise a tap on the lid opens or closes it. Returns whether the tap did something.
        /// </summary>
        public bool TapAt(Vector2 screen)
        {
            if (director.Mode != CameraMode.Inspect || (ui != null && ui.PanelOpen)) return false;
            string stashId = BayStashId(director.InspectPreset);
            var car = queue.CurrentVehicle;
            var lid = stashId != null ? FindStash(car, stashId) : null;
            var cam = Camera.main;
            if (lid == null || cam == null) return false;

            var covers = CoversIn(car, stashId);
            if ((lid.IsOpen || lid.Lidless) && shift != null && shift.Decree.searchesAllowed && shift.PackagesIn(stashId) > 0)
            {
                foreach (Transform child in car.transform)
                {
                    if (!child.name.StartsWith("Contraband_") || !child.name.EndsWith("_" + stashId)) continue;
                    // Still under a cover: it has to be found first.
                    if (covers != null && !covers.Revealed(child.gameObject)) continue;
                    if (!OnScreen(child.GetComponentsInChildren<Renderer>(), cam, screen)) continue;
                    shift.SeizeIn(stashId);
                    Haptics.Tick();
                    _nextRefresh = 0f;
                    return true;
                }
            }
            // A place in the open bay still to check: lift its cover and see what is under it.
            if ((lid.IsOpen || lid.Lidless) && covers != null)
            {
                foreach (var cover in covers.Covers)
                {
                    if (cover.Checked || cover.Body == null || !OnScreen(cover.Body.GetComponentsInChildren<Renderer>(), cam, screen, 0f)) continue;
                    var found = covers.Check(cover);
                    if (found != null) Haptics.Thud(); else Haptics.Tick();
                    _nextRefresh = 0f;
                    return true;
                }
            }
            if (!lid.Lidless && OnScreen(lid.GetComponentsInChildren<Renderer>(), cam, screen))
            {
                lid.ToggleOpen();
                Haptics.Tick();
                _nextRefresh = 0f;
                return true;
            }
            return false;
        }

        /// <summary>Where <paramref name="target"/> (a package or lid) shows on screen, for automated taps; null if hidden.</summary>
        public Vector2? ScreenPointOf(Transform target)
        {
            var cam = Camera.main;
            if (target == null || cam == null) return null;
            var renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return null;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            var p = cam.WorldToScreenPoint(b.center);
            return p.z > 0f ? new Vector2(p.x, p.y) : (Vector2?)null;
        }

        /// <summary>The search covers laid in the bay <paramref name="stashId"/> of <paramref name="car"/>, or null.</summary>
        public static SearchCovers CoversIn(VehiclePathMover car, string stashId)
        {
            if (car == null || stashId == null) return null;
            var holder = car.transform.Find("SearchCovers_" + stashId);
            return holder != null ? holder.GetComponent<SearchCovers>() : null;
        }

        /// <summary>Whether <paramref name="screen"/> falls within the on-screen box of these renderers, padded for fingers.</summary>
        private static bool OnScreen(Renderer[] renderers, Camera cam, Vector2 screen) => OnScreen(renderers, cam, screen, TapPadding);

        private static bool OnScreen(Renderer[] renderers, Camera cam, Vector2 screen, float padding)
        {
            if (renderers.Length == 0) return false;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = cam.WorldToScreenPoint(corner);
                if (p.z <= 0f) return false;
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
            }
            return screen.x >= xMin - padding && screen.x <= xMax + padding && screen.y >= yMin - padding && screen.y <= yMax + padding;
        }

        /// <summary>
        /// A close-up on a car ends the moment that car is released (stamped, or waved to the pit), so the camera is
        /// already gliding back as the car pulls away instead of staring at the empty stop. Only the release edge counts:
        /// a close-up opened with no car there is left alone.
        /// </summary>
        private void LeaveCloseUpWhenCarLeaves()
        {
            bool atBooth = queue.VehicleAtBooth, atPit = queue.VehicleAtPit;
            bool boothLeft = _wasAtBooth && !atBooth, pitLeft = _wasAtPit && !atPit;
            _wasAtBooth = atBooth;
            _wasAtPit = atPit;
            if (director.Mode != CameraMode.Inspect) return;
            var preset = director.InspectPreset;
            bool onStopCar = preset == InspectionCameraPreset.DriverWindow || preset == InspectionCameraPreset.Hood ||
                             preset == InspectionCameraPreset.Trunk || preset == InspectionCameraPreset.CargoBay ||
                             preset == InspectionCameraPreset.Cabin;
            if ((onStopCar && boothLeft) || (preset == InspectionCameraPreset.Pit && pitLeft)) director.ExitInspect();
        }

        private void StepAway()
        {
            // The officer shuts what they opened before stepping back.
            if (queue.CurrentVehicle != null)
                foreach (var s in queue.CurrentVehicle.GetComponentsInChildren<ContrabandStash>())
                    if (s.IsOpen) s.ToggleOpen();
            director.ExitInspect();
        }

        // ------------------------------------------------------------------ car anchors

        /// <summary>Caches the stopped car's close-up anchors; the hotspots stand on the ground under them.</summary>
        private bool RefreshAnchors(VehiclePathMover car)
        {
            if (car == null) return false;
            if (car == _anchorsFor) return true;
            _anchorsFor = car;
            _window = car.transform.Find("CamAnchor_Window");
            _hood = car.transform.Find("CamAnchor_Hood");
            _trunk = car.transform.Find("CamAnchor_Trunk");
            _cargo = car.transform.Find("CamAnchor_Cargo");
            // Only cars with a back seat have one: the spot by the rear door where the officer leans in.
            _backDoor = car.transform.Find("Hotspot_Cabin");
            _hasCargoBox = car.transform.Find(CargoBoxName) != null && FindStash(car, "Trunk") == null;
            return true;
        }

        /// <summary>
        /// The stash a close-up looks into. The cargo view uses the tailgate where the vehicle has one, else the open
        /// load bed (the GAZ has no boot).
        /// </summary>
        private string BayStashId(InspectionCameraPreset preset)
        {
            switch (preset)
            {
                case InspectionCameraPreset.Hood: return "Hood";
                case InspectionCameraPreset.Trunk: return "Trunk";
                case InspectionCameraPreset.Cabin: return CabinStashId;
                case InspectionCameraPreset.CargoBay:
                    return FindStash(queue.CurrentVehicle, "Trunk") != null ? "Trunk" : CargoBoxName;
                default: return null;
            }
        }

        private ContrabandStash FindStash(VehiclePathMover car, string stashId)
        {
            if (car == null) return null;
            if (car != _stashesFor)
            {
                _stashesFor = car;
                _stashes = car.GetComponentsInChildren<ContrabandStash>(true);
            }
            foreach (var stash in _stashes)
                if (stash != null && stash.stashId == stashId) return stash;
            return null;
        }
    }
}
