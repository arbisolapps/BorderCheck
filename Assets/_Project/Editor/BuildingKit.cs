using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Imports the CC BY building sets under Art/Models/Buildings (Rural and Midcity, Daniel Zhabotinsky) for mobile,
    /// remaps their FBX materials to URP Lit materials built from the *_Dif textures, and places single pieces.
    /// Each set is one FBX whose direct children are separate buildings.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BuildingKit
    {
        private const string ModelRoot = "Assets/_Project/Art/Models/Buildings";
        private const string MatRoot = "Assets/_Project/Art/Materials/Buildings";
        private const string CatalogPath = "Builds/Shots/catalog_buildings.png";

        private static readonly (string folder, string fbx)[] Sets =
        {
            ("rural-set", "Rural_Building_Set.fbx"),
            ("midcity-set", "Midcity_Building_Set.fbx"),
        };

        /// <summary>Configures texture and model importers and remaps every FBX material. Safe to re-run.</summary>
        public static void Prepare()
        {
            Directory.CreateDirectory(MatRoot);
            AssetDatabase.Refresh();

            foreach (var (folder, fbx) in Sets)
            {
                string dir = $"{ModelRoot}/{folder}";
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                    ConfigureTexture(AssetDatabase.GUIDToAssetPath(guid));
                if (AssetImporter.GetAtPath($"{dir}/{fbx}") is ModelImporter importer)
                    ConfigureModel(dir, $"{dir}/{fbx}", importer);
            }
        }

        /// <summary>
        /// Instantiates one building from a set so its footprint is centred on <paramref name="pos"/> and its base
        /// sits at pos.y, at <paramref name="scale"/> times its imported size. Returns null and logs an error when the
        /// set or piece is missing.
        /// </summary>
        public static GameObject Place(string piece, Transform parent, Vector3 pos, float yaw = 0f, string name = null, float scale = 1f)
        {
            var source = FindPiece(piece);
            if (source == null)
            {
                Debug.LogError($"[BorderCheck] Building piece missing: {piece}");
                return null;
            }

            var go = Object.Instantiate(source.gameObject, parent);
            go.name = name ?? piece;
            go.transform.localScale = source.lossyScale * scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * source.rotation;
            go.transform.position = pos;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return go;
            var b = PolyHavenProps.WorldBounds(renderers);
            go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return go;
        }

        /// <summary>World-space size of a piece at its imported scale (for layout).</summary>
        public static Vector3 Size(string piece)
        {
            var source = FindPiece(piece);
            if (source == null) return Vector3.zero;
            var renderers = source.GetComponentsInChildren<Renderer>(true);
            return renderers.Length == 0 ? Vector3.zero : PolyHavenProps.WorldBounds(renderers).size;
        }

        private static Transform FindPiece(string piece)
        {
            foreach (var (folder, fbx) in Sets)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{folder}/{fbx}");
                var t = model != null ? model.transform.Find(piece) : null;
                if (t != null) return t;
            }
            return null;
        }

        // ---------------------------------------------------------------- catalog

        /// <summary>
        /// Renders every building piece into one contact sheet (Builds/Shots/catalog_buildings.png) and logs each
        /// cell's name and size, then reopens the BorderPost scene.
        /// </summary>
        [MenuItem("BorderCheck/Render Building Catalog")]
        public static void RenderCatalog()
        {
            Prepare();
            var pieces = new List<Transform>();
            foreach (var (folder, fbx) in Sets)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{folder}/{fbx}");
                if (model == null) continue;
                foreach (Transform child in model.transform)
                    if (child.GetComponentInChildren<Renderer>(true) != null) pieces.Add(child);
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);

            var cam = new GameObject("CatalogCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            cam.fieldOfView = 35f;
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();

            const int cw = 400, ch = 260, cols = 6;
            int rows = Mathf.Max(1, (pieces.Count + cols - 1) / cols);
            var sheet = new Texture2D(cw * cols, ch * rows, TextureFormat.RGB24, false);
            var rt = new RenderTexture(cw, ch, 24) { antiAliasing = 4 };
            var cell = new Texture2D(cw, ch, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            for (int i = 0; i < pieces.Count; i++)
            {
                var go = Object.Instantiate(pieces[i].gameObject);
                go.transform.SetPositionAndRotation(pieces[i].position, pieces[i].rotation);
                go.transform.localScale = pieces[i].lossyScale;
                var b = PolyHavenProps.WorldBounds(go.GetComponentsInChildren<Renderer>(true));
                float dist = b.extents.magnitude / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                var dir = Quaternion.Euler(18f, 35f, 0f) * Vector3.back;
                cam.transform.position = b.center - dir * dist;
                cam.transform.LookAt(b.center);
                cam.farClipPlane = dist * 3f;
                cam.Render();
                RenderTexture.active = rt;
                cell.ReadPixels(new Rect(0, 0, cw, ch), 0, 0);
                cell.Apply();
                RenderTexture.active = null;
                int col = i % cols, row = rows - 1 - i / cols;
                sheet.SetPixels(col * cw, row * ch, cw, ch, cell.GetPixels());
                Debug.Log($"[BorderCheck] Catalog {i}: {pieces[i].name} size {b.size.x:F1} x {b.size.y:F1} x {b.size.z:F1} m");
                Object.DestroyImmediate(go);
            }

            sheet.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            File.WriteAllBytes(CatalogPath, sheet.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(sheet);
            Object.DestroyImmediate(cell);
            Debug.Log($"[BorderCheck] Building catalog written to {CatalogPath} ({pieces.Count} pieces)");
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/BorderPost.unity");
        }

        // ---------------------------------------------------------------- import settings

        private static void ConfigureTexture(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return;
            bool normal = Path.GetFileNameWithoutExtension(path).ToLowerInvariant().EndsWith("_nrm");
            bool changed = false;
            if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            var android = ti.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6 || android.maxTextureSize != 1024)
            {
                android.name = "Android";
                android.overridden = true;
                android.maxTextureSize = 1024;
                android.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(android);
                changed = true;
            }
            if (changed) ti.SaveAndReimport();
        }

        private static void ConfigureModel(string dir, string fbx, ModelImporter importer)
        {
            bool changed = false;
            void Set<T>(T current, T wanted, System.Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }

            Set(importer.importCameras, false, v => importer.importCameras = v);
            Set(importer.importLights, false, v => importer.importLights = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            Set(importer.isReadable, false, v => importer.isReadable = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.generateMeshLods, true, v => importer.generateMeshLods = v);
            if (changed) importer.SaveAndReimport();

            var names = new HashSet<string>();
            foreach (var kv in importer.GetExternalObjectMap())
                if (kv.Key.type == typeof(Material)) names.Add(kv.Key.name);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m != null && AssetDatabase.GetAssetPath(m) == fbx) names.Add(m.name);

            bool remapped = false;
            var map = importer.GetExternalObjectMap();
            foreach (var n in names)
            {
                var mat = BuildMaterial(dir, n);
                var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), n);
                if (map.TryGetValue(key, out var existing) && existing == mat) continue;
                importer.AddRemap(key, mat);
                remapped = true;
            }
            if (remapped) importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- materials

        private static Material BuildMaterial(string dir, string fbxMaterial)
        {
            string safe = new string(fbxMaterial.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            string path = $"{MatRoot}/M_Bld_{safe}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }

            var dif = FindTexture(dir, fbxMaterial, "_dif");
            var nrm = FindTexture(dir, fbxMaterial, "_nrm");
            m.SetTexture("_BaseMap", dif);
            // Untextured slots (the set's generic "Material #n") get weathered concrete grey.
            m.SetColor("_BaseColor", dif != null ? new Color(0.85f, 0.85f, 0.83f) : new Color(0.42f, 0.42f, 0.4f));
            m.SetTexture("_BumpMap", nrm);
            if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.22f); // rain-damp render and brick, not glossy
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Texture whose name starts with the material name and contains the given suffix, any extension.</summary>
        private static Texture2D FindTexture(string dir, string fbxMaterial, string suffix)
        {
            string texDir = $"{dir}/textures";
            if (!Directory.Exists(texDir)) return null;
            string prefix = fbxMaterial.ToLowerInvariant();
            var file = Directory.GetFiles(texDir)
                .Where(f => !f.EndsWith(".meta"))
                .Select(Path.GetFileName)
                .FirstOrDefault(f =>
                {
                    string l = f.ToLowerInvariant();
                    return l.StartsWith(prefix) && Path.GetFileNameWithoutExtension(l).EndsWith(suffix);
                });
            return file == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{file}");
        }
    }
}
