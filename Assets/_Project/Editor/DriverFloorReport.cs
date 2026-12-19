using System.Collections.Generic;
using System.IO;
using System.Linq;
using BorderCheck.Vehicle;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Development check for the pit view (plan D13): seats every roster driver in every vehicle prefab the way
    /// <see cref="DriverSeat"/> does, and reports any part of the driver that nothing of the car covers from below
    /// (so it shows from the inspection pit). Also renders each car over the pit, with its worst driver, from the pit
    /// camera into Builds/Shots/pit_under_*.png. Leaves the open scene as it was (nothing is saved).
    /// </summary>
    public static class DriverFloorReport
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/Vehicles";
        private const string OutDir = "Builds/Shots";

        [MenuItem("BorderCheck/Dev/Driver Floor Report")]
        public static void Run()
        {
            var roster = AssetDatabase.LoadAssetAtPath<DriverRoster>(DriverModels.RosterPath);
            if (roster == null || !roster.HasModels)
            {
                Debug.LogError("[BorderCheck] Driver floor report: no driver roster.");
                return;
            }
            var models = new List<GameObject>();
            if (roster.male != null) models.AddRange(roster.male);
            if (roster.female != null) models.AddRange(roster.female);
            models.RemoveAll(m => m == null);

            var rig = Object.FindFirstObjectByType<InspectionCameraRig>();
            Transform pitView = rig != null ? new SerializedObject(rig).FindProperty("pitAnchor").objectReferenceValue as Transform : null;
            Directory.CreateDirectory(OutDir);

            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                foreach (var path in AssetDatabase.FindAssets("t:Prefab Veh_", new[] { PrefabRoot }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset == null || asset.GetComponent<DriverSeat>() == null) continue;
                    ReportCar(asset, models, roster, pitView);
                }
            }
            finally
            {
                Physics.queriesHitBackfaces = backfaces;
            }
        }

        private static void ReportCar(GameObject asset, List<GameObject> models, DriverRoster roster, Transform pitView)
        {
            var car = Object.Instantiate(asset, new Vector3(7f, 0f, 8.2f), Quaternion.identity);
            var temp = new List<MeshCollider>();
            try
            {
                var seat = car.GetComponent<DriverSeat>();
                var headLocal = new SerializedObject(seat).FindProperty("headLocal").vector3Value;
                var silhouette = car.transform.Find("DriverSilhouette");
                if (silhouette != null) silhouette.gameObject.SetActive(false);

                foreach (var mf in car.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (mf.sharedMesh == null || mf.name == "ContactShadow" || mf.name.StartsWith("HeadlightCone")) continue;
                    if (!mf.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    temp.Add(mc);
                }
                var colliders = new HashSet<Collider>(temp);
                Physics.SyncTransforms();

                GameObject worstModel = null;
                int worstCount = 0;
                string worstLine = "clear";
                foreach (var model in models)
                {
                    var driver = (GameObject)Object.Instantiate(model, car.transform);
                    try
                    {
                        DriverFit.Pose(driver, roster.seated, car.transform.TransformPoint(headLocal), car.transform.rotation);
                        int exposed = Exposed(car.transform, driver, colliders, out float lowest, out string part);
                        var anim = driver.GetComponent<Animator>();
                        var hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
                        string hipsNote = "-";
                        if (hips != null)
                        {
                            float floor = float.NaN;
                            foreach (var h in Physics.RaycastAll(hips.position + Vector3.up * 0.05f, Vector3.down, 2f).OrderBy(h => h.distance))
                                if (colliders.Contains(h.collider)) { floor = h.point.y; break; }
                            hipsNote = $"hips y {hips.position.y:F2}, first car surface below {floor:F2}";
                        }
                        Debug.Log($"[BorderCheck]   {asset.name} {model.name}: {exposed} uncovered; {hipsNote}");
                        if (exposed > worstCount)
                        {
                            worstCount = exposed;
                            worstModel = model;
                            worstLine = $"{model.name}: {exposed} points uncovered from below, lowest y {lowest:F2} near {part}";
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(driver);
                    }
                }
                Debug.Log($"[BorderCheck] Driver floor {asset.name}: {worstLine}");

                if (pitView != null)
                {
                    var model = worstModel != null ? worstModel : models[0];
                    var driver = (GameObject)Object.Instantiate(model, car.transform);
                    try
                    {
                        foreach (var mc in temp) mc.enabled = false;
                        DriverFit.Pose(driver, roster.seated, car.transform.TransformPoint(headLocal), car.transform.rotation);
                        Render(pitView, $"{OutDir}/pit_under_{asset.name}.png");
                        // The same driver seen through the open window from where the officer stands to talk.
                        var window = car.transform.Find("CamAnchor_Window");
                        if (window != null)
                        {
                            var probe = new GameObject("WindowView").transform;
                            probe.SetPositionAndRotation(window.position - window.forward * 0.6f + Vector3.up * 0.1f, window.rotation);
                            Render(probe, $"{OutDir}/driver_window_{asset.name}.png");
                            Object.DestroyImmediate(probe.gameObject);
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(driver);
                    }
                }
            }
            finally
            {
                foreach (var mc in temp) if (mc != null) Object.DestroyImmediate(mc);
                Object.DestroyImmediate(car);
                Physics.SyncTransforms();
            }
        }

        /// <summary>Driver surface points with no car surface straight below them; the lowest one and its nearest bone.</summary>
        private static int Exposed(Transform car, GameObject driver, HashSet<Collider> colliders, out float lowest, out string part)
        {
            int count = 0;
            lowest = float.MaxValue;
            part = "-";
            var animator = driver.GetComponent<Animator>();
            var baked = new Mesh();
            foreach (var smr in driver.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                smr.BakeMesh(baked, true);
                var verts = baked.vertices;
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                for (int i = 0; i < verts.Length; i += 5)
                {
                    var w = m.MultiplyPoint3x4(verts[i]);
                    bool covered = Physics.RaycastAll(w + Vector3.up * 0.005f, Vector3.down, 4f).Any(h => colliders.Contains(h.collider));
                    if (covered) continue;
                    count++;
                    if (w.y < lowest)
                    {
                        lowest = w.y;
                        part = NearestBone(animator, w);
                    }
                }
            }
            Object.DestroyImmediate(baked);
            if (count == 0) lowest = 0f;
            return count;
        }

        private static string NearestBone(Animator animator, Vector3 p)
        {
            if (animator == null || !animator.isHuman) return "-";
            string best = "-";
            float d = float.MaxValue;
            for (var b = HumanBodyBones.Hips; b < HumanBodyBones.LastBone; b++)
            {
                var t = animator.GetBoneTransform(b);
                if (t == null) continue;
                float dd = (t.position - p).sqrMagnitude;
                if (dd < d) { d = dd; best = b.ToString(); }
            }
            return best;
        }

        private static void Render(Transform view, string file)
        {
            const int width = 1280, height = 720;
            var go = new GameObject("DriverFloorCam") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var cam = go.AddComponent<Camera>();
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
                cam.fieldOfView = 55f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 250f;
                go.transform.SetPositionAndRotation(view.position, view.rotation);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
            }
        }
    }
}
