using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Red/Green lane traffic signal mounted on the overhead Customs canopy or barrier.
    /// Automatically flips from Stop (Red) to Proceed (Green) when its paired BarrierArm opens.
    /// </summary>
    public class LaneSignalLight : MonoBehaviour
    {
        [SerializeField] private BarrierArm linkedBarrier;
        [SerializeField] private Renderer redLens;
        [SerializeField] private Renderer greenLens;
        [SerializeField] private Material redOnMaterial;
        [SerializeField] private Material greenOnMaterial;
        [SerializeField] private Material offMaterial;

        private bool _isGreen;

        private void Start()
        {
            ApplyState(linkedBarrier != null && linkedBarrier.IsOpen);
        }

        private void Update()
        {
            if (linkedBarrier == null) return;
            bool open = linkedBarrier.IsOpen;
            if (open != _isGreen) ApplyState(open);
        }

        public void ApplyState(bool green)
        {
            _isGreen = green;
            if (redLens != null) redLens.sharedMaterial = green ? offMaterial : redOnMaterial;
            if (greenLens != null) greenLens.sharedMaterial = green ? greenOnMaterial : offMaterial;
        }
    }
}
