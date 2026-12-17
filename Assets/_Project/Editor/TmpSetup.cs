using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// TextMeshPro for the game UI: imports TMP's essential resources (settings and shaders) from the bundled
    /// uGUI package, and bakes static SDF font assets from the OFL fonts in Art/Fonts. Static atlases hold exactly
    /// the characters the game uses, so nothing rewrites the assets at runtime.
    /// </summary>
    public static class TmpSetup
    {
        private const string FontFolder = "Assets/_Project/Art/Fonts";
        private const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        /// <summary>Printable ASCII plus the typographic marks the papers and HUD use.</summary>
        private const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "·×–—‘’“”…•°";

        public readonly struct Faces
        {
            public readonly TMP_FontAsset Hud, HudBold, Paper, PaperBold;

            public Faces(TMP_FontAsset hud, TMP_FontAsset hudBold, TMP_FontAsset paper, TMP_FontAsset paperBold)
            {
                Hud = hud;
                HudBold = hudBold;
                Paper = paper;
                PaperBold = paperBold;
            }
        }

        public static bool EssentialsPresent => File.Exists(SettingsPath);

        [MenuItem("BorderCheck/Setup TextMeshPro")]
        public static void Setup()
        {
            if (!EssentialsPresent)
            {
                TMP_PackageResourceImporter.ImportResources(importEssentials: true, importExamples: false, interactive: false);
                AssetDatabase.Refresh();
            }
            Debug.Log(EssentialsPresent
                ? "[BorderCheck] TextMeshPro essentials present"
                : "[BorderCheck] TextMeshPro essentials import started; run the scene build once it finishes");
        }

        /// <summary>The four faces, baking any that are missing. Needs the TMP essentials (for the SDF shader).</summary>
        public static Faces BuildFaces()
        {
            if (!EssentialsPresent)
                throw new System.InvalidOperationException("TextMeshPro essentials are missing: run BorderCheck/Setup TextMeshPro first.");
            return new Faces(
                Bake("BarlowCondensed-SemiBold"),
                Bake("BarlowCondensed-Bold"),
                Bake("CourierPrime-Regular"),
                Bake("CourierPrime-Bold"));
        }

        private static TMP_FontAsset Bake(string fontName)
        {
            string assetPath = $"{FontFolder}/TMP_{fontName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontFolder}/{fontName}.ttf");
            if (font == null) throw new FileNotFoundException($"Font file missing: {FontFolder}/{fontName}.ttf");

            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: false);
            asset.name = $"TMP_{fontName}";
            if (!asset.TryAddCharacters(Charset, out string missing))
                Debug.LogWarning($"[BorderCheck] {fontName} lacks: {missing}");

            AssetDatabase.CreateAsset(asset, assetPath);
            var atlas = asset.atlasTexture;
            atlas.name = $"{asset.name} Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
            asset.material.name = $"{asset.name} Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BorderCheck] Baked {asset.name}: {asset.characterTable.Count} characters in a {atlas.width}x{atlas.height} atlas");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }
    }
}
