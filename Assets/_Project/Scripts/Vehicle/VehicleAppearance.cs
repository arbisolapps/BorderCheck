using System;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Gives each spawned vehicle its own paint colour and wear condition without creating material instances
    /// (everything goes through <see cref="MaterialPropertyBlock"/>s, so it is safe on 2 GB devices).
    /// Imported vehicles change only their body-paint and tyre slots; glass, trim and lights keep their own look.
    /// In the wet (<see cref="SetWetness"/>) the paint darkens a little, turns glossier and carries rain beads, and the
    /// windows carry beads too (both from the droplet normal map the prefab builder puts on those materials).
    /// </summary>
    public class VehicleAppearance : MonoBehaviour
    {
        /// <summary>One material slot (submesh) of a renderer.</summary>
        [Serializable]
        public struct PaintSlot
        {
            public Renderer renderer;
            public int materialIndex;
        }

        /// <summary>Everything that makes one vehicle look the way it does. Build one with <see cref="Roll"/> or by hand.</summary>
        [Serializable]
        public struct Look
        {
            public int PaintIndex;
            /// <summary>0 = oxidised beater, 1 = well-kept car.</summary>
            public float Condition;
            public float Metallic;
            public bool Muddy;
            /// <summary>0 = a light spray, 1 = caked.</summary>
            public float MudAmount;
            /// <summary>0 = dry, dusty mud, 1 = fresh wet mud.</summary>
            public float MudWetness;
            /// <summary>Index into the primer panels (hood, boot lid) painted primer grey, or -1 for none.</summary>
            public int PrimerPanel;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int DetailScaleId = Shader.PropertyToID("_DetailAlbedoMapScale");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

        /// <summary>
        /// Bead strength at full wetness, paint and glass. The paint's beads are kept shallow: at full strength they
        /// read as blisters in the close-ups, 30 cm from the panel.
        /// </summary>
        private const float PaintBeads = 0.4f, GlassBeads = 0.8f;

        /// <summary>How wet every car is: 0 dry, 1 in steady rain. Set by the weather.</summary>
        public static float Wetness { get; private set; }

        private static event Action WetnessChanged;

        private static readonly System.Collections.Generic.List<VehicleAppearance> Active = new System.Collections.Generic.List<VehicleAppearance>();
        private Bounds _localFootprint;
        private bool _hasFootprint;

        /// <summary>True when <paramref name="worldPoint"/> is on the ground under any active vehicle (no rain there).</summary>
        public static bool AnyCovers(Vector3 worldPoint)
        {
            foreach (var v in Active)
                if (v != null && v.Covers(worldPoint)) return true;
            return false;
        }

        private bool Covers(Vector3 worldPoint)
        {
            if (!_hasFootprint)
            {
                // The body's extent in the vehicle's own space, from its meshes (the headlight cones reach far ahead).
                _hasFootprint = true;
                bool any = false;
                foreach (var f in GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null || f.name.StartsWith("HeadlightCone")) continue;
                    var mb = f.sharedMesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        var local = transform.InverseTransformPoint(f.transform.TransformPoint(corner));
                        if (!any) { _localFootprint = new Bounds(local, Vector3.zero); any = true; }
                        else _localFootprint.Encapsulate(local);
                    }
                }
            }
            var q = transform.InverseTransformPoint(worldPoint);
            return q.x > _localFootprint.min.x && q.x < _localFootprint.max.x && q.z > _localFootprint.min.z && q.z < _localFootprint.max.z;
        }

        /// <summary>Wets or dries every car, including those already parked or queued.</summary>
        public static void SetWetness(float wetness)
        {
            wetness = Mathf.Clamp01(wetness);
            if (Mathf.Approximately(wetness, Wetness)) return;
            Wetness = wetness;
            WetnessChanged?.Invoke();
        }

        private static readonly Color PrimerGrey = new Color(0.44f, 0.45f, 0.43f);
        private static readonly Color MudDry = new Color(0.70f, 0.62f, 0.50f);
        private static readonly Color MudWet = new Color(0.42f, 0.35f, 0.27f);
        private static readonly Color TyreMud = new Color(0.40f, 0.33f, 0.26f);

        // Recent paint picks, so cars queued together never share a colour.
        private const int RecentMemory = 5;
        private static readonly int[] Recent = { -1, -1, -1, -1, -1 };
        private static int _recentNext;

        [Tooltip("Body-paint material slots of imported vehicles. Only these slots are painted.")]
        [SerializeField] private PaintSlot[] paintSlots;

        [Tooltip("Tyre material slots, tinted with mud on muddy vehicles.")]
        [SerializeField] private PaintSlot[] tyreSlots;

        [Tooltip("Lids that may wear a mismatched primer-grey panel on a beater (hood and boot hinges).")]
        [SerializeField] private Transform[] primerPanels;

        [Tooltip("Whole-renderer tint, used by the simple placeholder vehicle.")]
        [SerializeField] private Renderer[] paintedRenderers;

        [SerializeField] private Color[] paintPalette =
        {
            new Color(0.48f, 0.15f, 0.13f), // faded crimson
            new Color(0.36f, 0.52f, 0.66f), // Soviet sky blue
            new Color(0.52f, 0.43f, 0.22f), // mustard ochre
            new Color(0.32f, 0.38f, 0.24f), // olive green
            new Color(0.72f, 0.68f, 0.56f), // oxidised cream
            new Color(0.66f, 0.32f, 0.12f), // burnt orange
            new Color(0.15f, 0.36f, 0.35f), // forest teal
            new Color(0.38f, 0.41f, 0.44f), // slate grey
            new Color(0.34f, 0.12f, 0.15f), // worn maroon
            new Color(0.42f, 0.27f, 0.16f), // rusty brown
            new Color(0.62f, 0.63f, 0.62f), // tired white
            new Color(0.18f, 0.24f, 0.38f), // navy
            new Color(0.46f, 0.53f, 0.38f), // pale sage
            new Color(0.55f, 0.47f, 0.36f), // dusty beige
        };

        [Header("Mud (smuggler-track clue)")]
        [SerializeField] private GameObject mudLayer;
        [SerializeField, Range(0f, 1f)] private float muddyChance = 0.3f;

        public Color Paint { get; private set; }

        /// <summary>True when the vehicle shows mud from the forest track. A soft clue, never proof.</summary>
        public bool IsMuddy { get; private set; }

        /// <summary>The look currently applied.</summary>
        public Look Current { get; private set; }

        public int PaletteSize => paintPalette?.Length ?? 0;
        public int PrimerPanelCount => primerPanels?.Length ?? 0;

        private MaterialPropertyBlock _block;
        private PaintSlot[] _glassSlots;
        private bool _applied;

        private void Awake()
        {
            Apply(Roll(new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue))));
        }

        private void OnEnable()
        {
            WetnessChanged += Reapply;
            Active.Add(this);
        }

        private void OnDisable()
        {
            WetnessChanged -= Reapply;
            Active.Remove(this);
        }

        private void Reapply()
        {
            if (_applied) Apply(Current);
        }

        /// <summary>A random look. Paint avoids the colours of the last few vehicles; half the beaters carry a
        /// primer-grey panel. Mud is rolled on its own chance (a clue, so it must not follow the car's condition).</summary>
        public Look Roll(System.Random rng)
        {
            float F() => (float)rng.NextDouble();

            int paint = PickPaint(rng);
            float condition = F();
            bool beater = condition < 0.35f;
            int primer = beater && PrimerPanelCount > 0 && F() < 0.5f ? rng.Next(PrimerPanelCount) : -1;

            return new Look
            {
                PaintIndex = paint,
                Condition = condition,
                Metallic = Mathf.Lerp(0.05f, 0.28f, F()),
                Muddy = F() < muddyChance,
                MudAmount = F(),
                MudWetness = F(),
                PrimerPanel = primer,
            };
        }

        /// <summary>Applies a look. Can be called again (the review shots reuse spawned cars).</summary>
        public void Apply(Look look)
        {
            Current = look;
            _applied = true;
            _block ??= new MaterialPropertyBlock();
            float wet = Wetness;

            IsMuddy = look.Muddy;
            if (mudLayer != null)
            {
                mudLayer.SetActive(IsMuddy);
                if (IsMuddy && mudLayer.TryGetComponent<Renderer>(out var mudRenderer))
                {
                    mudRenderer.GetPropertyBlock(_block);
                    _block.SetFloat(CutoffId, Mathf.Lerp(0.45f, 0.25f, look.MudAmount));
                    _block.SetColor(BaseColorId, Color.Lerp(MudDry, MudWet, look.MudWetness));
                    _block.SetFloat(SmoothnessId, Mathf.Lerp(0.12f, 0.45f, look.MudWetness));
                    mudRenderer.SetPropertyBlock(_block);
                }
            }

            if (paintPalette == null || paintPalette.Length == 0) return;
            float c = Mathf.Clamp01(look.Condition);
            Color baseColour = paintPalette[Mathf.Clamp(look.PaintIndex, 0, paintPalette.Length - 1)];
            // Sun and years fade paint towards a pale, chalky version of itself.
            float grey = baseColour.r * 0.3f + baseColour.g * 0.59f + baseColour.b * 0.11f;
            Paint = Color.Lerp(baseColour, new Color(grey, grey, grey) * 1.12f, (1f - c) * 0.22f);

            // Water darkens the paint a little and a film of it makes even chalky paint glossy.
            float smoothness = Mathf.Lerp(Mathf.Lerp(0.18f, 0.58f, c), 0.8f, wet * 0.75f);
            Color wetPaint = Paint * (1f - 0.1f * wet);
            wetPaint.a = 1f;
            float grime = Mathf.Clamp01(Mathf.Lerp(1f, 0.3f, c) + (IsMuddy ? 0.15f : 0f));
            Transform primer = look.PrimerPanel >= 0 && look.PrimerPanel < PrimerPanelCount ? primerPanels[look.PrimerPanel] : null;

            if (paintSlots != null)
            {
                foreach (var slot in paintSlots)
                {
                    if (!Valid(slot)) continue;
                    bool isPrimer = primer != null && slot.renderer.transform.IsChildOf(primer);
                    slot.renderer.GetPropertyBlock(_block, slot.materialIndex);
                    _block.SetColor(BaseColorId, isPrimer ? PrimerGrey * (1f - 0.1f * wet) : wetPaint);
                    _block.SetFloat(SmoothnessId, isPrimer ? Mathf.Lerp(0.1f, 0.55f, wet * 0.75f) : smoothness);
                    _block.SetFloat(MetallicId, isPrimer ? 0f : look.Metallic);
                    _block.SetFloat(DetailScaleId, grime);
                    _block.SetFloat(DetailNormalScaleId, wet * PaintBeads);
                    slot.renderer.SetPropertyBlock(_block, slot.materialIndex);
                }
            }

            if (tyreSlots != null)
            {
                foreach (var slot in tyreSlots)
                {
                    if (!Valid(slot)) continue;
                    _block.Clear();
                    if (IsMuddy)
                    {
                        Color tyreBase = slot.renderer.sharedMaterials[slot.materialIndex] is Material m && m.HasColor(BaseColorId)
                            ? m.GetColor(BaseColorId) : Color.white;
                        _block.SetColor(BaseColorId, Color.Lerp(tyreBase, TyreMud, Mathf.Lerp(0.5f, 0.9f, look.MudAmount)));
                    }
                    slot.renderer.SetPropertyBlock(_block, slot.materialIndex);
                }
            }

            _glassSlots ??= FindGlassSlots();
            foreach (var slot in _glassSlots)
            {
                if (!Valid(slot)) continue;
                slot.renderer.GetPropertyBlock(_block, slot.materialIndex);
                _block.SetFloat(BumpScaleId, wet * GlassBeads);
                slot.renderer.SetPropertyBlock(_block, slot.materialIndex);
            }

            if (paintedRenderers != null)
            {
                foreach (var r in paintedRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_block);
                    _block.SetColor(BaseColorId, Paint);
                    _block.SetFloat(SmoothnessId, smoothness);
                    r.SetPropertyBlock(_block);
                }
            }
        }

        /// <summary>The window slots: every slot using the shared vehicle glass material.</summary>
        private PaintSlot[] FindGlassSlots()
        {
            var found = new System.Collections.Generic.List<PaintSlot>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith("M_Veh_Glass"))
                        found.Add(new PaintSlot { renderer = r, materialIndex = i });
            }
            return found.ToArray();
        }

        private static bool Valid(PaintSlot slot) =>
            slot.renderer != null && slot.materialIndex >= 0 && slot.materialIndex < slot.renderer.sharedMaterials.Length;

        private int PickPaint(System.Random rng)
        {
            int n = PaletteSize;
            if (n == 0) return 0;
            int pick = rng.Next(n);
            for (int tries = 0; tries < n && Array.IndexOf(Recent, pick) >= 0; tries++) pick = (pick + 1) % n;
            if (n > RecentMemory)
            {
                Recent[_recentNext] = pick;
                _recentNext = (_recentNext + 1) % RecentMemory;
            }
            return pick;
        }
    }
}
