using BorderCheck.Core;
using BorderCheck.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BorderCheck.Player
{
    /// <summary>
    /// The officer on foot: a <see cref="CharacterController"/> body on flat ground, moved by the left-thumb
    /// <see cref="VirtualJoystick"/> (WASD in the editor) at a calm walking pace that eases in and settles to a stop,
    /// turned by the right-thumb <see cref="LookDragInput"/>. It places the main camera at eye height with a light
    /// head-bob. While a close-up owns the camera this component is disabled; re-enabling glides the camera back
    /// to the officer's eyes. Colliders (compound edge, buildings, booth, parked and queued cars) keep it in bounds.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class OfficerMotor : MonoBehaviour
    {
        [SerializeField] private Transform viewCamera;
        [SerializeField] private LookDragInput look;
        [SerializeField] private VirtualJoystick joystick;
        [SerializeField] private float eyeHeight = 1.62f;
        [Tooltip("Stick deflection below this is ignored, so a resting thumb does not drift.")]
        [SerializeField] private float deadZone = 0.12f;

        /// <summary>Set by full-screen UI (papers, summary) to stop walking and looking while it is open.</summary>
        public bool Blocked { get; set; }

        public Vector3 Velocity { get; private set; }
        public bool IsMoving => Velocity.sqrMagnitude > 0.01f;

        /// <summary>Flat facing direction (where the officer looks, ignoring pitch).</summary>
        public Vector3 Forward => Quaternion.Euler(0f, _baseYaw + look.Yaw, 0f) * Vector3.forward;

        private CharacterController _body;
        private float _baseYaw;
        private float _bobPhase;
        private float _glide = 1f;
        private Vector3 _glideFromPos;
        private Quaternion _glideFromRot;

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _baseYaw = transform.eulerAngles.y;
            // Moving cars hold while the officer stands in their way (also during close-ups, when this is disabled).
            BorderCheck.Vehicle.VehiclePathMover.Officer = transform;
            transform.rotation = Quaternion.identity;
        }

        private void OnDestroy()
        {
            if (BorderCheck.Vehicle.VehiclePathMover.Officer == transform) BorderCheck.Vehicle.VehiclePathMover.Officer = null;
        }

        private void OnEnable()
        {
            if (look != null) look.enabled = !Blocked;
            if (joystick != null) joystick.enabled = !Blocked;
            // Coming back from a close-up: blend the camera from where the rig left it.
            if (viewCamera != null)
            {
                _glide = 0f;
                _glideFromPos = viewCamera.position;
                _glideFromRot = viewCamera.rotation;
            }
        }

        private void OnDisable()
        {
            Velocity = Vector3.zero;
            if (look != null) look.enabled = false;
            if (joystick != null) joystick.enabled = false;
        }

        /// <summary>Most the view tilts up or down when it is set to face something (degrees).</summary>
        private const float ComfortPitch = 25f;

        // Scripted walk (Go to driver, development autoplay): the corners still to pass, the point being walked to and
        // what to face on arrival.
        private readonly System.Collections.Generic.List<Vector3> _waypoints = new System.Collections.Generic.List<Vector3>();
        private Vector3? _walkTarget;
        private Vector3 _walkLookAt;
        private bool _walkCancellable;
        private Vector3 _stuckFrom;
        private float _stuckSince;
        // Eased turn towards a point (TurnToFace).
        private Vector3? _turnTarget;
        private float _turnAsked;
        /// <summary>The eased turn ends once the view is within this many degrees of the target.</summary>
        private const float TurnDoneAngle = 0.5f;
        /// <summary>A turn asked for while the player is walking waits this long for the stick to be let go, then lapses.</summary>
        private const float TurnPatience = 4f;
        /// <summary>A player's walk that has moved less than <see cref="StuckDistance"/> in this many seconds gives up.</summary>
        private const float StuckTime = 1.5f, StuckDistance = 0.2f;
        /// <summary>How far a walk keeps from the car it steers round (body radius plus a step).</summary>
        private const float CarClearance = 0.75f;

        /// <summary>True while a scripted <see cref="WalkTo"/> is under way.</summary>
        public bool Walking => _walkTarget.HasValue;

        /// <summary>True while the view is still easing round to something (<see cref="TurnToFace"/>).</summary>
        public bool Turning => _turnTarget.HasValue;

        // What the body last bumped into, for the log when a walk gives up.
        private string _lastBump;

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (_walkTarget.HasValue && hit.collider != null) _lastBump = hit.collider.name;
        }

        /// <summary>Places the officer at <paramref name="position"/> looking at <paramref name="lookAt"/>, pitch included.</summary>
        public void Teleport(Vector3 position, Vector3 lookAt)
        {
            _body.enabled = false;
            transform.position = new Vector3(position.x, 0f, position.z);
            _body.enabled = true;
            Velocity = Vector3.zero;
            _walkTarget = null;
            Face(lookAt);
        }

        /// <summary>Turns the view to <paramref name="lookAt"/> from where the officer stands, pitch clamped comfortably.</summary>
        public void Face(Vector3 lookAt)
        {
            var d = lookAt - (transform.position + Vector3.up * eyeHeight);
            _baseYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            look.SetLook(0f, Mathf.Clamp(pitch, -ComfortPitch, ComfortPitch));
        }

        /// <summary>
        /// Eases the view round to <paramref name="lookAt"/> (a car pulling up). While the player is walking it waits
        /// for the stick to be let go (and lapses after a few seconds); dragging to look or a scripted walk cancels it,
        /// so the player is never fought for the camera.
        /// </summary>
        public void TurnToFace(Vector3 lookAt)
        {
            _turnTarget = lookAt;
            _turnAsked = Time.time;
        }

        /// <summary>Faces the way <paramref name="view"/> looks (used when stepping back from a close-up).</summary>
        public void FaceAlong(Quaternion view)
        {
            var f = view * Vector3.forward;
            _baseYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            look.SetLook(0f, Mathf.Clamp(pitch, -ComfortPitch, ComfortPitch));
        }

        /// <summary>
        /// Walks to <paramref name="target"/> at the normal pace (colliders still apply), turning to the direction of
        /// travel, then eases round to <paramref name="lookAt"/>. With <paramref name="avoid"/> (a car's bounds) the
        /// walk goes round its corners instead of into it. A <paramref name="cancellable"/> walk (the player's Go to
        /// driver) ends at a touch of the stick or a look drag, or when it stops making headway; otherwise player
        /// input is ignored meanwhile (development autoplay).
        /// </summary>
        public void WalkTo(Vector3 target, Vector3 lookAt, Bounds? avoid = null, bool cancellable = false)
        {
            var to = new Vector3(target.x, 0f, target.z);
            _waypoints.Clear();
            if (avoid.HasValue)
            {
                to = NearestFreePoint(to, avoid.Value);
                RouteAround(transform.position, to, avoid.Value, _waypoints);
            }
            _waypoints.Add(to);
            _walkTarget = _waypoints[0];
            _waypoints.RemoveAt(0);
            _walkLookAt = lookAt;
            _walkCancellable = cancellable;
            _stuckFrom = transform.position;
            _stuckSince = Time.time;
            _turnTarget = null;
        }

        /// <summary>Ends a scripted walk where the officer is.</summary>
        public void StopWalking()
        {
            _walkTarget = null;
            _waypoints.Clear();
            Velocity = Vector3.zero;
        }

        /// <summary>
        /// Corners of <paramref name="box"/> (grown by the clearance, on the ground) to pass so the straight legs from
        /// <paramref name="from"/> to <paramref name="to"/> never cross it: none, one, or two neighbouring corners.
        /// </summary>
        private static void RouteAround(Vector3 from, Vector3 to, Bounds box, System.Collections.Generic.List<Vector3> route)
        {
            float x0 = box.min.x - CarClearance, x1 = box.max.x + CarClearance;
            float z0 = box.min.z - CarClearance, z1 = box.max.z + CarClearance;
            if (!Crosses(from, to, x0, x1, z0, z1)) return;
            var corners = new[] { new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1) };
            float best = float.MaxValue;
            int a = -1, b = -1;
            for (int i = 0; i < 4; i++)
            {
                if (Crosses(from, corners[i], x0, x1, z0, z1)) continue;
                if (!Crosses(corners[i], to, x0, x1, z0, z1))
                {
                    float d = Vector3.Distance(from, corners[i]) + Vector3.Distance(corners[i], to);
                    if (d < best) { best = d; a = i; b = -1; }
                }
                for (int step = 1; step <= 3; step += 2)
                {
                    int j = (i + step) % 4;
                    if (Crosses(corners[j], to, x0, x1, z0, z1)) continue;
                    float d = Vector3.Distance(from, corners[i]) + Vector3.Distance(corners[i], corners[j]) + Vector3.Distance(corners[j], to);
                    if (d < best) { best = d; a = i; b = j; }
                }
            }
            if (a >= 0) route.Add(corners[a]);
            if (b >= 0) route.Add(corners[b]);
        }

        /// <summary>
        /// <paramref name="to"/> if it lies outside <paramref name="box"/> grown by the clearance; otherwise the nearest
        /// point on the grown box's edge, so a walk whose target is inside a car stops beside it instead of pushing on.
        /// </summary>
        private static Vector3 NearestFreePoint(Vector3 to, Bounds box)
        {
            float x0 = box.min.x - CarClearance, x1 = box.max.x + CarClearance;
            float z0 = box.min.z - CarClearance, z1 = box.max.z + CarClearance;
            if (to.x <= x0 || to.x >= x1 || to.z <= z0 || to.z >= z1) return to;
            float left = to.x - x0, right = x1 - to.x, back = to.z - z0, front = z1 - to.z;
            float m = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
            if (m == left) to.x = x0;
            else if (m == right) to.x = x1;
            else if (m == back) to.z = z0;
            else to.z = z1;
            return to;
        }

        /// <summary>Whether the flat segment p→q passes through the inside of the rectangle (touching an edge does not count).</summary>
        private static bool Crosses(Vector3 p, Vector3 q, float x0, float x1, float z0, float z1)
        {
            const float Inset = 0.05f;
            x0 += Inset; x1 -= Inset; z0 += Inset; z1 -= Inset;
            float t0 = 0f, t1 = 1f, dx = q.x - p.x, dz = q.z - p.z;
            bool Clip(float den, float num)
            {
                if (Mathf.Approximately(den, 0f)) return num >= 0f;
                float t = num / den;
                if (den < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            return Clip(-dx, p.x - x0) && Clip(dx, x1 - p.x) && Clip(-dz, p.z - z0) && Clip(dz, z1 - p.z) && t0 < t1;
        }

        private void Update()
        {
            if (look.enabled == Blocked) look.enabled = !Blocked;
            if (joystick.enabled == Blocked) joystick.enabled = !Blocked;

            Vector2 input = Blocked ? Vector2.zero : ReadMoveInput();
            float amount = input.magnitude;
            // Fine control near the centre: past the dead zone, speed rises with the square of the deflection.
            float shaped = amount <= deadZone ? 0f : Mathf.Pow((amount - deadZone) / (1f - deadZone), 1.6f);
            Vector3 desired = Vector3.zero;
            // The player takes back over from a Go to driver walk with the stick or a look drag.
            if (_walkTarget.HasValue && _walkCancellable && (shaped > 0f || look.IsDragging || Blocked)) StopWalking();
            if (_walkTarget.HasValue)
            {
                desired = ScriptedWalk();
                shaped = 0f;
            }
            if (_turnTarget.HasValue) EaseTurn(shaped > 0f);
            if (shaped > 0f)
            {
                var dir = input / amount;
                var yaw = Quaternion.Euler(0f, _baseYaw + look.Yaw, 0f);
                desired = yaw * new Vector3(dir.x, 0f, dir.y) * (shaped * MotionTokens.WalkSpeed);
            }

            float ease = desired.sqrMagnitude >= Velocity.sqrMagnitude ? MotionTokens.WalkEaseIn : MotionTokens.WalkEaseOut;
            Velocity = Vector3.MoveTowards(Velocity, desired, MotionTokens.WalkSpeed / ease * Time.deltaTime);

            if (Velocity.sqrMagnitude > 0f)
            {
                var before = transform.position;
                _body.Move(Velocity * Time.deltaTime);
                // Flat ground: never climb or sink, and slide along whatever stopped us.
                var after = transform.position;
                after.y = 0f;
                transform.position = after;
                var moved = after - before;
                moved.y = 0f;
                Velocity = Time.deltaTime > 0f ? Vector3.ClampMagnitude(moved / Time.deltaTime, Velocity.magnitude) : Velocity;
                _bobPhase += moved.magnitude / MotionTokens.StepLength * Mathf.PI;
            }
        }

        private void EaseTurn(bool moving)
        {
            if (Blocked || look.IsDragging || _walkTarget.HasValue || Time.time - _turnAsked > TurnPatience && moving)
            {
                _turnTarget = null;
                return;
            }
            // Walking: wait for the stick to be let go rather than turn the view under the player's thumb.
            if (moving) return;
            var d = _turnTarget.Value - (transform.position + Vector3.up * eyeHeight);
            float heading = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Clamp(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -ComfortPitch, ComfortPitch);
            // Ease out over a slow beat, the same damping the scripted walk turns with.
            float k = MotionTokens.Damp(MotionTokens.Slow, Time.deltaTime);
            float current = _baseYaw + look.Yaw;
            _baseYaw = Mathf.LerpAngle(current, heading, k);
            look.SetLook(0f, Mathf.Lerp(look.Pitch, pitch, k));
            if (Mathf.Abs(Mathf.DeltaAngle(_baseYaw, heading)) < TurnDoneAngle && Mathf.Abs(look.Pitch - pitch) < TurnDoneAngle)
                _turnTarget = null;
        }

        private Vector3 ScriptedWalk()
        {
            var to = _walkTarget.Value - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            bool corner = _waypoints.Count > 0;
            // Corners are passed, not stopped at.
            if (corner && distance < 0.35f)
            {
                _walkTarget = _waypoints[0];
                _waypoints.RemoveAt(0);
                return ScriptedWalk();
            }
            if (distance < 0.08f)
            {
                _walkTarget = null;
                TurnToFace(_walkLookAt);
                return Vector3.zero;
            }
            if (_walkCancellable)
            {
                if ((transform.position - _stuckFrom).sqrMagnitude > StuckDistance * StuckDistance)
                {
                    _stuckFrom = transform.position;
                    _stuckSince = Time.time;
                }
                else if (Time.time - _stuckSince > StuckTime)
                {
                    Debug.Log($"[BorderCheck] Walk gave up at {transform.position:F1}, {distance:F1} m short; last bumped into '{_lastBump}'");
                    StopWalking();
                    TurnToFace(_walkLookAt);
                    return Vector3.zero;
                }
            }
            // Turn towards the way ahead over a normal beat, and slow down over the last half metre.
            float heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(_baseYaw + look.Yaw, heading, MotionTokens.Damp(MotionTokens.Slow, Time.deltaTime));
            _baseYaw = yaw;
            look.SetLook(0f, Mathf.Lerp(look.Pitch, 0f, MotionTokens.Damp(MotionTokens.Slow, Time.deltaTime)));
            return to / distance * MotionTokens.WalkSpeed * (corner ? 1f : Mathf.Clamp01(distance / 0.5f + 0.2f));
        }

        private Vector2 ReadMoveInput()
        {
            var v = joystick != null ? joystick.Value : Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                var k = new Vector2(
                    (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                    (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
                if (k.sqrMagnitude > 0f) v = k.normalized;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        private void LateUpdate()
        {
            if (viewCamera == null) return;
            float strength = Velocity.magnitude / MotionTokens.WalkSpeed;
            var rotation = Quaternion.Euler(Mathf.Clamp(-look.Pitch, -80f, 80f), _baseYaw + look.Yaw, 0f);
            var right = rotation * Vector3.right;
            var eye = transform.position + Vector3.up * eyeHeight
                      + Vector3.up * (Mathf.Sin(_bobPhase * 2f) * MotionTokens.BobHeight * strength)
                      + right * (Mathf.Sin(_bobPhase) * MotionTokens.BobSway * strength);

            if (_glide < 1f)
            {
                // Back from a close-up: ease in-out from where the rig left the camera to the eyes, then follow exactly.
                _glide = Mathf.Min(1f, _glide + Time.deltaTime / MotionTokens.CameraBlend);
                float t = MotionTokens.EaseInOutCubic(_glide);
                viewCamera.SetPositionAndRotation(Vector3.Lerp(_glideFromPos, eye, t), Quaternion.Slerp(_glideFromRot, rotation, t));
                return;
            }
            viewCamera.SetPositionAndRotation(eye, rotation);
        }
    }
}
