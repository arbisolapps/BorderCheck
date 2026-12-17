using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>
    /// The officer's hand torch: a spot light on the camera that comes on by itself for the close-ups where there is
    /// something to look into (driver's window, bonnet, boot, cargo, under the car) and goes off on stepping back.
    /// The player can switch it off for a close-up; it comes back on at the next one.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class InspectionTorch : MonoBehaviour
    {
        [SerializeField] private CameraModeDirector director;
        [Tooltip("Brightness under the car, where the underside is a metre or more from the lens and has no other light.")]
        [SerializeField] private float pitIntensity = 9f;

        private Light _light;
        private float _baseIntensity;
        private bool _wanted = true;

        /// <summary>Whether the current close-up is one the torch is used in.</summary>
        public bool Available => director != null && director.Mode == CameraMode.Inspect && UsedIn(director.InspectPreset);

        public bool On => _light != null && _light.enabled;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _light.enabled = false;
        }

        private void OnEnable()
        {
            if (director != null) director.ModeChanged += Refresh;
        }

        private void OnDisable()
        {
            if (director != null) director.ModeChanged -= Refresh;
        }

        public void Toggle()
        {
            _wanted = !_wanted;
            Apply();
        }

        private void Refresh(CameraMode mode)
        {
            if (mode != CameraMode.Inspect) _wanted = true;
            Apply();
        }

        private void Apply()
        {
            _light.enabled = _wanted && Available;
            if (director != null)
                _light.intensity = director.InspectPreset == InspectionCameraPreset.Pit ? pitIntensity : _baseIntensity;
        }

        private static bool UsedIn(InspectionCameraPreset preset) =>
            preset == InspectionCameraPreset.DriverWindow || preset == InspectionCameraPreset.Hood ||
            preset == InspectionCameraPreset.Trunk || preset == InspectionCameraPreset.CargoBay ||
            preset == InspectionCameraPreset.Pit;
    }
}
