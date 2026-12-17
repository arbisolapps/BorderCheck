using System;

namespace BorderCheck.Core
{
    /// <summary>
    /// Reads Unity command-line arguments. On Android they arrive through the activity extra
    /// (<c>adb shell am start ... -e unity "-flag value"</c>).
    /// </summary>
    public static class LaunchArgs
    {
        /// <summary>True when <paramref name="flag"/> (for example <c>-showcase</c>) was passed.</summary>
        public static bool Has(string flag)
        {
            foreach (var arg in Environment.GetCommandLineArgs())
                if (arg == flag) return true;
            return false;
        }

        /// <summary>The argument following <paramref name="flag"/>, if both were passed.</summary>
        public static bool TryGet(string flag, out string value)
        {
            var args = Environment.GetCommandLineArgs();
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
