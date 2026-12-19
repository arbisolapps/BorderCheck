using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.Core
{
    /// <summary>
    /// Picks a quality tier from the device's memory and CPU at startup and scales rendering cost to it, so the same
    /// scene runs on low-end phones. The tier can be forced for testing with the launch argument
    /// <c>-qualityTier low|medium|high</c> (on Android: <c>adb shell am start ... -e unity "-qualityTier low"</c>).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class DeviceQuality : MonoBehaviour
    {
        // Keep every tier below 1: switching URP to full render scale at runtime left the Pixel 7 drawing into a
        // portrait-width strip after the launch rotation (post-processing on). Values below 1 keep the scaled path.
        [Header("Render scale per tier (keep below 1)")]
        [SerializeField] private float lowRenderScale = 0.68f;
        [SerializeField] private float mediumRenderScale = 0.80f;
        [SerializeField] private float highRenderScale = 0.92f;

        [Header("Shadow distance per tier (0 = main light shadows off)")]
        [SerializeField] private float lowShadowDistance = 0f;
        [SerializeField] private float mediumShadowDistance = 24f;
        [SerializeField] private float highShadowDistance = 36f;

        [Header("Frame rate per tier")]
        [SerializeField] private int lowFrameRate = 30;
        [SerializeField] private int defaultFrameRate = 60;

        public static QualityTier Current { get; private set; } = QualityTier.High;

        private UniversalRenderPipelineAsset _urp;
        private float _savedRenderScale;
        private float _savedShadowDistance;
        private int _savedMsaa;
        private int _savedMipLimit;

        private void Awake()
        {
            Current = ForcedTier() ?? DetectTier();
            Apply(Current);
            Debug.Log($"[BorderCheck] Quality tier {Current} (RAM {SystemInfo.systemMemorySize} MB, {SystemInfo.processorCount} cores, {SystemInfo.graphicsDeviceName})");
        }

        private void Start()
        {
            // After every Awake, so AppBootstrap's default frame rate never overrides the tier's.
            Application.targetFrameRate = Current == QualityTier.Low ? lowFrameRate : defaultFrameRate;
            // From here the governor owns the frame rate and eases rendering down as the phone warms up.
            gameObject.AddComponent<ThermalGovernor>().Init(Application.targetFrameRate);
        }

        private void OnDestroy()
        {
            // The pipeline asset is shared project data: restore it so Play mode in the editor never leaves it changed.
            QualitySettings.globalTextureMipmapLimit = _savedMipLimit;
            if (_urp == null) return;
            _urp.renderScale = _savedRenderScale;
            _urp.shadowDistance = _savedShadowDistance;
            _urp.msaaSampleCount = _savedMsaa;
        }

        /// <summary>Heuristic: RAM is the best single signal of a phone's class; very few cores also means low.</summary>
        public static QualityTier DetectTier()
        {
            int ram = SystemInfo.systemMemorySize;
            if (ram < 3500 || SystemInfo.processorCount <= 4) return QualityTier.Low;
            if (ram < 6000) return QualityTier.Medium;
            return QualityTier.High;
        }

        private static QualityTier? ForcedTier()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-qualityTier" && Enum.TryParse(args[i + 1], true, out QualityTier tier))
                    return tier;
            return null;
        }

        private void Apply(QualityTier tier)
        {
            _savedMipLimit = QualitySettings.globalTextureMipmapLimit;
            // On 2-3 GB phones, half-resolution mipmaps cut texture VRAM by ~75% automatically.
            QualitySettings.globalTextureMipmapLimit = tier == QualityTier.Low ? 1 : 0;

            _urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_urp != null)
            {
                _savedRenderScale = _urp.renderScale;
                _savedShadowDistance = _urp.shadowDistance;
                _savedMsaa = _urp.msaaSampleCount;
                float scale = tier switch { QualityTier.Low => lowRenderScale, QualityTier.Medium => mediumRenderScale, _ => highRenderScale };
                _urp.renderScale = Mathf.Min(scale, 0.95f);
                _urp.msaaSampleCount = tier == QualityTier.Low ? 1 : 2;
                float shadow = tier switch { QualityTier.Low => lowShadowDistance, QualityTier.Medium => mediumShadowDistance, _ => highShadowDistance };
                _urp.shadowDistance = Mathf.Max(shadow, 0.01f);
                if (shadow <= 0f)
                    foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include))
                        light.shadows = LightShadows.None;
            }

            if (tier == QualityTier.Low)
            {
                foreach (var cam in FindObjectsByType<UniversalAdditionalCameraData>(FindObjectsInactive.Include))
                    cam.renderPostProcessing = false;
                foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include))
                    probe.enabled = false;
                foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
                {
                    var emission = ps.emission;
                    emission.rateOverTimeMultiplier *= 0.35f;
                }
            }

            foreach (var optional in FindObjectsByType<TierOptional>(FindObjectsInactive.Include))
                if (tier < optional.MinimumTier) optional.gameObject.SetActive(false);

            // Ambient occlusion is High tier only (D6); the thermal governor turns it off again when the phone warms.
            AmbientOcclusionSwitch.Refresh();
        }
    }
}
