using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Procedural set dressing for the border post: birch trees, high-voltage pylons, razor wire, anti-tank hedgehogs,
    /// Soviet street lamps and grass patches. Everything is built from custom meshes saved under Art/Meshes/Vibe and
    /// materials saved under Art/Materials/Vibe, so scenes reference real assets. Safe to re-run: meshes and materials
    /// are updated in place. All positions are world space; created objects are parented under the given transform
    /// (which is assumed to have unit scale).
    /// </summary>
    /// <remarks>The static caches are editor-session caches, cleared by <see cref="Prepare"/>, not Play-mode state.</remarks>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PostDressing
    {
        private const string Root = "Assets/_Project";
        private const string MatRoot = Root + "/Art/Materials/Vibe";
        private const string MeshRoot = Root + "/Art/Meshes/Vibe";
        private const string VibeTex = Root + "/Art/Textures/Generated/Vibe";
        private const string ConcretePath = Root + "/Art/Textures/Concrete049/Concrete049_1K-JPG_";

        private static readonly Color Amber = Hex("#FFAE52");

        private static bool _foldersReady;
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        private static readonly HashSet<string> ConfiguredTextures = new HashSet<string>();

        // ---------------------------------------------------------------- public API

        /// <summary>
        /// Optional: creates the output folders and clears the material cache so textures that were generated after
        /// the last run are picked up. Every public method calls the folder part on its own.
        /// </summary>
        public static void Prepare()
        {
            MatCache.Clear();
            ConfiguredTextures.Clear();
            _foldersReady = false;
            EnsureFolders();
        }

        /// <summary>
        /// A tall, slender, slightly leaning birch: thin tapered curved trunk, a few slender drooping branches and a
        /// narrow, irregular crown of small alpha-clipped leaf cards hanging off the branch tips. Roughly one tree in
        /// three is sparse and one in eight almost bare, so the sky and the trees behind show through.
        /// Deterministic per seed. Roughly 200 to 300 triangles (trunk and branches about 130 to 220, foliage under 80).
        /// </summary>
        public static GameObject Birch(Transform parent, Vector3 pos, float height, int seed)
        {
            EnsureFolders();
            var rng = new System.Random(seed);

            float lean = height * F(rng, 0.03f, 0.08f);
            float leanYaw = F(rng, 0f, 360f) * Mathf.Deg2Rad;
            var leanDir = new Vector3(Mathf.Cos(leanYaw), 0f, Mathf.Sin(leanYaw));
            var side = new Vector3(-leanDir.z, 0f, leanDir.x);
            float wobble = height * F(rng, 0.012f, 0.03f);
            float phase = F(rng, 0f, 6.28f);

            // Foliage density class: 12 percent almost bare, 22 percent sparse, the rest lightly leafed.
            float roll = (float)rng.NextDouble();
            float density = roll < 0.12f ? 0.05f : roll < 0.34f ? F(rng, 0.28f, 0.4f) : F(rng, 0.8f, 1f);

            Vector3 C(float t) =>
                leanDir * (lean * t * t) + side * (wobble * t * Mathf.Sin(t * 4.2f + phase)) + Vector3.up * (t * height);

            // Trunk (submesh 0) and branches (submesh 1).
            var trunk = new MeshBuilder(2);
            float[] ts = { 0f, 0.035f, 0.2f, 0.4f, 0.6f, 0.8f, 1f };
            var pts = new Vector3[ts.Length];
            var radii = new float[ts.Length];
            float r0 = 0.0065f * height + 0.012f;
            for (int i = 0; i < ts.Length; i++)
            {
                float t = ts[i];
                pts[i] = C(t);
                float flare = t < 0.1f ? 1f + (0.1f - t) * 2.5f : 1f;
                radii[i] = Mathf.Lerp(r0, 0.009f, Mathf.Pow(t, 0.85f)) * flare;
            }
            // About one bark tile every 2 m along the trunk, one tile around.
            trunk.Tube(0, pts, radii, 8, 0.5f, 1f);

            // Slender branches that rise a little and then droop; the foliage hangs from points along them.
            var anchors = new List<Vector3>();
            int branchCount = 5 + rng.Next(4);
            for (int b = 0; b < branchCount; b++)
            {
                float bt = F(rng, 0.4f, 0.95f);
                float yaw = F(rng, 0f, 360f) * Mathf.Deg2Rad;
                float rise = F(rng, 0.2f, 0.7f);
                float len = height * F(rng, 0.04f, 0.1f) * (1.2f - bt * 0.55f);
                var h = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var dir = h * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
                var start = C(bt) - h * 0.015f;
                var mid = start + dir * (len * 0.5f) + Vector3.up * (len * 0.1f);
                var tip = start + dir * len + Vector3.down * (len * F(rng, 0.1f, 0.3f));
                trunk.Tube(1, new[] { start, mid, tip }, new[] { 0.016f, 0.01f, 0.004f }, 4, 1f, 1f);
                anchors.Add(mid);
                anchors.Add(tip);
            }
            for (int k = 0; k < 4; k++) anchors.Add(C(F(rng, 0.62f, 1f)));

            // Foliage: small single cards (about a quarter crossed) hanging below the anchors, hanging streams of leaves.
            var leaves = new MeshBuilder(1);
            int cards = Mathf.RoundToInt((16f + height * 1.2f) * density);
            Vector3 crownCentre = C(0.78f);
            for (int c = 0; c < cards; c++)
            {
                var anchor = anchors[rng.Next(anchors.Count)];
                float w = height * F(rng, 0.085f, 0.14f);
                float hh = w * F(rng, 0.9f, 1.15f);
                var centre = anchor + new Vector3(F(rng, -0.2f, 0.2f), -hh * F(rng, 0.25f, 0.5f), F(rng, -0.2f, 0.2f));
                var rot = Quaternion.Euler(F(rng, -18f, 18f), F(rng, 0f, 360f), F(rng, -12f, 12f));
                var n = (centre - crownCentre + Vector3.up * 0.6f).normalized;
                leaves.Card(0, centre, rot, w, hh, n);
                if (rng.NextDouble() < 0.25)
                {
                    leaves.Card(0, centre, rot * Quaternion.Euler(0f, 90f + F(rng, -15f, 15f), 0f), w * 0.85f, hh * 0.85f, n);
                }
            }
            var tint = new Color(F(rng, 0.85f, 1.05f), F(rng, 0.88f, 1.05f), F(rng, 0.7f, 0.95f), 1f);

            string key = $"Birch2_s{seed}_h{Mathf.RoundToInt(height * 10f)}";
            var trunkMesh = SaveMesh(trunk.ToMesh(key + "_Trunk", false), key + "_Trunk");
            var leafMesh = SaveMesh(leaves.ToMesh(key + "_Foliage", false), key + "_Foliage");

            var root = new GameObject($"Birch_{seed}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var trunkGo = MeshObject("Trunk", root.transform, trunkMesh, new[] { BarkMat(), BranchMat() }, true, true);
            var leafGo = MeshObject("Foliage", root.transform, leafMesh, new[] { LeavesMat() }, false, true);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            leafGo.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            MarkStatic(trunkGo);
            MarkStatic(leafGo);
            return root;
        }

        /// <summary>
        /// Full-bodied Eastern-European Spruce/Pine tree: dark tapering trunk with 6–8 stacked radiating tiers of drooping
        /// conifer boughs (T_PineBough.png) in one of three silhouettes (conical, columnar, wind-thinned) with ragged tiers and a leader. ~190-270 triangles.
        /// </summary>
        public static GameObject Spruce(Transform parent, Vector3 pos, float height, int seed)
        {
            EnsureFolders();
            var rng = new System.Random(seed);

            var trunk = new MeshBuilder(1);
            float lean = height * F(rng, 0.005f, 0.025f);
            float leanYaw = F(rng, 0f, 360f) * Mathf.Deg2Rad;
            var leanDir = new Vector3(Mathf.Cos(leanYaw), 0f, Mathf.Sin(leanYaw));
            float r0 = height * 0.022f + 0.06f;
            var pts = new[]
            {
                Vector3.zero,
                leanDir * (lean * 0.25f) + Vector3.up * (height * 0.35f),
                leanDir * (lean * 0.65f) + Vector3.up * (height * 0.72f),
                leanDir * lean + Vector3.up * (height * 0.96f),
                leanDir * (lean * 1.04f) + Vector3.up * (height * 0.99f), // top leader: thin upright tip
            };
            trunk.Tube(0, pts, new[] { r0, r0 * 0.65f, r0 * 0.32f, 0.022f, 0.006f }, 6, 0.4f, 1f);

            // Silhouette profile, deterministic from the seed: half conical, a quarter narrow columnar, a quarter wind-thinned.
            double profileRoll = rng.NextDouble(); int profile = profileRoll < 0.5 ? 0 : profileRoll < 0.75 ? 1 : 2;
            float windYaw = F(rng, 0f, 360f);
            float baseFrac = profile == 2 ? F(rng, 0.27f, 0.34f) : F(rng, 0.12f, 0.18f);
            float maxRadius = height * F(rng, 0.22f, 0.28f) * (profile == 1 ? 0.75f : 1f);
            float radiusEnd = profile == 1 ? 0.26f : 0.18f;
            float radiusPow = profile == 1 ? 1.25f : 0.78f;
            float droopScale = profile == 1 ? 0.75f : 1f;

            var foliage = new MeshBuilder(1);
            int tiers = Mathf.Clamp(Mathf.RoundToInt(height * 1.05f), 9, 14);
            float step = 1f / (tiers - 1);

            for (int tier = 0; tier < tiers; tier++)
            {
                float tf = tier / (float)(tiers - 1); // 0 = lowest wide tier, 1 = top spire
                if (tier > 0 && tier < tiers - 1) tf += F(rng, -0.3f, 0.3f) * step; // uneven vertical spacing
                float y = height * Mathf.Lerp(baseFrac, 0.96f, tf);
                float tierJitter = F(rng, 0.8f, 1.2f); // ragged outline: radius varies tier to tier
                float tierDroop = F(rng, -6f, 6f);
                float radius = maxRadius * Mathf.Lerp(1.0f, radiusEnd, Mathf.Pow(tf, radiusPow)) * tierJitter;
                int boughs = tf > 0.8f ? 4 : (tf > 0.45f ? 5 : 6);
                float yawBase = tier * 43f + F(rng, 0f, 40f);
                float yFrac = y / height;
                var center = leanDir * (lean * yFrac) + Vector3.up * y;
                float skipChance = profile == 2 && tf < 0.5f ? 0.2f : 0.03f;

                for (int b = 0; b < boughs; b++)
                {
                    float yaw = yawBase + (360f / boughs) * b + F(rng, -16f, 16f);
                    // always roll the dice so the sequence stays stable, then drop the bough
                    if (rng.NextDouble() < skipChance && tf < 0.9f) continue;
                    float droop = (Mathf.Lerp(32f, 18f, tf) + tierDroop + F(rng, -9f, 10f)) * droopScale;
                    float bLen = radius * F(rng, 0.98f, 1.22f);
                    if (rng.NextDouble() < 0.14) bLen *= F(rng, 0.5f, 0.75f); // occasional short bough
                    if (profile == 2) bLen *= 1f + 0.35f * Mathf.Cos((yaw - windYaw) * Mathf.Deg2Rad);
                    float bWid = bLen * F(rng, 0.85f, 1.08f);
                    var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var bCentre = center + dir * (bLen * 0.42f) + Vector3.down * (bLen * 0.18f);
                    var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f + droop, 0f, F(rng, -12f, 12f));
                    var n = (dir * 0.65f + Vector3.up * 0.75f).normalized;
                    foliage.Card(0, bCentre, rot, bWid, bLen, n);
                    if (tf < 0.85f && b % 2 == 0 && rng.NextDouble() < 0.97)
                    {
                        var sideRot = Quaternion.Euler(0f, yaw + 90f, 0f) * Quaternion.Euler(F(rng, -10f, 10f), 0f, -droop);
                        foliage.Card(0, bCentre, sideRot, bLen * 0.9f, bWid * 0.62f, n);
                    }
                }
            }
            // Crown: a narrow upright spike (crossed card pair) that carries on into the thin trunk leader
            var topPos = leanDir * (lean * 0.985f) + Vector3.up * (height * 0.955f);
            foliage.Card(0, topPos, Quaternion.Euler(0f, F(rng, 0f, 180f), 0f), height * 0.05f, height * 0.06f, Vector3.up);
            foliage.Card(0, topPos, Quaternion.Euler(0f, F(rng, 0f, 180f) + 90f, 0f), height * 0.05f, height * 0.06f, Vector3.up);

            string key = $"Spruce_s{seed}_h{Mathf.RoundToInt(height * 10f)}";
            var trunkMesh = SaveMesh(trunk.ToMesh(key + "_Trunk", false), key + "_Trunk");
            var foliageMesh = SaveMesh(foliage.ToMesh(key + "_Foliage", false), key + "_Foliage");

            var root = new GameObject($"Spruce_{seed}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var trunkGo = MeshObject("Trunk", root.transform, trunkMesh, new[] { SpruceBarkMat() }, true, true);
            var leafGo = MeshObject("Foliage", root.transform, foliageMesh, new[] { PineBoughMat() }, false, true);
            var tint = new Color(F(rng, 0.78f, 1.04f), F(rng, 0.84f, 1.06f), F(rng, 0.78f, 1.02f), 1f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            leafGo.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            MarkStatic(trunkGo);
            MarkStatic(leafGo);
            return root;
        }

        /// <summary>Scatters lush spruce/pine trees in a rectangle with natural spacing and varied heights.</summary>
        public static void SpruceGrove(Transform parent, Vector3 centre, Vector2 size, int count, int seed,
            float minHeight = 8.5f, float maxHeight = 15.5f)
        {
            var rng = new System.Random(seed);
            var container = new GameObject($"SpruceGrove_{seed}");
            container.transform.SetParent(parent, false);
            container.transform.position = centre;

            var placed = new List<Vector2>();
            const float minSpacing = 2.8f;
            int attempts = count * 40;
            for (int i = 0; i < attempts && placed.Count < count; i++)
            {
                var p = new Vector2(centre.x + F(rng, -0.5f, 0.5f) * size.x, centre.z + F(rng, -0.5f, 0.5f) * size.y);
                bool tooClose = false;
                for (int k = 0; k < placed.Count; k++)
                {
                    if ((placed[k] - p).sqrMagnitude < minSpacing * minSpacing) { tooClose = true; break; }
                }
                if (tooClose) continue;
                placed.Add(p);
                float h = F(rng, minHeight, maxHeight);
                Spruce(container.transform, new Vector3(p.x, centre.y, p.y), h, seed * 1009 + placed.Count * 7919);
            }
        }

        /// <summary>Scatters birches in a rectangle (centre and size in X/Z) with about 1.5 m minimum spacing.</summary>
        public static void BirchGrove(Transform parent, Vector3 centre, Vector2 size, int count, int seed,
            float minHeight = 7f, float maxHeight = 13f)
        {
            var rng = new System.Random(seed);
            var container = new GameObject($"BirchGrove_{seed}");
            container.transform.SetParent(parent, false);
            container.transform.position = centre;

            var placed = new List<Vector2>();
            const float minSpacing = 1.5f;
            int attempts = count * 40;
            for (int i = 0; i < attempts && placed.Count < count; i++)
            {
                var p = new Vector2(centre.x + F(rng, -0.5f, 0.5f) * size.x, centre.z + F(rng, -0.5f, 0.5f) * size.y);
                bool tooClose = false;
                for (int k = 0; k < placed.Count; k++)
                {
                    if ((placed[k] - p).sqrMagnitude < minSpacing * minSpacing) { tooClose = true; break; }
                }
                if (tooClose) continue;
                placed.Add(p);
                float h = F(rng, minHeight, maxHeight);
                Birch(container.transform, new Vector3(p.x, centre.y, p.y), h, seed * 1009 + placed.Count * 7919);
            }
        }

        /// <summary>
        /// High-voltage lattice towers (one combined mesh each, roughly 700 to 800 triangles) spaced evenly from start
        /// to end, with five sagging conductors (four on the crossarms, one shield wire) between neighbours.
        /// </summary>
        public static void PylonLine(Transform parent, Vector3 start, Vector3 end, int towers, float height = 24f)
        {
            EnsureFolders();
            var container = new GameObject("PylonLine");
            container.transform.SetParent(parent, false);
            container.transform.position = start;

            var flat = new Vector3(end.x - start.x, 0f, end.z - start.z);
            var dir = flat.sqrMagnitude > 0.0001f ? flat.normalized : Vector3.forward;
            var towerMesh = SaveMesh(PylonMesh(height), $"Pylon_h{Mathf.RoundToInt(height * 10f)}");
            var mat = GalvanisedMat();

            int n = Mathf.Max(1, towers);
            var towerTf = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : i / (float)(n - 1);
                var go = MeshObject($"Pylon_{i}", container.transform, towerMesh, new[] { mat }, false, false);
                go.transform.position = Vector3.Lerp(start, end, t);
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                MarkStatic(go);
                towerTf[i] = go.transform;
            }
            if (n < 2) return;

            var attach = PylonAttach(height);
            var wires = new MeshBuilder(1);
            var rng = new System.Random(Mathf.RoundToInt(start.x * 10f) * 31 + Mathf.RoundToInt(start.z * 10f));
            const int segs = 10;
            for (int i = 0; i < n - 1; i++)
            {
                for (int w = 0; w < attach.Length; w++)
                {
                    var p0 = container.transform.InverseTransformPoint(towerTf[i].TransformPoint(attach[w]));
                    var p1 = container.transform.InverseTransformPoint(towerTf[i + 1].TransformPoint(attach[w]));
                    float span = (p1 - p0).magnitude;
                    float sag = span * 0.03f * F(rng, 0.9f, 1.1f);
                    var line = new Vector3[segs + 1];
                    var rr = new float[segs + 1];
                    for (int s = 0; s <= segs; s++)
                    {
                        float t = s / (float)segs;
                        var p = Vector3.Lerp(p0, p1, t);
                        p.y -= 4f * sag * t * (1f - t);
                        line[s] = p;
                        rr[s] = 0.055f;
                    }
                    wires.Tube(0, line, rr, 3, 1f, 1f);
                }
            }
            string wireKey = $"PylonWires_{PosKey(start)}_{PosKey(end)}_{n}";
            var wireMesh = SaveMesh(wires.ToMesh(wireKey, false), wireKey);
            var wireGo = MeshObject("Conductors", container.transform, wireMesh, new[] { WireMat() }, false, false);
            MarkStatic(wireGo);
        }

        /// <summary>
        /// Concertina wire: a thin helical ribbon from a to b resting on the ground, one mesh, about 16 triangles
        /// per loop (loops are 0.25 m apart).
        /// </summary>
        public static GameObject RazorWireCoil(Transform parent, Vector3 a, Vector3 b, float radius = 0.45f)
        {
            EnsureFolders();
            var axis = b - a;
            float len = axis.magnitude;
            if (len < 0.1f) return null;

            var rng = new System.Random(Mathf.RoundToInt(a.x * 10f) * 7919 + Mathf.RoundToInt(b.z * 10f) * 31 + 5);
            const float pitch = 0.25f;
            const int steps = 8;
            int loops = Mathf.Max(1, Mathf.RoundToInt(len / pitch));
            var loopJitter = new float[loops + 2];
            for (int i = 0; i < loopJitter.Length; i++) loopJitter[i] = F(rng, -0.12f, 0.12f);
            float swayPhase = F(rng, 0f, 6.28f);

            var mb = new MeshBuilder(1);
            const float halfWidth = 0.025f;
            int total = loops * steps;
            int first = -1;
            for (int i = 0; i <= total; i++)
            {
                float lp = i / (float)steps;
                int li = Mathf.Min((int)lp, loopJitter.Length - 2);
                float j = Mathf.Lerp(loopJitter[li], loopJitter[li + 1], lp - li);
                float r = radius * (1f + j);
                float vr = r * 0.9f;
                float ang = Mathf.PI * 2f * i / steps;
                float z = i / (float)total * len;
                float sway = 0.06f * Mathf.Sin(z * 0.7f + swayPhase);
                var radial = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                var p = new Vector3(Mathf.Cos(ang) * r + sway, vr + Mathf.Sin(ang) * vr, z);
                int i0 = mb.V(p - Vector3.forward * halfWidth, radial, new Vector2(0f, i * 0.2f));
                mb.V(p + Vector3.forward * halfWidth, radial, new Vector2(1f, i * 0.2f));
                if (first < 0) first = i0;
                if (i > 0)
                {
                    int a0 = i0 - 2;
                    mb.Quad(0, a0, a0 + 1, i0 + 1, i0);
                }
            }

            string key = $"RazorWire_{PosKey(a)}_{PosKey(b)}";
            var mesh = SaveMesh(mb.ToMesh(key, false), key);

            var up = Mathf.Abs(Vector3.Dot(axis.normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            var go = MeshObject("RazorWireCoil", parent, mesh, new[] { RazorMat() }, false, true);
            go.transform.position = a;
            go.transform.rotation = Quaternion.LookRotation(axis / len, up);
            MarkStatic(go);
            return go;
        }

        /// <summary>
        /// Czech hedgehog: three angle-iron beams crossing at the centre, resting on three points. One combined mesh,
        /// 72 triangles. size is the beam length; the lowest points touch pos.y.
        /// </summary>
        public static GameObject Hedgehog(Transform parent, Vector3 pos, float yaw, float size = 1.6f)
        {
            EnsureFolders();
            var mb = new MeshBuilder(1);
            float w = size * 0.1f;
            float t = Mathf.Max(0.012f, size * 0.012f);
            var q0 = Quaternion.FromToRotation(new Vector3(1f, 1f, 1f).normalized, Vector3.up);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int i = 0; i < 3; i++)
            {
                var along = q0 * axes[i];
                var upRef = q0 * axes[(i + 1) % 3];
                var rot = Quaternion.LookRotation(along, upRef);
                // Angle profile: one flat flange and one upstanding flange sharing a corner.
                mb.Box(0, rot * new Vector3(0f, 0f, 0f), rot, new Vector3(w, t, size), 1.5f);
                mb.Box(0, rot * new Vector3(-w * 0.5f + t * 0.5f, w * 0.5f, 0f), rot, new Vector3(t, w, size), 1.5f);
            }
            mb.Offset(new Vector3(0f, -mb.MinY, 0f));

            string key = $"Hedgehog_s{Mathf.RoundToInt(size * 100f)}";
            var mesh = SaveMesh(mb.ToMesh(key, false), key);
            var go = MeshObject("Hedgehog", parent, mesh, new[] { RustMat() }, true, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            MarkStatic(go);
            return go;
        }

        /// <summary>
        /// Soviet concrete street lamp with a curved steel arm reaching toward local +Z, a cobra-head housing with an
        /// emissive sodium lens, a spot light and a faint additive light shaft. Roughly 300 triangles.
        /// </summary>
        public static GameObject StreetLamp(Transform parent, Vector3 basePos, float yaw, float height = 7.5f)
        {
            EnsureFolders();
            var mb = new MeshBuilder(3); // 0 concrete, 1 dark metal, 2 lens

            float poleTop = height - 0.55f;
            mb.Tube(0, new[] { Vector3.zero, new Vector3(0f, poleTop, 0f) }, new[] { 0.15f, 0.085f }, 8, 0.8f, 1f);
            mb.Box(0, new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(0.42f, 0.5f, 0.42f), 1f);

            // Steel arm: cubic Bezier rising from the pole top and curving out toward +Z.
            var p0 = new Vector3(0f, poleTop - 0.4f, 0f);
            var p1 = new Vector3(0f, poleTop + 0.9f, 0f);
            var p2 = new Vector3(0f, poleTop + 0.75f, 0.9f);
            var p3 = new Vector3(0f, poleTop + 0.55f, 1.7f);
            const int armSegs = 8;
            var arm = new Vector3[armSegs + 1];
            var armR = new float[armSegs + 1];
            for (int i = 0; i <= armSegs; i++)
            {
                float t = i / (float)armSegs;
                float u = 1f - t;
                arm[i] = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                armR[i] = Mathf.Lerp(0.05f, 0.035f, t);
            }
            mb.Tube(1, arm, armR, 6, 1f, 1f);

            // Cobra head, lens underneath.
            var head = new Vector3(0f, p3.y + 0.02f, 1.78f);
            mb.Ellipsoid(1, head, 0.24f, 0.09f, 0.55f, 6, 10);
            mb.Box(2, head + new Vector3(0f, -0.088f, 0.03f), Quaternion.identity, new Vector3(0.34f, 0.02f, 0.7f), 1f);

            string key = $"StreetLamp_h{Mathf.RoundToInt(height * 10f)}";
            var mesh = SaveMesh(mb.ToMesh(key, true), key);

            var root = new GameObject("StreetLamp");
            root.transform.SetParent(parent, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var body = MeshObject("Pole", root.transform, mesh, new[] { LampConcreteMat(), LampMetalMat(), LampLensMat() }, true, true);
            MarkStatic(body);

            // Spot light: warm sodium, no shadows.
            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = head + new Vector3(0f, -0.2f, 0f);
            lightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Amber;
            // URP spot lights fall off with distance squared: about 70 is needed for a visible pool 7 m below.
            light.intensity = 70f;
            light.range = 16f;
            light.spotAngle = 110f;
            light.innerSpotAngle = 60f;
            light.shadows = LightShadows.None;

            // No fake light-shaft geometry: hard-edged cones read as solid triangles on screen.
            // The fogged lamp pool on the wet road sells the light instead.
            return root;
        }

        /// <summary>
        /// Scatters grass clumps (two crossed double-sided alpha-clip quads each) in a rectangle, merged into one
        /// mesh and one draw call. Four triangles per clump. Colour varies slightly per patch.
        /// </summary>
        public static void GrassPatch(Transform parent, Vector3 centre, Vector2 size, int clumps, int seed)
        {
            EnsureFolders();
            var rng = new System.Random(seed);
            var mb = new MeshBuilder(1);
            for (int i = 0; i < clumps; i++)
            {
                var p = new Vector3(F(rng, -0.5f, 0.5f) * size.x, 0f, F(rng, -0.5f, 0.5f) * size.y);
                float h = F(rng, 0.4f, 1f);
                float w = h * F(rng, 0.9f, 1.3f);
                float yaw = F(rng, 0f, 180f);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                var rot2 = Quaternion.Euler(0f, yaw + 90f + F(rng, -15f, 15f), 0f);
                float lean = h * F(rng, -0.08f, 0.08f);
                foreach (var r in new[] { rot, rot2 })
                {
                    var right = r * Vector3.right * (w * 0.5f);
                    var topOff = r * Vector3.right * lean;
                    var n = Vector3.up;
                    int a = mb.V(p - right, n, new Vector2(0f, 0f));
                    int b = mb.V(p + right, n, new Vector2(1f, 0f));
                    int c = mb.V(p + right + topOff + Vector3.up * h, n, new Vector2(1f, 1f));
                    int d = mb.V(p - right + topOff + Vector3.up * h, n, new Vector2(0f, 1f));
                    mb.Quad(0, a, b, c, d);
                }
            }
            var tint = new Color(F(rng, 0.8f, 1.05f), F(rng, 0.85f, 1f), F(rng, 0.6f, 0.85f), 1f);

            string key = $"Grass_{PosKey(centre)}_s{seed}_n{clumps}";
            var mesh = SaveMesh(mb.ToMesh(key, false), key);
            var go = MeshObject($"GrassPatch_{seed}", parent, mesh, new[] { GrassMat() }, false, true);
            go.transform.position = centre;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", tint);
            go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        // ---------------------------------------------------------------- pylon geometry

        private static Vector3[] PylonAttach(float H)
        {
            float hb = H * 0.80f;
            float y2 = hb + (H - hb) * 0.5f;
            float ins = H * 0.05f;
            float l1 = H * 0.27f;
            float l2 = H * 0.21f;
            return new[]
            {
                new Vector3(-l1, hb - ins, 0f), new Vector3(l1, hb - ins, 0f),
                new Vector3(-l2, y2 - ins, 0f), new Vector3(l2, y2 - ins, 0f),
                new Vector3(0f, H * 1.04f, 0f),
            };
        }

        /// <summary>Tapering four-legged lattice tower, base at the origin, crossarms along local X.</summary>
        private static Mesh PylonMesh(float H)
        {
            var mb = new MeshBuilder(1);
            float hb = H * 0.80f;
            float y2 = hb + (H - hb) * 0.5f;
            float wb = H * 0.105f, wt = H * 0.024f, wm = H * 0.02f, wtop = H * 0.012f;
            float th = Mathf.Max(0.07f, H * 0.0042f);

            Vector3[] Ring(float y, float w) => new[]
            {
                new Vector3(-w, y, -w), new Vector3(w, y, -w), new Vector3(w, y, w), new Vector3(-w, y, w),
            };

            void Section(Vector3[] lower, Vector3[] upper, int index, bool crossBrace)
            {
                for (int k = 0; k < 4; k++) mb.Beam(0, lower[k], upper[k], th * 1.6f);
                for (int k = 0; k < 4; k++) mb.Beam(0, upper[k], upper[(k + 1) % 4], th);
                for (int k = 0; k < 4; k++)
                {
                    int k2 = (k + 1) % 4;
                    if ((index + k) % 2 == 0) mb.Beam(0, lower[k], upper[k2], th * 0.8f);
                    else mb.Beam(0, lower[k2], upper[k], th * 0.8f);
                    if (crossBrace)
                    {
                        if ((index + k) % 2 == 0) mb.Beam(0, lower[k2], upper[k], th * 0.8f);
                        else mb.Beam(0, lower[k], upper[k2], th * 0.8f);
                    }
                }
            }

            const int panels = 5;
            var prev = Ring(0f, wb);
            for (int i = 1; i <= panels; i++)
            {
                float f = i / (float)panels;
                var cur = Ring(hb * f, Mathf.Lerp(wb, wt, f));
                Section(prev, cur, i, i <= 2);
                prev = cur;
            }

            // Upper mast, two panels.
            var m1 = Ring(y2, wm);
            var m2 = Ring(H, wtop);
            Section(prev, m1, 6, false);
            Section(m1, m2, 7, false);
            mb.Beam(0, new Vector3(0f, H * 0.98f, 0f), new Vector3(0f, H * 1.04f, 0f), th * 1.3f);

            Arm(mb, hb, H * 0.27f, wt, H, th);
            Arm(mb, y2, H * 0.21f, wm, H, th);
            return mb.ToMesh($"Pylon_h{Mathf.RoundToInt(H * 10f)}", false);
        }

        /// <summary>Triangular truss crossarm on both sides of the mast plus a hanging insulator at each tip.</summary>
        private static void Arm(MeshBuilder mb, float y, float length, float rootW, float H, float th)
        {
            float depth = H * 0.045f;
            float ins = H * 0.05f;
            for (int s = -1; s <= 1; s += 2)
            {
                var tip = new Vector3(s * length, y, 0f);
                var rootTop = new Vector3(s * rootW, y + depth, 0f);
                var rootBot = new Vector3(s * rootW, y, 0f);
                mb.Beam(0, rootBot, tip, th * 1.1f);
                mb.Beam(0, rootTop, tip, th * 1.1f);
                Vector3 B(float f) => Vector3.Lerp(rootBot, tip, f);
                Vector3 T(float f) => Vector3.Lerp(rootTop, tip, f);
                mb.Beam(0, B(1f / 3f), T(1f / 3f), th * 0.8f);
                mb.Beam(0, B(2f / 3f), T(2f / 3f), th * 0.8f);
                mb.Beam(0, rootBot, T(1f / 3f), th * 0.8f);
                mb.Beam(0, B(1f / 3f), T(2f / 3f), th * 0.8f);
                mb.Beam(0, B(2f / 3f), tip, th * 0.8f);
                mb.Beam(0, tip, tip + Vector3.down * ins, th * 2.4f);
            }
        }

        // ---------------------------------------------------------------- materials

        private static Material SpruceBarkMat() => Mat("M_Vibe_SpruceBark", m =>
            SetLit(m, null, Hex("#2C221B"), 0.08f, 0f, null));

        private static Material PineBoughMat() => Mat("M_Vibe_PineBough", m =>
            // Dark, slightly blue spruce green: brighter tints read as plastic Christmas trees under the overcast sky.
            SetCutout(m, VibeTexture("T_PineBough.png", true, false), 0.12f, new Color(0.74f, 0.7f, 0.76f)));

        private static Material BarkMat() => Mat("M_Vibe_BirchBark", m =>
            // Mid grey tint: at full white the trunks glow like sticks against the dark crowns at dusk.
            SetLit(m, VibeTexture("T_BirchBark.png", false, true), new Color(0.58f, 0.58f, 0.56f), 0.1f, 0f, null));

        private static Material BranchMat() => Mat("M_Vibe_BirchBranch", m =>
            SetLit(m, null, Hex("#1E1A17"), 0.1f, 0f, null));

        private static Material LeavesMat() => Mat("M_Vibe_BirchLeaves", m =>
            // Muted tint over the yellow-olive leaf texture: late-autumn crowns at dusk, not saturated game-green blobs.
            SetCutout(m, VibeTexture("T_BirchLeaves.png", true, false), 0.1f, new Color(0.62f, 0.6f, 0.45f)));

        private static Material GrassMat() => Mat("M_Vibe_GrassCard", m =>
            // Olive rather than straw yellow: late-season verge grass, still green at the base.
            SetCutout(m, VibeTexture("T_GrassCard.png", true, false), 0.05f, new Color(0.5f, 0.57f, 0.4f)));

        private static Material RustMat() => Mat("M_Vibe_RustMetal", m =>
            SetLit(m, VibeTexture("T_RustMetal.png", false, true), Color.white, 0.2f, 0.2f, null));

        private static Material GalvanisedMat() => Mat("M_Vibe_Galvanised", m =>
            SetLit(m, null, Hex("#4F565B"), 0.3f, 0.1f, null));

        private static Material WireMat() => Mat("M_Vibe_PylonWire", m =>
            SetLit(m, null, Hex("#151515"), 0.3f, 0f, null));

        private static Material RazorMat() => Mat("M_Vibe_RazorWire", m =>
        {
            SetLit(m, null, Hex("#3A3D40"), 0.45f, 0.3f, null);
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
        });

        private static Material LampConcreteMat() => Mat("M_Vibe_LampConcrete", m =>
        {
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(ConcretePath + "Color.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(ConcretePath + "NormalGL.jpg");
            SetLit(m, color, new Color(1f, 0.99f, 0.96f), 0.15f, 0f, normal);
            // Rain drips and rebar-rust bloom down the cast-concrete pole (the worn-floor photo alone reads as fresh).
            EnvironmentDetail.AddPaintWear(m, new Vector2(2f, 3f));
        });

        private static Material LampMetalMat() => Mat("M_Vibe_LampMetal", m =>
            SetLit(m, null, Hex("#25282A"), 0.4f, 0.2f, null));

        private static Material LampLensMat() => Mat("M_Vibe_LampLens", m =>
        {
            SetLit(m, null, new Color(0.35f, 0.2f, 0.08f), 0.5f, 0f, null);
            m.SetColor("_EmissionColor", new Color(Amber.r * 3f, Amber.g * 3f, Amber.b * 3f, 1f));
            m.EnableKeyword("_EMISSION");
            // URP keeps _EMISSION on only when RealtimeDirectEmission is set; without it material validation strips the glow.
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        });

        private static Material Mat(string name, System.Action<Material> setup, string shader = "Universal Render Pipeline/Lit")
        {
            EnsureFolders();
            if (MatCache.TryGetValue(name, out var cached) && cached != null) return cached;

            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            setup(m);
            EditorUtility.SetDirty(m);
            MatCache[name] = m;
            return m;
        }

        private static void SetLit(Material m, Texture2D baseMap, Color tint, float smoothness, float metallic, Texture2D normal)
        {
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetTexture("_BumpMap", normal);
            SetKeyword(m, "_NORMALMAP", normal != null);
        }

        private static void SetCutout(Material m, Texture2D baseMap, float smoothness, Color? tint = null)
        {
            SetLit(m, baseMap, tint ?? Color.white, smoothness, 0f, null);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            SetKeyword(m, "_ALPHATEST_ON", true);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }

        /// <summary>
        /// Loads a texture from the Vibe folder (null if it does not exist yet) and, once per session, fixes its
        /// import settings: repeat wrap for tiling textures, clamp plus alpha coverage for cutout cards.
        /// </summary>
        private static Texture2D VibeTexture(string file, bool cutout, bool repeat)
        {
            string path = $"{VibeTex}/{file}";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) return null;
            if (ConfiguredTextures.Add(path) && AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool changed = false;
                var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
                if (cutout)
                {
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (!ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; changed = true; }
                    if (!Mathf.Approximately(ti.alphaTestReferenceValue, 0.5f)) { ti.alphaTestReferenceValue = 0.5f; changed = true; }
                }
                if (changed)
                {
                    ti.SaveAndReimport();
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
            return tex;
        }

        // ---------------------------------------------------------------- scene and asset helpers

        private static void EnsureFolders()
        {
            if (_foldersReady) return;
            Directory.CreateDirectory(MatRoot);
            Directory.CreateDirectory(MeshRoot);
            Directory.CreateDirectory(VibeTex);
            AssetDatabase.Refresh();
            _foldersReady = true;
        }

        /// <summary>Saves a mesh as an asset, or copies it into the existing asset of the same name.</summary>
        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            EnsureFolders();
            string path = $"{MeshRoot}/{name}.asset";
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


        private static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material[] mats, bool castShadows, bool receiveShadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receiveShadows;
            return go;
        }

        private static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        private static float F(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

        private static string PosKey(Vector3 p) => $"{Mathf.RoundToInt(p.x * 10f)}_{Mathf.RoundToInt(p.z * 10f)}";

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        // ---------------------------------------------------------------- mesh builder

        /// <summary>Accumulates vertices, normals, UVs and per-submesh triangles; triangles are wound to face their normals.</summary>
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _p = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int>[] _t;

            public MeshBuilder(int submeshes)
            {
                _t = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) _t[i] = new List<int>();
            }

            public float MinY
            {
                get
                {
                    float m = float.MaxValue;
                    foreach (var p in _p) if (p.y < m) m = p.y;
                    return m;
                }
            }

            public void Offset(Vector3 d)
            {
                for (int i = 0; i < _p.Count; i++) _p[i] += d;
            }

            public int V(Vector3 p, Vector3 n, Vector2 uv)
            {
                _p.Add(p);
                _n.Add(n);
                _uv.Add(uv);
                return _p.Count - 1;
            }

            /// <summary>Adds a triangle, swapping two corners if needed so it faces the vertex normals (Unity: clockwise is front).</summary>
            public void Tri(int sub, int a, int b, int c)
            {
                var n = _n[a] + _n[b] + _n[c];
                var cross = Vector3.Cross(_p[b] - _p[a], _p[c] - _p[a]);
                if (Vector3.Dot(cross, n) < 0f) { int t = b; b = c; c = t; }
                _t[sub].Add(a);
                _t[sub].Add(b);
                _t[sub].Add(c);
            }

            public void Quad(int sub, int a, int b, int c, int d)
            {
                Tri(sub, a, b, c);
                Tri(sub, a, c, d);
            }

            /// <summary>Axis-aligned-in-its-own-frame box with hard edges; UVs are in metres times uvScale.</summary>
            public void Box(int sub, Vector3 centre, Quaternion rot, Vector3 size, float uvScale)
            {
                Vector3[] ax = { rot * Vector3.right, rot * Vector3.up, rot * Vector3.forward };
                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3, k = (i + 2) % 3;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var n = ax[i] * s;
                        var c = centre + n * (size[i] * 0.5f);
                        var u = ax[j] * (size[j] * 0.5f);
                        var v = ax[k] * (size[k] * 0.5f);
                        float du = size[j] * uvScale, dv = size[k] * uvScale;
                        int a = V(c - u - v, n, new Vector2(0f, 0f));
                        int b = V(c - u + v, n, new Vector2(0f, dv));
                        int cc = V(c + u + v, n, new Vector2(du, dv));
                        int d = V(c + u - v, n, new Vector2(du, 0f));
                        Quad(sub, a, b, cc, d);
                    }
                }
            }

            /// <summary>Tube along a polyline with per-point radii; open ended, smooth radial normals, V in metres times vPerMetre.</summary>
            public void Tube(int sub, IList<Vector3> pts, IList<float> radii, int sides, float vPerMetre, float uRepeat)
            {
                int count = pts.Count;
                int start = _p.Count;
                float dist = 0f;
                for (int i = 0; i < count; i++)
                {
                    var t = (pts[Mathf.Min(i + 1, count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                    if (i > 0) dist += (pts[i] - pts[i - 1]).magnitude;
                    var reference = Mathf.Abs(Vector3.Dot(t, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.right;
                    var u = Vector3.Cross(t, reference).normalized;
                    var v = Vector3.Cross(t, u);
                    for (int j = 0; j <= sides; j++)
                    {
                        float a = j / (float)sides * Mathf.PI * 2f;
                        var d = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                        V(pts[i] + d * radii[i], d, new Vector2(j / (float)sides * uRepeat, dist * vPerMetre));
                    }
                }
                int ring = sides + 1;
                for (int i = 0; i < count - 1; i++)
                {
                    for (int j = 0; j < sides; j++)
                    {
                        int a = start + i * ring + j;
                        int b = a + 1;
                        int c = a + ring;
                        int d = c + 1;
                        Quad(sub, a, b, d, c);
                    }
                }
            }

            /// <summary>Straight thin beam between two points with a regular polygon cross-section.</summary>
            public void Beam(int sub, Vector3 a, Vector3 b, float thickness, int sides = 3)
            {
                float r = thickness * 0.5f;
                Tube(sub, new[] { a, b }, new[] { r, r }, sides, 1f, 1f);
            }

            /// <summary>Ellipsoid with the long axis along Z; ring and segment counts set the resolution.</summary>
            public void Ellipsoid(int sub, Vector3 centre, float rx, float ry, float rz, int rings, int segs)
            {
                int start = _p.Count;
                for (int r = 0; r <= rings; r++)
                {
                    float phi = r / (float)rings * Mathf.PI;
                    for (int s = 0; s <= segs; s++)
                    {
                        float th = s / (float)segs * Mathf.PI * 2f;
                        var p = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th) * rx, Mathf.Cos(phi) * ry, Mathf.Sin(phi) * Mathf.Sin(th) * rz);
                        var n = new Vector3(p.x / (rx * rx), p.y / (ry * ry), p.z / (rz * rz)).normalized;
                        V(centre + p, n, new Vector2(s / (float)segs, 1f - r / (float)rings));
                    }
                }
                int ring = segs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int a = start + r * ring + s;
                        Quad(sub, a, a + 1, a + ring + 1, a + ring);
                    }
                }
            }

            /// <summary>Single vertical card centred on a point, rotated by rot, lit with a given (fake) normal.</summary>
            public void Card(int sub, Vector3 centre, Quaternion rot, float width, float height, Vector3 normal)
            {
                var r = rot * Vector3.right * (width * 0.5f);
                var u = rot * Vector3.up * (height * 0.5f);
                int a = V(centre - r - u, normal, new Vector2(0f, 0f));
                int b = V(centre + r - u, normal, new Vector2(1f, 0f));
                int c = V(centre + r + u, normal, new Vector2(1f, 1f));
                int d = V(centre - r + u, normal, new Vector2(0f, 1f));
                // Cards are double-sided (_Cull 0), so winding only needs to be consistent.
                _t[sub].Add(a); _t[sub].Add(c); _t[sub].Add(b);
                _t[sub].Add(a); _t[sub].Add(d); _t[sub].Add(c);
            }

            public Mesh ToMesh(string name, bool tangents)
            {
                var m = new Mesh { name = name };
                if (_p.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(_p);
                m.SetNormals(_n);
                m.SetUVs(0, _uv);
                m.subMeshCount = _t.Length;
                for (int i = 0; i < _t.Length; i++) m.SetTriangles(_t[i], i);
                m.RecalculateBounds();
                if (tangents) m.RecalculateTangents();
                return m;
            }
        }
    }
}
