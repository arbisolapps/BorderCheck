using System.Collections.Generic;
using System.IO;
using BorderCheck.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Ground cover on the open mud beyond the road, aprons and compound: grass tufts, a few Poly Haven ferns and
    /// shrubs, small stones and shallow puddle decals. Everything sits under one Medium-tier TierOptional root, casts
    /// no shadows and is merged into a few meshes (grass patches, stones per 12 m cell, one puddle mesh).
    /// Placement is deterministic and rejects any spot on or near the road, a building, a fence, a prop or a vehicle path.
    /// </summary>
    public static class GroundCover
    {
        private const string MatPath = "Assets/_Project/Art/Materials/M_Ground_Puddle.mat";
        private const string StoneFallbackPath = "Assets/_Project/Art/Materials/M_Ground_Stone.mat";
        private const string KerbMatPath = "Assets/_Project/Art/Materials/M_Concrete_Kerb.mat";
        private const string MeshRoot = "Assets/_Project/Art/Meshes/GroundCover";

        // Mud tile tops sit at y = -0.01 (BorderPostSceneBuilder.BuildEnvironment).
        private const float GroundY = -0.01f;
        // The asphalt runs x -9.5..4 (BorderPostSceneBuilder: centre -2.75, width 13.5). Nothing goes on it; the gravel
        // shoulders and the mud beyond are open, with aprons, kerbs, the pit and buildings kept clear by their bounds
        // and the vehicles by their paths.
        private const float BandMinX = -9.6f, BandMaxX = 4.1f;
        // The area the player sees: both shoulders down the inbound road to the far-road view, the yard and the exit.
        private static readonly Vector2 AreaMin = new Vector2(-30f, -70f), AreaMax = new Vector2(30f, 35f);
        private const float PathClearance = 2.5f;

        private struct Disc { public float X, Z, R; }

        private sealed class Ctx
        {
            public readonly System.Random Rng = new System.Random(90417);
            public readonly List<Bounds> Blockers = new List<Bounds>();
            public readonly List<Disc> Placed = new List<Disc>();
            public Vector3[][] Paths;
        }

        /// <summary>
        /// Adds a "GroundCover" root under <paramref name="environment"/>. Call it once every other environment object
        /// exists (it reads their renderer bounds). <paramref name="vehiclePaths"/> is optional: the road band is already
        /// excluded, but when given, spots within 2.5 m of any path segment are rejected too.
        /// </summary>
        public static void Build(Transform environment, Vector3[][] vehiclePaths = null)
        {
            var old = environment.Find("GroundCover");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var ctx = new Ctx { Paths = vehiclePaths };
            foreach (var r in environment.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.name.StartsWith("Ground_Mud_")) continue;
                var b = r.bounds;
                // Flat ground layers and decals (gravel shoulders, road tiles, stains, seam bands) are ground, not obstacles.
                if (b.size.y < 0.06f) continue;
                // Trees: grass and stones may sit under the crowns; only the trunk itself is kept clear.
                if (r.name == "Foliage") continue;
                if (r.name == "Trunk") b = new Bounds(new Vector3(b.center.x, b.center.y, b.center.z), new Vector3(0.6f, b.size.y, 0.6f));
                // Skip sky and haze shells, and anything that only exists high above the ground (wires, canopies).
                if (b.size.x > 70f || b.size.z > 70f || b.min.y > 1.2f) continue;
                b.Expand(new Vector3(1f, 0f, 1f)); // 0.5 m each side in X and Z
                ctx.Blockers.Add(b);
            }

            var root = new GameObject("GroundCover").transform;
            root.SetParent(environment, false);
            root.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            var tufts = Child(root, "Tufts");
            var stones = Child(root, "Stones");
            var puddles = Child(root, "Puddles");

            Directory.CreateDirectory(MeshRoot);
            AssetDatabase.Refresh();

            // Puddles first so tufts and stones keep clear of them.
            BuildPuddles(ctx, puddles, 16);
            BuildGrass(ctx, tufts, 34);
            BuildPlants(ctx, tufts, 14);
            BuildStones(ctx, stones, 36);
            Debug.Log($"[BorderCheck] Ground cover: {ctx.Placed.Count} spots placed (puddles, grass patches, plants, stone clusters)");
        }

        // ---------------------------------------------------------------- placement

        private static bool Free(Ctx ctx, float x, float z, float margin)
        {
            if (x > BandMinX - margin && x < BandMaxX + margin) return false;
            if (x < AreaMin.x || x > AreaMax.x || z < AreaMin.y || z > AreaMax.y) return false;

            foreach (var b in ctx.Blockers)
            {
                if (x > b.min.x - margin && x < b.max.x + margin && z > b.min.z - margin && z < b.max.z + margin)
                    return false;
            }
            foreach (var d in ctx.Placed)
            {
                float dx = x - d.X, dz = z - d.Z, rr = margin + d.R;
                if (dx * dx + dz * dz < rr * rr) return false;
            }
            if (ctx.Paths != null)
            {
                var p = new Vector2(x, z);
                float limit = PathClearance + margin;
                foreach (var path in ctx.Paths)
                    for (int i = 0; i + 1 < path.Length; i++)
                        if (DistToSegment(p, new Vector2(path[i].x, path[i].z), new Vector2(path[i + 1].x, path[i + 1].z)) < limit)
                            return false;
            }
            return true;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Picks a free spot, denser close to the inspection area. Returns false after 60 failed tries.</summary>
        private static bool Pick(Ctx ctx, float margin, out Vector2 pos)
        {
            for (int i = 0; i < 60; i++)
            {
                // Half the tries along the road shoulders (where every view looks), half anywhere in the area.
                float x, z;
                if (ctx.Rng.NextDouble() < 0.5)
                {
                    bool east = ctx.Rng.NextDouble() < 0.5;
                    x = east ? F(ctx.Rng, BandMaxX, BandMaxX + 7f) : F(ctx.Rng, BandMinX - 7f, BandMinX);
                }
                else x = F(ctx.Rng, AreaMin.x, AreaMax.x);
                z = F(ctx.Rng, AreaMin.y, AreaMax.y);
                if (!Free(ctx, x, z, margin)) continue;
                pos = new Vector2(x, z);
                return true;
            }
            pos = default;
            return false;
        }

        // ---------------------------------------------------------------- grass and plants

        private static void BuildGrass(Ctx ctx, Transform parent, int patches)
        {
            // 16 patches x 12 clumps = about 190 tufts, each patch one merged mesh.
            for (int i = 0; i < patches; i++)
            {
                if (!Pick(ctx, 1.4f, out var p)) continue;
                int before = parent.childCount;
                PostDressing.GrassPatch(parent, new Vector3(p.x, GroundY, p.y), new Vector2(1.8f, 1.8f), 12, 7100 + i);
                if (parent.childCount > before) MarkStatic(parent.GetChild(parent.childCount - 1).gameObject);
                ctx.Placed.Add(new Disc { X = p.x, Z = p.y, R = 1.0f });
            }
        }

        private static void BuildPlants(Ctx ctx, Transform parent, int count)
        {
            string[] ids = { "fern_02", "shrub_02", "shrub_03", "weed_plant_02" };
            for (int i = 0; i < count; i++)
            {
                if (!Pick(ctx, 1.3f, out var p)) continue;
                string id = ids[ctx.Rng.Next(ids.Length)];
                float scale = id.StartsWith("shrub") ? F(ctx.Rng, 0.7f, 1.1f) : F(ctx.Rng, 0.8f, 1.2f);
                var go = PolyHavenProps.Place(id, parent, new Vector3(p.x, GroundY, p.y), F(ctx.Rng, 0f, 360f), 0f,
                    PolyHavenProps.Align.Bottom, castShadows: false, scale: scale, name: $"{id}_ground_{i}");
                if (go == null) continue;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) MarkStatic(t.gameObject);
                ctx.Placed.Add(new Disc { X = p.x, Z = p.y, R = 0.9f });
            }
        }

        // ---------------------------------------------------------------- stones

        private sealed class MeshData
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                n.Normalize();
                if (Vector3.Dot(n, outward) < 0f) { var s = b; b = c; c = s; n = -n; }
                int i = P.Count;
                P.Add(a); P.Add(b); P.Add(c);
                N.Add(n); N.Add(n); N.Add(n);
                Uv.Add(Planar(a)); Uv.Add(Planar(b)); Uv.Add(Planar(c));
                T.Add(i); T.Add(i + 1); T.Add(i + 2);
            }

            private static Vector2 Planar(Vector3 p) => new Vector2(p.x * 1.5f + p.y * 0.5f, p.z * 1.5f + p.y * 0.5f);

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(P);
                m.SetNormals(N);
                m.SetUVs(0, Uv);
                m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        private static void BuildStones(Ctx ctx, Transform parent, int clusters)
        {
            var cells = new SortedDictionary<(int, int), MeshData>();
            var inv = parent.worldToLocalMatrix;
            for (int c = 0; c < clusters; c++)
            {
                if (!Pick(ctx, 0.9f, out var centre)) continue;
                int n = 2 + ctx.Rng.Next(5); // 2..6 stones per cluster, about 90 in all
                for (int s = 0; s < n; s++)
                {
                    float x = centre.x + F(ctx.Rng, -0.8f, 0.8f), z = centre.y + F(ctx.Rng, -0.8f, 0.8f);
                    if (!Free(ctx, x, z, 0.1f)) continue;
                    var key = (Mathf.FloorToInt(x / 12f), Mathf.FloorToInt(z / 12f));
                    if (!cells.TryGetValue(key, out var md)) cells[key] = md = new MeshData();
                    AddStone(ctx.Rng, md, inv, new Vector3(x, GroundY, z));
                }
                ctx.Placed.Add(new Disc { X = centre.x, Z = centre.y, R = 0.8f });
            }

            var mat = StoneMaterial();
            foreach (var kv in cells)
            {
                string name = $"Stones_{kv.Key.Item1}_{kv.Key.Item2}";
                var mesh = SaveMesh(kv.Value.ToMesh(name), name);
                Spawn(name, parent, mesh, mat);
            }
        }

        /// <summary>One low-poly rock: a jittered, squashed 3-ring sphere, flat shaded, sunk 2 cm into the mud.</summary>
        private static void AddStone(System.Random rng, MeshData md, Matrix4x4 toParent, Vector3 basePos)
        {
            const int seg = 7;
            float size = F(rng, 0.07f, 0.26f);
            float sx = size * F(rng, 0.9f, 1.5f), sy = size * F(rng, 0.45f, 0.75f), sz = size * F(rng, 0.9f, 1.4f);
            var rot = Quaternion.Euler(F(rng, -10f, 10f), F(rng, 0f, 360f), F(rng, -10f, 10f));
            float[] polar = { 38f, 90f, 142f };

            var rings = new Vector3[3][];
            for (int r = 0; r < 3; r++)
            {
                rings[r] = new Vector3[seg];
                float pr = polar[r] * Mathf.Deg2Rad;
                for (int k = 0; k < seg; k++)
                {
                    float a = (k + F(rng, -0.25f, 0.25f)) / seg * Mathf.PI * 2f;
                    float j = F(rng, 0.78f, 1.12f);
                    rings[r][k] = rot * new Vector3(Mathf.Sin(pr) * Mathf.Cos(a) * sx * j, Mathf.Cos(pr) * sy * j, Mathf.Sin(pr) * Mathf.Sin(a) * sz * j);
                }
            }
            var top = rot * new Vector3(0f, sy * F(rng, 0.9f, 1.1f), 0f);
            var bottom = rot * new Vector3(0f, -sy * F(rng, 0.9f, 1.1f), 0f);

            float minY = Mathf.Min(bottom.y, rings[2][0].y);
            foreach (var ring in rings) foreach (var v in ring) minY = Mathf.Min(minY, v.y);
            var shift = basePos + new Vector3(0f, -minY - 0.02f, 0f);

            Vector3 W(Vector3 v) => toParent.MultiplyPoint3x4(v + shift);
            var cen = W(Vector3.zero);
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                md.Tri(W(top), W(rings[0][k]), W(rings[0][k2]), W(rings[0][k]) - cen);
                for (int r = 0; r < 2; r++)
                {
                    var a = W(rings[r][k]); var b = W(rings[r][k2]);
                    var c = W(rings[r + 1][k2]); var d = W(rings[r + 1][k]);
                    var o = (a + b + c + d) * 0.25f - cen;
                    md.Tri(a, b, c, o);
                    md.Tri(a, c, d, o);
                }
                md.Tri(W(bottom), W(rings[2][k]), W(rings[2][k2]), W(rings[2][k]) - cen);
            }
        }

        // ---------------------------------------------------------------- puddles

        private static void BuildPuddles(Ctx ctx, Transform parent, int count)
        {
            var md = new MeshData();
            var inv = parent.worldToLocalMatrix;
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                float r = F(ctx.Rng, 0.55f, 1.5f);
                if (!Pick(ctx, r + 0.3f, out var p)) continue;
                // Three overlapping lobes make an irregular outline; each sits 1 to 1.4 cm higher than the last so
                // the overlaps never z-fight.
                int lobes = 3;
                for (int l = 0; l < lobes; l++)
                {
                    float lr = r * (l == 0 ? 1f : F(ctx.Rng, 0.45f, 0.7f));
                    var off = l == 0 ? Vector2.zero : new Vector2(F(ctx.Rng, -0.6f, 0.6f), F(ctx.Rng, -0.6f, 0.6f)) * r;
                    AddBlob(ctx.Rng, md, inv, new Vector3(p.x + off.x, GroundY + 0.02f + l * 0.004f, p.y + off.y), lr, F(ctx.Rng, 0.55f, 0.85f));
                }
                ctx.Placed.Add(new Disc { X = p.x, Z = p.y, R = r });
                made++;
            }
            if (made == 0) return;
            var mesh = SaveMesh(md.ToMesh("Puddles"), "Puddles");
            Spawn("Puddles_Decals", parent, mesh, PuddleMaterial());
        }

        /// <summary>Flat irregular disc: a triangle fan whose radius wobbles with angle. Faces up.</summary>
        private static void AddBlob(System.Random rng, MeshData md, Matrix4x4 toParent, Vector3 centre, float radius, float stretch)
        {
            const int seg = 14;
            float yaw = F(rng, 0f, Mathf.PI);
            float ph1 = F(rng, 0f, 6.28f), ph2 = F(rng, 0f, 6.28f);
            var ring = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                float rad = radius * (1f + 0.22f * Mathf.Sin(2f * a + ph1) + 0.12f * Mathf.Sin(3f * a + ph2) + F(rng, -0.06f, 0.06f));
                float lx = Mathf.Cos(a) * rad, lz = Mathf.Sin(a) * rad * stretch;
                float cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);
                ring[k] = centre + new Vector3(lx * cy - lz * sy, 0f, lx * sy + lz * cy);
            }
            var c = toParent.MultiplyPoint3x4(centre);
            for (int k = 0; k < seg; k++)
                md.Tri(c, toParent.MultiplyPoint3x4(ring[k]), toParent.MultiplyPoint3x4(ring[(k + 1) % seg]), Vector3.up);
        }

        // ---------------------------------------------------------------- assets

        private static Material PuddleMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, MatPath);
            }
            // Dark, nearly mirror-smooth water over the mud: it reflects the sky and lamps and nothing else.
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", new Color(0.045f, 0.05f, 0.052f, 1f));
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material StoneMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(KerbMatPath);
            if (m != null) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>(StoneFallbackPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, StoneFallbackPath);
            }
            m.SetColor("_BaseColor", new Color(0.36f, 0.36f, 0.35f, 1f));
            m.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshRoot}/GC_{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static void Spawn(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            MarkStatic(go);
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static void MarkStatic(GameObject go) => GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

        private static float F(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
