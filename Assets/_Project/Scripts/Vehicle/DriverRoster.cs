using BorderCheck.Inspection;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// The realistic driver models (Mixamo characters, Humanoid rig) and the seated animation they share. A traveller
    /// always maps to the same model and tint, so the face in the car matches the passport photo.
    /// </summary>
    [CreateAssetMenu(fileName = "DriverRoster", menuName = "BorderCheck/Driver Roster")]
    public class DriverRoster : ScriptableObject
    {
        public GameObject[] male;
        public GameObject[] female;
        [Tooltip("Plays the seated driving pose; its layer has IK Pass on for the head turn.")]
        public RuntimeAnimatorController seated;

        /// <summary>Clothing tints, so repeats of one model in a shift read as different people.</summary>
        public Color[] tints =
        {
            Color.white,
            new Color(0.82f, 0.86f, 0.9f),
            new Color(0.92f, 0.86f, 0.76f),
            new Color(0.78f, 0.84f, 0.74f),
        };

        public bool HasModels => (male != null && male.Length > 0) || (female != null && female.Length > 0);

        /// <summary>The model and tint for <paramref name="t"/>, stable for the same passport name.</summary>
        public (GameObject model, Color tint) Pick(Traveller t)
        {
            var list = t.female && female != null && female.Length > 0 ? female : male;
            if (list == null || list.Length == 0) list = female;
            if (list == null || list.Length == 0) return (null, Color.white);
            int h = StableHash(t.passportName);
            return (list[h % list.Length], tints.Length > 0 ? tints[(h / 7) % tints.Length] : Color.white);
        }

        private static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                if (s != null) foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        /// <summary>Tints the clothing materials of a spawned model (skin and hair keep their own colours).</summary>
        public static void ApplyTint(GameObject model, Color tint)
        {
            if (tint == Color.white) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("body") || n.Contains("head") || n.Contains("eye") || n.Contains("hair") || n.Contains("teeth") || n.Contains("tongue")) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", tint);
                r.SetPropertyBlock(block);
            }
        }
    }
}
