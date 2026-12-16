using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Slowly sweeps the watchtower searchlight left and right around its starting heading, with a short pause at each end.
    /// </summary>
    public class SearchlightSweep : MonoBehaviour
    {
        [SerializeField] private float sweepDegrees = 35f;
        [SerializeField] private float secondsPerSweep = 9f;

        private Quaternion _baseRot;

        private void Awake()
        {
            _baseRot = transform.localRotation;
        }

        private void Update()
        {
            // Smoothstep of a triangle wave gives an ease-out at each end, like a hand-turned lamp.
            float phase = Mathf.PingPong(Time.time / secondsPerSweep, 1f);
            float eased = phase * phase * (3f - 2f * phase);
            float yaw = Mathf.Lerp(-sweepDegrees, sweepDegrees, eased);
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * _baseRot;
        }
    }
}
