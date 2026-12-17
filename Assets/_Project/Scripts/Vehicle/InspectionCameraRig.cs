using UnityEngine;

namespace BorderCheck.Vehicle
{
    public enum InspectionCameraPreset
    {
        PostOverview,
        DriverWindow,
        Hood,
        Trunk,
        CargoBay
    }

    /// <summary>
    /// Smoothly blends the main inspection camera between fixed viewpoint anchors with subtle handheld breathing.
    /// </summary>
    public class InspectionCameraRig : MonoBehaviour
    {
        [Header("Camera Anchors")]
        [SerializeField] private Transform overviewAnchor;
        [SerializeField] private Transform driverWindowAnchor;
        [SerializeField] private Transform hoodAnchor;
        [SerializeField] private Transform trunkAnchor;
        [SerializeField] private Transform cargoBayAnchor;

        [Header("Blend & Handheld Feel")]
        [SerializeField] private float positionSmoothTime = 0.25f;
        [SerializeField] private float rotationLerpSpeed = 8f;
        [SerializeField] private float breathingAmplitude = 0.008f;
        [SerializeField] private float breathingFrequency = 1.4f;

        private const string WindowAnchorName = "CamAnchor_Window";
        private const string HoodAnchorName = "CamAnchor_Hood";
        private const string TrunkAnchorName = "CamAnchor_Trunk";
        private const string CargoAnchorName = "CamAnchor_Cargo";

        private Transform _currentTarget;
        private Vector3 _velocity;
        private bool _presetChosen;

        private VehicleQueueController _queue;
        private VehiclePathMover _anchorVehicle;
        private Transform _vehicleWindow;
        private Transform _vehicleHood;
        private Transform _vehicleTrunk;
        private Transform _vehicleCargo;

        public InspectionCameraPreset ActivePreset { get; private set; } = InspectionCameraPreset.PostOverview;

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
                _ => overviewAnchor
            };
        }

        private void LateUpdate()
        {
            // Vehicle-owned anchors win over the fixed scene anchors, so each model is framed from its own bounds.
            Transform target = ResolveVehicleAnchor(ActivePreset);
            if (target == null) target = _currentTarget;
            if (target == null) return;

            Vector3 bob = new Vector3(
                Mathf.Sin(Time.time * breathingFrequency * 0.7f) * breathingAmplitude * 0.5f,
                Mathf.Sin(Time.time * breathingFrequency) * breathingAmplitude,
                0f
            );

            transform.position = Vector3.SmoothDamp(
                transform.position,
                target.position + bob,
                ref _velocity,
                positionSmoothTime
            );

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                target.rotation,
                rotationLerpSpeed * Time.deltaTime
            );
        }

        /// <summary>The anchor child of the vehicle at the booth for this preset, or null to use the scene anchor.</summary>
        private Transform ResolveVehicleAnchor(InspectionCameraPreset preset)
        {
            if (preset == InspectionCameraPreset.PostOverview) return null;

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
            }

            return preset switch
            {
                InspectionCameraPreset.DriverWindow => _vehicleWindow,
                InspectionCameraPreset.Hood => _vehicleHood,
                InspectionCameraPreset.Trunk => _vehicleTrunk,
                InspectionCameraPreset.CargoBay => _vehicleCargo != null ? _vehicleCargo : _vehicleTrunk,
                _ => null
            };
        }

        private static Transform FindAnchor(Transform vehicle, string anchorName)
        {
            return vehicle.Find(anchorName);
        }
    }
}
