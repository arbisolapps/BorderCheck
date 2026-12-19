using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.Core
{
    /// <summary>
    /// Keeps the phone from heating up over a long shift. Every few seconds it reads Android's thermal status and
    /// thermal headroom (PowerManager, API 29/30) and steps the rendering cost down before the phone gets hot:
    /// level 1 halves the frame rate and turns ambient occlusion off, level 2 also lowers the render scale and shadow
    /// distance. It steps back up only
    /// after the phone has stayed cooler for a while, so it does not flicker between levels. Independently of heat,
    /// the frame rate also halves while a full-screen panel (papers, briefing, summary) covers the scene, where
    /// nothing moves. Added at runtime by <see cref="DeviceQuality"/>, which owns the tier's base settings.
    /// The thermal readings need the Android JNI module and the BORDERCHECK_ANDROID_JNI define (as for
    /// <see cref="Haptics"/>); without them only the panel frame-rate drop applies.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class ThermalGovernor : MonoBehaviour
    {
        /// <summary>Set by the UI while a full-screen panel covers the 3D view.</summary>
        public static bool PanelCovering { get; set; }

        /// <summary>The current level: 0 cool, 1 warm, 2 hot.</summary>
        public static int Level { get; private set; }

        private const float PollSeconds = 5f;
        /// <summary>How long the phone must stay at a cooler reading before the level steps back up.</summary>
        private const float CoolDownSeconds = 45f;
        /// <summary>Headroom forecast window (seconds) passed to getThermalHeadroom.</summary>
        private const int ForecastSeconds = 10;
        // Headroom 1.0 is where Android starts severe throttling; step down well before it.
        private const float WarmHeadroom = 0.65f, HotHeadroom = 0.85f;
        /// <summary>A level is left only once headroom is this far below where it was entered, so it does not flicker.</summary>
        private const float HeadroomBand = 0.1f;
        private const int CalmFrameRate = 30;
        private const float HotScaleDrop = 0.12f, HotShadowFactor = 0.6f, MinRenderScale = 0.6f;

        private int _baseFrameRate;
        private float _baseScale, _baseShadow;
        private UniversalRenderPipelineAsset _urp;
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
        private AndroidJavaObject _power;
#endif
        private float _nextPoll, _coolerSince = -1f;
        private int _appliedFps = -1;

        /// <summary>Called by <see cref="DeviceQuality"/> once the tier's settings are in place.</summary>
        public void Init(int baseFrameRate)
        {
            _baseFrameRate = baseFrameRate;
            _urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_urp != null)
            {
                _baseScale = _urp.renderScale;
                _baseShadow = _urp.shadowDistance;
            }
            Level = 0;
            PanelCovering = false;
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
            {
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    _power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[BorderCheck] Thermal readings unavailable: {e.Message}");
                }
            }
#else
            Debug.Log("[BorderCheck] Thermal governor: no thermal readings in this build (Android JNI module off); panel frame-rate drop only");
#endif
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
            _power?.Dispose();
#endif
            PanelCovering = false;
        }

        /// <summary>Test switch <c>-uncapped</c>: the governor never steps down, so frame rates show the real cost.</summary>
        /// <remarks>
        /// Read on first use, not in a static initialiser: in the editor LaunchArgs reads SessionState, which Unity
        /// refuses while a MonoBehaviour is being constructed, and the failed type initialiser then broke every use of
        /// the governor (PanelCovering included) for the whole play session.
        /// </remarks>
        private static bool Uncapped => _uncapped ??= LaunchArgs.Has("-uncapped");
        private static bool? _uncapped;

        private void Update()
        {
            if (Uncapped)
            {
                if (_appliedFps != _baseFrameRate) Application.targetFrameRate = _appliedFps = _baseFrameRate;
                if (Time.unscaledTime >= _nextPoll)
                {
                    // Still read and log the heat, so a run can be lined up with it; nothing is changed.
                    _nextPoll = Time.unscaledTime + PollSeconds * 5f;
                    LogHeat();
                }
                return;
            }
            if (Time.unscaledTime >= _nextPoll)
            {
                _nextPoll = Time.unscaledTime + PollSeconds;
                Poll();
            }
            int fps = Level >= 1 || PanelCovering ? Mathf.Min(CalmFrameRate, _baseFrameRate) : _baseFrameRate;
            if (fps != _appliedFps)
            {
                _appliedFps = fps;
                Application.targetFrameRate = fps;
            }
        }

        private void LogHeat()
        {
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
            if (_power == null) return;
            try
            {
                int status = _power.Call<int>("getCurrentThermalStatus");
                float headroom = AndroidSdk >= 30 ? _power.Call<float>("getThermalHeadroom", ForecastSeconds) : float.NaN;
                Debug.Log($"[BorderCheck] Thermal (uncapped run): status {status}, headroom {headroom:F2}");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[BorderCheck] Thermal reading failed: {e.Message}");
            }
#endif
        }

        private static int LevelFor(int status, float headroom, float band)
        {
            if (status >= 2 || headroom >= HotHeadroom - band) return 2;
            if (status >= 1 || headroom >= WarmHeadroom - band) return 1;
            return 0;
        }

        private void Poll()
        {
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
            if (_power == null) return;
            int status;
            float headroom;
            try
            {
                status = _power.Call<int>("getCurrentThermalStatus");
                // NaN when the device cannot forecast (or on API 29).
                headroom = AndroidSdk >= 30 ? _power.Call<float>("getThermalHeadroom", ForecastSeconds) : float.NaN;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[BorderCheck] Thermal reading failed, governor off: {e.Message}");
                _power.Dispose();
                _power = null;
                return;
            }

            // Status: 0 none, 1 light, 2 moderate, 3 severe and up.
            int target = LevelFor(status, headroom, 0f);
            // Stepping back up needs the reading to clear the band below the threshold, not just dip under it.
            if (target < Level) target = Mathf.Min(Level, LevelFor(status, headroom, HeadroomBand));

            if (target > Level)
            {
                _coolerSince = -1f;
                Apply(target, status, headroom);
            }
            else if (target < Level)
            {
                if (_coolerSince < 0f) _coolerSince = Time.unscaledTime;
                else if (Time.unscaledTime - _coolerSince >= CoolDownSeconds)
                {
                    _coolerSince = -1f;
                    Apply(Level - 1, status, headroom);
                }
            }
            else _coolerSince = -1f;
#endif
        }

        private void Apply(int level, int status, float headroom)
        {
            Level = level;
            // Ambient occlusion only at level 0 (D6): the first thing to go when the phone warms up.
            AmbientOcclusionSwitch.Refresh();
            if (_urp != null)
            {
                bool hot = level >= 2;
                _urp.renderScale = hot ? Mathf.Max(MinRenderScale, _baseScale - HotScaleDrop) : _baseScale;
                _urp.shadowDistance = hot ? _baseShadow * HotShadowFactor : _baseShadow;
            }
            Debug.Log($"[BorderCheck] Thermal level {level} (status {status}, headroom {headroom:F2}): " +
                      $"{(level >= 1 ? CalmFrameRate : _baseFrameRate)} fps, render scale {(_urp != null ? _urp.renderScale : 0f):F2}");
        }

#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
        private static int _sdk = -1;

        private static int AndroidSdk
        {
            get
            {
                if (_sdk >= 0) return _sdk;
                try
                {
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    _sdk = version.GetStatic<int>("SDK_INT");
                }
                catch (System.Exception)
                {
                    _sdk = 0;
                }
                return _sdk;
            }
        }
#endif
    }
}
