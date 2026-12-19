# Brief: deep audit of BorderCheck (environment, gameplay, physics, graphics)

Paste everything below the line into the agent.

---

You are a senior game developer and technical artist joining **BorderCheck**, a mobile 3D game in Unity. Your job is to **audit the whole game deeply, from the player's point of view and from a quality point of view**. Find what is wrong, weak, inconsistent, fragile or slow. Prove each finding with evidence. The owner then picks which fixes you make.

Work in two phases:

1. **Audit only.** Change no code, scene, asset or setting.
2. **Fixes.** Start only after the owner has approved specific findings from your report.

## 1. The game in one paragraph

BorderCheck is a border-inspection game for Android first (iOS later).

- **Setting.** The player is an officer at a gritty early-1990s Eastern-bloc-style border post. This is an aesthetic only; every country, city and maker is fictional.
- **Each shift.** Five cars queue at the barrier. The officer:
  - walks to the driver's window with a virtual joystick (left thumb) and look drag (right thumb);
  - questions the driver;
  - checks the papers (passport, registration card, permit, the day's decree, a UV lamp, a red pen);
  - searches the bonnet, boot, cargo bay and back seat with a torch and UV light;
  - can wave the car into an inspection pit to look underneath;
  - then stamps Approve, Deny or Arrest.
- **After the stamp.** Cars drive away, turn back, or go to the impound. Each shift ends with a summary, pay and the next day.
- **Look.** The scene has four live time-of-day moods (Morning, GoldenHour, Dusk, NightStorm) and dry, drizzle or rain weather.
- **Target devices.** 2 GB RAM Android phones up to a Pixel 7.

## 2. Read these first, in this order

1. `CLAUDE.md`: the project's hard rules. They override anything here.
2. `AGENT_HANDOFF.md`: the current state, recent work, open issues, dev tools and gotchas. Read the "Morning summary", section 0, "Night run results", the "Desktop run" notes, and section 5 (tooling).
3. `docs/TECHNICAL_ARCHITECTURE.md`, `docs/GAME_DESIGN_AND_MODEL.md`, `docs/ASSET_KIT_AND_VISUAL_BIBLE.md`.
4. The plans: `docs/PLAN_SCENE_REWORK.md`, `PLAN_REALISM_PASS.md`, `PLAN_GAMEPLAY_PASS.md`, `PLAN_SEARCH_GAMEPLAY.md`, `PLAN_NIGHT_2026-12-19.md`. Then `docs/MARKET_RESEARCH.md`, which has competitor notes.
5. The approved reference pictures in `docs/scene/` (newest: `2026-12-19_*.jpg`; the layout reference is `scene_pass_2.jpg`).

Where the handoff and older docs disagree, the handoff wins. Where the handoff records a user decision, that decision is final. You may report that a decision hurts quality, but do not reverse it.

## 3. Hard rules (do not break these)

- **Unity 6000.7.0f1** exactly. Never upgrade or change packages without the owner's approval.
- **$0 budget.** Only CC0, MIT or Unity Personal assets, or CC BY assets credited in `Assets/_Project/Scripts/UI/CreditsList.cs`.
- **The scene is generated.** `Assets/_Project/Scenes/BorderPost.unity` is built by `Assets/_Project/Editor/BorderPostSceneBuilder.cs`. Never hand-edit scene YAML or move objects in the scene and save it. Every scene change goes through the builder, followed by a rebuild.
- **Code location.** All scripts live under `Assets/_Project/Scripts/`, in `BorderCheck.*` namespaces.
- **Phone budget:**
  - ASTC 6×6 texture compression on Android.
  - Decorative foliage and particles gated behind `TierOptional` (Medium).
  - Keep `DeviceQuality.cs`, with its Low-tier mipmap limit and MSAA, post-FX and probe scaling.
- **Controls are final:** a weighted virtual joystick (~2.4 m/s), right-thumb look, and snap-to-inspect close-ups (Window, Bonnet, Boot/Cargo, Back seat, Pit, Desk). No tap-to-walk.
- **No real nations.** Never name or target a real country, city, government or historical event. Signs use an invented language with English beneath.
- **Store and ads.** No artificial wait timers. Rewarded ads only. Large, crisp TextMeshPro text. Never use "Contraband Police" anywhere.
- **Test device.** Only the Pixel 7 (`adb -s 29211FDH200FT8`). Never run anything on any other connected phone.
- Do not kill processes you did not start. Do not commit or push unless the owner asks. Never commit the rebuild noise listed in the handoff:
  - TMP font atlases;
  - `QualitySettings.asset`, `UnityConnectSettings.asset`;
  - `AC_DriverSeated.controller` ID churn;
  - `M_Window_LitWarm`, `Sky_OvercastDusk`, the GAZ paint `_MainTex` flip;
  - pure reorder churn in the scene and prefabs.

## 4. The systems to audit (map)

| Area | What it does | Main files |
|---|---|---|
| Scene builder | Layout, buildings, props, fences, spruce forest, pylons, road ends, signs, and all vehicle paths and waypoints | `Editor/BorderPostSceneBuilder.cs`, `PostDressing`, `EnvironmentDetail` |
| Textures | Poly Haven CC0 sets plus generated textures (signs, notices, road, walls); importer settings | `Art/`, `Tools/TextureGen/*.py`, texture importers |
| Materials and decals | URP surface and blend setup, decal layering by queue offset, wet twins of ground materials | `Editor/UrpSurface.cs`, `EnvironmentDetail`, `Art/Materials/` |
| Moods and lighting | Sun, sky, HDRI, fog, practical lamps, floodlight masts, tonemapping and post | `Scripts/World/ShiftAtmosphereController.cs`, URP assets, volumes |
| Weather | Dry, drizzle or rain: wet-road swap, fog, near rain lit by lamps, distant rain sheets, ripples, car wetness | `Scripts/World/WeatherController.cs`, `Editor/RainLook.cs`, `Shaders/Rain*.shader` |
| Vehicles | Models, paint, dirt and rain beads, glass, headlights and beams, LOD, drivers seated with animation | `Editor/VehiclePrefabs.cs`, `Editor/WetLook.cs`, `Editor/DriverFit.cs`, `Scripts/Vehicle/*` |
| Driving "physics" | No rigidbodies. Kinematic path following with the rear axle on a Catmull-Rom path, front-wheel steer, body pitch and roll | `Scripts/Vehicle/VehiclePathMover.cs`, `VehicleQueueController.cs`, `Tools/Dev/drive_sim.py`, `path_check.py` |
| Officer and camera | Joystick walk, look drag, collisions, close-up presets and their transitions, torch and UV | `Scripts/Player/*` (`OfficerActions`, `CameraModeDirector`, `InspectionTorch`, `LookDragInput`), `Scripts/Vehicle/InspectionCameraRig.cs` |
| Gameplay rules | Traveller generation, violations, the day's decree, scoring, pay, shift flow, contraband and stashes, impound | `Scripts/Inspection/*` (`NPCDataGenerator`, `TravellerRules`, `InspectionController`), `Scripts/Shift/ShiftController.cs`, `Scripts/Contraband/*` |
| UI | Papers, stamps, questions, radio, HUD, summary, motion tokens | `Scripts/UI/*` (`DocumentsView`, theme, `MotionTokens`) |
| Phone quality and heat | Tiers, `TierOptional`, thermal governor (fps cap, render scale) | `Scripts/Core/DeviceQuality.cs`, `ThermalGovernor.cs` |
| Test harness | Autoplay of whole shifts with screenshots, review shots per mood, fairness check | `Scripts/Shift/ShiftAutoPlay.cs`, `Editor/ReviewShots.cs`, `Tools/Dev/*.ps1` |

## 5. What to look for

Treat each area as both a player and a reviewer would. For each one, answer the questions below with evidence, not opinion.

**Environment and scene composition**
- Does the post read as a believable working early-1990s border crossing from the player's real viewpoints? Those are the booth desk, the driver's window, beside the car, the pit, and the yard.
- Is the scale right (doors, kerbs, lamp heights, road width against car width)?
- Are sightlines clear, are there dead or empty areas, and does the forest end hide the world's edge?
- Is there repetition: tiling, cloned props, identical trees?
- Check for floating or sunken objects, z-fighting, seams, light leaks, and props intersecting paths or each other.

**Textures and materials**
- Texel density across surfaces. Look for blurry or over-sharp outliers, mip and compression artefacts on ASTC 6×6, and colour and roughness values that are physically implausible.
- Visible tiling, decal sorting, transparent-blend bugs, and materials that change after a rebuild.
- Do the generated signs and notices look hand-made, or generated?

**Lighting, moods and colour**
- Is each mood distinct and believable: exposure, contrast, colour balance, fog, shadows, ambient?
- Do night scenes stay readable for gameplay (papers, plates, UV marks)?
- Check light counts per object on the phone, shadow quality, banding, and post-FX cost on each tier.

**Weather**
- Does the rain read as rain on a phone at 30–60 fps?
- Are the wet road, wet cars, ripples and fog consistent with each other?
- Check overdraw, particle counts per tier, and behaviour on Low tier.

**Vehicles and driving**
- Does the motion look like real cars: acceleration, braking, steering lock, turning circles, body roll and pitch, wheel spin against speed?
- Do any paths clip props or other cars? Use `drive_sim.py` and the real props, not its stale obstacle lists.
- Check queue behaviour, gaps, stopping precision, the impound parking, and despawning in view.
- One open problem is recorded in the handoff (the GAZ in the pit-arrest U-turn). Verify where it stands now.

**Officer, camera and controls**
- Joystick feel, look sensitivity, and walking collisions (getting stuck; the "walk blocked after 14 s" log line).
- Close-up framing per vehicle model, transitions, and whether a close-up ever shows the inside of geometry.
- Are touch targets at least 48 dp? Do the torch and UV feel useful?

**Gameplay rules and loop**
- Are the rules fair and learnable? Run the fairness check.
- Does the difficulty curve across days work? Are violations discoverable with the tools given?
- Look for exploits, dead ends, soft-locks (e.g. a stamp the shift refuses), and rewards that are too high or too low.
- Is the shift length right for mobile sessions? Compare against `docs/MARKET_RESEARCH.md`.

**UI**
- Readability of papers and HUD at phone size, and consistency of type, colour and motion.
- Feedback on every action, and error and empty states.

**Performance, memory and stability**
- Frame time, draw calls and batches, SetPass calls, triangle counts, and texture memory against a 2 GB device.
- Thermal behaviour over a 10-minute session.
- Loading time, GC allocations per frame in `Update` and `LateUpdate`, and exceptions in logs.

**Code quality (only where it affects the above)**
- Fragile ordering (Awake/Start races; one is already fixed in `WeatherController`), silent failures, duplicated logic, magic numbers in the builder that should be named.

## 6. How to gather evidence

- **Rebuild and shots.** With Unity open in Edit Mode, run `Tools/Dev/cycle.ps1`. It rebuilds the scene and captures review shots per mood into `Builds/Shots/`.
- **Editor menus.** Run them with `Tools/Dev/editor_cmd.ps1 -Commands "<menu path>" -Done "<regex>"`. Useful menus:
  - `BorderCheck/Run Shift Fairness Check`
  - `BorderCheck/Build Android APK`
  - `BorderCheck/Dev/Log Vehicle Paint UV Density`
- **Phone runs.** `Tools/Dev/pixel_autoplay.ps1 -Serial 29211FDH200FT8 -Extra "<switches>"`.
  - Launch switches: `-autoplay`, `-mood goldenhour|morning|dusk|nightstorm`, `-weather dry|drizzle|rain`, `-qualityTier low`, `-pitverdict approve|deny|arrest`, `-fps`, `-uncapped`, `-nobeams`, `-view x,y,z,tx,ty,tz` (fixed camera).
  - Screenshots land in `Builds/Device/autoplay/`. Read the log with `adb -s 29211FDH200FT8 logcat -d -s Unity`.
  - If the APK refuses to install (another PC's debug key), uninstall first. This wipes the save, which the owner has accepted.
- **Driving.** `python -I Tools/Dev/drive_sim.py` replays every path with the game's own model. To measure real prop positions, write a temporary editor probe that logs `Renderer.bounds` per object, then delete it.
- **Picture stats.** `Tools/Dev/lum.py` (luma, saturation, R/B per shot) and `Tools/Dev/flicker_static.py` (flicker in recordings).
- **Profiling.** Use the Unity Profiler or Frame Debugger in the editor. On the phone, use `-fps -uncapped` with a cool phone (thermal status 0), and compare A/B within one session.
- Look at every picture you cite. A number with no screenshot or log behind it is a guess: label it as one.

## 7. Already known (do not report these as new; you may re-rank them)

- Pit-arrest U-turn: the GAZ bumper and the power pole (the handoff has the history; batch 1 moved props, so check again).
- Autoplay: "walk to the pit bay blocked after 14 s"; the pit-side screenshot is pressed against the van.
- Contraband props are plain boxes.
- Spruce reads low-poly at the canopy-top band.
- Texture-pass items still open in `PLAN_SCENE_REWORK.md`.
- Unused tracked razor-wire meshes.
- The near-rain glow from lamps is subtle and untuned.
- Things built but never seen on the phone, as listed in the handoff's "Pixel checks owed". A check run may be in progress; read the handoff for its result.

## 8. Deliverable for phase 1

Write `docs/AUDIT_<yyyy-mm-dd>.md` with:

1. **A summary for the owner (non-technical, at most 10 lines).** Where the game stands, and the five things that would most improve how it looks and plays.
2. **A findings table.** One row per finding:
   - ID (e.g. ENV-03, VEH-02, GP-05)
   - area
   - severity: S1 breaks play or crashes; S2 clearly visible or hurts the experience; S3 polish; S4 nit
   - what the player sees
   - evidence: file:line, screenshot path, log line or measured number
   - cause, as far as known, or "cause not confirmed"
   - proposed fix
   - effort: S, M or L
   - risk to approved visuals or rules
3. **Quick wins.** S2/S3 fixes that take under an hour each.
4. **Bigger proposals.** Anything that needs a plan, with options and a recommendation.
5. **Questions for the owner.** Decisions only the owner can make, each with your recommendation.
6. **What you could not check, and why.**

Rank by player impact first, then by effort. Prefer fewer, well-proven findings over a long speculative list. Commit nothing; the owner will review the file.

## 9. Phase 2 (only after the owner approves findings by ID)

- Fix only the approved IDs, in the order given. Find the cause before writing a fix.
- One fix per commit. The message states the cause and ends with the project's co-author line. Do not push unless asked.
- Scene changes go through the builder, then `cycle.ps1`; look at the shots afterwards.
- Verify each fix:
  - **Runtime fixes:** on the Pixel.
  - **Visual fixes:** before and after pictures from the same view.
  - **Path changes:** `drive_sim.py`.
  - **Rule changes:** the fairness check.
- Never weaken a test or a check to make it pass.
- Update `AGENT_HANDOFF.md` as you go: what changed, what was checked, what was not.
