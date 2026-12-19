using System.Collections.Generic;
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
    /// and the bottom action bar sit, so framing can be checked against the interface. When driver models are in the
    /// roster, each car gets a real seated driver (cycling through the roster) and each model's passport photo is
    /// written as photo_{model}.png. Output: Builds/Shots/closeups.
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

            var roster = AssetDatabase.LoadAssetAtPath<DriverRoster>(DriverModels.RosterPath);
            var models = new List<GameObject>();
            if (roster != null)
            {
                // Alternate men and women so both kinds of model are checked in the window.
                for (int k = 0; k < Mathf.Max(roster.male.Length, roster.female.Length); k++)
                {
                    if (k < roster.male.Length) models.Add(roster.male[k]);
                    if (k < roster.female.Length) models.Add(roster.female[k]);
                }
            }

            var temp = new GameObject("CloseUpTemp") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                int carIndex = 0;
                foreach (var name in Prefabs)
                {
                    var car = Spawn(name, StopPoint, temp.transform);
                    if (car == null) continue;
                    OpenEverything(car, props);
                    foreach (var m in models) ReportFit(car, m, roster.seated);
                    if (models.Count > 0) SeatDriver(car, models[carIndex % models.Count], roster.seated);
                    carIndex++;
                    foreach (var anchor in new[] { "CamAnchor_Window", "CamAnchor_Hood", "CamAnchor_Trunk", "CamAnchor_Cargo", "CamAnchor_Cabin" })
                    {
                        var a = car.transform.Find(anchor);
                        if (a != null) Snap($"{name}_{anchor.Substring(10).ToLowerInvariant()}", a);
                        if (a != null && anchor == "CamAnchor_Cabin") LogFrame(name, cam, car.transform);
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
                foreach (var model in models) PassportPhoto(model, roster.seated);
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

        /// <summary>Seats <paramref name="model"/> as DriverSeat does up close: silhouette off, head on the mark.</summary>
        private static void SeatDriver(GameObject car, GameObject model, RuntimeAnimatorController seated)
        {
            var seat = car.GetComponent<DriverSeat>();
            if (seat == null) return;
            var so = new SerializedObject(seat);
            var silhouette = so.FindProperty("silhouette").objectReferenceValue as GameObject;
            var headLocal = so.FindProperty("headLocal").vector3Value;
            if (silhouette != null) silhouette.SetActive(false);
            var driver = (GameObject)Object.Instantiate(model, car.transform);
            driver.name = "Driver";
            Pose(driver, seated, car.transform.TransformPoint(headLocal), car.transform.rotation);
        }

        /// <summary>Seats <paramref name="model"/> on its own, logs how it fits (door, wheel), then removes it.</summary>
        private static void ReportFit(GameObject car, GameObject model, RuntimeAnimatorController seated)
        {
            var seat = car.GetComponent<DriverSeat>();
            if (seat == null) return;
            var headLocal = new SerializedObject(seat).FindProperty("headLocal").vector3Value;
            var driver = (GameObject)Object.Instantiate(model, car.transform);
            try
            {
                Pose(driver, seated, car.transform.TransformPoint(headLocal), car.transform.rotation, false);
                var fit = DriverFit.Measure(car, driver);
                string wheel = fit.HandsToWheel.HasValue ? $"hands to wheel (car space) {fit.HandsToWheel.Value.x:F2}, {fit.HandsToWheel.Value.y:F2}, {fit.HandsToWheel.Value.z:F2} m" : "no steering wheel found";
                Debug.Log($"[BorderCheck] Driver fit {car.name} / {model.name}: out through the side {fit.DoorDepth * 100f:F1} cm ({fit.Part}; {fit.Detail}); {wheel}.");
            }
            finally
            {
                Object.DestroyImmediate(driver);
            }
        }

        /// <summary>Renders the photo booth's camera with <paramref name="model"/> posed on its head mark.</summary>
        private static void PassportPhoto(GameObject model, RuntimeAnimatorController seated)
        {
            var booth = Object.FindAnyObjectByType<UI.PassportPhotoBooth>();
            if (booth == null) return;
            var so = new SerializedObject(booth);
            var cam = so.FindProperty("photoCamera").objectReferenceValue as Camera;
            var head = so.FindProperty("headMark").objectReferenceValue as Transform;
            int layer = so.FindProperty("photoLayer").intValue;
            if (cam == null || head == null) return;

            var sitter = (GameObject)Object.Instantiate(model);
            sitter.hideFlags = HideFlags.HideAndDontSave;
            foreach (var t in sitter.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            var facing = Quaternion.Euler(0f, Quaternion.LookRotation(cam.transform.position - head.position).eulerAngles.y, 0f);
            Pose(sitter, seated, head.position, facing);

            var rt = new RenderTexture(256, 320, 16, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(256, 320, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 256, 320), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes($"{OutDir}/photo_{model.name}.png", tex.EncodeToPNG());
            rt.Release();
            Object.DestroyImmediate(sitter);
        }

        /// <summary>Gives a model the seated pose (sampled in edit mode) and puts its head on <paramref name="head"/>.</summary>
        private static void Pose(GameObject model, RuntimeAnimatorController seated, Vector3 head, Quaternion facing, bool log = true)
        {
            var animator = model.GetComponent<Animator>();
            var hips = animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            var knee = animator != null ? animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
            float kneeDropBefore = hips != null && knee != null ? hips.position.y - knee.position.y : 0f;
            DriverFit.Pose(model, seated, head, facing);
            float kneeDropAfter = hips != null && knee != null ? hips.position.y - knee.position.y : 0f;
            if (log) Debug.Log($"[BorderCheck] Posed {model.name}: hips-to-knee drop {kneeDropBefore:F2} m -> {kneeDropAfter:F2} m (seated is near 0).");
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
        /// <summary>
        /// Where the back-seat stand-ins fall in the frame (viewport 0-1, bottom to top), so a framing change can be
        /// checked against the HUD row at the top and the action bar along the bottom.
        /// </summary>
        private static void LogFrame(string carName, Camera cam, Transform car)
        {
            var parts = new List<string>();
            foreach (Transform t in car)
            {
                if (t.name != "CabinStandIn") continue;
                var b = t.GetComponent<Renderer>().bounds;
                float lo = 1f, hi = 0f, left = 1f, right = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var v = cam.WorldToViewportPoint(corner);
                    lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y);
                    left = Mathf.Min(left, v.x); right = Mathf.Max(right, v.x);
                }
                parts.Add($"y {lo:F2}-{hi:F2} x {left:F2}-{right:F2}");
            }
            Debug.Log($"[BorderCheck] {carName} back seat in frame: {string.Join(" | ", parts)}");
        }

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
                // The back seat has no lid to open: lay stand-ins for the three search covers, so the frame shows
                // where they will lie.
                if (stash.stashId == "Cabin" && spot != null)
                    foreach (var at in BorderCheck.Contraband.SearchCovers.Places(spot))
                    {
                        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        c.name = "CabinStandIn";
                        Object.DestroyImmediate(c.GetComponent<Collider>());
                        c.transform.SetParent(car.transform, true);
                        c.transform.SetPositionAndRotation(at + spot.up * 0.08f, spot.rotation);
                        c.transform.localScale = new Vector3(0.4f, 0.16f, 0.29f);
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
