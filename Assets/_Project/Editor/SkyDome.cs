using System.Collections.Generic;
using BorderCheck.Core;
using BorderCheck.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Builds the cloud layer (visual pass D5): an unlit hemisphere with two scrolling cloud layers over the skybox,
    /// driven by <see cref="CloudDome"/> from the mood and the weather. The HDRI skybox stays as it is and still lights
    /// the scene. Called once from <see cref="BorderPostSceneBuilder.Build"/>. The mesh is written only when missing and
    /// the texture's import settings only when they differ, so rebuilds stay quiet.
    /// </summary>
    public static class SkyDome
    {
        private const string TexturePath = "Assets/_Project/Art/Sky/T_CloudDeck.png";
        private const string MaterialPath = "Assets/_Project/Art/Materials/M_CloudDome.mat";
        private const string MeshPath = "Assets/_Project/Art/Meshes/M_SkyDome.asset";
        private const string ShaderName = "BorderCheck/CloudDome";

        /// <summary>Dome radius in metres: beyond the hill ring (132 m) so every hill and tree hides it, and under the
        /// main camera's far plane (250 m) so it is never clipped.</summary>
        private const float Radius = 200f;

        /// <summary>
        /// Adds the cloud dome under <paramref name="parent"/> and hands it to <paramref name="atmosphere"/>, which
        /// drives it. Every tier gets it (it replaces a blank sky and is one cheap unlit draw); Low draws one layer.
        /// </summary>
        public static CloudDome Build(Transform parent, ShiftAtmosphereController atmosphere)
        {
            var go = new GameObject("CloudDome", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            // It moves with the camera in its shader; static batching would bake it in place.
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            go.GetComponent<MeshFilter>().sharedMesh = DomeMesh();

            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = DomeMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;

            // Decorative, so it carries TierOptional like every other decoration, but at Low: the plan gives every tier
            // the clouds (D5), and CloudDome drops the second layer on Low itself.
            go.AddComponent<TierOptional>().MinimumTier = QualityTier.Low;

            var dome = go.AddComponent<CloudDome>();
            var domeSo = new SerializedObject(dome);
            domeSo.FindProperty("dome").objectReferenceValue = r;
            domeSo.ApplyModifiedPropertiesWithoutUndo();

            if (atmosphere != null)
            {
                var so = new SerializedObject(atmosphere);
                so.FindProperty("cloudDome").objectReferenceValue = dome;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[BorderCheck] Cloud dome built without a ShiftAtmosphereController: it will show the shader defaults.");
            }
            return dome;
        }

        private static Material DomeMaterial()
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) throw new System.InvalidOperationException($"[BorderCheck] Shader {ShaderName} not found.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, MaterialPath);
            }
            m.shader = shader;
            m.SetTexture("_CloudTex", CloudTexture());
            m.SetFloat("_Radius", Radius);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The generated cloud deck (Tools/TextureGen/generate_sky_clouds.py): linear data that tiles, so sRGB off and
        /// Repeat; 1024 and ASTC 6x6 on Android like every texture in the project. Mipmaps on, since the deck is seen
        /// ever smaller towards the horizon.
        /// </summary>
        private static Texture2D CloudTexture()
        {
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti)
            {
                bool changed = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
                // A minimal meta was upgraded on first import as a cubemap; the dome needs a flat 2D texture.
                if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; changed = true; }
                if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.alphaSource != TextureImporterAlphaSource.None) { ti.alphaSource = TextureImporterAlphaSource.None; changed = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
                if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
                var android = ti.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6 || android.maxTextureSize != 1024)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = 1024;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(android);
                    changed = true;
                }
                if (changed) ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex == null) throw new System.InvalidOperationException($"[BorderCheck] Cloud texture missing at {TexturePath}; run Tools/TextureGen/generate_sky_clouds.py.");
            return tex;
        }

        /// <summary>
        /// A unit hemisphere from just below the horizon to the zenith, rings denser near the horizon where the fog
        /// fade happens. The shader scales it and centres it on the camera, so the bounds are made huge: it must never be
        /// culled, wherever the camera stands.
        /// </summary>
        private static Mesh DomeMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh != null) return mesh;

            const int seg = 32;
            float[] elevations = { -6f, -2f, 2f, 6f, 10f, 15f, 22f, 32f, 45f, 60f, 75f };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (float e in elevations)
            {
                float er = e * Mathf.Deg2Rad;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(er) * Mathf.Cos(a), Mathf.Sin(er), Mathf.Cos(er) * Mathf.Sin(a)));
                }
            }
            int ringLen = seg + 1;
            for (int ring = 0; ring < elevations.Length - 1; ring++)
            for (int i = 0; i < seg; i++)
            {
                int a = ring * ringLen + i, b = a + ringLen;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
            // Cap: a fan from the top ring to the zenith.
            int top = verts.Count;
            verts.Add(Vector3.up);
            int last = (elevations.Length - 1) * ringLen;
            for (int i = 0; i < seg; i++)
            {
                tris.Add(last + i); tris.Add(top); tris.Add(last + i + 1);
            }

            mesh = new Mesh { name = "SkyDome" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            AssetDatabase.CreateAsset(mesh, MeshPath);
            return mesh;
        }
    }
}
