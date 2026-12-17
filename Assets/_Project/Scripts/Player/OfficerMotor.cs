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
            transform.rotation = Quaternion.identity;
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

        // Scripted walk (development autoplay): the point being walked to and what to face on arrival.
        private Vector3? _walkTarget;
        private Vector3 _walkLookAt;
        // Eased turn towards a point (TurnToFace).
        private Vector3? _turnTarget;
        /// <summary>The eased turn ends once the view is within this many degrees of the target.</summary>
        private const float TurnDoneAngle = 0.5f;

        /// <summary>True while a scripted <see cref="WalkTo"/> is under way.</summary>
        public bool Walking => _walkTarget.HasValue;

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
        /// Eases the view round to <paramref name="lookAt"/> (a car pulling up). Dragging to look, moving or a scripted
        /// walk cancels it, so the player is never fought for the camera.
        /// </summary>
        public void TurnToFace(Vector3 lookAt) => _turnTarget = lookAt;

        /// <summary>Faces the way <paramref name="view"/> looks (used when stepping back from a close-up).</summary>
        public void FaceAlong(Quaternion view)
        {
            var f = view * Vector3.forward;
            _baseYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            look.SetLook(0f, Mathf.Clamp(pitch, -ComfortPitch, ComfortPitch));
        }

        /// <summary>
        /// Development autoplay: walks to <paramref name="target"/> at the normal pace (colliders still apply), turning
        /// to the direction of travel, then faces <paramref name="lookAt"/>. Player input is ignored meanwhile.
        /// </summary>
        public void WalkTo(Vector3 target, Vector3 lookAt)
        {
            _walkTarget = new Vector3(target.x, 0f, target.z);
            _walkLookAt = lookAt;
        }

        /// <summary>Ends a scripted walk where the officer is.</summary>
        public void StopWalking()
        {
            _walkTarget = null;
            Velocity = Vector3.zero;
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
            if (moving || Blocked || look.IsDragging || _walkTarget.HasValue)
            {
                _turnTarget = null;
                return;
            }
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
            if (distance < 0.08f)
            {
                _walkTarget = null;
                Face(_walkLookAt);
                return Vector3.zero;
            }
            // Turn towards the way ahead over a normal beat, and slow down over the last half metre.
            float heading = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(_baseYaw + look.Yaw, heading, MotionTokens.Damp(MotionTokens.Slow, Time.deltaTime));
            _baseYaw = yaw;
            look.SetLook(0f, Mathf.Lerp(look.Pitch, 0f, MotionTokens.Damp(MotionTokens.Slow, Time.deltaTime)));
            return to / distance * MotionTokens.WalkSpeed * Mathf.Clamp01(distance / 0.5f + 0.2f);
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
