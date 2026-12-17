using System;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>The officer's hand torch settings, switched from the HUD.</summary>
    public enum TorchMode
    {
        Off,
        Torch,
        Uv
    }

    /// <summary>
    /// The officer's hand torch: a spot light on the camera that the player switches Off, Torch or UV from the HUD.
    /// It works on foot (a long beam to see by after dark) and in every close-up (a short, bright one; brighter under
    /// the car). UV is a dim violet lamp: it shows smugglers' chalk marks on the covers they hid things under, which
    /// listen to <see cref="ModeChanged"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    [RequireComponent(typeof(Light))]
    public partial class InspectionTorch : MonoBehaviour
    {
        [SerializeField] private CameraModeDirector director;
        [Tooltip("Brightness under the car, where the underside is a metre or more from the lens and has no other light.")]
        [SerializeField] private float pitIntensity = 9f;

        /// <summary>The torch in the scene (there is one, on the main camera).</summary>
        public static InspectionTorch Instance { get; private set; }

        /// <summary>Raised whenever the torch is switched.</summary>
        public static event Action<TorchMode> ModeChanged;

        /// <summary>True while the torch shines UV.</summary>
        public static bool UvOn => Instance != null && Instance.Mode == TorchMode.Uv;

        public TorchMode Mode { get; private set; } = TorchMode.Off;

        private static readonly Color UvColour = new Color(0.46f, 0.2f, 1f);
        // On foot the beam has to reach the car from the booth.
        private const float WalkRange = 16f, WalkSpot = 44f, WalkIntensityScale = 2.2f;
        private const float UvIntensityScale = 0.7f;

        private Light _light;
        private float _baseIntensity, _baseRange, _baseSpot;
        private Color _baseColour;

        private void Awake()
        {
            Instance = this;
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _baseRange = _light.range;
            _baseSpot = _light.spotAngle;
            _baseColour = _light.color;
            _light.enabled = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            if (director != null) director.ModeChanged += Refresh;
        }

        private void OnDisable()
        {
            if (director != null) director.ModeChanged -= Refresh;
        }

        /// <summary>Off → Torch → UV → Off.</summary>
        public void Cycle() => Set((TorchMode)(((int)Mode + 1) % 3));

        public void Set(TorchMode mode)
        {
            if (mode == Mode) return;
            Mode = mode;
            Apply();
            ModeChanged?.Invoke(mode);
        }

        private void Refresh(CameraMode _) => Apply();

        private void Apply()
        {
            _light.enabled = Mode != TorchMode.Off;
            if (!_light.enabled) return;
            bool closeUp = director != null && director.Mode == CameraMode.Inspect;
            bool pit = closeUp && director.InspectPreset == InspectionCameraPreset.Pit;
            float intensity = pit ? pitIntensity : closeUp ? _baseIntensity : _baseIntensity * WalkIntensityScale;
            _light.range = closeUp ? _baseRange : WalkRange;
            _light.spotAngle = closeUp ? _baseSpot : WalkSpot;
            _light.innerSpotAngle = _light.spotAngle * 0.5f;
            _light.color = Mode == TorchMode.Uv ? UvColour : _baseColour;
            _light.intensity = Mode == TorchMode.Uv ? intensity * UvIntensityScale : intensity;
        }
    }
}
