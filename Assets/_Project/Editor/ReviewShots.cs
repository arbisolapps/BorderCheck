using System.IO;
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
            ("01_approach", new Vector3(2f, 1.4f, -32f), new Vector3(-0.5f, 3.2f, 0f)),
            ("02_establishing", new Vector3(15f, 6.5f, -30f), new Vector3(-1.5f, 2f, 0f)),
            ("03_booth_window", new Vector3(5.8f, 1.72f, -9.6f), new Vector3(-3f, 1.2f, -20f)),
            ("04_inbound_lane", new Vector3(5.6f, 1.7f, -4.5f), new Vector3(-3f, 2.2f, 2f)),
            ("05_kiosk_impound", new Vector3(3.2f, 1.8f, -24f), new Vector3(15f, 1f, -9f)),
            ("06_booth_interior", new Vector3(7.55f, 1.65f, -8.2f), new Vector3(5.4f, 1.05f, -9.7f)),
            ("07_exit_watchtower", new Vector3(2f, 1.7f, -5f), new Vector3(-12f, 5f, 20f)),
            // Matches the approved concept render: elevated three-quarter view over the queue toward the booth.
            ("08_concept_angle", new Vector3(12f, 7.5f, -22f), new Vector3(-1.5f, 1.5f, 1f)),
            ("09_compound", new Vector3(3.5f, 2.6f, -14f), new Vector3(17f, 3.5f, 6f)),
            ("10_border_gate", new Vector3(2.6f, 1.7f, 12f), new Vector3(0f, 2.2f, 36f)),
            ("11_inspection_bay", new Vector3(3.2f, 2.4f, 7.8f), new Vector3(7.2f, -0.6f, 14f)),
            ("12_officer_island", new Vector3(-1.0f, 1.7f, 3.2f), new Vector3(4f, 1.0f, -16f)),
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

            var carAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Veh_Ukrainer79.prefab");
            var car = carAsset != null ? (GameObject)Object.Instantiate(carAsset, new Vector3(2f, 0f, 0.3f), Quaternion.identity) : null;
            if (car != null) car.hideFlags = HideFlags.HideAndDontSave;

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
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                if (car != null) Object.DestroyImmediate(car);
            }
            Debug.Log($"[BorderCheck] Review shots written to {OutDir}");
        }
    }
}
