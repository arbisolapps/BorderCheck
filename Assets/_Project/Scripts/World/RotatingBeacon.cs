using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Lightweight rotating amber warning beacon on barrier housings / canopy corner.
    /// Uses zero extra dynamic lights on Low tier; spins its emissive reflector cleanly.
    /// </summary>
    public class RotatingBeacon : MonoBehaviour
    {
        [SerializeField] private Transform spinner;
        [SerializeField] private float degreesPerSecond = 210f;

        private void Update()
        {
            if (spinner != null)
                spinner.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
