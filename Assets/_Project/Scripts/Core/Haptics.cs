using UnityEngine;

namespace BorderCheck.Core
{
    /// <summary>
    /// Short taps of vibration for physical moments (stamp slam, seizing a package). With the Android JNI module
    /// enabled (define BORDERCHECK_ANDROID_JNI) Android uses a one-shot <c>VibrationEffect</c> at a set strength
    /// (API 26+); otherwise phones get <see cref="Handheld.Vibrate"/> for the firm pulse only; the editor does nothing. Referencing <see cref="Handheld.Vibrate"/> also makes
    /// Unity add the VIBRATE permission to the Android manifest.
    /// </summary>
    public static class Haptics
    {
        public static bool Enabled = true;

        /// <summary>A firm thud, about the length of a stamp hitting paper.</summary>
        public static void Thud() => Pulse(40, 200);

        /// <summary>A light tick for confirmations.</summary>
        public static void Tick() => Pulse(15, 90);

        private static void Pulse(long milliseconds, int amplitude)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR && BORDERCHECK_ANDROID_JNI
            // Needs the built-in Android JNI module (com.unity.modules.androidjni) and this scripting define.
            try
            {
                using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (vibrator != null && version.GetStatic<int>("SDK_INT") >= 26)
                {
                    using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, Mathf.Clamp(amplitude, 1, 255));
                    vibrator.Call("vibrate", effect);
                    return;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[BorderCheck] Haptic pulse failed, using the default vibration: {e.Message}");
            }
            Handheld.Vibrate();
#elif (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            // Without the JNI module the platform's default vibration is the only option: one fixed-length buzz.
            if (milliseconds >= 30) Handheld.Vibrate();
#endif
        }
    }
}
