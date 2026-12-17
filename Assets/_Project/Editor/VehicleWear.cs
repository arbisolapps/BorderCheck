using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Weathering for the vehicle prefabs: a tileable grime/dust/rust-speck detail texture for the paint materials,
    /// a mud-splatter atlas, and a per-vehicle mud mesh made of splatter quads stuck to the lower body (rocker panels,
    /// wheel arches, bumpers). Textures are generated with a fixed seed and only rewritten when their bytes change.
    /// </summary>
    public static class VehicleWear
    {
        private const string TexRoot = "Assets/_Project/Art/Textures/Generated";
        private const string MeshRoot = "Assets/_Project/Art/Meshes/Vehicles";
        private const string MatRoot = "Assets/_Project/Art/Materials/Vehicles";
        public const string GrimePath = TexRoot + "/T_VehGrime_Detail.png";
        public const string MudAtlasPath = TexRoot + "/T_VehMud_Atlas.png";

        /// <summary>Paint detail tiling on the vehicles' UV0.</summary>
        public static readonly Vector2 GrimeTiling = new Vector2(3f, 3f);

        // ---------------------------------------------------------------- textures

        /// <summary>Tileable linear detail map, 0.5 grey = no change (URP Lit detail albedo, scaled mode).</summary>
        public static Texture2D GrimeTexture()
        {
            const int size = 512;
            var rng = new System.Random(7341);
            var broad = new TileNoise(rng, 4);
            var mid = new TileNoise(rng, 16);
            var fine = new TileNoise(rng, 64);
            var speck = new TileNoise(rng, 128);
            var rustField = new TileNoise(rng, 8);

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float b = broad.Fbm(u, v, 3);   // oxidation / dust mottling
                float m = mid.Fbm(u, v, 2);     // smears
                float f = fine.Sample(u, v);    // fine dirt grain
                float s = speck.Sample(u, v);   // speck mask

                // Base around 0.5: light dust patches lift, grime patches darken.
                float g = 0.5f + (b - 0.5f) * 0.16f + (m - 0.5f) * 0.08f + (f - 0.5f) * 0.05f;
                float r = g, gg = g, bb = g;

                // Dust is warm and slightly desaturating; grime is a cool dark.
                float dust = Edge(0.55f, 0.75f, b);
                r += dust * 0.03f; gg += dust * 0.02f;

                // Dark dirt specks.
                if (s > 0.86f)
                {
                    float k = Mathf.InverseLerp(0.86f, 1f, s);
                    r -= k * 0.18f; gg -= k * 0.18f; bb -= k * 0.17f;
                }

                // Rust specks cluster where the rust field is high.
                float rustZone = Edge(0.6f, 0.8f, rustField.Fbm(u, v, 2));
                if (rustZone > 0f && s < 0.12f)
                {
                    float k = Mathf.InverseLerp(0.12f, 0f, s) * rustZone;
                    r = Mathf.Lerp(r, 0.46f, k); gg = Mathf.Lerp(gg, 0.27f, k); bb = Mathf.Lerp(bb, 0.17f, k);
                }

                px[y * size + x] = new Color32(To8(r), To8(gg), To8(bb), 255);
            }

            return WriteTexture(GrimePath, size, px, linear: true, alpha: false, maxSize: 512);
        }

        // Atlas cells: 0 spray band (wide quads along sills and bumpers), 1 arch spray fan, 2-3 small clumps.
        private const int CellBand = 0, CellFan = 1, CellClumpA = 2, CellClumpB = 3;
        private const float BandAspect = 2f;

        /// <summary>
        /// 2x2 atlas of road mud. RGB is mud colour variation; each speckle carries its own alpha level, so the
        /// material's alpha cutoff (set per car) decides how dense the spray looks.
        /// </summary>
        public static Texture2D MudAtlasTexture()
        {
            const int size = 512, cell = size / 2;
            var px = new Color32[size * size];
            var tone = new TileNoise(new System.Random(9917), 16);
            for (int c = 0; c < 4; c++)
            {
                var rng = new System.Random(4100 + c * 31);
                float F() => (float)rng.NextDouble();
                var edge = new TileNoise(rng, 8);
                int ox = (c % 2) * cell, oy = (c / 2) * cell;
                float aspect = c == CellBand ? BandAspect : 1f;

                // Speckles in quad space (v = 0 is the edge nearest the road or the tyre).
                var dots = new List<(float x, float y, float r, float level)>();
                if (c == CellBand)
                {
                    for (int i = 0; i < 1500; i++)
                    {
                        float v = Mathf.Pow(F(), 2.1f) * 0.92f;
                        dots.Add((F(), v, Mathf.Lerp(0.006f, 0.03f, Mathf.Pow(F(), 3f)) * (1.2f - v), Mathf.Lerp(0.3f, 1f, F())));
                    }
                }
                else if (c == CellFan)
                {
                    for (int i = 0; i < 1100; i++)
                    {
                        float ang = Mathf.Lerp(-72f, 72f, F()) * Mathf.Deg2Rad;
                        float d = Mathf.Pow(F(), 1.7f) * 0.9f;
                        dots.Add((0.5f + Mathf.Sin(ang) * d * 0.55f, Mathf.Cos(ang) * d, Mathf.Lerp(0.006f, 0.032f, Mathf.Pow(F(), 3f)) * (1.25f - d), Mathf.Lerp(0.3f, 1f, F())));
                    }
                }
                else
                {
                    dots.Add((0.5f, 0.5f, 0.2f + F() * 0.05f, 1f));
                    int sats = 14 + rng.Next(10);
                    for (int i = 0; i < sats; i++)
                    {
                        float a = F() * Mathf.PI * 2f;
                        float d = 0.2f + F() * 0.22f;
                        dots.Add((0.5f + Mathf.Cos(a) * d, 0.5f + Mathf.Sin(a) * d, 0.01f + F() * 0.03f, Mathf.Lerp(0.4f, 1f, F())));
                    }
                }

                for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                    float n = edge.Fbm(u, v, 3) - 0.5f;
                    float a = 0f;
                    foreach (var d in dots)
                    {
                        float dx = (u - d.x) * aspect, dy = v - d.y;
                        if (Mathf.Abs(dx) > d.r * 1.6f || Mathf.Abs(dy) > d.r * 1.6f) continue;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy) / d.r + n * (d.r > 0.1f ? 0.9f : 0.35f);
                        a = Mathf.Max(a, d.level * (1f - Edge(0.6f, 1.05f, dist)));
                    }

                    // Caked crust along the edge nearest the tyre. Bands get none: a band stepped up a curved
                    // sill would carry its crust mid-panel as a streak.
                    if (c == CellFan)
                    {
                        float fx = (u - 0.5f) / 0.55f;
                        a = Mathf.Max(a, 1f - Edge(0.06f, 0.16f, Mathf.Sqrt(fx * fx + v * v) + n * 0.12f));
                    }

                    // Clean border so neighbouring cells never bleed in with mipmaps; bands fade at their ends so
                    // overlapping quads blend into one strip.
                    float sideFade = c == CellBand ? Edge(0f, 0.12f, Mathf.Min(u, 1f - u) + n * 0.06f) : 1f;
                    float border = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    a *= Edge(0f, 0.02f, border) * sideFade;

                    // Thick mud is darker and wetter; thin speckles are lighter dried dust.
                    float tn = tone.Sample((ox + x) / (float)size, (oy + y) / (float)size);
                    float thick = Edge(0.5f, 1f, a);
                    float r = Mathf.Lerp(0.95f, 0.74f, thick) + (tn - 0.5f) * 0.14f;
                    float g = Mathf.Lerp(0.88f, 0.64f, thick) + (tn - 0.5f) * 0.12f;
                    float b = Mathf.Lerp(0.74f, 0.5f, thick) + (tn - 0.5f) * 0.1f;
                    px[(oy + y) * size + ox + x] = new Color32(To8(r), To8(g), To8(b), To8(a));
                }
            }
            return WriteTexture(MudAtlasPath, size, px, linear: false, alpha: true, maxSize: 512);
        }

        /// <summary>Shared alpha-clipped mud material; per-car coverage and tint come from a property block.</summary>
        public static Material MudMaterial()
        {
            string path = $"{MatRoot}/M_Veh_Mud.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", MudAtlasTexture());
            m.SetColor("_BaseColor", new Color(0.62f, 0.52f, 0.4f));
            m.SetFloat("_Smoothness", 0.25f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------- mud mesh

        /// <summary>
        /// Builds the mud mesh for one vehicle: spray bands along the sills and lower bumpers, spray fans round the
        /// wheel arches and a few clumps. Rays are cast at the body from outside against temporary mesh colliders and
        /// each quad is laid on the surface it hits.
        /// </summary>
        /// <param name="targets">Body renderers mud may stick to (no tyres, glass, lights or interior).</param>
        /// <param name="wheels">Wheel centres in vehicle space with their axle side (-1, 0 for an axle-wide mesh, +1).</param>
        public static Mesh BuildMudMesh(string vehicleName, IReadOnlyList<Renderer> targets, Bounds body,
            IReadOnlyList<(Vector3 centre, int side)> wheels, float wheelRadius)
        {
            var colliders = new List<MeshCollider>();
            try
            {
                foreach (var r in targets)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    colliders.Add(mc);
                }
                Physics.SyncTransforms();

                var rng = new System.Random(StableHash(vehicleName));
                float F() => (float)rng.NextDouble();
                var quads = new List<Splat>();
                float ext = body.extents.x + 0.6f;
                float rad = Mathf.Max(wheelRadius, 0.25f);
                float scale = Mathf.Clamp(rad / 0.3f, 0.9f, 1.6f); // lorries get bigger spray

                bool CastSide(int side, float y, float z, out RaycastHit hit)
                {
                    var ray = new Ray(new Vector3(body.center.x + side * ext, y, z), new Vector3(-side, 0f, 0f));
                    return Cast(colliders, ray, ext * 2f, out hit)
                           && hit.normal.x * side > 0.3f
                           && Mathf.Abs(hit.point.x - body.center.x) > body.extents.x * 0.6f;
                }

                bool CastEnd(int end, float x, float y, out RaycastHit hit)
                {
                    float zOut = end > 0 ? body.max.z + 0.6f : body.min.z - 0.6f;
                    var ray = new Ray(new Vector3(x, y, zOut), new Vector3(0f, 0f, -end));
                    return Cast(colliders, ray, body.size.z + 1.2f, out hit) && hit.normal.z * end > 0.3f;
                }

                // Lowest point of the body side at this spot: the sill edge the spray band hangs from.
                bool FindBottom(Func<float, (bool ok, RaycastHit hit)> castAt, float fromY, float toY, out RaycastHit bottom)
                {
                    for (float y = fromY; y <= toY; y += 0.02f)
                    {
                        var (ok, hit) = castAt(y);
                        if (ok) { bottom = hit; return true; }
                    }
                    bottom = default;
                    return false;
                }

                // A quad must lie on the body: corners and edge midpoints are checked against the surface. A quad
                // that floats off a curve or bridges an opening (wheel arch, grille) shrinks, then is dropped.
                bool Add(Splat s)
                {
                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        if (Fits(colliders, s)) { quads.Add(s); return true; }
                        s.Width *= 0.75f;
                        s.Height *= 0.75f;
                    }
                    return false;
                }

                var front = wheels.Where(w => w.centre.z > body.center.z).ToList();
                var rear = wheels.Where(w => w.centre.z <= body.center.z).ToList();
                float frontZ = front.Count > 0 ? front.Average(w => w.centre.z) : body.max.z - rad * 2f;
                float rearZ = rear.Count > 0 ? rear.Average(w => w.centre.z) : body.min.z + rad * 2f;
                float axleY = wheels.Count > 0 ? wheels.Average(w => w.centre.y) : rad;
                float bandH = 0.24f * scale;

                void Band(int side, float z0, float z1)
                {
                    for (float z = z0; z < z1; z += bandH * 0.6f)
                    {
                        float zz = Mathf.Min(z + (F() - 0.5f) * 0.06f, z1);
                        if (!FindBottom(y => (CastSide(side, y, zz, out var h), h), axleY - rad * 0.6f, axleY + rad * 0.9f, out var bottom)) continue;
                        // Where the sill turns under, step up the panel until the band lies flat on it.
                        foreach (float k in new[] { 0.55f, 0.9f, 1.3f })
                        {
                            if (!CastSide(side, bottom.point.y + bandH * k, zz, out var hit)) continue;
                            if (Add(Splat.Make(hit, Vector3.up, bandH * BandAspect, bandH, CellBand, 0f))) break;
                        }
                    }
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    // Sills: between the axles and out to the body ends.
                    Band(side, rearZ + rad * 1.1f, frontZ - rad * 1.1f);
                    Band(side, body.min.z + 0.12f, rearZ - rad * 1.1f);
                    Band(side, frontZ + rad * 1.1f, body.max.z - 0.12f);

                    // Arches: fans thrown outwards from the tyre, heavier behind the wheel.
                    foreach (var w in wheels.Where(w => w.side == 0 || w.side == side))
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            float t = (i + F() * 0.8f) / 12f;
                            float ang = Mathf.Lerp(15f, 165f, t) * Mathf.Deg2Rad;
                            var radial = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang));
                            Vector3 lip = w.centre + radial * rad * Mathf.Lerp(1.12f, 1.35f, F());
                            if (!CastSide(side, lip.y, lip.z, out var hit)) continue;
                            float size = Mathf.Lerp(0.2f, 0.32f, F()) * scale * (radial.z < 0f ? 1.15f : 0.9f);
                            Add(Splat.Make(hit, radial, size, size, CellFan, size * 0.58f));
                        }
                    }

                    // A few clumps low on the panels.
                    for (int i = 0; i < 14; i++)
                    {
                        float z = Mathf.Lerp(body.min.z + 0.2f, body.max.z - 0.2f, F());
                        float y = axleY - rad * 0.3f + Mathf.Pow(F(), 2.2f) * rad * 1.1f;
                        if (!CastSide(side, y, z, out var hit)) continue;
                        float size = Mathf.Lerp(0.05f, 0.11f, F()) * scale;
                        var up = Quaternion.AngleAxis(Mathf.Lerp(-40f, 40f, F()), hit.normal) * Vector3.up;
                        Add(Splat.Make(hit, up, size, size, F() < 0.5f ? CellClumpA : CellClumpB, 0f));
                    }
                }

                // Lower ends: the rear catches most of the spray.
                foreach (var (end, count) in new[] { (1, 3), (-1, 5) })
                {
                    for (int i = 0; i < count; i++)
                    {
                        float x = body.center.x + Mathf.Lerp(-0.8f, 0.8f, (i + 0.5f) / count) * body.extents.x;
                        if (!FindBottom(y => (CastEnd(end, x, y, out var h), h), axleY - rad * 0.6f, axleY + rad * 0.9f, out var bottom)) continue;
                        if (!CastEnd(end, x, bottom.point.y + bandH * 0.55f, out var hit)) continue;
                        Add(Splat.Make(hit, Vector3.up, bandH * BandAspect, bandH, CellBand, 0f));
                    }
                }

                return WriteMesh(vehicleName, quads);
            }
            finally
            {
                foreach (var c in colliders) if (c != null) Object.DestroyImmediate(c);
            }
        }

        private static bool Fits(List<MeshCollider> colliders, Splat s)
        {
            const float probe = 0.25f, tolerance = 0.05f;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                if (i == 0 && j == 0) continue;
                var p = s.Centre + s.Right * (i * s.Width * 0.42f) + s.Up * (j * s.Height * 0.42f);
                var ray = new Ray(p + s.Normal * probe, -s.Normal);
                if (!Cast(colliders, ray, probe + 0.2f, out var hit)) return false;
                if (Mathf.Abs(hit.distance - probe) > tolerance) return false;
            }
            return true;
        }

        private static bool Cast(List<MeshCollider> colliders, Ray ray, float dist, out RaycastHit best)
        {
            best = default;
            bool found = false;
            foreach (var c in colliders)
            {
                if (!c.Raycast(ray, out var hit, dist)) continue;
                if (found && hit.distance >= best.distance) continue;
                best = hit;
                found = true;
            }
            return found;
        }

        private struct Splat
        {
            public Vector3 Centre, Normal, Right, Up;
            public float Width, Height;
            public int Cell;

            /// <summary>A quad on the hit surface. <paramref name="upHint"/> is where the atlas cell's top points
            /// (projected onto the surface); <paramref name="shiftUp"/> moves the quad that far along it, so a fan's
            /// bottom edge sits on the hit point.</summary>
            public static Splat Make(RaycastHit hit, Vector3 upHint, float width, float height, int cell, float shiftUp)
            {
                var n = hit.normal.normalized;
                var up = upHint - n * Vector3.Dot(upHint, n);
                if (up.sqrMagnitude < 1e-4f) up = Vector3.Cross(n, Vector3.right);
                up.Normalize();
                // Right as seen by a viewer facing the surface, so the quad winds clockwise towards them (front face).
                var right = Vector3.Cross(n, up).normalized;
                up = Vector3.Cross(right, n);
                return new Splat
                {
                    Centre = hit.point + up * shiftUp,
                    Normal = n,
                    Right = right,
                    Up = up,
                    Width = width,
                    Height = height,
                    Cell = cell,
                };
            }
        }

        private static Mesh WriteMesh(string vehicleName, List<Splat> quads)
        {
            var verts = new List<Vector3>(quads.Count * 4);
            var normals = new List<Vector3>(quads.Count * 4);
            var uvs = new List<Vector2>(quads.Count * 4);
            var tris = new List<int>(quads.Count * 6);
            for (int i = 0; i < quads.Count; i++)
            {
                var s = quads[i];
                // Each later quad sits a hair further out so overlapping quads never z-fight.
                var c = s.Centre + s.Normal * (0.01f + (i % 24) * 0.0006f);
                var rx = s.Right * (s.Width * 0.5f);
                var uy = s.Up * (s.Height * 0.5f);
                int b = verts.Count;
                verts.Add(c - rx - uy); verts.Add(c + rx - uy); verts.Add(c + rx + uy); verts.Add(c - rx + uy);
                for (int k = 0; k < 4; k++) normals.Add(s.Normal);
                float u0 = (s.Cell % 2) * 0.5f, v0 = (s.Cell / 2) * 0.5f;
                uvs.Add(new Vector2(u0, v0)); uvs.Add(new Vector2(u0 + 0.5f, v0));
                uvs.Add(new Vector2(u0 + 0.5f, v0 + 0.5f)); uvs.Add(new Vector2(u0, v0 + 0.5f));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }

            EnsureFolder(MeshRoot);
            string path = $"{MeshRoot}/Mesh_Mud_{vehicleName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh();
            mesh.Clear();
            mesh.name = $"Mud_{vehicleName}";
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            Debug.Log($"[BorderCheck] {vehicleName}: mud layer {quads.Count} quads.");
            return mesh;
        }

        // ---------------------------------------------------------------- helpers

        private static Texture2D WriteTexture(string path, int size, Color32[] px, bool linear, bool alpha, int maxSize)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, linear);
            tex.SetPixels32(px);
            tex.Apply();
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool changed = !File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes);
            if (changed)
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.sRGBTexture == linear) { ti.sRGBTexture = !linear; dirty = true; }
                if (ti.alphaIsTransparency != alpha) { ti.alphaIsTransparency = alpha; dirty = true; }
                var wrap = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                // Alpha-clipped speckles would thin out in the smaller mips without this.
                if (alpha && !ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.45f; dirty = true; }
                // Car textures on Android: at most 512 px, ASTC 8x8 (approved 2026-12-17, APK size pass).
                int androidMax = Mathf.Min(maxSize, 512);
                var android = ti.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_8x8 || android.maxTextureSize != androidMax)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = androidMax;
                    android.format = TextureImporterFormat.ASTC_8x8;
                    ti.SetPlatformTextureSettings(android);
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Shader-style smoothstep: 0 below <paramref name="e0"/>, 1 above <paramref name="e1"/>
        /// (Mathf.SmoothStep interpolates between its first two arguments instead).</summary>
        private static float Edge(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static byte To8(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        /// <summary>FNV-1a: stable across runs, unlike string.GetHashCode.</summary>
        private static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)h;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Value noise on a lattice that wraps at the texture edge, so the result tiles.</summary>
        private sealed class TileNoise
        {
            private readonly int _period;
            private readonly float[] _grid;

            public TileNoise(System.Random rng, int period)
            {
                _period = period;
                _grid = new float[period * period * 8]; // spare octaves at 2x, 4x, 8x the base period share the table
                for (int i = 0; i < _grid.Length; i++) _grid[i] = (float)rng.NextDouble();
            }

            public float Sample(float u, float v) => Sample(u, v, _period, 0);

            public float Fbm(float u, float v, int octaves)
            {
                float sum = 0f, amp = 0.5f, norm = 0f;
                int p = _period;
                for (int o = 0; o < octaves; o++)
                {
                    sum += Sample(u, v, p, o * 977) * amp;
                    norm += amp;
                    amp *= 0.5f;
                    p *= 2;
                }
                return sum / norm;
            }

            private float Sample(float u, float v, int period, int salt)
            {
                float x = u * period, y = v * period;
                int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                float fx = x - x0, fy = y - y0;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                float a = At(x0, y0, period, salt), b = At(x0 + 1, y0, period, salt);
                float c = At(x0, y0 + 1, period, salt), d = At(x0 + 1, y0 + 1, period, salt);
                return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
            }

            private float At(int x, int y, int period, int salt)
            {
                x = ((x % period) + period) % period;
                y = ((y % period) + period) % period;
                int idx = (x * 73856093 ^ y * 19349663 ^ salt * 83492791) & int.MaxValue;
                return _grid[idx % _grid.Length];
            }
        }
    }
}
