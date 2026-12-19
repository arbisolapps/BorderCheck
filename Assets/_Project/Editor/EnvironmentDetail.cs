using System.Collections.Generic;
using System.IO;
using BorderCheck.Core;
using BorderCheck.Vehicle;
using BorderCheck.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Environment dirt pass: what stops the compound reading as "models placed on a plane".
    /// Bakes alpha-blended decals into a few combined meshes (one draw call per kind and 12 m cell, so mobile lights stay
    /// stable and 2 GB phones pay almost nothing): contact grime up the foot of walls and posts, grime halos on the
    /// ground around them, rain streaks under roof lines, chipped edges on kerbs, mud and dust bands over the seams
    /// between road, gravel and mud, and loose litter (behind <see cref="TierOptional"/> Medium).
    /// Walls are found with temporary colliders and short rays so decals follow the real surface of the kit buildings
    /// instead of their bounding boxes. Run from <c>BorderPostSceneBuilder.Build</c> after the compound is built.
    /// </summary>
    public static class EnvironmentDetail
    {
        private const string Root = "Assets/_Project";
        private const string TexDir = Root + "/Art/Textures/Generated/Env";
        private const string MatDir = Root + "/Art/Materials/Env";
        private const string MeshDir = Root + "/Art/Meshes/Env";
        private const float CellSize = 12f;
        private const float SeamBandOpacity = 0.68f;

        private static readonly string[] BuildingNames = { "CustomsOffice", "DetentionBlock", "StaffTrailer", "SearchHangar" };

        // ---------------------------------------------------------------- public API

        /// <summary>Tileable mid-grey mottling used as the second (macro) detail layer by the world materials.</summary>
        public static Texture2D MacroDetail() => LoadTexture("T_EnvTile_DetailMacro.png", repeat: true);

        /// <summary>
        /// Adds the macro detail layer to a Lit material. <paramref name="tiling"/> is in detail repeats per UV unit, so it
        /// is per face on primitive boxes and per metre on the ground meshes; pick a value that differs from the base tiling.
        /// </summary>
        public static void AddMacroDetail(Material m, Vector2 tiling, float strength, float normalStrength = 0f)
            => AddDetail(m, MacroDetail(), tiling, strength, normalStrength);

        /// <summary>Tileable paint weathering (grime, drips, sun bleach, rust bloom), linear, for a x2 detail layer.</summary>
        public static Texture2D PaintWear() => LoadTexture("T_EnvTile_PaintWear.png", repeat: true);

        /// <summary>
        /// Weathers a flat-coloured or sign material with the paint-wear detail layer so barrier arms, poles, drums and
        /// signs stop reading as fresh paint. <paramref name="tiling"/> is per UV unit (per face on boxes and quads).
        /// </summary>
        public static void AddPaintWear(Material m, Vector2 tiling)
        {
            if (m != null && m.name == LinePaintMaterial && WearLinePaint(m)) return;
            AddDetail(m, PaintWear(), tiling, 1f, 0f);
        }

        private const string LinePaintMaterial = "M_Road_LinePaint";

        /// <summary>
        /// Stop-line paint: grey, dirty and chipped. The wear mask (T_LinePaintWorn.png, made by
        /// Tools/TextureGen/generate_line_paint.py) is mapped once over the line's top face and alpha-clipped, so the edges
        /// are ragged and chunks are missing. Returns false (plain paint-wear layer instead) when the mask is not imported yet.
        /// </summary>
        private static bool WearLinePaint(Material m)
        {
            string path = $"{Root}/Art/Textures/Generated/T_LinePaintWorn.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                Debug.LogWarning("[BorderCheck] EnvironmentDetail: " + path + " missing; run Tools/TextureGen/generate_line_paint.py. Stop line left unchipped.");
                return false;
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && !ti.alphaIsTransparency)
            {
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.86f, 1f));   // the mask is already grey; this greys it a touch more
            m.SetFloat("_Smoothness", 0.16f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            SetKeyword(m, "_ALPHATEST_ON", true);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return true;
        }

        private static void AddDetail(Material m, Texture2D tex, Vector2 tiling, float strength, float normalStrength)
        {
            if (m == null || tex == null) return;
            m.SetTexture("_DetailAlbedoMap", tex);
            m.SetTextureScale("_DetailAlbedoMap", tiling);
            m.SetFloat("_DetailAlbedoMapScale", strength);
            m.SetFloat("_DetailNormalMapScale", normalStrength);
            SetKeyword(m, "_DETAIL_MULX2", true);
            SetKeyword(m, "_DETAIL_SCALED", false);
            EditorUtility.SetDirty(m);
        }

        /// <summary>Builds every decal set under a new "EnvDetail" group inside <paramref name="env"/>.</summary>
        /// <param name="groundTouching">Materials of boxes, posts and walls that stand on the ground (grime targets).</param>
        public static void Apply(Transform env, Material[] groundTouching)
        {
            var tex = new Textures();
            if (!tex.Load())
            {
                Debug.LogWarning("[BorderCheck] EnvironmentDetail: textures missing in " + TexDir + "; run Tools/TextureGen/generate_env_detail_textures.py. Skipped.");
                return;
            }

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(MeshDir);
            var touched = new HashSet<string>();
            var rng = new System.Random(1991);

            var group = new GameObject("EnvDetail").transform;
            group.SetParent(env, false);
            // Queue offsets fix the layering (bottom to top: seam mud, grime, kerb wear, litter, wall streaks), so
            // overlapping decals never swap order as the camera moves.
            var grime = new DecalSet("Grime", Decal("M_Env_Grime", tex.Grime, Color.white, -24), group, touched);
            var streaks = new DecalSet("Streaks", Decal("M_Env_RainStreaks", tex.Streaks, Color.white, -21), group, touched);
            var wear = new DecalSet("EdgeWear", Decal("M_Env_EdgeWear", tex.EdgeWear, Color.white, -23), group, touched);
            // Seam bands run the length of the road; 24 m cells keep their chunk count down (they are ground-level mud,
            // so a lamp dropped by the per-object light limit is barely visible on them).
            // The seam band reads as a heavy brown stripe down the lane at full strength: tint alpha 0.68 plus the bites in the texture take about 40% off the average opacity.
            var blend = new DecalSet("Blend", Decal("M_Env_EdgeBlend", tex.EdgeBlend, new Color(1f, 1f, 1f, SeamBandOpacity), -25), group, touched, 24f);
            var litterGroup = new GameObject("EnvDetail_Litter").transform;
            litterGroup.SetParent(group, false);
            litterGroup.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            var litter = new DecalSet("Litter", Decal("M_Env_Litter", tex.Litter, Color.white, -22), litterGroup, touched);

            // Measured before any decal exists, so only real ground pieces count.
            var surface = new Ground(env);
            var targets = CollectTargets(env, groundTouching);
            var colliders = AddTempColliders(targets);
            Physics.SyncTransforms();

            int grimeSides = 0;
            foreach (var t in targets)
                grimeSides += WallDecals(t, grime, streaks, litter, surface, rng);

            foreach (var kerb in FindKerbs(env)) KerbWear(kerb, wear);
            SeamBands(blend, surface, rng);
            FenceLitter(litter, surface, rng);

            foreach (var c in colliders) if (c != null) Object.DestroyImmediate(c);

            int n = grime.Build() + streaks.Build() + wear.Build() + blend.Build() + litter.Build();
            DeleteStale(touched);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BorderCheck] EnvironmentDetail: {targets.Count} targets, {grimeSides} wall sides, {n} decal chunks.");
        }

        // ---------------------------------------------------------------- targets

        private sealed class Target
        {
            public string Name;
            public Bounds Bounds;
            public Transform[] Roots;
            public float BaseY;
            public bool Building;      // kit building: raised roofs, many wall details
            public bool Curved;        // quonset hut: no vertical grime, only a ground halo
            public bool Sunken;
            public bool Streaks;       // tall plaster / kit walls get rain streaks below the roof line
        }

        private static List<Target> CollectTargets(Transform env, Material[] mats)
        {
            var list = new List<Target>();
            var matSet = new HashSet<Material>(mats);
            float pitFloor = FindPitFloorTop(env);

            foreach (var r in env.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r.sharedMaterial == null || !matSet.Contains(r.sharedMaterial)) continue;
                if (r.GetComponentInParent<BarrierArm>() != null || r.GetComponentInParent<FlagWindWave>() != null) continue;
                if (r.GetComponentInParent<VehiclePathMover>() != null) continue;
                var b = r.bounds;
                bool sunken = b.min.y < -0.3f;
                if (b.size.y < 0.45f || (!sunken && b.min.y > 0.35f)) continue;
                if (b.size.x > 12f || b.size.z > 12f) continue;                      // long fences are handled as segments by their own boxes
                var t = new Target
                {
                    Name = r.name,
                    Bounds = b,
                    Roots = new[] { r.transform },
                    BaseY = sunken ? pitFloor : Mathf.Max(0f, b.min.y),
                    Sunken = sunken,
                    Streaks = b.size.y > 1.8f && (r.name.StartsWith("Wall_") || r.name.StartsWith("Front_")),
                };
                list.Add(t);
            }

            foreach (var n in BuildingNames)
            {
                var go = FindDeep(env, n);
                if (go == null) continue;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                list.Add(new Target
                {
                    Name = n,
                    Bounds = b,
                    Roots = new[] { go.transform },
                    BaseY = Mathf.Max(0f, b.min.y),
                    Building = true,
                    Curved = n == "SearchHangar",
                    Streaks = n != "SearchHangar" && n != "StaffTrailer",
                });
            }
            return list;
        }

        private static float FindPitFloorTop(Transform env)
        {
            foreach (var r in env.GetComponentsInChildren<MeshRenderer>(false))
                if (r.name == "Floor" && r.bounds.max.y < 0f) return r.bounds.max.y;
            return -1.5f;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private static List<Collider> AddTempColliders(List<Target> targets)
        {
            var added = new List<Collider>();
            var done = new HashSet<Renderer>();
            foreach (var t in targets)
            foreach (var root in t.Roots)
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!done.Add(mr) || mr.GetComponent<Collider>() != null) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var c = mr.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                added.Add(c);
            }
            return added;
        }

        // ---------------------------------------------------------------- wall decals

        /// <summary>Casts rays at the four sides of a target; returns how many sides produced decals.</summary>
        private static int WallDecals(Target t, DecalSet grime, DecalSet streaks, DecalSet litter, Ground surface, System.Random rng)
        {
            int sides = 0;
            var b = t.Bounds;
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (var o in dirs)
            {
                bool alongX = Mathf.Abs(o.x) > 0.5f;
                float len = alongX ? b.size.z : b.size.x;
                if (len < 0.08f) continue;
                if (t.Sunken)
                {
                    // Only the faces that look into the pit (towards the middle of the sunken boxes) are visible.
                    var toCentre = new Vector3(PitCentre.x - b.center.x, 0f, PitCentre.z - b.center.z);
                    if (Vector3.Dot(toCentre, o) < 0.01f) continue;
                }

                int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.9f));
                float step = len / n;
                float start = (alongX ? b.min.z : b.min.x) + step * 0.5f;
                float rayY = t.BaseY + 0.3f;
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    float s = start + i * step;
                    var origin = alongX
                        ? new Vector3(b.center.x + o.x * (b.extents.x + 1.2f), rayY, s)
                        : new Vector3(s, rayY, b.center.z + o.z * (b.extents.z + 1.2f));
                    if (!RayAtTarget(origin, -o, t, out var hit)) continue;
                    if (Mathf.Abs(hit.normal.y) > 0.35f) continue;
                    var nrm = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    any = true;

                    float wallH = t.Bounds.size.y;
                    if (!t.Curved)
                    {
                        float h = Mathf.Clamp(0.22f + 0.2f * wallH, 0.3f, 0.78f) * (0.85f + 0.3f * (float)rng.NextDouble());
                        float w = step * 1.12f;
                        var c = hit.point + nrm * 0.014f;
                        grime.Wall(new Vector3(c.x, t.BaseY + h * 0.5f, c.z), nrm, w, h, rng.NextDouble() < 0.5);
                    }
                    // Ground halo: dense at the wall, fading outwards.
                    float d = 0.5f + 0.35f * (float)rng.NextDouble();
                    var ground = hit.point + nrm * (d * 0.5f - 0.02f);
                    float haloW = step * 1.25f + 0.25f, reach = Mathf.Max(haloW, d) * 0.5f;
                    // On the pit floor the base is the floor; elsewhere sit above whatever slab the object stands on.
                    float haloY = t.Sunken ? t.BaseY + 0.016f : Mathf.Max(t.BaseY + 0.016f, surface.Top(ground, reach, reach) + Ground.Lift);
                    grime.Ground(new Vector3(ground.x, haloY, ground.z), nrm, haloW, d, rng.NextDouble() < 0.5);

                    if (t.Streaks && i % 2 == (int)(rng.NextDouble() * 2) && !t.Curved)
                    {
                        float top = t.Bounds.max.y - (t.Building ? 0.9f : 0.06f);
                        float h = Mathf.Min(1.5f, (top - t.BaseY) * 0.55f);
                        if (h > 0.5f)
                        {
                            float w = Mathf.Min(step * 1.05f, 0.9f);
                            var c = hit.point + nrm * 0.016f;
                            streaks.Wall(new Vector3(c.x, top - h * 0.5f, c.z), nrm, w, h, rng.NextDouble() < 0.5);
                        }
                    }
                    if (!t.Sunken && rng.NextDouble() < (t.Building ? 0.35 : 0.12))
                    {
                        var p = hit.point + nrm * (0.35f + 0.5f * (float)rng.NextDouble());
                        float px = p.x + (float)(rng.NextDouble() - 0.5) * step;
                        float py = Mathf.Max(0.022f, surface.Top(new Vector3(px, 0f, p.z), 0.85f, 0.85f) + Ground.Lift);
                        litter.Ground(new Vector3(px, py, p.z), Vector3.forward, 1.1f, 1.1f, rng.NextDouble() < 0.5, spin: true, rng: rng);
                    }
                }
                if (any) sides++;
            }
            return sides;
        }

        // Centre of the under-car pit, only used to pick which sunken wall faces are visible.
        private static readonly Vector3 PitCentre = new Vector3(7f, 0f, 8.2f);

        private static bool RayAtTarget(Vector3 origin, Vector3 dir, Target t, out RaycastHit best)
        {
            best = default;
            var hits = Physics.RaycastAll(origin, dir, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                bool mine = false;
                foreach (var r in t.Roots)
                    if (h.collider.transform == r || h.collider.transform.IsChildOf(r)) { mine = true; break; }
                if (!mine || h.distance >= nearest) continue;
                nearest = h.distance;
                best = h;
                found = true;
            }
            return found;
        }

        // ---------------------------------------------------------------- kerbs, seams, litter

        private static List<Transform> FindKerbs(Transform env)
        {
            var list = new List<Transform>();
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(false))
            {
                string n = mf.name;
                if (n == "Island_Kerb" || n.StartsWith("Plinth_")) list.Add(mf.transform);
            }
            return list;
        }

        /// <summary>Chipped light edge along the top rim of a kerb or plinth (a cube with unit-cube local axes).</summary>
        private static void KerbWear(Transform t, DecalSet wear)
        {
            var s = t.lossyScale;
            float top = t.position.y + s.y * 0.5f + 0.004f;
            for (int k = 0; k < 4; k++)
            {
                var axis = k switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
                bool alongX = k < 2;
                float half = alongX ? s.x * 0.5f : s.z * 0.5f;
                float len = alongX ? s.z : s.x;
                var o = t.rotation * axis;
                var c = t.position + o * (half - 0.06f);
                wear.Ground(new Vector3(c.x, top, c.z), o, len, 0.12f, k % 2 == 1, uTiles: Mathf.Max(1f, len / 1.6f));
            }
        }

        /// <summary>Mud and dust bands over the hard seams between asphalt, gravel and mud.</summary>
        private static void SeamBands(DecalSet blend, Ground ground, System.Random rng)
        {
            float[] xs = { -7.5f, 4.0f, 9.0f, -12.5f };
            const float Width = 1.7f, Piece = 2f, UPerMetre = 1f / 5.5f;
            int laid = 0, lifted = 0;
            foreach (float x in xs)
            {
            // Width and sideways drift wander piece to piece (small steps, so the soft edge never shows a join), which
            // breaks the straight ruled edge a constant-width strip has.
            float wander = 0f, widthK = 1f;
            for (float z = -100f; z < 100f; z += 10f)
            {
                float u0 = (float)rng.NextDouble();
                float cx = x + (float)(rng.NextDouble() - 0.5) * 0.2f;
                // Laid in 2 m pieces, each just above whatever is under it: a band drawn level with a slab top
                // (the apron beside the stop) depth-fights with it and flickers on phones.
                for (float p = 0f; p < 10f; p += Piece)
                {
                    wander = Mathf.Clamp(wander + ((float)rng.NextDouble() - 0.5f) * 0.3f, -0.3f, 0.3f);
                    widthK = Mathf.Clamp(widthK + ((float)rng.NextDouble() - 0.5f) * 0.3f, 0.7f, 1.05f);
                    float pieceWidth = Width * widthK;
                    var c = new Vector3(cx + wander, 0f, z + p + Piece * 0.5f);
                    // Raised slabs (tops above Ground.SlabTop) are ignored: where a band runs under one, the slab
                    // covers that part of it, as it always has.
                    c.y = Mathf.Max(0.02f, ground.Top(c, pieceWidth * 0.5f, Piece * 0.5f) + Ground.Lift);
                    laid++;
                    if (c.y > 0.0205f) lifted++;   // above the default height by more than float noise
                    blend.Strip(c, Vector3.forward, Piece, pieceWidth, u0 + p * UPerMetre, Piece * UPerMetre);
                }
            }
            }
            Debug.Log($"[BorderCheck] Seam bands: {laid} pieces laid ({lifted} lifted above the ground under them)");
        }

        /// <summary>
        /// Tops of the flat ground pieces (road tiles, gravel shoulders, aprons), so ground decals sit just above what is
        /// really under them instead of at a fixed height that a later layout change can put level with a surface.
        /// </summary>
        private sealed class Ground
        {
            /// <summary>Gap between a ground decal and the surface under it.</summary>
            public const float Lift = 0.01f;
            /// <summary>Surfaces higher than this are raised slabs or bumps that cover a ground decal rather than carry it.</summary>
            public const float SlabTop = 0.035f;
            private readonly List<Bounds> _pieces = new List<Bounds>();

            public Ground(Transform env)
            {
                foreach (var r in env.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var b = r.bounds;
                    if (b.size.y < 0.12f && b.max.y < 0.12f && b.max.y > -0.1f && b.size.x > 0.5f && b.size.z > 0.5f)
                        _pieces.Add(b);
                }
            }

            /// <summary>
            /// Highest ground top under the footprint centred on <paramref name="c"/> (0 when none), ignoring pieces
            /// above <paramref name="maxTop"/> (by default raised slabs, speed bumps and the like, which cover a decal
            /// rather than carry it).
            /// </summary>
            public float Top(Vector3 c, float halfX, float halfZ, float maxTop = SlabTop)
            {
                float top = 0f;
                foreach (var b in _pieces)
                    if (b.max.y <= maxTop && b.min.x < c.x + halfX && b.max.x > c.x - halfX && b.min.z < c.z + halfZ && b.max.z > c.z - halfZ)
                        top = Mathf.Max(top, b.max.y);
                return top;
            }
        }

        /// <summary>Dry leaves and twigs drifted against the foot of the border fence and the inside of the road verge.</summary>
        private static void FenceLitter(DecalSet litter, Ground ground, System.Random rng)
        {
            // Spun patches reach about 0.75 x their size from the centre in any direction.
            Vector3 At(float x, float z, float size) => new Vector3(x, Mathf.Max(0.022f, ground.Top(new Vector3(x, 0f, z), size * 0.75f, size * 0.75f) + Ground.Lift), z);
            for (float x = 5f; x < 46f; x += 2.6f)
            {
                float z = 18.8f - 0.55f - (float)rng.NextDouble() * 0.5f;
                litter.Ground(At(x + (float)(rng.NextDouble() - 0.5), z, 1.5f), Vector3.forward, 1.5f, 1.5f, rng.NextDouble() < 0.5, spin: true, rng: rng);
            }
            for (float z = -40f; z < 40f; z += 3.4f)
            {
                litter.Ground(At(4.6f + (float)rng.NextDouble() * 0.8f, z, 1.3f), Vector3.forward, 1.3f, 1.3f, rng.NextDouble() < 0.5, spin: true, rng: rng);
                litter.Ground(At(-8.1f - (float)rng.NextDouble() * 0.8f, z + 1.2f, 1.3f), Vector3.forward, 1.3f, 1.3f, rng.NextDouble() < 0.5, spin: true, rng: rng);
            }
        }

        // ---------------------------------------------------------------- decal batching

        private sealed class Chunk
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        private sealed class DecalSet
        {
            private readonly string _kind;
            private readonly Material _mat;
            private readonly Transform _parent;
            private readonly HashSet<string> _touched;
            private readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
            private readonly float _cell;

            public DecalSet(string kind, Material mat, Transform parent, HashSet<string> touched, float cellSize = CellSize)
            {
                _kind = kind; _mat = mat; _parent = parent; _touched = touched; _cell = cellSize;
            }

            /// <summary>Vertical decal facing <paramref name="normal"/>; texture row 0 is the top. <paramref name="flip"/> mirrors it.</summary>
            public void Wall(Vector3 centre, Vector3 normal, float w, float h, bool flip)
            {
                var up = Vector3.up;
                var right = Vector3.Cross(normal, up);
                AddQuad(centre, right, up, normal, w, h, flip ? 1f : 0f, flip ? 0f : 1f);
            }

            /// <summary>
            /// Horizontal decal; the texture's v axis runs away from the object along <paramref name="outward"/>.
            /// <paramref name="uTiles"/> above 1 repeats the texture along the edge (the texture must use Repeat wrap).
            /// </summary>
            public void Ground(Vector3 centre, Vector3 outward, float w, float depth, bool flip, float uTiles = 1f, bool spin = false, System.Random rng = null)
            {
                var o = outward;
                if (spin && rng != null)
                    o = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Vector3.forward;
                var right = Vector3.Cross(Vector3.up, o);
                AddQuad(centre, right, o, Vector3.up, w, depth, flip ? uTiles : 0f, flip ? 0f : uTiles);
            }

            /// <summary>Long flat strip along <paramref name="along"/> whose texture repeats <paramref name="uTiles"/> times from <paramref name="u0"/>.</summary>
            public void Strip(Vector3 centre, Vector3 along, float length, float width, float u0, float uTiles)
            {
                var right = along;                                       // u runs along the strip
                var up = Vector3.Cross(right, Vector3.up).normalized;    // v runs across it
                AddQuad(centre, right, up, Vector3.up, length, width, u0, u0 + uTiles);
            }

            private void AddQuad(Vector3 c, Vector3 right, Vector3 up, Vector3 n, float w, float h, float u0, float u1)
            {
                var key = new Vector2Int(Mathf.FloorToInt(c.x / _cell), Mathf.FloorToInt(c.z / _cell));
                if (!_chunks.TryGetValue(key, out var ch)) _chunks[key] = ch = new Chunk();
                var r = right * (w * 0.5f);
                var u = up * (h * 0.5f);
                // Winding: (bl, tl, tr, br) is front facing along cross(up, right).
                var bl = c - r - u; var tl = c - r + u; var tr = c + r + u; var br = c + r - u;
                var geo = Vector3.Cross(up, right);
                int baseIdx = ch.V.Count;
                var nn = n;
                if (Vector3.Dot(geo, nn) < 0f)
                {   // mirrored basis: flip the winding so the face stays towards the normal
                    (bl, br) = (br, bl); (tl, tr) = (tr, tl);
                    (u0, u1) = (u1, u0);
                }
                ch.V.Add(bl); ch.V.Add(tl); ch.V.Add(tr); ch.V.Add(br);
                for (int i = 0; i < 4; i++) ch.N.Add(nn);
                ch.UV.Add(new Vector2(u0, 0f)); ch.UV.Add(new Vector2(u0, 1f)); ch.UV.Add(new Vector2(u1, 1f)); ch.UV.Add(new Vector2(u1, 0f));
                ch.T.Add(baseIdx); ch.T.Add(baseIdx + 1); ch.T.Add(baseIdx + 2);
                ch.T.Add(baseIdx); ch.T.Add(baseIdx + 2); ch.T.Add(baseIdx + 3);
            }

            public int Build()
            {
                int count = 0;
                foreach (var kv in _chunks)
                {
                    string name = $"Decals_{_kind}_{kv.Key.x}_{kv.Key.y}".Replace("-", "m");
                    string path = $"{MeshDir}/{name}.asset";
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    bool isNew = mesh == null;
                    if (isNew) mesh = new Mesh();
                    mesh.Clear();
                    mesh.name = name;
                    mesh.indexFormat = kv.Value.V.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                    mesh.SetVertices(kv.Value.V);
                    mesh.SetNormals(kv.Value.N);
                    mesh.SetUVs(0, kv.Value.UV);
                    mesh.SetTriangles(kv.Value.T, 0);
                    mesh.RecalculateBounds();
                    if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                    _touched.Add(path);

                    var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(_parent, false);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = _mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                    count++;
                }
                return count;
            }
        }

        private static void DeleteStale(HashSet<string> touched)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { MeshDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!touched.Contains(p)) AssetDatabase.DeleteAsset(p);
            }
        }

        // ---------------------------------------------------------------- textures and materials

        private sealed class Textures
        {
            public Texture2D Grime, Streaks, EdgeWear, EdgeBlend, Litter;

            public bool Load()
            {
                Grime = LoadTexture("T_Env_Grime.png", false);
                Streaks = LoadTexture("T_Env_RainStreaks.png", false);
                EdgeWear = LoadTexture("T_EnvTile_EdgeWear.png", true);
                EdgeBlend = LoadTexture("T_EnvTile_EdgeBlend.png", true);
                Litter = LoadTexture("T_Env_Litter.png", false);
                return Grime != null && Streaks != null && EdgeWear != null && EdgeBlend != null && Litter != null;
            }
        }

        private static Texture2D LoadTexture(string file, bool repeat)
        {
            string path = $"{TexDir}/{file}";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool changed = false;
                var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
                // Detail albedo maps (x2 layers) must be linear for URP; the decal sheets are ordinary sRGB colour.
                bool detailLayer = file.Contains("DetailMacro") || file.Contains("PaintWear");
                if (ti.sRGBTexture == detailLayer) { ti.sRGBTexture = !detailLayer; changed = true; }
                bool hasAlpha = !detailLayer;
                if (ti.alphaIsTransparency != hasAlpha) { ti.alphaIsTransparency = hasAlpha; changed = true; }
                if (changed)
                {
                    ti.SaveAndReimport();
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
            return tex;
        }

        /// <summary>Soft alpha-blended Lit decal material: no specular, no reflections, no depth write.</summary>
        /// <param name="queueOffset">Order among the decal sets (they overlap with no depth write), all under rain and light shafts.</param>
        private static Material Decal(string name, Texture2D tex, Color tint, int queueOffset)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Smoothness", 0.1f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            SetKeyword(m, "_SPECULARHIGHLIGHTS_OFF", true);
            SetKeyword(m, "_ENVIRONMENTREFLECTIONS_OFF", true);
            // Preserve specular on: the alpha-premultiplied state the phone builds were checked with.
            UrpSurface.Transparent(m, UrpSurface.Blend.Alpha, preserveSpecular: true, queueOffset);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }
    }
}
