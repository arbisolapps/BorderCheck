using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    public enum InspectionCameraPreset
    {
        PostOverview,
        DriverWindow,
        Hood,
        Trunk,
        CargoBay,

        /// <summary>Seated at the booth desk, looking out over the stop (the post overview spot).</summary>
        Desk,

        /// <summary>Down in the inspection pit, looking up at the car's underside.</summary>
        Pit,

        /// <summary>Leaning in at the rear door, looking over the back seat (cars with a rear seat only).</summary>
        Cabin
    }

    /// <summary>
    /// Moves the main camera between fixed viewpoint anchors: each move is a fixed-length cubic ease in-out
    /// (<see cref="MotionTokens.CameraBlend"/>) from the exact pose the camera had when the move began, restarted
    /// whenever the target changes. Subtle handheld breathing fades in only once the camera has arrived.
    /// </summary>
    public class InspectionCameraRig : MonoBehaviour
    {
        [Header("Camera Anchors")]
        [SerializeField] private Transform overviewAnchor;
        [SerializeField] private Transform driverWindowAnchor;
        [SerializeField] private Transform hoodAnchor;
        [SerializeField] private Transform trunkAnchor;
        [SerializeField] private Transform cargoBayAnchor;
        [SerializeField] private Transform pitAnchor;

        [Header("Handheld Feel")]
        [SerializeField] private float breathingAmplitude = 0.008f;
        [SerializeField] private float breathingFrequency = 1.4f;

        private const string WindowAnchorName = "CamAnchor_Window";
        private const string HoodAnchorName = "CamAnchor_Hood";
        private const string TrunkAnchorName = "CamAnchor_Trunk";
        private const string CargoAnchorName = "CamAnchor_Cargo";
        private const string CabinAnchorName = "CamAnchor_Cabin";

        private Transform _currentTarget;
        private bool _presetChosen;

        // The move in progress: from this exact pose to _blendTarget, _blend running 0..1.
        private Transform _blendTarget;
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private float _blend = 1f;
        private float _settled;

        private VehicleQueueController _queue;
        private VehiclePathMover _anchorVehicle;
        private Transform _vehicleWindow;
        private Transform _vehicleHood;
        private Transform _vehicleTrunk;
        private Transform _vehicleCargo;
        private Transform _vehicleCabin;

        public InspectionCameraPreset ActivePreset { get; private set; } = InspectionCameraPreset.PostOverview;

        /// <summary>True once the current move has finished.</summary>
        public bool Arrived => _blend >= 1f;

        private void OnEnable() => BeginMove(null);

        private void Start()
        {
            // The rig can start disabled and be enabled for a close-up; keep a preset chosen before that.
            if (!_presetChosen) SetPreset(InspectionCameraPreset.PostOverview);
        }

        public void SetPreset(InspectionCameraPreset preset)
        {
            _presetChosen = true;
            ActivePreset = preset;
            _currentTarget = preset switch
            {
                InspectionCameraPreset.PostOverview => overviewAnchor,
                InspectionCameraPreset.DriverWindow => driverWindowAnchor,
                InspectionCameraPreset.Hood => hoodAnchor,
                InspectionCameraPreset.Trunk => trunkAnchor,
                InspectionCameraPreset.CargoBay => cargoBayAnchor,
                InspectionCameraPreset.Desk => overviewAnchor,
                InspectionCameraPreset.Pit => pitAnchor != null ? pitAnchor : overviewAnchor,
                InspectionCameraPreset.Cabin => driverWindowAnchor,
                _ => overviewAnchor
            };
            BeginMove(null);
        }

        /// <summary>Starts a fresh move from wherever the camera is right now.</summary>
        private void BeginMove(Transform target)
        {
            _blendTarget = target;
            _fromPos = transform.position;
            _fromRot = transform.rotation;
            _blend = 0f;
            _settled = 0f;
        }

        private void LateUpdate()
        {
            // Vehicle-owned anchors win over the fixed scene anchors, so each model is framed from its own bounds.
            Transform target = ResolveVehicleAnchor(ActivePreset);
            if (target == null) target = _currentTarget;
            if (target == null) return;

            // A different target (new preset, or another car took the stop mid-close-up) restarts the move from here.
            if (target != _blendTarget)
            {
                if (_blendTarget == null && _blend == 0f) _blendTarget = target;
                else BeginMove(target);
            }

            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + Time.deltaTime / MotionTokens.CameraBlend);
                float e = MotionTokens.EaseInOutCubic(_blend);
                transform.SetPositionAndRotation(Vector3.Lerp(_fromPos, target.position, e), Quaternion.Slerp(_fromRot, target.rotation, e));
                return;
            }

            // Arrived: breathing grows in over a slow beat so it never jolts the settled frame.
            _settled = Mathf.Min(1f, _settled + Time.deltaTime / MotionTokens.Slow);
            float weight = _settled * _settled * (3f - 2f * _settled);
            Vector3 bob = target.rotation * new Vector3(
                Mathf.Sin(Time.time * breathingFrequency * 0.7f) * breathingAmplitude * 0.5f,
                Mathf.Sin(Time.time * breathingFrequency) * breathingAmplitude,
                0f) * weight;
            transform.SetPositionAndRotation(target.position + bob, target.rotation);
        }

        /// <summary>The anchor child of the vehicle at the booth for this preset, or null to use the scene anchor.</summary>
        private Transform ResolveVehicleAnchor(InspectionCameraPreset preset)
        {
            if (preset == InspectionCameraPreset.PostOverview || preset == InspectionCameraPreset.Desk || preset == InspectionCameraPreset.Pit) return null;

            if (_queue == null) _queue = FindAnyObjectByType<VehicleQueueController>();
            VehiclePathMover vehicle = _queue != null ? _queue.CurrentVehicle : null;
            if (vehicle == null) return null;

            if (vehicle != _anchorVehicle)
            {
                _anchorVehicle = vehicle;
                _vehicleWindow = FindAnchor(vehicle.transform, WindowAnchorName);
                _vehicleHood = FindAnchor(vehicle.transform, HoodAnchorName);
                _vehicleTrunk = FindAnchor(vehicle.transform, TrunkAnchorName);
                _vehicleCargo = FindAnchor(vehicle.transform, CargoAnchorName);
                _vehicleCabin = FindAnchor(vehicle.transform, CabinAnchorName);
            }

            return preset switch
            {
                InspectionCameraPreset.DriverWindow => _vehicleWindow,
                InspectionCameraPreset.Hood => _vehicleHood,
                InspectionCameraPreset.Trunk => _vehicleTrunk,
                InspectionCameraPreset.CargoBay => _vehicleCargo != null ? _vehicleCargo : _vehicleTrunk,
                InspectionCameraPreset.Cabin => _vehicleCabin,
                _ => null
            };
        }

        private static Transform FindAnchor(Transform vehicle, string anchorName)
        {
            return vehicle.Find(anchorName);
        }
    }
}
