using System;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Player
{
    public enum CameraMode
    {
        /// <summary>The officer walks the post (<see cref="OfficerMotor"/> drives the camera).</summary>
        Walk,

        /// <summary>A fixed close-up (<see cref="InspectionCameraRig"/> anchors): desk, window, bonnet, boot, cargo or pit.</summary>
        Inspect,

        /// <summary>The automatic device-review tour owns the camera (launched with <c>-showcase</c> or <c>-view</c>).</summary>
        Showcase
    }

    /// <summary>
    /// Decides who drives the main camera: the officer on foot or the inspection rig's steady close-up anchors.
    /// </summary>
    public class CameraModeDirector : MonoBehaviour
    {
        [SerializeField] private OfficerMotor officer;
        [SerializeField] private InspectionCameraRig rig;

        /// <summary>Height of a car's body above the ground, where the view settles after climbing out of the pit.</summary>
        private const float CarBodyHeight = 0.8f;

        public CameraMode Mode { get; private set; } = CameraMode.Walk;
        public InspectionCameraPreset InspectPreset { get; private set; }

        public event Action<CameraMode> ModeChanged;

        private void Awake()
        {
            // Walk mode from the first frame; the rig only runs for close-ups.
            rig.enabled = false;
            officer.enabled = true;
        }

        /// <summary>Hands the camera to the inspection rig at <paramref name="preset"/>.</summary>
        public void EnterInspect(InspectionCameraPreset preset)
        {
            if (Mode == CameraMode.Showcase) return;
            InspectPreset = preset;
            rig.SetPreset(preset);
            if (Mode == CameraMode.Inspect)
            {
                ModeChanged?.Invoke(Mode);
                return;
            }
            officer.enabled = false;
            rig.enabled = true;
            SetMode(CameraMode.Inspect);
        }

        /// <summary>Leaves the close-up; the camera glides back to the officer's eyes.</summary>
        public void ExitInspect()
        {
            if (Mode != CameraMode.Inspect) return;
            rig.enabled = false;
            if (InspectPreset == InspectionCameraPreset.Pit)
            {
                // The pit view looks straight up at the underside: carried on, it leaves the officer facing the sky
                // with an arbitrary heading. Climb out facing the car that stands over the pit instead.
                var p = rig.transform.position;
                officer.Face(new Vector3(p.x, CarBodyHeight, p.z));
            }
            else
            {
                // Step back facing the way the close-up looked, so the view carries on instead of snapping round.
                officer.FaceAlong(rig.transform.rotation);
            }
            officer.enabled = true;
            SetMode(CameraMode.Walk);
        }

        /// <summary>Gives the camera to the automatic review tour for the rest of the session.</summary>
        public void HandOverToShowcase()
        {
            officer.enabled = false;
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
