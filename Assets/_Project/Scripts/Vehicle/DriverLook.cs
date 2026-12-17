using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>Turns a Humanoid driver's head toward a point through the Animator's look-at IK.</summary>
    [RequireComponent(typeof(Animator))]
    public class DriverLook : MonoBehaviour
    {
        /// <summary>Where to look; null eases the head back to the road.</summary>
        public Vector3? Target;

        private Animator _animator;
        private float _weight;
        private Vector3 _last;

        private void Awake() => _animator = GetComponent<Animator>();

        private void OnAnimatorIK(int layer)
        {
            float goal = Target.HasValue ? 1f : 0f;
            _weight = Mathf.MoveTowards(_weight, goal, Time.deltaTime / MotionTokens.DriverGlance);
            if (Target.HasValue) _last = Target.Value;
            if (_weight <= 0f) return;
            // Mostly head and neck, a little body; clamped so the driver never twists past the door pillar.
            _animator.SetLookAtWeight(_weight * 0.85f, 0.1f, 0.7f, 0.4f, 0.6f);
            _animator.SetLookAtPosition(_last);
        }
    }
}
