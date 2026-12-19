using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Build-time trim for ambient occlusion (plan D6). With the SSAO renderer feature present, URP keeps every
    /// _SCREEN_SPACE_OCCLUSION variant of Lit and the GTAO compute shader, in case a volume switches AO to before-opaque
    /// or to GTAO at runtime; that doubled Lit and pushed the APK over its 120 MB line. This project's AO is set once,
    /// on the scene volume: SSAO, after opaque. In that mode URP never enables the keyword (it blends the AO over the
    /// opaque image instead) and never runs GTAO, so those variants can never be used. The trim checks that setting
    /// on every build and strips nothing if it has changed.
    /// </summary>
    public class AoVariantStripper : IPreprocessShaders, IPreprocessComputeShaders
    {
        private const string VolumePath = "Assets/_Project/Settings/BorderPost_Volume.asset";
        private const string Keyword = "_SCREEN_SPACE_OCCLUSION";

        private static bool? _safe;
        private static int _removed;

        public int callbackOrder => 100;

        /// <summary>True when the scene volume's AO is SSAO after opaque, the only mode the trim is valid for.</summary>
        private static bool Safe()
        {
            if (_safe.HasValue) return _safe.Value;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            bool safe = profile != null && profile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride ao)
                        && ao.active && ao.afterOpaque && ao.mode == ScreenSpaceAmbientOcclusionMode.SSAO;
            Debug.Log(safe
                ? "[BorderCheck] AO variant trim: on (scene volume uses SSAO after opaque)"
                : "[BorderCheck] AO variant trim: off (scene volume AO is not SSAO after opaque); nothing stripped");
            _safe = safe;
            return safe;
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (!Safe()) return;
            var keyword = new ShaderKeyword(shader, Keyword);
            for (int i = data.Count - 1; i >= 0; i--)
            {
                if (!data[i].shaderKeywordSet.IsEnabled(keyword)) continue;
                data.RemoveAt(i);
                _removed++;
            }
        }

        public void OnProcessComputeShader(ComputeShader shader, string kernelName, IList<ShaderCompilerData> data)
        {
            if (!Safe() || shader.name != "GTAO") return;
            _removed += data.Count;
            data.Clear();
        }

        /// <summary>Resets the cached check before each build and reports the count after it.</summary>
        private class BuildHooks : IPreprocessBuildWithReport, IPostprocessBuildWithReport
        {
            public int callbackOrder => 0;

            public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
            {
                _safe = null;
                _removed = 0;
            }

            public void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
            {
                if (_safe == true) Debug.Log($"[BorderCheck] AO variant trim: {_removed} variants stripped");
            }
        }
    }
}
