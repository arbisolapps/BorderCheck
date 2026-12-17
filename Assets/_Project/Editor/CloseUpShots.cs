using System.IO;
using BorderCheck.Contraband;
using BorderCheck.Vehicle;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Renders every inspection close-up the officer can take, for each vehicle model, at the Pixel 7's 2400 x 1080:
    /// the driver window (glass wound down), the bonnet and boot (or cargo bay) with their lids open and a package
    /// inside, the under-car pit view, and the standing view at the entry lever. Faint lines mark where the top bar
    /// and the bottom action bar sit, so framing can be checked against the interface. Output: Builds/Shots/closeups.
    /// </summary>
    public static class CloseUpShots
    {
        private const string OutDir = "Builds/Shots/closeups";
        private const int Width = 2400, Height = 1080;

        // Interface bands at this resolution (the canvas is matched on height, so one unit is one pixel at 1080).
        private const int TopBand = 156, BottomBand = 172;
        private static float _torchBase = 2.4f;

        private static readonly string[] Prefabs =
        {
            "Veh_Ukrainer79", "Veh_FairheavenLT80", "Veh_FairheavenSW84", "Veh_Riverside88", "Veh_Shvan92", "Veh_Gaz53", "Veh_LightbodyFlatbed90"
        };

        private static readonly Vector3 StopPoint = new Vector3(2f, 0f, 0.3f);
        private static readonly Vector3 PitPoint = new Vector3(7f, 0f, 8.2f);
        private static readonly Vector3 QueueHead = new Vector3(2f, 0f, -13f);

        [MenuItem("BorderCheck/Capture Close-up Shots")]
        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var main = Camera.main;
            var go = new GameObject("CloseUpCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            // The officer's torch, as it comes on in every car close-up and in the pit (off for the lever view).
            Light torch = null;
            var sceneTorch = GameObject.Find("InspectionTorch");
            if (sceneTorch != null)
            {
                var copy = Object.Instantiate(sceneTorch, go.transform, false);
                foreach (var b in copy.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(b);
                torch = copy.GetComponent<Light>();
                _torchBase = torch.intensity;
            }
            else Debug.LogWarning("[BorderCheck] No InspectionTorch in the scene; close-ups are shot without it.");

            var props = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Contraband/Contraband_Cash.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Contraband/Contraband_Alcohol.prefab"),
            };

            void Snap(string file, Transform pose)
            {
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                if (torch != null)
                {
                    torch.enabled = file != "lever";
                    // As InspectionTorch does: much brighter under the car.
                    torch.intensity = file.StartsWith("pit_") ? 9f : _torchBase;
                }
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                // Bands: a thin line where the top bar ends and where the action bar begins.
                for (int x = 0; x < Width; x += 2)
                {
                    tex.SetPixel(x, Height - TopBand, Color.red);
                    tex.SetPixel(x, BottomBand, Color.red);
                }
                tex.Apply();
                File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());
            }

            var temp = new GameObject("CloseUpTemp") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (var name in Prefabs)
                {
                    var car = Spawn(name, StopPoint, temp.transform);
                    if (car == null) continue;
                    OpenEverything(car, props);
                    foreach (var anchor in new[] { "CamAnchor_Window", "CamAnchor_Hood", "CamAnchor_Trunk", "CamAnchor_Cargo" })
                    {
                        var a = car.transform.Find(anchor);
                        if (a != null) Snap($"{name}_{anchor.Substring(10).ToLowerInvariant()}", a);
                    }
                    Object.DestroyImmediate(car);
                }

                var pitView = GameObject.Find("PitUnderside");
                foreach (var name in new[] { "Veh_Ukrainer79", "Veh_Shvan92" })
                {
                    var pitCar = Spawn(name, PitPoint, temp.transform);
                    if (pitView != null && pitCar != null) Snap($"pit_{name}", pitView.transform);
                    if (pitCar != null) Object.DestroyImmediate(pitCar);
                }

                var lever = GameObject.Find("Hotspot_EntryLever");
                var waiting = Spawn("Veh_FairheavenLT80", QueueHead, temp.transform);
                if (lever != null)
                {
                    var pose = new GameObject("LeverPose").transform;
                    pose.SetParent(temp.transform);
                    pose.position = lever.transform.position + Vector3.up * 1.62f;
                    var d = QueueHead + Vector3.up * 1.0f - pose.position;
                    float pitch = Mathf.Clamp(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 25f);
                    pose.rotation = Quaternion.Euler(-pitch, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
                    if (torch != null) torch.enabled = false;
                    Snap("lever", pose);
                }
                if (waiting != null) Object.DestroyImmediate(waiting);
                Debug.Log($"[BorderCheck] Close-up shots written to {OutDir}");
            }
            finally
            {
                Object.DestroyImmediate(temp);
                Object.DestroyImmediate(go);
                RenderTexture.active = null;
                rt.Release();
            }
        }

        private static GameObject Spawn(string prefab, Vector3 at, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Vehicles/{prefab}.prefab");
            if (asset == null) return null;
            var car = (GameObject)Object.Instantiate(asset, at, Quaternion.identity, parent);
            car.name = prefab;
            return car;
        }

        /// <summary>Lids up as the game opens them, a package in each bay, and the driver's glass wound down.</summary>
        private static void OpenEverything(GameObject car, GameObject[] props)
        {
            int i = 0;
            foreach (var stash in car.GetComponentsInChildren<ContrabandStash>(true))
            {
                // Seated on the bay's StashSpot as ShiftController seats them, then the lid is opened.
                var spot = car.transform.Find("StashSpot_" + stash.stashId);
                var prop = props[i++ % props.Length];
                if (prop != null && spot != null)
                {
                    var p = (GameObject)Object.Instantiate(prop, car.transform);
                    p.transform.SetPositionAndRotation(spot.position, spot.rotation);
                }
                var so = new SerializedObject(stash);
                var pivot = so.FindProperty("pivotTransform").objectReferenceValue as Transform;
                if (pivot == null) pivot = stash.transform;
                pivot.localRotation *= Quaternion.Euler(so.FindProperty("openLocalEulerOffset").vector3Value);
            }

            var window = car.GetComponent<DriverWindowGlass>();
            if (window != null)
            {
                var so = new SerializedObject(window);
                var glass = so.FindProperty("glass").objectReferenceValue as Transform;
                float drop = so.FindProperty("drop").floatValue;
                if (glass != null)
                    glass.localPosition += glass.parent != null ? glass.parent.InverseTransformVector(-car.transform.up * drop) : -car.transform.up * drop;
            }
        }
    }
}
