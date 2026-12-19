using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BorderCheck.Contraband;
using BorderCheck.Core;
using BorderCheck.Inspection;
using BorderCheck.Player;
using BorderCheck.UI;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Shift
{
    /// <summary>
    /// Development smoke test, only with the <c>-autoplay</c> launch argument: plays two whole shifts through the
    /// same paths a player uses. The officer walks between spots, takes the driver-window close-up, reads the papers
    /// (ringing a faulty field in red pen), searches the bonnet and boot by tapping the lids and packages, sends one
    /// car to the pit, stamps every decision (one deliberately wrong per shift), and moves on through the summary.
    /// A screenshot is saved to the app's files folder at each beat as <c>auto_d{day}_{nn}_{step}.png</c>; every
    /// step is logged with an [AutoPlay] tag, and the run ends with FAILED if a required close-up was never shot.
    /// </summary>
    public class ShiftAutoPlay : MonoBehaviour
    {
        [SerializeField] private ShiftController shift;
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private GameUi ui;
        [SerializeField] private CameraModeDirector director;
        [SerializeField] private OfficerMotor officer;
        [SerializeField] private OfficerActions actions;
        [SerializeField] private Transform entryLever;
        [SerializeField] private Transform pitSpot;

        private const float Beat = 1.2f;
        private const float CarTimeout = 60f;
        private const float WalkTimeout = 14f;
        private const int ShiftsToPlay = 2;
        private const string ShiftsKey = "bc_autoplay_shifts";
        private const string ShotsKey = "bc_autoplay_shots";

        // The close-ups the brief asks to verify; the last shift fails the run if any never got a shot.
        private static readonly string[] Required = { "lever", "window", "papers", "stamp", "hood_open", "trunk_open", "pit_under" };

        private static readonly Vector3 QueueHead = new Vector3(2f, 1f, -13f);

        private bool _active;
        private int _shot;
        private readonly HashSet<string> _taken = new HashSet<string>();

        private void Awake()
        {
            // Before any Start: cars are given their papers as they spawn.
            _active = LaunchArgs.Has("-autoplay") && shift != null;
            if (_active)
            {
                shift.ForceSearchCar = true;
                shift.ForceShowcaseFaults = true;
            }
        }

        private void Start()
        {
            if (!_active || !shift.isActiveAndEnabled) return;
            // Count shifts across the next-day scene reload; a fresh launch starts again.
            bool fresh = Time.realtimeSinceStartup < 30f;
            int played = fresh ? 0 : PlayerPrefs.GetInt(ShiftsKey, 0);
            if (!fresh)
                foreach (var s in PlayerPrefs.GetString(ShotsKey, "").Split(','))
                    if (s.Length > 0) _taken.Add(s);
            if (played >= ShiftsToPlay)
            {
                Log("done: all shifts played");
                return;
            }
            StartCoroutine(Play(played));
        }

        private IEnumerator Play(int played)
        {
            Log($"day {shift.Day} starts");
            yield return new WaitForSeconds(2.5f);
            yield return Shot("briefing");
            ui.PressSheetButton();
            yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.4f);

            for (int car = 0; car < shift.CarsTotal; car++)
            {
                bool first = car == 0;
                yield return Leave();
                // The second car is let in from the booth desk (the lever works from anywhere), which also checks that
                // the view leaves the desk and turns to the car when it stops. The others use the lever.
                var desk = car == 1 ? GameObject.Find("Hotspot_BoothDesk") : null;
                if (desk != null)
                {
                    yield return Walk(desk.transform.position, QueueHead, "the booth desk");
                    yield return Until(() => queue.VehicleAtEntry, "a car waiting at the barrier");
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot("queue_head");
                    director.EnterInspect(InspectionCameraPreset.Desk);
                    yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.2f);
                    queue.LiftEntryBarrier();
                    yield return Until(() => shift.TravellerAt(CarSpot.Stop) != null, "the car at the stop");
                    yield return new WaitForSeconds(MotionTokens.CameraBlend + 1.2f);
                    Log($"after the car stopped: camera mode {director.Mode}");
                    yield return Shot("arrival_turn");
                }
                else if (first && played == 0)
                {
                    // One lever case per run; everyone else lifts it from where they stand, as a player would.
                    yield return Walk(entryLever.position, QueueHead, "the entry lever");
                    yield return Until(() => queue.VehicleAtEntry, "a car waiting at the barrier");
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot("lever");
                    queue.LiftEntryBarrier();
                }
                else
                {
                    yield return Until(() => queue.VehicleAtEntry, "a car waiting at the barrier");
                    yield return new WaitForSeconds(0.4f);
                    queue.LiftEntryBarrier();
                }
                yield return Until(() => shift.TravellerAt(CarSpot.Stop) != null, "the car at the stop");
                var t = shift.TravellerAt(CarSpot.Stop);
                var vehicle = queue.CurrentVehicle;
                Log($"car {car + 1}: {t.passportName}, {t.vehicleModel}, plate {t.physicalPlate}, faults [{t.violations}], expected {t.Expected}");

                // Go to driver (the player's button), look in, then take the close-up.
                yield return GoToDriver(vehicle);
                if (first) yield return Shot("window_standing");
                director.EnterInspect(InspectionCameraPreset.DriverWindow);
                yield return new WaitForSeconds(MotionTokens.CameraBlend + MotionTokens.WindowRoll);
                if (first) yield return Shot("window");

                // Question the driver at the window, as the decree asks from day 2.
                if (shift.Decree.questioning)
                {
                    ui.OpenQuestions();
                    foreach (Question q in Enum.GetValues(typeof(Question)))
                    {
                        ui.Questions.Ask(q);
                        yield return new WaitForSeconds(0.25f);
                    }
                    if (first || ((t.violations & Violation.StoryMismatch) != 0 && !_taken.Contains("questions_story")))
                        yield return Shot((t.violations & Violation.StoryMismatch) != 0 ? "questions_story" : "questions");
                    ui.Questions.Close();
                    yield return new WaitForSeconds(0.2f);
                }

                ui.OpenPapers(DocumentsView.Page.Registration, CarSpot.Stop);
                yield return new WaitForSeconds(0.5f);
                MarkFaults(t);
                if (shift.Decree.permitsRequired && (first || (t.violations & Violation.PermitExpired) != 0))
                {
                    ui.Documents.Show(DocumentsView.Page.Permit);
                    yield return new WaitForSeconds(0.2f);
                    if (!_taken.Contains("papers_permit")) yield return Shot("papers_permit");
                    ui.Documents.Show(DocumentsView.Page.Registration);
                }
                if (shift.Decree.sealRequired && (first || (t.violations & Violation.ForgedPassport) != 0))
                {
                    ui.Documents.SetUv(true);
                    yield return new WaitForSeconds(0.2f);
                    yield return Shot(t.passportSealed ? "papers_uv_seal" : "papers_uv_forged");
                    ui.Documents.SetUv(false);
                }
                yield return new WaitForSeconds(0.2f);
                bool faulty = t.violations != Violation.None;
                if (first || (faulty && !_taken.Contains("papers_pen"))) yield return Shot(faulty ? "papers_pen" : "papers");
                if (first)
                {
                    ui.Documents.Show(DocumentsView.Page.Decree);
                    yield return Shot("papers_decree");
                }
                ui.Documents.Close();

                if (t.contraband.Count > 0 && shift.Decree.searchesAllowed)
                    yield return Search(vehicle, car);
                else if (shift.Decree.searchesAllowed)
                    yield return LookInBays(vehicle);

                if (car == 1 && shift.CanSendToPit)
                {
                    yield return PitRound(t);
                    continue;
                }

                var call = car == 3 ? Wrong(t.Expected) : t.Expected;
                if (car == 3) Log($"car {car + 1}: deliberately wrong call {call}");
                // The verdict is stamped from inside the last close-up, as a player would; that close-up must end
                // by itself once the car is released (OfficerActions.LeaveCloseUpWhenCarLeaves).
                bool held = director.Mode == CameraMode.Inspect;
                var heldPreset = director.InspectPreset;
                ui.OpenPapers(DocumentsView.Page.Registration, CarSpot.Stop);
                yield return new WaitForSeconds(0.4f);
                ui.Documents.Slam(call);
                yield return new WaitForSeconds(MotionTokens.StampDrop + MotionTokens.Fast + 0.05f);
                if (first || car == 3) yield return Shot($"stamp_{call.ToString().ToLowerInvariant()}");
                yield return new WaitForSeconds(0.6f);
                if (first || car == 3) yield return Shot($"car{car + 1}_verdict");
                yield return new WaitForSeconds(Beat);
                if (held)
                {
                    if (director.Mode == CameraMode.Inspect) Log($"FAILED: the {heldPreset} close-up stayed open after car {car + 1} left");
                    else Log($"car {car + 1}: {heldPreset} close-up ended as the car left");
                }
            }

            yield return Until(() => shift.State == ShiftState.Summary, "the end-of-shift summary");
            yield return new WaitForSeconds(2.4f);
            yield return Shot("summary");
            Log($"day {shift.Day} summary: {shift.CountCorrect()} of {shift.CarsTotal} right, shift pay {shift.MoneyEarned}, balance {shift.Money}");

            PlayerPrefs.SetInt(ShiftsKey, played + 1);
            PlayerPrefs.SetString(ShotsKey, string.Join(",", _taken));
            PlayerPrefs.Save();
            if (played + 1 < ShiftsToPlay)
            {
                ui.PressSheetButton();
                yield break;
            }
            var missing = new List<string>();
            foreach (var r in Required)
            {
                bool found = false;
                foreach (var s in _taken) found |= s.StartsWith(r, StringComparison.Ordinal);
                if (!found) missing.Add(r);
            }
            Log(missing.Count == 0 ? "done: all shifts played" : $"FAILED: no shot of {string.Join(", ", missing)}");
#if UNITY_EDITOR
            // Back to Edit Mode, so the editor's command runner can take the next scene build or capture.
            UnityEditor.EditorApplication.ExitPlaymode();
#endif
        }

        /// <summary>Rings the fields that show this traveller's faults, as a player would with the red pen.</summary>
        private void MarkFaults(Traveller t)
        {
            var v = t.violations;
            if ((v & Violation.NameMismatch) != 0)
            {
                ui.Documents.TogglePen("p.name");
                ui.Documents.TogglePen(t.registrationName != t.passportName ? "r.owner" : "m.name");
            }
            if ((v & Violation.PermitExpired) != 0) ui.Documents.TogglePen("m.expiry");
            if ((v & Violation.PassportExpired) != 0) ui.Documents.TogglePen("p.expiry");
            if ((v & Violation.PlateMismatch) != 0) ui.Documents.TogglePen("r.plate");
            if ((v & Violation.BannedReason) != 0) ui.Documents.TogglePen("r.purpose");
        }

        private IEnumerator Search(VehiclePathMover vehicle, int car)
        {
            foreach (var stash in vehicle.GetComponentsInChildren<ContrabandStash>())
            {
                if (shift.PackagesIn(stash.stashId) == 0) continue;
                string part = stash.stashId == "Hood" ? "hood" : stash.stashId == "Trunk" ? "trunk" : stash.stashId == "Cabin" ? "backseat" : "cargo";
                var preset = stash.stashId == "Hood" ? InspectionCameraPreset.Hood
                    : stash.stashId == "Trunk" ? InspectionCameraPreset.Trunk
                    : stash.stashId == "Cabin" ? InspectionCameraPreset.Cabin : InspectionCameraPreset.CargoBay;
                director.EnterInspect(preset);
                // A player searching switches the torch on.
                InspectionTorch.Instance?.Set(TorchMode.Torch);
                yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.3f);
                yield return Shot($"{part}_closed");
                // Once per part, the same view with the torch off, so glare on wet paint can be told from the sun's.
                if (!_taken.Contains($"{part}_closed_notorch") && InspectionTorch.Instance != null)
                {
                    InspectionTorch.Instance.Set(TorchMode.Off);
                    yield return new WaitForSeconds(0.2f);
                    yield return Shot($"{part}_closed_notorch");
                    InspectionTorch.Instance.Set(TorchMode.Torch);
                }

                // Tap the lid, as a finger would, then look under the covers (the UV torch shows the marked one),
                // then tap the package.
                if (!stash.Lidless && !Tap(stash.transform, $"the {part} lid")) stash.ToggleOpen();
                yield return new WaitForSeconds(0.9f);
                yield return Shot($"{part}_open");
                // A drag in a close-up swings the beam (InspectionTorch.AimBy); shoot it once swung, then swing it back.
                if (!_taken.Contains("torch_aimed") && InspectionTorch.Instance != null)
                {
                    InspectionTorch.Instance.AimBy(new Vector2(0.3f, -0.15f));
                    yield return new WaitForSeconds(0.2f);
                    yield return Shot("torch_aimed");
                    InspectionTorch.Instance.AimBy(new Vector2(-0.3f, 0.15f));
                }
                Transform package = null;
                foreach (Transform child in vehicle.transform)
                    if (child.name.StartsWith("Contraband_") && child.name.EndsWith("_" + stash.stashId)) package = child;
                var covers = OfficerActions.CoversIn(vehicle, stash.stashId);
                if (covers != null)
                {
                    InspectionTorch.Instance?.Set(TorchMode.Uv);
                    yield return new WaitForSeconds(0.3f);
                    if (!_taken.Contains("uv_mark"))
                    {
                        yield return Shot("uv_mark");
                        // Chalk marks glow only inside the UV beam: swing it away and the mark must go dark.
                        InspectionTorch.Instance?.AimBy(new Vector2(0.45f, 0f));
                        yield return new WaitForSeconds(0.2f);
                        yield return Shot("uv_beam_away");
                        InspectionTorch.Instance?.AimBy(new Vector2(-0.45f, 0f));
                    }
                    InspectionTorch.Instance?.Set(TorchMode.Torch);
                    // Check the places one by one, as a player without a hunch would, until the package shows.
                    foreach (var cover in covers.Covers)
                    {
                        if (package != null && covers.Revealed(package.gameObject)) break;
                        if (!Tap(cover.Body, $"a cover in the {part}")) covers.Check(cover);
                        yield return new WaitForSeconds(MotionTokens.Normal + 0.35f);
                    }
                    yield return Shot($"{part}_uncovered");
                    InspectionTorch.Instance?.Set(TorchMode.Off);
                }
                int before = shift.PackagesIn(stash.stashId);
                if (package == null || !Tap(package, $"the package in the {part}")) shift.SeizeIn(stash.stashId);
                Log($"car {car + 1}: seized {before - shift.PackagesIn(stash.stashId)} from {stash.stashId}");
                yield return new WaitForSeconds(0.6f);
                yield return Shot($"{part}_seized");
                if (!stash.Lidless) Tap(stash.transform, $"the {part} lid");
                yield return new WaitForSeconds(0.5f);
            }
        }

        /// <summary>
        /// Opens each bay of a car with nothing hidden and shoots it once per model, so the search covers are seen
        /// laid out in every vehicle, not just the smuggler's.
        /// </summary>
        private IEnumerator LookInBays(VehiclePathMover vehicle)
        {
            string model = vehicle.name.Split(' ')[0].Replace("Veh_", "");
            foreach (var stash in vehicle.GetComponentsInChildren<ContrabandStash>())
            {
                if (stash.stashId != "Hood" && stash.stashId != "Trunk" && stash.stashId != "Cabin") continue;
                string key = $"bay_{model}_{stash.stashId}".ToLowerInvariant();
                if (_taken.Contains(key) || OfficerActions.CoversIn(vehicle, stash.stashId) == null) continue;
                director.EnterInspect(stash.stashId == "Hood" ? InspectionCameraPreset.Hood
                    : stash.stashId == "Trunk" ? InspectionCameraPreset.Trunk : InspectionCameraPreset.Cabin);
                InspectionTorch.Instance?.Set(TorchMode.Torch);
                yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.3f);
                if (!stash.Lidless && !stash.IsOpen) stash.ToggleOpen();
                yield return new WaitForSeconds(0.9f);
                yield return Shot(key);
                if (!stash.Lidless) stash.ToggleOpen();
                InspectionTorch.Instance?.Set(TorchMode.Off);
                yield return new WaitForSeconds(0.5f);
            }
            yield return Leave();
        }

        /// <summary>Taps the middle of <paramref name="target"/> on screen through the officer's tap handling.</summary>
        private bool Tap(Transform target, string what)
        {
            var at = actions.ScreenPointOf(target);
            bool hit = at.HasValue && actions.TapAt(at.Value);
            if (!hit) Log($"tap on {what} missed; used the fallback");
            return hit;
        }

        private IEnumerator PitRound(Traveller t)
        {
            ui.OpenPapers(DocumentsView.Page.Registration, CarSpot.Stop);
            yield return new WaitForSeconds(0.4f);
            ui.Documents.SlamPit();
            yield return new WaitForSeconds(MotionTokens.StampDrop + MotionTokens.Fast + 0.05f);
            if (!_taken.Contains("stamp_pit")) yield return Shot("stamp_pit");
            yield return Until(() => shift.TravellerAt(CarSpot.Pit) != null, "the car in the pit bay");
            yield return Leave();
            // Round the car over the pit (and so the pit itself), as a player would walk.
            yield return Walk(pitSpot.position, queue.PitVehicle.transform.position + Vector3.up * 0.6f, "the pit bay",
                OfficerActions.BodyBounds(queue.PitVehicle));
            yield return Shot("pit_side");
            director.EnterInspect(InspectionCameraPreset.Pit);
            // Too dark under the car without the torch.
            InspectionTorch.Instance?.Set(TorchMode.Torch);
            yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.5f);
            yield return Shot("pit_under");
            InspectionTorch.Instance?.Set(TorchMode.Off);
            ui.OpenPapers(DocumentsView.Page.Registration, CarSpot.Pit);
            yield return new WaitForSeconds(0.4f);
            // Test switch -pitverdict approve|deny|arrest drives a chosen way out of the pit (exit, turn back, impound).
            var verdict = LaunchArgs.TryGet("-pitverdict", out var forced) && Enum.TryParse(forced, true, out InspectionDecision chosen)
                ? chosen : t.Expected;
            // The decree hides the Arrest button before day 2; a player cannot arrest then, so neither may the test.
            if (verdict == InspectionDecision.Arrest && !shift.Decree.arrestsAllowed)
            {
                Log($"pit verdict arrest not allowed on day {shift.Day} (arrests start on day 2); using {t.Expected}");
                verdict = t.Expected;
            }
            if (verdict != t.Expected) Log($"pit verdict forced to {verdict} (expected {t.Expected})");
            ui.Documents.Slam(verdict);
            yield return new WaitForSeconds(MotionTokens.StampDrop + MotionTokens.StampHold + 0.4f);
            yield return Shot("pit_verdict");
            // Climb out as the player would and check the view comes back level, not left staring at the sky.
            yield return Leave();
            yield return Shot("pit_exit");
            var eye = Camera.main != null ? Camera.main.transform.forward : Vector3.forward;
            if (eye.y > 0.35f) Log($"FAILED: view pitched up after leaving the pit (forward y {eye.y:F2})");
            yield return new WaitForSeconds(Beat);
        }

        /// <summary>Steps back out of any close-up and waits for the camera to settle on the officer's eyes.</summary>
        private IEnumerator Leave()
        {
            if (director.Mode != CameraMode.Inspect) yield break;
            director.ExitInspect();
            yield return new WaitForSeconds(MotionTokens.CameraBlend + 0.1f);
        }

        /// <summary>Walks the officer to <paramref name="to"/>; if blocked for too long, places them there instead.</summary>
        private IEnumerator Walk(Vector3 to, Vector3 lookAt, string where, Bounds? avoid = null)
        {
            officer.WalkTo(to, lookAt, avoid);
            float waited = 0f;
            while (officer.Walking && waited < WalkTimeout)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (officer.Walking)
            {
                Log($"walk to {where} blocked after {WalkTimeout:F0}s; placed there");
                officer.Teleport(to, lookAt);
            }
            yield return Settle();
        }

        /// <summary>Waits for the eased turn at the end of a walk to finish (at most a second and a half).</summary>
        private IEnumerator Settle()
        {
            float waited = 0f;
            while (officer.Turning && waited < 1.5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>
        /// Presses Go to driver and waits for the walk round the car. A walk that stops short (stuck on something)
        /// is logged with where it stopped, then the officer is placed at the window.
        /// </summary>
        private IEnumerator GoToDriver(VehiclePathMover vehicle)
        {
            yield return Until(() => actions.CanGoToDriver, "Go to driver to be offered");
            var from = officer.transform.position;
            actions.GoToDriver();
            float waited = 0f;
            while (officer.Walking && waited < WalkTimeout)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            var window = vehicle.transform.Find("CamAnchor_Window");
            var stand = window.position - window.forward * 0.6f;
            var off = stand - officer.transform.position;
            off.y = 0f;
            yield return Settle();
            if (officer.Walking || off.magnitude > 0.5f)
            {
                Log($"go to driver stopped {off.magnitude:F1} m short at {officer.transform.position:F1} (from {from:F1}, {waited:F1}s); placed there");
                officer.Teleport(stand, window.position + window.forward * 1.4f);
            }
            yield return new WaitForSeconds(0.6f);
        }

        private static InspectionDecision Wrong(InspectionDecision right) =>
            right == InspectionDecision.Approve ? InspectionDecision.Deny : InspectionDecision.Approve;

        private IEnumerator Until(Func<bool> condition, string what)
        {
            float waited = 0f;
            while (!condition())
            {
                waited += Time.deltaTime;
                if (waited > CarTimeout)
                {
                    Log($"FAILED: waited {CarTimeout:F0}s for {what}");
                    StopAllCoroutines();
                    yield break;
                }
                yield return null;
            }
        }

        private IEnumerator Shot(string step)
        {
            yield return new WaitForEndOfFrame();
            string file = $"auto_d{shift.Day}_{++_shot:00}_{step}.png";
            // The finished frame, interface included, read back at the end of the frame.
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            frame.Apply(false);
            File.WriteAllBytes(Path.Combine(Application.persistentDataPath, file), frame.EncodeToPNG());
            Destroy(frame);
            _taken.Add(step);
            Log($"shot {file}");
        }

        private static void Log(string message) => Debug.Log($"[AutoPlay] {message}");
    }
}
