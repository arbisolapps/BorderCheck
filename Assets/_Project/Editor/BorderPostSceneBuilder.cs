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
        private const string SkyboxPath = MatRoot + "/Sky_OvercastDusk.mat";
        // Overcast meadow with a bare birch tree line; darkened and tinted blue it reads as rainy dusk.
        private const string HdriPath = Root + "/Art/HDRI/hausdorf_meadow_2k.hdr";

        // Visual bible palette
        private static readonly Color Amber = Hex("#FFAE52");
        private static readonly Color FogColor = Hex("#465264");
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
            PolyHavenProps.Prepare();
            PostDressing.Prepare();
            BuildingKit.Prepare();
            var mats = CreateMaterials();
            var placeholderCar = BuildPlaceholderCar(mats);
            var vehicles = VehiclePrefabs.BuildAll();
            var volumeProfile = CreateVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var managers = new GameObject("--- MANAGERS ---");
            var lighting = new GameObject("--- LIGHTING & ATMOSPHERE ---");
            var environment = new GameObject("--- ENVIRONMENT ---");
            var paths = new GameObject("--- PATHS & CAMERAS ---");

            new GameObject("AppBootstrap", typeof(AppBootstrap)).transform.SetParent(managers.transform);
            new GameObject("DeviceQuality", typeof(DeviceQuality)).transform.SetParent(managers.transform);

            BuildLighting(lighting.transform, volumeProfile);
            BuildEnvironment(environment.transform, mats, out var barrier);
            BuildParkedVehicles(environment.transform, vehicles);
            BuildCompound(environment.transform);
            BuildPathsAndCamera(paths.transform, out var arrive, out var letIn, out var turnBack);

            var queue = new GameObject("VehicleQueueController").AddComponent<VehicleQueueController>();
            queue.transform.SetParent(managers.transform);
            var so = new SerializedObject(queue);
            SetArray(so.FindProperty("vehiclePrefabs"), QueuePrefabs(vehicles, placeholderCar));
            SetArray(so.FindProperty("arrivePath"), arrive);
            SetArray(so.FindProperty("letInPath"), letIn);
            SetArray(so.FindProperty("turnBackPath"), turnBack);
            so.FindProperty("barrier").objectReferenceValue = barrier;
            so.FindProperty("autoDemoLoop").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            var cam = Object.FindAnyObjectByType<InspectionCameraRig>();
            var rain = BuildRain(cam.transform, mats);
            var weather = new GameObject("Weather").AddComponent<WeatherController>();
            weather.transform.SetParent(managers.transform);
            var weatherSo = new SerializedObject(weather);
            weatherSo.FindProperty("rain").objectReferenceValue = rain;
            weatherSo.ApplyModifiedPropertiesWithoutUndo();
            var showcase = new GameObject("Milestone1Showcase", typeof(Showcase.FpsOverlay)).AddComponent<Showcase.Milestone1Showcase>();
            showcase.transform.SetParent(managers.transform);
            var showSo = new SerializedObject(showcase);
            showSo.FindProperty("queue").objectReferenceValue = queue;
            showSo.FindProperty("cameraRig").objectReferenceValue = cam;
            showSo.ApplyModifiedPropertiesWithoutUndo();

            var creditsScreen = new GameObject("CreditsScreen").AddComponent<UI.CreditsScreen>();
            creditsScreen.transform.SetParent(managers.transform);
            var creditsSo = new SerializedObject(creditsScreen);
            creditsSo.FindProperty("credits").objectReferenceValue = CreditsImporter.Build();
            creditsSo.ApplyModifiedPropertiesWithoutUndo();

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

                bool isNormal = path.EndsWith("_NormalGL.jpg") || path.EndsWith("_Normal.png");
                bool isGenerated = path.Contains("/Generated/");
                bool isColor = path.EndsWith("_Color.jpg") || isGenerated;
                bool changed = false;

                // Road layout textures span a whole 11.5 m x 20 m tile, so they keep 2048 along the road.
                int maxSize = path.Contains("RoadMacro") ? 2048 : 1024;
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; changed = true; }
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (!isNormal && ti.sRGBTexture != isColor) { ti.sRGBTexture = isColor; changed = true; }
                if (isGenerated)
                {
                    // Signs are clamped; stripes and the fence mesh tile.
                    bool tiles = ContainsAny(path, "HazardStripes", "ChainLink", "Bark", "Corrugated", "Rust", "Cracks", "AsphaltDetail");
                    var wrap = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
                    bool cutout = ContainsAny(path, "StopSign", "ChainLink", "Leaves", "Grass", "Notices", "Mural", "Cracks");
                    if (cutout && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                }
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
            public Material Concrete, ConcreteDark, PaintedMetal, Plaster, Gravel, Mud,
                BarrierRed, BarrierWhite, LinePaint, BoothGlow, Rubber, CarBody, CarGlass, Headlight,
                Wood, Wire, PlasterFresh, FlagTeal, FlagOchre, MudCake, Rain,
                Hazard, BoothPlate, StopSign, ChainLink, WindowGlass, ShaftCool, SearchLens, SignBorder,
                Rust, Corrugated, KioskSignA, KioskSignB, Notices, Mural;
        }

        private static Mats CreateMaterials()
        {
            return new Mats
            {
                Concrete = Lit("M_Concrete_Weathered", "Concrete049", Color.white, 0.18f),
                ConcreteDark = Lit("M_Concrete_Kerb", "Concrete034", new Color(0.75f, 0.75f, 0.75f), 0.2f),
                PaintedMetal = Lit("M_PaintedMetal_SovietGreen", "PaintedMetal006", SovietGreen, 0.3f),
                Plaster = Lit("M_Plaster_Peeling", "PaintedPlaster017", new Color(0.78f, 0.8f, 0.74f), 0.12f),
                Gravel = Lit("M_Gravel_Shoulder", "Gravel043", Color.white * 0.6f, 0.25f),
                Mud = Lit("M_Ground_Mud", "Ground109", Color.white * 0.5f, 0.35f),
                BarrierRed = Flat("M_Barrier_Red", BarrierRed, 0.35f),
                BarrierWhite = Flat("M_Barrier_White", BarrierWhite, 0.35f),
                LinePaint = Flat("M_Road_LinePaint", new Color(0.82f, 0.8f, 0.72f), 0.45f),
                BoothGlow = Emissive("M_Booth_InteriorGlow", new Color(0.25f, 0.18f, 0.1f), Amber * 1.6f),
                Rubber = Flat("M_Rubber_Tyre", new Color(0.06f, 0.06f, 0.06f), 0.15f),
                CarBody = Flat("M_Car_FadedPaint", Hex("#4E6378"), 0.45f),
                CarGlass = Flat("M_Car_Glass", new Color(0.05f, 0.07f, 0.09f), 0.92f),
                Headlight = Emissive("M_Car_Headlight", Color.white, new Color(1f, 0.92f, 0.75f) * 3f),
                Wood = Flat("M_Wood_TarredPole", Hex("#3B2E24"), 0.2f),
                Wire = Flat("M_Wire", new Color(0.04f, 0.04f, 0.04f), 0.3f),
                PlasterFresh = Flat("M_Plaster_FreshPaintOver", Hex("#A9B0A3"), 0.1f),
                FlagTeal = Flat("M_Flag_Teal", Hex("#2E6E6A"), 0.15f),
                FlagOchre = Flat("M_Flag_Ochre", Hex("#C08A2E"), 0.15f),
                MudCake = Lit("M_Mud_Caked", "Ground109", new Color(0.45f, 0.36f, 0.27f), 0.3f),
                Rain = Transparent("M_Rain", "Universal Render Pipeline/Particles/Unlit", new Color(0.66f, 0.7f, 0.78f, 0.16f), null),
                Hazard = Tex("M_HazardStripes", "T_HazardStripes", Color.white, 0.3f),
                BoothPlate = Tex("M_Sign_BoothPlate", "T_BoothPlate", Color.white, 0.6f),
                StopSign = Tex("M_Sign_Stop", "T_StopSign", Color.white, 0.45f, alphaClip: true),
                ChainLink = Tex("M_ChainLink", "T_ChainLink", Color.white, 0.45f, alphaClip: true, doubleSided: true),
                WindowGlass = PolyHavenProps.Glass(),
                ShaftCool = Transparent("M_LightShaft_Cool", "Universal Render Pipeline/Unlit", new Color(0.7f, 0.8f, 1f, 0.05f), ShaftGradient()),
                SignBorder = Tex("M_Sign_BorderControl", "T_Sign_BorderControl", Color.white, 0.5f),
                Rust = Tex("M_RustMetal", "Vibe/T_RustMetal", Color.white, 0.25f),
                Corrugated = Tex("M_CorrugatedMetal", "Vibe/T_CorrugatedMetal", Color.white, 0.45f, normal: "Vibe/T_CorrugatedMetal_Normal"),
                KioskSignA = Tex("M_KioskSign_A", "Vibe/T_KioskSign_A", Color.white, 0.2f),
                KioskSignB = Tex("M_KioskSign_B", "Vibe/T_KioskSign_B", Color.white, 0.2f),
                Notices = Tex("M_WindowNotices", "Vibe/T_WindowNotices", Color.white, 0.1f, alphaClip: true),
                Mural = Tex("M_BoothMural", "Vibe/T_BoothMural", Color.white, 0.3f, alphaClip: true),
                SearchLens = Emissive("M_Searchlight_Lens", Color.white, new Color(0.85f, 0.9f, 1f) * 6f),
            };
        }

        /// <summary>Lit material using one of the generated textures (signs, stripes, fence mesh).</summary>
        private static Material Tex(string name, string file, Color tint, float smoothness, bool alphaClip = false, bool doubleSided = false,
            string normal = null)
        {
            var m = GetOrCreateMaterial(name);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/Generated/{file}.png"));
            var bump = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/Generated/{normal}.png") : null;
            m.SetTexture("_BumpMap", bump);
            SetKeyword(m, "_NORMALMAP", bump != null);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            SetKeyword(m, "_ALPHATEST_ON", alphaClip);
            m.SetOverrideTag("RenderType", alphaClip ? "TransparentCutout" : "Opaque");
            m.renderQueue = alphaClip ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.doubleSidedGI = doubleSided;
            EditorUtility.SetDirty(m);
            return m;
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
            // URP keeps _EMISSION on only when RealtimeDirectEmission is set; without it material validation strips the glow.
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            EditorUtility.SetDirty(m);
            return m;
        }

/// <summary>
        /// Road tile material: the generated layout (colour, smoothness in alpha, normal) mapped once per tile,
        /// with Asphalt025C as a x2 detail layer repeating every 4 m.
        /// </summary>
        private static Material RoadMaterial(string variant)
        {
            var m = GetOrCreateMaterial($"M_Road_{variant}");
            string dir = $"{TexRoot}/Generated/Road";
            var macro = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_RoadMacro_{variant}.png");
            var macroNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_RoadMacro_{variant}_Normal.png");
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/T_AsphaltDetail.png");
            var detailNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/Asphalt025C/Asphalt025C_1K-JPG_NormalGL.jpg");

            m.SetTexture("_BaseMap", macro);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            SetKeyword(m, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", true);
            m.SetTexture("_BumpMap", macroNormal);
            m.SetFloat("_BumpScale", 1f);
            SetKeyword(m, "_NORMALMAP", true);
            m.SetTexture("_OcclusionMap", null);
            SetKeyword(m, "_OCCLUSIONMAP", false);

            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(3f, 5f));
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.SetTexture("_DetailNormalMap", detailNormal);
            m.SetFloat("_DetailNormalMapScale", 0.8f);
            SetKeyword(m, "_DETAIL_MULX2", true);
            SetKeyword(m, "_DETAIL_SCALED", false);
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
            grade.postExposure.Override(0.3f);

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
            moon.intensity = 0.95f;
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
            sky.SetFloat("_Exposure", 0.55f);
            sky.SetColor("_Tint", new Color(0.6f, 0.66f, 0.78f));
            sky.SetFloat("_Mapping", 1f);
            sky.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.reflectionIntensity = 0.45f; // wet asphalt otherwise mirrors the bright horizon like snow
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.014f; // lighter, denser-looking mist reads as rain haze, not night

            var volumeGo = new GameObject("GlobalVolume");
            volumeGo.transform.SetParent(parent);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- environment

        private static void BuildEnvironment(Transform parent, Mats m, out BarrierArm barrier)
        {
            // Ground and road (road spans x -7.5..4: outbound lane, booth island, inbound lane).
            // Stacked ground layers keep at least 1 cm between their tops (mud -0.01, gravel 0.0, asphalt 0.01),
            // or they z-fight and blink on mobile depth buffers.
            // Ground surfaces are cut into 20 m tiles: mobile URP lights each object with at most four extra lights,
            // so one huge road or ground object keeps swapping which lamps light it and whole light pools blink.
            const float tile = 20f;
            var ground = new GameObject("Ground_Tiles").transform;
            ground.SetParent(parent);
            for (int ix = -5; ix <= 5; ix++)
            for (int iz = -5; iz <= 5; iz++)
                Box($"Ground_Mud_{ix}_{iz}", ground, new Vector3(ix * tile, -0.06f, iz * tile), new Vector3(tile, 0.1f, tile), m.Mud, 5f);
            // Road tiles: a painted layout texture per tile (ruts, patches, sealed cracks, puddles, faded dashes)
            // with the asphalt photo texture as a fine detail layer. Three layouts are mixed so no repeat shows.
            var roadMats = new[] { RoadMaterial("A"), RoadMaterial("B"), RoadMaterial("C") };
            for (int iz = -5; iz < 5; iz++)
            {
                float z = (iz + 0.5f) * tile;
                var road = Quad($"Road_WetAsphalt_{iz}", ground, new Vector3(-1.75f, 0.01f, z), new Vector2(11.5f, tile), 0f, roadMats[((iz * 7) % 3 + 3) % 3]);
                road.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Box($"Shoulder_Gravel_R_{iz}", ground, new Vector3(6.5f, -0.01f, z), new Vector3(5f, 0.02f, tile), m.Gravel, 0f, new Vector2(1.5f, 5f));
                Box($"Shoulder_Gravel_L_{iz}", ground, new Vector3(-10f, -0.01f, z), new Vector3(5f, 0.02f, tile), m.Gravel, 0f, new Vector2(1.5f, 5f));
            }

            // Stop line in front of the booth (the faded centre dashes are painted into the road layout).
            Box("Line_Stop", parent, new Vector3(LaneX, 0.012f, 2.7f), new Vector3(3.6f, 0.005f, 0.35f), m.LinePaint);
            Box("SpeedBump", parent, new Vector3(LaneX, 0.025f, -4.5f), new Vector3(3.6f, 0.05f, 0.45f), m.Hazard, tiling: new Vector2(7f, 1f));

            BuildBooth(parent, m);
            barrier = BuildBarrier(parent, m);
            BuildStreetLamps(parent);

            BuildApproach(parent);
            BuildKioskAndImpound(parent, m);
            BuildWatchtower(parent, new Vector3(-17f, 0f, 22f), m);

            BuildAtmosphere(parent, m);
            BuildLandscape(parent, m);
            BuildStory(parent, m);
            BuildReflectionProbe(parent);
        }

        /// <summary>
        /// Soviet concrete street lamps. Only the booth lamp reaches the car at the booth, which keeps every object
        /// within the mobile limit of four extra lights (booth lamp, booth interior, two headlights).
        /// </summary>
        private static void BuildStreetLamps(Transform parent)
        {
            var root = new GameObject("StreetLamps").transform;
            root.SetParent(parent);
            var lamps = new[]
            {
                ("Lamp_Booth", new Vector3(4.9f, 0f, -1.6f), -90f, 16f),
                ("Lamp_Approach", new Vector3(4.9f, 0f, -18f), -90f, 13f),
                ("Lamp_Exit", new Vector3(4.9f, 0f, 17f), -90f, 13f),
                ("Lamp_Outbound", new Vector3(-8.8f, 0f, -15f), 90f, 13f),
            };
            foreach (var (name, pos, yaw, range) in lamps)
            {
                var lamp = PostDressing.StreetLamp(root, pos, yaw);
                lamp.name = name;
                foreach (var l in lamp.GetComponentsInChildren<Light>(true)) l.range = range;
            }
        }

        /// <summary>Birch forest, distant pylons, razor wire, anti-tank hedgehogs and weeds.</summary>
        private static void BuildLandscape(Transform parent, Mats m)
        {
            var root = new GameObject("Landscape").transform;
            root.SetParent(parent);

            var woods = new GameObject("Birches").transform;
            woods.SetParent(root);
            // Groves stay clear of the road (x -7.5..4) and the watchtower (x -18..-16, z 21..23).
            PostDressing.BirchGrove(woods, new Vector3(-32f, 0f, 0f), new Vector2(24f, 120f), 70, 11);
            PostDressing.BirchGrove(woods, new Vector3(34f, 0f, 10f), new Vector2(20f, 100f), 50, 23);
            PostDressing.BirchGrove(woods, new Vector3(-24f, 0f, 50f), new Vector2(14f, 20f), 18, 37);
            // A few strays close to the post break up the tree line.
            PostDressing.Birch(woods, new Vector3(-11f, 0f, -27f), 10.5f, 41);
            PostDressing.Birch(woods, new Vector3(-10.4f, 0f, -24.6f), 8.2f, 42);
            PostDressing.Birch(woods, new Vector3(9.6f, 0f, 7.5f), 11.5f, 43);
            PostDressing.Birch(woods, new Vector3(23f, 0f, -18f), 9f, 44);

            var power = new GameObject("Pylons").transform;
            power.SetParent(root);
            PostDressing.PylonLine(power, new Vector3(-80f, 0f, 75f), new Vector3(80f, 0f, 58f), 4);
            PostDressing.PylonLine(power, new Vector3(52f, 0f, -90f), new Vector3(58f, 0f, 95f), 5);

            var defence = new GameObject("Defences").transform;
            defence.SetParent(root);
            PostDressing.RazorWireCoil(defence, new Vector3(6f, 0f, -44f), new Vector3(6f, 0f, -27f));
            PostDressing.RazorWireCoil(defence, new Vector3(11.6f, 0f, -16.5f), new Vector3(20.4f, 0f, -16.5f));
            PostDressing.RazorWireCoil(defence, new Vector3(-13.4f, 0f, -40f), new Vector3(-13.4f, 0f, 10f));
            PostDressing.RazorWireCoil(defence, new Vector3(-13.4f, 0f, 18f), new Vector3(-13.4f, 0f, 44f));
            PostDressing.Hedgehog(defence, new Vector3(7f, 0f, -24f), 20f);
            PostDressing.Hedgehog(defence, new Vector3(8.4f, 0f, -29.5f), 65f);
            PostDressing.Hedgehog(defence, new Vector3(-9.6f, 0f, -9f), 10f);
            PostDressing.Hedgehog(defence, new Vector3(-10.2f, 0f, -20f), 48f);
            PostDressing.Hedgehog(defence, new Vector3(6.6f, 0f, 9f), 33f);

            // Weeds are cosmetic overdraw: off on low-end devices.
            var weeds = new GameObject("Weeds").transform;
            weeds.SetParent(root);
            weeds.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            PostDressing.GrassPatch(weeds, new Vector3(6.4f, 0f, -12f), new Vector2(2.2f, 40f), 70, 101);
            PostDressing.GrassPatch(weeds, new Vector3(6.4f, 0f, 22f), new Vector2(2.2f, 26f), 45, 102);
            PostDressing.GrassPatch(weeds, new Vector3(-9.2f, 0f, 0f), new Vector2(2.6f, 60f), 90, 103);
            PostDressing.GrassPatch(weeds, new Vector3(-3.6f, 0f, -2f), new Vector2(0.5f, 9f), 18, 104);
            PostDressing.GrassPatch(weeds, new Vector3(16f, 0f, -10f), new Vector2(8f, 12f), 50, 105);
            PostDressing.GrassPatch(weeds, new Vector3(-12f, 0f, -26f), new Vector2(4f, 6f), 24, 106);
            // Sparse field grass so the open ground between road and birch belts is not a flat mud plane.
            PostDressing.GrassPatch(weeds, new Vector3(-17f, 0f, -20f), new Vector2(6f, 50f), 160, 107);
            PostDressing.GrassPatch(weeds, new Vector3(-17f, 0f, 30f), new Vector2(6f, 40f), 120, 108);
            PostDressing.GrassPatch(weeds, new Vector3(11.5f, 0f, -42f), new Vector2(5f, 30f), 90, 109);
            PostDressing.GrassPatch(weeds, new Vector3(12f, 0f, 45f), new Vector2(6f, 16f), 60, 110);
            PostDressing.GrassPatch(weeds, new Vector3(-10f, 0f, -62f), new Vector2(5f, 40f), 100, 111);
            PostDressing.GrassPatch(weeds, new Vector3(8f, 0f, -70f), new Vector2(5f, 40f), 100, 112);
        }

        /// <summary>One realtime probe rendered once at startup, so puddles and wet asphalt reflect the lamps.</summary>
        private static void BuildReflectionProbe(Transform parent)
        {
            var probe = new GameObject("ReflectionProbe_Post").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(parent);
            probe.transform.position = new Vector3(1f, 1.6f, 0f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(44f, 14f, 90f);
            probe.boxProjection = false;
            probe.hdr = true;
            probe.shadowDistance = 0f;
            probe.intensity = 0.5f; // the overcast sky is bright at the horizon; full strength washes the wet ground out
        }

        /// <summary>Staggered concrete barriers on the approach make arriving cars weave and slow down.</summary>
        private static void BuildApproach(Transform parent)
        {
            var root = new GameObject("Approach_Chicane").transform;
            root.SetParent(parent);
            var spots = new[] { (0.1f, -20f, 92f), (4.0f, -25.5f, 86f), (0.2f, -31f, 95f), (3.9f, -36.5f, 88f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var (x, z, yaw) = spots[i];
                PolyHavenProps.Place("concrete_road_barrier_02", root, new Vector3(x, 0f, z), yaw, name: $"RoadBarrier_{i}");
            }
            // A spare barrier shoved onto the verge after someone clipped it.
            PolyHavenProps.Place("concrete_road_barrier_02", root, new Vector3(6.7f, 0f, -19.5f), 23f, name: "RoadBarrier_Spare");
        }

        /// <summary>Shuttered exchange kiosk on the right verge and the fenced impound lot behind it.</summary>
        private static void BuildKioskAndImpound(Transform parent, Mats m)
        {
            var root = new GameObject("Kiosk_And_Impound").transform;
            root.SetParent(parent);

            // Corrugated kiosk shack selling cigarettes and vodka to the queue; its counter faces the road (-X).
            var kiosk = new GameObject("Kiosk").transform;
            kiosk.SetParent(root);
            kiosk.position = new Vector3(10.2f, 0f, -11f);
            var ribs = new Vector2(3f, 1f);
            Box("Wall_Back", kiosk, new Vector3(1.2f, 1.3f, 0f), new Vector3(0.08f, 2.6f, 3.4f), m.Corrugated, tiling: ribs);
            Box("Wall_N", kiosk, new Vector3(0f, 1.3f, 1.7f), new Vector3(2.4f, 2.6f, 0.08f), m.Corrugated, tiling: new Vector2(2f, 1f));
            Box("Wall_S", kiosk, new Vector3(0f, 1.3f, -1.7f), new Vector3(2.4f, 2.6f, 0.08f), m.Corrugated, tiling: new Vector2(2f, 1f));
            Box("Front_Low", kiosk, new Vector3(-1.2f, 0.5f, 0f), new Vector3(0.08f, 1.0f, 3.4f), m.Corrugated, tiling: ribs);
            Box("Front_Top", kiosk, new Vector3(-1.2f, 2.225f, 0f), new Vector3(0.08f, 0.75f, 3.4f), m.Corrugated, tiling: ribs);
            Box("Front_PierN", kiosk, new Vector3(-1.2f, 1.425f, 1.4f), new Vector3(0.08f, 0.85f, 0.6f), m.Corrugated);
            Box("Front_PierS", kiosk, new Vector3(-1.2f, 1.425f, -1.4f), new Vector3(0.08f, 0.85f, 0.6f), m.Corrugated);
            Box("Counter", kiosk, new Vector3(-1.32f, 1.0f, 0f), new Vector3(0.34f, 0.05f, 2.3f), m.Wood);
            Box("Interior_Glow", kiosk, new Vector3(1.12f, 1.45f, 0f), new Vector3(0.02f, 0.8f, 2.4f), m.BoothGlow, castShadows: false);
            for (int i = 0; i < 2; i++)
                Box($"Shelf_{i}", kiosk, new Vector3(1.0f, 1.2f + i * 0.4f, 0f), new Vector3(0.25f, 0.03f, 2.4f), m.Wood, castShadows: false);
            // Roof slopes down toward the counter; a rusty awning sheds rain over it.
            Box("Roof", kiosk, new Vector3(-0.05f, 2.72f, 0f), new Vector3(2.9f, 0.05f, 3.8f), m.Corrugated, tiling: new Vector2(1f, 4f))
                .transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
            Box("Awning", kiosk, new Vector3(-1.72f, 1.98f, 0f), new Vector3(1.0f, 0.04f, 2.7f), m.Rust)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 16f);
            Box("SignBoard", kiosk, new Vector3(-1.25f, 2.95f, 0f), new Vector3(0.05f, 0.8f, 2.6f), m.Wood);
            Quad("Sign_CigarettesVodka", kiosk, new Vector3(-1.28f, 2.95f, 0f), new Vector2(2.56f, 0.78f), 90f, m.KioskSignA);
            Quad("Sign_Handwritten", kiosk, new Vector3(-1.245f, 0.62f, 0.95f), new Vector2(0.6f, 0.6f), 90f, m.KioskSignB);
            var glow = new GameObject("KioskLight").AddComponent<Light>();
            glow.transform.SetParent(kiosk, false);
            glow.transform.localPosition = new Vector3(0.1f, 2.1f, 0f);
            glow.type = LightType.Point;
            glow.color = Amber;
            glow.intensity = 1.6f;
            glow.range = 4f; // the inbound lane is 7 m away, so passing cars never pay for this light
            glow.shadows = LightShadows.None;
            glow.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            PolyHavenProps.Place("wooden_crate_01", kiosk, kiosk.TransformPoint(new Vector3(-1.75f, 0f, -1.45f)), 12f, name: "Crate_Front");
            PolyHavenProps.Place("wooden_crate_01", kiosk, kiosk.TransformPoint(new Vector3(-1.7f, 0f, -2.15f)), -20f, name: "Crate_Front_2");
            PolyHavenProps.Place("Barrel_01", kiosk, kiosk.TransformPoint(new Vector3(-0.5f, 0f, 2.25f)), 0f, name: "Kiosk_Barrel");
            for (int i = 0; i < 3; i++)
                PolyHavenProps.Place("old_tyre", root, new Vector3(9.4f + (i == 2 ? 0.05f : 0f), i * 0.16f, -13.3f), 15f * i, 90f, name: $"Tyre_Stack_{i}");

            // Impound: chain-link with barbed wire, gate gap facing the road.
            var lot = new GameObject("Impound").transform;
            lot.SetParent(root);
            ChainLinkRun("Fence_RoadS", lot, new Vector3(12f, 0f, -16f), new Vector3(12f, 0f, -11.5f), m);
            ChainLinkRun("Fence_RoadN", lot, new Vector3(12f, 0f, -8.5f), new Vector3(12f, 0f, -4f), m);
            ChainLinkRun("Fence_North", lot, new Vector3(12f, 0f, -4f), new Vector3(20f, 0f, -4f), m);
            ChainLinkRun("Fence_Back", lot, new Vector3(20f, 0f, -4f), new Vector3(20f, 0f, -16f), m);
            ChainLinkRun("Fence_South", lot, new Vector3(20f, 0f, -16f), new Vector3(12f, 0f, -16f), m);

            PolyHavenProps.Place("covered_car", lot, new Vector3(15.2f, 0f, -7.8f), 8f);
            PolyHavenProps.Place("old_military_crate", lot, new Vector3(13.6f, 0f, -14.8f), 90f);
            PolyHavenProps.Place("wooden_crate_01", lot, new Vector3(14.9f, 0f, -15.2f), 4f);
            PolyHavenProps.Place("wooden_crate_01", lot, new Vector3(14.9f, 0.35f, -15.2f), -11f, name: "wooden_crate_01_top");
            PolyHavenProps.Place("Barrel_01", lot, new Vector3(19.1f, 0f, -5.1f), 0f);
            PolyHavenProps.Place("barrel_03", lot, new Vector3(19.2f, 0f, -6.0f), 40f);
            PolyHavenProps.Place("barrel_03", lot, new Vector3(18.3f, 0f, -6.4f), 70f, 90f, name: "barrel_03_tipped");
            PolyHavenProps.Place("hand_truck", lot, new Vector3(13.0f, 0f, -5.0f), 200f);
        }

        /// <summary>Fence posts, alpha-clipped chain-link panels and three barbed strands between two points.</summary>
        private static void ChainLinkRun(string name, Transform parent, Vector3 a, Vector3 b, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            float len = Vector3.Distance(a, b);
            int spans = Mathf.Max(1, Mathf.CeilToInt(len / 2.5f));
            const float height = 2.1f;
            for (int i = 0; i <= spans; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)spans);
                Cylinder($"Post_{i}", root, p + Vector3.up * 1.2f, new Vector3(0.07f, 1.2f, 0.07f), m.PaintedMetal);
            }
            var mid = (a + b) * 0.5f;
            float yaw = Quaternion.LookRotation(b - a).eulerAngles.y - 90f;
            Quad("Mesh", root, mid + Vector3.up * (height / 2f + 0.05f), new Vector2(len, height), yaw, m.ChainLink,
                new Vector2(len, height));
            for (int s = 0; s < 3; s++)
            {
                var off = Vector3.up * (2.2f + s * 0.12f);
                WireSegment($"Barb_{s}", root, a + off, b + off, m.Wire);
            }
        }

        /// <summary>
        /// Squat concrete booth on the island between the lanes: thick overhanging slab roof, big service window facing
        /// the inbound lane, a barred side window facing arriving cars beside the painted-over emblem, rusty door at the back.
        /// </summary>
        private static void BuildBooth(Transform parent, Mats m)
        {
            var booth = new GameObject("CheckpointBooth_Concrete").transform;
            booth.SetParent(parent);
            booth.position = new Vector3(-1.8f, 0f, 0f);

            Box("Island_Kerb", booth, new Vector3(0f, 0.1f, 0f), new Vector3(3.2f, 0.2f, 9f), m.ConcreteDark, tiling: new Vector2(1f, 3f));

            const float floor = 0.2f, h = 2.7f, w = 2.4f, d = 3.6f, t = 0.22f;
            const float top = floor + h;
            Box("Wall_Back", booth, new Vector3(-w / 2f, floor + h / 2f, 0f), new Vector3(t, h, d), m.Plaster);
            Box("Wall_North", booth, new Vector3(0f, floor + h / 2f, d / 2f), new Vector3(w, h, t), m.Plaster);

            // South wall (faces arriving cars): barred window on the right, the mural on the left.
            const float winX0 = 0.05f, winX1 = 0.95f, winY0 = floor + 1.1f, winY1 = floor + 2.0f;
            float sz = -d / 2f;
            Box("Wall_South_L", booth, new Vector3((-w / 2f + winX0) / 2f, floor + h / 2f, sz), new Vector3(winX0 + w / 2f, h, t), m.Plaster);
            Box("Wall_South_R", booth, new Vector3((winX1 + w / 2f) / 2f, floor + h / 2f, sz), new Vector3(w / 2f - winX1, h, t), m.Plaster);
            Box("Wall_South_Below", booth, new Vector3((winX0 + winX1) / 2f, (floor + winY0) / 2f, sz), new Vector3(winX1 - winX0, winY0 - floor, t), m.Plaster);
            Box("Wall_South_Above", booth, new Vector3((winX0 + winX1) / 2f, (winY1 + top) / 2f, sz), new Vector3(winX1 - winX0, top - winY1, t), m.Plaster);
            Box("SideWindow_Glass", booth, new Vector3((winX0 + winX1) / 2f, (winY0 + winY1) / 2f, sz), new Vector3(winX1 - winX0, winY1 - winY0, 0.02f), m.WindowGlass, castShadows: false);
            Quad("SideWindow_Notices", booth, new Vector3((winX0 + winX1) / 2f, winY0 + 0.3f, sz + 0.03f), new Vector2(0.86f, 0.43f), 0f, m.Notices);
            float barZ = sz - t / 2f - 0.04f;
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(winX0 + 0.08f, winX1 - 0.08f, i / 5f);
                Cylinder($"Bar_{i}", booth, new Vector3(x, (winY0 + winY1) / 2f, barZ), new Vector3(0.025f, (winY1 - winY0) / 2f, 0.025f), m.Rust);
            }
            Box("Bar_Rail_Top", booth, new Vector3((winX0 + winX1) / 2f, winY1 - 0.04f, barZ), new Vector3(winX1 - winX0, 0.04f, 0.03f), m.Rust);
            Box("Bar_Rail_Bottom", booth, new Vector3((winX0 + winX1) / 2f, winY0 + 0.04f, barZ), new Vector3(winX1 - winX0, 0.04f, 0.03f), m.Rust);
            Quad("Mural_PaintedOverEmblem", booth, new Vector3(-0.55f, floor + 1.45f, sz - t / 2f - 0.006f), new Vector2(1.15f, 1.15f), 0f, m.Mural);

            // Front wall facing the inbound lane, with the open service window at driver height.
            float fx = w / 2f;
            Box("Wall_Front_Low", booth, new Vector3(fx, floor + 0.5f, 0f), new Vector3(t, 1.0f, d), m.Plaster);
            Box("Wall_Front_Top", booth, new Vector3(fx, (floor + 2.1f + top) / 2f, 0f), new Vector3(t, top - floor - 2.1f, d), m.Plaster);
            Box("Wall_Front_N", booth, new Vector3(fx, floor + 1.55f, 1.5f), new Vector3(t, 1.1f, 0.6f), m.Plaster);
            Box("Wall_Front_S", booth, new Vector3(fx, floor + 1.55f, -1.5f), new Vector3(t, 1.1f, 0.6f), m.Plaster);
            float frameX = fx + t / 2f + 0.01f;
            Box("Frame_Top", booth, new Vector3(frameX, floor + 2.1f, 0f), new Vector3(0.05f, 0.06f, 2.46f), m.PaintedMetal);
            Box("Frame_N", booth, new Vector3(frameX, floor + 1.55f, 1.2f), new Vector3(0.05f, 1.16f, 0.06f), m.PaintedMetal);
            Box("Frame_S", booth, new Vector3(frameX, floor + 1.55f, -1.2f), new Vector3(0.05f, 1.16f, 0.06f), m.PaintedMetal);
            Box("Window_Sill", booth, new Vector3(fx + t / 2f + 0.1f, floor + 1.0f, 0f), new Vector3(0.28f, 0.05f, 2.5f), m.PaintedMetal);
            // Glass only on the far north end, so the booth camera (z 0.6, looking south-east) sees out clearly.
            Box("Window_Glass", booth, new Vector3(fx, floor + 1.55f, 0.95f), new Vector3(0.02f, 1.08f, 0.5f), m.WindowGlass, castShadows: false);
            Box("Window_Frame_Mid", booth, new Vector3(frameX, floor + 1.55f, 0.7f), new Vector3(0.05f, 1.1f, 0.05f), m.PaintedMetal);
            Quad("BoothPlate", booth, new Vector3(fx + t / 2f + 0.005f, floor + 2.4f, 0.6f), new Vector2(0.6f, 0.3f), -90f, m.BoothPlate);

            // Thick slab roof with a deep overhang, stovepipe, cable run along the front.
            Box("Roof_Slab", booth, new Vector3(0f, top + 0.18f, 0f), new Vector3(w + 0.9f, 0.36f, d + 0.9f), m.Concrete, tiling: new Vector2(2f, 2f));
            Cylinder("Stovepipe", booth, new Vector3(-0.6f, top + 0.75f, 0.9f), new Vector3(0.12f, 0.4f, 0.12f), m.Rust);
            Box("Stovepipe_Cap", booth, new Vector3(-0.6f, top + 1.17f, 0.9f), new Vector3(0.22f, 0.03f, 0.22f), m.Rust);
            Box("Cable_Front", booth, new Vector3(fx + t / 2f + 0.03f, top - 0.12f, 0f), new Vector3(0.03f, 0.03f, d), m.Wire, castShadows: false);
            Box("Cable_Drop", booth, new Vector3(fx + t / 2f + 0.03f, (floor + 0.9f + top - 0.12f) / 2f, -d / 2f + 0.08f), new Vector3(0.03f, top - 0.12f - floor - 0.9f, 0.03f), m.Wire, castShadows: false);
            Box("Door", booth, new Vector3(-w / 2f - t / 2f - 0.01f, floor + 1.0f, 0.8f), new Vector3(0.04f, 2.0f, 0.9f), m.Rust);

            // Interior, seen through the window and from the walk points later.
            Vector3 L(float x, float y, float z) => booth.TransformPoint(new Vector3(x, y, z));
            const float desk = floor + 0.79f;
            PolyHavenProps.Place("metal_office_desk", booth, L(0.6f, floor, 0f), 90f, castShadows: false);
            PolyHavenProps.Place("vintage_radio_transceiver", booth, L(0.66f, desk, -0.62f), -90f, castShadows: false);
            PolyHavenProps.Place("binoculars", booth, L(0.6f, desk, 0.15f), 30f, castShadows: false);
            PolyHavenProps.Place("vintage_telephone_wall_clock", booth, L(-0.45f, floor + 1.25f, d / 2f - t / 2f - 0.1f), 180f, castShadows: false);
            PolyHavenProps.Place("Megaphone_01", booth, L(fx + t / 2f + 0.13f, floor + 1.025f, -0.95f), 75f, castShadows: false);
            PolyHavenProps.Place("industrial_wall_lamp", booth, L(fx + t / 2f + 0.07f, floor + 2.25f, 1.5f), 90f, castShadows: false);
            PolyHavenProps.Place("metal_jerrycan_green", booth, L(-1.42f, floor, 1.45f), 85f);
            PolyHavenProps.Place("metal_jerrycan_green", booth, L(-1.42f, floor, 1.87f), 95f, name: "metal_jerrycan_green_2");
            PolyHavenProps.Place("metal_toolbox", booth, L(-1.5f, floor, -1.2f), 90f);
            PolyHavenProps.Place("hand_truck", booth, L(0.3f, floor, -2.35f), 180f);
            PolyHavenProps.Place("utility_box_01", booth, L(0.95f, floor, -2.25f), 180f);
            Box("Interior_GlowPanel", booth, new Vector3(-w / 2f + t / 2f + 0.01f, floor + 1.7f, 0f), new Vector3(0.02f, 0.5f, 1.2f), m.BoothGlow, castShadows: false);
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

            // Rusty motor housing; the arm rests on a striped fork post at the far side of the lane.
            Box("Housing", root, new Vector3(0f, 0.5f, 0f), new Vector3(0.45f, 1.0f, 0.45f), m.Rust);
            Box("Housing_Cap", root, new Vector3(0f, 1.02f, 0f), new Vector3(0.5f, 0.05f, 0.5f), m.Rust);
            var rest = new GameObject("RestPost").transform;
            rest.SetParent(root, false);
            rest.localPosition = new Vector3(-4.45f, 0f, 0f);
            for (int i = 0; i < 4; i++)
                Box($"Stripe_{i}", rest, new Vector3(0f, 0.12f + i * 0.24f, 0f), new Vector3(0.09f, 0.24f, 0.09f), i % 2 == 0 ? m.BarrierRed : m.BarrierWhite);
            Box("Fork_L", rest, new Vector3(0f, 1.02f, -0.06f), new Vector3(0.04f, 0.14f, 0.03f), m.Rust);
            Box("Fork_R", rest, new Vector3(0f, 1.02f, 0.06f), new Vector3(0.04f, 0.14f, 0.03f), m.Rust);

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

            // STOP disc bolted to the arm, facing arriving cars; it rises with the arm.
            Cylinder("Stop_Back", pivot, new Vector3(-2.3f, 0f, -0.07f), new Vector3(0.56f, 0.01f, 0.56f), m.PaintedMetal)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Quad("Stop_Face", pivot, new Vector3(-2.3f, 0f, -0.085f), new Vector2(0.54f, 0.54f), 0f, m.StopSign);

            MakeDynamic(pivot);
            var arm = root.gameObject.AddComponent<BarrierArm>();
            var so = new SerializedObject(arm);
            so.FindProperty("pivot").objectReferenceValue = pivot;
            so.FindProperty("openLocalEuler").vector3Value = new Vector3(0f, 0f, -80f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return arm;
        }

        // ---------------------------------------------------------------- atmosphere & story

        private static void BuildAtmosphere(Transform parent, Mats m)
        {
            var root = new GameObject("Atmosphere").transform;
            root.SetParent(parent);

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

            // Old-regime enamel entry sign facing incoming traffic, painted into a texture so it never shows through the board.
            var sign = new GameObject("Sign_CustomsControl").transform;
            sign.SetParent(root);
            sign.position = new Vector3(6.2f, 0f, -15f);
            Box("Post_L", sign, new Vector3(-1.3f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.1f), m.PaintedMetal);
            Box("Post_R", sign, new Vector3(1.3f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 0.1f), m.PaintedMetal);
            Box("Board", sign, new Vector3(0f, 2.3f, 0f), new Vector3(3f, 1.2f, 0.05f), m.PaintedMetal);
            Quad("Face", sign, new Vector3(0f, 2.3f, -0.027f), new Vector2(2.96f, 1.18f), 0f, m.SignBorder);
        }

        /// <summary>
        /// Camera-attached rain: many thin, faint, fast streaks of varied length. Real rain at dusk is barely
        /// visible except against light, so the streaks stay dim and thin rather than bright white bars.
        /// </summary>
        private static ParticleSystem BuildRain(Transform camera, Mats m)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(camera, false);
            go.transform.localPosition = new Vector3(0f, 5f, 6f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.55f), Color.white);
            var emission = ps.emission;
            emission.rateOverTime = 1100f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 0.1f, 14f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-14f, -11f);
            vel.z = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.028f;
            r.lengthScale = 1f;
            r.sharedMaterial = m.Rain;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void BuildWatchtower(Transform parent, Vector3 pos, Mats m)
        {
            var root = new GameObject("Watchtower_Abandoned").transform;
            root.SetParent(parent);
            root.position = pos;
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box($"Leg_{x}_{z}", root, new Vector3(x * 1.1f, 3f, z * 1.1f), new Vector3(0.18f, 6f, 0.18f), m.Rust);
            for (int lvl = 1; lvl <= 2; lvl++)
            for (int side = 0; side < 4; side++)
            {
                var brace = Box($"Brace_{lvl}_{side}", root, Vector3.zero, new Vector3(0.06f, 0.06f, 2.7f), m.Rust, castShadows: false);
                float a = side * 90f;
                var outward = Quaternion.Euler(0f, a, 0f) * new Vector3(1.1f, 0f, 0f);
                brace.transform.localPosition = outward + Vector3.up * (lvl * 2f);
                brace.transform.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(lvl == 1 ? 35f : -35f, 0f, 0f);
            }
            Box("Platform", root, new Vector3(0f, 6.0f, 0f), new Vector3(3.8f, 0.12f, 3.8f), m.Rust);
            for (int side = 0; side < 4; side++)
            {
                var q = Quaternion.Euler(0f, side * 90f, 0f);
                var rail = Box($"Rail_{side}", root, Vector3.zero, new Vector3(3.8f, 0.05f, 0.05f), m.Rust, castShadows: false);
                rail.transform.localPosition = q * new Vector3(0f, 7.0f, 1.88f);
                rail.transform.localRotation = q;
            }
            Box("Cabin", root, new Vector3(0f, 7.05f, 0f), new Vector3(2.6f, 2f, 2.6f), m.Corrugated, tiling: new Vector2(2f, 1f));
            Box("Cabin_Window", root, new Vector3(0f, 7.35f, -1.31f), new Vector3(1.8f, 0.5f, 0.02f), m.BoothGlow, castShadows: false);
            Box("Roof", root, new Vector3(0f, 8.15f, 0f), new Vector3(3.6f, 0.2f, 3.6f), m.Rust);

            // Searchlight on the roof corner nearest the road, sweeping the field and the outbound shoulder.
            var sweep = new GameObject("Searchlight").transform;
            sweep.SetParent(root, false);
            sweep.localPosition = new Vector3(1.4f, 8.75f, -1.4f);
            var aim = new Vector3(-9f, 0f, 10f);
            var head = new GameObject("Head").transform;
            head.SetParent(sweep, false);
            head.LookAt(aim);
            Cylinder("Housing", head, new Vector3(0f, 0f, -0.15f), new Vector3(0.5f, 0.25f, 0.5f), m.PaintedMetal)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Cylinder("Lens", head, new Vector3(0f, 0f, 0.11f), new Vector3(0.42f, 0.01f, 0.42f), m.SearchLens)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var spot = new GameObject("Spot").AddComponent<Light>();
            spot.transform.SetParent(head, false);
            spot.transform.localPosition = new Vector3(0f, 0f, 0.15f);
            spot.type = LightType.Spot;
            spot.color = new Color(0.82f, 0.88f, 1f);
            spot.intensity = 50f; // distance-squared falloff: needs this to read on the field 20 m away
            spot.range = 26f; // stays short of the booth so it never steals a light slot from the car
            spot.spotAngle = 22f;
            spot.innerSpotAngle = 10f;
            spot.shadows = LightShadows.None;

            float len = Vector3.Distance(head.position, aim);
            float radius = Mathf.Tan(spot.spotAngle * 0.5f * Mathf.Deg2Rad) * len;
            Cone("Beam", head, new Vector3(0f, 0f, len), new Vector3(radius, len, radius),
                Quaternion.FromToRotation(Vector3.up, Vector3.back), m.ShaftCool, false)
                .AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;

            MakeDynamic(sweep);
            sweep.gameObject.AddComponent<SearchlightSweep>();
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

        // ---------------------------------------------------------------- compound buildings

        /// <summary>
        /// Customs compound on the inbound (right) side, behind the kiosk and impound: a two-storey customs office,
        /// a low detention block behind it, an arched vehicle-search hangar south of the impound and a staff
        /// trailer. All stay between the road verge (x 9) and the right birch belt (x 24).
        /// </summary>
        private static void BuildCompound(Transform parent)
        {
            var root = new GameObject("Compound").transform;
            root.SetParent(parent);
            BuildingKit.Place("MidCity_Commercial_4", root, new Vector3(18f, 0f, 10f), 90f, "CustomsOffice");
            BuildingKit.Place("Rural_StoreSmall_3", root, new Vector3(19f, 0f, 27f), 90f, "DetentionBlock");
            BuildingKit.Place("Rural_QuonsetHut_1", root, new Vector3(21f, 0f, -33f), 0f, "SearchHangar");
            BuildingKit.Place("Rural_TrailerH_2", root, new Vector3(12.6f, 0f, 24f), 0f, "StaffTrailer");
        }

        // ---------------------------------------------------------------- vehicles

        /// <summary>Real vehicle prefabs for the queue; the box placeholder only if none built.</summary>
        private static Object[] QueuePrefabs(GameObject[] vehicles, GameObject placeholder)
        {
            var list = new System.Collections.Generic.List<Object>();
            foreach (var v in vehicles)
                if (v != null && v.GetComponent<VehiclePathMover>() != null) list.Add(v.GetComponent<VehiclePathMover>());
            if (list.Count == 0)
            {
                Debug.LogWarning("[BorderCheck] No vehicle prefabs built; the queue falls back to the placeholder car.");
                list.Add(placeholder.GetComponent<VehiclePathMover>());
            }
            return list.ToArray();
        }

        /// <summary>
        /// Static dressing vehicles: an impounded car inside the lot and a flatbed pulled over on the inbound
        /// shoulder. Lights and gameplay components are stripped so they cost only their meshes.
        /// </summary>
        private static void BuildParkedVehicles(Transform parent, GameObject[] vehicles)
        {
            var root = new GameObject("ParkedVehicles").transform;
            root.SetParent(parent);
            Park(root, vehicles, "Veh_FairheavenSW84", new Vector3(17.6f, 0f, -12.2f), -80f);
            Park(root, vehicles, "Veh_LightbodyFlatbed90", new Vector3(7.2f, 0f, -28f), 4f);
        }

        private static void Park(Transform parent, GameObject[] vehicles, string prefabName, Vector3 pos, float yaw)
        {
            GameObject prefab = null;
            foreach (var v in vehicles)
                if (v != null && v.name == prefabName) prefab = v;
            if (prefab == null)
            {
                Debug.LogWarning($"[BorderCheck] Parked vehicle {prefabName} was not built; skipped.");
                return;
            }

            var go = (GameObject)Object.Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            go.name = prefabName.Replace("Veh_", "Parked_");
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
            foreach (var mover in go.GetComponentsInChildren<VehiclePathMover>(true)) Object.DestroyImmediate(mover);
            foreach (var stash in go.GetComponentsInChildren<BorderCheck.Contraband.ContrabandStash>(true)) Object.DestroyImmediate(stash);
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
                beam.intensity = 20f;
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

        /// <summary>Single-sided quad; with yaw 0 its visible face points down -Z.</summary>
        private static GameObject Quad(string name, Transform parent, Vector3 localPos, Vector2 size, float yaw, Material mat, Vector2? tiling = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Finish(go, mat, 0f, tiling, false, false);
            return go;
        }

        /// <summary>Clears static flags under a moving part so static batching never bakes it in place.</summary>
        private static void MakeDynamic(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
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

        private static bool ContainsAny(string s, params string[] parts)
        {
            foreach (var p in parts)
                if (s.Contains(p)) return true;
            return false;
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
