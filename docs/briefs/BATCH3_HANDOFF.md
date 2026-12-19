# Batch 3 handoff: sky and depth (D5, D6, D8)

Branch `claude/visual-pass-batch3-841365`, cut from `visual-pass` at `6e4f126`. Plan: `docs/PLAN_VISUAL_PASS.md` (batch 3), brief: `docs/briefs/VISUAL_PASS_WORKER_HANDOFF.md` (batch 3).

**Now:** D5, D6 and D8 written and committed, none compiled. Next: the fixer merges this branch after batch 2, compiles, runs the steps below on the Pixel, and the owner decides D8.

**Written in write-only mode.** Batch 2 was being built in parallel in the main checkout, which held the only Unity editor and the Pixel. Nothing here has been compiled, imported or run in Unity. The cloud texture generator was run (Python only).

## What changed, per commit

1. **Cloud texture (D5).** `Tools/TextureGen/generate_sky_clouds.py` writes `T_CloudDeck.png` (1024, RGB, linear data, tiles both ways, fixed seed). Only that PNG is copied to `Assets/_Project/Art/Sky/`. It sits outside `Art/Textures/` on purpose: `ConfigureTextureImports` would otherwise force it to Clamp and sRGB on every rebuild. R: big cloud masses (median 0.48). G: finer torn wisps. B: soft blur of R (spare). The script checks that each channel tiles.

2. **Cloud dome (D5).**
   - `Shaders/CloudDome.shader` (`BorderCheck/CloudDome`): unlit, alpha blended, `Queue = Transparent-400` (after the skybox, before rain sheets and glass), no depth write, `Cull Off`. A unit hemisphere scaled to `_Radius` (200 m) and centred on `_WorldSpaceCameraPos` in the vertex shader, so it follows every camera (review camera and reflection probes included) with no script. Everything nearer than 200 m hides it. Two layers from one texture: R masses (slow), G wisps (faster, a different direction) eroding R. `_Cover` moves the threshold; above 0.85 the sky closes completely. Thick cloud darkens towards `_ShadeColor`, so a closed rain sky still shows shape. Thin cloud towards the sun picks up `_MainLightColor`. The lower edge lerps to `unity_FogColor`, then fades out by elevation 0-8 degrees, so the skybox's haze takes the horizon. Scene fog is not applied to it.
   - `Scripts/World/CloudDome.cs`: the per-mood cloud table (`LookFor`, starting values, colours gamma) and `Apply(mood, overcast, goldenSunVariant)`. Overcast (0 dry, 0.6 drizzle, 1 rain) closes the sky fully from 0.6, darkens the clouds and speeds them up 1.6x. Values go through a `MaterialPropertyBlock`, never the material asset. Low tier: `_LayerTwo = 0`, one texture sample.
   - `ShiftAtmosphereController`: new field `cloudDome`; `ApplyWeatherLight` calls `cloudDome.Apply` with the **raw** overcast in every mood (the sky closes in Dusk drizzle and NightStorm rain too; their light stays as approved). Lightning sets a flash on the clouds in step with the sun (2.2, 0.6, 1.6, 0).
   - `Editor/SkyDome.cs`: builds the `CloudDome` object under `--- LIGHTING & ATMOSPHERE ---`, with static flags cleared, shadows, probes and motion vectors off, `TierOptional` at **Low** (see questions), the material `Art/Materials/M_CloudDome.mat`, mesh `Art/Meshes/M_SkyDome.asset` (written only when missing; delete it to rebuild the shape; bounds 2000 m so it is never culled), and the texture import (sRGB off, Repeat, mipmaps, bilinear, 1024, Android ASTC 6x6, only written when different).
   - `BorderPostSceneBuilder.Build`: one line after `BuildShiftAtmosphere`: `SkyDome.Build(lighting.transform, ...)`.

3. **Ambient occlusion (D6).**
   - Found while reading the URP 17.7 package: **SSAO is driven by the volume stack.** The renderer feature only switches the effect on; its own settings are inert. And `Assets/Settings/DefaultVolumeProfile.asset` already carries an active SSAO override (intensity 0.4, depth normals, full resolution, before opaque), so the moment the feature exists AO runs on every tier with those values unless the scene volume says otherwise. "Off" therefore has to be intensity 0 on the scene volume, not a disabled override.
   - `Editor/AmbientOcclusionSetup.cs`, menu **BorderCheck/Setup Ambient Occlusion (SSAO, High tier)**, safe to run again: adds the `ScreenSpaceAmbientOcclusion` feature to `Assets/Settings/Mobile_Renderer.asset` as URP's own renderer inspector does (hidden sub-asset plus `m_RendererFeatures` and `m_RendererFeatureMap`), and writes the settings as an override, every parameter overridden, into `Assets/_Project/Settings/BorderPost_Volume.asset` (the builder reloads that asset, so it survives rebuilds). Settings: SSAO (not GTAO), Custom quality, depth source, normals Medium, downsample on, after opaque, 4 samples, interleaved gradient noise, Gaussian blur, intensity 0.6, radius 0.25 m, falloff 40 m. **BorderCheck/Remove Ambient Occlusion (SSAO)** takes both out again if the fps line fails.
   - `Scripts/Core/AmbientOcclusionSwitch.cs`: `Refresh()` sets the SSAO intensity on the scene volume's runtime profile to the authored value when High tier, thermal level 0 and no `-noao`; otherwise 0. Not set up means off. It logs `[BorderCheck] Ambient occlusion on|off (...)`.
   - `DeviceQuality.Apply` calls it once the tier is known; `ThermalGovernor.Apply` on every level change (so level 1 or above turns it off, cooling back to 0 turns it on).
   - `ReviewShots`: the `*_nopost` editor shots (stand-ins for Low tier) zero the SSAO intensity in memory around the two snaps and restore it.
   - The builder is not touched for D6.

4. **GoldenHour sun variant (D8), not shipped.**
   - `ShiftAtmosphereController`: a `case ShiftMood.GoldenHour when _goldenSunVariant:` arm in front of the approved GoldenHour case, which is untouched and stays the default. Reached only with the launch switch **`-goldensun`** (`GoldenSunSwitch`), read in `ApplyMood`. Variant: sun `#FFAE6B` at 2.3, elevation 7 degrees instead of 13 (shadows about 1.9 times as long, same direction), shadow strength 0.85, sky exposure 0.66, warm sky tint (0.95, 0.88, 0.80), ambient 0.72, warm haze fog `#9A8E80` at 0.0078; lamps and windows as approved. Its own grade (`GradeFor(mood, goldenSunVariant)`: white balance +6, saturation +6) and its own clouds (`CloudDome.LookFor`: warm-lit, less cover, stronger sun glow). It logs `GoldenHour sun variant (D8, -goldensun): not the approved look`. Rain over it still dims the sun as in batch 1.
   - `Editor/GoldenSunVariantMenu.cs`: **BorderCheck/Dev/GoldenHour Sun Variant (D8, not approved)**, a tick that adds or removes `-goldensun` in this editor session's launch arguments, so Capture Review Shots, Capture Close-up Shots and Play mode show the variant. `BorderCheck/Dev/Autoplay In Editor` and `Stop Editor Autoplay` overwrite or erase those arguments, so tick it again after using them.

5. **Review fixes.** `1a8748c`: the `*_nopost` AO swap now changes the profile the scene volume renders with (once the mood grade reads `Volume.profile`, in edit mode too, the volume ignores the asset). `8d6b262`: a mood or weather change ends a cloud flash that a stopped lightning routine would have left on.
6. **`Tools/Dev/ao_fps.ps1`** (written, parse-checked, never run): the D6 frame-rate A/B on the fixed views, each launched with and without `-noao`, uncapped and dry; prints the median of the `FPS avg` lines per view and run, and the AO log line, and appends to `Builds/Device/ao_fps.txt`.

## Not sure of (cannot compile here)

- `MaterialPropertyBlock.SetColor` converting gamma colours to linear in a linear project (the rain-sheet tint already relies on it). If the clouds look washed out, that is the first suspect.
- The switch-expression arm `ShiftMood.GoldenHour when goldenSunVariant` (C# 9 pattern with a guard) in `CloudDome.LookFor`.
- `_MainLightPosition` and `_MainLightColor` being set for a transparent unlit pass in the review-shot camera's `cam.Render()` and in realtime reflection probe renders. They are declared through `Core.hlsl` (checked in the URP 17.7 package source).
- Realtime road probes are `OnAwake`: they may capture the dome before the first `Apply` (shader defaults) and never refresh with the weather. Check a wet farroad picture for a cloud reflection that does not match the sky.
- `AssetDatabase.TryGetGUIDAndLocalFileIdentifier` returning the feature's local id straight after `AddObjectToAsset` (copied from URP's `ScriptableRendererDataEditor.AddComponent`, which does the same). If the map entry is 0, URP still works; only its lost-reference recovery would not.
- Whether URP's shader stripping now keeps SSAO variants of the Lit shader even though AO runs after opaque (build size and build time). Compare the APK size with 113.8 MB.
- `Volume.profile` at `DeviceQuality.Awake` (order -100): it makes the runtime copy before `ShiftAtmosphereController` grades it; both use the same copy afterwards.
- With the native render pass on (`m_UseNativeRenderPass: 1`), SSAO after opaque breaks pass merging and needs the depth texture copied. That is the expected cost to measure, not a fault.
- `UNITY_BRANCH` on a uniform float (`_LayerTwo`) compiling to a real branch on GLES3 and Vulkan; at worst both samples run on Low.

- Read in the package source and relied on: the SSAO override's public setters only set `.value` (so `SetAllOverridesTo(true)` is needed and is called); `Volume.profile` copies the shared profile on first read and the volume then renders from the copy (`profileRef`).
- Used without reading their source: `TextureImporter.alphaSource = None` on an RGB PNG; `MotionVectorGenerationMode.ForceNoMotion` and `allowOcclusionWhenDynamic` on the dome renderer; `SerializedProperty.DeleteArrayElementAtIndex` on an object-reference array after nulling the element (the Remove menu); `VolumeProfile.Remove<T>` followed by `DestroyImmediate(component, true)` on the sub-asset; the `"Queue" = "Transparent-400"` tag form; a minimal two-line `.meta` (format and GUID only) for the new PNG, scripts and shader, which Unity should complete on import keeping the GUID.
- `case ShiftMood.GoldenHour when _goldenSunVariant:` (a guarded case on an enum constant in a switch statement) ahead of the plain `case ShiftMood.GoldenHour:`.
- `Menu.SetChecked` inside the validate function of `GoldenSunVariantMenu` (common Unity pattern, not used elsewhere in this project).
- A sun at 7 degrees with 36 m shadow distance may show the shadow-distance edge or acne on the apron; check the variant's `stop` and `yard` pictures.

## What the fixer must run and capture

**Setup (desktop, Unity in Edit Mode).**
1. Merge this branch after batch 2. In `BorderPostSceneBuilder.cs` this branch adds one line, the `SkyDome.Build(...)` call after `BuildShiftAtmosphere`. It also edits `ShiftAtmosphereController`, `DeviceQuality`, `ThermalGovernor` and `ReviewShots` (the `*_nopost` block only). The first three were in this branch's lane; `ReviewShots` was not, so check it for a conflict with batch 2 before resolving anything else.
2. Compile: `Tools/Dev/cycle.ps1 -NoShots` and check that `Assembly-CSharp.dll` and `Assembly-CSharp-Editor.dll` were rewritten (`quick_compile.py` does not work on the desktop). Fix forward against the "Not sure of" list.
3. Run **BorderCheck/Setup Ambient Occlusion (SSAO, High tier)** once (`Tools/Dev/editor_cmd.ps1 -Commands "BorderCheck/Setup Ambient Occlusion (SSAO, High tier)" -Done "Ambient occlusion set up"`), then rebuild with shots: `Tools/Dev/cycle.ps1`.
4. Commit, by name: `Assets/Settings/Mobile_Renderer.asset` and `Assets/_Project/Settings/BorderPost_Volume.asset` (the D6 settings, not rebuild noise), the new `Art/Materials/M_CloudDome.mat`, `Art/Meshes/M_SkyDome.asset` and their `.meta`, and the rewritten `Art/Sky/T_CloudDeck.png.meta` (this branch has a minimal meta with a fixed GUID; Unity fills in the importer settings). As always, not the TMP fonts, `QualitySettings.asset`, `UnityConnectSettings.asset`, vehicle prefabs or `BorderPost.unity`.

**Editor checks.**
- `Builds/Shots/mood_01..04_*`: cloud shape in all four moods, with no seam or hard line at the horizon and no cloud showing in front of trees, hills or buildings. Dry views first (D3a).
- `mood_*_rain_lane`: the sky fully covered (NightStorm rain; Dusk drizzle closes it too).
- `mood_03_dusk_*_nopost`, `mood_04_night_storm_*_nopost`: still read, and without AO.
- Tune `CloudDome.LookFor` (colours, cover, speed) here first; the table is starting values chosen without a render.

**Phone (Pixel 7, `BorderCheck/Build Android APK`).** Pass lines are D16 and batch 3's.
- **Ambient occlusion fps (D6):** cool phone (thermal status 0), normal tier: `Tools/Dev/ao_fps.ps1 -Serial <serial>` (five views, GoldenHour dry, 45 s each, with AO then `-noao`). Pass: the median with AO is 55 fps or more on every view (batch 1: 59.5-59.9, the vsync limit, so a cost may only show as a lower median). Normal fixed-view pictures will not show AO: the phone reaches thermal level 1 between launches, which now turns AO off. Pass `-uncapped` for every AO picture. Pictures: `Tools/Dev/fixed_views.ps1 -Out visual_after_batch3_ao -Serial <serial> -Sets morning_dry,goldenhour_dry -Extra "-uncapped"` and `-Out visual_after_batch3_noao ... -Extra "-uncapped -noao"`. If not, run **BorderCheck/Remove Ambient Occlusion (SSAO)**, rebuild and write it down here and in `AGENT_HANDOFF.md`. The plan also drops it if it costs more than 5 fps.
- Logcat must show `Ambient occlusion on (tier High, thermal level 0)` with `-uncapped`, and `off` on `-qualityTier medium` and `-qualityTier low`.
- **Full fixed-view set after batch 3:** `fixed_views.ps1 -Out visual_after_batch3 -Serial <serial>` (all moods and weathers). The sky shows cloud shape in all four moods and is fully covered in every rain set. The wet Dusk and NightStorm skies will differ from `visual_before` on purpose (clouds close over); their ground and light must still match.
- **Low tier (D16):** `Tools/Dev/pixel_autoplay.ps1 -Serial <serial> -Extra "-mood nightstorm -weather rain -qualityTier low"`: median 29 fps or more, memory not above 625 MB (batch 1 already measured 646-665 MB on a warm phone; measure on a cool phone). Logcat: `Ambient occlusion off (tier Low ...)`. A `-noao` run proves nothing on Low (AO is already off there). What Low can still pay for is the feature existing at all (extra shader variants, SSAO resources), and the dome (one layer, its texture about 0.15 MB at Low's half-resolution mips). If Low is over budget, the real A/B is two APKs: one built after **Remove Ambient Occlusion** and one after **Setup**, same sitting. The same goes for APK size and normal-tier memory.
- **Normal tier memory** not above 770 MB, **APK** not above 120 MB (was 113.8 MB), autoplay ends `[AutoPlay] done` with no exceptions.
- **Baselines the clouds change.** Every view with sky in it changes, dry ones included: the `lum.py` figures in `AGENT_HANDOFF.md` (GoldenHour lane luma 82 and so on), the `docs/scene/` reference pictures (D17), and batch 1's line that wet Dusk and NightStorm match `visual_before`. Compare those on crops of ground and buildings (no sky) and record new whole-frame figures as the new baseline. The editor `mood_*` shots will also differ in the sky.
- **Heat:** a cold-start normal-tier `-autoplay -fps` run must reach `Thermal level 1` no sooner than batch 0's 172 s.
- **Lightning:** one NightStorm rain view filmed for 30 s; the clouds flash with the sun.
- **D8 pictures (do not ship):** today's look and the variant side by side in two folders:
  - `fixed_views.ps1 -Out visual_goldenhour_variant\today -Serial <serial> -Views stop,farroad -Sets goldenhour_dry`
  - `fixed_views.ps1 -Out visual_goldenhour_variant\variant -Serial <serial> -Views stop,farroad -Sets goldenhour_dry -Extra "-goldensun"`
  - Editor: tick **BorderCheck/Dev/GoldenHour Sun Variant**, run Capture Review Shots, copy the GoldenHour shots into `Builds/Device/visual_goldenhour_variant/editor_variant/`, untick it and capture again for `editor_today/`.
  - Logcat of the variant run must show `GoldenHour sun variant (D8, -goldensun)`. Then tell the owner the pictures are ready. Nothing to restore: the approved values were never changed.

## Questions for the owner

1. **Clouds on Low-tier phones.** The plan gives every tier the clouds (D5, one layer on Low); the standing rule puts every decoration behind `TierOptional`, which by default removes it on Low. I gave the dome `TierOptional` with its minimum set to Low, so it shows everywhere and can be raised to Medium in one place. **Recommendation:** keep it on Low (one cheap draw that replaces a blank sky) unless the Low budget run says otherwise.
2. **GoldenHour sun (D8, from the plan).** Keep the grey overcast GoldenHour, or ship the low warm sun once the pictures are ready? **Recommendation (the planner's):** the warm sun, for GoldenHour only.
3. **The sky in the approved pictures changes.** Clouds now cover part of every sky, so dry Morning, Dusk and NightStorm no longer match the sky in `docs/scene/scene_pass_2.jpg` and the `docs/scene/2026-12-19_*.jpg` set, and the wet Dusk and NightStorm skies close over (their light is unchanged). **Recommendation:** accept the new skies, judge them on the batch 3 pictures, and hold the ground and buildings to the old references; a flat sky was the fault F3 named.
