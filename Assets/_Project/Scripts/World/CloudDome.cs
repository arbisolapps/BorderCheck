using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// The cloud layer over the skybox (visual pass D5): tints, thickens and speeds up the two scrolling cloud layers of
    /// the dome from the time of day and the weather's overcast amount, and brightens them for a lightning flash.
    /// <see cref="ShiftAtmosphereController"/> calls it whenever the mood or the weather changes, in play and in the
    /// edit-mode review shots. Values go through a <see cref="MaterialPropertyBlock"/>, so the material asset never
    /// changes. Low-tier phones draw one layer. The dome follows the camera in its shader, so nothing runs per frame.
    /// </summary>
    public class CloudDome : MonoBehaviour
    {
        [SerializeField] private Renderer dome;

        [Header("Weather")]
        [Tooltip("Overcast amount at which the sky is fully closed (drizzle is 0.6, rain 1).")]
        [SerializeField] private float fullCoverAt = 0.6f;
        [Tooltip("How far full overcast moves the lit cloud colour towards the thick-cloud colour.")]
        [SerializeField] private float overcastDarken = 0.55f;
        [Tooltip("How much full overcast darkens the thick-cloud colour itself.")]
        [SerializeField] private float overcastShadeCut = 0.25f;
        [Tooltip("Cloud speed under full overcast, as a multiple of the mood's speed.")]
        [SerializeField] private float overcastSpeedUp = 1.6f;

        private static readonly int LitColorId = Shader.PropertyToID("_LitColor");
        private static readonly int ShadeColorId = Shader.PropertyToID("_ShadeColor");
        private static readonly int CoverId = Shader.PropertyToID("_Cover");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int WindId = Shader.PropertyToID("_Wind");
        private static readonly int LayerTwoId = Shader.PropertyToID("_LayerTwo");
        private static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        // Wind directions of the two layers (deck units, normalised below); the finer layer drifts a little across the
        // first and faster, so the two never move as one sheet.
        private static readonly Vector2 WindOne = new Vector2(0.92f, 0.39f).normalized;
        private static readonly Vector2 WindTwo = new Vector2(0.97f, -0.24f).normalized;
        private const float LayerTwoSpeed = 1.7f;

        private MaterialPropertyBlock _block;
        private ShiftMood _mood = ShiftMood.GoldenHour;
        private float _overcast;
        private bool _goldenSunVariant;
        private float _flash;

        /// <summary>One mood's clouds in a dry sky. Colours are gamma, like the mood table's.</summary>
        public readonly struct CloudLook
        {
            public readonly Color Lit, Shade;
            public readonly float Cover, Speed, Opacity, SunGlow;

            public CloudLook(Color lit, Color shade, float cover, float speed, float opacity, float sunGlow)
            {
                Lit = lit; Shade = shade; Cover = cover; Speed = speed; Opacity = opacity; SunGlow = sunGlow;
            }
        }

        /// <summary>
        /// The dry clouds of each mood: starting values, to be tuned on the Pixel against the fixed views. Each mood keeps
        /// its clouds a little brighter than its sky at the zenith (night included), so the shapes read in every mood.
        /// </summary>
        public static CloudLook LookFor(ShiftMood mood, bool goldenSunVariant) => mood switch
        {
            // Fair-weather morning: scattered white cloud with grey undersides.
            ShiftMood.Morning => new CloudLook(Hex("#EDEFF1"), Hex("#A3ACB7"), 0.42f, 0.0040f, 0.92f, 0.10f),
            // GoldenHour variant (D8, not approved): low warm sun lighting broken cloud from the side.
            ShiftMood.GoldenHour when goldenSunVariant => new CloudLook(Hex("#F0D3B4"), Hex("#8C7F78"), 0.46f, 0.0035f, 0.92f, 0.25f),
            // Approved GoldenHour: a grey overcast day, more cloud, warmth only where the sun catches thin edges.
            ShiftMood.GoldenHour => new CloudLook(Hex("#C8C3BD"), Hex("#84817E"), 0.62f, 0.0035f, 0.90f, 0.14f),
            ShiftMood.Dusk => new CloudLook(Hex("#56688A"), Hex("#26324A"), 0.55f, 0.0045f, 0.85f, 0.08f),
            _ => new CloudLook(Hex("#35435B"), Hex("#121A27"), 0.60f, 0.0060f, 0.85f, 0.05f),
        };

        /// <summary>
        /// Shows <paramref name="mood"/>'s clouds under <paramref name="overcast"/> (0 dry, 0.6 drizzle, 1 rain): wet
        /// weather closes the sky, darkens the clouds and moves them faster. Applies to all four moods.
        /// </summary>
        public void Apply(ShiftMood mood, float overcast, bool goldenSunVariant)
        {
            _mood = mood;
            _overcast = Mathf.Clamp01(overcast);
            _goldenSunVariant = goldenSunVariant;
            // A new mood or weather stops any lightning mid-flash (the sun is reset with it), so the flash ends here too.
            _flash = 0f;
            Push();
        }

        /// <summary>Lightning: 0 is normal, 1 doubles the clouds' brightness.</summary>
        public void SetFlash(float flash)
        {
            _flash = Mathf.Max(0f, flash);
            Push();
        }

        private void Push()
        {
            if (dome == null) return;
            var look = LookFor(_mood, _goldenSunVariant);
            float cover = Mathf.Lerp(look.Cover, 1f, Mathf.Clamp01(_overcast / fullCoverAt));
            Color shade = look.Shade * (1f - overcastShadeCut * _overcast);
            shade.a = 1f;
            Color lit = Color.Lerp(look.Lit, shade, overcastDarken * _overcast);
            float speed = look.Speed * Mathf.Lerp(1f, overcastSpeedUp, _overcast);
            var two = WindTwo * (speed * LayerTwoSpeed);

            _block ??= new MaterialPropertyBlock();
            dome.GetPropertyBlock(_block);
            _block.SetColor(LitColorId, lit);
            _block.SetColor(ShadeColorId, shade);
            _block.SetFloat(CoverId, cover);
            _block.SetFloat(OpacityId, look.Opacity);
            _block.SetVector(WindId, new Vector4(WindOne.x * speed, WindOne.y * speed, two.x, two.y));
            // Low-tier phones draw one layer (D5); DeviceQuality has set the tier in its Awake, which runs first.
            _block.SetFloat(LayerTwoId, DeviceQuality.Current == QualityTier.Low ? 0f : 1f);
            _block.SetFloat(SunGlowId, look.SunGlow);
            _block.SetFloat(FlashId, _flash);
            dome.SetPropertyBlock(_block);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
