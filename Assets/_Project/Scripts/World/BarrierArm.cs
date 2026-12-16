using System;
using UnityEngine;

namespace BorderCheck.World
{
    /// <summary>
    /// Raises and lowers the checkpoint barrier arm around its pivot with an eased swing.
    /// </summary>
    public class BarrierArm : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private Vector3 openLocalEuler = new Vector3(0f, 0f, 80f);
        [SerializeField] private float swingDuration = 1.2f;

        public bool IsOpen { get; private set; }
        public bool IsMoving => _t < 1f;
        public event Action<bool> OnMovementFinished;

        private Quaternion _closedRot;
        private Quaternion _openRot;
        private Quaternion _fromRot;
        private Quaternion _toRot;
        private float _t = 1f;

        private void Awake()
        {
            if (pivot == null) pivot = transform;
            _closedRot = pivot.localRotation;
            _openRot = _closedRot * Quaternion.Euler(openLocalEuler);
        }

        public void Open() => SwingTo(true);
        public void Close() => SwingTo(false);

        private void SwingTo(bool open)
        {
            if (IsOpen == open && !IsMoving) return;
            IsOpen = open;
            _fromRot = pivot.localRotation;
            _toRot = open ? _openRot : _closedRot;
            _t = 0f;
        }

        private void Update()
        {
            if (_t >= 1f) return;

            _t = Mathf.Min(1f, _t + Time.deltaTime / Mathf.Max(0.01f, swingDuration));
            float eased = _t * _t * (3f - 2f * _t);
            pivot.localRotation = Quaternion.Slerp(_fromRot, _toRot, eased);

            if (_t >= 1f) OnMovementFinished?.Invoke(IsOpen);
        }
    }
}
