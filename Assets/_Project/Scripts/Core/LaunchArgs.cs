using System;

namespace BorderCheck.Core
{
    /// <summary>
    /// Reads Unity command-line arguments. On Android they arrive through the activity extra
    /// (<c>adb shell am start ... -e unity "-flag value"</c>).
    /// </summary>
    public static class LaunchArgs
    {
        /// <summary>Editor play sessions can add arguments for one session (BorderCheck/Dev menu).</summary>
        public const string EditorArgsKey = "bc_editor_launch_args";

        private static string[] Args()
        {
            var args = Environment.GetCommandLineArgs();
#if UNITY_EDITOR
            string extra = UnityEditor.SessionState.GetString(EditorArgsKey, "");
            if (!string.IsNullOrEmpty(extra))
            {
                var more = extra.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var all = new string[args.Length + more.Length];
                args.CopyTo(all, 0);
                more.CopyTo(all, args.Length);
                return all;
            }
#endif
            return args;
        }

        /// <summary>True when <paramref name="flag"/> (for example <c>-showcase</c>) was passed.</summary>
        public static bool Has(string flag)
        {
            foreach (var arg in Args())
                if (arg == flag) return true;
            return false;
        }

        /// <summary>The argument following <paramref name="flag"/>, if both were passed.</summary>
        public static bool TryGet(string flag, out string value)
        {
            var args = Args();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != flag) continue;
                value = args[i + 1];
                return true;
            }
            value = null;
            return false;
        }
    }
}
