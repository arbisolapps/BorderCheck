using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Rain on the cars: measurements and textures for water droplets on the paint and glass.
    /// </summary>
    public static class WetLook
    {
        public const string DropletPath = "Assets/_Project/Art/Textures/Generated/T_VehDroplets_N.png";

        /// <summary>
        /// The paint's droplet normal shares the grime's UV transform (URP Lit has one detail tiling). The paint UVs of
        /// every car span about 5.5-7 m per UV unit (logged by the menu below), so at the grime tiling of 3 one tile of
        /// this texture covers about 1.9 m, and 2048 pixels give roughly 1 mm per pixel.
        /// </summary>
        private const int DropletSize = 2048;

        /// <summary>Glass tiling: its UVs span about 3.3 m per unit, so this keeps a tile near the paint's 1.9 m.</summary>
        public static readonly Vector2 GlassTiling = new Vector2(1.7f, 1.7f);

        /// <summary>
        /// Tileable normal map of water beads: spherical caps meeting the surface at about 50 degrees (water on old,
        /// unwaxed paint), mostly 2-4 mm across with a few larger drops, covering about a quarter of the surface.
        /// Flat elsewhere, so the paint's own look is untouched between the beads. Fixed seed; only rewritten when
        /// its bytes change.
        /// </summary>
        public static Texture2D DropletNormal()
        {
            // Generated once per domain reload: every paint and glass material asks for it.
            if (_droplets != null) return _droplets;
            _droplets = GenerateDropletNormal();
            return _droplets;
        }

        private static Texture2D _droplets;

        private static Texture2D GenerateDropletNormal()
        {
            const int size = DropletSize;
            var rng = new System.Random(52117);
            var height = new float[size * size];
            var nx = new float[size * size];
            var ny = new float[size * size];
            float sinContact = Mathf.Sin(50f * Mathf.Deg2Rad);
            long covered = 0, target = (long)(size * (long)size * 0.24);
            while (covered < target)
            {
                // Mostly small beads, a long tail of larger ones (radius in pixels, about 1 mm each).
                double u = rng.NextDouble();
                float r = 1.6f + (float)(u * u * u) * 7.5f;
                float cx = (float)rng.NextDouble() * size, cy = (float)rng.NextDouble() * size;
                float sphere = r / sinContact;                       // radius of the sphere the cap is cut from
                float baseZ = Mathf.Sqrt(sphere * sphere - r * r);   // its centre's depth below the surface
                int x0 = Mathf.FloorToInt(cx - r), x1 = Mathf.CeilToInt(cx + r);
                int y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, d2 = dx * dx + dy * dy;
                    if (d2 >= r * r) continue;
                    float z = Mathf.Sqrt(sphere * sphere - d2);
                    float h = z - baseZ;
                    int i = ((y % size + size) % size) * size + ((x % size + size) % size);
                    if (h <= height[i]) continue;
                    if (height[i] <= 0f) covered++;
                    height[i] = h;
                    nx[i] = dx / sphere;
                    ny[i] = dy / sphere;
                }
            }

            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float x = nx[i], y = ny[i], z = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y));
                px[i] = new Color32(To8(x * 0.5f + 0.5f), To8(y * 0.5f + 0.5f), To8(z * 0.5f + 0.5f), 255);
            }
            return WriteNormalMap(DropletPath, size, px);
        }

        private static byte To8(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        private static Texture2D WriteNormalMap(string path, int size, Color32[] px)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            if (!System.IO.File.Exists(path) || !System.IO.File.ReadAllBytes(path).SequenceEqual(bytes))
            {
                System.IO.File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (ti.maxTextureSize != size) { ti.maxTextureSize = size; dirty = true; }
                var android = ti.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6 || android.maxTextureSize != size)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = size;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(android);
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Logs, per vehicle prefab, how many metres of paint one UV unit spans (square root of world area over UV
        /// area, area-weighted over the paint triangles), so droplet textures can be sized to the cars' UV layout.
        /// </summary>
        [MenuItem("BorderCheck/Dev/Log Vehicle Paint UV Density")]
        public static void LogPaintUvDensity()
        {
            LogUvDensity("Paint");
            LogUvDensity("Glass");
        }

        private static void LogUvDensity(string part)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab Veh_", new[] { "Assets/_Project/Prefabs/Vehicles" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                double world = 0, uv = 0;
                var spread = new List<double>();
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mesh = mf.sharedMesh;
                    var mats = r.sharedMaterials;
                    var verts = mesh.vertices;
                    var uvs = mesh.uv;
                    if (uvs == null || uvs.Length != verts.Length) continue;
                    var m = r.transform.localToWorldMatrix;
                    for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                    {
                        if (mats[s] == null || !mats[s].name.Contains(part)) continue;
                        var tris = mesh.GetTriangles(s);
                        double sw = 0, su = 0;
                        for (int i = 0; i < tris.Length; i += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(verts[tris[i]]), b = m.MultiplyPoint3x4(verts[tris[i + 1]]), c = m.MultiplyPoint3x4(verts[tris[i + 2]]);
                            double wa = Vector3.Cross(b - a, c - a).magnitude * 0.5;
                            Vector2 ua = uvs[tris[i]], ub = uvs[tris[i + 1]], uc = uvs[tris[i + 2]];
                            double ta = Mathf.Abs((ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y)) * 0.5;
                            if (ta < 1e-12 || wa < 1e-8) continue;
                            sw += wa; su += ta;
                            spread.Add(System.Math.Sqrt(wa / ta));
                        }
                        world += sw; uv += su;
                    }
                }
                if (uv <= 0) { Debug.Log($"[WetLook] {prefab.name} {part}: no UVs"); continue; }
                spread.Sort();
                double p10 = spread[spread.Count / 10], p50 = spread[spread.Count / 2], p90 = spread[spread.Count * 9 / 10];
                Debug.Log($"[WetLook] {prefab.name} {part}: {world:F1} m2, {System.Math.Sqrt(world / uv):F2} m per UV unit " +
                          $"(per triangle p10 {p10:F2}, median {p50:F2}, p90 {p90:F2})");
            }
        }
    }
}
