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
    /// Drives the rain particles, the fog density and the wet ground from the shift's weather. The shift rolls the weather
    /// (one wet day in five, <c>ShiftController.WeatherFor</c>) and passes it in through
    /// <see cref="ShiftAtmosphereController.ApplyMood"/>; everything off that path (a forced <c>-mood</c>, review views,
    /// the showcase) is dry. Most of the time there is no rain (owner, 2026-12-19).
    /// Force a weather for testing with the launch argument <c>-weather dry|drizzle|rain</c>
    /// (on Android: <c>adb shell am start ... -e unity "-weather rain"</c>).
    /// </summary>
    public class WeatherController : MonoBehaviour
    {
        private static readonly int GlobalWetnessId = Shader.PropertyToID("_GlobalWetness");

        [SerializeField] private ParticleSystem rain;
        [SerializeField] private float rainRate = 1350f;
        [SerializeField] private float drizzleRate = 390f;
        [Tooltip("Fog density multiplier per weather: dry, drizzle, rain.")]
        [SerializeField] private Vector3 fogScale = new Vector3(0.85f, 1f, 1.2f);

        [Header("Distant rain and ripples (Medium tier and up)")]
        [Tooltip("Kept under the camera every frame; carries the rain sheet and the ripple emitter.")]
        [SerializeField] private Transform followCamera;
        [Tooltip("The cylinder of scrolling streaks round the camera.")]
        [SerializeField] private Renderer rainSheet;
        [Tooltip("Strength of the rain sheet: drizzle, rain.")]
        [SerializeField] private Vector2 sheetIntensity = new Vector2(0.5f, 0.7f);
        [Tooltip("A second, inner cylinder of streaks that fills the ring between the near drops and the outer sheet.")]
        [SerializeField] private Renderer rainSheetMid;
        [Tooltip("Strength of the inner sheet as a share of the outer one.")]
        [SerializeField] private float midSheetShare = 0.55f;
        [Tooltip("How much daylight thins both sheets (0 none, 1 all): bright rain streaks read as a wall in daytime.")]
        [SerializeField] private float daylightThinning = 0.45f;
        [Tooltip("Raindrop rings on the ground round the camera.")]
        [SerializeField] private ParticleSystem ripples;
        [Tooltip("Ripples per second round the camera: drizzle, rain.")]
        [SerializeField] private Vector2 rippleRate = new Vector2(110f, 300f);
        [Tooltip("Half the side of the square round the camera that gets ripples, in metres.")]
        [SerializeField] private float rippleReach = 5f;
        [Tooltip("Ground rectangles (x0, z0, x1, z1) that never get ripples: the pit, ground under roofs.")]
        [SerializeField] private Vector4[] rippleExclusions;

        [Header("Splash mist under the street lamps (Medium tier and up)")]
        [Tooltip("Mist emitters on the road under the street lamps; their start colour is the lamp's, at full strength.")]
        [SerializeField] private ParticleSystem[] groundMist;
        [Tooltip("Strength of the mist after dark: drizzle, rain. Daylight fades it out (lamps light little by day).")]
        [SerializeField] private Vector2 mistStrength = new Vector2(0.5f, 1f);

        [Header("Wind")]
        [Tooltip("Slant of the rain from vertical in degrees: in a lull, in a full gust.")]
        [SerializeField] private Vector2 windSlant = new Vector2(5f, 12f);
        [Tooltip("How fast the gusts come and go (noise cycles per second).")]
        [SerializeField] private float gustRate = 0.11f;
        [Tooltip("Ground-plane direction the wind blows the rain towards (x, z).")]
        [SerializeField] private Vector2 windDirection = new Vector2(-0.92f, 0.38f);
        [Tooltip("Share of the near drops that thin out in a lull (0 none): the rain comes in waves with the gusts.")]
        [SerializeField] private float lullThinning = 0.3f;
        [Tooltip("Fall speed of the near drops in m/s (min, max): their streak length follows it.")]
        [SerializeField] private Vector2 fallSpeed = new Vector2(9f, 15f);

        [Header("Wet ground")]
        [Tooltip("Ground renderers (road, aprons, island) that get wet when it rains.")]
        [SerializeField] private Renderer[] wetGround;
        [Tooltip("Wet twin of each dry ground material, in pairs: dry, wet, dry, wet... The twins use a constant smoothness, " +
                 "so rain can make the whole surface glossy (the dry road takes its smoothness from its texture).")]
        [SerializeField] private Material[] wetPairs;
        [Tooltip("Smoothness of the wet ground: drizzle, rain. Kept below mirror-like so the detail normals do not sparkle.")]
        [SerializeField] private Vector2 wetSmoothness = new Vector2(0.55f, 0.72f);
        [Tooltip("Scale on the road's wet gloss map (puddles near a mirror, the rest satin): drizzle, rain. Used instead " +
                 "of the constant smoothness by twins that carry a gloss map.")]
        [SerializeField] private Vector2 wetGlossScale = new Vector2(0.85f, 1f);
        [Tooltip("Albedo multiplier of the wet ground (water darkens it): drizzle, rain.")]
        [SerializeField] private Vector2 wetDarken = new Vector2(0.82f, 0.68f);
        [Tooltip("Normal strength of the wet ground (water fills the fine grain): drizzle, rain.")]
        [SerializeField] private Vector2 wetNormal = new Vector2(0.7f, 0.5f);

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int WindId = Shader.PropertyToID("_Wind");

        private float _baseFogDensity;
        private float _rippleDebt;
        private float _rainRate;
        private Color[] _mistColours;
        private float _windTime;
        private MaterialPropertyBlock _rainBlock;
        private Transform _camera;
        private bool _hasBaseFog;
        private bool _hasWeather;
        private Material[][] _dryMaterials;
        // Runtime copies of the wet twins: changing them never touches the material assets.
        private readonly Dictionary<Material, Material> _wetCopies = new Dictionary<Material, Material>();

        /// <summary>The weather currently shown.</summary>
        public Weather Current { get; private set; }

        /// <summary>Raised after every weather change, the edit-mode rain preview included, so the light can follow.</summary>
        public event Action<Weather> Changed;

        /// <summary>How much of the sky the weather covers: dry 0, drizzle 0.6, rain 1. Also the cars' wetness.</summary>
        public static float OvercastFor(Weather weather) => weather switch
        {
            Weather.Dry => 0f,
            Weather.Drizzle => 0.6f,
            _ => 1f,
        };

        private void Awake()
        {
            // The mood may already have set the weather (Awake order between the two is not fixed); only fall back to
            // dry when nothing has.
            if (!_hasWeather) SetWeather(Weather.Dry);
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

            ApplyRainExtras(weather);
            if (rain != null)
            {
                var emission = rain.emission;
                // Low-tier phones get about a third of the drops (DeviceQuality's particle cut would be undone here).
                float tierScale = BorderCheck.Core.DeviceQuality.Current == BorderCheck.Core.QualityTier.Low ? 0.35f : 1f;
                _rainRate = (weather == Weather.Rain ? rainRate : drizzleRate) * tierScale;
                emission.rateOverTime = _rainRate;
                if (weather == Weather.Dry)
                    rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (!rain.isPlaying)
                    rain.Play(true);
            }
            if (Application.isPlaying) ApplyWetGround(weather);
            // Cars bead up and gloss over in the wet; the global is there for any shader that wants it.
            float wetness = OvercastFor(weather);
            if (Application.isPlaying) BorderCheck.Vehicle.VehicleAppearance.SetWetness(wetness);
            Shader.SetGlobalFloat(GlobalWetnessId, wetness);
            Debug.Log($"[BorderCheck] Weather: {weather}, fog {RenderSettings.fogDensity:F4}");
            Changed?.Invoke(weather);
        }

        private void LateUpdate()
        {
            if (Current == Weather.Dry) return;
            if (_camera == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                _camera = cam.transform;
            }
            Advance(_camera.position, Time.deltaTime);
        }

        /// <summary>
        /// Keeps the rain sheet and the ripples round <paramref name="cameraPosition"/>, tints the rain from the mood's
        /// fog (so night rain is dim, not white) and drops this frame's ripples. The review shots call it in edit mode.
        /// </summary>
        public void Advance(Vector3 cameraPosition, float deltaTime)
        {
            if (followCamera != null) followCamera.position = new Vector3(cameraPosition.x, 0f, cameraPosition.z);
            Vector3 wind = Gust(deltaTime);

            // Rain catches the sky's light: a pale grey-blue lifted towards the fog colour of the mood.
            Color fog = RenderSettings.fogColor;
            Color tint = Color.Lerp(fog, new Color(0.78f, 0.82f, 0.88f), 0.45f) * Mathf.Lerp(0.55f, 1f, fog.grayscale * 1.6f);
            _rainBlock ??= new MaterialPropertyBlock();
            foreach (var sheet in new[] { rainSheet, rainSheetMid })
            {
                if (sheet == null || !sheet.enabled || !sheet.gameObject.activeInHierarchy) continue;
                sheet.GetPropertyBlock(_rainBlock);
                _rainBlock.SetColor(ColorId, tint);
                _rainBlock.SetVector(WindId, wind);
                sheet.SetPropertyBlock(_rainBlock);
            }

            if (ripples == null || !ripples.gameObject.activeInHierarchy) return;
            float rate = Current == Weather.Rain ? rippleRate.y : rippleRate.x;
            _rippleDebt += rate * deltaTime;
            var emit = new ParticleSystem.EmitParams();
            for (; _rippleDebt >= 1f; _rippleDebt -= 1f)
            {
                var p = new Vector3(cameraPosition.x + UnityEngine.Random.Range(-rippleReach, rippleReach), 0f,
                    cameraPosition.z + UnityEngine.Random.Range(-rippleReach, rippleReach));
                if (!OpenGroundHeight(p, out float y)) continue;
                emit.position = new Vector3(p.x, y + 0.01f, p.z);
                ripples.Emit(emit, 1);
            }
            if (!Application.isPlaying) ripples.Simulate(deltaTime, true, false, false);
        }

        /// <summary>
        /// Moves the gusts on by <paramref name="deltaTime"/> and slants the near drops with them; returns the
        /// horizontal drift per metre of fall for the rain sheets. Between gusts the near drops thin out a little.
        /// </summary>
        private Vector3 Gust(float deltaTime)
        {
            _windTime += deltaTime;
            float gust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, Mathf.PerlinNoise(_windTime * gustRate, 0.37f)));
            float slant = Mathf.Tan(Mathf.Lerp(windSlant.x, windSlant.y, gust) * Mathf.Deg2Rad);
            Vector2 dir = windDirection.sqrMagnitude > 0f ? windDirection.normalized : Vector2.left;
            var wind = new Vector3(dir.x * slant, 0f, dir.y * slant);
            if (rain != null)
            {
                // One direction for every drop and a random speed per drop (the speed modifier scales all three axes
                // alike), so all streaks share the slant and differ only in length.
                float mid = (fallSpeed.x + fallSpeed.y) * 0.5f;
                var vel = rain.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(wind.x * mid);
                vel.y = new ParticleSystem.MinMaxCurve(-mid);
                vel.z = new ParticleSystem.MinMaxCurve(wind.z * mid);
                vel.speedModifier = new ParticleSystem.MinMaxCurve(fallSpeed.x / mid, fallSpeed.y / mid);
                if (_rainRate > 0f)
                {
                    var emission = rain.emission;
                    emission.rateOverTime = _rainRate * Mathf.Lerp(1f - lullThinning, 1f, gust);
                }
            }
            return wind;
        }

        /// <summary>
        /// Height of the open ground at <paramref name="p"/>: on a wet-ground surface (road, aprons, island), outside
        /// the exclusions and not under a car. False where rain would not reach.
        /// </summary>
        private bool OpenGroundHeight(Vector3 p, out float y)
        {
            y = 0f;
            if (rippleExclusions != null)
                foreach (var r in rippleExclusions)
                    if (p.x > r.x && p.x < r.z && p.z > r.y && p.z < r.w) return false;
            if (BorderCheck.Vehicle.VehicleAppearance.AnyCovers(p)) return false;
            bool found = false;
            if (wetGround != null)
                foreach (var g in wetGround)
                {
                    if (g == null) continue;
                    var b = g.bounds;
                    if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                    y = found ? Mathf.Max(y, b.max.y) : b.max.y;
                    found = true;
                }
            return found;
        }

        private void ApplyRainExtras(Weather weather)
        {
            bool wet = weather != Weather.Dry;
            // Daylight from the mood's fog: golden hour and morning fog are bright grey, dusk and night are dark blue.
            float daylight = Mathf.Clamp01((RenderSettings.fogColor.grayscale - 0.2f) / 0.35f);
            float intensity = (weather == Weather.Rain ? sheetIntensity.y : sheetIntensity.x) * (1f - daylightThinning * daylight);
            SetSheet(rainSheet, wet, intensity);
            SetSheet(rainSheetMid, wet, intensity * midSheetShare);
            SetMist(wet ? (weather == Weather.Rain ? mistStrength.y : mistStrength.x) * (1f - daylight) : 0f);
            if (ripples != null)
            {
                if (wet && !ripples.isPlaying) ripples.Play(true);
                if (!wet) ripples.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            _rippleDebt = 0f;
        }

        /// <summary>Shows the splash mist at <paramref name="strength"/> (0 to 1) of its built colour, or clears it.</summary>
        private void SetMist(float strength)
        {
            if (groundMist == null) return;
            _mistColours ??= Array.ConvertAll(groundMist, m => m != null ? m.main.startColor.color : Color.clear);
            for (int i = 0; i < groundMist.Length; i++)
            {
                var mist = groundMist[i];
                if (mist == null) continue;
                if (strength < 0.05f)
                {
                    mist.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    continue;
                }
                var main = mist.main;
                var c = _mistColours[i];
                main.startColor = new Color(c.r, c.g, c.b, c.a * strength);
                if (!mist.isPlaying) mist.Play(true);
            }
        }

        private void SetSheet(Renderer sheet, bool wet, float intensity)
        {
            if (sheet == null) return;
            sheet.enabled = wet;
            _rainBlock ??= new MaterialPropertyBlock();
            sheet.GetPropertyBlock(_rainBlock);
            _rainBlock.SetFloat(IntensityId, intensity);
            sheet.SetPropertyBlock(_rainBlock);
        }

        /// <summary>
        /// Edit-mode preview for the review shots: shows the rain sheet and ripples for <paramref name="weather"/> round
        /// the camera without touching the fog, the ground or the cars. Pass <see cref="Weather.Dry"/> to clear it.
        /// </summary>
        public void PreviewRain(Weather weather, Vector3 cameraPosition)
        {
            Current = weather;
            ApplyRainExtras(weather);
            Changed?.Invoke(weather);
            if (weather == Weather.Dry) return;
            for (int i = 0; i < 30; i++) Advance(cameraPosition, 1f / 30f);
            Debug.Log($"[BorderCheck] Rain preview: {weather}, {(ripples != null ? ripples.particleCount : 0)} ripples");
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
                bool glossMap = copy.Key.IsKeywordEnabled("_METALLICSPECGLOSSMAP");
                copy.Value.SetFloat(SmoothnessId, glossMap ? wetGlossScale[k] : wetSmoothness[k]);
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
