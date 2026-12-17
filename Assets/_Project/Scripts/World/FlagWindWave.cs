using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Gently waves segmented flag strips in the wind without skinned meshes or heavy cloth physics.
    /// </summary>
    public class FlagWindWave : MonoBehaviour
    {
        [SerializeField] private Transform[] segments;
        [SerializeField] private float speed = 3.4f;
        [SerializeField] private float amplitudeDegrees = 9f;
        [SerializeField] private float phaseOffset = 0.7f;

        private float _seed;

        private void Awake()
        {
            _seed = transform.position.x * 0.37f + transform.position.z * 0.19f;
        }

        private void Update()
        {
            if (segments == null) return;
            float t = Time.time * speed + _seed;
            for (int i = 0; i < segments.Length; i++)
            {
                var seg = segments[i];
                if (seg == null) continue;
                float weight = (i + 1f) / segments.Length;
                float yaw = Mathf.Sin(t - i * phaseOffset) * amplitudeDegrees * weight;
                seg.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }
    }
}
