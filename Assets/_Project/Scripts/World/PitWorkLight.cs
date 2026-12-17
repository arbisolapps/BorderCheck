using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// The inspection pit's work lights: an upward lamp on the pit floor and a warm strip along the wall that light
    /// the car's underside (axles, exhaust, tank, hidden stashes). Level 0 is a dim, working light; each hangar
    /// upgrade level brightens it.
    /// </summary>
    public class PitWorkLight : MonoBehaviour
    {
        [SerializeField] private Light[] lamps;
        [Tooltip("Extra brightness per upgrade level, as a share of the level-0 intensity.")]
        [SerializeField] private float perLevel = 0.45f;
        [SerializeField] private int maxLevel = 3;

        private float[] _baseIntensity;

        public int Level { get; private set; }

        private void Awake()
        {
            _baseIntensity = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) _baseIntensity[i] = lamps[i] != null ? lamps[i].intensity : 0f;
        }

        /// <summary>Sets the hangar upgrade level (0 = no upgrades).</summary>
        public void SetLevel(int level)
        {
            Level = Mathf.Clamp(level, 0, maxLevel);
            for (int i = 0; i < lamps.Length; i++)
                if (lamps[i] != null) lamps[i].intensity = _baseIntensity[i] * (1f + perLevel * Level);
        }
    }
}
