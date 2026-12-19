using System.Linq;
using BorderCheck.Core;
using BorderCheck.World;
using UnityEditor;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Editor path to the GoldenHour sun variant (visual pass D8), for review pictures beside today's look. Ticking it
    /// adds the <c>-goldensun</c> launch switch to this editor session's launch arguments (as BorderCheck/Dev/Autoplay
    /// does for <c>-autoplay</c>), so Capture Review Shots, Capture Close-up Shots and Play mode all show the variant until
    /// it is unticked or the editor restarts. It never changes the scene or the approved GoldenHour values.
    /// </summary>
    public static class GoldenSunVariantMenu
    {
        private const string MenuPath = "BorderCheck/Dev/GoldenHour Sun Variant (D8, not approved)";

        [MenuItem(MenuPath)]
        private static void Toggle()
        {
            var args = SessionState.GetString(LaunchArgs.EditorArgsKey, "")
                .Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
            bool on = !args.Contains(ShiftAtmosphereController.GoldenSunSwitch);
            args.RemoveAll(a => a == ShiftAtmosphereController.GoldenSunSwitch);
            if (on) args.Add(ShiftAtmosphereController.GoldenSunSwitch);
            if (args.Count == 0) SessionState.EraseString(LaunchArgs.EditorArgsKey);
            else SessionState.SetString(LaunchArgs.EditorArgsKey, string.Join(" ", args));
            UnityEngine.Debug.Log($"[BorderCheck] GoldenHour sun variant {(on ? "on" : "off")} for this editor session " +
                                  $"(launch args now: \"{SessionState.GetString(LaunchArgs.EditorArgsKey, "")}\")");
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, LaunchArgs.Has(ShiftAtmosphereController.GoldenSunSwitch));
            return true;
        }
    }
}
