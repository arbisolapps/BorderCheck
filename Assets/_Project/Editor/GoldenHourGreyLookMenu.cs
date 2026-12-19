using System.Linq;
using BorderCheck.Core;
using BorderCheck.World;
using UnityEditor;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Editor path to the grey overcast GoldenHour from before the low warm sun (visual pass D8), for before-and-after
    /// review pictures. Ticking it adds the <c>-goldengrey</c> launch switch to this editor session's launch arguments
    /// (as BorderCheck/Dev/Autoplay does for <c>-autoplay</c>), so Capture Review Shots, Capture Close-up Shots and Play
    /// mode all show the grey look until it is unticked or the editor restarts. It never changes the scene.
    /// </summary>
    public static class GoldenHourGreyLookMenu
    {
        private const string MenuPath = "BorderCheck/Dev/GoldenHour Grey Look (before D8)";

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            var args = SessionState.GetString(LaunchArgs.EditorArgsKey, "")
                .Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            bool on = !args.Contains(ShiftAtmosphereController.GoldenGreySwitch);
            args.RemoveAll(a => a == ShiftAtmosphereController.GoldenGreySwitch);
            if (on) args.Add(ShiftAtmosphereController.GoldenGreySwitch);
            if (args.Count == 0) SessionState.EraseString(LaunchArgs.EditorArgsKey);
            else SessionState.SetString(LaunchArgs.EditorArgsKey, string.Join(" ", args));
            UnityEngine.Debug.Log($"[BorderCheck] GoldenHour grey look {(on ? "on" : "off")} for this editor session " +
                                  $"(launch args now: \"{SessionState.GetString(LaunchArgs.EditorArgsKey, "")}\")");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, LaunchArgs.Has(ShiftAtmosphereController.GoldenGreySwitch));
            return true;
        }
    }
}
