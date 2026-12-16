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
        }

        private struct Resolved
        {
            public Material Material;
            public Kind Kind;
        }

        private static readonly Spec[] Specs =
        {
            new Spec { Name = "Veh_Ukrainer79", Fbx = "ukrainer-79/zaz_968.fbx" },
            new Spec { Name = "Veh_FairheavenLT80", Fbx = "fairheaven-lt-80/Fairheaven_LT80.fbx" },
            new Spec { Name = "Veh_Shvan92", Fbx = "shvan-92/CHVAN_panel_MODEL.fbx", CargoBox = true },
            new Spec { Name = "Veh_Riverside88", Fbx = "riverside-88/Riverside88.fbx" },
            new Spec { Name = "Veh_Gaz53", Fbx = "gaz-53/GAZ53.fbx", Gaz = true, CargoBox = true },
            new Spec { Name = "Veh_FairheavenSW84", Fbx = "fairheaven-sw-84/PioneerSW80.fbx" },
            new Spec { Name = "Veh_LightbodyFlatbed90", Fbx = "lightbody-90-md-flatbed/Utility90_Flatbed.fbx", CargoBox = true },
        };

        private static readonly Dictionary<string, List<string>> TextureIndex = new Dictionary<string, List<string>>();

        /// <summary>Builds/overwrites one prefab per vehicle under Assets/_Project/Prefabs/Vehicles/, returns them in queue order.</summary>
        public static GameObject[] BuildAll()
        {
            TextureIndex.Clear();
            EnsureFolder(MatRoot);
            EnsureFolder(PrefabRoot);

            ConfigureTextures();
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
                AssignMaterials(spec, renderers, kinds, paintSlots);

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

                Vector3? steering = FindPartCentre(clone.transform, "steering");
                BuildAnchors(spec, root.transform, body, hood, trunk, steering);

                var mud = new GameObject("MudLayer").transform;
                mud.SetParent(root.transform, false);

                BuildHeadlights(root.transform, body);
                ApplyTierOptional(clone.transform);
                ApplyShadows(renderers, kinds);

                BuildBodyCollider(root.transform, body);
                BuildLods(root, kinds);

                WireComponents(root, wheelPivots, wheelRadius, paintSlots, mud.gameObject);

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

        private static void AssignMaterials(Spec spec, Renderer[] renderers, Dictionary<Renderer, HashSet<Kind>> kinds, List<(Renderer, int)> paintSlots)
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

            // Same texture file means same material asset, so cars that share textures share materials.
            string key;
            if (difPath != null)
            {
                bool shared = difPath.StartsWith(SharedTextures, StringComparison.OrdinalIgnoreCase);
                key = System.IO.Path.GetFileNameWithoutExtension(difPath) + (shared ? string.Empty : "_" + spec.Name);
            }
            else
            {
                key = (string.IsNullOrEmpty(name) ? "Default" : name) + "_" + spec.Name;
            }
            if (kind == Kind.Paint && tag == null && difPath == null) key = "Paint_" + spec.Name;

            var mat = GetOrCreate($"M_Veh_{kind}_{Sanitize(key)}");
            ConfigureOpaque(mat, kind, difTex, nrmTex);
            return new Resolved { Material = mat, Kind = kind };
        }

        private static void ConfigureOpaque(Material m, Kind kind, Texture2D dif, Texture2D nrm)
        {
            float smoothness;
            float metallic;
            Color tint = Color.white;
            switch (kind)
            {
                case Kind.Paint: smoothness = 0.5f; metallic = 0.15f; break;
                case Kind.Tyre: smoothness = 0.18f; metallic = 0f; break;
                case Kind.Lights: smoothness = 0.75f; metallic = 0f; break;
                case Kind.Badges: smoothness = 0.55f; metallic = 0.4f; break;
                case Kind.Plate: smoothness = 0.3f; metallic = 0f; break;
                case Kind.Bottom: smoothness = 0.1f; metallic = 0f; break;
                case Kind.Interior: smoothness = 0.25f; metallic = 0f; break;
                default: smoothness = 0.3f; metallic = 0f; break;
            }
            if (dif == null) tint = kind == Kind.Paint ? new Color(0.5f, 0.5f, 0.5f) : new Color(0.22f, 0.21f, 0.2f);

            m.SetTexture("_BaseMap", dif);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", nrm);
            SetKeyword(m, "_NORMALMAP", nrm != null);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Surface", 0f);
            m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
        }

        private static Material GlassMaterial()
        {
            var m = GetOrCreate("M_Veh_Glass");
            m.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.17f, 0.35f));
            m.SetFloat("_Smoothness", 0.9f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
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

            // Driver window: outside the left (booth) side, at head height, looking at the driver.
            Anchor(root, "CamAnchor_Window",
                new Vector3(body.min.x - 1.1f, headY + 0.1f, driverZ - 0.4f),
                new Vector3(Mathf.Min(driverX, body.center.x), headY - 0.05f, driverZ));

            float frontZ = body.max.z;
            float rearZ = body.min.z;

            Vector3 hoodCentre = new Vector3(body.center.x, body.min.y + Mathf.Min(1.0f, height * 0.55f), frontZ - 0.8f);
            if (hood != null && TryBounds(hood, out var hb)) hoodCentre = hb.center;
            Anchor(root, "CamAnchor_Hood",
                new Vector3(body.center.x, hoodCentre.y + 1.6f, frontZ + 1.1f),
                hoodCentre);

            Vector3 trunkCentre = new Vector3(body.center.x, body.min.y + Mathf.Min(1.0f, height * 0.55f), rearZ + 0.6f);
            if (trunk != null && TryBounds(trunk, out var tb)) trunkCentre = tb.center;
            Anchor(root, "CamAnchor_Trunk",
                new Vector3(body.center.x, trunkCentre.y + 1.7f, rearZ - 1.2f),
                trunkCentre);

            // Cargo bay: further back and higher so a tall load area stays in frame.
            Anchor(root, "CamAnchor_Cargo",
                new Vector3(body.center.x, Mathf.Max(body.max.y, 1.8f) + 0.9f, rearZ - 2.2f),
                new Vector3(body.center.x, body.min.y + 1.0f, rearZ + 1.0f));
        }

        private static void Anchor(Transform parent, string name, Vector3 pos, Vector3 lookAt)
        {
            var a = new GameObject(name).transform;
            a.SetParent(parent, false);
            a.position = pos;
            a.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
        }

        private static void BuildHeadlights(Transform root, Bounds body)
        {
            float y = Mathf.Min(0.8f, body.size.y * 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                var beam = new GameObject($"HeadlightBeam_{side}").AddComponent<Light>();
                beam.transform.SetParent(root, false);
                beam.transform.position = new Vector3(side * body.size.x * 0.32f, y, body.max.z + 0.1f);
                beam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                beam.type = LightType.Spot;
                beam.color = new Color(1f, 0.93f, 0.8f);
                beam.intensity = 5f;
                beam.range = 22f;
                beam.spotAngle = 55f;
                beam.shadows = LightShadows.None;
            }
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

        private static void ApplyTierOptional(Transform clone)
        {
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == clone) continue;
                if (!IsLowPriorityName(t.name, false)) continue;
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
            var all = root.GetComponentsInChildren<Renderer>(true);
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
            if (n.Contains("interior") || n.Contains("steering") || n.Contains("suspension") || n.Contains("bottom")) return true;
            return forLod && (n.Contains("badge") || n.Contains("numberplate") || n.Contains("plate"));
        }

        private static void WireComponents(GameObject root, List<Transform> wheels, float wheelRadius,
            List<(Renderer renderer, int index)> paintSlots, GameObject mud)
        {
            var look = root.AddComponent<VehicleAppearance>();
            var lookSo = new SerializedObject(look);
            var slots = lookSo.FindProperty("paintSlots");
            slots.arraySize = paintSlots.Count;
            for (int i = 0; i < paintSlots.Count; i++)
            {
                var el = slots.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("renderer").objectReferenceValue = paintSlots[i].renderer;
                el.FindPropertyRelative("materialIndex").intValue = paintSlots[i].index;
            }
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
