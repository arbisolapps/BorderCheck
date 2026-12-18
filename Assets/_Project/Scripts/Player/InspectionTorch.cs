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

        /// <summary>
        /// True when the UV beam reaches <paramref name="point"/>: UV on, the point inside the cone and within range.
        /// Chalk marks glow only where the player points the lamp.
        /// </summary>
        public static bool UvLights(Vector3 point)
        {
            if (!UvOn) return false;
            var t = Instance.transform;
            var to = point - t.position;
            float d = to.magnitude;
            if (d > Instance._light.range) return false;
            return d < 0.05f || Vector3.Angle(t.forward, to) <= Instance._light.spotAngle * 0.5f;
        }

        private static readonly Color UvColour = new Color(0.46f, 0.2f, 1f);
        // On foot the beam has to reach the car from the booth.
        private const float WalkRange = 16f, WalkSpot = 44f, WalkIntensityScale = 2.2f;
        private const float UvIntensityScale = 0.7f;

        [Tooltip("How far a close-up drag can swing the beam from the view: yaw, pitch (degrees).")]
        [SerializeField] private Vector2 aimLimit = new Vector2(32f, 24f);
        [Tooltip("Degrees the beam swings for a drag the height of the screen.")]
        [SerializeField] private float aimPerScreenHeight = 70f;

        private Light _light;
        private Vector2 _aim;
        private Quaternion _restRotation;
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
            _restRotation = transform.localRotation;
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

        private void Refresh(CameraMode _)
        {
            // A new view starts with the beam straight ahead.
            _aim = Vector2.zero;
            transform.localRotation = _restRotation;
            Apply();
        }

        /// <summary>
        /// Swings the beam by a drag of <paramref name="screenDelta"/> (in screen heights) in a close-up, within the aim
        /// limits. On foot the beam follows the view, which the drag already turns.
        /// </summary>
        public void AimBy(Vector2 screenDelta)
        {
            if (director == null || director.Mode != CameraMode.Inspect) return;
            _aim.x = Mathf.Clamp(_aim.x + screenDelta.x * aimPerScreenHeight, -aimLimit.x, aimLimit.x);
            _aim.y = Mathf.Clamp(_aim.y + screenDelta.y * aimPerScreenHeight, -aimLimit.y, aimLimit.y);
            transform.localRotation = _restRotation * Quaternion.Euler(-_aim.y, _aim.x, 0f);
        }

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
