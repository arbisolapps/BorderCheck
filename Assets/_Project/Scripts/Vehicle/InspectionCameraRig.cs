using UnityEngine;

namespace BorderCheck.Vehicle
{
    public enum InspectionCameraPreset
    {
        BoothOverview,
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
        [SerializeField] private Transform boothAnchor;
        [SerializeField] private Transform driverWindowAnchor;
        [SerializeField] private Transform hoodAnchor;
        [SerializeField] private Transform trunkAnchor;
        [SerializeField] private Transform cargoBayAnchor;

        [Header("Blend & Handheld Feel")]
        [SerializeField] private float positionSmoothTime = 0.25f;
        [SerializeField] private float rotationLerpSpeed = 8f;
        [SerializeField] private float breathingAmplitude = 0.008f;
        [SerializeField] private float breathingFrequency = 1.4f;

        private Transform _currentTarget;
        private Vector3 _velocity;

        public InspectionCameraPreset ActivePreset { get; private set; } = InspectionCameraPreset.BoothOverview;

        private void Start()
        {
            SetPreset(InspectionCameraPreset.BoothOverview);
        }

        public void SetPreset(InspectionCameraPreset preset)
        {
            ActivePreset = preset;
            _currentTarget = preset switch
            {
                InspectionCameraPreset.BoothOverview => boothAnchor,
                InspectionCameraPreset.DriverWindow => driverWindowAnchor,
                InspectionCameraPreset.Hood => hoodAnchor,
                InspectionCameraPreset.Trunk => trunkAnchor,
                InspectionCameraPreset.CargoBay => cargoBayAnchor,
                _ => boothAnchor
            };
        }

        private void LateUpdate()
        {
            if (_currentTarget == null) return;

            Vector3 bob = new Vector3(
                Mathf.Sin(Time.time * breathingFrequency * 0.7f) * breathingAmplitude * 0.5f,
                Mathf.Sin(Time.time * breathingFrequency) * breathingAmplitude,
                0f
            );

            transform.position = Vector3.SmoothDamp(
                transform.position,
                _currentTarget.position + bob,
                ref _velocity,
                positionSmoothTime
            );

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                _currentTarget.rotation,
                rotationLerpSpeed * Time.deltaTime
            );
        }
    }
}
