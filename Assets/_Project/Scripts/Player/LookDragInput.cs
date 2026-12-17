using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace BorderCheck.Player
{
    /// <summary>
    /// One-finger look and tap detection for walk mode. A press that moves past a small threshold becomes a look
    /// drag (yaw turns freely, pitch is clamped); a press released without moving is a tap. With
    /// <see cref="rightHalfOnly"/> it only takes presses that start on the right half of the screen and follows that
    /// one finger by id, so a thumb on the left-half joystick never turns the view.
    /// Presses that start on UI are ignored so buttons never also move the officer. Touch goes through
    /// EnhancedTouch, which still reports a tap that starts and ends inside one frame; the mouse (editor) is polled.
    /// </summary>
    public class LookDragInput : MonoBehaviour
    {
        [SerializeField] private float pitchLimit = 35f;
        [Tooltip("Degrees turned by dragging across the full screen width.")]
        [SerializeField] private float yawPerScreenWidth = 150f;
        [Tooltip("Degrees tilted by dragging across the full screen height.")]
        [SerializeField] private float pitchPerScreenHeight = 70f;
        [Tooltip("Only presses that start on the right half of the screen look around (the left half is the joystick).")]
        [SerializeField] private bool rightHalfOnly = true;

        /// <summary>Raised with the screen position of a tap that did not start on UI.</summary>
        public event Action<Vector2> Tapped;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool IsDragging { get; private set; }

        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();
        private bool _pressing;
        private bool _startedOnUi;
        private Vector2 _start;
        private Vector2 _last;

        /// <summary>Clears the look offsets; the walker smooths the camera back.</summary>
        public void ResetLook()
        {
            Yaw = 0f;
            Pitch = 0f;
        }

        /// <summary>Sets the look offsets directly (pitch up is positive), within the pitch limit.</summary>
        public void SetLook(float yaw, float pitch)
        {
            Yaw = Mathf.DeltaAngle(0f, yaw);
            Pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
        }

        private int _touchId = -1;

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            _pressing = false;
            IsDragging = false;
            _touchId = -1;
        }

        private void Update()
        {
            if (Touchscreen.current != null) ReadTouch();
            else ReadMouse();
        }

        private void ReadTouch()
        {
            foreach (var touch in ETouch.activeTouches)
            {
                if (!_pressing && touch.phase == TouchPhase.Began && InLookZone(touch.screenPosition))
                {
                    _touchId = touch.touchId;
                    Press(touch.screenPosition);
                }
                if (!_pressing || touch.touchId != _touchId) continue;
                Move(touch.screenPosition);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    _touchId = -1;
                    Release(touch.phase == TouchPhase.Ended, touch.screenPosition);
                }
            }
        }

        private void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && InLookZone(pos)) Press(pos);
            if (!_pressing) return;
            Move(pos);
            if (mouse.leftButton.wasReleasedThisFrame) Release(true, pos);
        }

        private bool InLookZone(Vector2 pos) => !rightHalfOnly || pos.x >= Screen.width * 0.5f;

        private void Press(Vector2 pos)
        {
            _pressing = true;
            IsDragging = false;
            _start = _last = pos;
            _startedOnUi = IsOverUi(pos);
        }

        private void Move(Vector2 pos)
        {
            if (!_startedOnUi)
            {
                // About 2 mm of finger travel before a press counts as a drag.
                float threshold = Mathf.Max(12f, Screen.height * 0.02f);
                if (!IsDragging && (pos - _start).sqrMagnitude > threshold * threshold) IsDragging = true;
                if (IsDragging)
                {
                    var delta = pos - _last;
                    // Yaw is free so the officer can turn right round; kept within -180..180.
                    Yaw = Mathf.DeltaAngle(0f, Yaw + delta.x / Screen.width * yawPerScreenWidth);
                    Pitch = Mathf.Clamp(Pitch + delta.y / Screen.height * pitchPerScreenHeight, -pitchLimit, pitchLimit);
                }
            }
            _last = pos;
        }

        private void Release(bool completed, Vector2 pos)
        {
            _pressing = false;
            bool wasTap = completed && !_startedOnUi && !IsDragging;
            IsDragging = false;
            if (wasTap) Tapped?.Invoke(pos);
        }

        private static bool IsOverUi(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            UiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, UiHits);
            return UiHits.Count > 0;
        }
    }
}
