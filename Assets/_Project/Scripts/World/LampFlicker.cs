using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Flickers a light on top of whatever brightness the mood gives it. The mood sets the intensity once per mood
    /// change; this component notices a value it did not write, takes it as the new base and keeps modulating that,
    /// so the two never fight. Fire glows unevenly all the time; a faulty lamp holds steady and drops out now and then.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LampFlicker : MonoBehaviour
    {
        public enum Style { Fire, FaultyLamp }

        [SerializeField] private Style style = Style.Fire;
        [Tooltip("Seconds between dropouts of a faulty lamp (min, max).")]
        [SerializeField] private Vector2 dropoutGap = new Vector2(3f, 10f);

        private Light _light;
        private float _base;
        private float _lastSet = float.NaN;
        private float _seed;
        private float _dropUntil;
        private float _nextDrop;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _seed = Random.value * 100f;
            _nextDrop = Time.time + Random.Range(dropoutGap.x, dropoutGap.y);
        }

        private void Update()
        {
            if (!_light.enabled) return;
            // A value this component did not write came from the mood: it becomes the base.
            if (float.IsNaN(_lastSet) || !Mathf.Approximately(_light.intensity, _lastSet)) _base = _light.intensity;
            float k = style == Style.Fire ? Fire(Time.time) : Faulty(Time.time);
            _lastSet = _base * k;
            _light.intensity = _lastSet;
        }

        private float Fire(float t)
        {
            // Two noise rates: a slow breathing of the flames and a quick crackle.
            return 0.72f + 0.18f * Mathf.PerlinNoise(t * 1.3f, _seed) + 0.1f * Mathf.PerlinNoise(t * 9f, _seed + 7f);
        }

        private float Faulty(float t)
        {
            if (t >= _nextDrop)
            {
                _dropUntil = t + Random.Range(0.08f, 0.6f);
                _nextDrop = _dropUntil + Random.Range(dropoutGap.x, dropoutGap.y);
            }
            if (t >= _dropUntil) return 1f;
            // During a dropout the lamp stutters between dim and half power.
            return Mathf.PerlinNoise(t * 35f, _seed) > 0.5f ? 0.12f : 0.55f;
        }
    }
}
