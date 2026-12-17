using BorderCheck.Core;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace BorderCheck.EditorTools
{
    /// <summary>Plays the development autoplay in the editor: one session with <c>-autoplay</c> added to the launch arguments.</summary>
    public static class EditorAutoPlay
    {
        [MenuItem("BorderCheck/Dev/Autoplay In Editor")]
        public static void Run()
        {
            // The autoplay resumes from these keys when it is not a fresh launch, which an editor session never is.
            UnityEngine.PlayerPrefs.DeleteKey("bc_autoplay_shifts");
            UnityEngine.PlayerPrefs.DeleteKey("bc_autoplay_shots");
            SessionState.SetString(LaunchArgs.EditorArgsKey, "-autoplay");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/BorderPost.unity");
            EditorApplication.playModeStateChanged += OnState;
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("BorderCheck/Dev/Stop Editor Autoplay")]
        public static void Stop()
        {
            SessionState.EraseString(LaunchArgs.EditorArgsKey);
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            SessionState.EraseString(LaunchArgs.EditorArgsKey);
            EditorApplication.playModeStateChanged -= OnState;
        }
    }
}
