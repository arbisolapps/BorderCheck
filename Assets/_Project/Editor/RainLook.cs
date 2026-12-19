using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Generated art for the rain: a soft streak for the near drops, a sheet of streaks for the distant rain cylinder,
    /// a ring for the ripples on the road, and the cylinder mesh. Fixed seeds; files are only rewritten when their bytes
    /// change, so rebuilds stay quiet.
    /// </summary>
    public static class RainLook
    {
        private const string TexRoot = "Assets/_Project/Art/Textures/Generated";
        private const string MeshPath = "Assets/_Project/Art/Meshes/M_RainCylinder.asset";

        /// <summary>One drop's motion streak: white, alpha soft across its width and tapered at both ends.</summary>
        public static Texture2D StreakTexture()
        {
            const int w = 16, h = 128;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float across = (x + 0.5f) / w * 2f - 1f;
                float along = (y + 0.5f) / h;
                float width = Mathf.Exp(-across * across * 6f);
                // Brighter towards the leading (lower) end, fading out behind it.
                float length = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.55f, along)) * Mathf.SmoothStep(0f, 1f, along / 0.12f);
                px[y * w + x] = new Color32(255, 255, 255, To8(width * length));
            }
            return Write($"{TexRoot}/T_RainStreak.png", w, h, px, TextureWrapMode.Clamp);
        }

        /// <summary>A tileable sheet of thin streaks of mixed length and strength, for the scrolling distant rain.</summary>
        public static Texture2D SheetTexture()
        {
            const int w = 256, h = 512;
            var alpha = new float[w * h];
            var rng = new System.Random(9026);
            for (int k = 0; k < 90; k++)
            {
                int x = rng.Next(w);
                int y0 = rng.Next(h);
                int len = 24 + rng.Next(110);
                float a = 0.25f + (float)rng.NextDouble() * 0.75f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)len;
                    float v = a * Mathf.Sin(t * Mathf.PI);
                    int y = (y0 + i) % h;
                    alpha[y * w + x] = Mathf.Max(alpha[y * w + x], v);
                    int x1 = (x + 1) % w;
                    alpha[y * w + x1] = Mathf.Max(alpha[y * w + x1], v * 0.35f);
                }
            }
            var px = alpha.Select(a => new Color32(255, 255, 255, To8(a))).ToArray();
            return Write($"{TexRoot}/T_RainSheet.png", w, h, px, TextureWrapMode.Repeat);
        }

        /// <summary>
        /// A soft standing puff of splash mist: densest a little above its foot, fading out sideways and upwards, and
        /// clear along the bottom edge so it never shows a line where it meets the ground.
        /// </summary>
        public static Texture2D MistTexture()
        {
            const int s = 64;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float across = (x + 0.5f) / s * 2f - 1f;
                float up = (y + 0.5f) / s;
                float width = Mathf.Exp(-across * across * 3f) * (1f - Mathf.SmoothStep(0.75f, 1f, Mathf.Abs(across)));
                float height = Mathf.SmoothStep(0f, 1f, up / 0.18f) * Mathf.Pow(1f - up, 2.2f);
                px[y * s + x] = new Color32(255, 255, 255, To8(width * height * 1.6f));
            }
            return Write($"{TexRoot}/T_RainMist.png", s, s, px, TextureWrapMode.Clamp);
        }

        /// <summary>A thin soft ring for a raindrop's ripple, seen from above.</summary>
        public static Texture2D RingTexture()
        {
            const int s = 64;
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.07f, 2f)) + 0.35f * Mathf.Exp(-Mathf.Pow((d - 0.5f) / 0.06f, 2f));
                px[y * s + x] = new Color32(255, 255, 255, To8(Mathf.Clamp01(ring) * (d < 1f ? 1f : 0f)));
            }
            return Write($"{TexRoot}/T_RainRipple.png", s, s, px, TextureWrapMode.Clamp);
        }

        /// <summary>
        /// Open cylinder of radius 1 from y 0 to y 1, for the distant rain round the camera. uv.x runs 0 to 6 round it
        /// (the sheet texture repeats six times), uv.y 0 to 1 up it.
        /// </summary>
        public static Mesh CylinderMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh != null) return mesh;
            const int seg = 32;
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = d;
                verts[i * 2 + 1] = d + Vector3.up;
                uvs[i * 2] = new Vector2(i / (float)seg * 6f, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)seg * 6f, 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                tris[i * 6] = a; tris[i * 6 + 1] = a + 1; tris[i * 6 + 2] = a + 2;
                tris[i * 6 + 3] = a + 2; tris[i * 6 + 4] = a + 1; tris[i * 6 + 5] = a + 3;
            }
            mesh = new Mesh { name = "RainCylinder", vertices = verts, uv = uvs, triangles = tris };
            // Large bounds: the cylinder is drawn round the camera wherever it looks.
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            Directory.CreateDirectory(Path.GetDirectoryName(MeshPath));
            AssetDatabase.CreateAsset(mesh, MeshPath);
            return mesh;
        }

        /// <summary>
        /// The near rain's material: streak texture on the lit rain shader, so drops glow in headlight beams and under
        /// lamps. Created if missing, otherwise brought back to these settings.
        /// </summary>
        public static Material RainMaterial(string matRoot)
        {
            var path = $"{matRoot}/M_Rain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("BorderCheck/RainLit"));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("BorderCheck/RainLit");
            m.SetTexture("_BaseMap", StreakTexture());
            m.SetColor("_BaseColor", new Color(0.68f, 0.74f, 0.84f, 0.2f));
            m.SetFloat("_AmbientScale", 1f);
            m.SetFloat("_LightGain", 1.5f);
            m.SetFloat("_ForwardScatter", 2f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static byte To8(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        private static Texture2D Write(string path, int w, int h, Color32[] px, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; dirty = true; }
                var android = ti.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(android);
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
