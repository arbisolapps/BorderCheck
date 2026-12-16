using System.IO;
using UnityEditor;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Development helper: runs BorderCheck menu items listed in <c>Temp/BorderCheckCommand.txt</c> (one menu path
    /// per line), so builds and review shots can be triggered from a terminal without driving the editor UI.
    /// Only items under the "BorderCheck/" menu are accepted. The file is deleted before the commands run.
    /// </summary>
    [InitializeOnLoad]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CommandFileRunner
    {
        private const string CommandFile = "Temp/BorderCheckCommand.txt";
        private const string AllowedPrefix = "BorderCheck/";
        private static double _nextCheck;

        static CommandFileRunner()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(CommandFile)) return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(CommandFile);
                File.Delete(CommandFile);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[BorderCheck] Command file not readable yet: {e.Message}");
                return;
            }

            foreach (var raw in lines)
            {
                var item = raw.Trim();
                if (item.Length == 0) continue;
                if (!item.StartsWith(AllowedPrefix))
                {
                    Debug.LogWarning($"[BorderCheck] Command ignored (not a BorderCheck menu item): {item}");
                    continue;
                }
                Debug.Log($"[BorderCheck] Command: {item}");
                if (!EditorApplication.ExecuteMenuItem(item))
                    Debug.LogError($"[BorderCheck] Menu item not found: {item}");
            }
        }
    }
}
