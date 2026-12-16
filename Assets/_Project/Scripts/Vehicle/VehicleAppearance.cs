using System;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Gives each spawned vehicle a random faded paint colour without creating material instances.
    /// Imported vehicles paint only their body-paint material slots; glass, trim and tyres keep their own look.
    /// </summary>
    public class VehicleAppearance : MonoBehaviour
    {
        /// <summary>One material slot (submesh) of a renderer that carries body paint.</summary>
        [Serializable]
        public struct PaintSlot
        {
            public Renderer renderer;
            public int materialIndex;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Body-paint material slots of imported vehicles. Only these slots are tinted.")]
        [SerializeField] private PaintSlot[] paintSlots;

        [Tooltip("Whole-renderer tint, used by the simple placeholder vehicle.")]
        [SerializeField] private Renderer[] paintedRenderers;

        [SerializeField] private Color[] paintPalette =
        {
            new Color(0.31f, 0.39f, 0.47f), // faded blue
            new Color(0.55f, 0.53f, 0.47f), // dusty beige
            new Color(0.42f, 0.16f, 0.14f), // oxblood
            new Color(0.33f, 0.40f, 0.30f), // army-surplus green
            new Color(0.62f, 0.62f, 0.60f), // tired white
            new Color(0.48f, 0.36f, 0.20f), // rust brown
            new Color(0.27f, 0.41f, 0.41f), // sun-bleached teal
            new Color(0.64f, 0.56f, 0.30f), // faded mustard
            new Color(0.50f, 0.52f, 0.55f), // dull silver-grey
            new Color(0.36f, 0.27f, 0.33f), // dusty plum
        };

        [Header("Mud (smuggler-track clue)")]
        [SerializeField] private GameObject mudLayer;
        [SerializeField, Range(0f, 1f)] private float muddyChance = 0.3f;

        public Color Paint { get; private set; }

        /// <summary>True when the vehicle shows mud from the forest track. A soft clue, never proof.</summary>
        public bool IsMuddy { get; private set; }

        private void Awake()
        {
            IsMuddy = UnityEngine.Random.value < muddyChance;
            if (mudLayer != null) mudLayer.SetActive(IsMuddy);

            if (paintPalette == null || paintPalette.Length == 0) return;
            Paint = paintPalette[UnityEngine.Random.Range(0, paintPalette.Length)];

            var block = new MaterialPropertyBlock();

            if (paintSlots != null)
            {
                foreach (var slot in paintSlots)
                {
                    if (slot.renderer == null) continue;
                    int count = slot.renderer.sharedMaterials.Length;
                    if (slot.materialIndex < 0 || slot.materialIndex >= count) continue;
                    slot.renderer.GetPropertyBlock(block, slot.materialIndex);
                    block.SetColor(BaseColorId, Paint);
                    slot.renderer.SetPropertyBlock(block, slot.materialIndex);
                }
            }

            if (paintedRenderers != null)
            {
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
}
