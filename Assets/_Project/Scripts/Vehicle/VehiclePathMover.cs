using System;
using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Drives a vehicle along waypoint paths without rigidbody wheel physics. The waypoints are joined by a
    /// centripetal Catmull-Rom curve that leaves along the car's current heading; the car slows for bends and brakes
    /// to a stop at the end. It steers like a car rather than sliding round its middle: the rear axle runs along the
    /// curve and the body always points along it there, so the rear tyres only ever roll straight ahead, while the
    /// front of the car swings out round the bend and the front wheels turn to the angle the bend needs. Where a path
    /// ends straight for at least the rear overhang of the axle, the car stops square on its last waypoint. The body
    /// pitches under acceleration and braking, rolls out of bends and settles after stopping; the wheels and the ground
    /// shadow stay flat on the road. A standing car shakes very slightly with its engine running. A moving car holds
    /// while the officer stands in the stretch its body is about to sweep.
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
        [Tooltip("Degrees of pitch per m/s² of acceleration. The body tilts on its own; the wheels stay on the road.")]
        [SerializeField] private float pitchPerAccel = 0.45f;
        [Tooltip("Degrees of roll per m/s² of sideways acceleration.")]
        [SerializeField] private float rollPerLateral = 0.5f;
        [Tooltip("Kept small: a low, planted body rather than a boat on springs (plan D10: 1.5 at most).")]
        [SerializeField] private float maxPitch = 1.5f;
        [SerializeField] private float maxRoll = 1.5f;
        [SerializeField] private float bodyStiffness = 60f;
        [Tooltip("Lower than critical, so the nose settles back once after a stop.")]
        [SerializeField] private float bodyDamping = 7f;
        [Tooltip("Engine shake of a standing car, degrees.")]
        [SerializeField] private float idleShake = 0.05f;

        [Header("Officer")]
        [Tooltip("Stretch ahead, beyond the stopping distance, that must be free of the officer before the car moves on, m.")]
        [SerializeField] private float lookAhead = 3f;
        [Tooltip("The officer's body radius plus a little room, m.")]
        [SerializeField] private float officerRoom = 0.45f;

        [Header("Wheels (Optional)")]
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField] private float wheelRadius = 0.35f;
        [Tooltip("Largest front-wheel angle shown, degrees. The U-turn out of the pit to the impound needs about 45 on a " +
                 "saloon and 52 on the GAZ (the yard is boxed in by the staff trailer and a power pole); below that the " +
                 "wheels would lag the turn and the front would look to slide.")]
        [SerializeField] private float maxSteer = 52f;

        public float CurrentSpeed { get; private set; }
        public bool IsMoving { get; private set; }
        /// <summary>Smoothed acceleration along the path, m/s² (negative while slowing).</summary>
        public float Acceleration => _accelSmoothed;
        /// <summary>A standing car with its engine running shakes; impounded cars have theirs off.</summary>
        public bool EngineRunning { get; set; } = true;
        /// <summary>True while the car holds for the officer in its way.</summary>
        public bool HoldingForOfficer { get; private set; }

        /// <summary>The officer on foot, whom moving cars wait for. Set by the officer's own motor.</summary>
        public static Transform Officer { get; set; }

        private const float SampleStep = 0.25f;
        /// <summary>Distance over which a car whose pose is off the path's start eases onto it, m.</summary>
        private const float StartBlend = 3f;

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

        // Axle positions along the car (local z), from the wheel pivots.
        private float _frontAxleZ = 1.3f, _rearAxleZ = -1.3f;
        // How far the car's real pose was from the path's start pose (position, and yaw in degrees), blended away
        // over StartBlend.
        private Vector3 _startOffset;
        private float _startTurn;
        // Lead-in: over the first _leadLength metres the rear axle runs on a curve that leaves from where it really is,
        // along the car's real heading, and joins the path tangentially, so a car that starts a few degrees off its
        // path steers onto it instead of turning on the spot. Used when the car is within LeadInMaxTurn of the path.
        private bool _leadIn;
        private float _leadLength;
        private Vector3 _leadP0, _leadT0, _leadP1, _leadT1;
        private const float LeadInMaxTurn = 60f;
        // Near the end of a path that stops, a car pulls up beside the officer: it holds only for someone standing
        // where its body will be (plus their own girth), not within the full officerRoom margin used on the way.
        private const float HoldEndApproach = 1.5f, OfficerGirth = 0.25f;
        private float _steer, _steerTarget, _steerNeeded, _spin;
        private bool[] _frontWheel;
        private Quaternion[] _wheelRest;
        private Vector3[] _wheelRestPos;
        private Transform _groundShadow;
        private Vector3 _shadowRestPos;
        private Quaternion _shadowRestRot;
        private float _halfWidth = 0.9f, _frontReach = 2.4f, _rearReach = -2.4f;
        private bool _stopAtEnd = true;
        private float _holdTime;
        private bool _holdLogged;
        private float _shakeSeed;
        // Per-drive measurements, logged on arrival (one line per path; see LogDrive).
        private string _pathName;
        private float _maxSlip, _maxSteerNeeded, _minRadius;
        private Vector3 _lastRear;
        private bool _hasLastRear;

        private void Awake()
        {
            _shakeSeed = UnityEngine.Random.value * 100f;
            _groundShadow = transform.Find("ContactShadow");
            if (_groundShadow != null)
            {
                _shadowRestPos = _groundShadow.localPosition;
                _shadowRestRot = _groundShadow.localRotation;
            }
            MeasureBody();
            if (wheelMeshes == null) return;
            float front = float.MinValue, rear = float.MaxValue;
            foreach (var w in wheelMeshes)
            {
                if (w == null) continue;
                float z = transform.InverseTransformPoint(w.position).z;
                front = Mathf.Max(front, z);
                rear = Mathf.Min(rear, z);
            }
            if (front - rear > 0.5f)
            {
                _frontAxleZ = front;
                _rearAxleZ = rear;
            }
            _frontWheel = new bool[wheelMeshes.Length];
            _wheelRest = new Quaternion[wheelMeshes.Length];
            _wheelRestPos = new Vector3[wheelMeshes.Length];
            for (int i = 0; i < wheelMeshes.Length; i++)
            {
                if (wheelMeshes[i] == null) continue;
                _frontWheel[i] = transform.InverseTransformPoint(wheelMeshes[i].position).z > (_frontAxleZ + _rearAxleZ) * 0.5f;
                _wheelRest[i] = wheelMeshes[i].localRotation;
                _wheelRestPos[i] = wheelMeshes[i].localPosition;
            }
        }

        /// <summary>The body's footprint in the car's own frame, from the prefab's body collider (the renderers would
        /// take in the headlight beams). Without one the defaults, a mid-size saloon, stay.</summary>
        private void MeasureBody()
        {
            var holder = transform.Find("BodyCollider");
            if (holder == null || !holder.TryGetComponent<BoxCollider>(out var box)) return;
            Vector3 centre = holder.localPosition + holder.localRotation * box.center;
            _halfWidth = box.size.x * 0.5f;
            _frontReach = centre.z + box.size.z * 0.5f;
            _rearReach = centre.z - box.size.z * 0.5f;
        }

        /// <summary>Drives along <paramref name="waypoints"/>. With <paramref name="stopAtEnd"/> false the car arrives
        /// still rolling at the speed the end of the path allows, for a path that hands straight over to the next.</summary>
        public void FollowPath(Transform[] waypoints, Action onArrived = null, bool stopAtEnd = true)
        {
            _stopAtEnd = stopAtEnd;
            if (waypoints == null || waypoints.Length == 0)
            {
                onArrived?.Invoke();
                return;
            }

            CaptureHeading();
            _onArrived = onArrived;
            _pathName = waypoints[waypoints.Length - 1] != null ? waypoints[waypoints.Length - 1].name : "?";
            _maxSlip = 0f;
            _maxSteerNeeded = 0f;
            _minRadius = float.PositiveInfinity;
            _hasLastRear = false;
            BuildPath(waypoints);
            if (_points.Count < 2)
            {
                Arrive();
                return;
            }
            // Start from where the car really is: any gap to the path's own start pose eases away instead of jumping.
            _startOffset = Vector3.zero;
            _startTurn = 0f;
            _leadIn = false;
            Vector3 carForward = _heading * Vector3.forward;
            PoseAt(0f, out Vector3 origin, out Quaternion heading, out _);
            _startOffset = Flat(transform.position) - origin;
            _startTurn = Vector3.SignedAngle(heading * Vector3.forward, carForward, Vector3.up);
            if (Mathf.Abs(_startTurn) <= LeadInMaxTurn)
            {
                // Short paths end their lead-in at the end point, so the car still stops exactly on the waypoint.
                _leadLength = Mathf.Min(StartBlend, _distance[_distance.Count - 1]);
                if (_leadLength > 0.05f)
                {
                    _leadP0 = Flat(transform.position) + carForward * _rearAxleZ;
                    _leadT0 = carForward * _leadLength;
                    _leadP1 = PathPoint(_leadLength + _rearAxleZ);
                    _leadT1 = Direction(_leadLength + _rearAxleZ) * _leadLength;
                    _leadIn = true;
                    _startOffset = Vector3.zero;
                    _startTurn = 0f;
                }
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

            // Braking pass from the end, so every slow-down is reachable at the comfortable braking rate. A path that
            // hands over to the next keeps its bend speed at the end instead of braking to a stop.
            if (_stopAtEnd) _speedCap[n - 1] = 0f;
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
                UpdateHold(dt);
                if (HoldingForOfficer) desired = 0f;
                CurrentSpeed = CurrentSpeed < desired
                    ? Mathf.Min(desired, CurrentSpeed + pullAway * dt)
                    : Mathf.Max(desired, CurrentSpeed - braking * 1.6f * dt);

                float step = CurrentSpeed * dt;
                if (step <= 0f)
                {
                    UpdateBody(dt, (CurrentSpeed - speedBefore) / dt, 0f);
                    return;
                }
                _travelled = Mathf.Min(length, _travelled + step);
                while (_segment < _points.Count - 2 && _distance[_segment + 1] <= _travelled) _segment++;
                Vector3 headingBefore = _heading * Vector3.forward;
                PoseAt(_travelled, out Vector3 origin, out _heading, out float curvature);
                transform.position = new Vector3(origin.x, _height, origin.z);
                // Front wheels at the angle a car of this wheelbase needs for the bend its rear axle is on.
                _steerNeeded = Mathf.Atan((_frontAxleZ - _rearAxleZ) * curvature) * Mathf.Rad2Deg;
                _steerTarget = Mathf.Clamp(_steerNeeded, -maxSteer, maxSteer);

                // Sideways acceleration from the car's real turn rate, for the body roll.
                float yawRate = Vector3.SignedAngle(headingBefore, _heading * Vector3.forward, Vector3.up) * Mathf.Deg2Rad / dt;
                lateral = CurrentSpeed * yawRate;
                _steer = Mathf.Lerp(_steer, _steerTarget, 1f - Mathf.Exp(-12f * dt));
                UpdateWheels(step);

                if (_travelled >= length - 1e-4f) Arrive();
            }

            UpdateBody(dt, (CurrentSpeed - speedBefore) / dt, lateral);
            if (IsMoving) Measure(dt);
        }

        /// <summary>
        /// Records how the car drives this path: the rear wheels' sideways slip (a real car's rear axle has almost
        /// none), the tightest bend and the front-wheel angle it needs.
        /// </summary>
        private void Measure(float dt)
        {
            Vector3 forward = Flat(_heading * Vector3.forward).normalized;
            Vector3 rear = Flat(transform.position) + forward * _rearAxleZ;
            if (_hasLastRear && CurrentSpeed > 0.5f)
            {
                Vector3 v = (rear - _lastRear) / dt;
                if (v.sqrMagnitude > 0.25f) _maxSlip = Mathf.Max(_maxSlip, Vector3.Angle(forward, v));
            }
            _lastRear = rear;
            _hasLastRear = true;

            float curvature = Mathf.Abs(SampleCap(_turn));
            if (curvature > 1e-4f) _minRadius = Mathf.Min(_minRadius, 1f / curvature);
            _maxSteerNeeded = Mathf.Max(_maxSteerNeeded, Mathf.Abs(_steerNeeded));
        }

        private void LogDrive()
        {
            float yaw = _heading.eulerAngles.y;
            Debug.Log($"[Drive] {name} -> {_pathName}: {(_distance.Count > 0 ? _distance[_distance.Count - 1] : 0f):F1} m, " +
                      $"min radius {(float.IsInfinity(_minRadius) ? 0f : _minRadius):F1} m, rear slip {_maxSlip:F0} deg, " +
                      $"steer needed {_maxSteerNeeded:F0} deg, stop ({transform.position.x:F2}, {transform.position.z:F2}) yaw {yaw:F1}");
        }

        /// <summary>
        /// The car's pose with its origin <paramref name="s"/> metres along: the rear axle on the curve, the body along
        /// the curve's direction there, the origin ahead of the rear axle by its offset. Also the curve's signed
        /// curvature at the rear axle (1/m, positive turning right), which sets the front-wheel angle.
        /// </summary>
        private void PoseAt(float s, out Vector3 origin, out Quaternion heading, out float curvature)
        {
            Vector3 rear = RearTrack(s);
            Vector3 along = RearDirection(s);
            heading = Quaternion.LookRotation(along, Vector3.up);
            curvature = Vector3.SignedAngle(RearDirection(s - 0.5f), RearDirection(s + 0.5f), Vector3.up) * Mathf.Deg2Rad;
            float blend = _leadIn ? 0f : 1f - Mathf.SmoothStep(0f, 1f, s / StartBlend);
            if (blend > 0f)
            {
                heading = Quaternion.Euler(0f, _startTurn * blend, 0f) * heading;
                curvature *= 1f - blend;
            }
            origin = rear - (heading * Vector3.forward) * _rearAxleZ + _startOffset * blend;
        }

        /// <summary>The rear axle's point when the car's origin is <paramref name="s"/> metres along: the lead-in curve
        /// first, if there is one, then the path.</summary>
        private Vector3 RearTrack(float s)
        {
            if (!_leadIn || s >= _leadLength) return PathPoint(s + _rearAxleZ);
            if (s <= 0f) return _leadP0 + _leadT0.normalized * s;
            // Cubic Hermite from the real rear axle (along the car's heading) to the path (along its direction).
            float t = s / _leadLength, t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * _leadP0 + (t3 - 2f * t2 + t) * _leadT0
                 + (-2f * t3 + 3f * t2) * _leadP1 + (t3 - t2) * _leadT1;
        }

        private Vector3 RearDirection(float s)
        {
            Vector3 d = RearTrack(s + 0.15f) - RearTrack(s - 0.15f);
            return d.sqrMagnitude > 1e-8f ? d.normalized : _heading * Vector3.forward;
        }

        /// <summary>The path's direction at <paramref name="s"/>, over a short chord so sampling noise doesn't show.</summary>
        private Vector3 Direction(float s)
        {
            Vector3 d = PathPoint(s + 0.15f) - PathPoint(s - 0.15f);
            return d.sqrMagnitude > 1e-8f ? d.normalized : _heading * Vector3.forward;
        }

        /// <summary>The path's point <paramref name="s"/> metres along it, continuing straight past both ends.</summary>
        private Vector3 PathPoint(float s)
        {
            int n = _points.Count;
            float length = _distance[n - 1];
            if (s >= length)
            {
                Vector3 end = _points[n - 1] - _points[n - 2];
                return _points[n - 1] + (end.sqrMagnitude > 1e-8f ? end.normalized : _heading * Vector3.forward) * (s - length);
            }
            if (s <= 0f)
            {
                // Behind the start: straight back along the first stretch (the curve leaves along the car's heading).
                Vector3 first = _points[1] - _points[0];
                return _points[0] + (first.sqrMagnitude > 1e-8f ? first.normalized : _heading * Vector3.forward) * s;
            }
            int i = _distance.BinarySearch(s);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, n - 2);
            float seg = _distance[i + 1] - _distance[i];
            return Vector3.Lerp(_points[i], _points[i + 1], seg > 1e-6f ? (s - _distance[i]) / seg : 0f);
        }

        private float SampleCap(List<float> values)
        {
            int i = Mathf.Clamp(_segment, 0, values.Count - 2);
            float segLen = _distance[i + 1] - _distance[i];
            float t = segLen > 1e-5f ? Mathf.Clamp01((_travelled - _distance[i]) / segLen) : 1f;
            return Mathf.Lerp(values[i], values[i + 1], t);
        }

        /// <summary>
        /// Holds the car while the officer stands where its body will be over the next stretch (its stopping distance
        /// plus <see cref="lookAhead"/>), and lets it go once clear. Logs a hold that passes 10 s.
        /// </summary>
        private void UpdateHold(float dt)
        {
            bool blocked = false;
            if (Officer != null && Officer.gameObject.activeInHierarchy)
            {
                Vector3 p = Flat(Officer.position);
                // Only the corridor ahead of the nose counts: an officer beside the door or behind the boot (talking
                // to the driver, watching the car go) never stops it, as a driver would simply pull away.
                PoseAt(_travelled, out Vector3 nowOrigin, out Quaternion nowHeading, out _);
                bool ahead = (Quaternion.Inverse(nowHeading) * (p - nowOrigin)).z > _frontReach;
                float reach = CurrentSpeed * CurrentSpeed / (2f * braking) + lookAhead;
                float length = _distance[_distance.Count - 1];
                for (float d = 0.5f; ahead && d <= reach + 0.01f && !blocked; d += 0.5f)
                {
                    float s = Mathf.Min(length, _travelled + d);
                    PoseAt(s, out Vector3 origin, out Quaternion heading, out _);
                    Vector3 local = Quaternion.Inverse(heading) * (p - origin);
                    float room = _stopAtEnd && length - s < HoldEndApproach ? OfficerGirth : officerRoom;
                    blocked = Mathf.Abs(local.x) < _halfWidth + room
                              && local.z < _frontReach + room && local.z > _rearReach;
                    if (s >= length) break;
                }
            }
            HoldingForOfficer = blocked;
            _holdTime = blocked ? _holdTime + dt : 0f;
            if (!blocked) _holdLogged = false;
            else if (_holdTime > 10f && !_holdLogged)
            {
                _holdLogged = true;
                Debug.Log($"[Drive] {name} has waited 10 s for the officer on the way to {_pathName}");
            }
        }

        private void Arrive()
        {
            if (IsMoving) LogDrive();
            IsMoving = false;
            HoldingForOfficer = false;
            if (_stopAtEnd) CurrentSpeed = 0f;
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
            // A standing car with its engine running shudders a little (two slow noise channels, well under a tenth
            // of a degree, so a close-up camera on the body does not visibly shake).
            float shakePitch = 0f, shakeRoll = 0f;
            if (!IsMoving && EngineRunning && idleShake > 0f)
            {
                float t = Time.time * 9f;
                shakePitch = (Mathf.PerlinNoise(_shakeSeed, t) - 0.5f) * idleShake;
                shakeRoll = (Mathf.PerlinNoise(t, _shakeSeed) - 0.5f) * 2f * idleShake;
            }
            bool settling = Mathf.Abs(_pitch) > 0.005f || Mathf.Abs(_roll) > 0.005f
                            || Mathf.Abs(_pitchVel) > 0.01f || Mathf.Abs(_rollVel) > 0.01f;
            if (IsMoving || settling || shakePitch != 0f || shakeRoll != 0f)
            {
                transform.rotation = _heading * Quaternion.Euler(_pitch + shakePitch, 0f, _roll + shakeRoll);
                PinToRoad();
            }
        }

        /// <summary>
        /// Keeps the wheels and the ground shadow level on the road under the tilted body: their pose in the car's
        /// untilted frame, so only the body (and what rides on it: driver, lids, lamps, camera anchors) leans.
        /// </summary>
        private void PinToRoad()
        {
            Vector3 root = transform.position;
            if (_groundShadow != null)
            {
                _groundShadow.SetPositionAndRotation(root + _heading * _shadowRestPos, _heading * _shadowRestRot);
            }
            if (wheelMeshes == null || _wheelRest == null || _wheelRestPos == null) return;
            var roll = Quaternion.Euler(_spin, 0f, 0f);
            var steer = Quaternion.Euler(0f, _steer, 0f);
            for (int i = 0; i < wheelMeshes.Length; i++)
            {
                if (wheelMeshes[i] == null) continue;
                wheelMeshes[i].SetPositionAndRotation(root + _heading * _wheelRestPos[i],
                    _heading * (_frontWheel[i] ? steer : Quaternion.identity) * _wheelRest[i] * roll);
            }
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

        /// <summary>Rolls the wheels by the distance moved and turns the front pair to the steering angle.</summary>
        private void UpdateWheels(float distanceMoved)
        {
            if (wheelMeshes == null || _wheelRest == null || wheelRadius <= 0.01f) return;
            _spin = Mathf.Repeat(_spin + distanceMoved / (2f * Mathf.PI * wheelRadius) * 360f, 360f);
            var roll = Quaternion.Euler(_spin, 0f, 0f);
            var steer = Quaternion.Euler(0f, _steer, 0f);
            for (int i = 0; i < wheelMeshes.Length; i++)
            {
                if (wheelMeshes[i] == null) continue;
                wheelMeshes[i].localRotation = (_frontWheel[i] ? steer : Quaternion.identity) * _wheelRest[i] * roll;
            }
        }
    }
}
