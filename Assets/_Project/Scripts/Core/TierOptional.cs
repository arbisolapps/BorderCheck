using UnityEngine;

namespace BorderCheck.Core
{
    /// <summary>
    /// Marks a purely cosmetic object (light shafts, grass, extra lights) that is switched off on devices below
    /// <see cref="minimumTier"/>. Gameplay objects must never carry this.
    /// </summary>
    public class TierOptional : MonoBehaviour
    {
        [SerializeField] private QualityTier minimumTier = QualityTier.Medium;

        public QualityTier MinimumTier
        {
            get => minimumTier;
            set => minimumTier = value;
        }
    }
}
