using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.Core
{
    /// <summary>
    /// Keeps ambient occlusion (visual pass D6) on only where the phone can afford it: High tier, thermal level 0, and
    /// not switched off with the test switch <c>-noao</c> (for an A/B of its cost under <c>-uncapped</c>). In this URP the
    /// effect is driven by the volume stack, so "off" is intensity 0 on the scene volume's runtime profile; the profile
    /// asset is never changed. Removing the override would not do: the default volume profile's own SSAO settings would
    /// take over. Called by <see cref="DeviceQuality"/> once the tier is known and by <see cref="ThermalGovernor"/> on
    /// every level change. Settings come from <c>BorderCheck/Setup Ambient Occlusion</c>; without them it stays off.
    /// </summary>
    public static class AmbientOcclusionSwitch
    {
        public static void Refresh()
        {
            // The scene has one global volume (the builder's GlobalVolume); ShiftAtmosphereController grades the same one.
            var volume = Object.FindFirstObjectByType<Volume>();
            if (volume == null || volume.sharedProfile == null) return;

            bool authored = volume.sharedProfile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride shared);
            bool on = authored
                      && DeviceQuality.Current == QualityTier.High
                      && ThermalGovernor.Level == 0
                      && !LaunchArgs.Has("-noao");

            // The volume's own runtime copy of the profile (made on first use, shared with the mood grade).
            var profile = volume.profile;
            if (!profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ssao))
                ssao = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ssao.intensity = on ? shared.intensity : 0f;

            Debug.Log($"[BorderCheck] Ambient occlusion {(on ? "on" : "off")} (tier {DeviceQuality.Current}, thermal level {ThermalGovernor.Level}" +
                      $"{(authored ? "" : ", not set up")}{(LaunchArgs.Has("-noao") ? ", -noao" : "")})");
        }
    }
}
