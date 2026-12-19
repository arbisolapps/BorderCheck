using System;
using System.Collections.Generic;
using System.Linq;
using BorderCheck.Contraband;
using BorderCheck.Core;
using BorderCheck.Vehicle;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Turns the imported FBX vehicles under Art/Models/Cars into game-ready prefabs: metre scale, URP materials,
    /// spinning wheels, hinged hood and trunk with <see cref="ContrabandStash"/>, camera anchors, headlights, LODs
    /// and paint slots for <see cref="VehicleAppearance"/>. Safe to re-run: prefabs and materials are overwritten in place.
    /// </summary>
    /// <remarks>The static caches are editor-session caches, cleared at the start of <see cref="BuildAll"/>, not Play-mode state.</remarks>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class VehiclePrefabs
    {
        private const string CarsRoot = "Assets/_Project/Art/Models/Cars";
        private const string SharedTextures = CarsRoot + "/_Shared/textures";
        private const string MatRoot = "Assets/_Project/Art/Materials/Vehicles";
        private const string PrefabRoot = "Assets/_Project/Prefabs/Vehicles";
        private const int IgnoreRaycastLayer = 2;

        private enum Kind { Generic, Paint, Badges, Plate, Tyre, Bottom, Interior, Lights, Glass }

        private sealed class Spec
        {
            public string Name;
            public string Fbx;
            public bool Gaz;
            public bool CargoBox;
            public string DefaultPaintHex;
        }

        private struct Resolved
        {
            public Material Material;
            public Kind Kind;
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Name = "Veh_Ukrainer79", Fbx = "ukrainer-79/zaz_968.fbx", DefaultPaintHex = "#4F748D" },
            new Spec { Name = "Veh_FairheavenLT80", Fbx = "fairheaven-lt-80/Fairheaven_LT80.fbx", DefaultPaintHex = "#7A433E" },
            new Spec { Name = "Veh_Shvan92", Fbx = "shvan-92/CHVAN_panel_MODEL.fbx", CargoBox = true, DefaultPaintHex = "#8A8B82" },
            new Spec { Name = "Veh_Riverside88", Fbx = "riverside-88/Riverside88.fbx", DefaultPaintHex = "#5A6A5C" },
            new Spec { Name = "Veh_Gaz53", Fbx = "gaz-53/GAZ53.fbx", Gaz = true, CargoBox = true, DefaultPaintHex = "#56684C" },
            new Spec { Name = "Veh_FairheavenSW84", Fbx = "fairheaven-sw-84/PioneerSW80.fbx", DefaultPaintHex = "#9B835E" },
            new Spec { Name = "Veh_LightbodyFlatbed90", Fbx = "lightbody-90-md-flatbed/Utility90_Flatbed.fbx", CargoBox = true, DefaultPaintHex = "#5D6A75" },
        };

        private static readonly Dictionary<string, List<string>> TextureIndex = new Dictionary<string, List<string>>();
        private static Texture2D _grime;

        /// <summary>Builds/overwrites one prefab per vehicle under Assets/_Project/Prefabs/Vehicles/, returns them in queue order.</summary>
        public static GameObject[] BuildAll()
        {
            TextureIndex.Clear();
            EnsureFolder(MatRoot);
            EnsureFolder(PrefabRoot);

            ConfigureTextures();
            _grime = VehicleWear.GrimeTexture();
            foreach (var spec in Specs) ConfigureModel($"{CarsRoot}/{spec.Fbx}");
            AssetDatabase.Refresh();

            var result = new List<GameObject>();
            foreach (var spec in Specs)
            {
                try
                {
                    var prefab = BuildVehicle(spec);
                    if (prefab != null) result.Add(prefab);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[BorderCheck] Vehicle prefab {spec.Name} failed: {e}");
                }
            }

            AssetDatabase.SaveAssets();
            return result.ToArray();
        }

        // ---------------------------------------------------------------- import settings

        private static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { CarsRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;

                string file = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool normal = file.Contains("nrm") || file.Contains("normal");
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
        }

        private static void ConfigureModel(string fbx)
        {
            if (AssetImporter.GetAtPath(fbx) is not ModelImporter importer)
            {
                Debug.LogError($"[BorderCheck] Vehicle model missing: {fbx}");
                return;
            }

            bool changed = false;
            void Set<T>(T current, T wanted, Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }

            // 1 unit = 1 m: the file's own unit (cm for the Zhabotinsky cars, m for the Blender GAZ) is honoured.
            Set(importer.useFileScale, true, v => importer.useFileScale = v);
            Set(importer.globalScale, 1f, v => importer.globalScale = v);
            // Materials are imported only so each submesh keeps its source name; the prefab builder replaces them
            // with its own URP materials (with None Unity drops the names and every slot becomes a default material).
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => importer.materialImportMode = v);
            Set(importer.importCameras, false, v => importer.importCameras = v);
            Set(importer.importLights, false, v => importer.importLights = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.importBlendShapes, false, v => importer.importBlendShapes = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            Set(importer.isReadable, false, v => importer.isReadable = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.meshCompression, ModelImporterMeshCompression.Medium, v => importer.meshCompression = v);
            if (changed) importer.SaveAndReimport();
        }

        // ---------------------------------------------------------------- vehicle build

        private static GameObject BuildVehicle(Spec spec)
        {
            string fbxPath = $"{CarsRoot}/{spec.Fbx}";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null)
            {
                Debug.LogError($"[BorderCheck] {spec.Name}: model not found at {fbxPath}");
                return null;
            }

            var root = new GameObject(spec.Name);
            try
            {
                var wrapper = new GameObject("Model").transform;
                wrapper.SetParent(root.transform, false);
                var clone = (GameObject)Object.Instantiate(model);
                clone.name = "Mesh";
                clone.transform.SetParent(wrapper, false);

                RemoveJunk(clone);
                var renderers = clone.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogError($"[BorderCheck] {spec.Name}: model has no renderers.");
                    return null;
                }

                NormaliseScale(spec, wrapper, renderers);
                Orient(spec, wrapper, clone.transform, renderers);

                // Materials first: wheel detection and LOD grouping use the slot kinds.
                var kinds = new Dictionary<Renderer, HashSet<Kind>>();
                var paintSlots = new List<(Renderer renderer, int index)>();
                var tyreSlots = new List<(Renderer renderer, int index)>();
                AssignMaterials(spec, renderers, kinds, paintSlots, tyreSlots);

                // Ground the wheels and centre the vehicle between the axles.
                var wheelGroups = DetectWheels(spec, renderers, kinds, out float wheelRadius, out int wheelCount);
                GroundAndCentre(wrapper, renderers, wheelGroups);
                var wheelPivots = BuildWheelPivots(root.transform, wheelGroups);
                if (wheelCount < 4)
                    Debug.LogError($"[BorderCheck] {spec.Name}: only {wheelCount} wheel(s) found, expected 4. Check the FBX hierarchy.");

                Bounds body = BoundsOf(renderers);
                Debug.Log($"[BorderCheck] {spec.Name}: length {body.size.z:F2} m, width {body.size.x:F2} m, height {body.size.y:F2} m, wheels {wheelCount}, radius {wheelRadius:F2} m.");
                if (body.size.z < 3.5f || body.size.z > 7f)
                    Debug.LogWarning($"[BorderCheck] {spec.Name}: length {body.size.z:F2} m is outside the expected 3.5-7 m range.");

                // Lids: bounds are taken before they are reparented.
                var hood = BuildLid(spec, root.transform, clone.transform, "Hinge_Hood", "Hood", body, true);
                var trunk = BuildLid(spec, root.transform, clone.transform, "Hinge_Trunk", "Trunk", body, false);

                Transform cargo = null;
                if (spec.CargoBox) cargo = BuildCargoBox(spec, root.transform, clone.transform, body);
                BuildStashSpots(spec, root.transform, new[] { hood, trunk, cargo }, body);
                BuildPlateMounts(spec, root.transform, body);

                // "steer" also matches the Ukrainer's misspelt "Steernig_Wheel".
                Vector3? steering = FindPartCentre(clone.transform, "steer");
                BuildAnchors(spec, root.transform, body, hood, trunk, steering);
                BuildCabin(spec, root.transform, body, steering);

                var mud = BuildMudLayer(spec, root.transform, renderers, kinds, wheelGroups, wheelPivots, wheelRadius, body);

                BuildHeadlights(spec, root.transform, body);
                BuildTaillights(spec, root.transform, body);
                BuildContactShadow(root.transform, body);
                BuildExhaustVapor(root.transform, body);
                BuildDriverSilhouette(spec, root.transform, body, steering);
                ApplyTierOptional(clone.transform, root.transform.Find(SearchCovers.CabinSpotName) != null);
                ApplyShadows(renderers, kinds);

                BuildBodyCollider(root.transform, body);
                BuildLods(root, kinds);

                var panels = new[] { hood, trunk }.Where(t => t != null).ToArray();
                WireComponents(root, wheelPivots, wheelRadius, paintSlots, tyreSlots, panels, mud.gameObject);

                if (hood == null) Debug.LogWarning($"[BorderCheck] {spec.Name}: no hood part found, no Hinge_Hood created.");
                if (trunk == null && !spec.CargoBox) Debug.LogWarning($"[BorderCheck] {spec.Name}: no trunk part found, no Hinge_Trunk created.");
                if (spec.CargoBox && cargo == null) Debug.LogWarning($"[BorderCheck] {spec.Name}: CargoBox could not be created.");

                string path = $"{PrefabRoot}/{spec.Name}.prefab";
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Removes imported lights/cameras, GAZ helper empties and the Ukrainer roll cage.</summary>
        private static void RemoveJunk(GameObject clone)
        {
            foreach (var l in clone.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            foreach (var c in clone.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c);

            var doomed = new List<GameObject>();
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == clone.transform) continue;
                string n = t.name.ToLowerInvariant();
                bool helper = n == "point" || n.StartsWith("area") || n == "camera" || n == "lamp";
                bool cage = n.Contains("rollcage");
                if (cage || (helper && t.GetComponentInChildren<Renderer>(true) == null))
                    doomed.Add(t.gameObject);
            }
            foreach (var go in doomed)
                if (go != null) Object.DestroyImmediate(go);
        }

        /// <summary>The importer already works in metres; this only rescues a model whose measured length is far off.</summary>
        private static void NormaliseScale(Spec spec, Transform wrapper, Renderer[] renderers)
        {
            Bounds b = BoundsOf(renderers);
            float length = Mathf.Max(b.size.x, b.size.z);
            if (length >= 2.5f && length <= 9f) return;

            float factor = Mathf.Pow(10f, Mathf.Round(Mathf.Log10(5f / Mathf.Max(length, 1e-4f))));
            wrapper.localScale *= factor;
            Debug.LogWarning($"[BorderCheck] {spec.Name}: measured length {length:F3} m after import, applied x{factor} correction.");
        }

        /// <summary>Lengthwise along Z, nose towards +Z (decided from hood, windscreen, trunk and cab-door positions).</summary>
        private static void Orient(Spec spec, Transform wrapper, Transform clone, Renderer[] renderers)
        {
            Bounds b = BoundsOf(renderers);
            if (b.size.y > b.size.x && b.size.y > b.size.z)
                Debug.LogError($"[BorderCheck] {spec.Name}: tallest axis is not Y ({b.size}); the FBX axis conversion needs a manual look.");

            if (b.size.x > b.size.z) wrapper.Rotate(0f, 90f, 0f, Space.World);

            b = BoundsOf(renderers);
            float score = 0f;
            void Cue(string key, float weight)
            {
                var c = FindPartCentre(clone, key);
                if (c.HasValue) score += (c.Value.z - b.center.z) * weight;
            }
            Cue("hood", 1f);
            Cue("windshield", 1f);
            Cue("windscreen", 1f);
            Cue("trunk", -1f);
            if (spec.Gaz)
            {
                foreach (var t in clone.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if ((n == "dl" || n == "dr") && TryBounds(t, out var db)) score += db.center.z - b.center.z;
                }
            }

            if (Mathf.Abs(score) < 1e-3f)
                Debug.LogWarning($"[BorderCheck] {spec.Name}: could not tell which end is the front; check the nose points to +Z.");
            else if (score < 0f)
                wrapper.Rotate(0f, 180f, 0f, Space.World);
        }

        // ---------------------------------------------------------------- materials

        private static void AssignMaterials(Spec spec, Renderer[] renderers, Dictionary<Renderer, HashSet<Kind>> kinds,
            List<(Renderer, int)> paintSlots, List<(Renderer, int)> tyreSlots)
        {
            foreach (var r in renderers)
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                var set = new HashSet<Kind>();
                for (int i = 0; i < src.Length; i++)
                {
                    var res = Resolve(spec, src[i] != null ? src[i].name : string.Empty);
                    dst[i] = res.Material;
                    set.Add(res.Kind);
                    if (res.Kind == Kind.Paint) paintSlots.Add((r, i));
                    else if (res.Kind == Kind.Tyre) tyreSlots.Add((r, i));
                }
                r.sharedMaterials = dst;
                kinds[r] = set;
            }
        }

        private static Resolved Resolve(Spec spec, string rawName)
        {
            string name = CleanMaterialName(rawName);
            string lower = name.ToLowerInvariant();

            Kind kind = Kind.Generic;
            string[] dif;
            string[] nrm;
            string tag = spec.Gaz ? "Gaz" : null;

            if (spec.Gaz)
            {
                string gazPrefix = "gaz" + lower;
                dif = new[] { gazPrefix + "_diffuse" };
                nrm = new[] { gazPrefix + "_normal" };
                if (lower == "kabina" || lower == "dveri" || lower == "kuzov") kind = Kind.Paint;
                else if (lower == "fari") kind = Kind.Lights;
                else if (lower == "glass") kind = Kind.Glass;
                else if (lower == "kolesa") kind = Kind.Tyre;
            }
            else
            {
                dif = new[] { name + "_dif", name + "_diffuse" };
                nrm = new[] { name + "_nrm", name + "_normal" };
                if (lower.Contains("transp") || (lower.Contains("glass") && lower.Contains("trans"))) kind = Kind.Glass;
                else if (lower.Contains("bodymat"))
                {
                    kind = Kind.Paint;
                    dif = new[] { "Generic_bodymat_dif" };
                    nrm = new[] { "Generic_bodymat_NRM" };
                }
                else if (lower.Contains("lights_and_glass")) kind = Kind.Lights;
                else if (lower.Contains("carbadges")) kind = Kind.Badges;
                else if (lower.Contains("numberplate")) kind = Kind.Plate;
                else if (lower.Contains("tire") || lower.Contains("tyre")) kind = Kind.Tyre;
                else if (lower.Contains("ucb_bottom")) kind = Kind.Bottom;
                else if (lower.Contains("ucb_interior")) kind = Kind.Interior;
            }

            if (kind == Kind.Glass) return new Resolved { Material = GlassMaterial(), Kind = kind };

            string difPath = FindTexture(spec, dif);
            string nrmPath = FindTexture(spec, nrm);
            var difTex = difPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(difPath) : null;
            var nrmTex = nrmPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath) : null;

            // Paint materials get a per-vehicle key so each car carries its own weathered default Soviet tint.
            string key;
            if (kind == Kind.Paint)
            {
                key = "Paint_" + spec.Name;
            }
            else if (difPath != null)
            {
                bool shared = difPath.StartsWith(SharedTextures, StringComparison.OrdinalIgnoreCase);
                key = System.IO.Path.GetFileNameWithoutExtension(difPath) + (shared ? string.Empty : "_" + spec.Name);
            }
            else
            {
                key = (string.IsNullOrEmpty(name) ? "Default" : name) + "_" + spec.Name;
            }

            var mat = GetOrCreate($"M_Veh_{kind}_{Sanitize(key)}");
            ConfigureOpaque(mat, spec, kind, difTex, nrmTex);
            return new Resolved { Material = mat, Kind = kind };
        }

        private static void ConfigureOpaque(Material m, Spec spec, Kind kind, Texture2D dif, Texture2D nrm)
        {
            float smoothness;
            float metallic;
            Color tint = Color.white;
            switch (kind)
            {
                case Kind.Paint:
                    // Defaults for a middling used car; VehicleAppearance varies both per spawn.
                    smoothness = 0.42f;
                    metallic = 0.12f;
                    if (!string.IsNullOrEmpty(spec.DefaultPaintHex) && ColorUtility.TryParseHtmlString(spec.DefaultPaintHex, out var pcol))
                        tint = pcol;
                    else
                        tint = new Color(0.45f, 0.52f, 0.58f);
                    break;
                case Kind.Tyre: smoothness = 0.22f; metallic = 0f; tint = new Color(0.32f, 0.32f, 0.32f); break;
                case Kind.Lights: smoothness = 0.85f; metallic = 0f; break;
                case Kind.Badges: smoothness = 0.65f; metallic = 0.5f; break;
                case Kind.Plate: smoothness = 0.35f; metallic = 0f; break;
                // Grimy but light enough that the pit lamps and the torch pick out axles, exhaust and tank.
                case Kind.Bottom: smoothness = 0.25f; metallic = 0.15f; tint = new Color(0.38f, 0.37f, 0.35f); break;
                case Kind.Interior: smoothness = 0.22f; metallic = 0f; tint = new Color(0.42f, 0.4f, 0.38f); break;
                default: smoothness = 0.35f; metallic = 0f; break;
            }
            if (dif == null && kind != Kind.Paint) tint = new Color(0.22f, 0.21f, 0.2f);

            m.SetTexture("_BaseMap", dif);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", nrm);
            SetKeyword(m, "_NORMALMAP", nrm != null);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Surface", 0f);
            m.DisableKeyword("_EMISSION");

            // Road grime, dust and rust specks over the paint (URP Lit detail albedo, scaled: 0 = clean, 1 = full).
            bool paint = kind == Kind.Paint;
            m.SetTexture("_DetailAlbedoMap", paint ? _grime : null);
            m.SetTextureScale("_DetailAlbedoMap", VehicleWear.GrimeTiling);
            m.SetFloat("_DetailAlbedoMapScale", paint ? 0.6f : 1f);
            SetKeyword(m, "_DETAIL_SCALED", paint);
            SetKeyword(m, "_DETAIL_MULX2", false);
            // Rain beads on the paint: the detail normal (sampled anyway with the grime), flat until VehicleAppearance
            // raises its strength per car in the wet.
            m.SetTexture("_DetailNormalMap", paint ? WetLook.DropletNormal() : null);
            m.SetFloat("_DetailNormalMapScale", 0f);
            EditorUtility.SetDirty(m);
        }

        private static Material GlassMaterial()
        {
            var m = GetOrCreate("M_Veh_Glass");
            m.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.17f, 0.35f));
            m.SetFloat("_Smoothness", 0.9f);
            m.SetFloat("_Metallic", 0f);
            // Rain beads on the windows: flat until VehicleAppearance raises the strength per car in the wet.
            m.SetTexture("_BumpMap", WetLook.DropletNormal());
            m.SetTextureScale("_BaseMap", WetLook.GlassTiling);
            m.SetFloat("_BumpScale", 0f);
            m.EnableKeyword("_NORMALMAP");
            UrpSurface.Transparent(m, UrpSurface.Blend.Alpha, preserveSpecular: true, queueOffset: 0);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static string CleanMaterialName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string n = raw.Trim();
            // Unity appends " 1" / ".001" when it dedupes names; neither belongs to the texture prefix.
            int dot = n.LastIndexOf('.');
            if (dot > 0 && n.Substring(dot + 1).All(char.IsDigit)) n = n.Substring(0, dot);
            if (n.EndsWith(" (Instance)")) n = n.Substring(0, n.Length - 11);
            return n;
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

        private static string Sanitize(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
            return sb.ToString();
        }

        /// <summary>
        /// Finds a texture by case-insensitive file-name prefix (accepting dedupe suffixes such as _067ba9 and any of
        /// png/jpg/jpeg) in the car's own texture folder first, then the shared folder.
        /// </summary>
        private static string FindTexture(Spec spec, string[] prefixes)
        {
            string carDir = $"{CarsRoot}/{System.IO.Path.GetDirectoryName(spec.Fbx).Replace('\\', '/')}";
            var dirs = new[] { carDir + "/textures", carDir, SharedTextures };
            foreach (var prefix in prefixes)
            {
                if (string.IsNullOrEmpty(prefix)) continue;
                string p = prefix.ToLowerInvariant();
                foreach (var dir in dirs)
                {
                    string best = null;
                    foreach (var path in TexturesIn(dir))
                    {
                        string file = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                        if (file == p) return path;
                        if (file.StartsWith(p, StringComparison.Ordinal) && (best == null || file.Length < System.IO.Path.GetFileNameWithoutExtension(best).Length))
                            best = path;
                    }
                    if (best != null) return best;
                }
            }
            return null;
        }

        private static List<string> TexturesIn(string dir)
        {
            if (TextureIndex.TryGetValue(dir, out var list)) return list;
            list = new List<string>();
            if (AssetDatabase.IsValidFolder(dir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    // Direct children only: "carDir" must not swallow the textures subfolder twice.
                    if (System.IO.Path.GetDirectoryName(path).Replace('\\', '/') == dir) list.Add(path);
                }
            }
            TextureIndex[dir] = list;
            return list;
        }

        // ---------------------------------------------------------------- wheels

        /// <summary>
        /// Groups wheel renderers per corner by position. A mesh that spans the whole track (both wheels of an axle in one
        /// mesh) forms a centre group and counts as two wheels.
        /// </summary>
        private static Dictionary<(int x, int z), List<Renderer>> DetectWheels(Spec spec, Renderer[] renderers,
            Dictionary<Renderer, HashSet<Kind>> kinds, out float radius, out int wheelCount)
        {
            Bounds all = BoundsOf(renderers);
            var bodies = new List<Renderer>();
            var extras = new List<Renderer>();

            foreach (var r in renderers)
            {
                string n = r.name.ToLowerInvariant();
                bool nameHit = (n.Contains("wheel") || n.Contains("kolesa") || n.Contains("tire") || n.Contains("tyre") || n.Contains("hubcap"))
                               && !n.Contains("steer") && !n.Contains("well") && !n.Contains("arch");
                if (!nameHit && spec.Gaz) nameHit = n == "fl" || n == "fr" || n == "rl" || n == "rr";
                if (!nameHit)
                {
                    bool allTyre = kinds.TryGetValue(r, out var set) && set.Count == 1 && set.Contains(Kind.Tyre);
                    if (!allTyre) continue;
                }

                Bounds b = r.bounds;
                bool lowEnough = b.center.y - all.min.y < 0.9f;
                if (b.size.y >= 0.4f && lowEnough) bodies.Add(r);
                else if (lowEnough) extras.Add(r);
            }

            var groups = new Dictionary<(int x, int z), List<Renderer>>();
            radius = 0.33f;
            wheelCount = 0;
            if (bodies.Count == 0) return groups;

            float midX = bodies.Average(r => r.bounds.center.x);
            float midZ = bodies.Average(r => r.bounds.center.z);
            float width = Mathf.Max(all.size.x, 0.1f);

            (int, int) KeyOf(Bounds b)
            {
                int xs = b.size.x > 0.55f * width ? 0 : (b.center.x > midX ? 1 : -1);
                int zs = b.center.z > midZ ? 1 : -1;
                return (xs, zs);
            }

            var radii = new List<float>();
            foreach (var r in bodies)
            {
                var key = KeyOf(r.bounds);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Renderer>();
                list.Add(r);
                if (key.Item1 != 0) radii.Add(r.bounds.size.y * 0.5f);
                else Debug.Log($"[BorderCheck] {spec.Name}: mesh '{r.name}' contains several wheels (spans the track); it spins as one unit.");
            }

            foreach (var r in extras)
            {
                (int x, int z) best = default;
                float bestDist = 0.6f;
                bool found = false;
                foreach (var kv in groups)
                {
                    float d = (BoundsOf(kv.Value).center - r.bounds.center).magnitude;
                    if (d < bestDist) { bestDist = d; best = kv.Key; found = true; }
                }
                if (found) groups[best].Add(r);
                else
                {
                    // A corner whose only wheel part is small (hubcap-only) still needs a spinning pivot.
                    var key = KeyOf(r.bounds);
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Renderer>();
                    list.Add(r);
                }
            }

            if (radii.Count > 0) radius = radii.Average();
            wheelCount = groups.Keys.Sum(k => k.x == 0 ? 2 : 1);
            return groups;
        }

        private static void GroundAndCentre(Transform wrapper, Renderer[] renderers, Dictionary<(int x, int z), List<Renderer>> wheelGroups)
        {
            Vector3 offset;
            if (wheelGroups.Count > 0)
            {
                var wheels = wheelGroups.Values.SelectMany(l => l).ToList();
                float minY = wheels.Min(r => r.bounds.min.y);
                Bounds all = BoundsOf(renderers);
                float midZ = wheelGroups.Values.Average(l => BoundsOf(l).center.z);
                offset = new Vector3(all.center.x, minY, midZ);
            }
            else
            {
                Bounds all = BoundsOf(renderers);
                offset = new Vector3(all.center.x, all.min.y, all.center.z);
            }
            wrapper.position -= offset;
        }

        private static List<Transform> BuildWheelPivots(Transform root, Dictionary<(int x, int z), List<Renderer>> groups)
        {
            var pivots = new List<Transform>();
            foreach (var kv in groups.OrderByDescending(k => k.Key.z).ThenBy(k => k.Key.x))
            {
                string side = kv.Key.x < 0 ? "L" : kv.Key.x > 0 ? "R" : "C";
                var pivot = new GameObject($"Wheel_{(kv.Key.z > 0 ? "F" : "B")}{side}").transform;
                pivot.SetParent(root, false);
                pivot.position = BoundsOf(kv.Value).center;
                pivot.rotation = Quaternion.identity;

                var members = kv.Value.Select(r => r.transform).ToList();
                foreach (var t in members)
                {
                    // A hubcap that is a child of the wheel mesh already moves with it.
                    if (members.Any(o => o != t && t.IsChildOf(o))) continue;
                    t.SetParent(pivot, true);
                }
                pivots.Add(pivot);
            }
            return pivots;
        }

        // ---------------------------------------------------------------- hood, trunk, cargo

        /// <summary>
        /// Reparents a lid (and its badges / inner panel) under a hinge pivot and adds the stash. Returns the hinge, or
        /// null when the model has no such part.
        /// </summary>
        private static Transform BuildLid(Spec spec, Transform root, Transform clone, string hingeName, string stashId, Bounds body, bool isHood)
        {
            Func<string, bool> match = isHood
                ? n => n.Contains("hood")
                : n => n.Contains("trunk") || n.Contains("tailgate") || n.Contains("hatch");

            var parts = FindParts(clone, n => match(n) && !n.Contains("interior") && !n.Contains("floor") && !n.Contains("carpet"));
            if (parts.Count == 0) return null;

            var renderers = parts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Distinct().ToList();
            if (renderers.Count == 0) return null;
            Bounds lid = BoundsOf(renderers);

            // Badges that sit on the lid travel with it.
            Bounds near = lid;
            near.Expand(0.3f);
            foreach (var t in FindParts(clone, n => n.Contains("badge")))
            {
                if (parts.Any(p => t == p || t.IsChildOf(p))) continue;
                if (TryBounds(t, out var bb) && near.Contains(bb.center)) parts.Add(t);
            }
            // A number plate mounted on a tailgate swings up with it. The test is tight (plate centre within the
            // lid's own outline), so a plate on the bumper just under a saloon's boot lid stays on the body.
            Bounds onLid = lid;
            onLid.Expand(new Vector3(0.04f, 0.04f, 0.2f));
            foreach (var t in FindParts(clone, n => n.Contains("numberplate")))
            {
                if (parts.Any(p => t == p || t.IsChildOf(p))) continue;
                if (TryBounds(t, out var pb) && onLid.Contains(pb.center)) parts.Add(t);
            }
            renderers = parts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Distinct().ToList();
            lid = BoundsOf(renderers);

            bool frontHalf = lid.center.z > body.center.z;
            if (frontHalf != isHood)
                Debug.LogWarning($"[BorderCheck] {spec.Name}: {stashId} part '{parts[0].name}' sits in the {(frontHalf ? "front" : "rear")} half; orientation or naming may be wrong.");

            // Hood hinges on its rear edge, trunk on its front edge; both at the top.
            float hingeZ = isHood ? lid.min.z : lid.max.z;
            var hinge = new GameObject(hingeName).transform;
            hinge.SetParent(root, false);
            hinge.position = new Vector3(lid.center.x, lid.max.y, hingeZ);
            hinge.rotation = Quaternion.identity;

            foreach (var p in parts) p.SetParent(hinge, true);

            var box = hinge.gameObject.AddComponent<BoxCollider>();
            box.center = hinge.InverseTransformPoint(lid.center);
            box.size = new Vector3(Mathf.Max(lid.size.x, 0.2f), Mathf.Max(lid.size.y, 0.15f), Mathf.Max(lid.size.z, 0.2f));

            var stash = hinge.gameObject.AddComponent<ContrabandStash>();
            var so = new SerializedObject(stash);
            so.FindProperty("stashId").stringValue = stashId;
            so.FindProperty("pivotTransform").objectReferenceValue = hinge;
            // A rear lid hangs backwards from its hinge, so it swings the opposite way to a hood.
            so.FindProperty("openLocalEulerOffset").vector3Value = isHood ? new Vector3(-65f, 0f, 0f) : new Vector3(65f, 0f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return hinge;
        }

        /// <summary>Invisible tap box over the load area for vehicles without a trunk lid.</summary>
        private static Transform BuildCargoBox(Spec spec, Transform root, Transform clone, Bounds body)
        {
            Bounds area;
            var bed = FindParts(clone, n => n.Contains("flatbed") || n.Contains("bed") || n.Contains("platform") || n.Contains("cargo") || n.Contains("kuzov"))
                .SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Distinct().ToList();
            if (bed.Count > 0 && BoundsOf(bed).size.z < body.size.z * 0.9f)
            {
                area = BoundsOf(bed);
                area.Encapsulate(new Vector3(area.center.x, area.max.y + 1.0f, area.center.z));
            }
            else
            {
                float length = body.size.z * 0.55f;
                float minY = body.min.y + 0.9f;
                var centre = new Vector3(body.center.x, minY + 0.65f, body.min.z + length * 0.5f);
                area = new Bounds(centre, new Vector3(body.size.x * 0.92f, 1.3f, length));
            }

            var go = new GameObject("CargoBox");
            go.transform.SetParent(root, false);
            go.transform.position = area.center;
            var box = go.AddComponent<BoxCollider>();
            box.size = area.size;

            var stash = go.AddComponent<ContrabandStash>();
            var so = new SerializedObject(stash);
            so.FindProperty("stashId").stringValue = "CargoBox";
            so.FindProperty("pivotTransform").objectReferenceValue = go.transform;
            // The box is an invisible tap target, so it must not swing.
            so.FindProperty("openLocalEulerOffset").vector3Value = Vector3.zero;
            so.ApplyModifiedPropertiesWithoutUndo();
            return go.transform;
        }

        // ---------------------------------------------------------------- anchors, lights, colliders

        private static void BuildAnchors(Spec spec, Transform root, Bounds body, Transform hood, Transform trunk, Vector3? steering)
        {
            float height = body.size.y;
            float headY = Mathf.Max(1.05f, 0.84f * height);
            float driverZ = steering.HasValue ? steering.Value.z : body.center.z + body.size.z * 0.12f;
            float driverX = steering.HasValue ? steering.Value.x : -body.size.x * 0.25f;
            if (steering.HasValue && steering.Value.x > body.center.x)
                Debug.LogWarning($"[BorderCheck] {spec.Name}: steering wheel is on the right-hand side; the driver-window anchor stays on the left (booth) side.");

            // Driver window: outside the left (booth) side, a touch above the window's middle and 0.8 m out from
            // the glass (further out, the wide lens takes in the whole side of the car and the driver is lost),
            // pitched gently down (10 degrees) at the driver's face and chest. Aimed slightly towards the
            // back seat so the driver sits left of centre, clear of the action bar along the bottom.
            var glass = FindDriverGlass(root, body);
            float windowY = headY - 0.1f, glassX = body.min.x;
            if (glass != null && TryBounds(glass, out var gb))
            {
                // The glass part runs down inside the door; the opening is its top part, so take its middle from there.
                windowY = Mathf.Max(gb.center.y, gb.max.y - 0.2f);
                glassX = gb.min.x;
            }
            var windowCam = new Vector3(glassX - 0.8f, windowY + 0.08f, driverZ - 0.1f);
            var windowAim = new Vector3(Mathf.Min(driverX, body.center.x), 0f, driverZ - 0.35f);
            windowAim.y = windowCam.y - Mathf.Tan(10f * Mathf.Deg2Rad) * Vector2.Distance(new Vector2(windowCam.x, windowCam.z), new Vector2(windowAim.x, windowAim.z));
            Anchor(root, "CamAnchor_Window", windowCam, windowAim);
            if (glass != null) root.gameObject.AddComponent<DriverWindowGlass>().Configure(glass);
            else Debug.Log($"[BorderCheck] {spec.Name}: no separate driver glass; the window stays as modelled.");

            float frontZ = body.max.z;
            float rearZ = body.min.z;

            // Bonnet and boot: standing eye height at the front-left and rear-left quarters (booth side), looking
            // down about 33 degrees into the open bay. The lid hinges on the far side of the bay, so it never sits
            // between the camera and what is inside.
            Vector3 hoodCentre = new Vector3(body.center.x, body.min.y + Mathf.Min(1.0f, height * 0.55f), frontZ - 0.8f);
            if (hood != null && TryBounds(hood, out var hb)) hoodCentre = new Vector3(hb.center.x, hb.min.y - 0.1f, hb.center.z);
            Anchor(root, "CamAnchor_Hood", QuarterView(hoodCentre, frontZ, +1f), hoodCentre);

            Vector3 trunkCentre = new Vector3(body.center.x, body.min.y + Mathf.Min(1.0f, height * 0.55f), rearZ + 0.6f);
            if (trunk != null && TryBounds(trunk, out var tb)) trunkCentre = new Vector3(tb.center.x, tb.min.y - 0.1f, tb.center.z);
            // Aimed a little below and behind the bay, so the rear plate sits higher in the frame, clear of the
            // action bar along the bottom, while the open boot still fills the middle.
            var trunkAim = trunkCentre + new Vector3(0f, -0.22f, -0.18f);
            Anchor(root, "CamAnchor_Trunk", QuarterView(trunkCentre, rearZ, -1f), trunkAim);

            // Cargo bay: further back and higher so a tall load area stays in frame.
            Anchor(root, "CamAnchor_Cargo",
                new Vector3(body.center.x, Mathf.Max(body.max.y, 1.8f) + 0.9f, rearZ - 2.2f),
                new Vector3(body.center.x, body.min.y + 1.0f, rearZ + 1.0f));
        }

        /// <summary>
        /// The back seat as a place to search, for cars with a modelled interior: casts down onto the interior mesh
        /// behind the driver for a level stretch of rear cushion wide enough for three search covers, marks it
        /// StashSpot_Cabin and gives it an always-open "Cabin" stash, a close-up anchor leaning in at the rear door
        /// (booth side) and a standing spot outside that door. Vans and trucks, with no seat behind the driver, get none.
        /// </summary>
        private static void BuildCabin(Spec spec, Transform root, Bounds body, Vector3? steering)
        {
            if (!steering.HasValue || spec.CargoBox)
            {
                Debug.Log($"[BorderCheck] {spec.Name}: no back seat to search.");
                return;
            }
            var probes = new List<MeshCollider>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.name.ToLowerInvariant().Contains("interior")) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                probes.Add(mc);
            }
            if (probes.Count == 0)
            {
                Debug.Log($"[BorderCheck] {spec.Name}: no interior mesh; no back seat to search.");
                return;
            }
            Physics.SyncTransforms();
            Vector3 seat;
            bool found;
            try
            {
                // Rear cushion: 0.8-1.7 m behind the steering wheel, below the seat-back tops, the three covers
                // (0.3 m apart) all on one level stretch. Higher is preferred, so the cushion wins over the footwell.
                float wheelZ = steering.Value.z;
                var area = new Bounds(new Vector3(body.center.x, body.center.y, wheelZ - 1.25f), new Vector3(body.size.x - 0.4f, body.size.y, 0.9f));
                var floor = new HashSet<Collider>(probes);
                var prefer = new Vector3(body.center.x, 0f, wheelZ - 1.2f);
                // A sculpted bench is lumpier than a boot floor; allow a little more before giving up.
                found = FindBaySpot(area, body.min.y + 0.95f, CabinHalfSpan, PackHalfX, -1f, floor, new HashSet<Collider>(),
                            new List<Vector3>(), 0f, prefer, 0.6f, out seat, 0.08f)
                        || FindBaySpot(area, body.min.y + 0.95f, CabinHalfSpan, PackHalfX, -1f, floor, new HashSet<Collider>(),
                            new List<Vector3>(), 0f, prefer, 0.6f, out seat, 0.13f)
                        || FindBaySpot(area, body.min.y + 0.95f, CabinHalfSpan, PackHalfX * 0.7f, -1f, floor, new HashSet<Collider>(),
                            new List<Vector3>(), 0f, prefer, 0.6f, out seat, 0.18f);
                found &= seat.y > body.min.y + 0.3f;
            }
            finally
            {
                foreach (var p in probes) Object.DestroyImmediate(p);
            }
            if (!found)
            {
                Debug.LogWarning($"[BorderCheck] {spec.Name}: no level stretch of back seat found; no back seat to search.");
                return;
            }

            // Turned a quarter: packages and covers lie with their long side front to back on the cushion, and the
            // three places run along the bench (the marker's forward), as SearchCovers.Places expects.
            var marker = new GameObject(SearchCovers.CabinSpotName).transform;
            marker.SetParent(root, false);
            marker.SetPositionAndRotation(seat, Quaternion.Euler(0f, 90f, 0f));

            var bay = new GameObject("CabinBay");
            bay.transform.SetParent(root, false);
            bay.transform.position = seat;
            var stash = bay.AddComponent<ContrabandStash>();
            var so = new SerializedObject(stash);
            so.FindProperty("stashId").stringValue = "Cabin";
            so.FindProperty("pivotTransform").objectReferenceValue = bay.transform;
            // Nothing to open: what is on the seat is always in view.
            so.FindProperty("openLocalEulerOffset").vector3Value = Vector3.zero;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Leaning in at the rear door: the head just inside the glass line, about 0.75 m over the cushion and
            // looking steeply down across the seat. Door pillars and front seats sit differently in every car, so the
            // eye is picked from a few spots by line of sight and framing.
            float sideX = body.min.x + 0.12f;
            var glass = FindDriverGlass(root, body);
            if (glass != null && TryBounds(glass, out var gb)) sideX = gb.min.x;
            var aim = new Vector3(seat.x - 0.05f, seat.y, seat.z - 0.05f);
            var eye = ChooseCabinEye(spec, root, seat, sideX, aim);
            Anchor(root, "CamAnchor_Cabin", eye, aim);
            var stand = new GameObject("Hotspot_Cabin").transform;
            stand.SetParent(root, false);
            stand.position = new Vector3(body.min.x - 0.6f, 0f, seat.z);
            Debug.Log($"[BorderCheck] {spec.Name}: back seat at height {seat.y - body.min.y:F2} m, {steering.Value.z - seat.z:F2} m behind the wheel.");
        }

        /// <summary>
        /// Picks the back-seat eye: the first of a few spots along the rear door opening from which all three cover
        /// tops are in clear sight (no body, pillar, seat or interior part in the way; the glass is ignored, as the
        /// officer leans in past it) and sit inside the band of the frame clear of the HUD row and the action bar, on a
        /// 20:9 phone at the close-up lens. Failing that, a middle spot, with a warning.
        /// </summary>
        private static Vector3 ChooseCabinEye(Spec spec, Transform root, Vector3 seat, float sideX, Vector3 aim)
        {
            var colliders = new List<MeshCollider>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.name.ToLowerInvariant();
                if (n.Contains("glass") || n.Contains("windshield") || n.Contains("window")) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                colliders.Add(mc);
            }
            Physics.SyncTransforms();
            var own = new HashSet<Collider>(colliders);
            var camGo = new GameObject("CabinEyeProbe") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = CloseUpFov;
            cam.aspect = 20f / 9f;
            cam.enabled = false;
            // The three cover tops, as SearchCovers lays them along the bench (the marker's forward is car +x).
            var tops = new[] { -1, 0, 1 }.Select(i => seat + new Vector3(i * CabinSpreadAlongBench, 0.12f, 0f)).ToArray();
            // The fallback: a middle spot that framed every car well by eye in the 2026-12-19 shots.
            var fallback = new Vector3(sideX + 0.1f, seat.y + 0.78f, seat.z + 0.2f);
            try
            {
                foreach (float dz in new[] { 0.28f, 0.2f, 0.12f, 0.36f, 0.05f })
                foreach (float dx in new[] { 0.06f, 0.12f, 0.18f, 0.24f, 0.3f })
                foreach (float dy in new[] { 0.8f, 0.74f })
                {
                    var eye = new Vector3(sideX + dx, seat.y + dy, seat.z + dz);
                    // A little room around the head, so the eye is never inside a part of the car.
                    if (Physics.OverlapSphere(eye, 0.06f).Any(own.Contains)) continue;
                    camGo.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, Vector3.up));
                    int seen = 0;
                    float worst = 1f;
                    foreach (var t in tops)
                    {
                        var to = t - eye;
                        // Only the car's own parts count (not the bay tap boxes or anything else in the scene), and
                        // not the last few centimetres, where a lumpy cushion can rise to meet the cover.
                        float reach = to.magnitude - 0.1f;
                        if (!Physics.RaycastAll(eye, to, reach).Any(h => own.Contains(h.collider))) seen++;
                        var v = cam.WorldToViewportPoint(t);
                        // How far inside the safe band (y 0.2-0.82, x 0.1-0.9) the top sits; negative when outside.
                        worst = Mathf.Min(worst, Mathf.Min(Mathf.Min(v.y - 0.2f, 0.82f - v.y), Mathf.Min(v.x - 0.1f, 0.9f - v.x)));
                    }
                    if (seen == tops.Length && worst >= 0f)
                    {
                        Debug.Log($"[BorderCheck] {spec.Name}: back-seat eye {dx:F2} in from the glass, {dz:F2} forward, {dy:F2} up; all three places in sight.");
                        return eye;
                    }
                }
                // The sight check can be fooled by a body shell that runs inside the door; a spot that sees only
                // part of the seat is worse than the tried middle one.
                Debug.LogWarning($"[BorderCheck] {spec.Name}: no back-seat eye passed the sight check; using the middle spot. Check its close-up shot.");
                return fallback;
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                foreach (var c in colliders) Object.DestroyImmediate(c);
            }
        }

        /// <summary>The close-up lens (the main camera's field of view).</summary>
        private const float CloseUpFov = 55f;

        /// <summary>SearchCovers.CabinSpread: spacing of the three back-seat places along the bench.</summary>
        private const float CabinSpreadAlongBench = 0.38f;

        /// <summary>Half the span of the three back-seat covers along the bench (two 0.38 m gaps plus a package's half depth).</summary>
        private const float CabinHalfSpan = 0.38f + PackHalfZ * 1.2f;

        /// <summary>Officer eye height, from where the bonnet and boot close-ups look.</summary>
        private const float CloseUpEye = 1.62f;

        /// <summary>
        /// A standing spot at the front (<paramref name="end"/> +1) or back (-1) left quarter that looks down about
        /// 33 degrees at <paramref name="bay"/>, pushed out if needed so it stays clear of the bodywork.
        /// </summary>
        private static Vector3 QuarterView(Vector3 bay, float endZ, float end)
        {
            const float yaw = 32f;
            float drop = Mathf.Max(0.3f, CloseUpEye - bay.y);
            float reach = drop / Mathf.Tan(33f * Mathf.Deg2Rad);
            float clear = Mathf.Abs(endZ - bay.z) / Mathf.Cos(yaw * Mathf.Deg2Rad) + 0.45f;
            reach = Mathf.Max(reach, clear);
            var dir = new Vector3(-Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, end * Mathf.Cos(yaw * Mathf.Deg2Rad));
            var p = bay + dir * reach;
            p.y = CloseUpEye;
            return p;
        }

        /// <summary>The driver's door glass when the model has it as its own part, on the left (booth) side.</summary>
        private static Transform FindDriverGlass(Transform root, Bounds body)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.ToLowerInvariant().Contains("glass_driver") || !TryBounds(t, out var b)) continue;
                if (b.center.x > body.center.x)
                {
                    Debug.LogWarning($"[BorderCheck] {root.name}: driver glass is on the right; it is left as modelled.");
                    return null;
                }
                return t;
            }
            return null;
        }

        private static void Anchor(Transform parent, string name, Vector3 pos, Vector3 lookAt)
        {
            var a = new GameObject(name).transform;
            a.SetParent(parent, false);
            a.position = pos;
            a.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
        }

        /// <summary>A spot light per headlamp, set at the model's own lamp where it has named lamp parts.</summary>
        private static void BuildHeadlights(Spec spec, Transform root, Bounds body)
        {
            float y = Mathf.Clamp(body.size.y * 0.46f, 0.58f, 0.85f);
            for (int side = -1; side <= 1; side += 2)
            {
                bool lamp = LampFace(root, body, HeadlampKeys, side, true, out var face, out _);
                var at = lamp ? face.center : new Vector3(side * body.size.x * 0.33f, y, body.max.z);
                var beam = new GameObject($"HeadlightBeam_{side}").AddComponent<Light>();
                beam.transform.SetParent(root, false);
                beam.transform.position = new Vector3(at.x, at.y, at.z + 0.08f);
                beam.transform.rotation = Quaternion.Euler(10f, 0f, 0f);
                beam.type = LightType.Spot;
                beam.color = new Color(1f, 0.91f, 0.74f);
                beam.intensity = 28f;
                beam.range = 24f;
                beam.spotAngle = 58f;
                beam.innerSpotAngle = 24f;
                beam.shadows = LightShadows.None;

                // The visible beam in the air. Not a flat card (those read as white planks on device): an open cone
                // whose shader fades its outline, its far end and its foot at the road. Pitched down only a little,
                // so most of it hangs in the air ahead of the car rather than inside the road.
                var cone = new GameObject($"HeadlightCone_{side}", typeof(MeshFilter), typeof(MeshRenderer));
                cone.transform.SetParent(root, false);
                cone.transform.position = new Vector3(at.x, at.y, at.z + 0.06f);
                cone.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
                cone.transform.localScale = new Vector3(BeamFarRadius, BeamFarRadius, BeamLength);
                cone.GetComponent<MeshFilter>().sharedMesh = BeamConeMesh();
                var r = cone.GetComponent<MeshRenderer>();
                r.sharedMaterial = BeamMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                // Off until VehicleLights turns the lamps on after dark; parked scene cars never get one.
                r.enabled = false;
            }
        }

        private const float BeamLength = 8f, BeamFarRadius = 1.6f, BeamLampRadius = 0.11f;

        /// <summary>
        /// Open cone along +Z from z 0 (the lamp, radius <see cref="BeamLampRadius"/> once scaled) to z 1 (radius 1),
        /// uv.y running 0 to 1 along it, normals pointing out of the cone's side.
        /// </summary>
        private static Mesh BeamConeMesh()
        {
            const string path = "Assets/_Project/Art/Meshes/M_HeadlightBeamCone.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;

            const int seg = 20, rings = 6;
            float r0 = BeamLampRadius / BeamFarRadius;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // The side slopes outwards by (1 - r0) over the length 1 (in mesh units; the scale stretches z later, but
            // the shader only needs the normal's direction round the cone and the view, so mesh units are enough).
            for (int k = 0; k <= rings; k++)
            {
                float z = k / (float)rings;
                float radius = Mathf.Lerp(r0, 1f, z);
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    verts.Add(dir * radius + new Vector3(0f, 0f, z));
                    normals.Add(dir);
                    uvs.Add(new Vector2(i / (float)seg, z));
                }
            }
            for (int k = 0; k < rings; k++)
            for (int i = 0; i < seg; i++)
            {
                int a = k * (seg + 1) + i, b = a + seg + 1;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            mesh = new Mesh { name = "HeadlightBeamCone" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Material BeamMaterial()
        {
            var m = GetOrCreate("M_Veh_HeadlightCone");
            m.shader = Shader.Find("BorderCheck/HeadlightBeam");
            m.SetColor("_Color", new Color(1f, 0.88f, 0.68f));
            m.SetFloat("_Intensity", 0.14f);
            m.SetFloat("_EdgeSoftness", 1.6f);
            m.SetFloat("_LengthFalloff", 1.8f);
            m.SetFloat("_GroundFade", 0.35f);
            m.renderQueue = -1;   // the shader's own Transparent queue
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Glowing tail-lamp lenses laid flush on the model's own tail lamps; none where it has no lamp parts.</summary>
        private static void BuildTaillights(Spec spec, Transform root, Bounds body)
        {
            // Deep saturated crimson so ACES tonemapping keeps it rich ruby red instead of desaturating to pink/white.
            var tailMat = EmissiveMaterial("M_Veh_TaillightGlow", new Color(0.55f, 0.02f, 0.02f), new Color(1.0f, 0.03f, 0.02f) * 2.1f);
            for (int side = -1; side <= 1; side += 2)
                if (LampFace(root, body, TailLampKeys, side, false, out var face, out var lampParent))
                    LensQuad($"TaillightLens_{side}", lampParent, face, false, tailMat);
        }

        private static readonly string[] HeadlampKeys = { "headlights" };
        private static readonly string[] TailLampKeys = { "brakelights", "backlights", "taillights" };

        /// <summary>
        /// The outer face of one side's lamp (<paramref name="side"/> -1 left, +1 right), from the vertices of the
        /// model's lamp parts: only those within 3 cm of the lamp's front-most (or rear-most) point, so a lamp that
        /// wraps round the corner still gets a lens that sits on its face rather than floating ahead of it.
        /// </summary>
        private static bool LampFace(Transform root, Bounds body, string[] keys, int side, bool front, out Bounds face, out Transform parent)
        {
            face = default;
            parent = null;
            var points = new List<Vector3>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name.ToLowerInvariant();
                if (mf.sharedMesh == null || !keys.Any(k => n.Contains(k))) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = root.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if ((w.x - body.center.x) * side < 0.05f) continue;
                    points.Add(w);
                    if (parent == null)
                    {
                        // A lamp on a lid (some boot lids carry the tail lamps) swings with the lid's hinge.
                        var lid = mf.GetComponentInParent<ContrabandStash>(true);
                        parent = lid != null ? lid.transform : root;
                    }
                }
            }
            if (points.Count < 3) return false;
            float end = front ? points.Max(p => p.z) : points.Min(p => p.z);
            bool any = false;
            foreach (var p in points)
            {
                if (Mathf.Abs(p.z - end) > 0.03f) continue;
                if (!any) { face = new Bounds(p, Vector3.zero); any = true; }
                else face.Encapsulate(p);
            }
            return any && face.size.x > 0.03f && face.size.y > 0.02f;
        }

        /// <summary>A lens quad on <paramref name="face"/> (car-root space) under <paramref name="parent"/>: the car root or a lid hinge, both unscaled.</summary>
        private static void LensQuad(string name, Transform parent, Bounds face, bool front, Material mat)
        {
            var lens = GameObject.CreatePrimitive(PrimitiveType.Quad);
            lens.name = name;
            Object.DestroyImmediate(lens.GetComponent<Collider>());
            var carRoot = parent.root;
            lens.transform.SetPositionAndRotation(
                carRoot.TransformPoint(new Vector3(face.center.x, face.center.y, front ? face.max.z + 0.004f : face.min.z - 0.004f)),
                carRoot.rotation * (front ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity));
            lens.transform.SetParent(parent, true);
            lens.transform.localScale = new Vector3(Mathf.Clamp(face.size.x * 0.82f, 0.05f, 0.42f), Mathf.Clamp(face.size.y * 0.8f, 0.04f, 0.22f), 1f);
            var r = lens.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildContactShadow(Transform root, Bounds body)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ContactShadow";
            quad.transform.SetParent(root, false);
            quad.transform.position = new Vector3(body.center.x, 0.018f, body.center.z);
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(body.size.x * 1.18f, body.size.z * 1.12f, 1f);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = ContactShadowMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// Mud splatters on the rocker panels, wheel arches and bumpers, as one mesh and one draw call. Hidden by default;
        /// <see cref="VehicleAppearance"/> shows it on muddy vehicles (the smuggler-track clue).
        /// </summary>
        private static Transform BuildMudLayer(Spec spec, Transform root, Renderer[] renderers, Dictionary<Renderer, HashSet<Kind>> kinds,
            Dictionary<(int x, int z), List<Renderer>> wheelGroups, List<Transform> wheelPivots, float wheelRadius, Bounds body)
        {
            var targets = renderers.Where(r =>
                r != null
                && !wheelPivots.Any(p => r.transform.IsChildOf(p))
                && kinds.TryGetValue(r, out var set)
                && set.Any(k => k == Kind.Paint || k == Kind.Generic || k == Kind.Bottom)).ToList();
            var wheels = wheelGroups.Select(kv => (BoundsOf(kv.Value).center, kv.Key.x)).ToList();

            var mud = new GameObject("MudLayer");
            mud.transform.SetParent(root, false);
            mud.AddComponent<MeshFilter>().sharedMesh = VehicleWear.BuildMudMesh(spec.Name, targets, body, wheels, wheelRadius);
            var r = mud.AddComponent<MeshRenderer>();
            r.sharedMaterial = VehicleWear.MudMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            mud.SetActive(false);
            return mud.transform;
        }

        private static void BuildExhaustVapor(Transform root, Bounds body)
        {
            var go = new GameObject("ExhaustVapor");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-body.size.x * 0.3f, 0.24f, body.min.z - 0.08f);
            go.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.75f, 0.8f, 0.86f, 0.18f);

            var emission = ps.emission;
            emission.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.04f;
            go.transform.localRotation = Quaternion.Euler(-12f, 180f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.8f));

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.8f, 0.84f, 0.9f), 0f), new GradientColorKey(new Color(0.7f, 0.76f, 0.84f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.24f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = grad;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // All three axes must share a curve mode, or Unity logs an error for every particle system every frame.
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = ExhaustMaterial();
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static void BuildDriverSilhouette(Spec spec, Transform root, Bounds body, Vector3? steering)
        {
            float driverX = steering.HasValue ? steering.Value.x : -body.size.x * 0.23f;
            float driverZ;
            if (spec.Gaz)
                driverZ = body.center.z + body.size.z * 0.16f; // forward cab, never in the rear cargo bed
            else if (steering.HasValue)
                driverZ = steering.Value.z - 0.32f;
            else
                driverZ = body.center.z + body.size.z * 0.02f;

            // The head sits in the middle of the driver's window opening (taken from the door glass where the model
            // has it, as the window close-up does), so head and shoulders frame naturally; never through the roof.
            var glass = FindDriverGlass(root, body);
            float windowY = Mathf.Max(1.05f, 0.84f * body.size.y) - 0.1f;
            if (glass != null && TryBounds(glass, out var gb)) windowY = Mathf.Max(gb.center.y, gb.max.y - 0.2f);
            const float headCentre = 0.49f, headTop = 0.6f;
            float seatY = Mathf.Min(windowY - headCentre - 0.02f, body.max.y - 0.1f - headTop);

            // Every realistic driver is posed in this seat; if any arm or leg pokes out through the door, the seat
            // (silhouette and head mark alike) moves inboard until none does.
            var headMark = new Vector3(driverX, seatY + headCentre, driverZ + 0.02f);
            var roster = AssetDatabase.LoadAssetAtPath<DriverRoster>(DriverModels.RosterPath);
            var fitted = DriverFit.FitSeat(root.gameObject, root.TransformPoint(headMark), roster, out string fitReport);
            driverX += root.InverseTransformPoint(fitted).x - headMark.x;
            Debug.Log($"[BorderCheck] {spec.Name}: driver seat at x {driverX:F2}, z {driverZ:F2} ({(steering.HasValue ? "from the steering wheel" : "no steering wheel found")}); {fitReport}.");

            var driver = new GameObject("DriverSilhouette").transform;
            driver.SetParent(root, false);
            driver.position = new Vector3(driverX, seatY, driverZ);

            var coatMat = SimpleMat("M_Driver_Coat", new Color(0.3f, 0.32f, 0.26f), 0.15f);
            var shirtMat = SimpleMat("M_Driver_Shirt", new Color(0.78f, 0.75f, 0.68f), 0.2f);
            var skinMat = SimpleMat("M_Driver_Skin", new Color(0.7f, 0.56f, 0.46f), 0.25f);
            var capMat = SimpleMat("M_Driver_Cap", new Color(0.14f, 0.13f, 0.12f), 0.12f);
            var darkMat = SimpleMat("M_Driver_Features", new Color(0.12f, 0.09f, 0.08f), 0.1f);

            // Jacket with broad shoulders, a pale shirt collar, then the head with simple features that read in
            // profile from the window: brow and eye, nose, moustache, ear, and a peaked cap.
            Part(PrimitiveType.Capsule, "Torso", driver, new Vector3(0f, 0.20f, 0f), new Vector3(0.36f, 0.24f, 0.22f), coatMat);
            Part(PrimitiveType.Sphere, "Shoulders", driver, new Vector3(0f, 0.32f, 0f), new Vector3(0.44f, 0.14f, 0.24f), coatMat);
            Part(PrimitiveType.Cylinder, "Collar", driver, new Vector3(0f, 0.39f, 0.01f), new Vector3(0.15f, 0.03f, 0.15f), shirtMat);
            Part(PrimitiveType.Cylinder, "Neck", driver, new Vector3(0f, 0.41f, 0.01f), new Vector3(0.1f, 0.04f, 0.1f), skinMat);
            Part(PrimitiveType.Sphere, "Head", driver, new Vector3(0f, headCentre, 0.02f), new Vector3(0.18f, 0.21f, 0.19f), skinMat);
            Part(PrimitiveType.Sphere, "Nose", driver, new Vector3(0f, 0.485f, 0.115f), new Vector3(0.035f, 0.045f, 0.05f), skinMat);
            Part(PrimitiveType.Cube, "Moustache", driver, new Vector3(0f, 0.452f, 0.105f), new Vector3(0.075f, 0.016f, 0.02f), darkMat);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(PrimitiveType.Sphere, $"Eye_{s}", driver, new Vector3(s * 0.04f, 0.515f, 0.098f), new Vector3(0.022f, 0.016f, 0.012f), darkMat);
                Part(PrimitiveType.Cube, $"Brow_{s}", driver, new Vector3(s * 0.04f, 0.54f, 0.1f), new Vector3(0.045f, 0.01f, 0.012f), darkMat);
                Part(PrimitiveType.Sphere, $"Ear_{s}", driver, new Vector3(s * 0.09f, 0.495f, 0.015f), new Vector3(0.02f, 0.05f, 0.035f), skinMat);
            }
            Part(PrimitiveType.Cylinder, "Cap", driver, new Vector3(0f, 0.58f, 0.02f), new Vector3(0.19f, 0.045f, 0.20f), capMat);
            Part(PrimitiveType.Cube, "CapPeak", driver, new Vector3(0f, 0.565f, 0.13f), new Vector3(0.15f, 0.012f, 0.07f), capMat);

            // The silhouette stands in for queued cars; up close the seat swaps in a realistic driver whose head
            // lands where the silhouette's head is.
            var headInCar = root.InverseTransformPoint(driver.TransformPoint(new Vector3(0f, headCentre, 0.02f)));
            root.gameObject.AddComponent<DriverSeat>().Configure(driver.gameObject, headInCar, root.GetComponent<DriverWindowGlass>());
        }

        // ---------------------------------------------------------------- stash spots, bay fittings, plate mounts

        /// <summary>Contraband footprint every package prop fits inside (half widths and height, metres).</summary>
        private const float PackHalfX = 0.17f, PackHalfZ = 0.12f, PackHeight = 0.12f;

        /// <summary>
        /// For each bay (bonnet, boot, cargo bed) finds a clear patch of floor by casting rays down through
        /// temporary mesh colliders: level enough that no corner hangs or sinks, with room for a package under the
        /// shut lid, and as visible as possible from the booth-side close-up. Marks it with StashSpot_{id}, which
        /// ShiftController seats packages on. Boots also get a spare wheel, a jack and a rag on other clear patches.
        /// </summary>
        private static void BuildStashSpots(Spec spec, Transform root, Transform[] bays, Bounds body)
        {
            var probes = new List<MeshCollider>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                probes.Add(mc);
            }
            Physics.SyncTransforms();
            try
            {
                foreach (var bay in bays)
                {
                    if (bay == null) continue;
                    var stash = bay.GetComponent<ContrabandStash>();
                    var box = bay.GetComponent<BoxCollider>();
                    if (stash == null || box == null) continue;
                    var lidSet = new HashSet<Collider>(probes.Where(p => p.transform.IsChildOf(bay)));
                    var floorSet = new HashSet<Collider>(probes.Where(p => !p.transform.IsChildOf(bay)));
                    var area = new Bounds(bay.TransformPoint(box.center), box.size);
                    bool hood = stash.stashId == "Hood", cargo = stash.Lidless;

                    // Search area: under the lid; for upright rear doors (a van), the load floor just inside them.
                    if (!hood && !cargo && area.size.z < 0.4f)
                        area = new Bounds(new Vector3(area.center.x, area.center.y, area.max.z + 0.45f), new Vector3(area.size.x, area.size.y, 0.9f));
                    float top = cargo ? area.max.y : area.max.y - 0.02f;
                    // Prefer the booth side, where the close-up stands; under a bonnet also the highest clear spot.
                    var prefer = new Vector3(area.center.x - area.size.x * 0.2f, 0f, hood ? area.center.z : area.min.z + Mathf.Min(0.45f, area.size.z * 0.4f));

                    var taken = new List<Vector3>();
                    // First choice clears the shut lid. Packages are hidden while the lid is shut, so in a crowded
                    // engine bay the next best is any level patch on top of the parts, never the bay's middle.
                    if (!FindBaySpot(area, top, PackHalfX, PackHalfZ, PackHeight, floorSet, lidSet, taken, 0f, prefer, hood ? 2f : 0f, out var spot)
                        && !FindBaySpot(area, top, PackHalfX * 0.85f, PackHalfZ * 0.85f, -1f, floorSet, lidSet, taken, 0f, prefer, hood ? 2f : 0f, out spot, 0.09f))
                    {
                        Debug.LogWarning($"[BorderCheck] {spec.Name}: no clear patch in the {stash.stashId} for a package; it sits at the bay's centre.");
                        spot = new Vector3(area.center.x, area.min.y, area.center.z);
                    }
                    var marker = new GameObject("StashSpot_" + stash.stashId).transform;
                    marker.SetParent(root, false);
                    marker.position = spot;
                    taken.Add(spot);

                    if (stash.stashId == "Trunk") Fit(spec, root, stash, area, top, floorSet, lidSet, taken, prefer);
                }
            }
            finally
            {
                foreach (var p in probes) Object.DestroyImmediate(p);
            }
        }

        /// <summary>Spare wheel, jack and rag on clear patches of the boot floor, held by the stash so they show only when it opens.</summary>
        private static void Fit(Spec spec, Transform root, ContrabandStash stash, Bounds area, float top,
            HashSet<Collider> floor, HashSet<Collider> lid, List<Vector3> taken, Vector3 prefer)
        {
            var rubber = SimpleMat("M_Bay_Rubber", new Color(0.09f, 0.09f, 0.09f), 0.2f);
            var steel = SimpleMat("M_Bay_Steel", new Color(0.46f, 0.47f, 0.48f), 0.45f);
            var rust = SimpleMat("M_Bay_JackRed", new Color(0.42f, 0.12f, 0.08f), 0.3f);
            var cloth = SimpleMat("M_Bay_Rag", new Color(0.3f, 0.34f, 0.4f), 0.05f);
            var fittings = new List<GameObject>();
            var far = new Vector3(area.max.x, 0f, area.max.z);

            if (FindBaySpot(area, top, 0.21f, 0.21f, 0.14f, floor, lid, taken, 0.4f, far, 0f, out var wheelAt))
            {
                var wheel = Fitting(root, "SpareWheel", wheelAt, 0f);
                Part(PrimitiveType.Cylinder, "Tyre", wheel, new Vector3(0f, 0.065f, 0f), new Vector3(0.42f, 0.065f, 0.42f), rubber);
                Part(PrimitiveType.Cylinder, "Rim", wheel, new Vector3(0f, 0.068f, 0f), new Vector3(0.27f, 0.068f, 0.27f), steel);
                Part(PrimitiveType.Cylinder, "Hub", wheel, new Vector3(0f, 0.072f, 0f), new Vector3(0.09f, 0.072f, 0.09f), rubber);
                fittings.Add(wheel.gameObject);
                taken.Add(wheelAt);
            }
            if (FindBaySpot(area, top, 0.15f, 0.07f, 0.09f, floor, lid, taken, 0.3f, prefer, 0f, out var jackAt))
            {
                var jack = Fitting(root, "Jack", jackAt, 12f);
                Part(PrimitiveType.Cube, "Base", jack, new Vector3(0f, 0.012f, 0f), new Vector3(0.28f, 0.024f, 0.08f), rust);
                Part(PrimitiveType.Cube, "ArmA", jack, new Vector3(-0.055f, 0.045f, 0f), new Vector3(0.13f, 0.016f, 0.05f), rust).transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
                Part(PrimitiveType.Cube, "ArmB", jack, new Vector3(0.055f, 0.045f, 0f), new Vector3(0.13f, 0.016f, 0.05f), rust).transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
                Part(PrimitiveType.Cylinder, "Screw", jack, new Vector3(0f, 0.045f, 0f), new Vector3(0.012f, 0.15f, 0.012f), steel).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                fittings.Add(jack.gameObject);
                taken.Add(jackAt);
            }
            if (FindBaySpot(area, top, 0.13f, 0.1f, 0.04f, floor, lid, taken, 0.28f, prefer, 0f, out var ragAt))
            {
                var rag = Fitting(root, "Rag", ragAt, -23f);
                Part(PrimitiveType.Cube, "Cloth", rag, new Vector3(0f, 0.006f, 0f), new Vector3(0.25f, 0.012f, 0.18f), cloth);
                Part(PrimitiveType.Cube, "Fold", rag, new Vector3(0.04f, 0.017f, -0.02f), new Vector3(0.14f, 0.012f, 0.1f), cloth).transform.localRotation = Quaternion.Euler(0f, 31f, 4f);
                fittings.Add(rag.gameObject);
            }

            var so = new SerializedObject(stash);
            SetArray(so.FindProperty("fittings"), fittings.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Fitting(Transform root, string name, Vector3 at, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.position = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// <summary>
        /// The best footprint-sized patch in <paramref name="area"/>: every one of nine probe rays (centre, edges and
        /// corners) must land on the car, the patch must be level to within <paramref name="maxUneven"/> (seated on
        /// its highest point, so nothing sinks in), clear of the shut lid by 4 cm unless <paramref name="height"/> is
        /// negative, and away from <paramref name="taken"/>. Scored by
        /// closeness to <paramref name="prefer"/>, levelness and, by <paramref name="heightWeight"/>, height.
        /// </summary>
        private static bool FindBaySpot(Bounds area, float top, float halfX, float halfZ, float height,
            HashSet<Collider> floor, HashSet<Collider> lid, List<Vector3> taken, float apart, Vector3 prefer, float heightWeight, out Vector3 spot,
            float maxUneven = 0.06f)
        {
            spot = default;
            float best = float.MinValue;
            const float step = 0.04f;
            for (float x = area.min.x + halfX; x <= area.max.x - halfX + 1e-4f; x += step)
            for (float z = area.min.z + halfZ; z <= area.max.z - halfZ + 1e-4f; z += step)
            {
                float seat = float.MinValue, low = float.MaxValue, ceiling = float.MaxValue;
                bool ok = true;
                for (int i = 0; i < 9 && ok; i++)
                {
                    var p = new Vector3(x + (i % 3 - 1) * halfX * 0.9f, 0f, z + (i / 3 - 1) * halfZ * 0.9f);
                    ok = Probe(p, top, floor, lid, out float floorY, out float lidY);
                    seat = Mathf.Max(seat, floorY);
                    low = Mathf.Min(low, floorY);
                    ceiling = Mathf.Min(ceiling, lidY);
                }
                // A negative height skips the lid check (for contents hidden while the lid is shut).
                if (!ok || seat - low > maxUneven || (height >= 0f && seat + height + 0.04f > ceiling)) continue;
                bool clash = false;
                foreach (var t in taken) clash |= new Vector2(t.x - x, t.z - z).magnitude < apart;
                if (clash) continue;
                float score = -new Vector2(prefer.x - x, prefer.z - z).magnitude - (seat - low) * 4f + seat * heightWeight;
                if (score <= best) continue;
                best = score;
                spot = new Vector3(x, seat, z);
            }
            return best > float.MinValue;
        }

        /// <summary>
        /// Casts down at <paramref name="p"/>: the shut lid's lowest hit gives the ceiling (or <paramref name="top"/>
        /// where no lid is overhead), and the highest car surface below it is the floor.
        /// </summary>
        private static bool Probe(Vector3 p, float top, HashSet<Collider> floor, HashSet<Collider> lid, out float floorY, out float ceilingY)
        {
            floorY = float.MinValue;
            ceilingY = top;
            var hits = Physics.RaycastAll(new Vector3(p.x, top + 2f, p.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Collide);
            foreach (var h in hits)
                if (lid.Contains(h.collider)) ceilingY = Mathf.Min(ceilingY, h.point.y - 0.03f);
            foreach (var h in hits)
                if (floor.Contains(h.collider) && h.point.y < ceilingY - 0.02f && h.normal.y > 0.6f) floorY = Mathf.Max(floorY, h.point.y);
            return floorY > float.MinValue;
        }

        /// <summary>
        /// A PlateMount per modelled number plate, set on the plate's real face (plates are often tilted or set back
        /// in a recess) and scaled to its size, so VehiclePlate lays the registration flush on it.
        /// </summary>
        private static void BuildPlateMounts(Spec spec, Transform root, Bounds body)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.name.ToLowerInvariant().Contains("numberplate")) continue;
                var mesh = mf.sharedMesh;
                var verts = mesh.vertices.Select(v => root.InverseTransformPoint(mf.transform.TransformPoint(v))).ToArray();
                if (verts.Length < 3) continue;
                var centre = verts.Aggregate(Vector3.zero, (a, v) => a + v) / verts.Length;
                float end = Mathf.Sign(centre.z - body.center.z);

                // Area-weighted face normal, every triangle turned to face out of its end of the car.
                var tris = mesh.triangles;
                var normal = Vector3.zero;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    var n = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
                    if (n.z * end < 0f) n = -n;
                    normal += n;
                }
                if (normal.sqrMagnitude < 1e-8f) normal = new Vector3(0f, 0f, end);
                normal.Normalize();

                var right = Vector3.Cross(Vector3.up, normal).normalized;
                var up = Vector3.Cross(normal, right);
                float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue, outer = float.MinValue;
                foreach (var v in verts)
                {
                    var d = v - centre;
                    minR = Mathf.Min(minR, Vector3.Dot(d, right)); maxR = Mathf.Max(maxR, Vector3.Dot(d, right));
                    minU = Mathf.Min(minU, Vector3.Dot(d, up)); maxU = Mathf.Max(maxU, Vector3.Dot(d, up));
                    outer = Mathf.Max(outer, Vector3.Dot(d, normal));
                }
                float width = maxR - minR, height = maxU - minU;
                if (width < 0.15f) continue;
                var face = centre + right * (minR + maxR) * 0.5f + up * (minU + maxU) * 0.5f + normal * (outer + 0.004f);

                var lid = mf.GetComponentInParent<ContrabandStash>(true);
                var mount = new GameObject("PlateMount").transform;
                // The card's visible side is its -Z, so -Z points out of the plate.
                mount.SetPositionAndRotation(root.TransformPoint(face), root.rotation * Quaternion.LookRotation(-normal, up));
                mount.SetParent(lid != null ? lid.transform : root, true);
                mount.localScale = new Vector3(width, height, 1f);
            }
        }

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static Material SimpleMat(string name, Color color, float smoothness)
        {
            var m = GetOrCreate(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material EmissiveMaterial(string name, Color baseColor, Color emission)
        {
            var m = GetOrCreate(name);
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", 0.85f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ContactShadowMaterial()
        {
            string texPath = "Assets/_Project/Art/Textures/Generated/T_ContactShadow.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int sz = 128;
                tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x / (float)(sz - 1)) * 2f - 1f;
                    float v = (y / (float)(sz - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 1.15f + v * v * 0.95f);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.32f, 0.98f, d)) * 0.82f;
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                }
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(texPath));
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            string path = $"{MatRoot}/M_Veh_ContactShadow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            // Over the ground decals, under the car glass.
            UrpSurface.Transparent(m, UrpSurface.Blend.Alpha, preserveSpecular: false, queueOffset: -10);
            return m;
        }

        private static Material ExhaustMaterial()
        {
            string texPath = "Assets/_Project/Art/Textures/Generated/T_SoftPuff.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int sz = 64;
                tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x / (float)(sz - 1)) * 2f - 1f;
                    float v = (y / (float)(sz - 1)) * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.15f, 1f, Mathf.Sqrt(u * u + v * v)));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            string path = $"{MatRoot}/M_Veh_ExhaustPuff.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            UrpSurface.Transparent(m, UrpSurface.Blend.Alpha, preserveSpecular: false, queueOffset: 0);
            return m;
        }

        /// <summary>
        /// Tap raycasts must reach the lid colliders inside the body, so the body box lives on its own child on the
        /// Ignore Raycast layer.
        /// </summary>
        private static void BuildBodyCollider(Transform root, Bounds body)
        {
            var go = new GameObject("BodyCollider");
            go.transform.SetParent(root, false);
            go.layer = IgnoreRaycastLayer;
            var box = go.AddComponent<BoxCollider>();
            box.center = body.center;
            box.size = body.size;
        }

        private static void ApplyTierOptional(Transform clone, bool interiorSearched)
        {
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == clone) continue;
                if (!IsLowPriorityName(t.name, false)) continue;
                // A searched interior (the back seat close-up) shows on every tier; the LOD group still drops it at a
                // distance. Cars without a back seat to search keep it optional.
                if (interiorSearched && t.name.ToLowerInvariant().Contains("interior")) continue;
                if (t.parent != null && t.parent.GetComponentInParent<TierOptional>() != null) continue;
                if (t.GetComponentInChildren<Renderer>(true) == null) continue;
                var opt = t.gameObject.AddComponent<TierOptional>();
                opt.MinimumTier = QualityTier.Medium;
            }
        }

        private static void ApplyShadows(Renderer[] renderers, Dictionary<Renderer, HashSet<Kind>> kinds)
        {
            foreach (var r in renderers)
            {
                if (r == null) continue;
                bool hidden = kinds.TryGetValue(r, out var set) && set.All(k => k == Kind.Glass || k == Kind.Interior || k == Kind.Bottom);
                if (hidden || IsLowPriorityName(r.name, false)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static void BuildLods(GameObject root, Dictionary<Renderer, HashSet<Kind>> kinds)
        {
            // The headlight beam cones stay out: they reach 8 m ahead and would inflate the group's size (so LODs
            // would switch and cull far later), and VehicleLights switches them on and off itself.
            var all = root.GetComponentsInChildren<Renderer>(true).Where(r => !r.name.StartsWith("HeadlightCone")).ToArray();
            var near = all.Where(r => !IsMinorForLod(r, kinds)).ToArray();
            var group = root.AddComponent<LODGroup>();
            var lods = near.Length > 0 && near.Length < all.Length
                ? new[] { new LOD(0.15f, all), new LOD(0.02f, near) }
                : new[] { new LOD(0.02f, all) };
            group.SetLODs(lods);
            group.RecalculateBounds();
        }

        private static bool IsMinorForLod(Renderer r, Dictionary<Renderer, HashSet<Kind>> kinds)
        {
            if (IsLowPriorityName(r.name, true)) return true;
            if (!kinds.TryGetValue(r, out var set) || set.Count == 0) return false;
            return set.All(k => k == Kind.Interior || k == Kind.Bottom || k == Kind.Badges || k == Kind.Plate);
        }

        /// <summary>Interior, steering wheel, suspension, underbody (and for LODs also badges and number plates).</summary>
        private static bool IsLowPriorityName(string name, bool forLod)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("interior") || n.Contains("steer") || n.Contains("suspension") || n.Contains("bottom")) return true;
            return forLod && (n.Contains("badge") || n.Contains("numberplate") || n.Contains("plate"));
        }

        private static void WireComponents(GameObject root, List<Transform> wheels, float wheelRadius,
            List<(Renderer renderer, int index)> paintSlots, List<(Renderer renderer, int index)> tyreSlots,
            Transform[] primerPanels, GameObject mud)
        {
            var look = root.AddComponent<VehicleAppearance>();
            var lookSo = new SerializedObject(look);
            void SetSlots(string prop, List<(Renderer renderer, int index)> list)
            {
                var slots = lookSo.FindProperty(prop);
                slots.arraySize = list.Count;
                for (int i = 0; i < list.Count; i++)
                {
                    var el = slots.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("renderer").objectReferenceValue = list[i].renderer;
                    el.FindPropertyRelative("materialIndex").intValue = list[i].index;
                }
            }
            SetSlots("paintSlots", paintSlots);
            SetSlots("tyreSlots", tyreSlots);
            SetArray(lookSo.FindProperty("primerPanels"), primerPanels.Cast<Object>().ToArray());
            lookSo.FindProperty("mudLayer").objectReferenceValue = mud;
            lookSo.ApplyModifiedPropertiesWithoutUndo();

            var mover = root.AddComponent<VehiclePathMover>();
            var so = new SerializedObject(mover);
            SetArray(so.FindProperty("wheelMeshes"), wheels.Cast<Object>().ToArray());
            so.FindProperty("wheelRadius").floatValue = wheelRadius;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Transforms whose lower-case name satisfies <paramref name="match"/>, without those nested under another match.</summary>
        private static List<Transform> FindParts(Transform scope, Func<string, bool> match)
        {
            var matched = scope.GetComponentsInChildren<Transform>(true)
                .Where(t => t != scope && match(t.name.ToLowerInvariant()))
                .ToList();
            return matched.Where(t => !matched.Any(o => o != t && t.IsChildOf(o))).ToList();
        }

        private static Vector3? FindPartCentre(Transform scope, string key)
        {
            var parts = FindParts(scope, n => n.Contains(key));
            var renderers = parts.SelectMany(p => p.GetComponentsInChildren<Renderer>(true)).Distinct().ToList();
            if (renderers.Count == 0) return null;
            return BoundsOf(renderers).center;
        }

        private static bool TryBounds(Transform t, out Bounds bounds)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { bounds = default; return false; }
            bounds = BoundsOf(rs);
            return true;
        }

        private static Bounds BoundsOf(IEnumerable<Renderer> renderers)
        {
            bool first = true;
            Bounds b = default;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static void SetArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
