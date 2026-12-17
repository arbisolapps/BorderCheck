using System.Collections.Generic;
using BorderCheck.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace BorderCheck.UI
{
    /// <summary>
    /// Floating movement stick for the left thumb. A press anywhere on the left half of the screen (not on a button)
    /// sets the stick's centre under the thumb; dragging up to <see cref="Radius"/> gives full deflection. It follows
    /// that one finger by id, so the right thumb can look around at the same time. While idle a faint ring rests in
    /// the bottom-left corner as a hint. In the editor the left mouse button on the left half works the same way.
    /// </summary>
    public class VirtualJoystick : MonoBehaviour
    {
        /// <summary>Full deflection radius at the 1080-tall reference canvas.</summary>
        private const float Radius = 120f;
        private const float RingSize = 2f * Radius + 40f;
        private const float KnobSize = 112f;
        private static readonly Vector2 RestPosition = new Vector2(250f, 250f);

        /// <summary>Stick deflection, each axis -1..1, magnitude at most 1.</summary>
        public Vector2 Value { get; private set; }

        public bool IsHeld => _fingerId != NoFinger;

        private const int NoFinger = int.MinValue;
        private const int MouseFinger = -1;
        private static readonly List<RaycastResult> UiHits = new List<RaycastResult>();
        private static Sprite _disc;
        private static Sprite _ring;

        private RectTransform _area;
        private RectTransform _base;
        private RectTransform _knob;
        private CanvasGroup _group;
        private Canvas _canvas;
        private int _fingerId = NoFinger;
        private Vector2 _centre;

        private void Awake()
        {
            _area = UiTheme.CreateCanvas("JoystickCanvas", transform, sortingOrder: 40);
            _canvas = _area.GetComponentInParent<Canvas>();
            _base = UiTheme.NewRect("StickBase", _area);
            _base.anchorMin = _base.anchorMax = Vector2.zero;
            _base.sizeDelta = new Vector2(RingSize, RingSize);
            var ring = _base.gameObject.AddComponent<Image>();
            ring.sprite = RingSprite();
            ring.color = new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.55f);
            ring.raycastTarget = false;
            _knob = UiTheme.NewRect("StickKnob", _base);
            _knob.sizeDelta = new Vector2(KnobSize, KnobSize);
            var knob = _knob.gameObject.AddComponent<Image>();
            knob.sprite = DiscSprite();
            knob.color = new Color(UiTheme.Cream.r, UiTheme.Cream.g, UiTheme.Cream.b, 0.8f);
            knob.raycastTarget = false;
            _group = _base.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            Rest();
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            if (_area != null) _area.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            Release();
            if (_area != null) _area.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Touchscreen.current != null) ReadTouch();
            else ReadMouse();

            float target = IsHeld ? 1f : 0.32f;
            float duration = IsHeld ? MotionTokens.Fast : MotionTokens.Normal;
            _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.unscaledDeltaTime / duration);
        }

        private void ReadTouch()
        {
            foreach (var touch in ETouch.activeTouches)
            {
                if (_fingerId == NoFinger && touch.phase == TouchPhase.Began && InStickZone(touch.screenPosition))
                    Grab(touch.touchId, touch.screenPosition);
                if (touch.touchId != _fingerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) Release();
                else Drag(touch.screenPosition);
            }
            // A finger lost without an end event (app paused, touch cancelled elsewhere) lets go of the stick.
            if (_fingerId != NoFinger && _fingerId != MouseFinger)
            {
                bool alive = false;
                foreach (var touch in ETouch.activeTouches) alive |= touch.touchId == _fingerId;
                if (!alive) Release();
            }
        }

        private void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            if (_fingerId == NoFinger && mouse.leftButton.wasPressedThisFrame && InStickZone(pos)) Grab(MouseFinger, pos);
            if (_fingerId != MouseFinger) return;
            if (mouse.leftButton.isPressed) Drag(pos);
            else Release();
        }

        private bool InStickZone(Vector2 screenPos) => screenPos.x < Screen.width * 0.5f && !IsOverUi(screenPos);

        private void Grab(int finger, Vector2 screenPos)
        {
            _fingerId = finger;
            _centre = ToCanvas(screenPos);
            // Keep the whole ring on screen even when the thumb lands at the very edge.
            float half = RingSize * 0.5f;
            var size = _area.rect.size;
            _centre.x = Mathf.Clamp(_centre.x, half, Mathf.Max(half, size.x - half));
            _centre.y = Mathf.Clamp(_centre.y, half, Mathf.Max(half, size.y - half));
            _base.anchoredPosition = _centre;
            Drag(screenPos);
        }

        private void Drag(Vector2 screenPos)
        {
            var offset = Vector2.ClampMagnitude(ToCanvas(screenPos) - _centre, Radius);
            _knob.anchoredPosition = offset;
            Value = offset / Radius;
        }

        private void Release()
        {
            _fingerId = NoFinger;
            Value = Vector2.zero;
            Rest();
        }

        private void Rest()
        {
            if (_base == null) return;
            _base.anchoredPosition = RestPosition;
            _knob.anchoredPosition = Vector2.zero;
        }

        /// <summary>Screen pixels to the safe-area rect's local space (origin bottom-left).</summary>
        private Vector2 ToCanvas(Vector2 screenPos)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screenPos, null, out var local);
            return local - _area.rect.min;
        }

        private static bool IsOverUi(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            UiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, UiHits);
            return UiHits.Count > 0;
        }

        private static Sprite DiscSprite() => _disc != null ? _disc : (_disc = MakeCircle(128, 0f));
        private static Sprite RingSprite() => _ring != null ? _ring : (_ring = MakeCircle(256, 0.86f));

        /// <summary>Antialiased white disc, or a ring when <paramref name="inner"/> (fraction of the radius) is above 0.</summary>
        private static Sprite MakeCircle(int size, float inner)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "JoystickCircle" };
            var pixels = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                float outer = Mathf.Clamp01(r - 1f - d);
                float hole = inner > 0f ? Mathf.Clamp01(d - inner * r) : 1f;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * outer * hole));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
