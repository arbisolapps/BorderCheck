using System;
using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>Weather for one shift.</summary>
    public enum Weather
    {
        /// <summary>No rain: the ground keeps its everyday damp-in-the-puddles look.</summary>
        Dry,
        /// <summary>Light, sparse drizzle; the ground darkens and takes a soft sheen.</summary>
        Drizzle,
        /// <summary>Steady rain; the ground is dark and glossy.</summary>
        Rain,
    }

    /// <summary>
    /// Drives the rain particles, the fog density and the wet ground from the shift's weather. The mood sets the weather
    /// (<see cref="ShiftAtmosphereController"/>); without one, a weather is picked when the shift starts.
    /// Force a weather for testing with the launch argument <c>-weather dry|drizzle|rain</c>
    /// (on Android: <c>adb shell am start ... -e unity "-weather rain"</c>).
    /// </summary>
    public class WeatherController : MonoBehaviour
    {
        [SerializeField] private ParticleSystem rain;
        [Tooltip("Relative chance of each weather when no mood sets one: dry, drizzle, rain.")]
        [SerializeField] private Vector3 weights = new Vector3(0.4f, 0.3f, 0.3f);
        [SerializeField] private float rainRate = 1100f;
        [SerializeField] private float drizzleRate = 320f;
        [Tooltip("Fog density multiplier per weather: dry, drizzle, rain.")]
        [SerializeField] private Vector3 fogScale = new Vector3(0.85f, 1f, 1.2f);

        [Header("Wet ground")]
        [Tooltip("Ground renderers (road, aprons, island) that get wet when it rains.")]
        [SerializeField] private Renderer[] wetGround;
        [Tooltip("Wet twin of each dry ground material, in pairs: dry, wet, dry, wet... The twins use a constant smoothness, " +
                 "so rain can make the whole surface glossy (the dry road takes its smoothness from its texture).")]
        [SerializeField] private Material[] wetPairs;
        [Tooltip("Smoothness of the wet ground: drizzle, rain. Kept below mirror-like so the detail normals do not sparkle.")]
        [SerializeField] private Vector2 wetSmoothness = new Vector2(0.55f, 0.72f);
        [Tooltip("Albedo multiplier of the wet ground (water darkens it): drizzle, rain.")]
        [SerializeField] private Vector2 wetDarken = new Vector2(0.82f, 0.68f);
        [Tooltip("Normal strength of the wet ground (water fills the fine grain): drizzle, rain.")]
        [SerializeField] private Vector2 wetNormal = new Vector2(0.7f, 0.5f);

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");

        private float _baseFogDensity;
        private bool _hasBaseFog;
        private bool _hasWeather;
        private Material[][] _dryMaterials;
        // Runtime copies of the wet twins: changing them never touches the material assets.
        private readonly Dictionary<Material, Material> _wetCopies = new Dictionary<Material, Material>();

        /// <summary>The weather currently shown.</summary>
        public Weather Current { get; private set; }

        private void Awake()
        {
            // The mood may already have set the weather (Awake order between the two is not fixed); only pick when
            // nothing has, so a random roll never overrides the mood's weather.
            if (!_hasWeather) SetWeather(Pick());
        }

        private void OnDestroy()
        {
            foreach (var m in _wetCopies.Values) Destroy(m);
        }

        /// <summary>Switches to <paramref name="weather"/>, scaling the fog density the mood has just set.</summary>
        public void SetWeather(Weather weather, float moodFogDensity)
        {
            _baseFogDensity = moodFogDensity;
            _hasBaseFog = true;
            SetWeather(weather);
        }

        /// <summary>Switches the rain particles, fog and ground wetness to the given weather.</summary>
        public void SetWeather(Weather weather)
        {
            weather = Forced() ?? weather;
            Current = weather;
            _hasWeather = true;
            if (!_hasBaseFog)
            {
                _baseFogDensity = RenderSettings.fogDensity;
                _hasBaseFog = true;
            }
            RenderSettings.fogDensity = _baseFogDensity * weather switch
            {
                Weather.Dry => fogScale.x,
                Weather.Drizzle => fogScale.y,
                _ => fogScale.z,
            };

            if (rain != null)
            {
                var emission = rain.emission;
                emission.rateOverTime = weather == Weather.Rain ? rainRate : drizzleRate;
                if (weather == Weather.Dry)
                    rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (!rain.isPlaying)
                    rain.Play(true);
            }
            if (Application.isPlaying) ApplyWetGround(weather);
            Debug.Log($"[BorderCheck] Weather: {weather}, fog {RenderSettings.fogDensity:F4}");
        }

        private void ApplyWetGround(Weather weather)
        {
            if (wetGround == null || wetPairs == null) return;
            if (_dryMaterials == null)
            {
                _dryMaterials = new Material[wetGround.Length][];
                for (int i = 0; i < wetGround.Length; i++)
                    _dryMaterials[i] = wetGround[i] != null ? wetGround[i].sharedMaterials : null;
            }

            int k = weather == Weather.Rain ? 1 : 0;
            foreach (var copy in WetCopies())
            {
                copy.Value.SetFloat(SmoothnessId, wetSmoothness[k]);
                copy.Value.SetColor(BaseColorId, copy.Key.GetColor(BaseColorId) * new Color(wetDarken[k], wetDarken[k], wetDarken[k], 1f));
                copy.Value.SetFloat(BumpScaleId, copy.Key.GetFloat(BumpScaleId) * wetNormal[k]);
                copy.Value.SetFloat(DetailNormalScaleId, copy.Key.GetFloat(DetailNormalScaleId) * wetNormal[k]);
            }

            for (int i = 0; i < wetGround.Length; i++)
            {
                if (wetGround[i] == null || _dryMaterials[i] == null) continue;
                var mats = (Material[])_dryMaterials[i].Clone();
                if (weather != Weather.Dry)
                    for (int s = 0; s < mats.Length; s++)
                        mats[s] = WetCopyOf(mats[s]) ?? mats[s];
                wetGround[i].sharedMaterials = mats;
            }
        }

        /// <summary>Runtime copy of the wet twin of <paramref name="dry"/>, or null when it has none.</summary>
        private Material WetCopyOf(Material dry)
        {
            for (int p = 0; p + 1 < wetPairs.Length; p += 2)
                if (wetPairs[p] == dry && wetPairs[p + 1] != null)
                    return _wetCopies.TryGetValue(wetPairs[p + 1], out var copy) ? copy : null;
            return null;
        }

        /// <summary>The wet twins and their runtime copies, making the copies on first use.</summary>
        private Dictionary<Material, Material> WetCopies()
        {
            if (_wetCopies.Count == 0)
                for (int p = 1; p < wetPairs.Length; p += 2)
                    if (wetPairs[p] != null && !_wetCopies.ContainsKey(wetPairs[p]))
                        _wetCopies[wetPairs[p]] = new Material(wetPairs[p]) { name = wetPairs[p].name + " (runtime)" };
            return _wetCopies;
        }

        private Weather Pick()
        {
            float total = weights.x + weights.y + weights.z;
            float roll = UnityEngine.Random.value * total;
            if (roll < weights.x) return Weather.Dry;
            if (roll < weights.x + weights.y) return Weather.Drizzle;
            return Weather.Rain;
        }

        private static Weather? Forced()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-weather" && Enum.TryParse(args[i + 1], true, out Weather weather))
                    return weather;
            return null;
        }
    }
}
