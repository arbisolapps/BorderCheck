# Handoff: Environment texture and detail pass (updated 2026-12-17, Claude env-texture session)

Read `CLAUDE.md` and `AGENT_HANDOFF.md` first. User's ask: *"make the environment better with finer textures so it doesn't look like I just placed some models in the game."*

## Now

**Code and scripts are written and compile; textures are generated but NOT installed in `Assets`, the scene is NOT rebuilt, nothing has been rendered.** Next step: install textures (step 1 below), then `Tools/Dev/cycle.ps1` with Unity open in Edit Mode.

The work was moved to another PC before Unity was free, so no before/after shots exist yet. Nothing is committed. The staged textures were copied into git at `Tools/TextureGen/staged/` for the move (see step 1).

## What is done

| Item | State | Verified |
|---|---|---|
| `upgrade_world_textures.py` fixed (Poly Haven keys `Diffuse`, `nor_gl`, `Rough`, `AO`, `arm` were already right; metalness = blue channel of `arm`; no separate Metal key) | Ran OK for all 9 sets | Output files and sizes checked; colour maps eyeballed as a contact sheet |
| Aspect ratio: each file keeps its original pixel size. `Concrete034` and `PaintedPlaster017` are 1024x512, so the square photo is scaled to 512 and tiled 2x (seamless, undistorted, same texel density) | Done | Sizes checked |
| `Concrete034` colour desaturated (the photo is olive) | Done | Eyeballed only |
| Rollershutter atlas overwrite and plaster mottling from the draft: **removed** (rollershutter is a UV atlas; the mottling broke tiling) | Done | n/a |
| `generate_road_textures.py` re-run against the new asphalt (mean road colour ~0.28 sRGB) | Ran OK | Numbers printed only; not seen in engine |
| `generate_env_detail_textures.py` (new): six procedural textures, no downloads | Ran OK | Eyeballed sheet; macro detail range 0.35-0.66 (multiplied x2) |
| `EnvironmentDetail.cs` (new) + hooks | Compiles | Unity's own csc on all Editor sources: no errors. **Never run in Unity** |
| Morning colour grade | Written | Compiles. Never seen |
| Unity import settings (normal maps = NormalMap, roughness/AO non-sRGB) | Existing `.meta` files already have `textureType: 1` for normals and `sRGBTexture: 0` for roughness/AO/normal, and files are replaced in place so the `.meta` GUIDs and settings stay. `ConfigureTextureImports()` also enforces them and ASTC 6x6 on every build | Read from the `.meta` files only; not confirmed in the editor |

## Next, in order

1. **The staged textures are already in git** at `Tools/TextureGen/staged/` (same layout as `Builds/env_stage/`, copied there for the PC move; outside `Assets` so Unity does not import them early). Use that folder as `$S` in steps 3+, and skip regeneration. The 14:10 "before" shots are in `Tools/TextureGen/staged_before_shots/` (JPEG). Delete both folders once the textures are installed and committed. Only if they are missing, regenerate (needs `pip install numpy pillow`; downloads Poly Haven CC0 1K only):
   ```powershell
   cd <repo>\Tools\TextureGen
   $S = "<repo>\Builds\env_stage"
   python -I -X utf8 upgrade_world_textures.py --out $S
   python -I -X utf8 generate_road_textures.py "$S\Generated\Road" "$S\Asphalt025C\Asphalt025C_1K-JPG_Color.jpg"
   python -I -X utf8 generate_env_detail_textures.py "$S\Generated\Env"
   ```
   Alternatively skip staging and write straight into the project: `python -I -X utf8 upgrade_world_textures.py` (default `--out` is the project's `Assets/_Project/Art/Textures`), road generator with `Assets\_Project\Art\Textures\Generated\Road` and the staged asphalt, env generator with `Assets\_Project\Art\Textures\Generated\Env`.
2. **Save "before" shots first** (the pre-change scene): with Unity open in Edit Mode run `Tools/Dev/cycle.ps1`, copy `Builds/Shots/*.png` to `Builds/Shots/env_pass/before/`. (A fallback set from 14:10 on the original PC is not in git.)
3. **Install textures into the project**: copy the contents of `Builds/env_stage/` over `Assets/_Project/Art/Textures/` (same folder names; merge, overwrite), or use the direct-write variant above. Let Unity import (focus the editor).
4. Run `Tools/Dev/cycle.ps1`. Check the console for `[BorderCheck] EnvironmentDetail: N targets, M wall sides, K decal chunks.` and for errors. Open `Assets/_Project/Art/Materials/Env/`, `Art/Meshes/Env/` (generated).
5. **Look and retune** (shots: `01_approach`, `04_inbound_lane`, `09_compound`, `mood_01_morning`, `mood_02_golden_hour`, `mood_04_night_storm`, pit walls, road). Retune only in `BorderPostSceneBuilder.cs`: `CreateMaterials()` tints (e.g. `Color.white * 0.62f` gravel was set for the old textures; new `Concrete049` is dark flat grey, new `Gravel043` is orange-sandy, new `Ground109` is dark mud), `AddEnvironmentDetailLayers()` scales, `RoadMaterial()` (`_DetailAlbedoMap` scale (3,5), normal scale 0.8). Check night does not go too dark with the darker road.
6. Check decals: floating or z-fighting grime, wrong facing (they are Cull Off, lit; a wrong winding makes them dark), visible repeats of the seam bands, litter density. Tune counts/sizes in `EnvironmentDetail.cs`.
7. Morning grade: tune the numbers in `ShiftAtmosphereController.ApplyGrade` (Morning: saturation -14, contrast 14, exposure 0.04, warm filter; other moods keep +8 / 12 / 0.22 / white).
8. Build final shots, make contact sheets under `Builds/Shots/env_pass/` (before vs after), update this file.
9. Verify on the Pixel 7 and in `QualityTier.Low`.

## Files changed or added (commit these for the move)

Source of truth for the other PC. Everything below is in git-trackable paths; **`Builds/` is ignored**.

- `Tools/TextureGen/upgrade_world_textures.py` (new, rewritten)
- `Tools/TextureGen/generate_env_detail_textures.py` (new)
- `Tools/TextureGen/generate_road_textures.py` (modified; carries Antigravity's darker-road edit, re-run once)
- `Assets/_Project/Editor/EnvironmentDetail.cs` (new; also commit its `.cs.meta` once Unity creates it)
- `Assets/_Project/Editor/BorderPostSceneBuilder.cs` (modified by me in three places only: end of `CreateMaterials` + new `AddEnvironmentDetailLayers`; one `EnvironmentDetail.Apply(...)` line after `BuildCompound(...)` in `Build()`; `"EnvTile"` added to the repeat-wrap keyword list in `ConfigureTextureImports`). **The file also holds the driver session's uncommitted changes** (`BuildPhotoBooth` etc.), so commit it together with that work
- `Assets/_Project/Scripts/World/ShiftAtmosphereController.cs` (modified: `ApplyGrade`)
- `docs/HANDOFF_ENVIRONMENT_TEXTURES.md` (this file; currently untracked)
- **Not changed yet, will change when step 3/4 run** (commit then): `Assets/_Project/Art/Textures/{Concrete049,Concrete034,PaintedPlaster017,PaintedMetal006,Gravel043,Ground109,Asphalt025C}/*.jpg`, `Art/Textures/Generated/Vibe/T_CorrugatedMetal.png`, `T_CorrugatedMetal_Normal.png`, `T_RustMetal.png`, `Art/Textures/Generated/Road/*.png`, new `Art/Textures/Generated/Env/*.png` (+ `.meta`), new `Art/Materials/Env/*.mat`, `Art/Meshes/Env/*.asset`, rebuilt `Scenes/BorderPost.unity`, and the edited existing materials under `Art/Materials/`.
- Downloaded: Poly Haven CC0 only: `concrete_floor_worn_001`, `concrete_floor_02`, `painted_plaster_wall`, `green_metal_rust`, `rocky_trail_02`, `brown_mud_03`, `asphalt_02`, `worn_corrugated_iron`, `rust_coarse_01` (1K). No credit needed.
- Tool installed on the original PC: Python package `numpy` (needed by the road and env generators).
- Local, ignored, not needed in git: `Builds/env_stage/`, `Builds/chk/`, `Builds/Shots/env_pass/before_1410/`.

## What the new code does (so you can judge it)

`EnvironmentDetail.Apply` runs after `BuildCompound`. It adds temporary mesh colliders to ground-touching Concrete/ConcreteDark/Plaster/PaintedMetal/Rust/Corrugated/Wood objects and the four kit buildings (`CustomsOffice`, `DetentionBlock`, `StaffTrailer`, `SearchHangar`), casts short rays at each side to find the real wall surface, and bakes alpha-blended decals into combined meshes (one per kind and 12 m cell, so mobile per-object light limits stay stable): wall-foot grime, ground halos, rain streaks under roofs (not on the hangar), chipped edges on `Island_Kerb`/`Plinth_*`, mud/dust bands over the seams at x = -12.5, -7.5, 4, 9, and leaf litter behind `TierOptional` (Medium). Pit walls only get grime on the faces towards the pit centre (hard-coded (7, 8.2) in `PitCentre`). Second detail layer: `T_EnvTile_DetailMacro` on Concrete, ConcreteDark, Plaster (per face of a box) and Gravel, Mud (per metre).

## Known risks

- **Never executed in Unity.** Expect tuning: decal facing/winding, floating decals on the kit buildings (curved hangar gets only a ground halo), z-fighting at y = 0.016-0.022, over-dark halos.
- Detail scale is per UV unit: boxes map 0..1 per face, so the wall detail repeat varies with face size; `Shoulder_Gravel_L` is a Box with custom tiling, so its metre-scale detail is nearly flat there (harmless tint).
- `Concrete049` new texture is flat dark grey with scratches (much less pebble-dash, but also less character); the grime layers carry the character. `Gravel043` and `Ground109` change colour a lot (orange-sandy and dark mud); tints were set for the old ones.
- Roughness and metalness maps are downloaded but unused: `Lit()` only reads colour, normal, AO and a flat smoothness.
- Morning grade edits the volume's profile instance at runtime (no asset written). `FindFirstObjectByType<Volume>` assumes a single global volume.
- The wall/ground decals use transparent Lit, Cull Off; overdraw is small but unmeasured. Not profiled.
- `Concrete034` colour is desaturated by a guess (0.45).
- Spruce boughs still look cartoon-saturated; the Morning grade is the only intervention so far.
- APK size pass is deferred by the user's choice; do not mix it in. `git stash@{0}` is that pass: do not apply it. New textures here are all at 1K or less (road macros are 2K in the editor, 1K on Android).

## Not checked

Everything in-engine: import settings in the editor, how any texture, decal or grade looks, all four moods, `QualityTier.Low`, the Pixel 7, performance, Android build, the original rollershutter and kit-building textures (untouched). The "Checked" items are only those in the table above.

## Judgement calls left for the user

1. Two edits outside the originally allowed files: the one-line hook and the keyword in `BorderPostSceneBuilder.cs`, and the grade in `ShiftAtmosphereController.cs`. Keep or move.
2. The 2x tiling approach for the 1024x512 sets (finer, 2x repeat inside a tile) instead of stretching or cropping.
3. Whether to also weather the Poly Haven kit-building textures (office, hangar, trailer); only grime decals so far.

## Constraints that still apply

$0 budget, CC0/CC-BY only. Unity stays at 6000.7.0f1. Never hand-edit `BorderPost.unity`. ASTC 6x6, 1K max, decoration behind `TierOptional`. Do not touch driver files (`Art/Models/Drivers`, `Scripts/Vehicle/Driver*`, `PassportPhotoBooth.cs`, `DocumentsView.cs`, `DriverModels.cs`, `CloseUpShots.cs`, `VehiclePrefabs.cs`, `BuildPhotoBooth`).

## Other open items (not mine)

Driver models (Mixamo downloads, renderpeople licence), rear plate floating on `Veh_FairheavenSW84` (`VehiclePlate.cs`), Milestone C upgrade system.

## Paste-ready prompt

```text
Read CLAUDE.md, AGENT_HANDOFF.md and docs/HANDOFF_ENVIRONMENT_TEXTURES.md and follow its "Next, in order" list from step 1. Do not commit unless I ask. Report with what was and was not checked.
```
