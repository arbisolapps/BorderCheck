using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Ambient occlusion for High-tier phones (visual pass D6), set up from the menu and safe to run again.
    /// In this URP (17.7) the Screen Space Ambient Occlusion renderer feature only enables the effect; every setting comes
    /// from the volume stack. So setup is two steps:
    /// <list type="number">
    /// <item>add the feature to the phone renderer (<c>Mobile_Renderer.asset</c>), the way URP's own renderer inspector does;</item>
    /// <item>write the settings as an override into the scene's volume profile (<c>BorderPost_Volume.asset</c>), which the
    /// scene builder reloads, so they survive rebuilds.</item>
    /// </list>
    /// The override matters: the project's default volume profile already carries an SSAO override (intensity 0.4, depth
    /// normals, full resolution) that would otherwise apply as soon as the feature exists. At runtime
    /// <see cref="BorderCheck.Core.AmbientOcclusionSwitch"/> keeps it off below High and when the phone is warm.
    /// </summary>
    public static class AmbientOcclusionSetup
    {
        private const string RendererPath = "Assets/Settings/Mobile_Renderer.asset";
        private const string VolumePath = "Assets/_Project/Settings/BorderPost_Volume.asset";

        // Modest, cheap settings for a phone: plain SSAO from the depth buffer (no depth-normals prepass), half
        // resolution, 4 samples, applied once after the opaques. Radius in metres: enough for contact shadows where
        // props, kerbs and wheels meet the ground, not a dark halo round buildings. Falloff stops it on the far hills.
        private const float Intensity = 0.6f;
        private const float Radius = 0.25f;
        private const float FalloffDistance = 40f;
        private const float DirectLightingStrength = 0.25f;

        [MenuItem("BorderCheck/Setup Ambient Occlusion (SSAO, High tier)")]
        public static void Setup()
        {
            bool featureAdded = EnsureRendererFeature();
            ConfigureVolume();
            AssetDatabase.SaveAssets();
            Debug.Log($"[BorderCheck] Ambient occlusion set up: renderer feature {(featureAdded ? "added to" : "already on")} {RendererPath}; " +
                      $"settings in {VolumePath} (SSAO, depth source, half resolution, after opaque, intensity {Intensity}, radius {Radius} m)");
        }

        /// <summary>Takes ambient occlusion out again: the renderer feature and the scene override. For a failed fps check.</summary>
        [MenuItem("BorderCheck/Remove Ambient Occlusion (SSAO)")]
        public static void Remove()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data != null)
            {
                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                for (int i = features.arraySize - 1; i >= 0; i--)
                {
                    if (features.GetArrayElementAtIndex(i).objectReferenceValue is not ScreenSpaceAmbientOcclusion feature) continue;
                    // Clear the reference first: deleting a non-null object reference element only nulls it.
                    features.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    features.DeleteArrayElementAtIndex(i);
                    if (i < map.arraySize) map.DeleteArrayElementAtIndex(i);
                    Object.DestroyImmediate(feature, true);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile != null && profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ssao))
            {
                profile.Remove<ScreenSpaceAmbientOcclusionVolumeOverride>();
                Object.DestroyImmediate(ssao, true);
                EditorUtility.SetDirty(profile);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[BorderCheck] Ambient occlusion removed from the phone renderer and the scene volume");
        }

        /// <summary>
        /// Sets the SSAO intensity of the profile the scene's volume renders with, in memory only, and returns the
        /// previous value, or -1 when it has no SSAO settings. For editor shots that stand in for Low-tier phones, which
        /// never get ambient occlusion: set 0 before them and the returned value after. Once anything has read
        /// <c>Volume.profile</c> (the mood grade does, in edit mode too) the volume renders from that runtime copy and
        /// ignores the asset, so the copy is the one changed when it exists.
        /// </summary>
        public static float SwapSceneIntensity(float intensity)
        {
            var volume = Object.FindFirstObjectByType<Volume>();
            var profile = volume == null ? null : volume.HasInstantiatedProfile() ? volume.profile : volume.sharedProfile;
            if (profile == null || !profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ssao) || intensity < 0f) return -1f;
            float previous = ssao.intensity;
            ssao.intensity = intensity;
            return previous;
        }

        /// <summary>Adds the SSAO feature to the phone renderer once. True when it was added now.</summary>
        private static bool EnsureRendererFeature()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null) throw new System.InvalidOperationException($"[BorderCheck] Renderer not found at {RendererPath}");
            if (data.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Any()) return false;

            // As ScriptableRendererDataEditor.AddComponent does: a hidden sub-asset, listed in the features and in the
            // feature map (the map lets URP relink the feature if its reference is ever lost).
            var feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            feature.name = nameof(ScreenSpaceAmbientOcclusion);
            feature.hideFlags |= HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            return true;
        }

        /// <summary>Writes the phone's SSAO settings into the scene's volume profile, every parameter overridden.</summary>
        private static void ConfigureVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
                throw new System.InvalidOperationException($"[BorderCheck] {VolumePath} not found: build the BorderPost scene first.");

            if (!profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ssao))
            {
                ssao = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
                ssao.name = nameof(ScreenSpaceAmbientOcclusionVolumeOverride);
                AssetDatabase.AddObjectToAsset(ssao, profile);
            }
            // Every parameter overridden, so nothing falls through to the default profile's full-resolution GTAO-ready values.
            ssao.SetAllOverridesTo(true);
            ssao.active = true;
            // SSAO (Alchemy), not GTAO, and Custom quality: with a preset, the downsample, depth source and sample count
            // getters return the preset's values and ignore these.
            ssao.mode = ScreenSpaceAmbientOcclusionMode.SSAO;
            ssao.quality = ScreenSpaceAmbientOcclusionQuality.Custom;
            ssao.depthSource = ScreenSpaceAmbientOcclusionDepthSource.Depth;
            ssao.normalQuality = ScreenSpaceAmbientOcclusionNormalQuality.Medium;
            ssao.downsample = true;
            ssao.afterOpaque = true;
            ssao.sampleCount = ScreenSpaceAmbientOcclusionSampleCount.Low;
            ssao.method = ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient;
            ssao.blurQuality = ScreenSpaceAmbientOcclusionBlurQuality.Medium;
            ssao.intensity = Intensity;
            ssao.radius = Radius;
            ssao.falloffDistance = FalloffDistance;
            ssao.directLightingStrength = DirectLightingStrength;
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(profile);
        }
    }
}
