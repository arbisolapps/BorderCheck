# Handoff: Environment texture and detail pass (updated 2026-12-18, Claude env-texture session)

Read `CLAUDE.md` and `AGENT_HANDOFF.md` first. User's ask: *"make the environment better with finer textures so it doesn't look like I just placed some models in the game."*

## Now (2026-12-18)

**Installed, run in Unity and retuned in the editor; not yet seen on the Pixel 7.** Textures from `Tools/TextureGen/staged/` are installed in `Assets/_Project/Art/Textures` (files copied over, `.meta` GUIDs kept). The scene builds without errors (`EnvironmentDetail: 137 targets, 419 wall sides, 93 decal chunks`). Next step: the phone checks listed under "On device" below, then commit and delete `Tools/TextureGen/staged*`.

Shots: `Builds/Shots/env_pass/` (`before/` = original scene, `textures_only/` = new textures with the builder's original lighting, `grade_before/` = textures in, night ambient fix, old grade (PC renderer), `after/` = final (phone renderer); `sheet_textures_A/B.jpg` = before vs textures_only, `sheet_moods_before/after.jpg`, `sheet_moods_overview.jpg` = before vs after, `sheet_officer_lane.jpg` = grade_before vs after). Each mood has `_officer`, `_lane` and `_queue` eye-level shots, and Dusk/NightStorm also `_nopost` (Low tier). No officer/lane shots exist of the original scene. Numbered shots 01-14 and 16 now use GoldenHour (15 is Morning), so they do not match `before/` exactly. `before/` and `grade_before/` were shot on the PC renderer (Forward+, all lights), `after/` on the phone renderer (4 lights per object), so those pairs are not like-for-like; no phone-renderer "before" exists.

What changed in this pass:
- **Detail maps were imported as sRGB.** URP multiplies a detail albedo map x2 and expects it linear; as sRGB, mid grey samples as 0.21 and darkened every detailed surface by more than half (the road too). `ConfigureTextureImports` and `EnvironmentDetail.LoadTexture` now import `T_AsphaltDetail`, `T_EnvTile_DetailMacro` and `T_EnvTile_PaintWear` linear.
- New `T_EnvTile_PaintWear` (generator: `generate_env_detail_textures.py`): grime, drips, sun bleach, rust bloom as a x2 detail layer on barrier arms, line paint, tarred poles, drums, cones, hazard stripes, all signs, the corrugated metal, `M_Concrete_Weathered` and the street-lamp concrete (`PostDressing.LampConcreteMat`).
- Faded paints: barrier red `#9C3328`, barrier white `#C4BDAE`, line paint, cones; lower smoothness. Gravel tint pulls the orange `Gravel043` back to grey chippings.
- Seam-band decals use 24 m cells (125 to 93 decal draws).
- Colour grade and lighting per mood (`ShiftAtmosphereController`): `GradeFor()` sets exposure, contrast, saturation, white balance, colour filter and lift/gain; the volume profile gains `WhiteBalance` and `LiftGammaGain`, bloom is quarter-res with 5 passes, vignette 0.18. Morning: stronger sun, less sky fill and fog (was flat and hazy). Dusk: more sky fill. NightStorm: explicit trilight ambient (the storm sky probe was near black), written to the probe too, so it holds on Low tier, which has no post-processing.
- **Phone light limit.** `ReviewShots` now renders through the "Mobile" quality level (Forward, 4 additional lights per object), like the phone. There the booth interior lamp and the two canopy spots were dropped for nearer lights: the officer's view lost its warm light and the stopped car was lit blue. `BuildBooth` interior lamp: `ForcePixel`, range 2.4, intensity 6.6; canopy spots: `ForcePixel`. Other areas with many lights may still lose one; check on device.
- `cycle.ps1 -ShotsOnly` recaptures shots without rebuilding (for runtime-only changes).

Builder sections edited in this pass (layout untouched): colour constants (`BarrierRed`, `BarrierWhite`), `ConfigureTextureImports`, `CreateMaterials`, `AddEnvironmentDetailLayers`, `CreateVolumeProfile`, `BuildBooth` interior lamp lines, the canopy spot block (`renderMode` only).

Files: `Tools/TextureGen/generate_env_detail_textures.py`, `Tools/Dev/cycle.ps1`, `Editor/BorderPostSceneBuilder.cs`, `Editor/EnvironmentDetail.cs`, `Editor/PostDressing.cs`, `Editor/ReviewShots.cs`, `Scripts/World/ShiftAtmosphereController.cs`, textures under `Art/Textures/` (Concrete049, Concrete034, PaintedPlaster017, PaintedMetal006, Gravel043, Ground109, Asphalt025C, `Generated/Road`, `Generated/Vibe`, new `Generated/Env`), generated `Art/Materials/*.mat`, `Art/Materials/Env/`, `Art/Meshes/Env/`, `Settings/BorderPost_Volume.asset`, `Scenes/BorderPost.unity`. Downloads: none in this pass (Poly Haven CC0 sets came earlier; no credit needed).

On device (Pixel 7, all four `-mood` runs and `-qualityTier low`): night and dusk cars in the queue readable; no milky or crushed blacks; decals not floating or flickering under the canopy lamps at night; booth interior warm and the stopped car lit by the canopy pool; at night, the torch and UV beam on the stopped car and in the pit, and headlight pools on the road under the canopy (five lights are now prioritised there, so any of these can lose a slot); Low tier night still readable without post; FPS against the 50 FPS baseline (93 transparent decal draws).

## Known risks

- 93 transparent decal draws (Lit, Cull Off): overdraw not profiled on the phone.
- Detail scale is per UV unit, so the wall detail repeat varies with box face size.
- Roughness and metalness maps are unused: `Lit()` reads colour, normal, AO and a flat smoothness.
- The grade edits the volume profile instance at runtime; `FindFirstObjectByType<Volume>` assumes one global volume.
- Lift is applied after tonemapping (LDR LUT): small values only (w <= 0.004), or blacks go milky.
- Spruce boughs still look saturated; the grade only tempers them.
- `git stash@{0}` is the deferred APK size pass: do not apply it.
- `ReviewShots` switches to the Mobile quality level; Unity then mirrors the RP asset's MSAA into `QualitySettings.asset` (`antiAliasing: 0` to `2`). Revert that line if it shows up; it is not a real change.

## Not checked

The Pixel 7, `QualityTier.Low` with its mip limit and MSAA (only no-post shots), performance, Android build, decals at close range beyond the shots.

## Judgement calls left for the user

1. AgX tonemapping (in this URP) instead of ACES: softer highlights, worth an A/B on device.
2. Whether to weather the Poly Haven kit-building textures (office, hangar, trailer); only grime decals so far.

## Constraints that still apply

$0 budget, CC0/CC-BY only. Unity stays at 6000.7.0f1. Never hand-edit `BorderPost.unity`. ASTC 6x6, 1K max, decoration behind `TierOptional`.
