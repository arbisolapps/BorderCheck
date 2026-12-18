using UnityEditor;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Sets a URP material's surface through URP's own source properties (surface type, blend mode, preserve specular,
    /// alpha clip, queue offset) and lets URP derive the blend factors, keywords, depth write and render queue from them.
    /// Writing <c>_SrcBlend</c> or <c>renderQueue</c> by hand leaves a state that URP's material validation later rewrites
    /// on its own (on reimport or when an editor tool saves the asset), so builds made on different machines or at
    /// different moments could draw decals, glass and hair differently.
    /// </summary>
    public static class UrpSurface
    {
        /// <summary>URP's transparent blend modes (the material's <c>_Blend</c> values).</summary>
        public enum Blend { Alpha = 0, Premultiply = 1, Additive = 2, Multiply = 3 }

        /// <summary>
        /// Transparent, no depth write. <paramref name="preserveSpecular"/> is URP's "Preserve Specular Lighting"
        /// (alpha applied in the shader, so highlights stay on clear glass). <paramref name="queueOffset"/> places the
        /// material relative to the Transparent queue (3000): negative draws earlier, under rain and light shafts.
        /// </summary>
        public static void Transparent(Material m, Blend blend, bool preserveSpecular, int queueOffset)
        {
            Set(m, "_Surface", 1f);
            Set(m, "_Blend", (float)blend);
            Set(m, "_BlendModePreserveSpecular", preserveSpecular ? 1f : 0f);
            Set(m, "_AlphaClip", 0f);
            Apply(m, queueOffset);
        }

        /// <summary>Opaque, or alpha-tested when <paramref name="alphaClip"/> (cutout cards such as hair).</summary>
        public static void Opaque(Material m, bool alphaClip, float cutoff = 0.5f)
        {
            Set(m, "_Surface", 0f);
            Set(m, "_AlphaClip", alphaClip ? 1f : 0f);
            if (alphaClip) Set(m, "_Cutoff", cutoff);
            Apply(m, 0);
        }

        private static void Apply(Material m, int queueOffset)
        {
            // Automatic queue control, so the queue always follows the surface type plus this offset.
            Set(m, "_QueueControl", 0f);
            Set(m, "_QueueOffset", queueOffset);
            BaseShaderGUI.SetupMaterialBlendMode(m);
            EditorUtility.SetDirty(m);
        }

        private static void Set(Material m, string property, float value)
        {
            if (m.HasProperty(property)) m.SetFloat(property, value);
        }
    }
}
