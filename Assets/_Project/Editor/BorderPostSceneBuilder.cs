using System.Collections.Generic;
using System.IO;
using System.Linq;
using BorderCheck.Core;
using BorderCheck.Player;
using BorderCheck.Shift;
using BorderCheck.UI;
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
        // Flat overcast meadow: low, open horizon. dam_road_2k was dropped: half of it is a close roadside mound whose
        // weeds read as giant bushes once projected onto the infinite sky.
        private const string HdriPath = Root + "/Art/HDRI/hausdorf_meadow_2k.hdr";
        // The HDRI's horizon band (0-30 degrees: bare trees, a forest hill, houses) is painted out to plain overcast
        // haze, because blurred on the sky it read as smoke above the spruce belts; the scene's own forest and hills
        // make the horizon. Below the horizon it keeps the meadow, which gives the ambient its green ground bounce.
        // Skybox/Panoramic samples u = 0.5 - atan2(z, x) / 2pi after this rotation.
        private const float SkyRotation = 90f;

        // Visual bible palette — high-contrast rainy twilight dusk
        private static readonly Color Amber = Hex("#FF9E3D");
        // Metal-halide floodlights over the stop: near-white, so the car keeps its paint colour and the warm booth
        // lamps still read as warm against it.
        private static readonly Color FloodWhite = Hex("#FFE9CF");
        private static readonly Color FogColor = Hex("#1F2D3F");
        private static readonly Color MoonDusk = Hex("#7E9EC9");
        private static readonly Color SovietGreen = Hex("#5A6B58");
        // Faded, dusty paint: the post has not been repainted since the late 1980s.
        private static readonly Color BarrierRed = Hex("#9C3328");
        private static readonly Color BarrierWhite = Hex("#C4BDAE");

        private const float LaneX = 2f;
        // The island, outbound lane and west verge stand this far west of their first positions, so the officer has
        // room to walk round a stopped car between the booth and the inbound lane.
        private const float WestShift = -2f;
        private const float OutboundX = -5.7f + WestShift;
        private const float IslandX0 = -3.6f + WestShift, IslandX1 = 0f;
        // The booth sits this far west of its first position: about 3.8 m of walkway between the booth face and the
        // side of a stopped car (was about 1.9 m).
        private const float BoothShift = -2.2f;
        // Open light-concrete inspection apron on the east side of the stop (x0, z0, x1, z1).
        private static readonly Vector4 Apron = new Vector4(4f, -5.5f, 9.4f, 5f);

        // Scene rework 2026-12-18: the canopy covers the booth only, so a stopped car sits under open sky with room
        // on every side; two floodlight masts on the apron light the stop. Mast positions (x, z).
        private static readonly Vector2[] FloodMasts = { new Vector2(6.8f, -2.6f), new Vector2(6.8f, 2.2f) };

        /// <summary>Booth canopy footprint and height.</summary>
        private static (float x0, float x1, float z0, float z1, float h) CanopyRect() => (IslandX0, -2.0f, -2.6f, 3.2f, 4.0f);

        /// <summary>The canopy stands on two columns behind the booth and cantilevers over its front: columns at the
        /// front corners stood 0.1 m off the booth's east face and blocked the walkway round it.</summary>
        private static Vector3[] CanopyColumns()
        {
            var (x0, _, z0, z1, _) = CanopyRect();
            return new[] { new Vector3(x0 + 0.25f, 0f, z0 + 0.35f), new Vector3(x0 + 0.25f, 0f, z1 - 0.35f) };
        }
        // The office, hangar, detention block, staff trailer and impound stand this far east of their first
        // positions, so arrested cars have a yard wide enough to turn round the pit and drive to the impound.
        private const float EastShift = 6f;

        /// <summary>
        /// Tight ~24 m two-barrier layout along the inbound lane (z): cars wait south of the entry barrier, pull directly
        /// under the overhead Customs canopy beside the island guard booth at z = 0.3, and the pit bay, customs office,
        /// exit barrier and state border gate stay tightly framed ahead.
        /// </summary>
        private const float EntryZ = -9.5f, ExitZ = 15.5f, FenceZ = 18.8f;

        /// <summary>Queue slots south of the entry barrier, nearest first; 8 m apart so a GAZ-53 fits.</summary>
        private const int QueueSlots = 5;
        private const float QueueSpacing = 8f;

        /// <summary>Opening of the under-car inspection pit in the bay on the right past the canopy (x, z).</summary>
        private static readonly Vector2 PitMin = new Vector2(6.55f, 6.2f), PitMax = new Vector2(7.45f, 10.2f);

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
            var contraband = ContrabandProps.BuildAll();
            var volumeProfile = CreateVolumeProfile();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded after the scene switch: opening a new scene unloads unused assets, and font assets loaded
            // before it come back as dead references that serialise as empty.
            var faces = TmpSetup.BuildFaces();

            var managers = new GameObject("--- MANAGERS ---");
            var lighting = new GameObject("--- LIGHTING & ATMOSPHERE ---");
            var environment = new GameObject("--- ENVIRONMENT ---");
            var paths = new GameObject("--- PATHS & CAMERAS ---");

            new GameObject("AppBootstrap", typeof(AppBootstrap)).transform.SetParent(managers.transform);
            new GameObject("DeviceQuality", typeof(DeviceQuality)).transform.SetParent(managers.transform);
            // At the scene root: the save survives scene reloads (DontDestroyOnLoad only works on root objects).
            new GameObject("SaveManager", typeof(SaveManager));

            BuildLighting(lighting.transform, volumeProfile);
            BuildEnvironment(environment.transform, mats, out var entryBarrier, out var exitBarrier);
            BuildParkedVehicles(environment.transform, vehicles);
            BuildCompound(environment.transform, mats);
            BuildGuardPost(environment.transform, mats);
            BuildWearAndClutter(environment.transform, mats);
            // The entry lever's visible box and handle, a metre ahead of the Hotspot_EntryLever stand-point (which stays put).
            BuildEntryLeverBox(environment.transform, mats, new Vector3(4.15f, 0f, EntryZ + 1.1f));
            EnvironmentDetail.Apply(environment.transform, new[] { mats.Concrete, mats.ConcreteDark, mats.Plaster, mats.PaintedMetal, mats.Rust, mats.Corrugated, mats.Wood });
            var qp = BuildPathsAndCamera(paths.transform);
            // Ground cover goes last among the environment: it reads the bounds of everything built and keeps clear of every vehicle path.
            GroundCover.Build(environment.transform, new[] { qp.Slots, qp.Enter, qp.LetIn, qp.Pit, qp.PitExit, qp.Depart, qp.TurnBack, qp.PitTurnBack, qp.Arrest, qp.PitArrest }
                .Select(leg => leg.Where(t => t != null).Select(t => t.position).ToArray()).ToArray());

            var queue = new GameObject("VehicleQueueController").AddComponent<VehicleQueueController>();
            queue.transform.SetParent(managers.transform);
            var so = new SerializedObject(queue);
            SetArray(so.FindProperty("vehiclePrefabs"), QueuePrefabs(vehicles, placeholderCar));
            so.FindProperty("spawnPoint").objectReferenceValue = qp.Spawn;
            SetArray(so.FindProperty("queueSlots"), qp.Slots);
            SetArray(so.FindProperty("enterPath"), qp.Enter);
            SetArray(so.FindProperty("letInPath"), qp.LetIn);
            SetArray(so.FindProperty("pitPath"), qp.Pit);
            SetArray(so.FindProperty("pitExitPath"), qp.PitExit);
            SetArray(so.FindProperty("departPath"), qp.Depart);
            SetArray(so.FindProperty("turnBackPath"), qp.TurnBack);
            SetArray(so.FindProperty("pitTurnBackPath"), qp.PitTurnBack);
            SetArray(so.FindProperty("arrestPath"), qp.Arrest);
            SetArray(so.FindProperty("pitArrestPath"), qp.PitArrest);
            SetArray(so.FindProperty("impoundBays"), qp.ImpoundBays);
            so.FindProperty("entryBarrier").objectReferenceValue = entryBarrier;
            so.FindProperty("exitBarrier").objectReferenceValue = exitBarrier;
            so.FindProperty("autoDemoLoop").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            var cam = Object.FindAnyObjectByType<InspectionCameraRig>();
            var officer = BuildOfficer(paths.transform, managers.transform, cam);
            var rain = BuildRain(cam.transform, mats);
            var weather = new GameObject("Weather").AddComponent<WeatherController>();
            weather.transform.SetParent(managers.transform);
            var weatherSo = new SerializedObject(weather);
            weatherSo.FindProperty("rain").objectReferenceValue = rain;
            var follow = new GameObject("RainAroundCamera").transform;
            follow.SetParent(weather.transform, false);
            weatherSo.FindProperty("followCamera").objectReferenceValue = follow;
            weatherSo.FindProperty("rainSheet").objectReferenceValue = BuildRainSheet(follow, "RainSheet", 14f);
            weatherSo.FindProperty("rainSheetMid").objectReferenceValue = BuildRainSheet(follow, "RainSheet_Mid", 8f);
            weatherSo.FindProperty("sheetIntensity").vector2Value = new Vector2(0.5f, 0.7f);
            weatherSo.FindProperty("rippleRate").vector2Value = new Vector2(110f, 300f);
            weatherSo.FindProperty("rippleReach").floatValue = 5f;
            weatherSo.FindProperty("ripples").objectReferenceValue = BuildRipples(follow);
            // No ripples over the open pit (they would float over the hole, seen from below) or under the booth canopy.
            var exclusions = weatherSo.FindProperty("rippleExclusions");
            var (cx0, cx1, cz0, cz1, _) = CanopyRect();
            exclusions.arraySize = 2;
            exclusions.GetArrayElementAtIndex(0).vector4Value = new Vector4(PitMin.x - 0.4f, PitMin.y - 0.4f, PitMax.x + 0.4f, PitMax.y + 0.4f);
            exclusions.GetArrayElementAtIndex(1).vector4Value = new Vector4(cx0, cz0, cx1, cz1);
            WireWetGround(weatherSo, environment.transform);
            SetArray(weatherSo.FindProperty("groundMist"), BuildGroundMist(environment.transform));
            weatherSo.ApplyModifiedPropertiesWithoutUndo();

            BuildShiftAtmosphere(managers.transform, lighting.transform, environment.transform, weather, mats);
            SkyDome.Build(lighting.transform, Object.FindAnyObjectByType<ShiftAtmosphereController>());
            BuildShift(managers.transform, queue, Object.FindAnyObjectByType<ShiftAtmosphereController>(), officer, faces, contraband);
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
            var gameUi = Object.FindAnyObjectByType<UI.GameUi>();
            if (gameUi != null)
            {
                var gameUiSo = new SerializedObject(gameUi);
                gameUiSo.FindProperty("credits").objectReferenceValue = creditsScreen;
                gameUiSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // The shift's fonts must survive into the saved scene: every shot of the last device run fell back to
            // the default face because these references serialised empty.
            if (gameUi != null)
            {
                var check = new SerializedObject(gameUi);
                foreach (var face in new[] { "hudFont", "hudFontBold", "paperFont", "paperFontBold" })
                    if (check.FindProperty(face).objectReferenceValue == null)
                        throw new System.InvalidOperationException($"[BorderCheck] GameUi.{face} is empty after wiring; the scene would ship with the fallback font.");
            }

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
                // URP multiplies a detail albedo map x2 in linear space and expects it imported linear (sRGB off);
                // as sRGB, mid grey 0.5 samples as 0.21 and the x2 layer darkens the surface by more than half.
                // Wet-road gloss maps hold smoothness, not colour, so they are linear too.
                bool isLinearDetail = ContainsAny(path, "AsphaltDetail", "EnvTile_DetailMacro", "EnvTile_PaintWear", "_WetGloss");
                bool isColor = (path.EndsWith("_Color.jpg") || isGenerated) && !isLinearDetail;
                bool changed = false;

                // Road layout textures span a whole 11.5 m x 20 m tile, so they keep 2048 along the road.
                int maxSize = path.Contains("RoadMacro") ? 2048 : 1024;
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; changed = true; }
                if (isNormal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (!isNormal && ti.sRGBTexture != isColor) { ti.sRGBTexture = isColor; changed = true; }
                if (isGenerated)
                {
                    // Signs are clamped; stripes and the fence mesh tile.
                    bool tiles = ContainsAny(path, "HazardStripes", "ChainLink", "Bark", "Corrugated", "Rust", "Cracks", "AsphaltDetail", "EnvTile");
                    var wrap = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
                    bool cutout = ContainsAny(path, "StopSign", "ChainLink", "Leaves", "Grass", "Notices", "Mural", "Cracks", "OilStains", "Poster");
                    if (cutout && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                }
                // Enforce ASTC 6x6 on Android so 2 GB RAM devices keep total texture VRAM well within budget.
                var android = ti.GetPlatformTextureSettings("Android");
                int androidMax = path.Contains("RoadMacro") ? 1024 : maxSize;
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6 || android.maxTextureSize != androidMax)
                {
                    android.name = "Android";
                    android.overridden = true;
                    android.maxTextureSize = androidMax;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    ti.SetPlatformTextureSettings(android);
                    changed = true;
                }
                if (changed) ti.SaveAndReimport();
            }

            if (AssetImporter.GetAtPath(HdriPath) is TextureImporter hdr)
            {
                bool hdrChanged = false;
                if (hdr.maxTextureSize != 2048) { hdr.maxTextureSize = 2048; hdrChanged = true; }
                var hdrAndroid = hdr.GetPlatformTextureSettings("Android");
                if (!hdrAndroid.overridden || hdrAndroid.maxTextureSize != 1024)
                {
                    hdrAndroid.name = "Android";
                    hdrAndroid.overridden = true;
                    hdrAndroid.maxTextureSize = 1024;
                    hdrAndroid.format = TextureImporterFormat.ASTC_HDR_6x6;
                    hdr.SetPlatformTextureSettings(hdrAndroid);
                    hdrChanged = true;
                }
                if (hdrChanged) hdr.SaveAndReimport();
            }
        }

        private sealed class Mats
        {
            public Material Concrete, ConcreteDark, PaintedMetal, Plaster, Gravel, Mud,
                BarrierRed, BarrierWhite, LinePaint, BoothGlow, WindowLitWarm, Rubber, CarBody, CarGlass, Headlight,
                Wood, Wire, PlasterFresh, FlagTeal, FlagOchre, MudCake, Rain, PineHills,
                Hazard, BoothPlate, StopSign, ChainLink, WindowGlass, ShaftCool, SearchLens, SignBorder,
                Rust, Corrugated, KioskSignA, KioskSignB, Notices, Mural,
                SignStateBorder, SignCustoms, SignInspection, BorderPostPaint, FasciaCustoms, ButtonRedGlow,
                SignalRedOn, SignalGreenOn, SignalOff, BeaconAmber, ConeOrange, DrumBlue, DrumRed, DrumYellow,
                BoardDetention, BoardHangar, BoardImpound, BoardGuardPost, BoardStaff;
        }

        private static Mats CreateMaterials()
        {
            var mats = new Mats
            {
                Concrete = Lit("M_Concrete_Weathered", "Concrete049", new Color(1f, 0.99f, 0.96f), 0.22f),
                ConcreteDark = Lit("M_Concrete_Kerb", "Concrete034", new Color(0.68f, 0.7f, 0.72f), 0.28f),
                PaintedMetal = Lit("M_PaintedMetal_SovietGreen", "PaintedMetal006", SovietGreen, 0.34f),
                Plaster = Lit("M_Plaster_Peeling", "PaintedPlaster017", new Color(0.66f, 0.7f, 0.65f), 0.16f),
                // Gravel043 is orange-sandy; the per-channel tint pulls it back to the grey road-shoulder chippings.
                Gravel = Lit("M_Gravel_Shoulder", "Gravel043", new Color(0.6f, 0.7f, 0.82f), 0.3f),
                // Ground109 is warm brown (R/B 1.4); the per-channel tint pulls it to grey-olive trodden earth.
                Mud = Lit("M_Ground_Mud", "Ground109", new Color(0.88f, 0.92f, 0.92f), 0.42f),
                BarrierRed = Flat("M_Barrier_Red", BarrierRed, 0.28f),
                BarrierWhite = Flat("M_Barrier_White", BarrierWhite, 0.28f),
                // Old paint, worn grey-cream rather than fresh white.
                LinePaint = Flat("M_Road_LinePaint", new Color(0.6f, 0.58f, 0.51f), 0.3f),
                BoothGlow = Emissive("M_Booth_InteriorGlow", new Color(0.32f, 0.22f, 0.12f), Amber * 1.15f),
                WindowLitWarm = LitWindowMaterial(),
                ButtonRedGlow = Emissive("M_Desk_BarrierButton", new Color(0.65f, 0.06f, 0.05f), new Color(0.95f, 0.06f, 0.04f) * 1.35f),
                Rubber = Flat("M_Rubber_Tyre", new Color(0.06f, 0.06f, 0.06f), 0.15f),
                CarBody = Flat("M_Car_FadedPaint", Hex("#3A5A70"), 0.72f),
                CarGlass = Flat("M_Car_Glass", new Color(0.05f, 0.07f, 0.09f), 0.92f),
                Headlight = Emissive("M_Car_Headlight", Color.white, new Color(1f, 0.92f, 0.75f) * 4f),
                Wood = Flat("M_Wood_TarredPole", Hex("#3B2E24"), 0.22f),
                Wire = Flat("M_Wire", new Color(0.04f, 0.04f, 0.04f), 0.3f),
                PlasterFresh = Flat("M_Plaster_FreshPaintOver", Hex("#8E9689"), 0.12f),
                FlagTeal = Flat("M_Flag_Teal", Hex("#2E6E6A"), 0.15f),
                FlagOchre = Flat("M_Flag_Ochre", Hex("#C08A2E"), 0.15f),
                MudCake = Lit("M_Mud_Caked", "Ground109", new Color(0.42f, 0.38f, 0.33f), 0.35f),
                PineHills = Lit("M_Hills_PineRidge", "Ground109", Hex("#465941"), 0.08f),
                SignalRedOn = Emissive("M_Signal_RedOn", Hex("#B81D18"), new Color(1.0f, 0.08f, 0.05f) * 2.6f),
                SignalGreenOn = Emissive("M_Signal_GreenOn", Hex("#1E9E4A"), new Color(0.12f, 1.0f, 0.35f) * 2.4f),
                SignalOff = Flat("M_Signal_Off", Hex("#171A1C"), 0.5f),
                BeaconAmber = Emissive("M_Beacon_Amber", Hex("#D97A18"), new Color(1f, 0.58f, 0.08f) * 3.0f),
                ConeOrange = Flat("M_SafetyCone_Orange", Hex("#C25A2B"), 0.32f),
                DrumBlue = Flat("M_Drum_Blue", Hex("#2C5775"), 0.35f),
                DrumRed = Flat("M_Drum_Red", Hex("#8C322A"), 0.35f),
                DrumYellow = Flat("M_Drum_Yellow", Hex("#B88928"), 0.35f),
                Rain = RainLook.RainMaterial(MatRoot),
                Hazard = Tex("M_HazardStripes", "T_HazardStripes", Color.white, 0.3f),
                BoothPlate = Tex("M_Sign_BoothPlate", "T_BoothPlate", Color.white, 0.6f),
                StopSign = Tex("M_Sign_Stop", "T_StopSign", Color.white, 0.45f, alphaClip: true),
                ChainLink = Tex("M_ChainLink", "T_ChainLink", Color.white, 0.45f, alphaClip: true, doubleSided: true),
                WindowGlass = PolyHavenProps.Glass(),
                ShaftCool = Transparent("M_LightShaft_Cool", "Universal Render Pipeline/Unlit", new Color(0.76f, 0.86f, 1f, 0.09f), ShaftGradient()),
                SignBorder = Tex("M_Sign_BorderControl", "T_Sign_BorderControl", Color.white, 0.5f),
                SignStateBorder = Tex("M_Sign_StateBorder", "Border/T_Sign_StateBorder", Color.white, 0.5f),
                SignCustoms = Tex("M_Sign_Customs", "Border/T_Sign_Customs", Color.white, 0.5f),
                SignInspection = Tex("M_Sign_Inspection", "Border/T_Sign_Inspection", Color.white, 0.5f),
                BoardDetention = Tex("M_Board_Detention", "Border/T_Board_Detention", Color.white, 0.45f),
                BoardHangar = Tex("M_Board_Hangar", "Border/T_Board_Hangar", Color.white, 0.45f),
                BoardImpound = Tex("M_Board_Impound", "Border/T_Board_Impound", Color.white, 0.45f),
                BoardGuardPost = Tex("M_Board_GuardPost", "Border/T_Board_GuardPost", Color.white, 0.45f),
                BoardStaff = Tex("M_Board_Staff", "Border/T_Board_Staff", Color.white, 0.45f),
                FasciaCustoms = Tex("M_Fascia_Customs", "T_Fascia_Customs", Color.white, 0.45f),
                BorderPostPaint = Tex("M_BorderPost", "Border/T_BorderPost", Color.white, 0.3f),
                Rust = Tex("M_RustMetal", "Vibe/T_RustMetal", Color.white, 0.28f),
                Corrugated = Tex("M_CorrugatedMetal", "Vibe/T_CorrugatedMetal", Color.white, 0.45f, normal: "Vibe/T_CorrugatedMetal_Normal"),
                KioskSignA = Tex("M_KioskSign_A", "Vibe/T_KioskSign_A", Color.white, 0.2f),
                KioskSignB = Tex("M_KioskSign_B", "Vibe/T_KioskSign_B", Color.white, 0.2f),
                Notices = Tex("M_WindowNotices", "Vibe/T_WindowNotices", Color.white, 0.1f, alphaClip: true),
                Mural = Tex("M_BoothMural", "Vibe/T_BoothMural", Color.white, 0.3f, alphaClip: true),
                SearchLens = Emissive("M_Searchlight_Lens", Color.white, new Color(0.88f, 0.93f, 1f) * 8f),
            };
            AddEnvironmentDetailLayers(mats);
            return mats;
        }

        /// <summary>
        /// Second (macro) detail layer on the big photo-textured surfaces, at a scale unrelated to the base tiling so the
        /// repeat of the 1K photo stops showing. Boxes map 0..1 per face (tiling is per face); the ground meshes map in metres.
        /// </summary>
        private static void AddEnvironmentDetailLayers(Mats m)
        {
            // The worn-floor photo on Concrete is flat; drips, sun bleach and rebar-rust bloom give poles, slabs and the
            // counterweights their weathered cast-concrete look.
            EnvironmentDetail.AddPaintWear(m.Concrete, new Vector2(1.7f, 1.3f));
            EnvironmentDetail.AddMacroDetail(m.ConcreteDark, new Vector2(2.3f, 1.9f), 1f);
            EnvironmentDetail.AddMacroDetail(m.Plaster, new Vector2(1.5f, 1.2f), 1f);
            EnvironmentDetail.AddMacroDetail(m.Gravel, new Vector2(0.05f, 0.05f), 1f);
            EnvironmentDetail.AddMacroDetail(m.Mud, new Vector2(0.045f, 0.045f), 1f);

            // Paint weathering on everything that was a clean flat colour or a crisp generated sign.
            EnvironmentDetail.AddPaintWear(m.BarrierRed, new Vector2(1.3f, 0.6f));
            EnvironmentDetail.AddPaintWear(m.BarrierWhite, new Vector2(1.3f, 0.6f));
            EnvironmentDetail.AddPaintWear(m.LinePaint, new Vector2(2f, 2f));
            EnvironmentDetail.AddPaintWear(m.Wood, new Vector2(1f, 3f));
            EnvironmentDetail.AddPaintWear(m.PlasterFresh, new Vector2(1.5f, 1.5f));
            EnvironmentDetail.AddPaintWear(m.Hazard, new Vector2(2f, 1f));
            EnvironmentDetail.AddPaintWear(m.Corrugated, new Vector2(1.5f, 1f));
            EnvironmentDetail.AddPaintWear(m.ConeOrange, new Vector2(1f, 1f));
            foreach (var drum in new[] { m.DrumBlue, m.DrumRed, m.DrumYellow })
                EnvironmentDetail.AddPaintWear(drum, new Vector2(1f, 1.5f));
            foreach (var sign in new[] { m.SignBorder, m.SignStateBorder, m.SignCustoms, m.SignInspection, m.FasciaCustoms,
                         m.BorderPostPaint, m.BoothPlate, m.StopSign, m.KioskSignA, m.KioskSignB,
                         m.BoardDetention, m.BoardHangar, m.BoardImpound, m.BoardGuardPost, m.BoardStaff })
                EnvironmentDetail.AddPaintWear(sign, new Vector2(1f, 1f));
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
            UrpSurface.Transparent(m, UrpSurface.Blend.Additive, preserveSpecular: false, queueOffset: 0);
            m.SetFloat("_Cull", 0f);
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

        private static Material LitWindowMaterial()
        {
            string texPath = Root + "/Art/Textures/Generated/T_LitWindow.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                const int w = 128, h = 128;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1), v = y / (float)(h - 1);
                    bool frame = x < 7 || x >= w - 7 || y < 7 || y >= h - 7 || Mathf.Abs(x - w / 2) < 4 || Mathf.Abs(y - (int)(h * 0.56f)) < 4;
                    if (frame)
                    {
                        tex.SetPixel(x, y, new Color(0.08f, 0.08f, 0.09f, 1f));
                    }
                    else
                    {
                        // Warm tungsten gradient (brighter top-center, slightly shaded blinds/curtain bottom & sides).
                        float vignette = 1f - 0.38f * Mathf.Abs(u - 0.5f) * 2f;
                        float grad = Mathf.Lerp(0.55f, 1.0f, v) * vignette;
                        tex.SetPixel(x, y, new Color(0.96f * grad, 0.68f * grad, 0.34f * grad, 1f));
                    }
                }
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
            var m = GetOrCreateMaterial("M_Window_LitWarm");
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.9f, 0.72f, 0.45f));
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(1f, 0.82f, 0.52f) * 1.25f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission | MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            m.SetFloat("_Smoothness", 0.6f);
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

        /// <summary>
        /// Hands the weather the ground that gets wet in the rain (road tiles, aprons, island) and a wet twin of each of
        /// their materials. The road takes its smoothness from its texture's alpha, which is already at full strength, so
        /// only a twin can make it glossier. A road twin reads its smoothness from that layout's wet gloss map
        /// (<c>Tools/TextureGen/generate_wet_road_gloss.py</c>: puddles near a mirror, the rest satin), so the puddle
        /// pattern survives the rain; the other twins use a constant smoothness. The weather tunes runtime copies of the
        /// twins, so these assets never change while playing.
        /// </summary>
        private static void WireWetGround(SerializedObject weatherSo, Transform environment)
        {
            var ground = environment.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("Road_WetAsphalt_") || r.name.StartsWith("Apron_Concrete") || r.name == "Apron" || r.name == "Island_Kerb")
                .ToArray();
            var pairs = new List<Material>();
            foreach (var dry in ground.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
            {
                var wet = GetOrCreateMaterial(dry.name + "_Wet");
                wet.shader = dry.shader;
                wet.CopyPropertiesFromMaterial(dry);
                wet.SetFloat("_SmoothnessTextureChannel", 0f);
                SetKeyword(wet, "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", false);
                var gloss = dry.name.StartsWith("M_Road_")
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/Generated/Road/T_RoadMacro_{dry.name.Substring("M_Road_".Length)}_WetGloss.png")
                    : null;
                if (dry.name.StartsWith("M_Road_") && gloss == null)
                    Debug.LogWarning($"[BorderCheck] No wet gloss map for {dry.name}; its wet twin uses a constant smoothness");
                wet.SetTexture("_MetallicGlossMap", gloss);
                SetKeyword(wet, "_METALLICSPECGLOSSMAP", gloss != null);
                EditorUtility.SetDirty(wet);
                pairs.Add(dry);
                pairs.Add(wet);
            }
            SetArray(weatherSo.FindProperty("wetGround"), ground);
            SetArray(weatherSo.FindProperty("wetPairs"), pairs.ToArray());
            Debug.Log($"[BorderCheck] Wet ground: {ground.Length} renderers, {pairs.Count / 2} materials");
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
            // Neutral, not ACES: ACES pushed midtones down and saturated the darks (Dusk at half the brightness of the
            // no-post render that Low tier phones see). Neutral keeps both tiers alike.
            tone.mode.Override(TonemappingMode.Neutral);

            // Bloom only on real highlights (lamps, lit windows), quarter-resolution and five passes: cheap on the phone.
            var bloom = GetOrAdd<Bloom>(profile);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.3f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(5);

            var vignette = GetOrAdd<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.4f);

            // Base grade (Golden Hour, the default mood). ShiftAtmosphereController overrides these per mood at runtime;
            // white balance and lift/gain bake into the same colour-grading LUT, so they add no per-pixel cost.
            var grade = GetOrAdd<ColorAdjustments>(profile);
            grade.saturation.Override(-4f);
            grade.contrast.Override(22f);
            grade.postExposure.Override(-0.12f);

            var wb = GetOrAdd<WhiteBalance>(profile);
            wb.temperature.Override(-8f);
            wb.tint.Override(2f);

            var lgg = GetOrAdd<LiftGammaGain>(profile);
            lgg.lift.Override(new Vector4(0.99f, 1f, 1.012f, 0.002f));
            lgg.gain.Override(new Vector4(1.015f, 1f, 0.985f, 0f));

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
            moon.intensity = 0.62f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.72f;
            moon.transform.rotation = Quaternion.Euler(26f, -38f, 0f);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(sky, SkyboxPath);
            }
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture>(HdriPath));
            sky.SetFloat("_Exposure", 0.48f);
            sky.SetFloat("_Rotation", SkyRotation);
            sky.SetColor("_Tint", new Color(0.50f, 0.62f, 0.80f));
            sky.SetFloat("_Mapping", 1f);
            sky.SetFloat("_ImageType", 0f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.75f;
            RenderSettings.reflectionIntensity = 0.72f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.013f;

            var volumeGo = new GameObject("GlobalVolume");
            volumeGo.transform.SetParent(parent);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- environment

        private static void BuildEnvironment(Transform parent, Mats m, out BarrierArm entryBarrier, out BarrierArm exitBarrier)
        {
            // Ground and road (road spans x -9.5..4: outbound lane, booth island, inbound lane).
            // Stacked ground layers keep at least 1 cm between their tops (mud -0.01, gravel 0.0, asphalt 0.01),
            // or they z-fight and blink on mobile depth buffers.
            // Ground surfaces are cut into 20 m tiles: mobile URP lights each object with at most four extra lights,
            // so one huge road or ground object keeps swapping which lamps light it and whole light pools blink.
            const float tile = 20f;
            var ground = new GameObject("Ground_Tiles").transform;
            ground.SetParent(parent);
            for (int ix = -5; ix <= 5; ix++)
            for (int iz = -5; iz <= 5; iz++)
                HoledBox($"Ground_Mud_{ix}_{iz}", ground, new Vector3(ix * tile, -0.06f, iz * tile), new Vector3(tile, 0.1f, tile), m.Mud,
                    new Vector2(5f / tile, 5f / tile));
            // Road tiles: a painted layout texture per tile (ruts, patches, sealed cracks, puddles, faded dashes)
            // with the asphalt photo texture as a fine detail layer. Three layouts are mixed so no repeat shows.
            var roadMats = new[] { RoadMaterial("A"), RoadMaterial("B"), RoadMaterial("C") };
            for (int iz = -5; iz < 5; iz++)
            {
                float z = (iz + 0.5f) * tile;
                var road = Quad($"Road_WetAsphalt_{iz}", ground, new Vector3(-1.75f + WestShift * 0.5f, 0.01f, z), new Vector2(11.5f - WestShift, tile), 0f, roadMats[((iz * 7) % 3 + 3) % 3]);
                road.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                HoledBox($"Shoulder_Gravel_R_{iz}", ground, new Vector3(6.5f, -0.01f, z), new Vector3(5f, 0.02f, tile), m.Gravel, new Vector2(0.3f, 0.25f));
                Box($"Shoulder_Gravel_L_{iz}", ground, new Vector3(-10f + WestShift, -0.01f, z), new Vector3(5f, 0.02f, tile), m.Gravel, 0f, new Vector2(1.5f, 5f));
            }

            // Stop line in front of the booth (the faded centre dashes are painted into the road layout).
            Box("Line_Stop", parent, new Vector3(LaneX, 0.012f, 2.7f), new Vector3(3.6f, 0.005f, 0.35f), m.LinePaint);
            Box("SpeedBump", parent, new Vector3(LaneX, 0.025f, -4.5f), new Vector3(3.6f, 0.05f, 0.45f), m.Hazard, tiling: new Vector2(7f, 1f));

            // Raised island between the lanes: carries the Guard Booth right beside the driver's window.
            Box("Island_Kerb", parent, new Vector3((IslandX0 + IslandX1) * 0.5f, 0.1f, 0.3f), new Vector3(IslandX1 - IslandX0, 0.2f, 8.8f), m.ConcreteDark,
                tiling: new Vector2((IslandX1 - IslandX0) / 3f, 3f));
            // Open apron beside the stop: room to walk round the car. Its top (0.02) stays 1 cm above the road (0.01).
            float apronW = Apron.z - Apron.x, apronD = Apron.w - Apron.y;
            HoledBox("Apron_Concrete", parent, new Vector3((Apron.x + Apron.z) * 0.5f, 0f, (Apron.y + Apron.w) * 0.5f),
                new Vector3(apronW, 0.04f, apronD), m.Concrete, new Vector2(0.4f, 0.4f));
            entryBarrier = BuildBarrier(parent, m, "EntryBarrier", EntryZ);
            exitBarrier = BuildBarrier(parent, m, "ExitBarrier", ExitZ);
            // Outbound lane control: the same barrier mirrored across the west lane, standing open (cars turned back
            // at the booth leave through it). Housing on the west shoulder, arm resting short of the island kerb.
            BuildBarrier(parent, m, "OutboundBarrier", EntryZ, -10.2f, 180f, fixedOpen: true);
            BuildBooth(parent, m);
            BuildOverheadCanopy(parent, m, entryBarrier, exitBarrier);
            BuildColorAccents(parent, m);
            BuildStreetLamps(parent);

            BuildApproach(parent);
            BuildKioskAndImpound(parent, m);
            BuildBorderLine(parent, m);
            BuildWatchtower(parent, new Vector3(-14.5f, 0f, 13.5f), m);

            BuildAtmosphere(parent, m);
            BuildLandscape(parent, m);
            BuildStory(parent, m);
            BuildReflectionProbe(parent);
        }

        /// <summary>
        /// Booth canopy: painted steel columns on concrete plinths, a fascia carrying T_Fascia_Customs, a corrugated
        /// deck and a light concrete soffit over the booth. The stopped car stands under open sky; two floodlight masts
        /// on the apron light it, and red/green lane signals on posts at the island ends face both lanes.
        /// </summary>
        private static void BuildOverheadCanopy(Transform parent, Mats m, BarrierArm entryBarrier, BarrierArm exitBarrier)
        {
            var canopy = new GameObject("OverheadCanopy_Customs").transform;
            canopy.SetParent(parent);

            var (x0, x1, z0, z1, h) = CanopyRect();
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            float w = x1 - x0, d = z1 - z0;

            var cols = CanopyColumns();
            for (int i = 0; i < cols.Length; i++)
            {
                var p = cols[i];
                Box($"Plinth_{i}", canopy, new Vector3(p.x, 0.28f, p.z), new Vector3(0.56f, 0.56f, 0.56f), m.ConcreteDark);
                Box($"Col_{i}", canopy, new Vector3(p.x, h * 0.5f, p.z), new Vector3(0.24f, h, 0.24f), m.PaintedMetal);
                Box($"Flange_{i}", canopy, new Vector3(p.x, h - 0.25f, p.z), new Vector3(0.38f, 0.14f, 0.38f), m.Rust);
            }

            // Perimeter fascia beams, sloped corrugated deck and a light soffit, so the space under it does not go black.
            Box("Fascia_S", canopy, new Vector3(cx, h + 0.28f, z0), new Vector3(w + 0.2f, 0.72f, 0.14f), m.PaintedMetal);
            Box("Fascia_N", canopy, new Vector3(cx, h + 0.28f, z1), new Vector3(w + 0.2f, 0.72f, 0.14f), m.PaintedMetal);
            Box("Fascia_W", canopy, new Vector3(x0, h + 0.28f, cz), new Vector3(0.14f, 0.72f, d + 0.2f), m.PaintedMetal);
            Box("Fascia_E", canopy, new Vector3(x1, h + 0.28f, cz), new Vector3(0.14f, 0.72f, d + 0.2f), m.PaintedMetal);
            Box("Roof_Deck", canopy, new Vector3(cx, h + 0.56f, cz), new Vector3(w + 0.3f, 0.12f, d + 0.3f), m.Corrugated, tiling: new Vector2(w / 2.3f, 3f));
            Box("Ceiling_Soffit", canopy, new Vector3(cx, h - 0.04f, cz), new Vector3(w - 0.1f, 0.06f, d - 0.1f), m.Concrete, tiling: new Vector2(w / 3f, 2f), castShadows: false);

            // CUSTOMS fascia signs facing arriving cars (-Z) and the compound (+Z).
            float signW = Mathf.Min(4.6f, w - 0.6f);
            Quad("Sign_Customs_South", canopy, new Vector3(cx, h + 0.28f, z0 - 0.08f), new Vector2(signW, 0.62f), 0f, m.FasciaCustoms);
            Quad("Sign_Customs_North", canopy, new Vector3(cx, h + 0.28f, z1 + 0.08f), new Vector2(signW, 0.62f), 180f, m.FasciaCustoms);

            // Hanging Poly Haven industrial cage lamps along the booth front.
            var lampPositions = new[] { new Vector3(x1 - 0.45f, h - 0.08f, -1.4f), new Vector3(x1 - 0.45f, h - 0.08f, 2.0f) };
            for (int i = 0; i < lampPositions.Length; i++)
            {
                PolyHavenProps.Place("hanging_industrial_lamp", canopy, lampPositions[i], 0f, 0f,
                    PolyHavenProps.Align.Top, castShadows: false, scale: 1.15f, name: $"CanopyLamp_{i}");
            }

            // Two floodlight masts on the apron make the warm pool that keeps the stopped car readable. Intensities
            // scale with distance squared; the south mast is a little further from the stop.
            Vector3 stop = new Vector3(LaneX, 0f, 0.3f);
            var spots = new System.Collections.Generic.List<(Vector3 pos, Quaternion rot, float intensity)>();
            for (int i = 0; i < FloodMasts.Length; i++)
            {
                var mp = FloodMasts[i];
                var mast = new GameObject($"FloodMast_{(mp.y < 0 ? "S" : "N")}").transform;
                mast.SetParent(canopy);
                mast.position = new Vector3(mp.x, 0f, mp.y);
                const float mastH = 7f;
                Box("Footing", mast, new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.3f, 0.6f), m.ConcreteDark);
                Box("Pole", mast, new Vector3(0f, mastH * 0.5f, 0f), new Vector3(0.2f, mastH, 0.2f), m.PaintedMetal);
                Box("Arm", mast, new Vector3(-0.35f, mastH - 0.1f, 0f), new Vector3(0.8f, 0.1f, 0.1f), m.PaintedMetal);
                var head = new Vector3(mp.x - 0.7f, mastH - 0.3f, mp.y);
                var aim = Quaternion.LookRotation(stop + new Vector3(0f, 0.6f, 0f) - head);
                var lamp = Box("FloodHead", mast, Vector3.zero, new Vector3(0.55f, 0.32f, 0.22f), m.Rust);
                lamp.transform.SetPositionAndRotation(head, aim);
                spots.Add((head + aim * new Vector3(0f, 0f, 0.15f), aim, mp.y < 0 ? 150f : 110f));
            }
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = new GameObject($"CanopySpot_{i}").AddComponent<Light>();
                spot.transform.SetParent(canopy, false);
                spot.transform.SetPositionAndRotation(spots[i].pos, spots[i].rot);
                spot.type = LightType.Spot;
                spot.color = FloodWhite;
                spot.intensity = spots[i].intensity;
                spot.range = 16f;
                spot.spotAngle = 64f;
                spot.innerSpotAngle = 32f;
                spot.shadows = LightShadows.None;
                // Priority on the phone (4 additional lights per object): the large road tiles are reached by many
                // lights, and these two make the lamp pool that keeps the stopped car readable.
                spot.renderMode = LightRenderMode.ForcePixel;
            }

            // Live red/green lane signals on posts at the island's two ends, facing arriving cars (south) and the
            // exit lane (north), ahead of and behind a stopped car and clear of the pit route.
            const float sigY = 4.0f, sigZ0 = -3.6f, sigZ1 = 4.2f;
            float sigX = IslandX1 - 0.25f;
            foreach (var z in new[] { sigZ0, sigZ1 })
            {
                Box("SignalPost", canopy, new Vector3(sigX, sigY * 0.5f, z), new Vector3(0.12f, sigY, 0.12f), m.PaintedMetal);
                Box("SignalPost_Footing", canopy, new Vector3(sigX, 0.1f, z), new Vector3(0.36f, 0.2f, 0.36f), m.ConcreteDark);
            }
            BuildLaneSignal(canopy, "Signal_Entry", new Vector3(sigX, sigY, sigZ0), 0f, entryBarrier, m);
            BuildLaneSignal(canopy, "Signal_Exit", new Vector3(sigX, sigY, sigZ1), 180f, exitBarrier, m);

            // Rotating amber warning beacon on the canopy's south-east corner for constant subtle world motion.
            BuildWarningBeacon(canopy, "CanopyBeacon", new Vector3(x1 - 0.25f, h + 0.64f, z0 + 0.25f), m);
        }

        private static void BuildLaneSignal(Transform parent, string name, Vector3 pos, float yaw, BarrierArm linked, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            Box("Housing", root, Vector3.zero, new Vector3(0.32f, 0.68f, 0.22f), m.ConcreteDark);
            Box("Visor_Top", root, new Vector3(0f, 0.26f, -0.14f), new Vector3(0.28f, 0.03f, 0.16f), m.Rust, castShadows: false);
            Box("Visor_Bot", root, new Vector3(0f, -0.06f, -0.14f), new Vector3(0.28f, 0.03f, 0.16f), m.Rust, castShadows: false);

            var red = Cylinder("Lens_Red", root, new Vector3(0f, 0.15f, -0.115f), new Vector3(0.18f, 0.015f, 0.18f), m.SignalRedOn);
            red.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var green = Cylinder("Lens_Green", root, new Vector3(0f, -0.16f, -0.115f), new Vector3(0.18f, 0.015f, 0.18f), m.SignalOff);
            green.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            MakeDynamic(root);
            var sig = root.gameObject.AddComponent<LaneSignalLight>();
            var so = new SerializedObject(sig);
            so.FindProperty("linkedBarrier").objectReferenceValue = linked;
            so.FindProperty("redLens").objectReferenceValue = red.GetComponent<Renderer>();
            so.FindProperty("greenLens").objectReferenceValue = green.GetComponent<Renderer>();
            so.FindProperty("redOnMaterial").objectReferenceValue = m.SignalRedOn;
            so.FindProperty("greenOnMaterial").objectReferenceValue = m.SignalGreenOn;
            so.FindProperty("offMaterial").objectReferenceValue = m.SignalOff;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildWarningBeacon(Transform parent, string name, Vector3 pos, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;

            Cylinder("Base", root, new Vector3(0f, 0.04f, 0f), new Vector3(0.20f, 0.04f, 0.20f), m.ConcreteDark);
            var spinner = new GameObject("Spinner").transform;
            spinner.SetParent(root, false);
            spinner.localPosition = new Vector3(0f, 0.14f, 0f);
            Cylinder("Dome", spinner, Vector3.zero, new Vector3(0.16f, 0.10f, 0.16f), m.BeaconAmber);
            Box("Reflector", spinner, new Vector3(0.05f, 0f, 0f), new Vector3(0.05f, 0.14f, 0.09f), m.Headlight, castShadows: false);

            MakeDynamic(root);
            var beacon = root.gameObject.AddComponent<RotatingBeacon>();
            var so = new SerializedObject(beacon);
            so.FindProperty("spinner").objectReferenceValue = spinner;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Vivid lived-in visual accents (safety cones near the pit & canopy, weathered blue/red/yellow steel drums)
        /// that break up concrete grey across both daylight and golden hour shifts.
        /// </summary>
        private static void BuildColorAccents(Transform parent, Mats m)
        {
            var root = new GameObject("ColorAccents").transform;
            root.SetParent(parent);

            var coneSpots = new[]
            {
                new Vector3(Apron.z - 0.4f, 0.02f, Apron.y + 0.5f),
                new Vector3(Apron.z + 0.4f, 0.02f, Apron.w - 0.5f),
                // Pit cones stand clear of every car's swept body on the pit paths and of the props round them (0.3 m or
                // more, Tools/Dev/real_clear.py): beside the pit's west lip, and off the pit bay's east side.
                new Vector3(5.2f, 0.06f, PitMin.y + 1.0f),
                new Vector3(10.2f, 0.06f, PitMin.y - 0.6f),
                new Vector3(5.0f, 0.06f, (PitMin.y + PitMax.y) * 0.5f),
            };
            for (int i = 0; i < coneSpots.Length; i++)
                BuildSafetyCone(root, $"SafetyCone_{i}", coneSpots[i], m);

            // Painted industrial oil drums near the hangar, kiosk and pit bay for believable color contrast.
            BuildDrum(root, "Drum_Blue_1", new Vector3(10.0f + EastShift, 0f, -5.8f), m.DrumBlue);
            BuildDrum(root, "Drum_Red_1", new Vector3(10.2f + EastShift, 0f, -6.5f), m.DrumRed);
            BuildDrum(root, "Drum_Yellow_1", new Vector3(9.7f + EastShift, 0f, -6.2f), m.DrumYellow);
            BuildDrum(root, "Drum_Red_2", new Vector3(16.6f, 0f, 9.0f), m.DrumRed);
            BuildDrum(root, "Drum_Blue_2", new Vector3(17.1f, 0f, 9.5f), m.DrumBlue);
            BuildDrum(root, "Drum_Yellow_2", new Vector3(8.4f, 0f, -17.4f), m.DrumYellow);
        }

        private static void BuildSafetyCone(Transform parent, string name, Vector3 pos, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            Box("Base", root, new Vector3(0f, 0.025f, 0f), new Vector3(0.36f, 0.05f, 0.36f), m.Rubber);
            Cylinder("BodyLow", root, new Vector3(0f, 0.16f, 0f), new Vector3(0.24f, 0.13f, 0.24f), m.ConeOrange);
            Cylinder("Band", root, new Vector3(0f, 0.34f, 0f), new Vector3(0.16f, 0.06f, 0.16f), m.BarrierWhite);
            Cylinder("BodyTop", root, new Vector3(0f, 0.46f, 0f), new Vector3(0.10f, 0.08f, 0.10f), m.ConeOrange);
        }

        private static void BuildDrum(Transform parent, string name, Vector3 pos, Material mat)
        {
            var drum = Cylinder(name, parent, pos + Vector3.up * 0.45f, new Vector3(0.58f, 0.45f, 0.58f), mat);
            drum.transform.rotation = Quaternion.Euler(0f, (pos.x * 37f) % 360f, 0f);
        }

        private static void BuildShiftAtmosphere(Transform managers, Transform lighting, Transform environment, WeatherController weather, Mats m)
        {
            var ctrl = new GameObject("ShiftAtmosphere").AddComponent<ShiftAtmosphereController>();
            ctrl.transform.SetParent(managers, false);

            var keyLight = lighting.Find("DirectionalLight_MoonDusk")?.GetComponent<Light>();
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);

            // Collect all non-directional checkpoint lights so Morning Daylight switches them off cleanly and Dusk/Night fires them up.
            var nightLights = new System.Collections.Generic.List<Light>();
            var baseIntensities = new System.Collections.Generic.List<float>();
            foreach (var l in environment.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional) continue;
                nightLights.Add(l);
                baseIntensities.Add(l.intensity);
            }

            var nightVisuals = new System.Collections.Generic.List<GameObject>();
            var beam = environment.Find("Watchtower_Abandoned/Searchlight/Head/Beam");
            if (beam != null) nightVisuals.Add(beam.gameObject);

            var so = new SerializedObject(ctrl);
            so.FindProperty("keyLight").objectReferenceValue = keyLight;
            so.FindProperty("skyboxMaterial").objectReferenceValue = sky;
            so.FindProperty("weather").objectReferenceValue = weather;
            SetArray(so.FindProperty("nightLights"), nightLights.ToArray());
            var intProp = so.FindProperty("nightLightBaseIntensities");
            intProp.arraySize = baseIntensities.Count;
            for (int i = 0; i < baseIntensities.Count; i++)
                intProp.GetArrayElementAtIndex(i).floatValue = baseIntensities[i];
            SetArray(so.FindProperty("nightOnlyVisuals"), nightVisuals.ToArray());
            so.FindProperty("litWindowMaterial").objectReferenceValue = m.WindowLitWarm;
            so.FindProperty("defaultMood").enumValueIndex = (int)ShiftMood.GoldenHour;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Encircling dark pine-ridge hills around the 220 m perimeter so the ground never ends in a flat razor horizon
        /// cutting across the skybox.
        /// </summary>
        private static void BuildPerimeterHills(Transform parent, Mats m)
        {
            var root = new GameObject("PerimeterHills").transform;
            root.SetParent(parent);

            const int segs = 48;
            const float innerR = 64f, peakR = 96f, outerR = 132f;
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            float HillHeight(float angleRad)
            {
                float roadCut = Mathf.Abs(Mathf.Sin(angleRad));
                float valley = Mathf.Lerp(0.10f, 1f, Mathf.SmoothStep(0.08f, 0.34f, roadCut));
                float wave = 6.5f
                    + Mathf.Sin(angleRad * 3f + 0.5f) * 2.8f
                    + Mathf.Cos(angleRad * 7f - 1.1f) * 1.9f
                    + Mathf.Sin(angleRad * 13f + 2.3f) * 0.9f;
                return Mathf.Max(0.8f, wave * valley);
            }

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                float h = HillHeight(a);
                float u = i * 2f;
                verts.Add(new Vector3(s * innerR, -0.45f, c * innerR)); uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(s * peakR, h, c * peakR)); uvs.Add(new Vector2(u, 4f));
                verts.Add(new Vector3(s * outerR, h * 0.35f, c * outerR)); uvs.Add(new Vector2(u, 8f));
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 3, b1 = (i + 1) * 3;
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b1 + 1);
                tris.Add(b0); tris.Add(b1 + 1); tris.Add(b1);
                tris.Add(b0 + 1); tris.Add(b0 + 2); tris.Add(b1 + 2);
                tris.Add(b0 + 1); tris.Add(b1 + 2); tris.Add(b1 + 1);
            }

            var mesh = new Mesh { name = "PerimeterHillsMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string meshDir = Root + "/Art/Meshes/Vibe";
            Directory.CreateDirectory(meshDir);
            string meshPath = meshDir + "/PerimeterHills.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }

            var go = new GameObject("HillRing");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m.PineHills;
            r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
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
                ("Lamp_Booth", new Vector3(Apron.z + 0.5f, 0f, Apron.y + 0.3f), -90f, 16f),
                ("Lamp_Approach", new Vector3(4.9f, 0f, -18f), -90f, 13f),
                ("Lamp_Exit", new Vector3(4.9f, 0f, 17f), -90f, 13f),
                ("Lamp_ExitBarrier", new Vector3(4.9f, 0f, ExitZ - 1.6f), -90f, 13f),
                ("Lamp_Outbound", new Vector3(-8.8f + WestShift, 0f, -15f), 90f, 13f),
            };
            foreach (var (name, pos, yaw, range) in lamps)
            {
                var lamp = PostDressing.StreetLamp(root, pos, yaw);
                lamp.name = name;
                foreach (var l in lamp.GetComponentsInChildren<Light>(true)) l.range = range;
                // One lamp on the outbound side has a failing starter and drops out now and then.
                if (name == "Lamp_Outbound")
                {
                    var flicker = lamp.GetComponentInChildren<Light>(true).gameObject.AddComponent<LampFlicker>();
                    var fso = new SerializedObject(flicker);
                    fso.FindProperty("style").enumValueIndex = (int)LampFlicker.Style.FaultyLamp;
                    fso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        /// <summary>Layered spruce/pine forest framing the border post, distant pylons, razor wire, hedgehogs, and real Poly Haven shrubs/ferns.</summary>
        private static void BuildLandscape(Transform parent, Mats m)
        {
            var root = new GameObject("Landscape").transform;
            root.SetParent(parent);

            var woods = new GameObject("Forest").transform;
            woods.SetParent(root);
            // Dense Eastern-European spruce/pine belts bridging the flat ground into the HDRI's distant tree line.
            PostDressing.SpruceGrove(woods, new Vector3(-28f, 0f, 6f), new Vector2(22f, 96f), 42, 211, 9.5f, 16f);
            PostDressing.SpruceGrove(woods, new Vector3(31f + EastShift, 0f, 8f), new Vector2(18f, 92f), 34, 223, 9.5f, 16f);
            PostDressing.SpruceGrove(woods, new Vector3(-22f, 0f, 34f), new Vector2(28f, 24f), 20, 237, 10f, 16.5f);
            PostDressing.SpruceGrove(woods, new Vector3(24f, 0f, 34f), new Vector2(28f, 24f), 18, 249, 10f, 16.5f);
            // Far approach: the road runs out through a forest gap, and the belts hide the HDRI's distant houses
            // either side of it from the queue.
            PostDressing.SpruceGrove(woods, new Vector3(19f, 0f, -64f), new Vector2(24f, 24f), 18, 263, 10f, 16.5f);
            PostDressing.SpruceGrove(woods, new Vector3(-18f, 0f, -64f), new Vector2(22f, 24f), 16, 271, 10f, 16.5f);
            PostDressing.SpruceGrove(woods, new Vector3(31f, 0f, -47f), new Vector2(20f, 16f), 11, 277, 10f, 16.5f);
            // Both road ends: the road ran on through open ground to a bare horizon, so it read as the edge of the
            // world. Belts now flank it out to the ends and a screen of spruce closes each end past the spawn and
            // despawn points (z -95 / 95), offset to one side so the road seems to bend away into the forest.
            // The flanks are decoration (Medium tier and up); the two end screens stay on every tier.
            var flanks = new GameObject("RoadEndFlanks").transform;
            flanks.SetParent(woods, false);
            flanks.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            PostDressing.SpruceGrove(flanks, new Vector3(-20f, 0f, 77f), new Vector2(16f, 44f), 14, 281, 10f, 16.5f);
            PostDressing.SpruceGrove(flanks, new Vector3(18f, 0f, 77f), new Vector2(14f, 44f), 13, 283, 10f, 16.5f);
            PostDressing.SpruceGrove(woods, new Vector3(5f, 0f, 106f), new Vector2(34f, 7f), 13, 285, 11f, 17f);
            PostDressing.SpruceGrove(flanks, new Vector3(-20f, 0f, -88f), new Vector2(16f, 24f), 9, 287, 10f, 16.5f);
            PostDressing.SpruceGrove(flanks, new Vector3(18f, 0f, -88f), new Vector2(14f, 24f), 9, 289, 10f, 16.5f);
            PostDressing.SpruceGrove(woods, new Vector3(-7f, 0f, -106f), new Vector2(34f, 7f), 13, 291, 11f, 17f);
            // Hero close-range pines framing the watchtower, customs office and approach road.
            PostDressing.Spruce(woods, new Vector3(-16.5f, 0f, 5.5f), 12.5f, 301);
            PostDressing.Spruce(woods, new Vector3(-18.5f, 0f, 18.0f), 14.0f, 302);
            PostDressing.Spruce(woods, new Vector3(-12.5f, 0f, -24.5f), 11.5f, 303);
            PostDressing.Spruce(woods, new Vector3(23.5f + EastShift, 0f, -15.5f), 12.0f, 304);
            PostDressing.Spruce(woods, new Vector3(11.5f, 0f, 23.5f), 13.5f, 305);
            PostDressing.Spruce(woods, new Vector3(-11.0f, 0f, 23.0f), 12.0f, 306);

            var power = new GameObject("Pylons").transform;
            power.SetParent(root);
            PostDressing.PylonLine(power, new Vector3(-80f, 0f, 75f), new Vector3(80f, 0f, 58f), 4);
            PostDressing.PylonLine(power, new Vector3(52f, 0f, -90f), new Vector3(58f, 0f, 95f), 5);

            var defence = new GameObject("Defences").transform;
            defence.SetParent(root);
            PostDressing.RazorWireCoil(defence, new Vector3(6f, 0f, -44f), new Vector3(6f, 0f, -27f));
            PostDressing.RazorWireCoil(defence, new Vector3(11.6f + EastShift, 0f, -18.5f), new Vector3(20.4f + EastShift, 0f, -18.5f));
            PostDressing.RazorWireCoil(defence, new Vector3(-13.4f, 0f, -40f), new Vector3(-13.4f, 0f, -14.2f));
            PostDressing.RazorWireCoil(defence, new Vector3(-13.4f, 0f, -10.2f), new Vector3(-13.4f, 0f, 10f));
            PostDressing.RazorWireCoil(defence, new Vector3(-13.4f, 0f, 18f), new Vector3(-13.4f, 0f, 44f));
            PostDressing.Hedgehog(defence, new Vector3(7f, 0f, -24f), 20f);
            PostDressing.Hedgehog(defence, new Vector3(8.4f, 0f, -29.5f), 65f);
            PostDressing.Hedgehog(defence, new Vector3(-9.6f + WestShift * 0.8f, 0f, -9f), 10f);
            PostDressing.Hedgehog(defence, new Vector3(-10.2f + WestShift * 0.8f, 0f, -20f), 48f);
            PostDressing.Hedgehog(defence, new Vector3(10.6f, 0f, 0.8f), 33f);

            // Real CC0 Poly Haven shrubs, ferns and weeds clustered naturally along fence bases, ditch verges and building corners.
            // Tagged Medium+ so 2 GB Low-tier phones skip decorative ground flora automatically.
            var flora = new GameObject("Foliage_PolyHaven").transform;
            flora.SetParent(root);
            flora.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;

            var clusters = new (string id, Vector3 pos, float yaw, float scale)[]
            {
                // Left concrete fence verge & watchtower base
                ("shrub_02", new Vector3(-12.2f, 0f, -16.0f), 20f, 1.35f),
                ("shrub_03", new Vector3(-12.6f, 0f, -14.2f), 110f, 1.15f),
                ("fern_02",  new Vector3(-12.1f, 0f, -14.8f), 45f, 1.1f),
                ("shrub_02", new Vector3(-12.4f, 0f, -4.5f), 75f, 1.4f),
                ("weed_plant_02", new Vector3(-12.1f, 0f, -3.2f), 15f, 1.0f),
                ("shrub_03", new Vector3(-12.5f, 0f, 5.8f), 200f, 1.3f),
                ("shrub_02", new Vector3(-13.2f, 0f, 12.2f), 40f, 1.55f),
                ("fern_02",  new Vector3(-13.8f, 0f, 14.5f), 160f, 1.25f),
                ("shrub_03", new Vector3(-12.2f, 0f, 17.5f), 310f, 1.4f),

                // Right verge along hangar, customs office, impound & border fence
                ("shrub_02", new Vector3(-16.5f, 0f, 0.9f), 90f, 1.0f),  // west clearing, beside the guard house
                ("weed_plant_02", new Vector3(10.1f + EastShift, 0f, -7.4f), 20f, 0.95f),
                ("shrub_03", new Vector3(11.4f + EastShift, 0f, 2.6f), 60f, 1.2f),
                ("fern_02",  new Vector3(10.5f + EastShift, 0f, 3.2f), 220f, 1.05f),
                ("shrub_02", new Vector3(11.3f + EastShift, 0f, 5.9f), 90f, 1.0f),  // along the office wall, clear of the yard road
                ("shrub_03", new Vector3(11.6f + EastShift, 0f, 17.4f), 85f, 1.4f),
                ("shrub_02", new Vector3(9.4f, 0f, -24.5f), 170f, 1.45f),
                ("fern_02",  new Vector3(8.5f, 0f, -23.4f), 30f, 1.1f),
                ("weed_plant_02", new Vector3(Apron.z + 0.4f, 0f, 4.4f), 110f, 0.9f),
                ("weed_plant_02", new Vector3(IslandX0 - 0.15f, 0f, -4.3f), 250f, 0.85f),
            };
            for (int i = 0; i < clusters.Length; i++)
            {
                var (id, pos, yaw, sc) = clusters[i];
                PolyHavenProps.Place(id, flora, pos, yaw, 0f, PolyHavenProps.Align.Bottom, castShadows: false, scale: sc, name: $"{id}_{i}");
            }

            // Rough grass along the fence bases and verges, where nothing drives or walks: one merged mesh per strip.
            var grassStrips = new (Vector3 centre, Vector2 size, int clumps)[]
            {
                (new Vector3(-13.3f, 0f, -30f), new Vector2(1.4f, 18f), 70),
                (new Vector3(-13.3f, 0f, -10f), new Vector2(1.4f, 18f), 70),
                (new Vector3(-13.3f, 0f, 10f), new Vector2(1.4f, 14f), 55),
                (new Vector3(-13.3f, 0f, 30f), new Vector2(1.4f, 18f), 70),
                (new Vector3(10.4f, 0f, -24f), new Vector2(1.8f, 14f), 60),
                (new Vector3(10.4f, 0f, -42f), new Vector2(2.2f, 16f), 70),
                (new Vector3(-12.5f, 0f, -50f), new Vector2(3f, 16f), 80),
                (new Vector3(12.5f, 0f, -58f), new Vector2(3f, 16f), 80),
            };
            for (int i = 0; i < grassStrips.Length; i++)
                PostDressing.GrassPatch(flora, grassStrips[i].centre, grassStrips[i].size, grassStrips[i].clumps, 401 + i);
        }

        /// <summary>
        /// Realtime probes rendered once at startup. The main one is box-projected under the canopy so wet asphalt and
        /// cars reflect the warm lamps. Road tiles whose centre lies outside it fell back to the open sky, and in rain the
        /// far road turned into a pale slab with a straight edge at a tile seam; one small probe over each far stretch of
        /// road makes those tiles reflect the tree line instead. Low tier switches every probe off (DeviceQuality).
        /// </summary>
        private static void BuildReflectionProbe(Transform parent)
        {
            const float mainZ = 0.3f, mainLength = 52f, roadEnd = 100.5f;
            AddProbe(parent, "ReflectionProbe_Post", new Vector3(0.8f, 1.8f, mainZ), new Vector3(32f, 12f, mainLength), 256, true, 0.85f);
            float south = mainZ - mainLength * 0.5f, north = mainZ + mainLength * 0.5f;
            AddProbe(parent, "ReflectionProbe_RoadSouth", new Vector3(-2.75f, 1.8f, (south - roadEnd) * 0.5f),
                new Vector3(24f, 12f, roadEnd + south), 64, false, 0.85f);
            AddProbe(parent, "ReflectionProbe_RoadNorth", new Vector3(-2.75f, 1.8f, (north + roadEnd) * 0.5f),
                new Vector3(24f, 12f, roadEnd - north), 64, false, 0.85f);
        }

        private static void AddProbe(Transform parent, string name, Vector3 pos, Vector3 size, int resolution, bool boxProjection, float intensity)
        {
            var probe = new GameObject(name).AddComponent<ReflectionProbe>();
            probe.transform.SetParent(parent);
            probe.transform.position = pos;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = resolution;
            probe.size = size;
            probe.boxProjection = boxProjection;
            probe.hdr = true;
            probe.shadowDistance = 0f;
            probe.intensity = intensity;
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

        /// <summary>Kiosk on the right verge beside the queue, and the fenced impound lot inside the control zone.</summary>
        private static void BuildKioskAndImpound(Transform parent, Mats m)
        {
            var root = new GameObject("Kiosk_And_Impound").transform;
            root.SetParent(parent);

            // Corrugated kiosk shack selling cigarettes and vodka to the queue; its counter faces the road (-X).
            var kiosk = new GameObject("Kiosk").transform;
            kiosk.SetParent(root);
            kiosk.position = new Vector3(10.2f, 0f, -20f);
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
            glow.intensity = 4.8f;
            glow.range = 6.5f;
            glow.shadows = LightShadows.None;
            glow.gameObject.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            PolyHavenProps.Place("wooden_crate_01", kiosk, kiosk.TransformPoint(new Vector3(-1.75f, 0f, -1.45f)), 12f, name: "Crate_Front");
            PolyHavenProps.Place("wooden_crate_01", kiosk, kiosk.TransformPoint(new Vector3(-1.7f, 0f, -2.15f)), -20f, name: "Crate_Front_2");
            PolyHavenProps.Place("Barrel_01", kiosk, kiosk.TransformPoint(new Vector3(-0.5f, 0f, 2.25f)), 0f, name: "Kiosk_Barrel");
            for (int i = 0; i < 3; i++)
                PolyHavenProps.Place("old_tyre", root, new Vector3(9.4f + (i == 2 ? 0.05f : 0f), i * 0.16f, -22.3f), 15f * i, 90f, name: $"Tyre_Stack_{i}");

            // Impound: chain-link with barbed wire, south of the search hangar (z -19..-8), deep enough for two cars
            // parked side by side next to the covered car (Tools/Dev/drive_sim.py, 2026-12-19).
            var lot = new GameObject("Impound").transform;
            lot.SetParent(root);
            // The west side stands open from z -18.2 to -8.6: the gateway arrested cars are driven through.
            const float lx0 = 12f + EastShift, lx1 = 20f + EastShift;
            ChainLinkRun("Fence_RoadS", lot, new Vector3(lx0, 0f, -19f), new Vector3(lx0, 0f, -18.2f), m);
            ChainLinkRun("Fence_RoadN", lot, new Vector3(lx0, 0f, -8.6f), new Vector3(lx0, 0f, -8f), m);
            ChainLinkRun("Fence_North", lot, new Vector3(lx0, 0f, -8f), new Vector3(lx1, 0f, -8f), m);
            ChainLinkRun("Fence_Back", lot, new Vector3(lx1, 0f, -8f), new Vector3(lx1, 0f, -19f), m);
            ChainLinkRun("Fence_South", lot, new Vector3(lx1, 0f, -19f), new Vector3(lx0, 0f, -19f), m);
            // Name board on two posts at the gateway's north corner, facing the yard road.
            var boardAt = new Vector3(lx0 - 0.4f, 2.0f, -7.55f);
            foreach (float dz in new[] { -0.85f, 0.85f })
                Box("ImpoundBoard_Post", lot, new Vector3(boardAt.x + 0.06f, 1.2f, boardAt.z + dz), new Vector3(0.08f, 2.4f, 0.08f), m.PaintedMetal);
            NameBoard(lot, "Board_Impound", boardAt, 1.8f, 90f, m.BoardImpound, m);

            // Lengthwise along the north fence, so the two bays south of it stay clear.
            PolyHavenProps.Place("covered_car", lot, new Vector3(22.3f, 0f, -9.4f), 98f);
            PolyHavenProps.Place("old_military_crate", lot, new Vector3(25.3f, 0f, -12.6f), 90f);
            PolyHavenProps.Place("wooden_crate_01", lot, new Vector3(25.3f, 0f, -18.1f), 4f);
            PolyHavenProps.Place("wooden_crate_01", lot, new Vector3(25.3f, 0.35f, -18.1f), -11f, name: "wooden_crate_01_top");
            PolyHavenProps.Place("Barrel_01", lot, new Vector3(19.1f + EastShift, 0f, -9.1f), 0f);
            PolyHavenProps.Place("barrel_03", lot, new Vector3(19.2f + EastShift, 0f, -10.0f), 40f);
            PolyHavenProps.Place("barrel_03", lot, new Vector3(19.35f + EastShift, 0f, -11.1f), 70f, 90f, name: "barrel_03_tipped");
            PolyHavenProps.Place("hand_truck", lot, new Vector3(13.0f + EastShift, 0f, -9.0f), 200f);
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
        /// Squat concrete guard booth placed RIGHT ON THE INSPECTION ISLAND beside the driver's window (x = -1.6, z = 0.3),
        /// facing +X straight at the stopped vehicle's left window so the officer's desk, radio, megaphone and physical
        /// barrier switch sit immediately in front of every inspection.
        /// </summary>
        private static void BuildBooth(Transform parent, Mats m)
        {
            var booth = new GameObject("CheckpointBooth_Concrete").transform;
            booth.SetParent(parent);
            booth.SetPositionAndRotation(new Vector3(-1.65f + BoothShift, 0f, 0.3f), Quaternion.identity);

            Box("Plinth", booth, new Vector3(0f, 0.1f, 0f), new Vector3(3.0f, 0.2f, 4.2f), m.ConcreteDark, tiling: new Vector2(1f, 1.5f));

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
            // Glass only on one end of the window (south once the booth is turned), so the booth camera sees out clearly.
            Box("Window_Glass", booth, new Vector3(fx, floor + 1.55f, 0.95f), new Vector3(0.02f, 1.08f, 0.5f), m.WindowGlass, castShadows: false);
            Box("Window_Frame_Mid", booth, new Vector3(frameX, floor + 1.55f, 0.7f), new Vector3(0.05f, 1.1f, 0.05f), m.PaintedMetal);
            Quad("BoothPlate", booth, new Vector3(fx + t / 2f + 0.005f, floor + 2.4f, 0.6f), new Vector2(0.6f, 0.3f), -90f, m.BoothPlate);

            // Thick slab roof with a deep overhang, stovepipe, cable run along the front.
            Box("Roof_Slab", booth, new Vector3(0f, top + 0.18f, 0f), new Vector3(w + 0.9f, 0.36f, d + 0.9f), m.Concrete, tiling: new Vector2(2f, 2f));
            Cylinder("Stovepipe", booth, new Vector3(-0.6f, top + 0.75f, 0.9f), new Vector3(0.12f, 0.4f, 0.12f), m.Rust);
            Box("Stovepipe_Cap", booth, new Vector3(-0.6f, top + 1.17f, 0.9f), new Vector3(0.22f, 0.03f, 0.22f), m.Rust);
            BuildChimneySmoke(booth, new Vector3(-0.6f, top + 1.22f, 0.9f));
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
            PolyHavenProps.Place("Megaphone_01", booth, L(fx + t / 2f + 0.13f, floor + 1.025f, -1.08f), 65f, castShadows: false);
            PolyHavenProps.Place("industrial_wall_lamp", booth, L(fx + t / 2f + 0.07f, floor + 2.25f, 1.5f), 90f, castShadows: false);
            PolyHavenProps.Place("metal_jerrycan_green", booth, L(-1.42f, floor, 1.45f), 85f);
            PolyHavenProps.Place("metal_jerrycan_green", booth, L(-1.42f, floor, 1.87f), 95f, name: "metal_jerrycan_green_2");
            PolyHavenProps.Place("metal_toolbox", booth, L(-1.5f, floor, -1.2f), 90f);
            PolyHavenProps.Place("hand_truck", booth, L(0.3f, floor, -2.35f), 180f);
            PolyHavenProps.Place("utility_box_01", booth, L(0.95f, floor, -2.25f), 180f);
            // Physical barrier control switch right on the service desk beside the radio.
            Box("BarrierSwitch_Base", booth, new Vector3(0.68f, desk + 0.025f, 0.52f), new Vector3(0.24f, 0.05f, 0.24f), m.Hazard, castShadows: false);
            Box("BarrierSwitch_Box", booth, new Vector3(0.68f, desk + 0.075f, 0.52f), new Vector3(0.16f, 0.07f, 0.16f), m.ConcreteDark, castShadows: false);
            Cylinder("BarrierSwitch_Btn", booth, new Vector3(0.68f, desk + 0.13f, 0.52f), new Vector3(0.08f, 0.03f, 0.08f), m.ButtonRedGlow);
            BuildDeskDressing(booth, m, desk);

            // Roof metal fascia trim so the booth slab has a crisp finished edge up close.
            Box("Roof_Fascia_E", booth, new Vector3((w + 0.9f) * 0.5f, top + 0.18f, 0f), new Vector3(0.04f, 0.38f, d + 0.94f), m.Rust, castShadows: false);
            Box("Roof_Fascia_S", booth, new Vector3(0f, top + 0.18f, -(d + 0.9f) * 0.5f), new Vector3(w + 0.94f, 0.38f, 0.04f), m.Rust, castShadows: false);

            Box("Interior_GlowPanel", booth, new Vector3(-w / 2f + t / 2f + 0.01f, floor + 1.7f, 0f), new Vector3(0.02f, 0.5f, 1.2f), m.BoothGlow, castShadows: false);
            var lamp = new GameObject("BoothLight_Interior").AddComponent<Light>();
            lamp.transform.SetParent(booth, false);
            lamp.transform.localPosition = new Vector3(0.2f, floor + 2.3f, 0f);
            lamp.type = LightType.Point;
            lamp.color = Amber;
            // The phone renderer keeps 4 additional lights per object; without priority the street lamp, canopy spots
            // and headlights crowd this one out and the booth interior (the officer's view) loses its warm light.
            // The short range keeps the prioritised lamp off the stopped car, whose slots belong to the canopy spots.
            lamp.intensity = 6.6f;
            lamp.range = 2.4f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;
        }

        /// <summary>
        /// Things on the officer's desk, in booth-local space: a closed-then-open ledger, an ink pad with its rubber stamp,
        /// and a tin desk lamp. All of it sits at the radio/binocular end and the far (window) side so the barrier switch
        /// and the walk to it stay clear. No colliders, no shadows: it is seen only from the desk view.
        /// </summary>
        private static void BuildDeskDressing(Transform booth, Mats m, float desk)
        {
            var paper = Flat("M_Desk_Paper", Hex("#CBBF9C"), 0.1f);
            var cover = Flat("M_Desk_LedgerCover", Hex("#3A2A22"), 0.25f);
            var ink = Flat("M_Desk_InkPad", Hex("#1E2233"), 0.55f);
            var inkRed = Flat("M_Desk_InkPadRed", Hex("#7A2420"), 0.55f);

            // Ledger, open, a little askew; cover, two page blocks and a spine strip.
            var ledger = new GameObject("Desk_Ledger").transform;
            ledger.SetParent(booth, false);
            ledger.localPosition = new Vector3(0.40f, desk, -0.26f);
            ledger.localRotation = Quaternion.Euler(0f, 9f, 0f);
            Box("Ledger_Cover", ledger, new Vector3(0f, 0.012f, 0f), new Vector3(0.26f, 0.024f, 0.38f), cover, castShadows: false);
            Box("Ledger_PagesL", ledger, new Vector3(0f, 0.03f, -0.088f), new Vector3(0.22f, 0.012f, 0.165f), paper, castShadows: false);
            Box("Ledger_PagesR", ledger, new Vector3(0f, 0.03f, 0.088f), new Vector3(0.22f, 0.012f, 0.165f), paper, castShadows: false);
            Box("Ledger_Spine", ledger, new Vector3(0f, 0.034f, 0f), new Vector3(0.23f, 0.012f, 0.012f), cover, castShadows: false);

            // Ink pad (dark box, ink-soaked top) and the rubber stamp standing beside it.
            var pad = new GameObject("Desk_StampPad").transform;
            pad.SetParent(booth, false);
            pad.localPosition = new Vector3(0.34f, desk, 0.26f);
            pad.localRotation = Quaternion.Euler(0f, -12f, 0f);
            Box("StampPad_Tin", pad, new Vector3(0f, 0.014f, 0f), new Vector3(0.12f, 0.028f, 0.17f), m.PaintedMetal, castShadows: false);
            Box("StampPad_Ink", pad, new Vector3(0f, 0.03f, 0f), new Vector3(0.1f, 0.006f, 0.15f), ink, castShadows: false);
            Cylinder("Stamp_Handle", pad, new Vector3(0.115f, 0.045f, 0f), new Vector3(0.04f, 0.045f, 0.04f), m.Wood);
            Cylinder("Stamp_Plate", pad, new Vector3(0.115f, 0.0075f, 0f), new Vector3(0.06f, 0.0075f, 0.06f), inkRed);

            // Tin desk lamp at the window end: weighted base, two-piece arm, conical shade and a warm bulb.
            var lamp = new GameObject("Desk_Lamp").transform;
            lamp.SetParent(booth, false);
            lamp.localPosition = new Vector3(0.84f, desk, -0.34f);
            lamp.localRotation = Quaternion.Euler(0f, 20f, 0f);
            Cylinder("Lamp_Base", lamp, new Vector3(0f, 0.015f, 0f), new Vector3(0.16f, 0.015f, 0.16f), m.PaintedMetal);
            Box("Lamp_ArmLow", lamp, new Vector3(0f, 0.16f, 0f), new Vector3(0.02f, 0.3f, 0.02f), m.PaintedMetal, castShadows: false);
            var arm = Box("Lamp_ArmHigh", lamp, new Vector3(-0.06f, 0.31f, 0f), new Vector3(0.16f, 0.018f, 0.018f), m.PaintedMetal, castShadows: false);
            arm.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
            var shade = Cylinder("Lamp_Shade", lamp, new Vector3(-0.15f, 0.3f, 0f), new Vector3(0.14f, 0.045f, 0.14f), m.PaintedMetal);
            shade.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
            Cylinder("Lamp_Bulb", lamp, new Vector3(-0.15f, 0.268f, 0f), new Vector3(0.07f, 0.008f, 0.07f), m.BoothGlow);
            foreach (var go in new[] { ledger, pad, lamp })
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        /// <summary>
        /// The entry lever the officer pulls: a steel box on a short post in weathered paint, a handle arm with a red
        /// knob on the lane-facing side. Visual only (no colliders); the gameplay hotspot stays Hotspot_EntryLever.
        /// The arm hangs from the <c>EntryLever_Handle</c> pivot (the axle on the box face), so it can be swung later.
        /// </summary>
        private static void BuildEntryLeverBox(Transform parent, Mats m, Vector3 groundPos)
        {
            var root = new GameObject("EntryLever_Box").transform;
            root.SetParent(parent);
            root.position = groundPos;
            root.rotation = Quaternion.identity;

            Box("Lever_Footing", root, new Vector3(0f, 0.04f, 0f), new Vector3(0.3f, 0.08f, 0.3f), m.ConcreteDark, castShadows: false);
            Box("Lever_Post", root, new Vector3(0f, 0.4f, 0f), new Vector3(0.1f, 0.65f, 0.1f), m.Rust);
            // The box: green-painted steel with a hazard-striped lid edge and a rusty door strip.
            Box("Lever_Housing", root, new Vector3(0f, 0.9f, 0f), new Vector3(0.34f, 0.4f, 0.22f), m.PaintedMetal);
            Box("Lever_Lid", root, new Vector3(0f, 1.115f, 0f), new Vector3(0.37f, 0.04f, 0.25f), m.Rust);
            Box("Lever_Stripe", root, new Vector3(0f, 0.76f, 0.111f), new Vector3(0.34f, 0.05f, 0.004f), m.Hazard, castShadows: false);
            Box("Lever_Slot", root, new Vector3(0f, 0.93f, 0.111f), new Vector3(0.05f, 0.2f, 0.004f), m.SignalOff, castShadows: false);

            // Handle on its pivot: axle at the face, arm tilted up toward the officer, red ball knob on top.
            var pivot = new GameObject("EntryLever_Handle").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0f, 0.86f, 0.13f);
            pivot.localRotation = Quaternion.Euler(25f, 0f, 0f);
            Cylinder("Lever_Axle", pivot, Vector3.zero, new Vector3(0.07f, 0.025f, 0.07f), m.Rust).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box("Lever_Arm", pivot, new Vector3(0f, 0.17f, 0f), new Vector3(0.035f, 0.34f, 0.035f), m.Rust);
            Cylinder("Lever_Knob", pivot, new Vector3(0f, 0.37f, 0f), new Vector3(0.09f, 0.045f, 0.09f), m.BarrierRed);
            MakeDynamic(pivot);

            foreach (var c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        /// <summary>
        /// A lane barrier: motor housing at (x, z), arm across the lane toward the island. Yaw 180 mirrors it for the
        /// outbound lane. <paramref name="fixedOpen"/> builds it raised and static, with no BarrierArm (returns null).
        /// </summary>
        private static BarrierArm BuildBarrier(Transform parent, Mats m, string name, float z, float x = 4.6f, float yaw = 0f,
            bool fixedOpen = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));

            // Rusty motor housing + rotating amber warning beacon; the arm rests on a striped fork post across the lane.
            Box("Housing", root, new Vector3(0f, 0.5f, 0f), new Vector3(0.45f, 1.0f, 0.45f), m.Rust);
            Box("Housing_Cap", root, new Vector3(0f, 1.02f, 0f), new Vector3(0.5f, 0.05f, 0.5f), m.Rust);
            // BuildWarningBeacon takes a world position: on top of this barrier's housing.
            BuildWarningBeacon(root, "BarrierBeacon", root.TransformPoint(new Vector3(0f, 1.05f, 0f)), m);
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

            if (fixedOpen)
            {
                pivot.localRotation = Quaternion.Euler(0f, 0f, -80f);
                return null;
            }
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
                // The pole beside the hangar stands back from the yard road that arrested cars drive along.
                // Pole 1 stands 0.8 m north of its spacing, clear of the U-turn out of the pit.
                var basePos = new Vector3(i == 0 ? 15.2f : poleX + (i % 2) * 0.3f, 0f, i == 1 ? 16.8f : i * 16f);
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
                // Two gaps: one someone drove through, and the missing panel that opens onto the alley between the
                // guard house and the staff trailer.
                if (i == 4 || i == 5 || i == -4) continue;
                var panel = Box($"Fence_{i}", root, new Vector3(-14f, 1f, i * 3.05f), new Vector3(0.15f, 2f, 3f), m.Concrete);
                panel.transform.rotation = Quaternion.Euler(Mathf.Sin(i * 1.7f) * 3f, 0f, Mathf.Cos(i * 2.3f) * 4f);
                // Bills pasted on the road face of two panels, following the panel's lean.
                if (i == 1 || i == -1)
                {
                    var bill = Quad($"FenceBill_{i}", root, Vector3.zero, new Vector2(0.62f, 0.93f), 0f, i == 1 ? PosterA() : PosterB());
                    bill.transform.SetPositionAndRotation(panel.transform.TransformPoint(new Vector3(0.5f, 0.14f, i * 0.07f)) + panel.transform.right * 0.006f,
                        panel.transform.rotation * Quaternion.Euler(0f, -90f, 0f));
                }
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

/// <summary>
        /// The border itself: a fence line across the land at <see cref="FenceZ"/> with the road passing through an open
        /// steel gate beside the barrier, the state border sign, an old red-green border post, and the inspection pit bay
        /// just inside the line. The east runs that meet the customs office are built in <see cref="BuildCompound"/>.
        /// </summary>
        private static void BuildBorderLine(Transform parent, Mats m)
        {
            var root = new GameObject("BorderLine").transform;
            root.SetParent(parent);

            BorderFence("Fence_West", root, new Vector3(-46f, 0f, FenceZ), new Vector3(-8.3f + WestShift, 0f, FenceZ), m);

            // Gate leaves folded back flat along the fence on the inner side, leaving the road and the bay entrance clear.
            GateLeaf("Gate_West", root, new Vector3(-8.3f + WestShift, 0f, FenceZ + 0.3f), 180f, 5.6f, m);
            GateLeaf("Gate_East", root, new Vector3(4.8f, 0f, FenceZ + 0.3f), 0f, 5.6f, m);

            // State border sign facing arriving traffic, on the right verge at the fence.
            var sign = new GameObject("Sign_StateBorder").transform;
            sign.SetParent(root);
            sign.position = new Vector3(7.9f, 0f, FenceZ - 0.6f);
            Box("Post_L", sign, new Vector3(-1.2f, 1.3f, 0.11f), new Vector3(0.1f, 2.6f, 0.1f), m.PaintedMetal);
            Box("Post_R", sign, new Vector3(1.2f, 1.3f, 0.11f), new Vector3(0.1f, 2.6f, 0.1f), m.PaintedMetal);
            Box("Board", sign, new Vector3(0f, 2.15f, 0.03f), new Vector3(2.7f, 1.02f, 0.04f), m.PaintedMetal);
            Quad("Face", sign, new Vector3(0f, 2.15f, 0.005f), new Vector2(2.66f, 1.0f), 0f, m.SignStateBorder);

            // Old Soviet border post on the left verge, its emblem prised off.
            var post = new GameObject("BorderPost_Old").transform;
            post.SetParent(root);
            post.position = new Vector3(-9.3f + WestShift, 0f, FenceZ - 0.8f);
            post.rotation = Quaternion.Euler(0f, 8f, 1.5f);
            Box("Pillar", post, new Vector3(0f, 0.85f, 0f), new Vector3(0.24f, 1.7f, 0.24f), m.BorderPostPaint, tiling: new Vector2(1f, 1f));
            Box("Cap", post, new Vector3(0f, 1.73f, 0f), new Vector3(0.3f, 0.06f, 0.3f), m.ConcreteDark);
            Box("EmblemScar", post, new Vector3(0f, 1.25f, -0.125f), new Vector3(0.16f, 0.2f, 0.012f), m.Rust, castShadows: false);
            Box("Footing", post, new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.08f, 0.5f), m.Concrete);

            BuildInspectionBay(root, m);
        }

        /// <summary>
        /// Tall border fence: concrete posts every 3 m, chain-link mesh, three barbed strands on top and a razor-wire
        /// coil along the foot on the arriving side.
        /// </summary>
        private static void BorderFence(string name, Transform parent, Vector3 a, Vector3 b, Mats m)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            float len = Vector3.Distance(a, b);
            int spans = Mathf.Max(1, Mathf.CeilToInt(len / 3f));
            const float height = 2.3f, plinth = 0.45f;
            for (int i = 0; i <= spans; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)spans);
                var postGo = Box($"Post_{i}", root, p + Vector3.up * 1.45f, new Vector3(0.14f, 2.9f, 0.14f), m.Concrete);
                postGo.transform.rotation = Quaternion.Euler(0f, 0f, (i * 37 % 7 - 3) * 0.4f);
            }
            var mid = (a + b) * 0.5f;
            float yaw = Quaternion.LookRotation(b - a).eulerAngles.y - 90f;
            // Low concrete plinth under the mesh: it carries the line visually where the chain-link fades with distance.
            var plinthGo = Box("Plinth", root, mid + Vector3.up * (plinth / 2f), new Vector3(len, plinth, 0.2f), m.Concrete, tiling: new Vector2(len / 3f, 0.3f));
            plinthGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Quad("Mesh", root, mid + Vector3.up * (plinth + height / 2f), new Vector2(len, height), yaw, m.ChainLink, new Vector2(len, height));
            for (int s = 0; s < 3; s++)
            {
                var off = Vector3.up * (2.68f + s * 0.1f);
                WireSegment($"Barb_{s}", root, a + off, b + off, m.Wire);
            }
            var side = Vector3.Cross(Vector3.up, (b - a).normalized) * 0.7f;
            PostDressing.RazorWireCoil(root, a + side, b + side);
        }

        /// <summary>One leaf of the steel border gate, hinged at <paramref name="hinge"/> and swung to <paramref name="yaw"/>.</summary>
        private static void GateLeaf(string name, Transform parent, Vector3 hinge, float yaw, float width, Mats m)
        {
            var leaf = new GameObject(name).transform;
            leaf.SetParent(parent);
            leaf.position = hinge;
            leaf.rotation = Quaternion.Euler(0f, yaw, 0f);
            const float h = 2.4f, bottom = 0.15f;
            Box("HingePost", parent, new Vector3(hinge.x, 1.6f, FenceZ), new Vector3(0.3f, 3.2f, 0.3f), m.ConcreteDark);
            Box("Rail_Top", leaf, new Vector3(width / 2f, bottom + h, 0f), new Vector3(width, 0.08f, 0.08f), m.PaintedMetal);
            Box("Rail_Mid", leaf, new Vector3(width / 2f, bottom + h / 2f, 0f), new Vector3(width, 0.06f, 0.06f), m.PaintedMetal);
            Box("Rail_Bottom", leaf, new Vector3(width / 2f, bottom, 0f), new Vector3(width, 0.08f, 0.08f), m.PaintedMetal);
            Box("Stile_Hinge", leaf, new Vector3(0.04f, bottom + h / 2f, 0f), new Vector3(0.08f, h, 0.08f), m.PaintedMetal);
            Box("Stile_Free", leaf, new Vector3(width - 0.04f, bottom + h / 2f, 0f), new Vector3(0.08f, h, 0.08f), m.PaintedMetal);
            var brace = Box("Brace", leaf, new Vector3(width / 2f, bottom + h / 4f, 0f), new Vector3(Mathf.Sqrt(width * width + h * h / 4f), 0.06f, 0.06f), m.PaintedMetal);
            brace.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(h / 2f, width) * Mathf.Rad2Deg);
            var mesh = Quad("Mesh", leaf, new Vector3(width / 2f, bottom + h / 2f, 0f), new Vector2(width, h), 0f, m.ChainLink, new Vector2(width, h));
            mesh.transform.localRotation = Quaternion.identity;
            // Painted-over star plate on the gate's road face.
            Box("StarPlate", leaf, new Vector3(width * 0.5f, bottom + h * 0.72f, -0.05f), new Vector3(0.6f, 0.6f, 0.02f), m.Rust, castShadows: false);
        }

        /// <summary>
        /// Concrete pull-in bay on the right just inside the border, with an under-car inspection pit, a steel rim,
        /// steps at the far end, hazard edges and a lane sign. The ground tiles leave the pit opening empty.
        /// </summary>
        private static void BuildInspectionBay(Transform parent, Mats m)
        {
            var bay = new GameObject("InspectionBay").transform;
            bay.SetParent(parent);
            const float depth = 1.3f, padTop = 0.06f, wall = 0.12f;
            Vector2 pc = (PitMin + PitMax) * 0.5f, ps = PitMax - PitMin;

            HoledBox("Pad", bay, new Vector3(pc.x, padTop - 0.04f, pc.y), new Vector3(3.6f, 0.08f, 6.0f), m.ConcreteDark, new Vector2(0.5f, 0.5f));
            // Apron joining the pad to the lane, so cars waved aside have a paved turn-off.
            Box("Apron", bay, new Vector3((3.9f + pc.x - 1.8f) / 2f, 0.01f, pc.y), new Vector3(pc.x - 1.8f - 3.9f, 0.08f, 10f), m.ConcreteDark, tiling: new Vector2(0.6f, 4f));
            float wallY = (padTop - depth) / 2f, wallH = padTop + depth;
            Box("Wall_W", bay, new Vector3(PitMin.x - wall / 2f, wallY, pc.y), new Vector3(wall, wallH, ps.y), m.Concrete, castShadows: false);
            Box("Wall_E", bay, new Vector3(PitMax.x + wall / 2f, wallY, pc.y), new Vector3(wall, wallH, ps.y), m.Concrete, castShadows: false);
            Box("Wall_S", bay, new Vector3(pc.x, wallY, PitMin.y - wall / 2f), new Vector3(ps.x + 2f * wall, wallH, wall), m.Concrete, castShadows: false);
            Box("Wall_N", bay, new Vector3(pc.x, wallY, PitMax.y + wall / 2f), new Vector3(ps.x + 2f * wall, wallH, wall), m.Concrete, castShadows: false);
            Box("Floor", bay, new Vector3(pc.x, -depth - 0.03f, pc.y), new Vector3(ps.x, 0.06f, ps.y), m.MudCake, castShadows: false);
            for (int i = 0; i < 3; i++)
            {
                float stepTop = -depth + (i + 1) * depth / 4f;
                Box($"Step_{i}", bay, new Vector3(pc.x, (stepTop - depth) / 2f, PitMax.y - 0.15f - i * 0.28f),
                    new Vector3(ps.x, stepTop + depth, 0.28f), m.Concrete, castShadows: false);
            }
            Box("Rim_W", bay, new Vector3(PitMin.x - 0.03f, padTop + 0.01f, pc.y), new Vector3(0.06f, 0.03f, ps.y + 0.12f), m.Rust, castShadows: false);
            Box("Rim_E", bay, new Vector3(PitMax.x + 0.03f, padTop + 0.01f, pc.y), new Vector3(0.06f, 0.03f, ps.y + 0.12f), m.Rust, castShadows: false);
            Box("Edge_W", bay, new Vector3(pc.x - 1.7f, padTop + 0.004f, pc.y), new Vector3(0.14f, 0.01f, 5.8f), m.Hazard, castShadows: false, tiling: new Vector2(1f, 23f));
            Box("Edge_E", bay, new Vector3(pc.x + 1.7f, padTop + 0.004f, pc.y), new Vector3(0.14f, 0.01f, 5.8f), m.Hazard, castShadows: false, tiling: new Vector2(1f, 23f));

            // Warm recessed lamp lighting the inside of the concrete inspection pit so it reads cleanly at dusk.
            var pitLight = new GameObject("PitLight_Recessed").AddComponent<Light>();
            pitLight.transform.SetParent(bay, false);
            pitLight.transform.position = new Vector3(pc.x, -0.45f, pc.y);
            pitLight.type = LightType.Point;
            pitLight.color = Amber;
            pitLight.intensity = 1.6f;
            pitLight.range = 6.5f;
            pitLight.shadows = LightShadows.None;
            // Phones light each object with at most 4 extra lights; "important" puts the pit lamps ahead of the
            // car's own headlights, or the underside renders black on device.
            pitLight.renderMode = LightRenderMode.ForcePixel;

            // Work lights for the underside: a lamp on the pit floor at the entry end aimed up along the car, and a
            // warm strip low on the west wall. Dim at level 0; hangar upgrades brighten them (PitWorkLight).
            var work = new GameObject("PitWorkLight").transform;
            work.SetParent(bay, false);
            var upLamp = new GameObject("UnderLamp").AddComponent<Light>();
            upLamp.transform.SetParent(work, false);
            upLamp.transform.position = new Vector3(pc.x, -depth + 0.25f, PitMin.y + 0.5f);
            upLamp.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1f, 0.3f), Vector3.forward);
            upLamp.type = LightType.Spot;
            upLamp.spotAngle = 120f;
            upLamp.innerSpotAngle = 70f;
            upLamp.color = new Color(1f, 0.82f, 0.6f);
            upLamp.intensity = 4f;
            upLamp.range = 4.5f;
            upLamp.shadows = LightShadows.None;
            upLamp.renderMode = LightRenderMode.ForcePixel;
            Box("WorkStrip", work, new Vector3(PitMin.x + 0.015f, -depth + 0.55f, pc.y), new Vector3(0.03f, 0.05f, ps.y - 0.6f), m.BoothGlow, castShadows: false);
            var strip = new GameObject("StripLight").AddComponent<Light>();
            strip.transform.SetParent(work, false);
            strip.transform.position = new Vector3(PitMin.x + 0.12f, -depth + 0.6f, pc.y);
            strip.type = LightType.Point;
            strip.color = Amber;
            strip.intensity = 0.35f;
            strip.range = 3f;
            strip.shadows = LightShadows.None;
            var workLight = work.gameObject.AddComponent<PitWorkLight>();
            var workSo = new SerializedObject(workLight);
            SetArray(workSo.FindProperty("lamps"), new Object[] { upLamp, strip, pitLight });
            workSo.ApplyModifiedPropertiesWithoutUndo();

            var sign = new GameObject("Sign_Inspection").transform;
            sign.SetParent(bay);
            // South of the cars' swing into the pit (a long van's corner came within 0.06 m of the old spot) and clear of
            // the apron cone and the flag pole. 3.2 m short of the pit since the longer run-in into the pit (0.19 m to the
            // GAZ, checked with real_clear.py).
            sign.position = new Vector3(pc.x + 1.9f, 0f, PitMin.y - 3.2f);
            Box("Post", sign, new Vector3(0f, 1.1f, 0.085f), new Vector3(0.07f, 2.2f, 0.07f), m.PaintedMetal);
            Box("Board", sign, new Vector3(0f, 2.0f, 0.03f), new Vector3(1.0f, 0.52f, 0.03f), m.PaintedMetal);
            Quad("Face", sign, new Vector3(0f, 2.0f, 0.01f), new Vector2(0.98f, 0.5f), 0f, m.SignInspection);
        }

        /// <summary>
        /// A box with the inspection-pit opening cut out where it overlaps; otherwise one plain box.
        /// <paramref name="uvPerMetre"/> keeps the texture scale of the pieces equal to the whole box.
        /// </summary>
        private static void HoledBox(string name, Transform parent, Vector3 centre, Vector3 size, Material mat, Vector2 uvPerMetre)
        {
            float x0 = centre.x - size.x / 2f, x1 = centre.x + size.x / 2f, z0 = centre.z - size.z / 2f, z1 = centre.z + size.z / 2f;
            bool overlaps = PitMin.x < x1 && PitMax.x > x0 && PitMin.y < z1 && PitMax.y > z0;
            if (!overlaps)
            {
                Box(name, parent, centre, size, mat, tiling: new Vector2(size.x * uvPerMetre.x, size.z * uvPerMetre.y));
                return;
            }
            float hx0 = Mathf.Max(PitMin.x, x0), hx1 = Mathf.Min(PitMax.x, x1), hz0 = Mathf.Max(PitMin.y, z0), hz1 = Mathf.Min(PitMax.y, z1);
            void Piece(string suffix, float ax, float bx, float az, float bz)
            {
                if (bx - ax < 0.001f || bz - az < 0.001f) return;
                var c = new Vector3((ax + bx) / 2f, centre.y, (az + bz) / 2f);
                var sz = new Vector3(bx - ax, size.y, bz - az);
                Box($"{name}_{suffix}", parent, c, sz, mat, tiling: new Vector2(sz.x * uvPerMetre.x, sz.z * uvPerMetre.y));
            }
            Piece("S", x0, x1, z0, hz0);
            Piece("N", x0, x1, hz1, z1);
            Piece("W", x0, hx0, hz0, hz1);
            Piece("E", hx1, x1, hz0, hz1);
        }

        private static void BuildChimneySmoke(Transform booth, Vector3 localPos)
        {
            var go = new GameObject("ChimneySmoke");
            go.transform.SetParent(booth, false);
            go.transform.localPosition = localPos;
            go.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.82f, 0.85f, 0.9f, 0.22f);

            var em = ps.emission;
            em.rateOverTime = 6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.05f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 3.6f));

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/Vehicles/M_Veh_ExhaustPuff.mat");
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (mat != null) pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        /// <summary>Flagpole with a wind-animated 4-segment three-stripe flag, or a bare pole whose old flag was taken down.</summary>
        private static void FlagPole(Transform parent, string name, Vector3 pos, float clothYaw, Mats m, bool bare = false)
        {
            var flag = new GameObject(name).transform;
            flag.SetParent(parent);
            flag.position = pos;
            Cylinder("FlagPole", flag, new Vector3(0f, 3.5f, 0f), new Vector3(0.09f, 3.5f, 0.09f), m.PaintedMetal);
            if (bare)
            {
                Box("Halyard", flag, new Vector3(0.06f, 3.6f, 0f), new Vector3(0.012f, 6.8f, 0.012f), m.Wire, castShadows: false);
                return;
            }
            var cloth = new GameObject("Cloth").transform;
            cloth.SetParent(flag, false);
            cloth.localPosition = new Vector3(0f, 6.3f, 0f);
            cloth.localRotation = Quaternion.Euler(0f, clothYaw, 0f);

            const int segCount = 4;
            const float segLen = 0.42f;
            var segs = new Transform[segCount];
            Transform cur = cloth;
            for (int s = 0; s < segCount; s++)
            {
                var pivot = new GameObject($"Seg_{s}").transform;
                pivot.SetParent(cur, false);
                pivot.localPosition = s == 0 ? Vector3.zero : new Vector3(0f, 0f, -segLen);
                Box("Stripe_Teal", pivot, new Vector3(0f, 0.3f, -segLen * 0.5f), new Vector3(0.02f, 0.3f, segLen + 0.01f), m.FlagTeal, castShadows: false);
                Box("Stripe_White", pivot, new Vector3(0f, 0f, -segLen * 0.5f), new Vector3(0.02f, 0.3f, segLen + 0.01f), m.BarrierWhite, castShadows: false);
                Box("Stripe_Ochre", pivot, new Vector3(0f, -0.3f, -segLen * 0.5f), new Vector3(0.02f, 0.3f, segLen + 0.01f), m.FlagOchre, castShadows: false);
                segs[s] = pivot;
                cur = pivot;
            }
            MakeDynamic(cloth);
            var wave = cloth.gameObject.AddComponent<FlagWindWave>();
            var so = new SerializedObject(wave);
            SetArray(so.FindProperty("segments"), segs);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildStory(Transform parent, Mats m)
        {
            var root = new GameObject("Story_Details").transform;
            root.SetParent(parent);

            // New state flag beside the barrier.
            // Clear of the S-bend cars take from the stop to the pit.
            FlagPole(root, "NewStateFlag", new Vector3(9.8f, 0f, 4.0f), 25f, m);

            // Old-regime enamel entry sign facing incoming traffic, painted into a texture so it never shows through the board.
            var sign = new GameObject("Sign_CustomsControl").transform;
            sign.SetParent(root);
            sign.position = new Vector3(-10.2f + WestShift, 0f, -22f);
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
            // Varied width and strength, so the drops read as rain at different distances, not a grid of lines.
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.maxParticles = 1100;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.3f), new Color(1f, 1f, 1f, 0.85f));
            var emission = ps.emission;
            emission.rateOverTime = 1350f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            // Reaches the inner rain sheet (8 m) to the sides; the weather sets the rate.
            shape.scale = new Vector3(18f, 0.1f, 15f);
            // One slant for all drops, a random speed per drop: the weather moves the slant with the gusts
            // (WeatherController.Gust); these are its lull values.
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.97f);
            vel.y = new ParticleSystem.MinMaxCurve(-12f);
            vel.z = new ParticleSystem.MinMaxCurve(0.4f);
            vel.speedModifier = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.028f;
            r.lengthScale = 1f;
            r.sharedMaterial = m.Rain;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>
        /// Distant rain: an 18 m-tall cylinder of scrolling streaks of the given radius round the camera (the weather
        /// keeps it there and sets its strength). Two are built: the outer sheet at 14 m and a fainter one at 8 m that
        /// fills the ring just past the near drops. Medium tier and up.
        /// </summary>
        private static Renderer BuildRainSheet(Transform follow, string name, float radius)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(follow, false);
            go.transform.localPosition = new Vector3(0f, -4f, 0f);
            go.transform.localScale = new Vector3(radius, 18f, radius);
            go.GetComponent<MeshFilter>().sharedMesh = RainLook.CylinderMesh();
            var path = $"{MatRoot}/M_RainSheet.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("BorderCheck/RainSheet"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("BorderCheck/RainSheet");
            m.SetTexture("_BaseMap", RainLook.SheetTexture());
            m.SetFloat("_Intensity", 0f);
            m.SetFloat("_Speed", 1.6f);
            EditorUtility.SetDirty(m);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            go.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            return r;
        }

        /// <summary>
        /// Splash mist on the wet road under each street lamp: soft standing puffs, lamp-coloured, drifting with the
        /// wind. The weather shows them only in the rain after dark. Medium tier and up.
        /// </summary>
        private static ParticleSystem[] BuildGroundMist(Transform environment)
        {
            var lamps = environment.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "StreetLamps");
            if (lamps == null) { Debug.LogWarning("[BorderCheck] No StreetLamps: no ground mist"); return new ParticleSystem[0]; }
            var mat = Transparent("M_RainMist", "Universal Render Pipeline/Particles/Unlit", Color.white, RainLook.MistTexture());
            var mists = new List<ParticleSystem>();
            foreach (Transform lamp in lamps)
            {
                var light = lamp.GetComponentInChildren<Light>(true);
                if (light == null) continue;
                var go = new GameObject("RainMist");
                go.transform.SetParent(lamp, true);
                // Puffs stand 1.6 m tall with their centre at 0.82 m, so their clear foot sits just above the road.
                go.transform.position = new Vector3(light.transform.position.x, 0.82f, light.transform.position.z);
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 1.65f);
                main.startRotation = 0f;
                main.maxParticles = 30;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                // The lamp's colour; the weather sets the strength (alpha) from the weather and how dark it is.
                var c = light.color;
                main.startColor = new Color(c.r, c.g, c.b, 0.16f);
                main.playOnAwake = false;
                var emission = ps.emission;
                emission.rateOverTime = 4f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(3f, 0f, 3f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-0.25f, -0.1f);
                vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
                var colour = ps.colorOverLifetime;
                colour.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
                colour.color = fade;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.VerticalBillboard;
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                mists.Add(ps);
            }
            Debug.Log($"[BorderCheck] Ground mist under {mists.Count} street lamps");
            return mists.ToArray();
        }

        /// <summary>
        /// Raindrop ripples: rings that open and fade on the ground round the camera (the weather keeps the emitter
        /// there, 1 cm above the apron slabs, and removes any that land over the pit). Medium tier and up.
        /// </summary>
        private static ParticleSystem BuildRipples(Transform follow)
        {
            var go = new GameObject("RainRipples");
            go.transform.SetParent(follow, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.maxParticles = 280;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.35f), new Color(1f, 1f, 1f, 0.7f));
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 0f, 14f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = Transparent("M_RainRipple", "Universal Render Pipeline/Particles/Unlit", new Color(0.75f, 0.8f, 0.88f, 0.9f), RainLook.RingTexture());
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.AddComponent<TierOptional>().MinimumTier = QualityTier.Medium;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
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
            spot.color = new Color(0.82f, 0.9f, 1f);
            spot.intensity = 75f;
            spot.range = 32f;
            spot.spotAngle = 24f;
            spot.innerSpotAngle = 11f;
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

        /// <summary>Waypoints the vehicle queue drives along.</summary>
        private sealed class QueuePaths
        {
            public Transform Spawn;
            public Transform[] Slots, Enter, LetIn, Pit, PitExit, Depart, TurnBack, PitTurnBack, Arrest, PitArrest, ImpoundBays;
        }

        /// <summary>Waypoints on a circle, angles in degrees from +X towards +Z, named prefix_0, prefix_1, ...</summary>
        private static (string, Vector3)[] ArcPoints(string prefix, float cx, float cz, float r, float from, float to, int steps, bool skipFirst = false)
        {
            var list = new System.Collections.Generic.List<(string, Vector3)>();
            for (int k = skipFirst ? 1 : 0; k <= steps; k++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(from, to, k / (float)steps);
                list.Add(($"{prefix}_{k}", new Vector3(cx + r * Mathf.Cos(a), 0f, cz + r * Mathf.Sin(a))));
            }
            return list.ToArray();
        }

        private static QueuePaths BuildPathsAndCamera(Transform parent)
        {
            var qp = new QueuePaths();
            qp.Spawn = Path(parent, "Waypoint_Spawn", new[] { ("P_Spawn", new Vector3(LaneX, 0f, -95f)) })[0];
            var slots = new (string, Vector3)[QueueSlots];
            for (int i = 0; i < QueueSlots; i++)
                slots[i] = ($"Slot_{i}", new Vector3(LaneX, 0f, EntryZ - 3.5f - i * QueueSpacing));
            qp.Slots = Path(parent, "Waypoints_QueueSlots", slots);
            qp.Enter = Path(parent, "Waypoints_Enter", new[] { ("P0_InspectionStop", new Vector3(LaneX, 0f, 0.3f)) });
            qp.LetIn = Path(parent, "Waypoints_LetIn", new[] { ("P0_PastExitBarrier", new Vector3(LaneX, 0f, ExitZ + 3.5f)) });
            Vector2 pit = (PitMin + PitMax) * 0.5f;
            // To the pit: an S-bend of two equal arcs, so a car leaves the stop and lines up over the pit without
            // pivoting. It straightens 1.7 m short of the pit: VehiclePathMover keeps the rear axle on
            // the path, so a short straight run-in is what lets the car stop square over the pit. Checked with
            // Tools/Dev/drive_sim.py and Tools/Dev/real_clear.py.
            float side = pit.x - LaneX, run = pit.y - 0.3f;
            // 1.7 m stops every car within 2.4 degrees of square (1.2 m left the GAZ 8 degrees off, and the next path's
            // start then swung it round on the spot), while the GAZ still clears the apron cone by 0.17 m.
            const float runIn = 1.7f;
            float inTurn = 2f * Mathf.Atan2(side, run - runIn) * Mathf.Rad2Deg;
            float inR = (run - runIn) / (2f * Mathf.Sin(inTurn * Mathf.Deg2Rad));
            var toPit = new System.Collections.Generic.List<(string, Vector3)>();
            toPit.AddRange(ArcPoints("P_PullOut", LaneX + inR, 0.3f, inR, 180f, 180f - inTurn, 8, skipFirst: true));
            toPit.AddRange(ArcPoints("P_LineUp", pit.x - inR, pit.y - runIn, inR, -inTurn, 0f, 8, skipFirst: true));
            toPit.Add(("P_OverPit", new Vector3(pit.x, 0f, pit.y)));
            qp.Pit = Path(parent, "Waypoints_ToPit", toPit.ToArray());
            // Out of the pit: a tighter left bend, then a right bend 1.7 times wider (54 degrees each) that ends 0.6 m right
            // of the lane line, past the exit barrier, and eases onto the lane. With the rear axle on the path the nose
            // swings out to the left on a right-hand bend: an equal-arc S that rejoined the lane at the barrier put every
            // car's front corner into the barrier's rest post. Clears every car by 0.33 m at 43 degrees of steering
            // (Tools/Dev/real_clear.py, drive_sim.py).
            const float exitTurn = 54f, exitRatio = 1.7f, exitX = LaneX + 0.6f;
            float exitSum = (pit.x - exitX) / (1f - Mathf.Cos(exitTurn * Mathf.Deg2Rad));
            float pullR = exitSum / (1f + exitRatio), mergeR = exitSum - pullR;
            float mergeZ = pit.y + exitSum * Mathf.Sin(exitTurn * Mathf.Deg2Rad);
            var pitExit = new System.Collections.Generic.List<(string, Vector3)>();
            pitExit.AddRange(ArcPoints("P_PullOut", pit.x - pullR, pit.y, pullR, 0f, exitTurn, 6, skipFirst: true));
            pitExit.AddRange(ArcPoints("P_Merge", exitX + mergeR, mergeZ, mergeR, 180f + exitTurn, 180f, 6, skipFirst: true));
            pitExit.Add(("P_PastExitBarrier", new Vector3(LaneX, 0f, ExitZ + 3.5f)));
            // The merge ends angled across the lane; a point further up it lets the car straighten on this path, so
            // the hand-over to the departure (a straight line north) has no kink.
            pitExit.Add(("P_Straight", new Vector3(LaneX, 0f, ExitZ + 7.5f)));
            qp.PitExit = Path(parent, "Waypoints_PitExit", pitExit.ToArray());
            qp.Depart = Path(parent, "Waypoints_Depart", new[] { ("P0_Despawn", new Vector3(LaneX, 0f, 95f)) });
            // Refused cars pull forward, U-turn round the north end of the island and leave down the outbound lane,
            // so they never reverse into the queue at the entry barrier.
            // A wide left U-turn (radius 4.85 m) round the island's north end, clear of the kerb and the booth.
            var turnBack = new System.Collections.Generic.List<(string, Vector3)> { ("P0_PullForward", new Vector3(LaneX, 0f, 4f)) };
            turnBack.AddRange(ArcPoints("P_UTurn", (LaneX + OutboundX) * 0.5f, 7.2f, (LaneX - OutboundX) * 0.5f, 0f, 180f, 8));
            turnBack.Add(("P_Outbound", new Vector3(OutboundX, 0f, 3f)));
            turnBack.Add(("P_Despawn", new Vector3(OutboundX, 0f, -95f)));
            qp.TurnBack = Path(parent, "Waypoints_TurnBack", turnBack.ToArray());

            // Refused from the pit: swing left straight off the pit across the inbound lane (radius 4 m) and round onto
            // the outbound lane. The turn starts at once: a car's nose swings 2.5 m ahead of its rear axle, and any
            // run-forward puts it into the exit barrier's housing. No pull-forward point either: one under a metre
            // ahead of a car parked a little askew (the GAZ) makes it pull away at an angle.
            const float swingR = 4f, swingZ = 0f;
            var pitTurnBack = new System.Collections.Generic.List<(string, Vector3)>();
            pitTurnBack.AddRange(ArcPoints("P_Swing", pit.x - swingR, pit.y + swingZ, swingR, 0f, 90f, 8));
            pitTurnBack.AddRange(ArcPoints("P_UTurn", OutboundX + swingR, pit.y + swingZ, swingR, 90f, 180f, 8));
            pitTurnBack.Add(("P_Outbound", new Vector3(OutboundX, 0f, 0f)));
            pitTurnBack.Add(("P_Despawn", new Vector3(OutboundX, 0f, -95f)));
            qp.PitTurnBack = Path(parent, "Waypoints_PitTurnBack", pitTurnBack.ToArray());
            // Arrested cars pull forward, U-turn right round the north end of the pit bay (radius 5.5 m, centred low
            // enough that the car's front, swinging out round the bend, stays clear of the exit barrier) and drive south
            // along the yard road to the impound gate beside the search hangar. From there the queue controller drives
            // each one into a bay along that bay's own approach. Checked with Tools/Dev/drive_sim.py.
            const float yardX = 13f;
            var southLeg = new (string, Vector3)[]
            {
                ("Y0_YardNorth", new Vector3(yardX, 0f, 4f)),
                ("Y1_YardSouth", new Vector3(yardX, 0f, -5f)),
            };
            var arrest = new System.Collections.Generic.List<(string, Vector3)> { ("P0_PullForward", new Vector3(LaneX, 0f, 3f)) };
            arrest.AddRange(ArcPoints("P_UTurn", 7.5f, 7.5f, 5.5f, 180f, 0f, 8));
            arrest.AddRange(southLeg);
            qp.Arrest = Path(parent, "Waypoints_Arrest", arrest.ToArray());

            // Pull forward off the pit, U-turn right (radius 2.8, low enough that a long nose clears the power pole at
            // (9.3, 16); 10 arc points so the spline keeps a true circle), then drop to the yard leg.
            var pitArrest = new System.Collections.Generic.List<(string, Vector3)>
            {
                ("P0_PullForward", new Vector3(pit.x, 0f, pit.y + 1.3f)),
                ("P1_TurnIn", new Vector3(pit.x, 0f, pit.y + 2f)),
            };
            pitArrest.AddRange(ArcPoints("P_UTurn", pit.x + 2.8f, pit.y + 2f, 2.8f, 180f, 0f, 10, skipFirst: true));
            pitArrest.Add(("P_Down", new Vector3(pit.x + 5.6f, 0f, pit.y - 1f)));
            pitArrest.AddRange(southLeg);
            qp.PitArrest = Path(parent, "Waypoints_PitArrest", pitArrest.ToArray());

            // Two bays in the impound lot, side by side and nose to its east fence; the covered car keeps the north side.
            // Each bay's children are its approach from the gate: on down the yard road, then a left turn (radius
            // 5.5 m) through the open west side that leaves the car square in the bay. Checked with drive_sim.py: every
            // car clears the fences, crates and the covered car by 0.4 m and a car parked in the other bay by 0.9 m.
            qp.ImpoundBays = Path(parent, "ImpoundBays", new[]
            {
                ("Bay_0", new Vector3(15.8f + EastShift, 0f, -12.2f)),
                ("Bay_1", new Vector3(15.8f + EastShift, 0f, -15.5f)),
            });
            const float bayR = 5.5f;
            foreach (var bay in qp.ImpoundBays)
            {
                float bz = bay.position.z;
                var approach = new System.Collections.Generic.List<(string, Vector3)> { ("A_YardRoad", new Vector3(yardX, 0f, bz + bayR)) };
                approach.AddRange(ArcPoints("A_TurnIn", yardX + bayR, bz + bayR, bayR, 180f, 270f, 6, skipFirst: true));
                foreach (var (pointName, pos) in approach)
                {
                    var t = new GameObject(pointName).transform;
                    t.SetParent(bay);
                    t.position = pos;
                }
            }

            var anchorsRoot = new GameObject("CameraAnchors").transform;
            anchorsRoot.SetParent(parent);
            // The booth desk view (also the overview): seated at the desk, eye 1.45 m, 1.2 m back from the front wall,
            // looking straight at the service window and pitched ~12 degrees down so the desk top (ledger, stamp pad,
            // radio, lamp, barrier switch) fills the lower third and the window the middle. Booth-local (0, 1.45, 0)
            // looking at (1.2, 1.15, 0); the booth origin is at (-1.65 + BoothShift, 0, 0.3).
            var booth = Anchor(anchorsRoot, "PostOverview", new Vector3(-1.65f + BoothShift, 1.45f, 0.3f), new Vector3(-1.65f + BoothShift + 1.2f, 1.15f, 0.3f));
            var window = Anchor(anchorsRoot, "DriverWindow", new Vector3(-0.3f, 1.45f, 0.2f), new Vector3(LaneX - 0.5f, 1.15f, 0.4f));
            var hood = Anchor(anchorsRoot, "Hood", new Vector3(LaneX, 2.3f, 5f), new Vector3(LaneX, 0.8f, 2.1f));
            var trunk = Anchor(anchorsRoot, "Trunk", new Vector3(LaneX, 2.1f, -4.6f), new Vector3(LaneX, 0.8f, -1.6f));
            var cargo = Anchor(anchorsRoot, "CargoBay", new Vector3(LaneX + 3f, 2.6f, -2.4f), new Vector3(LaneX, 1.0f, 0.3f));
            // Standing in the pit under the car's rear third, stooped (eyes 0.75 m above the floor, head below the
            // sill), looking up about 30 degrees along the underside towards the front: the officer is under the car
            // rather than peering in from the end wall, and still sees the axles, tank and engine in one frame.
            var pitView = Anchor(anchorsRoot, "PitUnderside", new Vector3(pit.x, -0.55f, PitMin.y + 1.0f), new Vector3(pit.x, 0.35f, PitMin.y + 2.55f));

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
            so.FindProperty("overviewAnchor").objectReferenceValue = booth;
            so.FindProperty("driverWindowAnchor").objectReferenceValue = window;
            so.FindProperty("hoodAnchor").objectReferenceValue = hood;
            so.FindProperty("trunkAnchor").objectReferenceValue = trunk;
            so.FindProperty("cargoBayAnchor").objectReferenceValue = cargo;
            so.FindProperty("pitAnchor").objectReferenceValue = pitView;
            so.ApplyModifiedPropertiesWithoutUndo();
            return qp;
        }

        // ---------------------------------------------------------------- officer (joystick + hotspots)

        private sealed class OfficerParts
        {
            public OfficerMotor Motor;
            public CameraModeDirector Director;
            public ActionBarView View;
            public OfficerActions Actions;
            public InspectionTorch Torch;
            public Transform EntryLever, Desk, PitSide;
        }

        /// <summary>
        /// The officer on foot: a <see cref="CharacterController"/> body moved by the left-thumb joystick and turned by
        /// right-half look-drag on the camera, invisible colliders that keep it inside the compound and out of the
        /// buildings, the camera mode director, the ground points of the fixed hotspots and the context action bar.
        /// It starts on the island beside the booth, facing the entry barrier lever.
        /// </summary>
        private static OfficerParts BuildOfficer(Transform parent, Transform managers, InspectionCameraRig rig)
        {
            BuildOfficerBounds(parent);

            var spots = new GameObject("Hotspots").transform;
            spots.SetParent(parent);
            Vector2 pit = (PitMin + PitMax) * 0.5f;
            var parts = new OfficerParts
            {
                // On the lane side of the barrier housing and a step back from it, so facing the queue the beacon
                // sits at the right edge of the view instead of in the lower middle.
                EntryLever = Point(spots, "Hotspot_EntryLever", new Vector3(3.95f, 0f, EntryZ + 1.6f)),
                Desk = Point(spots, "Hotspot_BoothDesk", new Vector3(-1.2f + BoothShift, 0f, -2.55f)),
                // Clear of the widest car's grown walk box (half width 1.17 plus the officer's 0.75 m), and far enough
                // back that the whole side of the van is in view (at 2.4 m only its middle was). Nothing stands east
                // of the pit up to x 13.5.
                PitSide = Point(spots, "Hotspot_PitSide", new Vector3(pit.x + 3.6f, 0f, pit.y)),
            };

            var camGo = rig.gameObject;
            var look = camGo.AddComponent<LookDragInput>();
            var lookSo = new SerializedObject(look);
            lookSo.FindProperty("pitchLimit").floatValue = 50f;
            lookSo.ApplyModifiedPropertiesWithoutUndo();

            var officer = new GameObject("Officer");
            officer.transform.SetParent(managers);
            officer.transform.SetPositionAndRotation(new Vector3(0.45f, 0f, -2.7f), Quaternion.Euler(0f, 160f, 0f));
            var body = officer.AddComponent<CharacterController>();
            body.radius = 0.3f;
            body.height = 1.7f;
            body.center = new Vector3(0f, 0.85f, 0f);
            body.stepOffset = 0.2f;
            body.skinWidth = 0.03f;
            body.minMoveDistance = 0f;
            var joystick = officer.AddComponent<VirtualJoystick>();
            parts.Motor = officer.AddComponent<OfficerMotor>();
            var motorSo = new SerializedObject(parts.Motor);
            motorSo.FindProperty("viewCamera").objectReferenceValue = camGo.transform;
            motorSo.FindProperty("look").objectReferenceValue = look;
            motorSo.FindProperty("joystick").objectReferenceValue = joystick;
            motorSo.ApplyModifiedPropertiesWithoutUndo();

            parts.Director = officer.AddComponent<CameraModeDirector>();
            var directorSo = new SerializedObject(parts.Director);
            directorSo.FindProperty("officer").objectReferenceValue = parts.Motor;
            directorSo.FindProperty("rig").objectReferenceValue = rig;
            directorSo.ApplyModifiedPropertiesWithoutUndo();

            // Hand torch on the camera for close-ups. "Important" so it is never dropped by the phone's limit of four
            // extra lights per object, which left the car's underside black.
            var torchLight = new GameObject("InspectionTorch").AddComponent<Light>();
            torchLight.transform.SetParent(camGo.transform, false);
            torchLight.transform.localPosition = new Vector3(0.12f, -0.08f, 0f);
            torchLight.type = LightType.Spot;
            torchLight.spotAngle = 62f;
            torchLight.innerSpotAngle = 30f;
            torchLight.color = new Color(1f, 0.93f, 0.82f);
            torchLight.intensity = 2.4f;
            torchLight.range = 6f;
            torchLight.shadows = LightShadows.None;
            torchLight.renderMode = LightRenderMode.ForcePixel;
            parts.Torch = torchLight.gameObject.AddComponent<InspectionTorch>();
            var torchSo = new SerializedObject(parts.Torch);
            torchSo.FindProperty("director").objectReferenceValue = parts.Director;
            torchSo.ApplyModifiedPropertiesWithoutUndo();

            parts.View = officer.AddComponent<ActionBarView>();
            parts.Actions = officer.AddComponent<OfficerActions>();
            return parts;
        }

        /// <summary>
        /// Invisible walls for the officer (scene props carry no colliders): the compound edge from the outbound verge
        /// to the compound's east side and from the queue road to the border fence, the booth, the pit, the canopy
        /// columns, the impound lot and each building by its rendered bounds.
        /// </summary>
        private static void BuildOfficerBounds(Transform parent)
        {
            var root = new GameObject("OfficerBounds").transform;
            root.SetParent(parent);
            void Wall(string name, Vector3 centre, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root);
                go.transform.position = centre;
                go.AddComponent<BoxCollider>().size = size;
            }

            const float west = -8.5f + WestShift, east = 22f + EastShift, south = -30.5f;
            float north = FenceZ - 0.6f;
            Wall("Edge_West", new Vector3(west, 1f, (south + north) * 0.5f), new Vector3(0.4f, 2f, north - south));
            Wall("Edge_East", new Vector3(east, 1f, (south + north) * 0.5f), new Vector3(0.4f, 2f, north - south));
            Wall("Edge_South", new Vector3((west + east) * 0.5f, 1f, south), new Vector3(east - west, 2f, 0.4f));
            Wall("Edge_North", new Vector3((west + east) * 0.5f, 1f, north), new Vector3(east - west, 2f, 0.4f));

            Wall("Booth", new Vector3(-1.65f + BoothShift, 1f, 0.3f), new Vector3(3.0f, 2f, 4.2f));
            Vector2 pitMid = (PitMin + PitMax) * 0.5f, pitSize = PitMax - PitMin;
            Wall("Pit", new Vector3(pitMid.x, 1f, pitMid.y), new Vector3(pitSize.x + 0.3f, 2f, pitSize.y + 0.3f));
            foreach (var c in CanopyColumns())
                Wall("CanopyColumn", new Vector3(c.x, 1f, c.z), new Vector3(0.56f, 2f, 0.56f));
            foreach (var mast in FloodMasts)
                Wall("FloodMast", new Vector3(mast.x, 1f, mast.y), new Vector3(0.6f, 2f, 0.6f));
            Wall("ImpoundLot", new Vector3(16f + EastShift, 1f, -13.5f), new Vector3(8.2f, 2f, 11.2f));

            foreach (var name in new[] { "CustomsOffice", "SearchHangar", "DetentionBlock", "StaffTrailer", "Kiosk" })
            {
                var go = GameObject.Find(name);
                if (go == null)
                {
                    Debug.LogWarning($"[BorderCheck] Officer bounds: no '{name}' in the scene");
                    continue;
                }
                var b = PolyHavenProps.WorldBounds(go.GetComponentsInChildren<Renderer>());
                Wall("Building_" + name, new Vector3(b.center.x, 1f, b.center.z), new Vector3(b.size.x, 2f, b.size.z));
            }
        }

        /// <summary>
        /// The shift and its screens: the save, the shift director (decree, drivers, decisions), the TextMeshPro UI,
        /// and the hotspot actions that connect the officer to them.
        /// </summary>
        /// <summary>Where passport photos are taken: far above the post, out of every gameplay view.</summary>
        private static readonly Vector3 PhotoBoothPosition = new Vector3(0f, 300f, 0f);
        private const int PhotoLayer = 31;

        /// <summary>
        /// A plain backdrop, a soft key light and a portrait camera that renders only the photo layer. The booth poses
        /// each traveller's driver model once and prints it into the passport photo box.
        /// </summary>
        private static void BuildPhotoBooth(Transform managers, DriverRoster drivers)
        {
            var root = new GameObject("PassportPhotoBooth");
            root.transform.SetParent(managers);
            root.transform.position = PhotoBoothPosition;

            var head = new GameObject("HeadMark").transform;
            head.SetParent(root.transform, false);

            var camGo = new GameObject("PhotoCamera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, 0.9f);
            camGo.transform.LookAt(head.position + Vector3.down * 0.06f);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.74f, 0.77f, 0.78f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 3f;
            cam.cullingMask = 1 << PhotoLayer;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            backdrop.name = "Backdrop";
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());
            backdrop.layer = PhotoLayer;
            backdrop.transform.SetParent(root.transform, false);
            backdrop.transform.localPosition = new Vector3(0f, -0.1f, -0.45f);
            backdrop.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
            var backdropRenderer = backdrop.GetComponent<MeshRenderer>();
            backdropRenderer.sharedMaterial = Flat("M_PhotoBackdrop", new Color(0.72f, 0.75f, 0.76f), 0.05f);
            backdropRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(root.transform, false);
            key.transform.localPosition = new Vector3(-0.45f, 0.35f, 0.7f);
            key.type = LightType.Point;
            key.range = 3f;
            key.intensity = 2.2f;
            key.color = new Color(1f, 0.96f, 0.9f);
            key.shadows = LightShadows.None;
            key.cullingMask = 1 << PhotoLayer;
            key.renderMode = LightRenderMode.ForcePixel;

            var booth = root.AddComponent<PassportPhotoBooth>();
            var so = new SerializedObject(booth);
            so.FindProperty("roster").objectReferenceValue = drivers;
            so.FindProperty("photoCamera").objectReferenceValue = cam;
            so.FindProperty("headMark").objectReferenceValue = head;
            so.FindProperty("photoLayer").intValue = PhotoLayer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildShift(Transform managers, VehicleQueueController queue, ShiftAtmosphereController atmosphere,
            OfficerParts officer, TmpSetup.Faces faces, GameObject[] contraband)
        {
            var shift = new GameObject("Shift").AddComponent<ShiftController>();
            shift.transform.SetParent(managers);
            var shiftSo = new SerializedObject(shift);
            shiftSo.FindProperty("queue").objectReferenceValue = queue;
            shiftSo.FindProperty("atmosphere").objectReferenceValue = atmosphere;
            shiftSo.FindProperty("plateFont").objectReferenceValue = faces.PaperBold;
            shiftSo.FindProperty("plateBacking").objectReferenceValue = Flat("M_PlateCard", new Color(0.86f, 0.85f, 0.8f), 0.3f);
            SetArray(shiftSo.FindProperty("contrabandProps"), contraband);
            var drivers = DriverModels.BuildRoster();
            shiftSo.FindProperty("drivers").objectReferenceValue = drivers;
            shiftSo.ApplyModifiedPropertiesWithoutUndo();
            BuildPhotoBooth(managers, drivers);

            var ui = new GameObject("GameUi").AddComponent<GameUi>();
            ui.transform.SetParent(managers);
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("hudFont").objectReferenceValue = faces.Hud;
            uiSo.FindProperty("hudFontBold").objectReferenceValue = faces.HudBold;
            uiSo.FindProperty("paperFont").objectReferenceValue = faces.Paper;
            uiSo.FindProperty("paperFontBold").objectReferenceValue = faces.PaperBold;
            uiSo.FindProperty("shift").objectReferenceValue = shift;
            uiSo.FindProperty("director").objectReferenceValue = officer.Director;
            uiSo.FindProperty("officer").objectReferenceValue = officer.Motor;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            var actionsSo = new SerializedObject(officer.Actions);
            actionsSo.FindProperty("queue").objectReferenceValue = queue;
            actionsSo.FindProperty("shift").objectReferenceValue = shift;
            actionsSo.FindProperty("director").objectReferenceValue = officer.Director;
            actionsSo.FindProperty("officer").objectReferenceValue = officer.Motor;
            actionsSo.FindProperty("view").objectReferenceValue = officer.View;
            actionsSo.FindProperty("ui").objectReferenceValue = ui;
            actionsSo.FindProperty("torch").objectReferenceValue = officer.Torch;
            actionsSo.FindProperty("entryLever").objectReferenceValue = officer.EntryLever;
            actionsSo.FindProperty("deskSpot").objectReferenceValue = officer.Desk;
            actionsSo.FindProperty("pitSpot").objectReferenceValue = officer.PitSide;
            actionsSo.ApplyModifiedPropertiesWithoutUndo();

            // Development smoke test; does nothing without the -autoplay launch argument.
            var auto = shift.gameObject.AddComponent<ShiftAutoPlay>();
            var autoSo = new SerializedObject(auto);
            autoSo.FindProperty("shift").objectReferenceValue = shift;
            autoSo.FindProperty("queue").objectReferenceValue = queue;
            autoSo.FindProperty("ui").objectReferenceValue = ui;
            autoSo.FindProperty("director").objectReferenceValue = officer.Director;
            autoSo.FindProperty("officer").objectReferenceValue = officer.Motor;
            autoSo.FindProperty("entryLever").objectReferenceValue = officer.EntryLever;
            autoSo.FindProperty("pitSpot").objectReferenceValue = officer.PitSide;
            autoSo.FindProperty("actions").objectReferenceValue = officer.Actions;
            autoSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform Point(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent);
            t.position = position;
            return t;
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
        /// Customs compound on the inbound (right) side: a two-storey customs office facing the yard road, an arched
        /// vehicle-search hangar between it and the impound, and a low detention block south of the impound. The staff
        /// trailer and the guard hut stand on the west verge (<see cref="BuildGuardPost"/>). Footprints are kept apart
        /// (checked with a top-down probe, 2026-12-19): impound fence z -8 &lt; hangar &lt; office &lt; border fence z 18.8.
        /// </summary>
        private static void BuildCompound(Transform parent, Mats m)
        {
            var root = new GameObject("Compound").transform;
            root.SetParent(parent);
            var office = BuildingKit.Place("MidCity_Commercial_4", root, new Vector3(16.2f + EastShift, 0f, 9.9f), 90f, "CustomsOffice");
            var ob = PolyHavenProps.WorldBounds(office.GetComponentsInChildren<Renderer>());

            // The border fence runs north of the whole compound, so the office, impound and detention are inside it.
            BorderFence("Fence_East", root, new Vector3(4.8f, 0f, FenceZ), new Vector3(46f, 0f, FenceZ), m);

            // Warm glowing interior window panes on the road-facing Customs Office facade so the building feels occupied.
            float wx = ob.min.x - 0.05f;
            Quad("OfficeLitWin_TopL", root, new Vector3(wx, ob.min.y + 4.85f, ob.center.z - 2.1f), new Vector2(1.55f, 1.35f), 90f, m.WindowLitWarm);
            Quad("OfficeLitWin_TopR", root, new Vector3(wx, ob.min.y + 4.85f, ob.center.z + 2.0f), new Vector2(1.55f, 1.35f), 90f, m.WindowLitWarm);
            Quad("OfficeLitWin_LowL", root, new Vector3(wx, ob.min.y + 1.95f, ob.center.z - 2.1f), new Vector2(1.55f, 1.45f), 90f, m.WindowLitWarm);
            var officeGlow = new GameObject("CustomsOffice_PorchLight").AddComponent<Light>();
            officeGlow.transform.SetParent(root, false);
            officeGlow.transform.position = new Vector3(wx - 0.6f, ob.min.y + 3.4f, ob.center.z);
            officeGlow.type = LightType.Point;
            officeGlow.color = Amber;
            officeGlow.intensity = 6.5f;
            officeGlow.range = 10f;
            officeGlow.shadows = LightShadows.None;

            // Enamel customs sign over the ground-floor windows on the road side.
            Box("Sign_Customs_Board", root, new Vector3(ob.min.x - 0.04f, 3.55f, ob.center.z), new Vector3(0.06f, 0.82f, 5.3f), m.PaintedMetal);
            Quad("Sign_Customs", root, new Vector3(ob.min.x - 0.075f, 3.55f, ob.center.z), new Vector2(5.2f, 0.8f), 90f, m.SignCustoms);

            // Flags in front of the office; the middle pole lost the old flag and nobody has a new one yet.
            FlagPole(root, "OfficeFlag_S", new Vector3(ob.min.x - 2.2f, 0f, ob.center.z + 1.5f), 30f, m);
            FlagPole(root, "OfficeFlag_Bare", new Vector3(ob.min.x - 2.2f, 0f, ob.center.z + 4f), 0f, m, bare: true);
            FlagPole(root, "OfficeFlag_N", new Vector3(ob.min.x - 2.2f, 0f, ob.center.z + 6.5f), 35f, m);

            var detention = BuildingKit.Place("Rural_StoreSmall_3", root, new Vector3(14.1f + EastShift, 0f, -23.2f), 90f, "DetentionBlock");
            var db = PolyHavenProps.WorldBounds(detention.GetComponentsInChildren<Renderer>());
            Quad("DetentionLitWin", root, new Vector3(db.min.x - 0.05f, db.min.y + 1.6f, db.center.z), new Vector2(1.1f, 0.9f), 90f, m.WindowLitWarm);
            NameBoard(root, "Board_Detention", new Vector3(db.min.x, db.min.y + 2.75f, db.center.z), 2.4f, 90f, m.BoardDetention, m);

            // At 0.8 scale (10 x 7.5 m, still tall enough for the GAZ) it fits between the impound fence and the office.
            var hangar = BuildingKit.Place("Rural_QuonsetHut_1", root, new Vector3(15.55f + EastShift, 0f, -2.8f), 90f, "SearchHangar", 0.8f);
            var hb = PolyHavenProps.WorldBounds(hangar.GetComponentsInChildren<Renderer>());
            PolyHavenProps.Place("rollershutter_door", root, new Vector3(hb.min.x - 0.05f, 0f, hb.center.z), -90f, name: "HangarShutter");
            NameBoard(root, "Board_Hangar", new Vector3(hb.min.x, 3.05f, hb.center.z), 2.6f, 90f, m.BoardHangar, m);
            var hangarLamp = new GameObject("HangarApronLight").AddComponent<Light>();
            hangarLamp.transform.SetParent(root, false);
            hangarLamp.transform.position = new Vector3(hb.min.x - 1.2f, 3.6f, hb.center.z);
            hangarLamp.type = LightType.Point;
            hangarLamp.color = Amber;
            hangarLamp.intensity = 7f;
            hangarLamp.range = 11f;
            hangarLamp.shadows = LightShadows.None;
        }

        /// <summary>
        /// The guard post on the west verge, in the clearing behind the leaning concrete fence (a panel is missing
        /// opposite it): the old guard house where the officer ends the shift and the staff trailer beside it.
        /// </summary>
        private static void BuildGuardPost(Transform parent, Mats m)
        {
            var root = new GameObject("GuardPost").transform;
            root.SetParent(parent);
            var house = BuildingKit.Place("Rural_HouseOld_1", root, new Vector3(-18.1f, 0f, -6.6f), 0f, "GuardHouse");
            var trailer = BuildingKit.Place("Rural_TrailerH_2", root, new Vector3(-16.4f, 0f, -16.1f), 0f, "StaffTrailer");
            var gb = PolyHavenProps.WorldBounds(house.GetComponentsInChildren<Renderer>());
            var tb = PolyHavenProps.WorldBounds(trailer.GetComponentsInChildren<Renderer>());
            // Boards face the road over the 2 m concrete fence.
            NameBoard(root, "Board_GuardPost", new Vector3(gb.max.x, 2.75f, gb.center.z), 2.2f, -90f, m.BoardGuardPost, m);
            NameBoard(root, "Board_Staff", new Vector3(tb.max.x, 1.75f, tb.center.z), 1.1f, -90f, m.BoardStaff, m);

            // Lived in: a stove pipe with smoke, the east window on the south wall lit, and a bench under it where the
            // alley from the fence gap arrives. The kit mesh's south wall stands at z -9.85 (its bounds include the
            // roof overhang) and that window spans x -16.85..-16.17, y 1.43..2.55, measured from the mesh.
            var pipeAt = new Vector3(gb.min.x + 1.4f, gb.max.y - 0.5f, gb.center.z + 1.6f);
            Cylinder("GuardHouse_StovePipe", root, pipeAt, new Vector3(0.18f, 0.9f, 0.18f), m.Rust);
            BuildChimneySmoke(root, pipeAt + Vector3.up * 0.95f);
            const float southWallZ = -9.85f;
            Quad("GuardHouse_LitWin", root, new Vector3(-16.51f, 1.99f, southWallZ - 0.03f), new Vector2(0.62f, 1.04f), 0f, m.WindowLitWarm);
            var bench = new GameObject("GuardHouse_Bench").transform;
            bench.SetParent(root, false);
            bench.position = new Vector3(-16.6f, 0f, southWallZ - 0.3f);
            Box("Seat", bench, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.05f, 0.38f), m.Wood);
            Box("Back", bench, new Vector3(0f, 0.75f, 0.17f), new Vector3(1.5f, 0.3f, 0.04f), m.Wood);
            foreach (float lx in new[] { -0.65f, 0.65f })
                Box("Leg", bench, new Vector3(lx, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.34f), m.Rust);
        }

        private static Material PosterA() => Tex("M_Bill_Customs", "Env/T_Poster_A", Color.white, 0.15f, alphaClip: true);
        private static Material PosterB() => Tex("M_Bill_Border", "Env/T_Poster_B", Color.white, 0.15f, alphaClip: true);

        /// <summary>
        /// Wear and clutter of a post that has stood for years: oil stains where cars wait and stand, a sandbag nest on
        /// the approach verge, a pallet stack behind the impound, and a fire drum the guards keep going by the guard house.
        /// </summary>
        private static void BuildWearAndClutter(Transform parent, Mats m)
        {
            var root = new GameObject("WearAndClutter").transform;
            root.SetParent(parent);

            // Oil stains: one atlas, four cells, a material per cell. Under engines and gearboxes where cars stand
            // (the stop, every queue slot, the pit pad, the impound bays) and a few strays along the lane.
            var oil = new Material[4];
            var oilTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/Generated/Env/T_OilStains.png");
            for (int c = 0; c < 4; c++)
            {
                var mat = GetOrCreateMaterial($"M_Ground_Oil_{c}");
                mat.SetTexture("_BaseMap", oilTex);
                mat.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
                mat.SetTextureOffset("_BaseMap", new Vector2((c % 2) * 0.5f, (c / 2) * 0.5f));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.62f);
                mat.SetFloat("_Metallic", 0f);
                UrpSurface.Transparent(mat, UrpSurface.Blend.Alpha, preserveSpecular: false, -20);
                EditorUtility.SetDirty(mat);
                oil[c] = mat;
            }
            var stains = new List<(Vector3 pos, float size, float yaw)>
            {
                (new Vector3(LaneX + 0.1f, 0.016f, 1.6f), 1.7f, 10f),
                (new Vector3(LaneX - 0.2f, 0.016f, -0.6f), 1.1f, 75f),
                (new Vector3((PitMin.x + PitMax.x) * 0.5f + 1.2f, 0.07f, PitMax.y + 0.4f), 1.2f, 140f),
                (new Vector3(21.8f + 2.0f, 0.02f, -12.2f), 1.4f, 30f),
                (new Vector3(21.8f + 2.0f, 0.02f, -15.5f), 1.2f, 200f),
                (new Vector3(LaneX + 0.6f, 0.016f, -30.5f), 0.9f, 300f),
                (new Vector3(-7.4f, 0.016f, -24f), 1.0f, 60f),
            };
            for (int i = 0; i < QueueSlots; i++)
                stains.Add((new Vector3(LaneX + (i % 2 == 0 ? 0.15f : -0.2f), 0.016f, EntryZ - 3.5f - i * QueueSpacing + 1.3f), 1.3f + (i % 3) * 0.2f, i * 67f));
            for (int i = 0; i < stains.Count; i++)
            {
                var (pos, size, yaw) = stains[i];
                var q = Quad($"OilStain_{i}", root, pos, new Vector2(size, size), 0f, oil[i % 4]);
                q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            }

            // Sandbag nest on the east verge of the approach, open to the north, facing arriving traffic.
            var sandbag = Flat("M_Sandbag_Burlap", Hex("#6A604E"), 0.08f);
            var nest = new GameObject("SandbagNest").transform;
            nest.SetParent(root, false);
            var rng = new System.Random(4411);
            void Bag(Vector3 at, float yaw)
            {
                var b = Cylinder("Sandbag", nest, at, new Vector3(0.2f, 0.3f, 0.36f), sandbag);
                b.transform.rotation = Quaternion.Euler(0f, yaw + (float)(rng.NextDouble() * 10 - 5), 90f);
            }
            for (int layer = 0; layer < 3; layer++)
            {
                float y = 0.1f + layer * 0.18f, shift = layer % 2 == 0 ? 0f : 0.28f;
                int front = layer == 2 ? 3 : 4;
                for (int k = 0; k < front; k++) Bag(new Vector3(6.35f + shift + k * 0.56f, y, -14.0f), 0f);
                for (int k = 0; k < 2; k++)
                {
                    Bag(new Vector3(6.05f, y, -13.55f + shift * 0.5f + k * 0.56f), 90f);
                    Bag(new Vector3(8.55f, y, -13.55f + shift * 0.5f + k * 0.56f), 90f);
                }
            }

            // Pallets stacked behind the impound, against the detention block.
            var palletWood = Flat("M_PalletWood", Hex("#7A6A52"), 0.12f);
            for (int p = 0; p < 4; p++)
            {
                var pallet = new GameObject($"Pallet_{p}").transform;
                pallet.SetParent(root, false);
                pallet.SetPositionAndRotation(new Vector3(14.6f, p * 0.145f, -19.6f), Quaternion.Euler(0f, (p % 2) * 4f - 2f, 0f));
                Box("Deck", pallet, new Vector3(0f, 0.13f, 0f), new Vector3(1.2f, 0.022f, 0.8f), palletWood);
                Box("Base", pallet, new Vector3(0f, 0.011f, 0f), new Vector3(1.2f, 0.022f, 0.8f), palletWood);
                foreach (float rz in new[] { -0.34f, 0f, 0.34f })
                    Box("Runner", pallet, new Vector3(0f, 0.07f, rz), new Vector3(1.2f, 0.1f, 0.1f), palletWood);
            }

            // Fire drum in the guard house alley: a rusted drum with a glowing bed of coals, smoke, and a warm light
            // that flickers (the mood dims it by day; the drum's light is one of the post's night lights).
            var drumAt = new Vector3(-18.7f, 0f, -11.25f);
            var drum = new GameObject("FireDrum").transform;
            drum.SetParent(root, false);
            drum.position = drumAt;
            Cylinder("Drum", drum, Vector3.up * 0.45f, new Vector3(0.58f, 0.45f, 0.58f), m.Rust);
            Cylinder("Coals", drum, Vector3.up * 0.84f, new Vector3(0.5f, 0.01f, 0.5f), m.BoothGlow);
            BuildChimneySmoke(drum, Vector3.up * 0.95f);
            var fire = new GameObject("FireLight").AddComponent<Light>();
            fire.transform.SetParent(drum, false);
            fire.transform.position = drumAt + Vector3.up * 1.3f;
            fire.type = LightType.Point;
            fire.color = new Color(1f, 0.55f, 0.24f);
            fire.intensity = 2.2f;
            fire.range = 4.5f;
            fire.shadows = LightShadows.None;
            fire.gameObject.AddComponent<LampFlicker>();
        }

        /// <summary>
        /// An enamel name board on a painted backing plate, mounted flat on a wall at <paramref name="wallPoint"/> and
        /// facing <paramref name="yaw"/> (90 faces -x, -90 faces +x). Width in metres; the boards are 1024 x 288 or
        /// 768 x 288 texels, so the height follows from the texture.
        /// </summary>
        private static void NameBoard(Transform parent, string name, Vector3 wallPoint, float width, float yaw, Material board, Mats m)
        {
            var tex = board.GetTexture("_BaseMap");
            float height = tex != null ? width * tex.height / tex.width : width * 0.28f;
            var normal = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            var plate = Box(name + "_Plate", parent, wallPoint + normal * 0.04f, new Vector3(0.05f, height + 0.08f, width + 0.08f), m.PaintedMetal);
            plate.transform.rotation = Quaternion.Euler(0f, yaw - 90f, 0f);
            Quad(name, parent, wallPoint + normal * 0.07f, new Vector2(width, height), yaw, board);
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
            // The impound lot's bays are left free for the cars the player arrests.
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
