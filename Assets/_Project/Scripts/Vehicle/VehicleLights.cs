using BorderCheck.Core;
using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// A car's headlamps at dusk and night. The model's own headlamp parts glow (their lamp texture used as emission),
    /// and the two spot beams built into the prefab light the road. The queue decides which: lamps glow on every car
    /// after dark, beams only on the few cars near the booth, so the lane does not fill with spot lights. By day
    /// both are off. Added at runtime by <see cref="VehicleQueueController"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class VehicleLights : MonoBehaviour
    {
        /// <summary>Warm tungsten glow of a 1980s sealed-beam lamp, bright enough to bloom a little after dark.</summary>
        private static readonly Color LampGlow = new Color(1f, 0.86f, 0.62f) * 2.6f;

        private static readonly Dictionary<Material, Material> LitCopies = new Dictionary<Material, Material>();

        private Renderer[] _lamps;
        private Material[][] _offMaterials, _onMaterials;
        private Light[] _beams;
        private Renderer[] _cones;
        private bool _conesAllowed = true;
        private bool? _lampsOn, _beamsOn, _conesOn;

        private void Awake()
        {
            var lamps = new List<Renderer>();
            var off = new List<Material[]>();
            var on = new List<Material[]>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                string n = r.name.ToLowerInvariant();
                // UCB cars name the lamp mesh "_Headlights" (its glass cover is a separate, transparent part); the GAZ
                // keeps its lamps in one "fari" (headlights) material slot.
                if (n.StartsWith("headlightcone")) continue;
                bool wholeLamp = n.Contains("headlight") && !n.Contains("glass") && !n.Contains("beam");
                var shared = r.sharedMaterials;
                Material[] lit = null;
                for (int i = 0; i < shared.Length; i++)
                {
                    var m = shared[i];
                    if (m == null) continue;
                    if (!wholeLamp && !m.name.ToLowerInvariant().Contains("gazfari")) continue;
                    lit ??= (Material[])shared.Clone();
                    lit[i] = LitCopy(m);
                }
                if (lit == null) continue;
                lamps.Add(r);
                off.Add(shared);
                on.Add(lit);
            }
            _lamps = lamps.ToArray();
            _offMaterials = off.ToArray();
            _onMaterials = on.ToArray();

            var beams = new List<Light>();
            foreach (var l in GetComponentsInChildren<Light>(true))
                if (l.name.StartsWith("HeadlightBeam")) beams.Add(l);
            _beams = beams.ToArray();

            var cones = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("HeadlightCone")) cones.Add(r);
            _cones = cones.ToArray();
            // -nobeams (a test switch) keeps the visible beams off, to measure what they cost on a device.
            _conesAllowed = !LaunchArgs.Has("-nobeams");
            Set(false, false);
        }

        /// <summary>Turns the glowing lamps and the road beams on or off.</summary>
        public void Set(bool lamps, bool beams)
        {
            beams &= lamps;
            if (_lampsOn != lamps)
            {
                _lampsOn = lamps;
                for (int i = 0; i < _lamps.Length; i++)
                    if (_lamps[i] != null) _lamps[i].sharedMaterials = lamps ? _onMaterials[i] : _offMaterials[i];
            }
            if (_beamsOn != beams)
            {
                _beamsOn = beams;
                foreach (var b in _beams)
                    if (b != null) b.enabled = beams;
            }
            // The visible beams cost no light, only a little additive fill, so every car with its lamps on shows them;
            // on Low-tier phones only the cars whose spot lights are on do.
            bool cones = _conesAllowed && (DeviceQuality.Current == QualityTier.Low ? beams : lamps);
            if (_conesOn != cones)
            {
                _conesOn = cones;
                foreach (var c in _cones)
                    if (c != null) c.enabled = cones;
            }
        }

        /// <summary>One shared glowing copy per lamp material, its own texture as the emission map.</summary>
        private static Material LitCopy(Material source)
        {
            if (LitCopies.TryGetValue(source, out var lit) && lit != null) return lit;
            lit = new Material(source) { name = source.name + " (lamps on)" };
            var baseMap = lit.HasProperty("_BaseMap") ? lit.GetTexture("_BaseMap") : null;
            if (lit.HasProperty("_EmissionMap")) lit.SetTexture("_EmissionMap", baseMap);
            lit.SetColor("_EmissionColor", LampGlow);
            lit.EnableKeyword("_EMISSION");
            // A glowing lamp needs no bumps, and Lit with only _EMISSION is a variant the build already has (the tail
            // lamp glow), so the copy never falls back to an unlit-looking variant on device.
            lit.DisableKeyword("_NORMALMAP");
            lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            LitCopies[source] = lit;
            return lit;
        }
    }
}
