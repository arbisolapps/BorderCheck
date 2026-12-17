using UnityEngine;

namespace BorderCheck.UI
{
    /// <summary>Keeps a full-screen RectTransform inside <see cref="Screen.safeArea"/> (notches, rounded corners).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaRect : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _applied;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _applied) Apply();
        }

        private void Apply()
        {
            _applied = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            _rect.anchorMin = new Vector2(_applied.xMin / Screen.width, _applied.yMin / Screen.height);
            _rect.anchorMax = new Vector2(_applied.xMax / Screen.width, _applied.yMax / Screen.height);
            _rect.offsetMin = _rect.offsetMax = Vector2.zero;
        }
    }
}
