using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// The small signs of a running engine that follow the car's motion: the tail lamps brighten while it slows, and
    /// the exhaust puffs harder for a moment when it pulls away. Uses the prefab's own tail-lamp lenses (through a
    /// property block, so the shared lamp material is untouched) and its exhaust particle system, which lower quality
    /// tiers leave out. Added at runtime by <see cref="VehicleQueueController"/>.
    /// </summary>
    [RequireComponent(typeof(VehiclePathMover))]
    public class VehicleEngineFx : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Slowing harder than this lights the brake lamps, m/s².")]
        [SerializeField] private float brakeThreshold = 0.5f;
        [Tooltip("Brake lamp brightness as a multiple of the tail lamps' own glow.")]
        [SerializeField] private float brakeGain = 2.4f;
        [Tooltip("Exhaust rate multiplier right after pulling away; it eases back over the puff time.")]
        [SerializeField] private float puffRate = 5f;
        [SerializeField] private float puffSeconds = 1f;

        private VehiclePathMover _mover;
        private Renderer[] _tailLamps;
        private Color[] _tailGlow;
        private MaterialPropertyBlock _block;
        private float _brake;
        private float _shownBrake = -1f;
        private ParticleSystem _exhaust;
        private float _exhaustRate;
        private float _puff;
        private bool _wasRolling;

        private void Awake()
        {
            _mover = GetComponent<VehiclePathMover>();
            var lamps = new System.Collections.Generic.List<Renderer>();
            var glow = new System.Collections.Generic.List<Color>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("TaillightLens")) continue;
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(EmissionColorId)) continue;
                lamps.Add(r);
                glow.Add(m.GetColor(EmissionColorId));
            }
            _tailLamps = lamps.ToArray();
            _tailGlow = glow.ToArray();
            _block = new MaterialPropertyBlock();

            var vapor = transform.Find("ExhaustVapor");
            if (vapor != null && vapor.TryGetComponent(out _exhaust))
                _exhaustRate = _exhaust.emission.rateOverTime.constant;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool slowing = _mover.IsMoving && (_mover.Acceleration < -brakeThreshold || _mover.HoldingForOfficer);
            _brake = Mathf.MoveTowards(_brake, slowing ? 1f : 0f, dt * 8f);
            if (Mathf.Abs(_brake - _shownBrake) > 0.01f) ShowBrake(_brake);

            bool rolling = _mover.IsMoving && _mover.CurrentSpeed > 0.05f;
            if (rolling && !_wasRolling) _puff = 1f;
            _wasRolling = rolling;
            if (_exhaust != null && _exhaust.gameObject.activeInHierarchy && (_puff > 0f || _exhaust.emission.rateOverTime.constant != _exhaustRate))
            {
                _puff = Mathf.Max(0f, _puff - dt / Mathf.Max(0.05f, puffSeconds));
                var emission = _exhaust.emission;
                emission.rateOverTime = _exhaustRate * Mathf.Lerp(1f, puffRate, _puff);
            }
        }

        private void ShowBrake(float amount)
        {
            _shownBrake = amount;
            for (int i = 0; i < _tailLamps.Length; i++)
            {
                if (_tailLamps[i] == null) continue;
                if (amount <= 0.01f)
                {
                    _tailLamps[i].SetPropertyBlock(null);
                    continue;
                }
                _tailLamps[i].GetPropertyBlock(_block);
                _block.SetColor(EmissionColorId, _tailGlow[i] * Mathf.Lerp(1f, brakeGain, amount));
                _tailLamps[i].SetPropertyBlock(_block);
            }
        }
    }
}
