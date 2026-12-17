using System;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Player
{
    public enum CameraMode
    {
        /// <summary>The officer walks the post (<see cref="TapToWalkController"/> drives the camera).</summary>
        Walk,

        /// <summary>A fixed close-up (<see cref="InspectionCameraRig"/> anchors) for papers, bonnet, boot or cargo.</summary>
        Inspect,

        /// <summary>The automatic device-review tour owns the camera (launched with <c>-showcase</c> or <c>-view</c>).</summary>
        Showcase
    }

    /// <summary>
    /// Decides who drives the main camera: the tap-to-walk controller or the inspection rig. Walk markers are
    /// shown only in walk mode, so close-up work is never cluttered by them.
    /// </summary>
    public class CameraModeDirector : MonoBehaviour
    {
        [SerializeField] private TapToWalkController walker;
        [SerializeField] private InspectionCameraRig rig;

        public CameraMode Mode { get; private set; } = CameraMode.Walk;
        public InspectionCameraPreset InspectPreset { get; private set; }

        public event Action<CameraMode> ModeChanged;

        private void Awake()
        {
            // Walk mode from the first frame; the rig only runs for close-ups.
            rig.enabled = false;
            walker.enabled = true;
        }

        /// <summary>Hands the camera to the inspection rig at <paramref name="preset"/>.</summary>
        public void EnterInspect(InspectionCameraPreset preset)
        {
            if (Mode == CameraMode.Showcase) return;
            InspectPreset = preset;
            rig.SetPreset(preset);
            if (Mode == CameraMode.Inspect) return;
            walker.enabled = false;
            rig.enabled = true;
            SetMode(CameraMode.Inspect);
        }

        /// <summary>Leaves the close-up; the officer glides back to the walk point.</summary>
        public void ExitInspect()
        {
            if (Mode != CameraMode.Inspect) return;
            rig.enabled = false;
            walker.enabled = true;
            SetMode(CameraMode.Walk);
        }

        /// <summary>Gives the camera to the automatic review tour for the rest of the session.</summary>
        public void HandOverToShowcase()
        {
            walker.enabled = false;
            rig.enabled = true;
            SetMode(CameraMode.Showcase);
        }

        private void SetMode(CameraMode mode)
        {
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }
    }
}
