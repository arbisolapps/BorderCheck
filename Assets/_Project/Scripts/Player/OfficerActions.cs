using System.Collections.Generic;
using System.Text;
using BorderCheck.Contraband;
using BorderCheck.UI;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>
    /// Works out what the officer can do where they stand and feeds it to the <see cref="ActionBarView"/>:
    /// lift the entry barrier at its lever; look in, wave to the pit or turn back at the driver's window;
    /// check the bonnet, boot or cargo at the car; let a car through at the exit lever. In a bonnet or boot close-up
    /// the officer can open and close the lid, and Back shuts it again. Rebuilds the bar only when what it would show changes.
    /// </summary>
    public class OfficerActions : MonoBehaviour
    {
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private TapToWalkController walker;
        [SerializeField] private CameraModeDirector director;
        [SerializeField] private ActionBarView view;

        /// <summary>Vans and lorries carry a load bed named CargoBox; saloons and estates only have a boot.</summary>
        private const string CargoBoxName = "CargoBox";

        private VehiclePathMover _cargoCheckedFor;
        private bool _hasCargoBox;
        private VehiclePathMover _stashesFor;
        private ContrabandStash[] _stashes;

        private readonly List<ActionBarView.Action> _actions = new List<ActionBarView.Action>();
        private readonly StringBuilder _signature = new StringBuilder();
        private string _shown;
        private float _nextRefresh;
        private CameraMode _lastMode;
        private bool _lastWalking;

        private void Update()
        {
            // Refresh ten times a second, or at once when the mode or walking state flips.
            bool flipped = director.Mode != _lastMode || walker.IsWalking != _lastWalking;
            if (!flipped && Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.1f;
            _lastMode = director.Mode;
            _lastWalking = walker.IsWalking;

            _actions.Clear();
            string title = null, hint = null;

            switch (director.Mode)
            {
                case CameraMode.Showcase:
                    if (_shown != "showcase") view.Hide();
                    _shown = "showcase";
                    return;
                case CameraMode.Inspect:
                    DescribeCloseUp(director.InspectPreset, out title);
                    break;
                default:
                    if (walker.IsWalking)
                        title = walker.Destination != null ? walker.Destination.Label : null;
                    else if (walker.Current != null)
                        Describe(walker.Current, out title, out hint);
                    break;
            }

            _signature.Clear().Append(title).Append('|').Append(hint);
            foreach (var a in _actions) _signature.Append('|').Append(a.Label);
            string signature = _signature.ToString();
            if (signature == _shown) return;
            _shown = signature;
            view.Show(title, hint, _actions);
        }

        private void Describe(WalkPoint point, out string title, out string hint)
        {
            title = point.Label;
            hint = null;
            var car = queue.CurrentVehicle;
            bool carAtStop = queue.VehicleAtBooth;

            switch (point.Kind)
            {
                case WalkPointKind.EntryLever:
                    if (queue.VehicleAtEntry && car == null)
                        _actions.Add(new ActionBarView.Action("Lift barrier", queue.LiftEntryBarrier));
                    else if (car != null) hint = carAtStop ? "A car is already at the stop" : "Car pulling in";
                    else hint = queue.QueueCount == 0 ? "No cars waiting" : "Next car pulling up";
                    break;

                case WalkPointKind.DriverWindow:
                    if (carAtStop)
                    {
                        _actions.Add(new ActionBarView.Action("Look in", () => director.EnterInspect(InspectionCameraPreset.DriverWindow)));
                        if (queue.PitVehicle == null) _actions.Add(new ActionBarView.Action("Wave to pit", queue.SendToPit));
                        _actions.Add(new ActionBarView.Action("Turn back", queue.TurnBack));
                    }
                    else hint = car != null ? "Car pulling in" : "No car at the stop";
                    break;

                case WalkPointKind.CarFront:
                    if (carAtStop) _actions.Add(new ActionBarView.Action("Check bonnet", () => director.EnterInspect(InspectionCameraPreset.Hood)));
                    else hint = "No car at the stop";
                    break;

                case WalkPointKind.CarRear:
                    if (carAtStop)
                    {
                        _actions.Add(HasCargoBox(car)
                            ? new ActionBarView.Action("Check cargo", () => director.EnterInspect(InspectionCameraPreset.CargoBay))
                            : new ActionBarView.Action("Check boot", () => director.EnterInspect(InspectionCameraPreset.Trunk)));
                    }
                    else hint = "No car at the stop";
                    break;

                case WalkPointKind.ExitLever:
                    if (carAtStop) _actions.Add(new ActionBarView.Action("Let car through", queue.LetIn));
                    if (queue.VehicleAtPit) _actions.Add(new ActionBarView.Action("Let pit car through", queue.LetInFromPit));
                    if (_actions.Count == 0) hint = "No car cleared to go";
                    break;

                case WalkPointKind.PitSide:
                    hint = queue.VehicleAtPit ? "Car over the pit" : queue.PitVehicle != null ? "Car pulling in" : "Pit bay empty";
                    break;
            }
        }

        private void DescribeCloseUp(InspectionCameraPreset preset, out string title)
        {
            title = InspectTitle(preset);
            var lid = FindStash(queue.CurrentVehicle, StashIdFor(preset));
            if (lid != null)
            {
                string part = LidName(preset);
                _actions.Add(new ActionBarView.Action(lid.IsOpen ? $"Close {part}" : $"Open {part}", () =>
                {
                    lid.ToggleOpen();
                    _nextRefresh = 0f;
                }));
            }
            _actions.Add(new ActionBarView.Action("Back", () =>
            {
                // The officer shuts what they opened before stepping back.
                if (lid != null && lid.IsOpen) lid.ToggleOpen();
                director.ExitInspect();
            }));
        }

        private ContrabandStash FindStash(VehiclePathMover car, string stashId)
        {
            if (car == null || stashId == null) return null;
            if (car != _stashesFor)
            {
                _stashesFor = car;
                _stashes = car.GetComponentsInChildren<ContrabandStash>(true);
            }
            foreach (var stash in _stashes)
                if (stash != null && stash.stashId == stashId) return stash;
            return null;
        }

        /// <summary>
        /// Only the bonnet and boot are hinged lids. The cargo box is an invisible search target with nothing to
        /// swing open, so the cargo close-up offers Back alone until cargo searching arrives.
        /// </summary>
        private static string StashIdFor(InspectionCameraPreset preset) => preset switch
        {
            InspectionCameraPreset.Hood => "Hood",
            InspectionCameraPreset.Trunk => "Trunk",
            _ => null
        };

        private static string LidName(InspectionCameraPreset preset) =>
            preset == InspectionCameraPreset.Hood ? "bonnet" : "boot";

        private bool HasCargoBox(VehiclePathMover car)
        {
            if (car == _cargoCheckedFor) return _hasCargoBox;
            _cargoCheckedFor = car;
            _hasCargoBox = false;
            if (car != null)
                foreach (var t in car.GetComponentsInChildren<Transform>(true))
                    if (t.name == CargoBoxName)
                    {
                        _hasCargoBox = true;
                        break;
                    }
            return _hasCargoBox;
        }

        private static string InspectTitle(InspectionCameraPreset preset) => preset switch
        {
            InspectionCameraPreset.DriverWindow => "Driver's window",
            InspectionCameraPreset.Hood => "Bonnet",
            InspectionCameraPreset.Trunk => "Boot",
            InspectionCameraPreset.CargoBay => "Cargo",
            _ => null
        };
    }
}
