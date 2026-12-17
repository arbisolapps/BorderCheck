using System;
using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>Weather for one shift. The road stays damp in all of them ("dusk after rain").</summary>
    public enum Weather
    {
        /// <summary>Rain has stopped; wet road, no falling drops.</summary>
        Dry,
        /// <summary>Light, sparse drizzle.</summary>
        Drizzle,
        /// <summary>Steady rain.</summary>
        Rain,
    }

    /// <summary>
    /// Picks the weather when the shift starts and drives the rain particles and fog density from it.
    /// Force a weather for testing with the launch argument <c>-weather dry|drizzle|rain</c>
    /// (on Android: <c>adb shell am start ... -e unity "-weather rain"</c>).
    /// </summary>
    public class WeatherController : MonoBehaviour
    {
        [SerializeField] private ParticleSystem rain;
        [Tooltip("Relative chance of each weather when a shift starts: dry, drizzle, rain.")]
        [SerializeField] private Vector3 weights = new Vector3(0.4f, 0.3f, 0.3f);
        [SerializeField] private float rainRate = 1100f;
        [SerializeField] private float drizzleRate = 320f;
        [Tooltip("Fog density multiplier per weather: dry, drizzle, rain.")]
        [SerializeField] private Vector3 fogScale = new Vector3(0.85f, 1f, 1.2f);

        private float _baseFogDensity;

        /// <summary>The weather currently shown.</summary>
        public Weather Current { get; private set; }

        private void Awake()
        {
            _baseFogDensity = RenderSettings.fogDensity;
            SetWeather(Forced() ?? Pick());
        }

        /// <summary>Switches the rain particles and fog to the given weather.</summary>
        public void SetWeather(Weather weather)
        {
            Current = weather;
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
            Debug.Log($"[BorderCheck] Weather: {weather}");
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
