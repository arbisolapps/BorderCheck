using System.IO;
using BorderCheck.Core;
using BorderCheck.Vehicle;
using BorderCheck.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Builds the Milestone 1 greybox of BorderPost.unity (early-1990s post-Soviet border post at dusk)
    /// from primitives, ambientCG textures and the Poly Haven HDRI. Safe to re-run: assets are updated in place.
    /// Layout: inbound lane along +Z at x = 2, booth island on the driver's (left) side, barrier past the booth.
    /// </summary>
    public static class BorderPostSceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string TexRoot = Root + "/Art/Textures";
        private const string MatRoot = Root + "/Art/Materials";
        private const string ScenePath = Root + "/Scenes/BorderPost.unity";
        private const string PrefabPath = Root + "/Prefabs/Vehicles/PlaceholderCar.prefab";
        private const string VolumePath = Root + "/Settings/BorderPost_Volume.asset";
        private const string SkyboxPath = MatRoot + "/Sky_DamRoad.mat";
        private const string HdriPath = Root + "/Art/HDRI/dam_road_2k.hdr";

        // Visual bible palette
        private static readonly Color Amber = Hex("#FFAE52");
        private static readonly Color FogColor = Hex("#1B2430");
        private static readonly Color MoonDusk = Hex("#8FA3C7");
        private static readonly Color SovietGreen = Hex("#6E7F6A");
        private static readonly Color BarrierRed = Hex("#A8261F");
        private static readonly Color BarrierWhite = Hex("#D9D6CF");

        private const float LaneX = 2f;

        [MenuItem("BorderCheck/Build BorderPost Scene (Milestone 1)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            ConfigureTextureImports();
            var mats = CreateMaterials();
            var carPrefab = BuildPlaceholderCar(mats);
            var volumeProfile = CreateVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var managers = new GameObject("--- MANAGERS ---");
            var lighting = new GameObject("--- LIGHTING & ATMOSPHERE ---");
            var environment = new GameObject("--- ENVIRONMENT ---");
            var paths = new GameObject("--- PATHS & CAMERAS ---");

            new GameObject("AppBootstrap", typeof(AppBootstrap)).transform.SetParent(managers.transform);

            BuildLighting(lighting.transform, volumeProfile);
            BuildEnvironment(environment.transform, mats, out var barrier);
            BuildPathsAndCamera(paths.transform, out var arrive, out var letIn, out var turnBack);

            var queue = new GameObject("VehicleQueueController").AddComponent<VehicleQueueController>();
            queue.transform.SetParent(managers.transform);
            var so = new SerializedObject(queue);
            SetArray(so.FindProperty("vehiclePrefabs"), new Object[] { carPrefab });
            SetArray(so.FindProperty("arrivePath"), arrive);
            SetArray(so.FindProperty("letInPath"), letIn);
            SetArray(so.FindProperty("turnBackPath"), turnBack);
            so.FindProperty("barrier").objectReferenceValue = barrier;
            so.FindProperty("autoDemoLoop").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            var cam = Object.FindAnyObjectByType<InspectionCameraRig>();
            BuildRain(cam.transform, mats);
            var showcase = new GameObject("Milestone1Showcase", typeof(Showcase.FpsOverlay)).AddComponent<Showcase.Milestone1Showcase>();
            showcase.transform.SetParent(managers.transform);
            var showSo = new SerializedObject(showcase);
            showSo.FindProperty("queue").objectReferenceValue = queue;
            showSo.FindProperty("cameraRig").objectReferenceValue = cam;
            showSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[BorderCheck] BorderPost scene built at " + ScenePath);
        }

        // ---------------------------------------------------------------- assets

        private static void EnsureFolders()
        {
            foreach (var dir in new[] { MatRoot, Root + "/Scenes", Root + "/Prefabs/Vehicles", Root + "/Settings" })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        private static void ConfigureTextureImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;

                bool isNormal = path.EndsWith("_NormalGL.jpg");
                bool isColor = path.EndsWith("_Color.jpg");
                bool changed = false;

                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (!isNormal && ti.sRGBTexture != isColor) { ti.sRGBTexture = isColor; changed = true; }
                if (changed) ti.SaveAndReimport();
            }

            if (AssetImporter.GetAtPath(HdriPath) is TextureImporter hdr && hdr.maxTextureSize != 2048)
            {
                hdr.maxTextureSize = 2048;
                hdr.SaveAndReimport();
            }
        }

        private sealed class Mats
        {
            public Material Asphalt, Concrete, ConcreteDark, PaintedMetal, Plaster, Gravel, Mud,
                BarrierRed, BarrierWhite, LinePaint, BoothGlow, Rubber, CarBody, CarGlass, Headlight, Bulb,
                Wood, Wire, PlasterFresh, FlagTeal, FlagOchre, Puddle, MudCake, Shaft, Rain;
        }

        private static Mats CreateMaterials()
        {
            return new Mats
            {
                Asphalt = Lit("M_Asphalt_Wet", "Asphalt025C", Color.white * 0.85f, 0.72f),
                Concrete = Lit("M_Concrete_Weathered", "Concrete049", Color.white, 0.18f),
                ConcreteDark = Lit("M_Concrete_Kerb", "Concrete034", new Color(0.75f, 0.75f, 0.75f), 0.2f),
                PaintedMetal = Lit("M_PaintedMetal_SovietGreen", "PaintedMetal006", SovietGreen, 0.3f),
                Plaster = Lit("M_Plaster_Peeling", "PaintedPlaster017", new Color(0.78f, 0.8f, 0.74f), 0.12f),
                Gravel = Lit("M_Gravel_Shoulder", "Gravel043", Color.white * 0.8f, 0.25f),
                Mud = Lit("M_Ground_Mud", "Ground109", Color.white * 0.65f, 0.35f),
                BarrierRed = Flat("M_Barrier_Red", BarrierRed, 0.35f),
                BarrierWhite = Flat("M_Barrier_White", BarrierWhite, 0.35f),
                LinePaint = Flat("M_Road_LinePaint", new Color(0.82f, 0.8f, 0.72f), 0.45f),
                BoothGlow = Emissive("M_Booth_InteriorGlow", new Color(0.25f, 0.18f, 0.1f), Amber * 1.6f),
                Rubber = Flat("M_Rubber_Tyre", new Color(0.06f, 0.06f, 0.06f), 0.15f),
                CarBody = Flat("M_Car_FadedPaint", Hex("#4E6378"), 0.45f),
                CarGlass = Flat("M_Car_Glass", new Color(0.05f, 0.07f, 0.09f), 0.92f),
                Headlight = Emissive("M_Car_Headlight", Color.white, new Color(1f, 0.92f, 0.75f) * 3f),
                Bulb = Emissive("M_Floodlight_Bulb", Amber, Amber * 4f),
                Wood = Flat("M_Wood_TarredPole", Hex("#3B2E24"), 0.2f),
                Wire = Flat("M_Wire", new Color(0.04f, 0.04f, 0.04f), 0.3f),
                PlasterFresh = Flat("M_Plaster_FreshPaintOver", Hex("#A9B0A3"), 0.1f),
                FlagTeal = Flat("M_Flag_Teal", Hex("#2E6E6A"), 0.15f),
                FlagOchre = Flat("M_Flag_Ochre", Hex("#C08A2E"), 0.15f),
                Puddle = Flat("M_Puddle", new Color(0.015f, 0.016f, 0.018f), 0.88f),
                MudCake = Lit("M_Mud_Caked", "Ground109", new Color(0.45f, 0.36f, 0.27f), 0.3f),
                Shaft = Transparent("M_LightShaft", "Universal Render Pipeline/Unlit", new Color(Amber.r, Amber.g, Amber.b, 0.22f), ShaftGradient()),
                Rain = Transparent("M_Rain", "Universal Render Pipeline/Particles/Unlit", new Color(0.7f, 0.75f, 0.85f, 0.28f), null),
            };
        }

        /// <summary>Additive, double-sided, no depth write: used for fake light shafts and rain.</summary>
        private static Material Transparent(string name, string shader, Color color, Texture2D tex)
        {
            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Vertical alpha ramp (opaque at the lamp, clear at the ground) saved as a PNG asset.</summary>
        private static Texture2D ShaftGradient()
        {
            string path = Root + "/Art/Textures/Generated/T_ShaftGradient.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                float a = Mathf.Pow(y / 63f, 2.2f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Open cone, base radius 1 at y = 0, tip at y = 1. V runs 0 (base) to 1 (tip).</summary>
        private static Mesh ConeMesh()
        {
            string path = Root + "/Art/Meshes/M_ConeOpen.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            const int seg = 16;
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * 3];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                verts[i * 2] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2 + 1] = new Vector3(0f, 1f, 0f);
                uvs[i * 2] = new Vector2(i / (float)seg, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                tris[i * 3] = i * 2;
                tris[i * 3 + 1] = i * 2 + 1;
                tris[i * 3 + 2] = (i + 1) * 2;
            }
            var mesh = new Mesh { name = "ConeOpen", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject Cone(string name, Transform parent, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat, bool castShadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = ConeMesh();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static Material Lit(string name, string texId, Color tint, float smoothness)
        {
            var m = GetOrCreateMaterial(name);
            string basePath = $"{TexRoot}/{texId}/{texId}_1K-JPG_";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "Color.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "NormalGL.jpg");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath + "AmbientOcclusion.jpg");

            m.SetTexture("_BaseMap", color);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);

            m.SetTexture("_BumpMap", normal);
            SetKeyword(m, "_NORMALMAP", normal != null);
            m.SetTexture("_OcclusionMap", ao);
            SetKeyword(m, "_OCCLUSIONMAP", ao != null);

            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Flat(string name, Color color, float smoothness)
        {
            var m = GetOrCreateMaterial(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Emissive(string name, Color baseColor, Color emission)
        {
            var m = Flat(name, baseColor, 0.3f);
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material GetOrCreateMaterial(string name)
        {
            string path = $"{MatRoot}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static VolumeProfile CreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumePath);
            }

            var tone = GetOrAdd<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.25f);

            var grade = GetOrAdd<ColorAdjustments>(profile);
            grade.saturation.Override(-12f);
            grade.postExposure.Override(0.2f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var existing)) return existing;
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // ---------------------------------------------------------------- lighting

        private static void BuildLighting(Transform parent, VolumeProfile profile)
        {
            var moon = new GameObject("DirectionalLight_MoonDusk").AddComponent<Light>();
            moon.transform.SetParent(parent);
            moon.type = LightType.Directional;
            moon.color = MoonDusk;
            moon.intensity = 0.55f;
            moon.shadows = LightShadows.Hard;
            moon.shadowStrength = 0.7f;
            moon.transform.rotation = Quaternion.Euler(14f, -35f, 0f);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(sky, SkyboxPath);
            }
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(HdriPath));
            sky.SetFloat("_Exposure", 0.45f);
            sky.SetColor("_Tint", new Color(0.62f, 0.68f, 0.78f));
            sky.SetFloat("_Mapping", 1f);
            sky.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.75f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.018f;

            var volumeGo = new GameObject("GlobalVolume");
            volumeGo.transform.SetParent(parent);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- environment

        private static void BuildEnvironment(Transform parent, Mats m, out BarrierArm barrier)
        {
            // Ground and road (road spans x -7.5..4: outbound lane, booth island, inbound lane)
            Box("Ground_Mud", parent, new Vector3(0f, -0.06f, 0f), new Vector3(220f, 0.1f, 220f), m.Mud, 55f);
            Box("Road_WetAsphalt", parent, new Vector3(-1.75f, 0f, 0f), new Vector3(11.5f, 0.02f, 200f), m.Asphalt, 0f, new Vector2(3f, 50f));
            Box("Shoulder_Gravel_R", parent, new Vector3(6.5f, -0.02f, 0f), new Vector3(5f, 0.02f, 200f), m.Gravel, 0f, new Vector2(1.5f, 50f));
            Box("Shoulder_Gravel_L", parent, new Vector3(-10f, -0.02f, 0f), new Vector3(5f, 0.02f, 200f), m.Gravel, 0f, new Vector2(1.5f, 50f));

            // Road markings: faded centre dashes and the stop line in front of the booth
            for (int i = -24; i <= 24; i++)
                if (Mathf.Abs(i) > 1) Box($"Line_Dash_{i}", parent, new Vector3(-3.9f, 0.012f, i * 4f), new Vector3(0.12f, 0.005f, 2f), m.LinePaint);
            Box("Line_Stop", parent, new Vector3(LaneX, 0.012f, 2.7f), new Vector3(3.6f, 0.005f, 0.35f), m.LinePaint);

            BuildBooth(parent, m);
            barrier = BuildBarrier(parent, m);

            Floodlight("Floodlight_A", parent, new Vector3(5.2f, 0f, -5f), new Vector3(LaneX, 0f, 0f), m);
            Floodlight("Floodlight_B", parent, new Vector3(-8.6f, 0f, 7f), new Vector3(-1f, 0f, 2f), m);

            // Remnants of the old regime and roadside clutter (greybox stand-ins for shortlisted models)
            var props = new GameObject("Props_Greybox").transform;
            props.SetParent(parent);
            for (int i = 0; i < 4; i++)
            {
                var block = Box($"AntiVehicleBlock_{i}", props, new Vector3(5.6f + (i % 2) * 0.4f, 0.4f, -13f - i * 2.2f), new Vector3(1.2f, 0.8f, 0.6f), m.Concrete);
                block.transform.rotation = Quaternion.Euler(0f, 20f + i * 11f, 0f);
            }
            Box("Kiosk_Greybox", props, new Vector3(9.5f, 1.2f, -11f), new Vector3(2.4f, 2.4f, 2f), m.PaintedMetal);
            BuildWatchtower(props, new Vector3(-17f, 0f, 22f), m);

            BuildAtmosphere(parent, m);
            BuildStory(parent, m);
        }

        private static void BuildBooth(Transform parent, Mats m)
        {
            var booth = new GameObject("CheckpointBooth_Concrete").transform;
            booth.SetParent(parent);
            booth.position = new Vector3(-1.8f, 0f, 0f);

            Box("Island_Kerb", booth, new Vector3(0f, 0.1f, 0f), new Vector3(3.2f, 0.2f, 6f), m.ConcreteDark);

            const float floor = 0.2f, h = 2.6f, w = 2.4f, d = 3f, t = 0.15f;
            // Back wall (outbound side), side walls
            Box("Wall_Back", booth, new Vector3(-w / 2f, floor + h / 2f, 0f), new Vector3(t, h, d), m.Plaster);
            Box("Wall_North", booth, new Vector3(0f, floor + h / 2f, d / 2f), new Vector3(w, h, t), m.Plaster);
            Box("Wall_South", booth, new Vector3(0f, floor + h / 2f, -d / 2f), new Vector3(w, h, t), m.Plaster);
            // Front wall facing the inbound lane, with an open window at driver height
            Box("Wall_Front_Low", booth, new Vector3(w / 2f, floor + 0.5f, 0f), new Vector3(t, 1.0f, d), m.Plaster);
            Box("Wall_Front_Top", booth, new Vector3(w / 2f, floor + h - 0.25f, 0f), new Vector3(t, 0.5f, d), m.Plaster);
            Box("Window_Post_N", booth, new Vector3(w / 2f, floor + 1.55f, 1.35f), new Vector3(t, 1.1f, 0.3f), m.PaintedMetal);
            Box("Window_Post_S", booth, new Vector3(w / 2f, floor + 1.55f, -1.35f), new Vector3(t, 1.1f, 0.3f), m.PaintedMetal);
            Box("Roof_Slab", booth, new Vector3(0f, floor + h + 0.1f, 0f), new Vector3(w + 0.6f, 0.2f, d + 0.6f), m.PaintedMetal);

            // Interior: desk and warm glow
            Box("Desk", booth, new Vector3(0.6f, floor + 0.75f, 0f), new Vector3(0.6f, 0.06f, 1.6f), m.PaintedMetal);
            Box("Interior_GlowPanel", booth, new Vector3(-w / 2f + 0.09f, floor + 1.7f, 0f), new Vector3(0.02f, 0.5f, 1.2f), m.BoothGlow, castShadows: false);
            var lamp = new GameObject("BoothLight_Interior").AddComponent<Light>();
            lamp.transform.SetParent(booth, false);
            lamp.transform.localPosition = new Vector3(0f, floor + 2.3f, 0f);
            lamp.type = LightType.Point;
            lamp.color = Amber;
            lamp.intensity = 2.2f;
            lamp.range = 6f;
            lamp.shadows = LightShadows.None;
        }

        private static BarrierArm BuildBarrier(Transform parent, Mats m)
        {
            var root = new GameObject("BarrierArm").transform;
            root.SetParent(parent);
            root.position = new Vector3(4.6f, 0f, 3.2f);

            Box("Post", root, new Vector3(0f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 0.3f), m.PaintedMetal);

            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0f, 1.05f, 0f);

            const int segments = 9;
            const float segLen = 0.5f;
            for (int i = 0; i < segments; i++)
            {
                var mat = i % 2 == 0 ? m.BarrierRed : m.BarrierWhite;
                Box($"Arm_Seg_{i}", pivot, new Vector3(-(i + 0.5f) * segLen, 0f, 0f), new Vector3(segLen, 0.1f, 0.1f), mat);
            }
            Box("Counterweight", pivot, new Vector3(0.35f, 0f, 0f), new Vector3(0.5f, 0.22f, 0.22f), m.Concrete);

            var arm = root.gameObject.AddComponent<BarrierArm>();
            var so = new SerializedObject(arm);
            so.FindProperty("pivot").objectReferenceValue = pivot;
            so.FindProperty("openLocalEuler").vector3Value = new Vector3(0f, 0f, -80f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return arm;
        }

        private static void Floodlight(string name, Transform parent, Vector3 basePos, Vector3 aimAt, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.position = basePos;

            const float height = 8f;
            Cylinder("Pole", root, new Vector3(0f, height / 2f, 0f), new Vector3(0.28f, height / 2f, 0.28f), m.Concrete);
            Box("LampHead", root, new Vector3(0f, height + 0.1f, 0f), new Vector3(0.7f, 0.25f, 0.5f), m.PaintedMetal);
            Box("Bulb", root, new Vector3(0f, height - 0.04f, 0f), new Vector3(0.5f, 0.04f, 0.35f), m.Bulb, castShadows: false);

            var spot = new GameObject("Spot").AddComponent<Light>();
            spot.transform.SetParent(root, false);
            spot.transform.localPosition = new Vector3(0f, height - 0.1f, 0f);
            spot.transform.LookAt(aimAt);
            spot.type = LightType.Spot;
            spot.color = Amber;
            spot.intensity = 9f;
            spot.range = 28f;
            spot.spotAngle = 75f;
            spot.innerSpotAngle = 35f;
            spot.shadows = LightShadows.None;

            // Fake volumetric shaft: inverted cone from the lamp to the ground, fading downwards.
            Vector3 down = aimAt - spot.transform.position;
            float len = down.magnitude;
            float radius = Mathf.Tan(spot.spotAngle * 0.5f * Mathf.Deg2Rad) * len * 0.75f;
            var shaft = Cone("LightShaft", root, spot.transform.localPosition, new Vector3(radius, len, radius),
                Quaternion.FromToRotation(Vector3.up, -down.normalized), m.Shaft, false);
            shaft.transform.localPosition = spot.transform.localPosition + down;
        }

        // ---------------------------------------------------------------- atmosphere & story

        private static void BuildAtmosphere(Transform parent, Mats m)
        {
            var root = new GameObject("Atmosphere").transform;
            root.SetParent(parent);

            // Rain puddles on the asphalt catch the floodlights.
            var puddles = new[] { (1.2f, -6f, 2.6f, 1.6f), (2.9f, -11f, 1.8f, 1.1f), (-2.8f, -4f, 2.2f, 1.4f), (2.4f, 7f, 2.0f, 1.3f), (-5.6f, 9f, 3f, 1.5f), (3.2f, -19f, 2.4f, 1.0f) };
            for (int i = 0; i < puddles.Length; i++)
            {
                var (x, z, sx, sz) = puddles[i];
                var p = Cylinder($"Puddle_{i}", root, new Vector3(x, 0.013f, z), new Vector3(sx, 0.002f, sz), m.Puddle);
                p.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Mud tyre tracks: the forest smuggler track joins the road from the right shoulder.
            for (int t = 0; t < 2; t++)
            {
                float off = t * 1.5f;
                for (int i = 0; i < 7; i++)
                {
                    float k = i / 6f;
                    var pos = new Vector3(Mathf.Lerp(9.5f, LaneX - 0.75f, k) + off * (1f - k * 0.4f), 0.014f, Mathf.Lerp(-34f, -16f, k) + off * 0.3f);
                    var seg = Box($"MudTrack_{t}_{i}", root, pos, new Vector3(0.28f, 0.006f, 3.4f), m.MudCake, castShadows: false);
                    seg.transform.rotation = Quaternion.Euler(0f, -32f + k * 30f, 0f);
                }
            }

            // Wooden power-line poles with sagging wires along the right verge.
            const float poleX = 9f, poleH = 7.5f;
            Vector3? prev = null;
            for (int i = -5; i <= 5; i++)
            {
                var basePos = new Vector3(poleX + (i % 2) * 0.3f, 0f, i * 16f);
                var pole = Cylinder($"PowerPole_{i}", root, basePos + Vector3.up * poleH / 2f, new Vector3(0.24f, poleH / 2f, 0.24f), m.Wood);
                pole.transform.rotation = Quaternion.Euler(0f, 0f, (i % 3 - 1) * 2.5f);
                Box($"CrossArm_{i}", root, basePos + Vector3.up * (poleH - 0.3f), new Vector3(1.6f, 0.1f, 0.12f), m.Wood);
                var top = basePos + Vector3.up * (poleH - 0.2f);
                if (prev.HasValue)
                    for (int w = -1; w <= 1; w++)
                        Wire($"Wire_{i}_{w}", root, prev.Value + Vector3.right * w * 0.7f, top + Vector3.right * w * 0.7f, 0.9f, m.Wire);
                prev = top;
            }

            // Leaning concrete fence behind the outbound lane, with a gap someone drove through.
            for (int i = -14; i <= 14; i++)
            {
                if (i == 4 || i == 5) continue;
                var panel = Box($"Fence_{i}", root, new Vector3(-14f, 1f, i * 3.05f), new Vector3(0.15f, 2f, 3f), m.Concrete);
                panel.transform.rotation = Quaternion.Euler(Mathf.Sin(i * 1.7f) * 3f, 0f, Mathf.Cos(i * 2.3f) * 4f);
            }

            // No foreground trees: the HDRI's real tree line reads better than primitive cones.
        }

        private static void Wire(string name, Transform parent, Vector3 a, Vector3 b, float sag, Material mat)
        {
            Vector3 mid = (a + b) * 0.5f + Vector3.down * sag;
            WireSegment(name + "_a", parent, a, mid, mat);
            WireSegment(name + "_b", parent, mid, b, mat);
        }

        private static void WireSegment(string name, Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            var go = Box(name, parent, (a + b) * 0.5f, new Vector3(0.03f, 0.03f, Vector3.Distance(a, b)), mat, castShadows: false);
            go.transform.rotation = Quaternion.LookRotation(b - a);
        }

        private static void BuildStory(Transform parent, Mats m)
        {
            var root = new GameObject("Story_Details").transform;
            root.SetParent(parent);

            // Old-regime emblem on the booth, half painted over in fresh grey.
            var emblem = Cylinder("OldEmblem", root, new Vector3(-0.52f, 2.55f, -0.75f), new Vector3(0.44f, 0.01f, 0.44f), m.BarrierRed);
            emblem.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Box("OldEmblem_Star", root, new Vector3(-0.51f, 2.55f, -0.75f), new Vector3(0.01f, 0.15f, 0.15f), m.FlagOchre).transform.rotation = Quaternion.Euler(45f, 0f, 0f);
            Box("PaintOver_Patch", root, new Vector3(-0.498f, 2.54f, -0.62f), new Vector3(0.012f, 0.5f, 0.32f), m.PlasterFresh, castShadows: false);

            // New state flag beside the barrier.
            var flag = new GameObject("NewStateFlag").transform;
            flag.SetParent(root);
            flag.position = new Vector3(6.2f, 0f, 5.5f);
            Cylinder("FlagPole", flag, new Vector3(0f, 3.5f, 0f), new Vector3(0.09f, 3.5f, 0.09f), m.PaintedMetal);
            var cloth = new GameObject("Cloth").transform;
            cloth.SetParent(flag, false);
            cloth.localPosition = new Vector3(0f, 6.3f, 0f);
            cloth.localRotation = Quaternion.Euler(0f, 25f, 0f);
            Box("Stripe_Teal", cloth, new Vector3(0f, 0.3f, -0.85f), new Vector3(0.02f, 0.3f, 1.6f), m.FlagTeal, castShadows: false);
            Box("Stripe_White", cloth, new Vector3(0f, 0f, -0.85f), new Vector3(0.02f, 0.3f, 1.6f), m.BarrierWhite, castShadows: false);
            Box("Stripe_Ochre", cloth, new Vector3(0f, -0.3f, -0.85f), new Vector3(0.02f, 0.3f, 1.6f), m.FlagOchre, castShadows: false);

            // Entry sign: the old-regime Cyrillic stencil faces the booth. The legacy text shader ignores depth, so only one face carries text.
            var sign = new GameObject("Sign_CustomsControl").transform;
            sign.SetParent(root);
            sign.position = new Vector3(6.2f, 0f, -15f);
            Box("Post_L", sign, new Vector3(-1.3f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.1f), m.PaintedMetal);
            Box("Post_R", sign, new Vector3(1.3f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.1f), m.PaintedMetal);
            Box("Board", sign, new Vector3(0f, 2.3f, 0f), new Vector3(3f, 1.2f, 0.05f), m.PaintedMetal);
            SignText("Text_Back", sign, new Vector3(0f, 2.3f, 0.04f), Quaternion.Euler(0f, 180f, 0f), "ПОГРАНИЧНЫЙ\nКОНТРОЛЬ", new Color(0.3f, 0.28f, 0.24f));
        }

        private static void SignText(string name, Transform parent, Vector3 localPos, Quaternion rot, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        private static void BuildRain(Transform camera, Mats m)
        {
            var go = new GameObject("Drizzle");
            go.transform.SetParent(camera, false);
            go.transform.localPosition = new Vector3(0f, 6f, 7f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.9f;
            main.startSpeed = 0f;
            main.startSize = 0.02f;
            main.maxParticles = 450;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = Color.white;
            var emission = ps.emission;
            emission.rateOverTime = 420f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 0.1f, 18f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-13f);
            vel.z = new ParticleSystem.MinMaxCurve(0.5f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1f;
            r.sharedMaterial = m.Rain;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildWatchtower(Transform parent, Vector3 pos, Mats m)
        {
            var root = new GameObject("Watchtower_Abandoned").transform;
            root.SetParent(parent);
            root.position = pos;
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box($"Leg_{x}_{z}", root, new Vector3(x * 1.1f, 3f, z * 1.1f), new Vector3(0.18f, 6f, 0.18f), m.PaintedMetal);
            Box("Cabin", root, new Vector3(0f, 7f, 0f), new Vector3(3f, 2f, 3f), m.Plaster);
            Box("Roof", root, new Vector3(0f, 8.15f, 0f), new Vector3(3.6f, 0.3f, 3.6f), m.PaintedMetal);
        }

        // ---------------------------------------------------------------- paths & camera

        private static void BuildPathsAndCamera(Transform parent, out Transform[] arrive, out Transform[] letIn, out Transform[] turnBack)
        {
            arrive = Path(parent, "Waypoints_Arrive", new[]
            {
                ("P0_Spawn", new Vector3(LaneX, 0f, -90f)),
                ("P1_Approach", new Vector3(LaneX, 0f, -25f)),
                ("P2_BoothStop", new Vector3(LaneX, 0f, 0.3f)),
            });
            letIn = Path(parent, "Waypoints_LetIn", new[]
            {
                ("P0_PastGate", new Vector3(LaneX, 0f, 12f)),
                ("P1_Despawn", new Vector3(LaneX, 0f, 90f)),
            });
            turnBack = Path(parent, "Waypoints_TurnBack", new[]
            {
                ("P0_Reverse", new Vector3(0.6f, 0f, -8f)),
                ("P1_UTurn", new Vector3(-5.5f, 0f, -14f)),
                ("P2_Despawn", new Vector3(-5.5f, 0f, -90f)),
            });

            var anchorsRoot = new GameObject("CameraAnchors").transform;
            anchorsRoot.SetParent(parent);
            var booth = Anchor(anchorsRoot, "BoothOverview", new Vector3(-0.8f, 1.72f, 0.6f), new Vector3(LaneX + 7f, 1.0f, -8f));
            var window = Anchor(anchorsRoot, "DriverWindow", new Vector3(-0.3f, 1.45f, 0.2f), new Vector3(LaneX - 0.5f, 1.15f, 0.4f));
            var hood = Anchor(anchorsRoot, "Hood", new Vector3(LaneX, 2.3f, 5f), new Vector3(LaneX, 0.8f, 2.1f));
            var trunk = Anchor(anchorsRoot, "Trunk", new Vector3(LaneX, 2.1f, -4.6f), new Vector3(LaneX, 0.8f, -1.6f));
            var cargo = Anchor(anchorsRoot, "CargoBay", new Vector3(LaneX + 3f, 2.6f, -2.4f), new Vector3(LaneX, 1.0f, 0.3f));

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(parent);
            camGo.transform.SetPositionAndRotation(booth.position, booth.rotation);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 250f;
            cam.fieldOfView = 55f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            var rig = camGo.AddComponent<InspectionCameraRig>();
            var so = new SerializedObject(rig);
            so.FindProperty("boothAnchor").objectReferenceValue = booth;
            so.FindProperty("driverWindowAnchor").objectReferenceValue = window;
            so.FindProperty("hoodAnchor").objectReferenceValue = hood;
            so.FindProperty("trunkAnchor").objectReferenceValue = trunk;
            so.FindProperty("cargoBayAnchor").objectReferenceValue = cargo;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform[] Path(Transform parent, string name, (string, Vector3)[] points)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            var result = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var p = new GameObject(points[i].Item1).transform;
                p.SetParent(root);
                p.position = points[i].Item2;
                result[i] = p;
            }
            return result;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 pos, Vector3 lookAt)
        {
            var a = new GameObject(name).transform;
            a.SetParent(parent);
            a.position = pos;
            a.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
            return a;
        }

        // ---------------------------------------------------------------- placeholder vehicle

        private static GameObject BuildPlaceholderCar(Mats m)
        {
            var root = new GameObject("PlaceholderCar");
            Box("Body", root.transform, new Vector3(0f, 0.68f, 0f), new Vector3(1.72f, 0.62f, 4.2f), m.CarBody, keepCollider: true);
            Box("Cabin", root.transform, new Vector3(0f, 1.27f, -0.25f), new Vector3(1.56f, 0.56f, 2.1f), m.CarBody);
            Box("Windscreen", root.transform, new Vector3(0f, 1.27f, 0.81f), new Vector3(1.44f, 0.48f, 0.02f), m.CarGlass);
            Box("Window_L", root.transform, new Vector3(-0.785f, 1.29f, -0.25f), new Vector3(0.02f, 0.4f, 1.8f), m.CarGlass);
            Box("Window_R", root.transform, new Vector3(0.785f, 1.29f, -0.25f), new Vector3(0.02f, 0.4f, 1.8f), m.CarGlass);

            var wheels = new Transform[4];
            int w = 0;
            for (int side = -1; side <= 1; side += 2)
            for (int end = -1; end <= 1; end += 2)
            {
                var pivot = new GameObject($"Wheel_{(side < 0 ? "L" : "R")}{(end > 0 ? "F" : "B")}").transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(side * 0.8f, 0.33f, end * 1.35f);
                var tyre = Cylinder("Tyre", pivot, Vector3.zero, new Vector3(0.66f, 0.11f, 0.66f), m.Rubber);
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheels[w++] = pivot;
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Box($"Headlight_{side}", root.transform, new Vector3(side * 0.6f, 0.72f, 2.1f), new Vector3(0.3f, 0.16f, 0.03f), m.Headlight, castShadows: false);
                var beam = new GameObject($"HeadlightBeam_{side}").AddComponent<Light>();
                beam.transform.SetParent(root.transform, false);
                beam.transform.localPosition = new Vector3(side * 0.6f, 0.72f, 2.2f);
                beam.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                beam.type = LightType.Spot;
                beam.color = new Color(1f, 0.93f, 0.8f);
                beam.intensity = 5f;
                beam.range = 22f;
                beam.spotAngle = 55f;
                beam.shadows = LightShadows.None;
            }

            // Mud layer on the lower panels: toggled per spawn by VehicleAppearance (smuggler-track clue).
            var mud = new GameObject("MudLayer").transform;
            mud.SetParent(root.transform, false);
            Box("Mud_L", mud, new Vector3(-0.865f, 0.55f, 0f), new Vector3(0.02f, 0.36f, 4.0f), m.MudCake, castShadows: false);
            Box("Mud_R", mud, new Vector3(0.865f, 0.55f, 0f), new Vector3(0.02f, 0.36f, 4.0f), m.MudCake, castShadows: false);
            Box("Mud_Rear", mud, new Vector3(0f, 0.55f, -2.105f), new Vector3(1.6f, 0.3f, 0.02f), m.MudCake, castShadows: false);

            var look = root.AddComponent<VehicleAppearance>();
            var lookSo = new SerializedObject(look);
            SetArray(lookSo.FindProperty("paintedRenderers"), new Object[]
            {
                root.transform.Find("Body").GetComponent<Renderer>(),
                root.transform.Find("Cabin").GetComponent<Renderer>(),
            });
            lookSo.FindProperty("mudLayer").objectReferenceValue = mud.gameObject;
            lookSo.ApplyModifiedPropertiesWithoutUndo();

            var mover = root.AddComponent<VehiclePathMover>();
            var so = new SerializedObject(mover);
            SetArray(so.FindProperty("wheelMeshes"), wheels);
            so.FindProperty("wheelRadius").floatValue = 0.33f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat,
            float uvTile = 0f, Vector2? tiling = null, bool castShadows = true, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            Finish(go, mat, uvTile, tiling, castShadows, keepCollider);
            return go;
        }

        private static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Finish(go, mat, 0f, null, true, false);
            return go;
        }

        private static void Finish(GameObject go, Material mat, float uvTile, Vector2? tiling, bool castShadows, bool keepCollider)
        {
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

            // Large surfaces get per-object tiling through a property block so materials stay shared.
            Vector2 tile = tiling ?? (uvTile > 0f ? new Vector2(uvTile, uvTile) : Vector2.zero);
            if (tile != Vector2.zero)
            {
                var block = new MaterialPropertyBlock();
                block.SetVector("_BaseMap_ST", new Vector4(tile.x, tile.y, 0f, 0f));
                r.SetPropertyBlock(block);
            }

            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (go.transform.parent != null && go.GetComponentInParent<VehiclePathMover>() == null && go.transform.root.name != "PlaceholderCar")
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
        }

        private static void SetArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
