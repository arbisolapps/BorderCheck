using System.Collections;
using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Winds the driver's door glass down into the door when the car stops at the booth, so the officer talks to
    /// the driver through an open window. Only on models whose driver glass is its own part.
    /// </summary>
    public class DriverWindowGlass : MonoBehaviour
    {
        [SerializeField] private Transform glass;
        [Tooltip("How far the glass sinks, in the car's up direction, in metres.")]
        [SerializeField] private float drop = 0.4f;

        private Vector3 _closedLocal;
        private bool _ready;

        public bool IsDown { get; private set; }

        /// <summary>Editor setup: the glass part and how far it sinks (90% of its own height).</summary>
        public void Configure(Transform driverGlass)
        {
            glass = driverGlass;
            var renderers = driverGlass.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            drop = b.size.y * 0.9f;
        }

        private void Awake()
        {
            if (glass == null) return;
            _closedLocal = glass.localPosition;
            _ready = true;
        }

        public void RollDown()
        {
            if (!_ready || IsDown) return;
            IsDown = true;
            StopAllCoroutines();
            StartCoroutine(Roll(1f));
        }

        public void RollUp()
        {
            if (!_ready || !IsDown) return;
            IsDown = false;
            StopAllCoroutines();
            StartCoroutine(Roll(0f));
        }

        private IEnumerator Roll(float to)
        {
            var parent = glass.parent;
            var open = _closedLocal + (parent != null ? parent.InverseTransformVector(-transform.up * drop) : -transform.up * drop);
            var from = glass.localPosition;
            var target = Vector3.Lerp(_closedLocal, open, to);
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / MotionTokens.WindowRoll);
                glass.localPosition = Vector3.Lerp(from, target, MotionTokens.EaseInOutCubic(t));
                yield return null;
            }
        }
    }
}
