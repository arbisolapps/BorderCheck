using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Builds BorderPost for Android (IL2CPP, ARM64 only, as the Pixel 7 runs 64-bit apps only)
    /// and installs and runs it on the connected device.
    /// </summary>
    public static class AndroidDevBuild
    {
        private const string ApkPath = "Builds/Android/BorderCheck-dev.apk";

        [MenuItem("BorderCheck/Build and Run on Android Device")]
        public static void BuildAndRun()
        {
            var target = NamedBuildTarget.Android;
            PlayerSettings.companyName = "ArbiSol";
            PlayerSettings.productName = "BorderCheck";
            PlayerSettings.SetApplicationIdentifier(target, "com.arbisolapps.bordercheck");
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/BorderPost.unity" },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.AutoRunPlayer,
            };

            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[BorderCheck] Android build {s.result}: {s.totalSize / (1024f * 1024f):F1} MB, {s.totalTime.TotalSeconds:F0}s, errors {s.totalErrors}");
            if (s.result != BuildResult.Succeeded)
                Debug.LogError("[BorderCheck] Android build failed. See the build report above.");
        }
    }
}
