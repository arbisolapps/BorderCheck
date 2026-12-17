using System;
using System.Collections;
using BorderCheck.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.World
{
    public enum ShiftMood
    {
        Morning,
        GoldenHour,
        Dusk,
        NightStorm
    }

    /// <summary>
    /// Drives four handcrafted time-of-day & atmosphere presets (Morning Daylight, Golden Hour Sunset, Rainy Twilight Dusk,
    /// and Stormy Night Shift) with zero extra draw calls or texture memory — works cleanly even on 2 GB Android devices.
    /// Launch argument override: <c>-mood morning|goldenhour|dusk|nightstorm</c>.
    /// </summary>
    public class ShiftAtmosphereController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Light keyLight;
        [SerializeField] private Material skyboxMaterial;
        [SerializeField] private WeatherController weather;
        [SerializeField] private Light[] nightLights;
        [SerializeField] private float[] nightLightBaseIntensities;
        [SerializeField] private GameObject[] nightOnlyVisuals;
        [SerializeField] private Material litWindowMaterial;

        [Header("Default Mood")]
        [SerializeField] private ShiftMood defaultMood = ShiftMood.GoldenHour;

        public ShiftMood CurrentMood { get; private set; }
        public event Action<ShiftMood> MoodChanged;

        private Coroutine _lightningRoutine;
        private Volume _gradeVolume;

        private void Awake()
        {
            var mood = ForcedMood() ?? defaultMood;
            ApplyMood(mood, updateWeather: true);
        }

        private void OnDisable()
        {
            if (_lightningRoutine != null)
            {
                StopCoroutine(_lightningRoutine);
                _lightningRoutine = null;
            }
        }

        public void ApplyMood(ShiftMood mood, bool updateWeather = true)
        {
            CurrentMood = mood;

            if (_lightningRoutine != null)
            {
                StopCoroutine(_lightningRoutine);
                _lightningRoutine = null;
            }

            switch (mood)
            {
                case ShiftMood.Morning:
                    ApplyLighting(
                        sunColor: Hex("#FFF2DC"),
                        sunIntensity: 1.45f,
                        sunEuler: new Vector3(34f, -48f, 0f),
                        shadowStrength: 0.65f,
                        skyExposure: 1.05f,
                        skyTint: new Color(0.76f, 0.84f, 0.94f),
                        ambientIntensity: 0.95f,
                        reflectionIntensity: 0.65f,
                        fogColor: Hex("#8FA3B8"),
                        fogDensity: 0.0072f,
                        lampScale: 0.0f,
                        nightVisualsOn: false,
                        windowEmissionScale: 0.08f
                    );
                    if (updateWeather && weather != null) weather.SetWeather(Weather.Dry);
                    break;

                case ShiftMood.GoldenHour:
                    ApplyLighting(
                        sunColor: Hex("#FFB366"),
                        sunIntensity: 1.55f,
                        sunEuler: new Vector3(13f, -62f, 0f),
                        shadowStrength: 0.74f,
                        skyExposure: 0.86f,
                        skyTint: new Color(0.92f, 0.70f, 0.56f),
                        ambientIntensity: 0.80f,
                        reflectionIntensity: 0.78f,
                        fogColor: Hex("#6A5B5E"),
                        fogDensity: 0.0090f,
                        lampScale: 0.62f,
                        nightVisualsOn: false,
                        windowEmissionScale: 0.72f
                    );
                    if (updateWeather && weather != null) weather.SetWeather(Weather.Drizzle);
                    break;

                case ShiftMood.Dusk:
                    ApplyLighting(
                        sunColor: Hex("#7E9EC9"),
                        sunIntensity: 0.62f,
                        sunEuler: new Vector3(26f, -38f, 0f),
                        shadowStrength: 0.72f,
                        skyExposure: 0.50f,
                        skyTint: new Color(0.50f, 0.62f, 0.80f),
                        ambientIntensity: 0.76f,
                        reflectionIntensity: 0.75f,
                        fogColor: Hex("#223246"),
                        fogDensity: 0.0125f,
                        lampScale: 1.0f,
                        nightVisualsOn: true,
                        windowEmissionScale: 1.15f
                    );
                    if (updateWeather && weather != null) weather.SetWeather(Weather.Drizzle);
                    break;

                case ShiftMood.NightStorm:
                    ApplyLighting(
                        sunColor: Hex("#4C6B9B"),
                        sunIntensity: 0.28f,
                        sunEuler: new Vector3(32f, -30f, 0f),
                        shadowStrength: 0.68f,
                        skyExposure: 0.24f,
                        skyTint: new Color(0.24f, 0.34f, 0.50f),
                        ambientIntensity: 0.42f,
                        reflectionIntensity: 0.72f,
                        fogColor: Hex("#0E1724"),
                        fogDensity: 0.0165f,
                        lampScale: 1.25f,
                        nightVisualsOn: true,
                        windowEmissionScale: 1.35f
                    );
                    if (updateWeather && weather != null) weather.SetWeather(Weather.Rain);
                    if (Application.isPlaying) _lightningRoutine = StartCoroutine(StormLightningLoop());
                    break;
            }

            ApplyGrade(mood);
            Debug.Log($"[BorderCheck] Shift mood: {mood}");
            MoodChanged?.Invoke(mood);
        }

        /// <summary>
        /// Per-mood colour grade on the scene's global volume (saturation, contrast, exposure and a colour filter).
        /// Golden Hour, Dusk and Night keep the approved base grade; Morning is pulled back so the flat daylight does not
        /// push the spruces and the tarmac into saturated plastic, and warmed slightly so the greens turn dry and olive.
        /// Uses the volume's own profile instance, so no asset on disk is modified.
        /// </summary>
        private void ApplyGrade(ShiftMood mood)
        {
            if (_gradeVolume == null) _gradeVolume = FindFirstObjectByType<Volume>();
            if (_gradeVolume == null) return;
            var profile = _gradeVolume.profile;
            if (profile == null || !profile.TryGet(out ColorAdjustments grade)) return;

            bool morning = mood == ShiftMood.Morning;
            grade.saturation.Override(morning ? -14f : 8f);
            grade.contrast.Override(morning ? 14f : 12f);
            grade.postExposure.Override(morning ? 0.04f : 0.22f);
            grade.colorFilter.Override(morning ? new Color(1f, 0.955f, 0.89f) : Color.white);
        }

        private void ApplyLighting(
            Color sunColor, float sunIntensity, Vector3 sunEuler, float shadowStrength,
            float skyExposure, Color skyTint, float ambientIntensity, float reflectionIntensity,
            Color fogColor, float fogDensity, float lampScale, bool nightVisualsOn, float windowEmissionScale)
        {
            if (keyLight != null)
            {
                keyLight.color = sunColor;
                keyLight.intensity = sunIntensity;
                keyLight.shadowStrength = shadowStrength;
                keyLight.transform.rotation = Quaternion.Euler(sunEuler);
            }

            if (skyboxMaterial != null)
            {
                skyboxMaterial.SetFloat("_Exposure", skyExposure);
                skyboxMaterial.SetColor("_Tint", skyTint);
                RenderSettings.skybox = skyboxMaterial;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.reflectionIntensity = reflectionIntensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            if (nightLights != null)
            {
                for (int i = 0; i < nightLights.Length; i++)
                {
                    var l = nightLights[i];
                    if (l == null) continue;
                    float baseInt = (nightLightBaseIntensities != null && i < nightLightBaseIntensities.Length)
                        ? nightLightBaseIntensities[i]
                        : l.intensity;
                    bool on = lampScale > 0.02f;
                    l.enabled = on;
                    if (on) l.intensity = baseInt * lampScale;
                }
            }

            if (nightOnlyVisuals != null)
            {
                foreach (var go in nightOnlyVisuals)
                    if (go != null) go.SetActive(nightVisualsOn);
            }

            if (litWindowMaterial != null)
            {
                litWindowMaterial.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.52f) * windowEmissionScale);
            }

            DynamicGI.UpdateEnvironment();
        }

        private IEnumerator StormLightningLoop()
        {
            while (CurrentMood == ShiftMood.NightStorm)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(10f, 22f));
                if (keyLight == null || CurrentMood != ShiftMood.NightStorm) continue;

                float origInt = keyLight.intensity;
                Color origCol = keyLight.color;
                keyLight.color = new Color(0.84f, 0.92f, 1f);
                keyLight.intensity = 2.4f;
                yield return new WaitForSeconds(0.08f);
                keyLight.intensity = origInt * 1.4f;
                yield return new WaitForSeconds(0.06f);
                keyLight.intensity = 1.9f;
                yield return new WaitForSeconds(0.07f);
                keyLight.color = origCol;
                keyLight.intensity = origInt;
            }
        }

        private static ShiftMood? ForcedMood()
        {
            if (LaunchArgs.TryGet("-mood", out var val) && Enum.TryParse(val, true, out ShiftMood parsed))
                return parsed;
            return null;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
