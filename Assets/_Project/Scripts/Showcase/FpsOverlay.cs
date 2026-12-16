using UnityEngine;

namespace BorderCheck.Showcase
{
    /// <summary>
    /// Small frame-rate readout for device testing. Logs the average every few seconds
    /// so it can be read over adb logcat as well as on screen.
    /// </summary>
    public class FpsOverlay : MonoBehaviour
    {
        [SerializeField] private float logIntervalSec = 5f;

        private float _accum;
        private int _frames;
        private float _shown;
        private float _logTimer;
        private float _logAccum;
        private int _logFrames;
        private GUIStyle _style;

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _accum += dt; _frames++;
            _logAccum += dt; _logFrames++; _logTimer += dt;

            if (_accum >= 0.5f)
            {
                _shown = _frames / _accum;
                _accum = 0f; _frames = 0;
            }
            if (_logTimer >= logIntervalSec)
            {
                Debug.Log($"[BorderCheck] FPS avg {_logFrames / _logAccum:F1} over {_logTimer:F0}s");
                _logTimer = 0f; _logAccum = 0f; _logFrames = 0;
            }
        }

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(18, Screen.height / 40) };
            GUI.Label(new Rect(16, 12, 300, 60), $"{_shown:F0} FPS", _style);
        }
    }
}
