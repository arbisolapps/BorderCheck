using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Imports the CC0 Poly Haven models under Art/Models/PolyHaven for mobile and places them in a scene.
    /// Each model folder holds {id}_1k.fbx plus Textures/ with *_diff_1k, *_nor_gl_1k and *_ms_1k (URP metallic +
    /// smoothness, packed by the download script). FBX materials are remapped to URP Lit materials built here.
    /// </summary>
    public static class PolyHavenProps
    {
        private const string ModelRoot = "Assets/_Project/Art/Models/PolyHaven";
        private const string MatRoot = "Assets/_Project/Art/Materials/PolyHaven";

        public enum Align { Bottom, Top }

        /// <summary>Configures texture and model importers and remaps every FBX material. Safe to re-run.</summary>
        public static void Prepare()
        {
            Directory.CreateDirectory(MatRoot);
            AssetDatabase.Refresh();

            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelRoot }))
                ConfigureTexture(AssetDatabase.GUIDToAssetPath(guid));

            foreach (var dir in Directory.GetDirectories(ModelRoot))
            {
                string id = System.IO.Path.GetFileName(dir);
                string fbx = $"{ModelRoot}/{id}/{id}_1k.fbx";
                if (AssetImporter.GetAtPath(fbx) is ModelImporter importer)
                    ConfigureModel(id, fbx, importer);
            }
        }

        /// <summary>
        /// Instantiates a model so its bounds are centred on <paramref name="pos"/> in X/Z and its bottom (or top)
        /// sits at pos.y. Pivots differ between Poly Haven models, so placement works from the rendered bounds.
        /// </summary>
        public static GameObject Place(string id, Transform parent, Vector3 pos, float yaw = 0f, float pitch = 0f,
            Align align = Align.Bottom, bool castShadows = true, float scale = 1f, string name = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{id}/{id}_1k.fbx");
            if (model == null)
            {
                Debug.LogError($"[BorderCheck] Poly Haven model missing: {id}");
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = name ?? id;
            go.transform.SetParent(parent, false);
            // Keep the model's own root scale: centimetre FBX files carry x100 there.
            go.transform.localScale *= scale;
            go.transform.rotation = Quaternion.Euler(pitch, yaw, 0f) * go.transform.rotation;
            go.transform.position = pos;

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            var b = WorldBounds(renderers);
            float targetY = align == Align.Bottom ? b.min.y : b.max.y;
            go.transform.position += new Vector3(pos.x - b.center.x, pos.y - targetY, pos.z - b.center.z);
            return go;
        }

        public static Bounds WorldBounds(Renderer[] renderers)
        {
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        // ---------------------------------------------------------------- import settings

        private static void ConfigureTexture(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return;
            string file = System.IO.Path.GetFileName(path);
            bool normal = file.Contains("_nor_");
            bool linear = file.Contains("_ms_") || file.Contains("_mask");
            bool foliageCutout = file.EndsWith("_diff_1k.png");

            bool changed = false;
            if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
            if (!normal && ti.sRGBTexture == linear) { ti.sRGBTexture = !linear; changed = true; }
            if (foliageCutout && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            // Android: 512 px ASTC 8x8 keeps the APK small and 2 GB phones well inside texture memory; these props
            // are seen at a few metres at most (approved 2026-12-17, APK size pass).
            var android = ti.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.format != TextureImporterFormat.ASTC_8x8 || android.maxTextureSize != 512)
            {
                android.name = "Android";
                android.overridden = true;
                android.maxTextureSize = 512;
                android.format = TextureImporterFormat.ASTC_8x8;
                ti.SetPlatformTextureSettings(android);
                changed = true;
            }
            if (changed) ti.SaveAndReimport();
        }

        private static void ConfigureModel(string id, string fbx, ModelImporter importer)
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
            Set(importer.importBlendShapes, false, v => importer.importBlendShapes = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            Set(importer.isReadable, false, v => importer.isReadable = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            // Unity generates lighter Mesh LODs on import, so dense scans cost less at a distance.
            Set(importer.generateMeshLods, true, v => importer.generateMeshLods = v);
            if (changed) importer.SaveAndReimport();

            // Material names from earlier remaps plus any still-embedded materials on the model.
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
                var mat = BuildMaterial(id, n);
                var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), n);
                if (map.TryGetValue(key, out var existing) && existing == mat) continue;
                importer.AddRemap(key, mat);
                remapped = true;
            }
            if (remapped) importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- materials

        private static Material BuildMaterial(string id, string fbxMaterial)
        {
            string lower = fbxMaterial.ToLowerInvariant();
            if (lower.EndsWith("_glass")) return Glass();
            if (lower.EndsWith("_bulb") || lower.EndsWith("_light")) return Bulb();

            string texDir = $"{ModelRoot}/{id}/Textures";
            string set = PickTextureSet(id, fbxMaterial, texDir);
            var m = GetOrCreate($"M_PH_{fbxMaterial}");

            var diff = LoadTex(texDir, set, "diff");
            var nor = LoadTex(texDir, set, "nor_gl");
            var ms = LoadTex(texDir, set, "ms");
            var emi = LoadTex(texDir, set, "emissive");

            bool isFoliage = id.StartsWith("shrub_") || id.StartsWith("fern_") || id.StartsWith("weed_");
            m.SetTexture("_BaseMap", diff);
            m.SetColor("_BaseColor", isFoliage ? new Color(0.82f, 0.86f, 0.80f) : Color.white);
            m.SetTexture("_BumpMap", nor);
            SetKeyword(m, "_NORMALMAP", nor != null);
            m.SetTexture("_MetallicGlossMap", ms);
            SetKeyword(m, "_METALLICSPECGLOSSMAP", ms != null);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", ms != null ? 1f : (isFoliage ? 0.14f : 0.35f));

            m.SetFloat("_AlphaClip", isFoliage ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.38f);
            SetKeyword(m, "_ALPHATEST_ON", isFoliage);
            m.SetOverrideTag("RenderType", isFoliage ? "TransparentCutout" : "Opaque");
            m.renderQueue = isFoliage ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            m.SetFloat("_Cull", isFoliage ? 0f : 2f);
            m.doubleSidedGI = isFoliage;

            if (emi != null)
            {
                m.SetTexture("_EmissionMap", emi);
                m.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.55f) * 2.5f);
                m.EnableKeyword("_EMISSION");
                // URP keeps _EMISSION on only when RealtimeDirectEmission is set; without it material validation strips the glow.
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Texture prefix for an FBX material: exact match, then a longer variant, then the model's own set.</summary>
        private static string PickTextureSet(string id, string fbxMaterial, string texDir)
        {
            var sets = Directory.GetFiles(texDir)
                .Select(System.IO.Path.GetFileName)
                .Where(f => f.Contains("_diff_1k.") && !f.EndsWith(".meta"))
                .Select(f => f.Substring(0, f.IndexOf("_diff_1k.", System.StringComparison.Ordinal)))
                .Where(s => !s.EndsWith("_glass"))
                .OrderBy(s => s.Length)
                .ToList();
            return sets.FirstOrDefault(s => s == fbxMaterial)
                   ?? sets.FirstOrDefault(s => s.StartsWith(fbxMaterial))
                   ?? sets.FirstOrDefault(s => s == id)
                   ?? sets.First();
        }

        private static Texture2D LoadTex(string dir, string set, string kind)
        {
            foreach (var ext in new[] { "jpg", "png" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_{kind}_1k.{ext}");
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Shared dark, slightly green window glass (alpha blended, no depth write).</summary>
        public static Material Glass()
        {
            var m = GetOrCreate("M_PH_Glass");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.55f, 0.6f, 0.58f, 0.28f));
            m.SetFloat("_Smoothness", 0.95f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Bulb()
        {
            var m = GetOrCreate("M_PH_Bulb");
            m.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f));
            m.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.45f) * 4f);
            m.EnableKeyword("_EMISSION");
            // URP keeps _EMISSION on only when RealtimeDirectEmission is set; without it material validation strips the glow.
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreate(string name)
        {
            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }
    }
}
