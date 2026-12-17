using UnityEditor;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Package props for the four contraband types, built from simple parts with enough detail to read as what they
    /// are from a close-up: banded cash bricks with note edges, a wooden crate of labelled bottles lying down, a stack
    /// of striped cigarette cartons with tax stamps, and tape-wrapped parcel bricks. Every prop fits a 34 x 24 cm
    /// footprint and stays under 12 cm tall, the space the vehicle builder clears for it in each bay.
    /// </summary>
    public static class ContrabandProps
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/Contraband";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Contraband";
        private const string TextureFolder = "Assets/_Project/Art/Textures/Generated";

        /// <summary>Prefabs in ContrabandType order without None: Cash, Alcohol, Tobacco, Drugs.</summary>
        public static GameObject[] BuildAll()
        {
            Directory(PrefabFolder);
            Directory(MaterialFolder);
            var notes = Mat("M_Contra_CashPaper", new Color(0.78f, 0.84f, 0.74f), 0.15f);
            notes.SetTexture("_BaseMap", NoteEdgeTexture());
            var band = Mat("M_Contra_Band", new Color(0.9f, 0.84f, 0.66f), 0.25f);
            var bandInk = Mat("M_Contra_BandInk", new Color(0.55f, 0.15f, 0.12f), 0.25f);
            var wood = Mat("M_Contra_CrateWood", new Color(0.52f, 0.38f, 0.22f), 0.12f);
            var stencil = Mat("M_Contra_Stencil", new Color(0.12f, 0.1f, 0.08f), 0.1f);
            var glass = Mat("M_Contra_BottleGlass", new Color(0.16f, 0.34f, 0.18f), 0.85f);
            var label = Mat("M_Contra_Label", new Color(0.92f, 0.88f, 0.76f), 0.3f);
            var labelRed = Mat("M_Contra_LabelRed", new Color(0.66f, 0.12f, 0.1f), 0.3f);
            var cap = Mat("M_Contra_Cap", new Color(0.78f, 0.66f, 0.38f), 0.6f, metallic: 0.7f);
            var carton = Mat("M_Contra_Carton", new Color(0.9f, 0.88f, 0.83f), 0.3f);
            var stripe = Mat("M_Contra_CartonStripe", new Color(0.66f, 0.15f, 0.12f), 0.3f);
            var taxStamp = Mat("M_Contra_TaxStamp", new Color(0.3f, 0.48f, 0.66f), 0.3f);
            var wrap = Mat("M_Contra_Wrap", new Color(0.42f, 0.32f, 0.2f), 0.45f);
            var tape = Mat("M_Contra_Tape", new Color(0.78f, 0.7f, 0.5f), 0.55f);

            return new[]
            {
                Prefab("Contraband_Cash", root =>
                {
                    // Six bricks of notes in two rows with a paper band each, two more laid across the top.
                    for (int i = 0; i < 6; i++)
                    {
                        var p = new Vector3((i % 3 - 1) * 0.1f, 0.022f, (i / 3 - 0.5f) * 0.08f);
                        Brick(root, $"Brick_{i}", p, new Vector3(0.095f, 0.044f, 0.072f), (i % 2) * 3f - 1.5f, notes, band, bandInk);
                    }
                    for (int i = 0; i < 2; i++)
                        Brick(root, $"TopBrick_{i}", new Vector3((i - 0.5f) * 0.09f, 0.066f, 0.01f), new Vector3(0.072f, 0.044f, 0.095f), 80f + i * 9f, notes, band, bandInk);
                }),
                Prefab("Contraband_Alcohol", root =>
                {
                    // Low slatted crate, three bottles lying in it with labels and foil caps.
                    Cube(root, "Bottom", new Vector3(0f, 0.006f, 0f), new Vector3(0.32f, 0.012f, 0.23f), wood, 0f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Cube(root, $"Side_{s}", new Vector3(0f, 0.045f, s * 0.108f), new Vector3(0.32f, 0.07f, 0.014f), wood, 0f);
                        Cube(root, $"End_{s}", new Vector3(s * 0.153f, 0.05f, 0f), new Vector3(0.014f, 0.09f, 0.23f), wood, 0f);
                        Cube(root, $"Stencil_{s}", new Vector3(0f, 0.05f, s * 0.116f), new Vector3(0.12f, 0.025f, 0.002f), stencil, 0f);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        float z = (i - 1) * 0.068f;
                        var bottle = new GameObject($"Bottle_{i}").transform;
                        bottle.SetParent(root, false);
                        bottle.localPosition = new Vector3(i == 1 ? 0.012f : -0.012f, 0.047f, z);
                        bottle.localRotation = Quaternion.Euler(0f, i == 1 ? 180f : 0f, 90f);
                        Prim(bottle, PrimitiveType.Cylinder, "Body", new Vector3(0f, -0.03f, 0f), new Vector3(0.064f, 0.085f, 0.064f), glass);
                        Prim(bottle, PrimitiveType.Cylinder, "Label", new Vector3(0f, -0.03f, 0f), new Vector3(0.066f, 0.04f, 0.066f), label);
                        Prim(bottle, PrimitiveType.Cylinder, "LabelBand", new Vector3(0f, -0.005f, 0f), new Vector3(0.067f, 0.008f, 0.067f), labelRed);
                        Prim(bottle, PrimitiveType.Sphere, "Shoulder", new Vector3(0f, 0.055f, 0f), new Vector3(0.064f, 0.04f, 0.064f), glass);
                        Prim(bottle, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0.09f, 0f), new Vector3(0.024f, 0.03f, 0.024f), glass);
                        Prim(bottle, PrimitiveType.Cylinder, "Cap", new Vector3(0f, 0.122f, 0f), new Vector3(0.027f, 0.012f, 0.027f), cap);
                    }
                }),
                Prefab("Contraband_Tobacco", root =>
                {
                    // Two cartons side by side and one across the top, each with a brand stripe and a blue tax stamp.
                    for (int i = 0; i < 3; i++)
                    {
                        bool top = i == 2;
                        var p = top ? new Vector3(0.01f, 0.083f, 0f) : new Vector3(0f, 0.028f, (i - 0.5f) * 0.118f);
                        float yaw = top ? 7f : i * 2f - 1f;
                        Cube(root, $"Carton_{i}", p, new Vector3(0.27f, 0.054f, 0.11f), carton, yaw);
                        Cube(root, $"Stripe_{i}", p + new Vector3(0f, 0.005f, 0f), new Vector3(0.272f, 0.018f, 0.112f), stripe, yaw);
                        var stamp = Cube(root, $"TaxStamp_{i}", p + new Vector3(0f, 0.028f, 0f), new Vector3(0.03f, 0.002f, 0.112f), taxStamp, yaw);
                        stamp.transform.localPosition += stamp.transform.localRotation * new Vector3(0.09f, 0f, 0f);
                    }
                }),
                Prefab("Contraband_Drugs", root =>
                {
                    // Two wrapped parcel bricks, taped across and along.
                    for (int i = 0; i < 2; i++)
                    {
                        var p = new Vector3((i - 0.5f) * 0.165f, 0.036f, i * 0.02f - 0.01f);
                        float yaw = i * 9f - 4f;
                        Cube(root, $"Brick_{i}", p, new Vector3(0.15f, 0.07f, 0.21f), wrap, yaw);
                        for (int t = -1; t <= 1; t += 2)
                            Cube(root, $"TapeAcross_{i}_{t}", p, new Vector3(0.152f, 0.072f, 0.03f), tape, yaw).transform.localPosition +=
                                Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, t * 0.06f);
                        Cube(root, $"TapeAlong_{i}", p, new Vector3(0.03f, 0.072f, 0.212f), tape, yaw);
                        Cube(root, $"Mark_{i}", p + new Vector3(0f, 0.037f, 0f), new Vector3(0.04f, 0.002f, 0.04f), bandInk, yaw + 45f);
                    }
                }),
            };
        }

        /// <summary>A brick of notes with a paper band round its middle and a printed strip on the band.</summary>
        private static void Brick(Transform root, string name, Vector3 pos, Vector3 size, float yaw, Material notes, Material band, Material ink)
        {
            Cube(root, name, pos, size, notes, yaw);
            var bandSize = new Vector3(size.x + 0.002f, size.y + 0.002f, 0.022f);
            if (size.z < size.x) bandSize = new Vector3(0.022f, size.y + 0.002f, size.z + 0.002f);
            Cube(root, name + "_Band", pos, bandSize, band, yaw);
            Cube(root, name + "_Print", pos + new Vector3(0f, size.y * 0.5f + 0.0012f, 0f), new Vector3(bandSize.x * 0.6f, 0.001f, bandSize.z * 0.5f), ink, yaw);
        }

        /// <summary>Pale paper with fine darker lines, so the side of a brick reads as stacked notes.</summary>
        private static Texture2D NoteEdgeTexture()
        {
            string path = $"{TextureFolder}/T_NoteEdge.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            const int size = 64;
            tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float line = y % 4 == 0 ? 0.72f : 1f;
                float grain = 0.96f + 0.04f * Mathf.PerlinNoise(x * 0.3f, y * 0.7f);
                float v = line * grain;
                tex.SetPixel(x, y, new Color(v, v, v, 1f));
            }
            System.IO.Directory.CreateDirectory(TextureFolder);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static GameObject Prefab(string name, System.Action<Transform> build)
        {
            var root = new GameObject(name);
            build(root.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, float yaw)
        {
            var go = Prim(parent, PrimitiveType.Cube, name, pos, size, mat);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static Material Mat(string name, Color color, float smoothness, float metallic = 0f)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Directory(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
