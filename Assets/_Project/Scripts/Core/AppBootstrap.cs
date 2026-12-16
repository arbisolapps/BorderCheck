using UnityEngine;

namespace BorderCheck.Core
{
    /// <summary>
    /// Applies app-wide runtime settings once per scene load (frame rate, screen sleep).
    /// </summary>
    public class AppBootstrap : MonoBehaviour
    {
        [SerializeField] private int targetFrameRate = 60;
        [SerializeField] private bool keepScreenAwake = true;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            Screen.sleepTimeout = keepScreenAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }
    }
}
