using System.IO;
using BorderCheck.Vehicle;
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
            // Plan view of the compound, for checking vehicle routes and clearances.
            ("00_topdown", new Vector3(6f, 62f, -0.5f), new Vector3(6f, 0f, -0.49f)),
            ("01_approach", new Vector3(2f, 1.5f, -24f), new Vector3(0.5f, 2.2f, 0f)),
            ("02_establishing", new Vector3(13f, 6.2f, -21f), new Vector3(0f, 1.6f, 2f)),
            // Hero first-person gameplay view: inside the Guard Booth looking over the desk & barrier button at the car under the CUSTOMS canopy.
            ("03_booth_window", new Vector3(-3.22f, 1.58f, -0.15f), new Vector3(2.8f, 1.22f, 1.45f)),
            ("04_inbound_lane", new Vector3(5.6f, 1.7f, -4.5f), new Vector3(-1.0f, 2.0f, 2f)),
            ("05_kiosk_impound", new Vector3(3.2f, 1.8f, -22f), new Vector3(14f, 1f, -12f)),
            ("06_booth_interior", new Vector3(-3.95f, 1.62f, -0.65f), new Vector3(1.8f, 1.05f, 0.45f)),
            ("07_exit_watchtower", new Vector3(2f, 1.7f, -5f), new Vector3(-10f, 4.5f, 14f)),
            // Hero 3/4 establishing overview matching the approved concept render (clear of street-lamp poles).
            ("08_concept_angle", new Vector3(-7.2f, 7.2f, -18.5f), new Vector3(3.8f, 1.2f, 2.2f)),
            ("09_compound", new Vector3(2.8f, 2.4f, -7.5f), new Vector3(15f, 2.8f, 6f)),
            ("10_border_gate", new Vector3(2.4f, 1.7f, 4.5f), new Vector3(1.5f, 2.0f, 19f)),
            ("11_inspection_bay", new Vector3(3.2f, 2.3f, 2.8f), new Vector3(7.0f, 0.0f, 8.2f)),
            ("12_officer_island", new Vector3(-0.35f, 1.65f, 3.6f), new Vector3(2.2f, 1.1f, -3f)),
            // Eye-level views from the four places the officer works round a stopped car, for judging room and clutter.
            ("20_eye_window", new Vector3(-1.4f, 1.65f, -1.8f), new Vector3(2.4f, 1.1f, 1.2f)),
            ("21_eye_bonnet", new Vector3(2.8f, 1.65f, 5.6f), new Vector3(1.4f, 0.9f, -1.5f)),
            ("22_eye_boot", new Vector3(1.2f, 1.65f, -4.8f), new Vector3(2.6f, 1.0f, 2.6f)),
            ("23_eye_apron", new Vector3(7.0f, 1.65f, -1.6f), new Vector3(0.5f, 1.2f, 0.9f)),
            ("24_wide_post", new Vector3(10f, 4.6f, -11f), new Vector3(0.5f, 0.8f, 1.5f)),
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

        /// <summary>Logs every renderer with an emissive material within 4 m of the guard booth, to track down stray glows.</summary>
        [MenuItem("BorderCheck/Log Emissive Near Booth")]
        public static void LogEmissiveNearBooth()
        {
            var booth = GameObject.Find("CheckpointBooth_Concrete");
            if (booth == null) { Debug.LogWarning("[BorderCheck] CheckpointBooth_Concrete not found."); return; }
            var centre = booth.transform.position;
            var sb = new System.Text.StringBuilder($"[BorderCheck] Emissive renderers near the booth ({centre:F2}):\n");
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if ((r.bounds.center - centre).magnitude > 4f) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.IsKeywordEnabled("_EMISSION")) continue;
                    string path = r.name;
                    for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                    sb.AppendLine($"{path}  mat {m.name}  centre {r.bounds.center:F2}  size {r.bounds.size:F2}");
                }
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>Edit mode runs no OnEnable, so the cars re-apply their look by hand after the wetness changes.</summary>
        private static void SetCarWetness(System.Collections.Generic.List<GameObject> cars, float wetness)
        {
            VehicleAppearance.SetWetness(wetness);
            foreach (var car in cars)
                if (car != null && car.TryGetComponent<VehicleAppearance>(out var look)) look.Apply(look.Current);
        }

        [MenuItem("BorderCheck/Capture Review Shots")]
        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var main = Camera.main;
            var go = new GameObject("ReviewShotCamera") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            var camData = go.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            // Render through the phone's pipeline (the "Mobile" quality level: Forward, 4 lights per object, render
            // scale 0.92), not the editor's PC Forward+ asset. Restored in finally.
            int previousQuality = QualitySettings.GetQualityLevel();
            int mobileQuality = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobileQuality >= 0) QualitySettings.SetQualityLevel(mobileQuality, true);

            var spawned = new System.Collections.Generic.List<GameObject>();
            // Edit mode never runs Awake, so each car gets a fixed look here: shots stay comparable between runs
            // and still show the spread of paint, wear, primer panels and mud.
            VehicleAppearance SpawnCar(string prefab, Vector3 p, VehicleAppearance.Look? look)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Vehicles/{prefab}.prefab");
                if (asset == null) return null;
                var inst = (GameObject)Object.Instantiate(asset, p, Quaternion.identity);
                inst.hideFlags = HideFlags.HideAndDontSave;
                spawned.Add(inst);
                if (!inst.TryGetComponent<VehicleAppearance>(out var appearance)) return null;
                if (look.HasValue) appearance.Apply(look.Value);
                return appearance;
            }
            VehicleAppearance.Look L(int paint, float condition, float metallic, bool muddy = false, float mud = 0f, float wet = 0f, int primer = -1) =>
                new VehicleAppearance.Look { PaintIndex = paint, Condition = condition, Metallic = metallic, Muddy = muddy, MudAmount = mud, MudWetness = wet, PrimerPanel = primer };
            var stopCar = SpawnCar("Veh_Ukrainer79", new Vector3(2f, 0f, 0.3f), L(1, 0.25f, 0.12f, muddy: true, mud: 0.85f, wet: 0.8f, primer: 0));
            SpawnCar("Veh_Gaz53", new Vector3(2f, 0f, -13.0f), L(3, 0.12f, 0.06f, muddy: true, mud: 0.6f, wet: 0.15f));
            SpawnCar("Veh_FairheavenLT80", new Vector3(2f, 0f, -21.0f), L(0, 0.15f, 0.08f, muddy: true, mud: 0.7f, wet: 0.3f, primer: 1));
            SpawnCar("Veh_Shvan92", new Vector3(2f, 0f, -29.0f), L(6, 0.45f, 0.15f));
            SpawnCar("Veh_Riverside88", new Vector3(2f, 0f, -37.0f), L(2, 0.75f, 0.24f));

            // Hide walk-point ground rings during visual review shots so we inspect pure scenery.
            var hiddenMarkers = new System.Collections.Generic.List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.name == "Marker") { r.gameObject.SetActive(false); hiddenMarkers.Add(r.gameObject); }

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            void Snap(string file, Vector3 p, Vector3 l)
            {
                go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p));
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());
            }

            try
            {
                // The numbered shots use the game's default mood, not whatever lighting the build or a previous
                // capture left in the scene.
                var defaultAtmo = Object.FindAnyObjectByType<ShiftAtmosphereController>();
                if (defaultAtmo != null) defaultAtmo.ApplyMood(ShiftMood.GoldenHour, updateWeather: false);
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
                        var ambientUp = new Color[2];
                        RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up, Vector3.down }, ambientUp);
                        Debug.Log($"[BorderCheck] Review mood {mood}: ambient {RenderSettings.ambientMode}, probe up {ambientUp[0]}, down {ambientUp[1]}");
                        go.transform.SetPositionAndRotation(overviewPos, Quaternion.LookRotation(overviewLook - overviewPos));
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes($"{OutDir}/{file}.png", tex.EncodeToPNG());

                        // Eye-level checks in every mood: the officer's view from the booth window, the lane under the
                        // canopy, and the queue outside the lamp pools (grade, exposure and readability of the cars).
                        Snap($"{file}_officer", boothPos, boothLook);
                        Snap($"{file}_lane", new Vector3(5.6f, 1.7f, -4.5f), new Vector3(-1.0f, 2.0f, 2f));
                        Snap($"{file}_queue", new Vector3(-2.4f, 1.8f, -15f), new Vector3(2.4f, 0.8f, -28f));
                        if (mood == ShiftMood.GoldenHour || mood == ShiftMood.NightStorm)
                        {
                            // Rain on the cars, dry then wet from the same spots: the stop car's bonnet and driver's
                            // window, and the GAZ cab in the queue.
                            foreach (float wet in new[] { 0f, 1f })
                            {
                                SetCarWetness(spawned, wet);
                                string tag = wet > 0f ? "wet" : "dry";
                                Snap($"{file}_{tag}_bonnet", new Vector3(3.3f, 1.55f, 3.4f), new Vector3(2.0f, 0.85f, 1.4f));
                                Snap($"{file}_{tag}_window", new Vector3(0.6f, 1.4f, 0.6f), new Vector3(1.25f, 1.15f, 0.05f));
                                Snap($"{file}_{tag}_gaz", new Vector3(4.2f, 1.7f, -11.0f), new Vector3(2.0f, 1.1f, -13.0f));
                            }
                            SetCarWetness(spawned, 0f);

                            // The rain round the camera (distant sheet and ripples; the near drops follow the game
                            // camera and are not simulated here), from the road looking at the booth and up the lane.
                            var weather = Object.FindAnyObjectByType<WeatherController>();
                            if (weather != null)
                            {
                                var from = new Vector3(4.6f, 1.65f, 5.5f);
                                weather.PreviewRain(mood == ShiftMood.NightStorm ? Weather.Rain : Weather.Drizzle, from);
                                Snap($"{file}_rain_lane", from, new Vector3(1.0f, 0.6f, -6f));
                                weather.PreviewRain(Weather.Dry, from);
                            }
                        }
                        if (mood == ShiftMood.Dusk || mood == ShiftMood.NightStorm)
                        {
                            // Low tier phones render without post-processing: the lighting alone must keep cars readable.
                            // They have no ambient occlusion either (D6), which is not post-processing and would still draw.
                            camData.renderPostProcessing = false;
                            float ao = AmbientOcclusionSetup.SwapSceneIntensity(0f);
                            Snap($"{file}_lane_nopost", new Vector3(5.6f, 1.7f, -4.5f), new Vector3(-1.0f, 2.0f, 2f));
                            Snap($"{file}_queue_nopost", new Vector3(-2.4f, 1.8f, -15f), new Vector3(2.4f, 0.8f, -28f));
                            AmbientOcclusionSetup.SwapSceneIntensity(ao);
                            camData.renderPostProcessing = true;
                        }
                        if (mood == ShiftMood.GoldenHour)
                        {
                            // Vehicle wear in the default hero light: the queue from the outbound lane (paint and
                            // condition spread) and a low side view of the muddy car at the stop.
                            Snap("13_queue_variety", new Vector3(-2.4f, 1.8f, -15f), new Vector3(2.4f, 0.8f, -28f));
                            Snap("14_mud_closeup", new Vector3(4.9f, 0.95f, 1.6f), new Vector3(2.0f, 0.45f, -0.2f));

                            go.transform.SetPositionAndRotation(boothPos, Quaternion.LookRotation(boothLook - boothPos));
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                            tex.Apply();
                            File.WriteAllBytes($"{OutDir}/mood_02_golden_booth.png", tex.EncodeToPNG());
                        }
                    }
                    // Neutral morning light, where mud must still read apart from the grime's rust specks:
                    // the lightest mud a car can roll (amount 0) beside a clean car, at walking distance.
                    atmo.ApplyMood(ShiftMood.Morning, updateWeather: false);
                    if (stopCar != null) stopCar.Apply(L(1, 0.6f, 0.12f, muddy: true, mud: 0f, wet: 0.5f));
                    SpawnCar("Veh_FairheavenSW84", new Vector3(2f, 0f, -6.2f), L(7, 0.5f, 0.15f));
                    Snap("15_mud_floor_morning", new Vector3(7.5f, 1.6f, -1.2f), new Vector3(2f, 0.6f, -2.4f));

                    // The runtime path: every prefab rolls its own look, as Awake does on spawn.
                    foreach (var c in spawned) if (c != null) Object.DestroyImmediate(c);
                    spawned.Clear();
                    var rolled = new System.Text.StringBuilder("[BorderCheck] Rolled queue:");
                    string[] prefabs = { "Veh_Ukrainer79", "Veh_FairheavenLT80", "Veh_Shvan92", "Veh_Riverside88", "Veh_Gaz53", "Veh_FairheavenSW84", "Veh_LightbodyFlatbed90" };
                    for (int i = 0; i < prefabs.Length; i++)
                    {
                        var car = SpawnCar(prefabs[i], new Vector3(2f, 0f, -12.5f - i * 7.5f), null);
                        if (car == null) continue;
                        var look = car.Roll(new System.Random(2024 + i));
                        car.Apply(look);
                        rolled.Append($" {prefabs[i]}(paint {look.PaintIndex}, cond {look.Condition:F2}, mud {(look.Muddy ? look.MudAmount.ToString("F2") : "no")}, primer {look.PrimerPanel})");
                    }
                    Debug.Log(rolled.ToString());
                    Snap("16_rolled_queue", new Vector3(-2.6f, 2.0f, -9.5f), new Vector3(2.4f, 0.7f, -32f));

                    // Restore GoldenHour as default visual state in the editor.
                    atmo.ApplyMood(ShiftMood.GoldenHour, updateWeather: false);
                }
            }
            finally
            {
                if (QualitySettings.GetQualityLevel() != previousQuality) QualitySettings.SetQualityLevel(previousQuality, true);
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
