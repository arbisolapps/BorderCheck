using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BorderCheck.UI
{
    /// <summary>
    /// Dims a button's label while the button is disabled. The fill stays opaque, so a disabled button still reads
    /// as a solid control against bright sky rather than a washed-out patch.
    /// </summary>
    public class ButtonLabelDim : MonoBehaviour
    {
        private const float DisabledAlpha = 0.38f;

        private Button _button;
        private TextMeshProUGUI _label;

        public void Bind(Button button, TextMeshProUGUI label)
        {
            _button = button;
            _label = label;
        }

        // Checked every frame: other views recolour labels (which resets the alpha) when they change state.
        private void LateUpdate()
        {
            if (_button == null || _label == null) return;
            float alpha = _button.interactable ? 1f : DisabledAlpha;
            if (!Mathf.Approximately(_label.alpha, alpha)) _label.alpha = alpha;
        }
    }
}
