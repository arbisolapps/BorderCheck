using System;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Moves a vehicle smoothly along waypoint paths (Arrive -> Booth, LetIn -> Exit, TurnAway -> Reverse/Loop)
    /// without expensive rigidbody wheel physics.
    /// </summary>
    public class VehiclePathMover : MonoBehaviour
    {
        [Header("Movement Tuning")]
        [SerializeField] private float maxSpeed = 7.5f;
        [SerializeField] private float acceleration = 4.5f;
        [SerializeField] private float brakingDistance = 4.0f;
        [SerializeField] private float turnSpeed = 5.0f;

        [Header("Wheels (Optional)")]
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField] private float wheelRadius = 0.35f;

        public float CurrentSpeed { get; private set; }
        public bool IsMoving { get; private set; }

        private Transform[] _activePath;
        private int _waypointIndex;
        private Action _onArrived;

        public void FollowPath(Transform[] waypoints, Action onArrived = null)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                onArrived?.Invoke();
                return;
            }

            _activePath = waypoints;
            _waypointIndex = 0;
            _onArrived = onArrived;
            IsMoving = true;
        }

        private void Update()
        {
            if (!IsMoving || _activePath == null) return;

            Transform target = _activePath[_waypointIndex];
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            bool isLast = _waypointIndex >= _activePath.Length - 1;
            float desiredSpeed = maxSpeed;
            if (isLast && dist < brakingDistance)
            {
                desiredSpeed = Mathf.Lerp(0.4f, maxSpeed, dist / brakingDistance);
            }

            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, desiredSpeed, acceleration * Time.deltaTime);

            if (dist > 0.05f)
            {
                Vector3 dir = toTarget / dist;
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
                transform.position += dir * (CurrentSpeed * Time.deltaTime);
                SpinWheels(CurrentSpeed * Time.deltaTime);
            }

            float reachThreshold = isLast ? 0.15f : 0.8f;
            if (dist <= reachThreshold)
            {
                _waypointIndex++;
                if (_waypointIndex >= _activePath.Length)
                {
                    IsMoving = false;
                    CurrentSpeed = 0f;
                    var cb = _onArrived;
                    _onArrived = null;
                    cb?.Invoke();
                }
            }
        }

        private void SpinWheels(float distanceMoved)
        {
            if (wheelMeshes == null || wheelRadius <= 0.01f) return;
            float deg = (distanceMoved / (2f * Mathf.PI * wheelRadius)) * 360f;
            foreach (var wheel in wheelMeshes)
            {
                if (wheel != null) wheel.Rotate(Vector3.right, deg, Space.Self);
            }
        }
    }
}
