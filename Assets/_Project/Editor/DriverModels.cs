using System.Collections.Generic;
using System.IO;
using System.Linq;
using BorderCheck.Vehicle;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Import rules and roster for the realistic drivers in Art/Models/Drivers (Mixamo characters exported as
    /// "FBX for Unity", T-pose, with one shared seated clip in Drivers/Animations). Characters import as Humanoid with
    /// high mesh compression; every texture is capped at 512 px ASTC 6x6 on Android so six drivers stay well inside
    /// a 2 GB phone's budget. The roster sorts the characters by gender and holds the seated controller.
    /// </summary>
    public class DriverModels : AssetPostprocessor
    {
        public const string Folder = "Assets/_Project/Art/Models/Drivers";
        private const string AnimFolder = Folder + "/Animations";
        public const string RosterPath = Folder + "/DriverRoster.asset";
        private const string ControllerPath = Folder + "/AC_DriverSeated.controller";
        /// <summary>Stamped on each character's importer; bump it to make the roster re-import them with new rules.</summary>
        private const string ImportRev = "drivers-materials-4";

        /// <summary>Mixamo characters that are women; every other character file counts as a man.</summary>
        private static readonly HashSet<string> FemaleModels = new HashSet<string>
        {
            "kate", "megan", "jody", "jolleen", "elizabeth", "jennifer", "louise", "sophie", "claire", "kaya", "olivia", "maria"
        };

        private bool InDrivers => assetPath.Replace('\\', '/').StartsWith(Folder + "/");
        private bool IsClip => assetPath.Replace('\\', '/').StartsWith(AnimFolder + "/");

        private void OnPreprocessModel()
        {
            if (!InDrivers || assetImporter is not ModelImporter mi) return;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.meshCompression = ModelImporterMeshCompression.High;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // Textures are extracted to Textures/<Name>/, which the default "recursive up" search never looks into.
            // Mixamo's file names carry the character code (Ch01_1001_Diffuse), so a project-wide search is safe.
            mi.materialSearch = ModelImporterMaterialSearch.Everywhere;
            mi.importAnimation = IsClip;
            mi.userData = ImportRev;
        }

        /// <summary>
        /// Sets each driver material up as URP Lit; <see cref="WireMaterials"/> attaches the textures afterwards.
        /// Hair and eyelashes are alpha-tested cards drawn from both sides.
        /// </summary>
        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] animations)
        {
            if (!InDrivers || IsClip) return;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            material.shader = lit;
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.22f);

            string n = description.materialName.ToLowerInvariant();
            if (n.Contains("hair") || n.Contains("eyelash") || n.Contains("lash"))
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
        }

        /// <summary>
        /// Gives each character external material files (Materials/&lt;Name&gt;/), copied from its imported ones, and
        /// points the FBX at them; then attaches the extracted textures. Textures cannot be linked while the FBX is
        /// importing, so they are attached here by Mixamo's fixed naming: sheet 1001 is the body, 1002 (when the
        /// character has one) the hair cards, otherwise the hair is painted on the body sheet.
        /// </summary>
        private static void WireMaterials(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is not ModelImporter mi) return;
            string name = Path.GetFileNameWithoutExtension(modelPath);
            string texFolder = $"{Folder}/Textures/{name}", matFolder = $"{Folder}/Materials/{name}";

            var remapped = mi.GetExternalObjectMap();
            var embedded = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>()
                .Where(m => !remapped.Keys.Any(k => k.type == typeof(Material) && k.name == m.name)).ToList();
            if (embedded.Count > 0)
            {
                Directory.CreateDirectory(matFolder);
                foreach (var source in embedded)
                {
                    string matPath = $"{matFolder}/{source.name}.mat";
                    AssetDatabase.DeleteAsset(matPath);
                    AssetDatabase.CreateAsset(new Material(source) { name = source.name }, matPath);
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), AssetDatabase.LoadAssetAtPath<Material>(matPath));
                }
                mi.SaveAndReimport();
            }

            Texture2D Sheet(string sheet, string kind)
            {
                var guid = AssetDatabase.FindAssets($"_{sheet}_{kind} t:Texture2D", new[] { texFolder }).FirstOrDefault();
                return guid == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { matFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                bool hair = mat.name.ToLowerInvariant().Contains("hair");
                string sheet = hair && Sheet("1002", "Diffuse") != null ? "1002" : "1001";
                var albedo = Sheet(sheet, "Diffuse");
                var normal = Sheet(sheet, "Normal");
                if (albedo == null) { Debug.LogWarning($"[BorderCheck] No {sheet} diffuse sheet for {name}/{mat.name}."); continue; }
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
                else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
                // Hair painted on the body sheet is solid; only separate hair cards need alpha testing.
                if (hair && sheet == "1001")
                {
                    mat.SetFloat("_AlphaClip", 0f);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)RenderQueue.Geometry;
                }
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Builds (or refreshes) the driver roster and its seated controller from the files in the Drivers folder.
        /// Returns null when no character files are there yet; cars then keep their silhouette drivers.
        /// </summary>
        [MenuItem("BorderCheck/Build Driver Roster")]
        public static DriverRoster BuildRoster()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return null;
            var models = AssetDatabase.FindAssets("t:Model", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith(AnimFolder + "/"))
                .OrderBy(p => p)
                .ToList();
            if (models.Count == 0)
            {
                Debug.Log($"[BorderCheck] No driver models in {Folder}; cars keep silhouette drivers.");
                return null;
            }

            // Mixamo packs its textures inside the FBX; pull them out once so the materials can use them (and so the
            // 512 px / ASTC rule above applies to them).
            bool extracted = false;
            foreach (var path in models)
            {
                string texFolder = $"{Folder}/Textures/{Path.GetFileNameWithoutExtension(path)}";
                if (AssetDatabase.IsValidFolder(texFolder) || AssetImporter.GetAtPath(path) is not ModelImporter mi) continue;
                Directory.CreateDirectory(texFolder);
                AssetDatabase.Refresh();
                extracted |= mi.ExtractTextures(texFolder);
            }
            if (extracted) AssetDatabase.Refresh();
            // Textures extracted before the normal-map rule existed still import as colour images.
            foreach (var texPath in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder + "/Textures" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                if (Path.GetFileNameWithoutExtension(texPath).EndsWith("_Normal") && AssetImporter.GetAtPath(texPath) is TextureImporter ti
                    && ti.textureType != TextureImporterType.NormalMap)
                    AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            }
            foreach (var path in models)
            {
                // Re-import any model still on older settings (or with textures it has not yet linked).
                if (extracted || (AssetImporter.GetAtPath(path) is ModelImporter old && old.userData != ImportRev))
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            foreach (var path in models) WireMaterials(path);

            var clip = AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) Debug.LogWarning($"[BorderCheck] No seated clip in {AnimFolder}; drivers will stand in the T-pose.");

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var layers = controller.layers;
            layers[0].iKPass = true;
            var machine = layers[0].stateMachine;
            foreach (var s in machine.states.ToArray()) machine.RemoveState(s.state);
            var seated = machine.AddState("Seated");
            seated.motion = clip;
            machine.defaultState = seated;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);

            var male = new List<GameObject>();
            var female = new List<GameObject>();
            foreach (var path in models)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                string key = Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Split(' ', '_', '@')[0];
                (FemaleModels.Contains(key) ? female : male).Add(go);
            }

            var roster = AssetDatabase.LoadAssetAtPath<DriverRoster>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<DriverRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }
            roster.male = male.ToArray();
            roster.female = female.ToArray();
            roster.seated = controller;
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BorderCheck] Driver roster: {male.Count} men ({string.Join(", ", male.Select(m => m.name))}), " +
                      $"{female.Count} women ({string.Join(", ", female.Select(m => m.name))}), clip {(clip != null ? clip.name : "none")}.");
            return roster;
        }
    }
}
