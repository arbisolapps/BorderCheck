using System;
using System.Collections.Generic;
using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>
    /// First-person tap-to-walk on the main camera. A tap on a walk marker (or on the ground, snapped to the
    /// nearest point) walks the officer there along the <see cref="WalkGraph"/> at walking pace with a light
    /// head-bob; a new tap mid-walk re-plans from where the officer is. On arrival the view turns to the point's
    /// default look, and <see cref="LookDragInput"/> lets a one-finger drag look around it.
    /// Disabled while a close-up inspection owns the camera; re-enabling glides back to the current point.
    /// </summary>
    [RequireComponent(typeof(LookDragInput))]
    public class TapToWalkController : MonoBehaviour
    {
        [SerializeField] private WalkGraph graph;
        [SerializeField] private Camera viewCamera;
        [Tooltip("A tap this close to a marker, as a fraction of screen height, picks it.")]
        [SerializeField] private float pickRadius = 0.08f;
        [Tooltip("A tap on open ground walks to the nearest point within this many metres.")]
        [SerializeField] private float groundSnapDistance = 8f;
        [Tooltip("How far the view tips down while walking, in degrees.")]
        [SerializeField] private float walkPitch = 6f;

        /// <summary>The point the officer last stood at (or was placed on at the start).</summary>
        public WalkPoint Current { get; private set; }

        /// <summary>Where the officer is walking to, while <see cref="IsWalking"/>.</summary>
        public WalkPoint Destination { get; private set; }

        public bool IsWalking { get; private set; }

        public event Action<WalkPoint> Arrived;

        private LookDragInput _look;
        private readonly List<WalkPoint> _route = new List<WalkPoint>();
        private int _leg;
        private WalkPoint _legFrom;
        private bool _glide;
        private float _speed;
        private float _bobPhase;
        private Vector3 _position;
        private Quaternion _baseLook;

        private void Awake()
        {
            _look = GetComponent<LookDragInput>();
            if (viewCamera == null) viewCamera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            _look.enabled = true;
            _look.Tapped += OnTapped;
            if (Current == null) return;
            // Back from a close-up: glide to the point the officer was standing on.
            graph.SetMarkersVisible(true, Current);
            _look.ResetLook();
            BeginRoute(new List<WalkPoint> { Current }, Current, glide: true);
        }

        private void OnDisable()
        {
            _look.Tapped -= OnTapped;
            _look.enabled = false;
            if (IsWalking && Destination != null) Current = Destination;
            IsWalking = false;
            _speed = 0f;
            if (graph != null) graph.SetMarkersVisible(false);
        }

        private void Start()
        {
            if (Current != null || graph == null || graph.StartPoint == null) return;
            Current = graph.StartPoint;
            _position = Current.Eye;
            _baseLook = Current.DefaultLook;
            transform.SetPositionAndRotation(_position, _baseLook);
            graph.SetMarkersVisible(true, Current);
            Arrived?.Invoke(Current);
        }

        /// <summary>Walks to <paramref name="destination"/> by the shortest route from where the officer is now.</summary>
        public void WalkTo(WalkPoint destination)
        {
            if (destination == null || Current == null) return;
            if (!IsWalking && destination == Current) return;

            List<WalkPoint> best = null;
            float bestCost = float.MaxValue;
            foreach (var from in RouteStarts())
            {
                var path = graph.FindPath(from, destination);
                if (path == null) continue;
                if (IsWalking) path.Insert(0, from);
                if (path.Count == 0) continue;
                float cost = WalkGraph.RouteLength(_position, path);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = path;
                }
            }
            if (best == null) return;

            _look.ResetLook();
            graph.SetMarkersVisible(true, destination);
            BeginRoute(best, destination, glide: false);
            Debug.Log($"[BorderCheck] Walking to {destination.Label} ({bestCost:0.0} m)");
        }

        /// <summary>Idle: the current point. Walking: either end of the leg in progress, whichever gives the shorter route.</summary>
        private IEnumerable<WalkPoint> RouteStarts()
        {
            if (!IsWalking)
            {
                yield return Current;
                yield break;
            }
            if (_legFrom != null) yield return _legFrom;
            if (_leg < _route.Count) yield return _route[_leg];
        }

        private void BeginRoute(List<WalkPoint> route, WalkPoint destination, bool glide)
        {
            if (!IsWalking)
            {
                _position = transform.position;
                _legFrom = Current;
            }
            _route.Clear();
            _route.AddRange(route);
            _leg = 0;
            _glide = glide;
            Destination = destination;
            IsWalking = true;
        }

        private void OnTapped(Vector2 screenPos)
        {
            var target = PickMarker(screenPos) ?? PickGround(screenPos);
            if (target != null) WalkTo(target);
        }

        private WalkPoint PickMarker(Vector2 screenPos)
        {
            WalkPoint best = null;
            float bestSqr = Mathf.Pow(pickRadius * Screen.height, 2f);
            foreach (var p in graph.Points)
            {
                if (!p.Selectable || (p == Current && !IsWalking)) continue;
                var sp = viewCamera.WorldToScreenPoint(p.transform.position + Vector3.up * 0.05f);
                if (sp.z <= 0f) continue;
                float d = ((Vector2)sp - screenPos).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    best = p;
                }
            }
            return best;
        }

        private WalkPoint PickGround(Vector2 screenPos)
        {
            var ray = viewCamera.ScreenPointToRay(screenPos);
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float enter)) return null;
            return graph.NearestSelectable(ray.GetPoint(enter), groundSnapDistance);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (IsWalking) Walk(dt);

            Vector3 bob = Vector3.zero;
            if (IsWalking && !_glide)
            {
                float strength = _speed / MotionTokens.WalkSpeed;
                bob = Vector3.up * (Mathf.Sin(_bobPhase * 2f) * MotionTokens.BobHeight * strength)
                      + transform.right * (Mathf.Sin(_bobPhase) * MotionTokens.BobSway * strength);
            }
            transform.position = _position + bob;

            // Yaw turns about world up and pitch tilts about the view's own side axis, so the horizon never rolls.
            var e = _baseLook.eulerAngles;
            float basePitch = e.x > 180f ? e.x - 360f : e.x;
            var desired = Quaternion.Euler(Mathf.Clamp(basePitch - _look.Pitch, -80f, 80f), e.y + _look.Yaw, 0f);
            float turn = _look.IsDragging ? MotionTokens.Fast : MotionTokens.Slow;
            transform.rotation = Quaternion.Slerp(transform.rotation, desired, MotionTokens.Damp(turn, dt));
        }

        private void Walk(float dt)
        {
            float maxSpeed = _glide ? MotionTokens.GlideSpeed : MotionTokens.WalkSpeed;
            float remaining = Vector3.Distance(_position, _route[_leg].Eye);
            for (int i = _leg + 1; i < _route.Count; i++) remaining += Vector3.Distance(_route[i - 1].Eye, _route[i].Eye);

            // Ease in from rest and ease out to a stop exactly on the point.
            float desired = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * MotionTokens.WalkAcceleration * remaining) + 0.15f);
            _speed = Mathf.MoveTowards(_speed, desired, MotionTokens.WalkAcceleration * dt);
            float step = _speed * dt;
            _bobPhase += step / MotionTokens.StepLength * Mathf.PI;

            while (step > 0f && _leg < _route.Count)
            {
                var target = _route[_leg].Eye;
                var toTarget = target - _position;
                float dist = toTarget.magnitude;
                var flat = new Vector3(toTarget.x, 0f, toTarget.z);
                if (!_glide && flat.sqrMagnitude > 0.01f)
                    _baseLook = Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(walkPitch, 0f, 0f);

                if (step < dist)
                {
                    _position += toTarget / dist * step;
                    step = 0f;
                }
                else
                {
                    _position = target;
                    step -= dist;
                    _legFrom = _route[_leg];
                    _leg++;
                }
            }

            if (_glide) _baseLook = Destination.DefaultLook;
            if (_leg >= _route.Count) Arrive();
        }

        private void Arrive()
        {
            IsWalking = false;
            _speed = 0f;
            Current = Destination;
            _baseLook = Current.DefaultLook;
            graph.SetMarkersVisible(true, Current);
            if (!_glide) Debug.Log($"[BorderCheck] Arrived at {Current.Label}");
            Arrived?.Invoke(Current);
        }
    }
}
