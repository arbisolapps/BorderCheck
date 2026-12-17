using System.IO;
using BorderCheck.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Renders fixed review shots of the open scene to Builds/Shots at phone aspect (20:9), so look changes can be
    /// compared between iterations without entering Play mode. A placeholder car is parked at the booth for the shots.
    /// </summary>
    public static class ReviewShots
    {
        private const string OutDir = "Builds/Shots";
        private const int Width = 1600, Height = 720;

        private static (string name, Vector3 pos, Vector3 look)[] Shots() => new[]
        {
            ("01_approach", new Vector3(2f, 1.5f, -24f), new Vector3(0.5f, 2.2f, 0f)),
            ("02_establishing", new Vector3(13f, 6.2f, -21f), new Vector3(0f, 1.6f, 2f)),
            // Hero first-person gameplay view: inside the Guard Booth looking over the desk & barrier button at the car under the CUSTOMS canopy.
            ("03_booth_window", new Vector3(-1.62f, 1.58f, -0.15f), new Vector3(2.8f, 1.22f, 1.45f)),
            ("04_inbound_lane", new Vector3(5.6f, 1.7f, -4.5f), new Vector3(-1.0f, 2.0f, 2f)),
            ("05_kiosk_impound", new Vector3(3.2f, 1.8f, -22f), new Vector3(14f, 1f, -12f)),
            ("06_booth_interior", new Vector3(-2.35f, 1.62f, -0.65f), new Vector3(1.8f, 1.05f, 0.45f)),
            ("07_exit_watchtower", new Vector3(2f, 1.7f, -5f), new Vector3(-10f, 4.5f, 14f)),
            // Hero 3/4 establishing overview matching the approved concept render (clear of street-lamp poles).
            ("08_concept_angle", new Vector3(-7.2f, 7.2f, -18.5f), new Vector3(3.8f, 1.2f, 2.2f)),
            ("09_compound", new Vector3(2.8f, 2.4f, -7.5f), new Vector3(15f, 2.8f, 6f)),
            ("10_border_gate", new Vector3(2.4f, 1.7f, 4.5f), new Vector3(1.5f, 2.0f, 19f)),
            ("11_inspection_bay", new Vector3(3.2f, 2.3f, 2.8f), new Vector3(7.0f, 0.0f, 8.2f)),
            ("12_officer_island", new Vector3(-0.35f, 1.65f, 3.6f), new Vector3(2.2f, 1.1f, -3f)),
        };

        /// <summary>Logs the world bounds of every placed Poly Haven model, to catch props that landed in the wrong spot.</summary>
        [MenuItem("BorderCheck/Log Prop Bounds")]
        public static void LogPropBounds()
        {
            var sb = new System.Text.StringBuilder("[BorderCheck] Prop bounds:\n");
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(r.gameObject);
                if (src == null || !AssetDatabase.GetAssetPath(src).Contains("/PolyHaven/")) continue;
                var b = r.bounds;
                sb.AppendLine($"{r.transform.root.name}/{r.transform.parent?.name}/{r.name}  centre {b.center:F2}  size {b.size:F2}");
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem("BorderCheck/Capture Review Shots")]
        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var main = Camera.main;
            var go = new GameObject("ReviewShotCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            var spawned = new System.Collections.Generic.List<GameObject>();
            void SpawnCar(string prefab, Vector3 p)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Vehicles/{prefab}.prefab");
                if (asset == null) return;
                var inst = (GameObject)Object.Instantiate(asset, p, Quaternion.identity);
                inst.hideFlags = HideFlags.HideAndDontSave;
                spawned.Add(inst);
            }
            SpawnCar("Veh_Ukrainer79", new Vector3(2f, 0f, 0.3f));
            SpawnCar("Veh_Gaz53", new Vector3(2f, 0f, -13.0f));
            SpawnCar("Veh_FairheavenLT80", new Vector3(2f, 0f, -21.0f));

            // Hide walk-point ground rings during visual review shots so we inspect pure scenery.
            var hiddenMarkers = new System.Collections.Generic.List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.name == "Marker") { r.gameObject.SetActive(false); hiddenMarkers.Add(r.gameObject); }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            try
            {
                foreach (var (name, pos, look) in Shots())
                {
                    go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes($"{OutDir}/{name}.png", tex.EncodeToPNG());
                }

                // Also capture all 4 time-of-day shift moods from the hero establishing & booth angles.
                var atmo = Object.FindAnyObjectByType<ShiftAtmosphereController>();
                if (atmo != null)
                {
                    var overviewPos = new Vector3(-7.2f, 7.2f, -18.5f);
                    var overviewLook = new Vector3(3.8f, 1.2f, 2.2f);
                    var boothPos = new Vector3(-1.62f, 1.58f, -0.15f);
                    var boothLook = new Vector3(2.8f, 1.22f, 1.45f);
                    var moods = new[]
                    {
                        (ShiftMood.Morning, "mood_01_morning"),
                        (ShiftMood.GoldenHour, "mood_02_golden_hour"),
                        (ShiftMood.Dusk, "mood_03_dusk"),
                        (ShiftMood.NightStorm, "mood_04_night_storm"),
                    };
                    foreach (var (mood, file) in moods)
                    {
                        atmo.ApplyMood(mood, updateWeather: false);
                        go.transform.SetPositionAndRotation(overviewPos, Quaternion.LookRotation(overviewLook - overviewPos));
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());

                        if (mood == ShiftMood.GoldenHour)
                        {
                            go.transform.SetPositionAndRotation(boothPos, Quaternion.LookRotation(boothLook - boothPos));
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                            tex.Apply();
                            File.WriteAllBytes($"{OutDir}/mood_02_golden_booth.png", tex.EncodeToPNG());
                        }
                    }
                    // Restore GoldenHour as default visual state in the editor.
                    atmo.ApplyMood(ShiftMood.GoldenHour, updateWeather: false);
                }
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                foreach (var c in spawned) if (c != null) Object.DestroyImmediate(c);
                foreach (var m in hiddenMarkers) if (m != null) m.SetActive(true);
            }
            Debug.Log($"[BorderCheck] Review shots written to {OutDir}");
        }
    }
}
