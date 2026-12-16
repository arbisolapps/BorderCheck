using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Gives each spawned vehicle a random faded paint colour without creating material instances.
    /// </summary>
    public class VehicleAppearance : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer[] paintedRenderers;
        [SerializeField] private Color[] paintPalette =
        {
            new Color(0.31f, 0.39f, 0.47f), // faded blue
            new Color(0.55f, 0.53f, 0.47f), // dusty beige
            new Color(0.42f, 0.16f, 0.14f), // oxblood
            new Color(0.33f, 0.40f, 0.30f), // army-surplus green
            new Color(0.62f, 0.62f, 0.60f), // tired white
            new Color(0.48f, 0.36f, 0.20f), // rust brown
        };

        [Header("Mud (smuggler-track clue)")]
        [SerializeField] private GameObject mudLayer;
        [SerializeField, Range(0f, 1f)] private float muddyChance = 0.3f;

        public Color Paint { get; private set; }

        /// <summary>True when the vehicle shows mud from the forest track. A soft clue, never proof.</summary>
        public bool IsMuddy { get; private set; }

        private void Awake()
        {
            IsMuddy = Random.value < muddyChance;
            if (mudLayer != null) mudLayer.SetActive(IsMuddy);

            if (paintPalette == null || paintPalette.Length == 0) return;
            Paint = paintPalette[Random.Range(0, paintPalette.Length)];

            var block = new MaterialPropertyBlock();
            foreach (var r in paintedRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Paint);
                r.SetPropertyBlock(block);
            }
        }
    }
}
