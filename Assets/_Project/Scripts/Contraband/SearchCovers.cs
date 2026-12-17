using System.Collections.Generic;
using BorderCheck.Player;
using TMPro;
using UnityEngine;

namespace BorderCheck.Contraband
{
    /// <summary>
    /// The places to check inside one bay: three covers (a battery case or air box under a bonnet, a sack, a tarp or a
    /// box in a boot) laid out across the bay's clear floor. A package hides under one of them and shows only once
    /// that cover is checked (tapped: it lifts and tips aside). The cover over a package carries a smuggler's chalk
    /// mark that glows only under the UV torch. Built at runtime by the shift when the car gets its papers, on a
    /// child of the car (not the lid, which swings); the covers are held by the bay's stash, so they are hidden
    /// while the lid is shut.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class SearchCovers : MonoBehaviour
    {
        public sealed class Cover
        {
            public Transform Body;
            public GameObject Hides;
            public bool Checked;
            public GameObject Mark;
            internal Vector3 RestPos;
            internal Quaternion RestRot;
            internal float Lift;
        }

        /// <summary>Spacing between the three places, across the bay (metres).</summary>
        private const float Spread = 0.3f;
        /// <summary>A cover is this much bigger than what it hides, so nothing pokes out.</summary>
        private const float Margin = 1.18f;
        private static readonly Vector3 DefaultSize = new Vector3(0.24f, 0.16f, 0.3f);
        private static readonly Color ChalkGlow = new Color(0.72f, 1f, 0.36f);

        private static Material[] _bootCloth, _engineCases;

        private readonly List<Cover> _covers = new List<Cover>();
        public IReadOnlyList<Cover> Covers => _covers;

        /// <summary>The three places in the bay, in the car's space around <paramref name="spot"/>.</summary>
        public static Vector3[] Places(Transform spot)
        {
            var across = spot.right * Spread;
            return new[] { spot.position - across, spot.position, spot.position + across };
        }

        /// <summary>
        /// Lays three covers over <paramref name="places"/>; <paramref name="hidden"/> (may be null) is the package
        /// sitting at <paramref name="hiddenAt"/>. Every cover is the same size, so none gives the package away.
        /// </summary>
        public void Build(ContrabandStash stash, Transform spot, Vector3[] places, GameObject hidden, int hiddenAt)
        {
            var size = DefaultSize;
            if (hidden != null && TryBounds(hidden, out var b))
            {
                var local = spot.InverseTransformVector(b.size);
                size = Vector3.Max(size, new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) * Margin);
            }
            bool engine = stash.stashId == "Hood";
            var palette = engine ? EngineCases() : BootCloth();
            for (int i = 0; i < places.Length; i++)
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(body.GetComponent<Collider>());
                body.name = $"SearchCover_{stash.stashId}_{i}";
                body.transform.SetParent(transform, true);
                body.transform.SetPositionAndRotation(places[i] + spot.up * (size.y * 0.5f), spot.rotation * Quaternion.Euler(0f, (i - 1) * 9f, 0f));
                body.transform.localScale = size;
                body.GetComponent<MeshRenderer>().sharedMaterial = palette[(i + stash.stashId.Length) % palette.Length];
                var cover = new Cover
                {
                    Body = body.transform,
                    Hides = i == hiddenAt ? hidden : null,
                    RestPos = body.transform.localPosition,
                    RestRot = body.transform.localRotation
                };
                if (cover.Hides != null) cover.Mark = ChalkMark(body.transform, spot);
                _covers.Add(cover);
                stash.Hold(body);
            }
            InspectionTorch.ModeChanged += OnTorch;
            OnTorch(InspectionTorch.UvOn ? TorchMode.Uv : TorchMode.Off);
        }

        private void OnDestroy() => InspectionTorch.ModeChanged -= OnTorch;

        private void OnTorch(TorchMode mode)
        {
            foreach (var c in _covers)
                if (c.Mark != null) c.Mark.SetActive(mode == TorchMode.Uv && !c.Checked);
        }

        /// <summary>Whether <paramref name="package"/> is out in the open (not under a cover still to be checked).</summary>
        public bool Revealed(GameObject package)
        {
            foreach (var c in _covers)
                if (c.Hides == package) return c.Checked;
            return true;
        }

        /// <summary>Checks a cover: it lifts and tips aside. Returns what was under it (null if nothing).</summary>
        public GameObject Check(Cover cover)
        {
            if (cover.Checked) return cover.Hides;
            cover.Checked = true;
            if (cover.Mark != null) cover.Mark.SetActive(false);
            return cover.Hides;
        }

        private void Update()
        {
            foreach (var c in _covers)
            {
                if (!c.Checked || c.Lift >= 1f || c.Body == null) continue;
                // Lifted and tipped off to the side over a normal beat, easing out.
                c.Lift = Mathf.Min(1f, c.Lift + Time.deltaTime / Core.MotionTokens.Normal);
                float e = 1f - (1f - c.Lift) * (1f - c.Lift);
                // In the car's own space, so a car that moves off carries its covers with it.
                var aside = c.RestRot * new Vector3(0.22f, 0.12f, 0f) * e;
                c.Body.localPosition = c.RestPos + aside;
                c.Body.localRotation = c.RestRot * Quaternion.Euler(0f, 0f, -38f * e);
            }
        }

        /// <summary>A chalk cross on the cover's top, in ink that only shows under UV.</summary>
        private static GameObject ChalkMark(Transform cover, Transform spot)
        {
            var go = new GameObject("UvChalkMark");
            go.transform.SetParent(cover, false);
            go.transform.localPosition = new Vector3(0f, 0.51f, 0f);
            go.transform.rotation = Quaternion.LookRotation(-spot.up, spot.forward) * Quaternion.Euler(0f, 0f, 14f);
            var text = go.AddComponent<TextMeshPro>();
            if (UI.UiTheme.HudFontBold != null) text.font = UI.UiTheme.HudFontBold;
            text.text = "X";
            text.fontSize = 2.2f;
            text.color = ChalkGlow;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(0.4f, 0.4f);
            // The mark keeps its size in the world whatever the cover's scale.
            var s = cover.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, s.x), 1f / Mathf.Max(0.01f, s.y), 1f / Mathf.Max(0.01f, s.z));
            go.SetActive(false);
            return go;
        }

        private static bool TryBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        private static Material[] BootCloth() => _bootCloth ??= new[]
        {
            Matte("M_Cover_Canvas", new Color(0.33f, 0.34f, 0.24f)),
            Matte("M_Cover_Sack", new Color(0.42f, 0.33f, 0.22f)),
            Matte("M_Cover_Felt", new Color(0.27f, 0.27f, 0.28f))
        };

        private static Material[] EngineCases() => _engineCases ??= new[]
        {
            Matte("M_Cover_BatteryCase", new Color(0.09f, 0.09f, 0.1f)),
            Matte("M_Cover_AirBox", new Color(0.2f, 0.21f, 0.2f)),
            Matte("M_Cover_ToolTin", new Color(0.3f, 0.12f, 0.08f))
        };

        /// <summary>A plain Lit material with no keywords, a variant every build already has.</summary>
        private static Material Matte(string name, Color colour)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }
    }
}
