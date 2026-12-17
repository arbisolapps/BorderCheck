using System;
using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Drives a vehicle along waypoint paths without rigidbody wheel physics. The waypoints are joined by a
    /// centripetal Catmull-Rom curve that leaves along the car's current heading; the car follows the curve by
    /// distance, faces along it, slows for bends and brakes to a stop at the end. The body pitches under
    /// acceleration and braking, rolls out of bends and settles after stopping.
    /// </summary>
    public class VehiclePathMover : MonoBehaviour
    {
        [Header("Movement Tuning")]
        [SerializeField] private float maxSpeed = 7.5f;
        [Tooltip("Pull-away rate, m/s². Renamed from 'acceleration' so the old prefab value (4.5) no longer applies.")]
        [SerializeField] private float pullAway = 2.6f;
        [Tooltip("Comfortable braking, m/s². The speed plan never needs more than this.")]
        [SerializeField] private float braking = 3.2f;
        [Tooltip("Sideways acceleration the driver accepts in a bend, m/s².")]
        [SerializeField] private float cornerGrip = 2.2f;
        [Tooltip("Slowest rolling speed before the car stops, m/s.")]
        [SerializeField] private float creepSpeed = 0.45f;

        [Header("Body Motion")]
        [SerializeField] private float pitchPerAccel = 0.45f;
        [SerializeField] private float rollPerLateral = 0.5f;
        [SerializeField] private float maxPitch = 1.0f;
        [SerializeField] private float maxRoll = 1.2f;
        [SerializeField] private float bodyStiffness = 60f;
        [SerializeField] private float bodyDamping = 9f;

        [Header("Wheels (Optional)")]
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField] private float wheelRadius = 0.35f;

        public float CurrentSpeed { get; private set; }
        public bool IsMoving { get; private set; }

        private const float SampleStep = 0.25f;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<float> _distance = new List<float>();
        private readonly List<float> _speedCap = new List<float>();
        private readonly List<float> _turn = new List<float>();
        private float _travelled;
        private int _segment;
        private float _height;
        private Action _onArrived;

        private Quaternion _heading;
        private bool _headingSet;
        private float _pitch, _pitchVel, _roll, _rollVel;
        private float _accelSmoothed;

        public void FollowPath(Transform[] waypoints, Action onArrived = null)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                onArrived?.Invoke();
                return;
            }

            CaptureHeading();
            _onArrived = onArrived;
            BuildPath(waypoints);
            if (_points.Count < 2)
            {
                Arrive();
                return;
            }
            IsMoving = true;
        }

        private void CaptureHeading()
        {
            Vector3 f = transform.forward;
            f.y = 0f;
            _heading = f.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(f.normalized, Vector3.up) : Quaternion.identity;
            _headingSet = true;
        }

        private void BuildPath(Transform[] waypoints)
        {
            _points.Clear();
            _distance.Clear();
            _speedCap.Clear();
            _turn.Clear();
            _travelled = 0f;
            _segment = 0;
            _height = transform.position.y;

            Vector3 start = Flat(transform.position);
            Vector3 forward = _heading * Vector3.forward;

            var knots = new List<Vector3> { start };
            foreach (var w in waypoints)
            {
                if (w == null) continue;
                Vector3 p = Flat(w.position);
                if ((p - knots[knots.Count - 1]).sqrMagnitude > 0.09f) knots.Add(p);
            }
            if (knots.Count < 2) return;

            // A knot a little way ahead makes the curve leave along the car's current heading, unless the first
            // waypoint is behind the car: cars never reverse, so then the curve simply turns towards it.
            Vector3 toFirst = knots[1] - start;
            if (Vector3.Dot(toFirst.normalized, forward) > 0.2f)
            {
                float lead = Mathf.Min(1.5f, toFirst.magnitude * 0.35f);
                if (lead > 0.3f) knots.Insert(1, start + forward * lead);
            }

            var ctrl = new List<Vector3>(knots.Count + 2) { start - forward };
            ctrl.AddRange(knots);
            ctrl.Add(knots[knots.Count - 1] * 2f - knots[knots.Count - 2]);

            _points.Add(start);
            for (int i = 1; i < ctrl.Count - 2; i++)
            {
                float len = Vector3.Distance(ctrl[i], ctrl[i + 1]);
                int steps = Mathf.Max(4, Mathf.CeilToInt(len / SampleStep));
                for (int k = 1; k <= steps; k++)
                    _points.Add(CentripetalCatmullRom(ctrl[i - 1], ctrl[i], ctrl[i + 1], ctrl[i + 2], k / (float)steps));
            }

            _distance.Add(0f);
            for (int i = 1; i < _points.Count; i++)
                _distance.Add(_distance[i - 1] + Vector3.Distance(_points[i - 1], _points[i]));

            // Bend speed: v = sqrt(grip * radius), measured over a couple of metres so sampling noise doesn't count.
            int n = _points.Count;
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(0, i - 4), b = Mathf.Min(n - 1, i + 4);
                float cap = maxSpeed, signedTurn = 0f;
                if (b - a >= 2)
                {
                    Vector3 d0 = _points[i] - _points[a], d1 = _points[b] - _points[i];
                    float arc = _distance[b] - _distance[a];
                    if (d0.sqrMagnitude > 1e-6f && d1.sqrMagnitude > 1e-6f && arc > 1e-3f)
                    {
                        // The two chords point along the curve at their midpoints, which lie half the arc apart.
                        float angle = Vector3.SignedAngle(d0, d1, Vector3.up) * Mathf.Deg2Rad;
                        float curvature = Mathf.Abs(angle) / (arc * 0.5f);
                        signedTurn = angle / (arc * 0.5f);
                        if (curvature > 1e-4f) cap = Mathf.Min(maxSpeed, Mathf.Sqrt(cornerGrip / curvature));
                    }
                }
                _speedCap.Add(cap);
                _turn.Add(signedTurn);
            }

            // Braking pass from the end, so every slow-down is reachable at the comfortable braking rate.
            _speedCap[n - 1] = 0f;
            for (int i = n - 2; i >= 0; i--)
            {
                float ds = _distance[i + 1] - _distance[i];
                _speedCap[i] = Mathf.Min(_speedCap[i], Mathf.Sqrt(_speedCap[i + 1] * _speedCap[i + 1] + 2f * braking * ds));
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float lateral = 0f;
            float speedBefore = CurrentSpeed;

            if (IsMoving)
            {
                float length = _distance[_distance.Count - 1];
                while (_segment < _points.Count - 2 && _distance[_segment + 1] <= _travelled) _segment++;
                float desired = Mathf.Max(SampleCap(_speedCap), creepSpeed);
                CurrentSpeed = CurrentSpeed < desired
                    ? Mathf.Min(desired, CurrentSpeed + pullAway * dt)
                    : Mathf.Max(desired, CurrentSpeed - braking * 1.6f * dt);

                float step = CurrentSpeed * dt;
                _travelled = Mathf.Min(length, _travelled + step);
                while (_segment < _points.Count - 2 && _distance[_segment + 1] <= _travelled) _segment++;

                Vector3 a = _points[_segment], b = _points[_segment + 1];
                float segLen = _distance[_segment + 1] - _distance[_segment];
                float t = segLen > 1e-5f ? (_travelled - _distance[_segment]) / segLen : 1f;
                Vector3 p = Vector3.Lerp(a, b, t);
                transform.position = new Vector3(p.x, _height, p.z);

                Vector3 tangent = b - a;
                if (tangent.sqrMagnitude > 1e-6f)
                {
                    var target = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                    _heading = Quaternion.Slerp(_heading, target, 1f - Mathf.Exp(-14f * dt));
                }
                lateral = CurrentSpeed * CurrentSpeed * SampleCap(_turn);
                SpinWheels(step);

                if (_travelled >= length - 1e-4f) Arrive();
            }

            UpdateBody(dt, (CurrentSpeed - speedBefore) / dt, lateral);
        }

        private float SampleCap(List<float> values)
        {
            int i = Mathf.Clamp(_segment, 0, values.Count - 2);
            float segLen = _distance[i + 1] - _distance[i];
            float t = segLen > 1e-5f ? Mathf.Clamp01((_travelled - _distance[i]) / segLen) : 1f;
            return Mathf.Lerp(values[i], values[i + 1], t);
        }

        private void Arrive()
        {
            IsMoving = false;
            CurrentSpeed = 0f;
            var cb = _onArrived;
            _onArrived = null;
            cb?.Invoke();
        }

        /// <summary>Nose dips under braking and lifts under power; the body leans out of bends, then settles.</summary>
        private void UpdateBody(float dt, float accel, float lateral)
        {
            _accelSmoothed = Mathf.Lerp(_accelSmoothed, accel, 1f - Mathf.Exp(-8f * dt));
            float pitchTarget = Mathf.Clamp(-_accelSmoothed * pitchPerAccel, -maxPitch, maxPitch);
            // A positive turn is to the right; a positive z roll lifts the right side (left-hand rule), so the
            // body leans out of the bend.
            float rollTarget = Mathf.Clamp(lateral * rollPerLateral, -maxRoll, maxRoll);
            Spring(ref _pitch, ref _pitchVel, pitchTarget, dt);
            Spring(ref _roll, ref _rollVel, rollTarget, dt);

            if (!_headingSet) CaptureHeading();
            if (IsMoving || Mathf.Abs(_pitch) > 0.005f || Mathf.Abs(_roll) > 0.005f
                || Mathf.Abs(_pitchVel) > 0.01f || Mathf.Abs(_rollVel) > 0.01f)
                transform.rotation = _heading * Quaternion.Euler(_pitch, 0f, _roll);
        }

        private void Spring(ref float value, ref float velocity, float target, float dt)
        {
            velocity += (target - value) * bodyStiffness * dt;
            velocity *= Mathf.Exp(-bodyDamping * dt);
            value += velocity * dt;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Centripetal Catmull-Rom (alpha 0.5) between p1 and p2: no cusps or loops on uneven spacing.</summary>
        private static Vector3 CentripetalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float t0 = 0f;
            float t1 = t0 + Mathf.Sqrt(Mathf.Max(Vector3.Distance(p0, p1), 1e-4f));
            float t2 = t1 + Mathf.Sqrt(Mathf.Max(Vector3.Distance(p1, p2), 1e-4f));
            float t3 = t2 + Mathf.Sqrt(Mathf.Max(Vector3.Distance(p2, p3), 1e-4f));
            float t = Mathf.Lerp(t1, t2, u);
            Vector3 a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            Vector3 a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            Vector3 a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
            Vector3 b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            Vector3 b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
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
