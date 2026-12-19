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
    /// The mood is the time of day only: the shift's weather is rolled separately (<c>ShiftController.WeatherFor</c>)
    /// and is dry most days. When it rains, Dusk drizzles and the other moods get steady rain (<see cref="WetWeatherFor"/>).
    /// Launch argument override: <c>-mood morning|goldenhour|dusk|nightstorm</c> (dry unless <c>-weather</c> is given too).
    /// GoldenHour has a low warm sun (visual pass D8, approved by the owner 2026-12-19); <c>-goldengrey</c> brings back
    /// the earlier grey overcast GoldenHour for before-and-after pictures only.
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
        [Tooltip("The cloud layer over the skybox (D5); follows the mood and the weather.")]
        [SerializeField] private CloudDome cloudDome;

        [Header("Default Mood")]
        [SerializeField] private ShiftMood defaultMood = ShiftMood.GoldenHour;

        [Header("Weather over the day moods (Morning, GoldenHour)")]
        [Tooltip("Share of the sun's intensity that full overcast (rain) takes away; drizzle takes 0.6 of it.")]
        [SerializeField] private float overcastSunCut = 0.8f;
        [Tooltip("Share of the sun's shadow strength that full overcast takes away.")]
        [SerializeField] private float overcastShadowCut = 0.95f;
        [Tooltip("Share of the sky's exposure that full overcast takes away.")]
        [SerializeField] private float overcastSkyCut = 0.1f;
        [Tooltip("Extra ambient (sky fill) under full overcast, so the scene does not go dark when the sun goes in. Morning takes most " +
                 "of its light from the sun, so the bright overcast sky has to make up for most of it (tuned on the Pixel).")]
        [SerializeField] private float overcastAmbientLift = 0.5f;

        public ShiftMood CurrentMood { get; private set; }

        /// <summary>Launch switch for the earlier grey overcast GoldenHour (before D8): comparison pictures only.</summary>
        public const string GoldenGreySwitch = "-goldengrey";
        public event Action<ShiftMood> MoodChanged;

        private Coroutine _lightningRoutine;
        private Volume _gradeVolume;
        private SphericalHarmonicsL2 _sceneAmbientProbe;
        private bool _sceneAmbientSaved;
        private LightBase _base;
        private bool _listening;
        // Read in ApplyMood, never in a field initialiser: in the editor LaunchArgs reads SessionState, which Unity
        // refuses while a MonoBehaviour is being constructed.
        private bool _warmGoldenSun;

        // The builder's lit-window albedo (BorderPostSceneBuilder.LitWindowMaterial), the dusk glow at which it is
        // reached, and a dark interior seen through glass by day.
        private const float DuskWindowGlow = 1.15f;
        private static readonly Color LitWindowAlbedo = new Color(0.9f, 0.72f, 0.45f);
        private static readonly Color DayWindowAlbedo = new Color(0.16f, 0.155f, 0.15f);

        /// <summary>The mood's own values for everything the weather scales; the weather never writes these.</summary>
        private struct LightBase
        {
            public Color SunColor, SkyTint, FogColor;
            public float SunIntensity, ShadowStrength, SkyExposure, AmbientIntensity;
        }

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

        private void OnDestroy()
        {
            if (_listening && weather != null) weather.Changed -= OnWeatherChanged;
        }

        /// <summary>The weather a mood gets on a wet shift: Dusk keeps its approved drizzle, the others steady rain
        /// (the daytime rain light was tuned on the Pixel at full rain).</summary>
        public static Weather WetWeatherFor(ShiftMood mood) => mood == ShiftMood.Dusk ? Weather.Drizzle : Weather.Rain;

        /// <summary>Applies the time of day and, unless <paramref name="updateWeather"/> is false, the shift's weather
        /// (<c>-weather</c> still overrides it).</summary>
        public void ApplyMood(ShiftMood mood, Weather shiftWeather = Weather.Dry, bool updateWeather = true)
        {
            CurrentMood = mood;
            _warmGoldenSun = mood == ShiftMood.GoldenHour && !LaunchArgs.Has(GoldenGreySwitch);

            if (_lightningRoutine != null)
            {
                StopCoroutine(_lightningRoutine);
                _lightningRoutine = null;
            }

            switch (mood)
            {
                case ShiftMood.GoldenHour when _warmGoldenSun:
                    // D8, approved by the owner 2026-12-19: the sun 6 degrees lower than the grey look below and warmer,
                    // so shadows run about twice as long, with a warm haze instead of the grey overcast. Starting values,
                    // to be tuned on the Pixel.
                    ApplyLighting(
                        sunColor: Hex("#FFAE6B"),
                        sunIntensity: 2.3f,
                        sunEuler: new Vector3(7f, -62f, 0f),
                        shadowStrength: 0.85f,
                        skyExposure: 0.66f,
                        skyTint: new Color(0.95f, 0.88f, 0.80f),
                        ambientIntensity: 0.72f,
                        reflectionIntensity: 0.78f,
                        fogColor: Hex("#9A8E80"),
                        fogDensity: 0.0078f,
                        lampScale: 0.3f,
                        nightVisualsOn: false,
                        windowEmissionScale: 0.3f
                    );
                    Debug.Log("[BorderCheck] GoldenHour: low warm sun (D8)");
                    break;

                case ShiftMood.Morning:
                    ApplyLighting(
                        // A stronger sun against less sky fill: the bright morning sky probe flattened every shadow into
                        // haze (the "plastic" look). Less fog so the far tree line keeps its contrast.
                        sunColor: Hex("#FFF0DA"),
                        sunIntensity: 2.1f,
                        sunEuler: new Vector3(34f, -48f, 0f),
                        shadowStrength: 0.82f,
                        skyExposure: 0.85f,
                        skyTint: new Color(0.76f, 0.84f, 0.94f),
                        ambientIntensity: 0.62f,
                        reflectionIntensity: 0.6f,
                        fogColor: Hex("#93A5B6"),
                        fogDensity: 0.0056f,
                        lampScale: 0.0f,
                        nightVisualsOn: false,
                        windowEmissionScale: 0.08f
                    );
                    break;

                case ShiftMood.GoldenHour:
                    // The grey overcast GoldenHour approved on 18 Dec, before D8. Reached only with -goldengrey, for
                    // before-and-after pictures.
                    Debug.Log("[BorderCheck] GoldenHour: grey look from before D8 (-goldengrey), comparison only");
                    ApplyLighting(
                        // Low warm sun under a grey sky: the warmth sits in the sunlit faces only. An orange sky tint
                        // turned the HDRI clouds into brown smoke and, through the ambient, tinted every surface.
                        sunColor: Hex("#FFC283"),
                        sunIntensity: 2.0f,
                        sunEuler: new Vector3(13f, -62f, 0f),
                        shadowStrength: 0.8f,
                        skyExposure: 0.62f,
                        skyTint: new Color(0.9f, 0.87f, 0.84f),
                        ambientIntensity: 0.78f,
                        reflectionIntensity: 0.78f,
                        fogColor: Hex("#8A8987"),
                        fogDensity: 0.0082f,
                        // Daylight: practicals barely on, so their pools do not paint the ground orange.
                        lampScale: 0.3f,
                        nightVisualsOn: false,
                        // A lamp left on inside, not a lit night window.
                        windowEmissionScale: 0.3f
                    );
                    break;

                case ShiftMood.Dusk:
                    ApplyLighting(
                        sunColor: Hex("#7E9EC9"),
                        sunIntensity: 0.62f,
                        sunEuler: new Vector3(26f, -38f, 0f),
                        shadowStrength: 0.7f,
                        skyExposure: 0.50f,
                        skyTint: new Color(0.50f, 0.62f, 0.80f),
                        // More sky fill than before so queued cars outside the lamp pools keep their shape.
                        ambientIntensity: 0.95f,
                        reflectionIntensity: 0.75f,
                        fogColor: Hex("#223246"),
                        fogDensity: 0.0125f,
                        lampScale: 1.0f,
                        nightVisualsOn: true,
                        windowEmissionScale: DuskWindowGlow
                    );
                    break;

                case ShiftMood.NightStorm:
                    ApplyLighting(
                        // Moon fill is lifted (and the ambient is explicit, below) so cars in the queue and the lane outside the lamp pools keep
                        // their form; Low tier phones run without post-processing, so this must come from the lighting.
                        sunColor: Hex("#5A7BAE"),
                        sunIntensity: 0.42f,
                        sunEuler: new Vector3(32f, -30f, 0f),
                        shadowStrength: 0.62f,
                        skyExposure: 0.24f,
                        skyTint: new Color(0.24f, 0.34f, 0.50f),
                        ambientIntensity: 0.42f,
                        reflectionIntensity: 0.72f,
                        fogColor: Hex("#172334"),
                        fogDensity: 0.0165f,
                        lampScale: 1.25f,
                        nightVisualsOn: true,
                        windowEmissionScale: 1.35f,
                        // Explicit moonlit ambient instead of the storm sky (whose probe is near black), so cars
                        // outside the lamp pools keep their shape while the warm lamp pools still lead. Colours are gamma,
                        // like the Lighting window's gradient colours; Unity linearises them in a linear-space project.
                        nightAmbient: new[] { new Color(0.5f, 0.63f, 0.88f), new Color(0.32f, 0.38f, 0.5f), new Color(0.1f, 0.11f, 0.13f) }
                    );
                    break;
            }

            // After the lighting, which sets the mood's fog density that the weather scales.
            if (updateWeather && weather != null) weather.SetWeather(shiftWeather, RenderSettings.fogDensity);
            // Lightning only in a wet night; read after SetWeather so -weather is respected.
            bool wet = weather != null ? weather.Current != Weather.Dry : shiftWeather != Weather.Dry;
            if (mood == ShiftMood.NightStorm && wet && Application.isPlaying)
                _lightningRoutine = StartCoroutine(StormLightningLoop());

            // After the weather, which may have been forced by -weather; review shots keep the weather they had.
            if (!_listening && weather != null)
            {
                weather.Changed += OnWeatherChanged;
                _listening = true;
            }
            ApplyWeatherLight();

            ApplyGrade(mood);
            Debug.Log($"[BorderCheck] Shift mood: {mood}");
            MoodChanged?.Invoke(mood);
        }

        /// <summary>One mood's grade, applied on top of the ACES tonemapper. Lift/gain are URP trackball values:
        /// (1, 1, 1) is neutral, the colour offset is taken relative to its luminance and w is the overall offset.
        /// The LUT is LDR (after tonemapping), so lift w is added to the display-linear image: 0.004 already lifts
        /// black to about 13/255 in sRGB. Keep it tiny.</summary>
        private readonly struct Grade
        {
            public readonly float Saturation, Contrast, Exposure, Temperature, Tint;
            public readonly Color Filter;
            public readonly Vector4 Lift, Gain;

            public Grade(float saturation, float contrast, float exposure, float temperature, float tint, Color filter, Vector4 lift, Vector4 gain)
            {
                Saturation = saturation; Contrast = contrast; Exposure = exposure; Temperature = temperature; Tint = tint;
                Filter = filter; Lift = lift; Gain = gain;
            }
        }

        // Restrained, filmic grades on the Neutral tonemapper: saturation near neutral, a small black lift so
        // shadows never crush, cool shadows against warm practicals, and white balance doing the mood work instead of
        // saturation. All of it bakes into the colour-grading LUT, so it costs nothing per pixel on the phone.
        private static Grade GradeFor(ShiftMood mood, bool warmGoldenSun) => mood switch
        {
            // GoldenHour's low warm sun (D8): warmer white balance and a little more saturation. The plain GoldenHour
            // grade below belongs to the grey look (-goldengrey).
            ShiftMood.GoldenHour when warmGoldenSun => new Grade(6f, 24f, -0.2f, 6f, 2f, Color.white,
                new Vector4(0.99f, 1f, 1.012f, 0.002f), new Vector4(1.02f, 1f, 0.98f, 0f)),
            ShiftMood.Morning => new Grade(-6f, 16f, -0.15f, -3f, 0f, new Color(1f, 0.975f, 0.94f),
                new Vector4(1f, 1f, 1f, 0.0015f), new Vector4(1f, 1f, 1f, 0f)),
            ShiftMood.GoldenHour => new Grade(4f, 26f, -0.25f, -4f, 2f, Color.white,
                new Vector4(0.99f, 1f, 1.012f, 0.002f), new Vector4(1.015f, 1f, 0.985f, 0f)),
            ShiftMood.Dusk => new Grade(-8f, 10f, 0.28f, -2f, 0f, Color.white,
                new Vector4(0.99f, 1f, 1.012f, 0.003f), new Vector4(1.01f, 1f, 0.99f, 0f)),
            _ => new Grade(-16f, 8f, 0.3f, -6f, 0f, Color.white,
                new Vector4(0.985f, 1f, 1.02f, 0.004f), new Vector4(1f, 1f, 1f, 0f)),
        };

        /// <summary>
        /// Per-mood colour grade on the scene's global volume: exposure, contrast, saturation, white balance, colour filter
        /// and lift/gain. Components missing from the profile are skipped. Uses the volume's own profile instance, so no
        /// asset on disk is modified. Low tier phones render without post-processing, so each mood's lighting must
        /// already read on its own; the grade only refines it.
        /// </summary>
        private void ApplyGrade(ShiftMood mood)
        {
            if (_gradeVolume == null) _gradeVolume = FindFirstObjectByType<Volume>();
            if (_gradeVolume == null) return;
            var profile = _gradeVolume.profile;
            if (profile == null) return;

            var g = GradeFor(mood, _warmGoldenSun);
            if (profile.TryGet(out ColorAdjustments adjust))
            {
                adjust.saturation.Override(g.Saturation);
                adjust.contrast.Override(g.Contrast);
                adjust.postExposure.Override(g.Exposure);
                adjust.colorFilter.Override(g.Filter);
            }
            if (profile.TryGet(out WhiteBalance wb))
            {
                wb.temperature.Override(g.Temperature);
                wb.tint.Override(g.Tint);
            }
            if (profile.TryGet(out LiftGammaGain lgg))
            {
                lgg.lift.Override(g.Lift);
                lgg.gain.Override(g.Gain);
            }
        }

        private void ApplyLighting(
            Color sunColor, float sunIntensity, Vector3 sunEuler, float shadowStrength,
            float skyExposure, Color skyTint, float ambientIntensity, float reflectionIntensity,
            Color fogColor, float fogDensity, float lampScale, bool nightVisualsOn, float windowEmissionScale,
            Color[] nightAmbient = null)
        {
            _base = new LightBase
            {
                SunColor = sunColor, SunIntensity = sunIntensity, ShadowStrength = shadowStrength,
                SkyExposure = skyExposure, SkyTint = skyTint, AmbientIntensity = ambientIntensity, FogColor = fogColor,
            };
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

            // Keep the probe the scene was built with, so a later sky mood can return to it even where the sky
            // probe is not recomputed (edit mode, or a player without realtime environment updates).
            if (!_sceneAmbientSaved)
            {
                _sceneAmbientProbe = RenderSettings.ambientProbe;
                _sceneAmbientSaved = true;
            }
            if (nightAmbient != null && nightAmbient.Length == 3)
            {
                // Trilight: sky, horizon and ground colours. The probe is also written directly, so the night ambient
                // holds on every device even where Unity does not recompute it; UpdateEnvironment below recomputes the
                // same thing from the trilight colours where it does.
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = nightAmbient[0];
                RenderSettings.ambientEquatorColor = nightAmbient[1];
                RenderSettings.ambientGroundColor = nightAmbient[2];
                RenderSettings.ambientProbe = TrilightProbe(nightAmbient[0].linear, nightAmbient[1].linear, nightAmbient[2].linear);
            }
            else
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientProbe = _sceneAmbientProbe;
            }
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
                // By day a window is a dim room behind glass: the warm albedo (the lamp-lit room) would still read as
                // an orange panel in sunlight with the glow off. Full warmth from the dusk glow upwards, as approved.
                float lit = Mathf.Clamp01(windowEmissionScale / DuskWindowGlow);
                litWindowMaterial.SetColor("_BaseColor", Color.Lerp(DayWindowAlbedo, LitWindowAlbedo, lit));
            }
            // DynamicGI.UpdateEnvironment runs in ApplyWeatherLight, which ApplyMood calls straight after this.
        }

        private void OnWeatherChanged(Weather _) => ApplyWeatherLight();

        /// <summary>
        /// Clouds cover the sun in the day moods: drizzle and rain dim the sun and its shadows, grey the sun towards the
        /// mood's fog and the sky towards neutral, and lift the sky fill a little so the scene does not go dark. Always
        /// derived from the mood's own values, so changing the weather twice never compounds. Dusk and NightStorm were
        /// approved with their own drizzle and rain, so they keep their values in any weather.
        /// </summary>
        private void ApplyWeatherLight()
        {
            bool day = CurrentMood == ShiftMood.Morning || CurrentMood == ShiftMood.GoldenHour;
            float overcast = day && weather != null ? WeatherController.OvercastFor(weather.Current) : 0f;
            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(_base.SunColor, _base.FogColor, overcast);
                keyLight.intensity = _base.SunIntensity * (1f - overcastSunCut * overcast);
                keyLight.shadowStrength = _base.ShadowStrength * (1f - overcastShadowCut * overcast);
            }
            if (skyboxMaterial != null)
            {
                float grey = _base.SkyTint.grayscale;
                skyboxMaterial.SetFloat("_Exposure", _base.SkyExposure * (1f - overcastSkyCut * overcast));
                skyboxMaterial.SetColor("_Tint", Color.Lerp(_base.SkyTint, new Color(grey, grey, grey), overcast));
            }
            RenderSettings.ambientIntensity = _base.AmbientIntensity * (1f + overcastAmbientLift * overcast);
            if (overcast > 0f) Debug.Log($"[BorderCheck] Overcast {overcast:F1} over {CurrentMood}: sun x{1f - overcastSunCut * overcast:F2}, shadow x{1f - overcastShadowCut * overcast:F2}");
            // The clouds close over in every mood when it is wet, Dusk and NightStorm included: only their light is
            // kept as approved, not their sky.
            if (cloudDome != null)
                cloudDome.Apply(CurrentMood, weather != null ? WeatherController.OvercastFor(weather.Current) : 0f, _warmGoldenSun);
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>
        /// Spherical-harmonics probe for a sky / horizon / ground ambient: an even horizon term plus a lobe from above
        /// (sky minus horizon) and one from below (ground minus horizon). Checked against its own evaluation so an
        /// up-facing surface always gets the sky colour.
        /// </summary>
        private static SphericalHarmonicsL2 TrilightProbe(Color sky, Color equator, Color ground)
        {
            SphericalHarmonicsL2 Build(Vector3 up)
            {
                var sh = new SphericalHarmonicsL2();
                sh.AddAmbientLight(equator);
                sh.AddDirectionalLight(up, sky - equator, 1f);
                sh.AddDirectionalLight(-up, ground - equator, 1f);
                return sh;
            }
            var probe = Build(Vector3.up);
            var dirs = new[] { Vector3.up, Vector3.down };
            var res = new Color[2];
            probe.Evaluate(dirs, res);
            return res[0].grayscale >= res[1].grayscale ? probe : Build(Vector3.down);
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
                SetCloudFlash(2.2f);
                yield return new WaitForSeconds(0.08f);
                keyLight.intensity = origInt * 1.4f;
                SetCloudFlash(0.6f);
                yield return new WaitForSeconds(0.06f);
                keyLight.intensity = 1.9f;
                SetCloudFlash(1.6f);
                yield return new WaitForSeconds(0.07f);
                keyLight.color = origCol;
                keyLight.intensity = origInt;
                SetCloudFlash(0f);
            }
        }

        private void SetCloudFlash(float flash)
        {
            if (cloudDome != null) cloudDome.SetFlash(flash);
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
