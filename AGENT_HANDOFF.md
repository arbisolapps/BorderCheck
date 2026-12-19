# BorderCheck — Agent Handoff & Context Briefing (Updated 2026-12-18)

> **Read this file first** when continuing **BorderCheck** in Claude or on the second PC.
> **Status:** Milestones A and B (playable shift loop, inspection, contraband, TMP UI) are done and verified on the Pixel 7. Realistic drivers are nearly done, the environment texture pass is in progress, and Milestone C (upgrades) is next. **Read §0 first.**
> **Note:** Ignore any legacy `NOTES.md`. Where older sections of `docs/GAME_DESIGN_AND_MODEL.md` mention "Tap-to-Walk" or "deferred dynamic weather", **this handoff supersedes them** with the user's finalized decisions below.

---

## Visual pass: progress (branch `visual-pass`, desktop)
- **Owner rule (2026-12-19): most of the time there is no rain, and rain is random.** Dry is the normal look; judge every look change on the dry views first. Each shift rolls its weather (`ShiftController.WeatherFor`): exactly one wet day in every five, at a random position per block, day 1 always dry, worked out from the day number (no save change). When wet, Dusk drizzles and Morning, GoldenHour and NightStorm get steady rain; lightning only in a wet NightStorm. So dry Dusk and dry NightStorm are now the common night looks. A forced `-mood` is dry unless `-weather` is given: budget runs that need the storm must pass `-weather rain`.
- **Batch 0: done.** Commits `5528612` (plan docs), `856d686` (tools), plus the batch 0 notes commit.
  - **Checked:**
    - `BorderCheck/Dev/Export Prop Bounds` writes `Builds/prop_bounds.csv` (1076 rows) and `Builds/paths.csv` (113 waypoints).
    - `python -I Tools/Dev/real_clear.py` checks `drive_sim.PATHS` point by point against the scene: they match. It reproduces the audit's contacts and exits 1: ToPit hits SafetyCone_2/3 (0.00 m) and Sign_Inspection (0.05 m); PitExit hits ExitBarrier/RestPost (0.00 m). It also finds SafetyCone_3 against the rear of the van, flatbed and GAZ parked over the pit (PitExit/PitTurnBack/PitArrest start, 0.00-0.14 m).
    - Before set: `Tools/Dev/fixed_views.ps1` captured 30 pictures in `Builds/Device/visual_before/` (5 views × Morning dry/rain, GoldenHour dry/rain, Dusk drizzle, NightStorm rain), each looked at. View numbers are in the plan, section 5.
    - Films (Morning dry, showcase loop, `Builds/Device/visual_before_films/`): the Shvan van drives over the pit-mouth cone (`pit_entry_cones_zoom.png`); on the pit exit its side meets the exit barrier's rest post (`pit_exit_post_zoom.png`). So batch 2 needs real moves, not only the 0.15 m margin.
    - Heat baseline, phone cold (quiet_therm 22.3 °C, status 0), normal tier, `-autoplay -fps` (days 6-7): first `Thermal level 1` **172 s** after launch (headroom 0.66, status still 0); 55-60 fps before it, 30 after. Autoplay done, no exceptions. Log: `Builds/Device/heat_baseline_batch0/logcat.txt`.
  - **Found:** the far-road pale slab also shows in Dusk drizzle and NightStorm rain (`visual_before/farroad_dusk_drizzle.png`, `farroad_nightstorm_rain.png`), not only by day. The D4 fix will therefore change those two farroad pictures; that is intended.
  - **Not checked:** nothing open for batch 0.
  - **Differs from the plan:** Morning rain added to the set (30 pictures, not 25) so each wet day view has a dry twin. The lane view is named `stop`. Every phone picture logs `Thermal level 1` (the phone stays warm between launches); at level 1 only the frame rate halves (render scale stays at the Pixel's base 0.92), so pictures are comparable.
  - `quick_compile.py` does not work on the desktop (no DotNetSdk under the editor); compile with `cycle.ps1 -NoShots` and check the `Assembly-CSharp.dll` time.

- **Random rain (`ceed801`), checked on the Pixel** (`Builds/Device/visual_rainroll/`): dry Dusk and dry NightStorm on all five views look right (same light, no streaks, puddles damp only; Dusk stop 87 dry vs 81 drizzle, Night stop 68 vs 59). Wet Dusk and Night unchanged against `visual_before` (within 1.6 luma). Morning rain as tuned. GoldenHour rain, now possible in play, is a flat grey overcast and brighter than dry GoldenHour (yard 94 vs 69, pit 74 vs 58): shown to the owner, not retuned. Play mode from the existing save logged `Shift day 10 (...): Morning, Dry`, matching the roll. APK 113.8 MB. Roll table (days 1-40, W = wet): 4, 8, 13, 20, 24, 30, 34, 36; over 400 days exactly 20%, moods hit evenly, 3 back-to-back pairs. Not checked: a wet day in normal play followed by a dry one (cannot steer the start day without editing the save).
- **Batch 1: done, one pass line waiting on the owner.** Commits `3ffd6fb` (rain dims the day sun; GoldenHour dry; daytime windows), `a11442a` (autoplay torch-off close-up), `8b47e4e` (far-road probes), `78a0a2f` (overcast values tuned on the Pixel).
  - **Checked:**
    - No cast sun shadows in rain: `Builds/Device/visual_after_batch1_tune3/stop_*_rain.png`, `yard_*_rain.png`, `farroad_*_rain.png` against `visual_before/` (pole, eave and building shadows gone).
    - Far road: no straight edge in any wet mood (`visual_after_batch1/farroad_*`; Dusk and NightStorm too). Cause proven with a stretched-probe test build (`Builds/Device/probe_test/`); fix is one 64 px realtime probe per far road stretch (`ReflectionProbe_RoadSouth/North`). Low tier (`visual_after_batch1_low/`): no edge (no probes at all).
    - Glare source: **the sun**. `glare_goldenhour_rain/auto_d7_15_hood_closed.png` (torch on) and `_16_hood_closed_notorch.png` look the same; the warm hotspot on paint and road in the old `autoplay_prev_1314/auto_d2_09_hood_closed.png` is gone with the sun dimmed. What is left is the grey sky in the beads.
    - Dusk drizzle and NightStorm rain fixed views match `visual_before` on all five views within 1.5 luma, 0.01 saturation, 0.02 red/blue (farroad Dusk 74.1 to 72.7, the slab gone). All dry views unchanged (within 0.7 luma). Editor dry mood shots unchanged to 0.1 luma.
    - Daytime windows: Morning windows read as dark rooms, GoldenHour as a lamp left on (editor crop); Dusk and NightStorm unchanged.
  - **Budgets (D16):** fixed views uncapped dry 59.9 fps; normal-tier memory 735-758 MB (autoplay, GoldenHour and Morning rain); APK 113.8 MB; all autoplays `done`, no exceptions. Low tier NightStorm rain autoplay (days 9-10, phone already warm after two autoplays): median 28.6 fps, p10 23.2; memory 646-665 MB, over the 625 line. A same-sitting A/B on a fixed Low view shows batch 1 adds nothing: graphics 229.7-232.0 MB with and without the new probes, total 473-492 MB in both. The autoplay figure is run-to-run spread (different days and cars from the baseline run), not this batch; re-measure Low on a cool phone in batch 2.
  - **Pass line waiting on the owner:** "median luma of each wet day view within 10 of its dry twin" was already missed before any change (wet ground is darker by design: stop Morning dry 94, rain 70). Tuned instead to keep the old wet brightness without shadows. Morning: stop dry 94 / old rain 70 / now 68; farroad 104 / 97 / 84; yard 95 / 97 / 101. GoldenHour (rain only when forced, since it is dry in play): stop 72 / 55 / 67; farroad 68 / 67 / 73; yard 69 / 72 / 93.
  - **Found, not fixed:** on Low tier the whole wet road reflects the open sky (no probes), so NightStorm rain on Low shows a pale grey road (`visual_after_batch1_low/farroad_nightstorm_rain.png`). It was like this before; not in this batch.
  - **Differs from the plan:** D2's numbers changed after Pixel tuning: sun cut 0.8 (not 0.9), shadow cut 0.95 (not 0.85), sky cut 0.1 (not 0.2), ambient lift 0.5 (not 0.15). D2, D3 and D7 share one commit (one file). The glare test ran only after D2 (the old torch-on picture serves as the before).
  - Prepared for batch 2 (not built): clearance search with the real_clear sweep finds SafetyCone_2 at (5.2, 7.2) 0.45 m, SafetyCone_3 at (9.8, 3.8) 0.56 m, Sign_Inspection at about (9.7, 4.6) 0.34-0.38 m.

- **Batch 2: done.** Commits `022932f` (pit cones, sign, pit-exit merge), `486c4e8` (body-only tilt, rolling hand-over, brake lamps, idle shake, officer hold), `bbdf25f` (pit-side spot, walks stop beside a car), `36572e2` (only an officer ahead of the nose holds a car), `79c4c79` (driver legs, D13), `92c1eb1` (pit exit straightens before the departure), `d34742a` (cars stop square over the pit; pit-side spot 3.6 m), `6cb00b3` (cars pull up beside the officer; Hermite lead-in onto a new path).
  - **Final Pixel pass (with batch 3, `Builds/Device` autoplays, logs in the session scratchpad):** approve, deny and Low-tier autoplays all `done`, no exceptions, no stall, no "blocked after"; 134 drives, maximum rear slip 6 degrees (pit stop yaw 0.3-2.2). The stall seen twice (a car waiting for good at the start of a shift) was the officer standing beside the stop spot inside the 0.45 m hold margin; in the last 1.5 m of a stopping path the margin is now the officer's girth (0.25 m).
  - **Checked:**
    - `real_clear.py` PASS on every path and car, the PATHS table matches the scene. Tightest: ToPit GAZ 0.19 m (Sign_Inspection), PitExit Shvan and GAZ 0.33 m.
    - `drive_sim` steering: ToPit 49, PitExit 43, Arrest 37, PitArrest 52 (unchanged path), bays 35, TurnBack 40, PitTurnBack 42. Every car stops within 2.4 degrees of square over the pit (was up to 8); PitExit hands over to the departure at 2 degrees (was 16).
    - Pixel autoplays `-pitverdict arrest | approve | deny` (before the last two path fixes): all `done`, no exceptions, no "blocked after". The first approve run stalled on day 12 (car never reached the stop); the hold now ignores an officer beside or behind the car, and a re-run crossed days 13-14 cleanly. Day 12 itself was not replayed.
    - Rear slip from those runs: queue, stop, yard and bays 1-6 degrees; pit paths 8-17 degrees. Cause proven from the logs: the departure slip tracked how crooked the car sat over the pit (stop yaw 5.7 gave 16, 2.7 gave 8, 1.2 gave 5), plus a 16-degree kink at the PitExit-to-departure hand-over. Both fixed in `92c1eb1` and `d34742a`; confirmed in the final pass below.
    - D13: the seated clip is a chair pose and its shins went through the floor (feet at y -0.21 to -0.27 on four cars). `DriverSeat` now bends the legs forward over the animation (the editor seat fit uses the same bend) and hides the driver while the camera is below the car. Phone pit-under shots of the Fairheaven LT80 and Shvan 92: no body parts. The other five cars rest on the hide rule (the driver is not drawn at all from the pit). Window views of all seven (`Builds/Shots/driver_window_*.png`): hands on the wheel, legs below the window line.
    - New dev menu `BorderCheck/Dev/Driver Floor Report`: logs driver points with no car surface below them per car and driver, renders pit and window views.
  - **Differs from the plan:** the PitExit right bend ends past the barrier (merge at z 16.8) rather than straight before the rest post; it clears the post by 0.33 m. The ToPit run-in grew from 1.2 to 1.7 m and the inspection sign moved 0.4 m south with it. The pit-side spot is 3.6 m from the pit centre (plan: about 2.4), because from 2.4 m only the middle of the van was in view.
  - **Not checked:** a car held for the officer in normal play after the end-margin change; stop offsets against batch 0 within 0.05 m (stop and bay offsets in the logs are 0.00-0.07 m); before and after films of the body tilt for the owner (the batch 2 film sheets are too small to judge; film a stop from `batch1_tune2.apk` and from today's build).

- **Batch 3: done, merged into `visual-pass` (`0cce276`).** Written in its own session (`docs/briefs/BATCH3_HANDOFF.md`), then compiled and checked here. Fixes on merge: `322852a` (the cloud texture's minimal meta imported as a cubemap; SkyDome forces 2D) and `3896c5a` (build stripper for AO variants).
  - **Checked:**
    - Editor mood shots: clouds in all four moods, no seam at the horizon, nothing in front of trees or buildings; warm low GoldenHour sun with long shadows. Pixel fixed views (`Builds/Device/visual_after_batch3/`, GoldenHour, Morning, Dusk dry and NightStorm rain): the same.
    - D6 AO frame rate on a cool Pixel (`ao_fps.ps1`, 5 views, 30 s each): 59.9 fps median with AO on every view (line 55), 58.5-59.9 without. Log: AO on at High, off at Low and at thermal level 1.
    - APK: 121.2 MB after the merge, over the 120 MB line: URP keeps every `_SCREEN_SPACE_OCCLUSION` Lit variant and the GTAO compute when the SSAO feature exists (Lit 6.4 to 13.0 MB). `AoVariantStripper` removes them only while the scene volume is SSAO after opaque (URP never enables the keyword or runs GTAO in that mode); 1376 variants stripped, APK **115.5 MB**.
    - Normal-tier memory 728-752 MB PSS during autoplay (line 770).
    - Low tier (`-qualityTier low`, autoplay days 21-22): median 28.4 fps, p10 21.5; memory 610-636 MB PSS. **Both still just over their lines (29 fps, 625 MB)**, as in batch 1 (28.6, 646-665): not made worse. Note that autoplay plays the rolled moods, so `-mood nightstorm -weather rain` does not force the storm there; the Low storm figure needs a fixed-view run.
  - **Not checked:** the heat line (cold-start time to thermal level 1 against batch 0's 172 s); the lightning film; warm against grey GoldenHour side by side and new GoldenHour `lum.py` figures; the `*_nopost` editor shots; road probes reflecting the clouds.

- **Batch 4: done (laptop, 2026-12-19 evening).** Commits `8121a67` (shallower paint beads), `ef3d4d7` (puddled wet road, gusting slanted rain, lamp mist), plus the gloss tuning commit after it.
  - **What changed:**
    - Wet road: each road layout has a wet gloss map (`Tools/TextureGen/generate_wet_road_gloss.py`, 512x1024, linear, ASTC 6x6), remapped from the dry smoothness: puddles 0.95, the rest 0.62-0.74. The weather scales it (drizzle 0.85, rain 1). Aprons and kerbs keep the constant smoothness.
    - Streaks: a Perlin gust moves the slant between 5 and 12 degrees (`WeatherController.Gust`). All near drops share the slant, each has its own speed (9-15 m/s), and the drops thin by up to 30% in a lull. The distant sheets skew with the same wind (`RainSheet.shader`, `_Wind`).
    - Mist: lamp-coloured puffs on the road under the 5 street lamps, only in rain, faded by daylight. Medium tier and up.
    - Paint beads at 0.4 strength (was 1); window beads unchanged.
  - **Checked on the Pixel** (`Tools/Dev/rain_films.ps1`; stills, 12 s films and frame rates in `Builds/Device/rain_before/`, `rain_after/`, `rain_after2/`; side-by-side sheets in `Builds/Device/rain_compare/`; not in git):
    - Rain slants visibly in GoldenHour rain; beads no longer read as blisters; mist shows under the outbound lamp at night.
    - The first gloss values (rest 0.5-0.64) made the night road read less wet: the queued car's headlight reflections went dim. Raised to 0.62-0.74; the second pass (`rain_after2`) matches the old reflections.
    - NightStorm rain, lane view, cool phone: normal tier uncapped 59.8 median before, 59.8 after (p10 59.8 to 59.4). Low tier 29.9 both.
    - Memory, one sample each: normal 635 to 637 MB, Low 507 to 541 MB. All within budget (770, 625); the Low +34 MB is one sample each and not proven to be the batch (three 0.3 MB textures and one 64 px texture were added). Re-measure with several samples.
    - APK 116.2 MB (was 115.5).
  - **Not checked:** puddle mirrors are hard to see from the fixed views (overcast sky reflects as flat grey; there is no direct comparison of a puddle close-up); drizzle; Low-tier autoplay over two shifts; the heat line; the mist in the editor shots (editor shots skip weather).
  - **Differs from the plan:** the three D14 items share one commit (`WeatherController` and the builder carry all three); the beads have their own. Frame rates were measured on fixed views, not an autoplay.

## Visual pass (planned 2026-12-19 afternoon, desktop; nothing built yet)
- **Now:** the owner asked for a visual pass before the next milestone: environment, lighting, weather and vehicle motion. Sound and progression wait for the next milestone.
- **Plan (decisions D1-D17, batches 0-6, budgets, "not now"):** `docs/PLAN_VISUAL_PASS.md`. It wins over older notes on these topics.
- **Worker brief (paste into the builder session):** `docs/briefs/VISUAL_PASS_WORKER_HANDOFF.md`.
- **Evidence:** `docs/AUDIT_2026-12-19.md`. Phone pictures are under `Builds/Device/` on the desktop (`autoplay_prev_1314`, `autoplay_low_nightrain`, `autoplay_heat_0`, `autoplay_heat_1`, `visual_before`).
- **Next step:** batch 0 (before pictures and the prop-bounds tool), then batch 1 (weather drives the light; fixes the sun staying on in rain).
- **Found today, cause known:**
  - Sun in rain: `WeatherController` never dims the sun, its shadows or the sky, and GoldenHour always brings drizzle (`ShiftAtmosphereController.cs:97-112`).
  - Far road pale slab in rain: wetness is the trigger (same view dry and wet in `Builds/Device/visual_before/`); the reflection probe box is the likely cause, not yet proven.
  - Pit walk "blocked after 14s": `Hotspot_PitSide` lies inside the car's body plus the walk planner's clearance.
  - Torch aim and the UV beam are proven on the Pixel (`autoplay_low_nightrain/auto_d3_18_uv_mark.png` against `auto_d3_19_uv_beam_away.png`).
  - GAZ pit-arrest U-turn: clear of the power pole and the south flag by more than 0.35 m against measured props (simulated, not filmed).
- **Measured today (Pixel 7):** Low tier 600-613 MB and median 29.9 fps in NightStorm rain; normal tier 730-749 MB; the normal tier hit the 30 fps thermal cap 25 s into a session that followed a six-minute Low-tier run (cold-start time not measured).
- **Waiting on the owner:** GoldenHour's weather (keep drizzle or go dry; plan section 8), the GoldenHour sun (pictures come in batch 3), and the items under "Decided for you, not yet shown" in the plan.
- Sun-in-rain proof: `Builds/Device/visual_before/stop_morning_rain.png` and `stop_goldenhour_rain.png` (cast shadows in rain with every lamp off in Morning). The close-up glare source (torch or sun) is not yet isolated.
- `Tools/Dev/real_clear.py` is an untracked prototype from the planning session; batch 0 finishes and commits it.

## Morning summary (2026-12-19, night run on the laptop)
- **Pushed to `main`** (newest first):
  - After the 06:20 reset:
    - `2aa8240`: back-seat search.
    - `fe5116e`: ThermalGovernor editor fix.
    - `ee079ef`: back-seat framing, decree wording and tier gating.
  - `6e80d3e`, `0abe197`: follow-up fixes and reference pictures.
  - `e216171`: free-aim torch.
  - `9f00b18`: batch 3.
  - `1c4afa4`: batch 2.
  - `4064a31`: batch 1.
  - Details are under "Night run results" below. Pictures are in `docs/scene/2026-12-19_*.jpg`.
- **Built and looked at in editor shots:**
  - The yard no longer overlaps itself, and the impound bays are square.
  - A guard house and staff trailer stand on the west side, and every building has a name board.
  - An outbound barrier, forest closing both road ends, even rain, oil stains, clutter, and a pit view from under the car.
- **Written and compiled, never run:**
  - the close-up exit when the car leaves;
  - the torch drag in close-ups, with chalk marks glowing only in the UV beam;
  - the flickering lamp and fire drum light.
- **Back-seat search, built (`2aa8240`).** It is framed from the rear door, since no car has a door mesh that opens.
  - Four cars have it: the Ukrainer, both Fairheavens and the Riverside. The vans and trucks have no rear seat.
  - A coat, a blanket and a string bag lie along the bench. A package can hide under one of them, from day 4.
  - The builder picks each car's eye by line of sight and framing. The Ukrainer fails that check and uses a fixed middle spot, which frames its seat cleanly.
  - From day 4 the decree and briefing say "bonnets, boots and back seats".
  - Checked:
    - Close-up shots of all four cars: `docs/scene/2026-12-19_back_seat.jpg`.
    - An editor autoplay of days 6 and 7: on day 7 a drugs package was found under the back-seat blanket and seized by a tap (`docs/scene/2026-12-19_back_seat_play.jpg`).
  - The near cover sits partly under the hint and Back bar; its top is still tappable.
- **Pixel run 2026-12-19 10:51 failed on day 1. Fixed on the desktop the same day.**
  - Cause: arrests start on day 2 (`DailyDecree.arrestsAllowed = day >= 2`), and the game hides the Arrest button before then. The `-pitverdict arrest` test switch skipped that check. `DocumentsView.Slam` still stamped ARRESTED and closed the papers, then `ShiftController.Decide` silently refused the decision. The car never left the pit, so the shift never ended. A player could not hit this. The earlier `046dab4` run passed only because its save was on day 19.
  - Fix:
    - `Slam` refuses an arrest the decree forbids, as `SlamPit` already does.
    - `Decide` logs a warning when it refuses one.
    - The autoplay falls back to the expected verdict, with a log line, when the forced verdict is not allowed that day.
  - Checked on the Pixel (desktop build, uninstall first because of the other PC's key; 2 days, `-pitverdict arrest`, `[AutoPlay] done`, 0 exceptions):
    - Day 1 logs the fallback, then Deny.
    - Day 2 arrests the Shvan in the pit, and it drives to Bay_1 (steer 33, rear slip 1).
    - Two arrests at the stop go to Bay_0. Each one replaces the bay's earlier car only once it is out of view, which is by design.
  - Still showing: "walk to the pit bay blocked after 14s; placed there" (parked issue). The `pit_side` shot is pressed against the van's flank.
- **Pixel checks 2026-12-19 afternoon (desktop build; GoldenHour rain autoplay days 2-3, `done`, 0 exceptions).** Pictures are in `Builds/Device/checks/` and `Builds/Device/autoplay/` (not in git).
  - **Frame rate.** With `-fps -uncapped`, dry, a cool phone and fixed `-view` cameras, every view held about 60 fps (the vsync limit): yard 59.6, north road end 59.5, south road end 59.9. The new spruce at the road ends costs nothing measurable on the Pixel. Low tier was not measured.
  - **Rain.** The GoldenHour and NightStorm stills and 12 s clips from the stop show 0 exceptions, streaks and a wet car. The GoldenHour sky reads washed-out white behind the rain.
  - **Close-up exit.** Works: the autoplay now logs `<preset> close-up ended as the car left`, or FAILED if the close-up stays open. Logged for the Trunk close-up. The window close-up was not exercised, because the autoplay leaves it before searching.
  - **Torch aim and UV beam: not proven, likely a design issue.** The autoplay's new `torch_aimed` and `uv_beam_away` shots look the same as the unaimed ones, and the chalk X stays lit.
    - The close-up beam is 64 degrees wide (half-angle 32), about as wide as the view itself. A swing within `aimLimit` (32, 24) therefore barely changes what is lit.
    - The test swung the beam to the right, towards the mark, which itself is a flaw in the test.
    - Next: swing away from the mark, or check `UvLights` with a logged angle. Consider a narrower close-up beam (for example 30-35 degrees) so that aiming matters. This is the owner's call: it changes how the search feels.
  - **Back seat with a package:** not reached (the run played days 2-3). The cabin covers were shot in `LookInBays` (`auto_d2_33_bay_riverside88_cabin.png`).
  - New autoplay checks in `ShiftAutoPlay`: a FAILED line when a close-up stays open after its car leaves, plus `torch_aimed` and `uv_beam_away` shots.
- **Deep-audit brief for another agent:** `docs/briefs/FABLE_DEEP_AUDIT_PROMPT.md` (written for the owner to paste into a Fable session).
- **Editor autoplay works again, unattended.** It had stalled at the decree because the ThermalGovernor static initialiser threw in the editor (fixed in `fe5116e`). After the fix it played days 6 and 7 in the background at 30-40 fps.
  - It went 8 of 10 right; the two misses were its deliberate wrong calls.
  - "Walk to the pit bay blocked after 14s" still shows; that issue was parked earlier.
- **Waiting on the user:**
  - Pixel checks, listed in "Night run results".
  - Was the "far road" complaint the bare horizon? If not, what was it?
  - Is the pit view and the board wording OK?
  - Delete the unused tracked razor-wire meshes?

## 0. START HERE — latest PC move (2026-12-18, evening, from the desktop)

Everything is pushed to `main` (last commit: the handoff commit after `046dab4`). On the next PC:

1. `git pull` on `main` before opening Unity 6000.7.0f1. The first open imports new assets: `RainLit.shader`, `RainSheet.shader`, `T_VehDroplets_N.png`, `T_RainStreak`, `M_RainCylinder.asset`, new sign textures. Allow a few minutes.
2. Run `Tools/Dev/cycle.ps1` (Unity in Edit Mode) to rebuild `BorderPost.unity` and the vehicle prefabs. It is normal for the rebuild to leave noise in the working tree (see "Rebuild noise" below). Do not commit that noise.
3. Build the APK with `BorderCheck/Build Android APK`. Pixel 7 only: `adb -s 29211FDH200FT8`. If the install is refused, the debug key differs from the last PC's: run `adb uninstall com.arbisolapps.bordercheck` first (this wipes the save; the user has OK'd it).
4. The pit-arrest U-turn below is settled (night run, batch 1). Continue from "Night run results" further down.

### OPEN — pit-arrest U-turn (needs the user's decision)
- **State in the repo (`046dab4`).** The path is: pull forward to (7, 10.2), then a radius-2.8 arc centred at (9.8, 10.2) with 10 points, then `P_Down` (12.6, 7.2), then the yard leg at x 13. `VehiclePathMover.maxSteer` is 52 (was 40) so the wheels follow the turn, and the new `-pitverdict approve|deny|arrest` autoplay switch is in place. On the Pixel, all three exits from the pit drove with 0 exceptions, but only the FairheavenSW84 was arrested. The turn itself was not filmed.
- **That commit message is wrong about the GAZ.** It says long noses miss the power pole. The simulator only sampled the two long sides of each body. With the bumpers sampled as well (`Tools/Dev/drive_sim.py`, `body_clear`, fixed in the handoff commit), the **GAZ's front bumper clips PowerPole_1 (x 9.18-9.42, z 15.88-16.12)** on this path. The other cars clear the pole (Saloon 0.56 m, Ukrainer 1.09, Shvan 0.41, Flatbed 0.18), but every vehicle except the Ukrainer runs through the edge of shrub_02_13. The GAZ also passes within 0.08 m of the south flag pole and 0.04 m of SafetyCone_4.
- **Why no forward U-turn fits.** The corner is boxed in by the staff trailer (x >= 16.18, z 10.6-18.4), PowerPole_1 to the north, and the hedgehogs (`Defences`, x 9.59-11.52, z -0.15-1.77) beside the yard leg. A turn that ends east of x 13 meets the leg at an angle, and its nose swings into the hedgehogs. About 400 shapes were simulated (radius 2.6-3.8, centre heights, swing-out starts, return S-bends) with the shrub, south flag and cone treated as moved. Even then, the GAZ's best clearance was 0.13 m and it needed 84 degrees of steer.
- **Options put to the user (no answer yet):**
  - **(Recommended) Keep this path and move four props in `BorderPostSceneBuilder.cs`:** PowerPole_1 about 1 m north-west (it is in `Atmosphere`), shrub_02_13 (builder line ~1217, `("shrub_02", new Vector3(10.8f + EastShift, 0f, 13.0f), ...)`, about 2 m east/north), OfficeFlag_S (flag poles at lines ~2513-2515, `ob.min.x - 2.2f`), and SafetyCone_4 at (8.4, 10.7).
    - The user has already approved moving the shrub and the south flag pole (choice "b"). **Moving the power pole and the cone still needs the user's OK.**
    - Afterwards, check with `drive_sim.py` that every vehicle clears by at least 0.1 m with steer at most 52, then do a Pixel run with `-pitverdict arrest`. That run arrests whichever car autoplay sends to the pit. The GAZ needs its own check: pose it in the editor or film it.
  - **Alternative: a three-point turn with reversing.** This needs new `VehiclePathMover` code. It is the most realistic option and the most work.
- **Tools.**
  - `Tools/Dev/drive_sim.py`: rear axle on the path, the same model as the game; the `PATHS` table is "as built".
  - `Tools/Dev/path_check.py`: the `OBSTACLES` list, with the east yard re-measured 2026-12-18. "Trailer" and "Hedgehog" in it are real (`StaffTrailer`, `Defences`).
  - To measure props, use a temporary editor probe that logs `Renderer.bounds` per object. Delete it afterwards.

### NOW — unattended night run (2026-12-19, laptop). Plan and decisions: `docs/PLAN_NIGHT_2026-12-19.md`
- Restart steps after a usage-limit stop or a reset:
  1. Read the plan file and this section.
  2. Run `git log --oneline -10` to see which batches are committed.
  3. Unity must be open in Edit Mode. If a "scene modified externally" dialog is up, choose Reload.
  4. Carry on with the first batch that is not committed.
- The Pixel 7 is connected over adb for urgent alerts only, not for tests (user, 2026-12-19). To wake the user, set an alarm one minute ahead with `adb -s adb-29211FDH200FT8-mHOObS._adb-tls-connect._tcp shell am start -a android.intent.action.SET_ALARM --ei android.intent.extra.alarm.HOUR <h> --ei android.intent.extra.alarm.MINUTES <m> --es android.intent.extra.alarm.MESSAGE "BorderCheck: need you" --ez android.intent.extra.alarm.SKIP_UI true`.
  - Use it only when something is truly urgent, for example a risk to the repo or data. Do not use it when a batch fails: park that batch instead.
- The usage limit resets at about 06:20 local, and a wake-up is scheduled just after that. The run stops if the laptop sleeps (lid closed), Unity closes, or this app quits.

### Night run results (2026-12-19, laptop; nothing tested on the Pixel)
- How each item was checked:
  - Scene changes were rebuilt and looked at in shots.
  - Runtime code was written and compiled, but never run in play mode: the close-up exit, the torch drag, UV-in-cone and `LampFlicker`.
  - The shift fairness check passed after batch 4's first slice.
- **The OPEN pit-arrest question above is settled by batch 1** (props moved as the plan decided). Treat the OPEN section as history.
- **Batch 1 (`4064a31`), yard layout.**
  - The detention block is south of the impound. The staff trailer and a new guard house (Rural_HouseOld_1) are on the west verge. The hangar is at 0.8 scale.
  - The impound is 2 m deeper (z -19) and every bay has a squared approach.
  - Props moved for the U-turns. In `drive_sim.py` every car clears every path by at least 0.29 m, with steer at most 52.
- **Batch 2 (`1c4afa4`).**
  - Name boards on the buildings, with invented words over English.
  - The guard house has a stove pipe with smoke, a lit window and a bench. The fence gap now opens on the alley.
  - The outbound barrier stands open.
  - Spruce screens close both road ends (all tiers), and belts flank them (Medium tier). Before this the road ran on to a bare horizon.
    - **Cause not confirmed:** this is my reading of "far road looks different". Pictures are in `docs/scene/`; ask the user to point at what they meant.
  - Rain has an inner sheet at 8 m and a wider near box, and both sheets thin in daylight.
- **Batch 3 (`9f00b18`).**
  - A close-up ends the moment its car is released.
    - **Differs from plan decision 8:** no delay was added before the car moves, because the car covers only about 0.2 m during the 0.38 s camera glide. Show this to the user.
  - The pit view stands under the car's rear third.
  - Added: oil stains, worn line paint, a sandbag nest, a pallet stack, a fire drum with a flickering light, two bills on the west fence, and a faulty outbound lamp (`LampFlicker`).
- **Batch 4 (done, apart from the Pixel checks).**
  - Plan written: `docs/PLAN_SEARCH_GAMEPLAY.md`. It maps what exists against what is missing.
  - Built: free-aim torch. In a close-up, a drag swings the beam (`InspectionTorch.AimBy`), and chalk marks glow only inside the UV cone (`InspectionTorch.UvLights`).
  - Built: back-seat search (`2aa8240`). It runs through `VehiclePrefabs.BuildCabin`, `InspectionCameraPreset.Cabin` and the `Hotspot_Cabin` standing spot; the stash id is `Cabin`, from day 4.
    - **Framing differs from plan decision 2:** the view is from the rear door, not the driver's window, because the driver's head blocks the back seat from there. The three things run along the bench, and the view looks steeply down on them. The eye is chosen per car by `ChooseCabinEye`.
    - **Covers differ from plan decision 2:** a coat, a blanket and a string bag lie on the seat, instead of a door card and a floor mat.
    - The interior meshes now show on the Low tier, because they are searched; the LOD group still drops them at a distance.
  - Still open from the plan: the spare wheel as a boot cover, and varied cargo per model.
- **Pixel checks owed:**
  - `-pitverdict arrest`, plus arrests on two days so both bays fill;
  - the window close-up exit after each verdict;
  - the torch drag in the bonnet and boot close-ups;
  - the back seat: walk to the rear door, "Search back seat", tap the three things; a day 4+ smuggler with a back-seat package;
  - the rain in GoldenHour and NightStorm;
  - frame time at the road ends with the new spruce (about 70 trees added).
- **Left for the user:**
  - Tracked razor-wire meshes the scene no longer uses (`RazorWire_-134_-400_-134_100` and older ones). Delete them only with the user's OK.
  - The guard-house shift-end walk is not built (parked, as the plan allowed).
- `Assets/_Project/Editor/TempYardProbe.cs` is an untracked dev probe (top-down and close probe shots). Do not commit it. Delete it once the night work is reviewed.

### Later (agreed order once the U-turn is settled)
1. **Milestone C plan** (the 6-pillar upgrade system, section 3C). This is big work: write a plan file first, no code. Open questions for the user:
   - Is today's approved look upgrade level 0, or must level 0 look worse? Recommended: today's look is level 0.
   - Which extra ideas go in? Recommended: Regulars and Reputation. Booth phone and the others later.
2. The parked items under "Next (in order)" further down (autoplay hard failures, pit walk taking more than 14 s, texture pass).
3. Weather profiles and snow; an animated wet car; the size pass at the end of the project (branch `wip/size-pass-deferred` plus a stash).

### Earlier state at the PC move (2026-12-18, midday, from the laptop)

Everything is pushed to `main`. On the desktop PC (`C:\Users\workw\UnityProjects\BorderCheck`):

1. `git pull` on `main` **before** opening Unity. Open with Unity **6000.7.0f1** exactly.
2. The first open re-imports the changed HDRI (`Art/HDRI/hausdorf_meadow_2k.hdr`, horizon band painted out) and the road textures. Allow a few minutes.
3. Run **BorderCheck → Build BorderPost Scene (Milestone 1)** (or `Tools/Dev/cycle.ps1`, Unity in Edit Mode), then look at `Builds/Shots/mood_*_lane.png`, `20..24_eye_*.png` and `24_wide_post.png`. They should match `docs/scene/scene_pass_2.jpg` (the "Now" tiles; `Builds/` is git-ignored, so regenerate the shots there): grey overcast sky with no smoke-like masses, a car with true paint colour, a booth canopy with **no front columns**.
4. The phone build from this PC will not install over a desktop build (different debug keys): `adb uninstall com.arbisolapps.bordercheck` first (wipes the save; the user OK'd this before).
5. Continue from "Next" below.

### Now — scene rework (2026-12-18, laptop). Plan, measurements and decisions: `docs/PLAN_SCENE_REWORK.md`
User's words: "both games had plenty of room for playing unlike ours ... realign things and fix colour grading and texture ... impress me". Restore point before the rework: `1e8cf71`.

Done and pushed:
- **Layout (final: candidate B, the user left the pick to Claude).** West side (island, booth, outbound lane, verge) moved 2 m west (`WestShift`); booth ~3.8 m from a stopped car (`BoothShift -2.2`); open light-concrete apron east of the stop (`Apron`). The canopy covers the booth only and is **cantilevered from two rear columns**: the front columns stood 0.1 m off the booth's east face and blocked the officer's walk (Pixel log: `Walk gave up ... bumped into 'CanopyColumn'`). The stop is lit by two metal-halide (near-white) floodlight masts on the apron (`FloodMasts`); lane signals on posts at the island ends. Wider U-turn for refused cars (radius 4.22 m). The layout and tonemapper EditorPref switches are removed.
- **Colour.** Neutral tonemapping (ACES halved Dusk against the no-post Low tier). GoldenHour orange was **light, not albedo** (road texture is neutral grey: R/B 0.96 in Morning, 1.71 in GoldenHour): grey sky tint, softer warm sun, daytime practicals at 0.3, white floodlights. The HDRI's bare trees and forest hill read as smoke above the spruce belts, so its 0-30 degree band is painted out to overcast haze (the meadow below the horizon stays for green ambient bounce). Daytime skies dimmed (GoldenHour 0.62, Morning 0.85). Mud tinted grey-olive, road-edge grit grey, spruce darker, olive grass strips along fence bases (TierOptional Medium).
- **Measured (editor):** GoldenHour lane median luma 82, saturation 0.17, R/B 1.05 (PlayWay reference: 75 / 0.18-0.26 / 1.22). Dusk and NightStorm clearly differ.
- **Pixel 7 run 1** (layout B with the front columns, GoldenHour, days 9-10): 0 exceptions, FPS median 54 (p10 30), skin 20.7 -> 26.3 C, thermal status 0. Faults: 4 walks blocked (column; fixed after). One 57 s pause was a swipe to Recents on the phone, not the game.
- **Pixel run 2** (column fix, Dusk) was started and cut short because the phone was taken away: day 10 began, no `Walk gave up`, no exceptions in what ran; **"walk to the pit bay blocked after 14 s" still appears** (an older, parked issue: the autoplay pit walk takes longer than its 14 s budget).

### Desktop run (2026-12-18 afternoon)
- Scene rebuilt and shots match `scene_pass_2.jpg`. APK 110.6 MB. Pixel GoldenHour and Dusk passes: `[AutoPlay] done`, 0 exceptions, no `Walk gave up`; booth desk view has no column. NightStorm not run (the Pixel disconnected).
- **Bug found and fixed (verified on the Pixel: GoldenHour and NightStorm passes, `done`, 0 exceptions, a driver at the wheel in all four window shots; APK 105.5 MiB):** no driver was visible in any car on the Pixel (silhouette gone, realistic driver never drawn). Cause: `DriverSeat` spawned the driver with `AnimatorCullingMode.CullCompletely`; a driver spawned out of view is never posed, so its skinned bounds stay invalid and it is never drawn. The editor hid this because the Scene view counts as a camera. Reproduced in the editor with only the game view showing, fixed with `AlwaysAnimate`, re-checked: drivers at the wheel on every car.
- **Material flip fixed (later the same afternoon).** Cause: the builders hand-set `_SrcBlend` and `renderQueue`, an invalid state that URP re-validated and the shot capture saved. All transparent builder materials now go through `Editor/UrpSurface.cs`, which sets the surface properties and calls URP's own `BaseShaderGUI.SetupMaterialBlendMode`. The look stays as on the phone (premultiplied, preserve-specular on); decal layering now comes from `_QueueOffset` (−25 seam mud … −21 wall streaks), and the contact shadow is at −10. Driver hair is opaque alpha-test (it had been left transparent). Checked: three rebuilds in a row, and the third left 0 material lines changed.
- **Roadside flicker fixed.** Cause: the mud seam band at x 4.0 lay at y 0.02, exactly level with the apron slab top (0.02), so it depth-fought on the Pixel (the dashed strip along the apron edge). `EnvironmentDetail` now measures the ground pieces under each ground decal (seam bands in 2 m pieces, wall-foot halos, litter) and lays it 1 cm above the highest one. Pieces taller than 3.5 cm (bay apron, speed bump) are ignored, because they cover a decal rather than carry it. The random sequence is unchanged, so placement is the same, and all 400 band pieces are still laid (the build logs `Seam bands: N pieces laid`). Checked on the Pixel with 90 s GoldenHour recordings (`Builds/Device/flicker/before.mp4`, `after.mp4`; analysed by ffmpeg frames + numpy): in the same still stretch, persistently flickering pixels went from 1,033 to 0; on the final build (`final.mp4`) the roadside has 0 in every still stretch (the remaining spots are a departing car and the passport's UV-seal animation). Small spots remain on the GAZ grille and in one bonnet close-up (not the roadside).
- **Pit exit fixed.** Cause: `ExitInspect` carried the pit camera's view (straight up) into the walk view, giving the 25° up clamp and an arbitrary heading. Leaving the Pit preset now faces the car over the pit at body height; other close-ups are unchanged. The autoplay takes a `pit_exit` shot and logs FAILED if the view still points up (forward y > 0.35). Checked on the Pixel: days 5 and 6, no FAILED, and the car is in frame with the horizon level.
- **Wet ground in rain (user report: "it's raining and the road is dry").** Cause: the road's smoothness comes from its texture's alpha (median 0.36, matte since the 1990s texture pass of 17 Dec; puddles about 6%), with `_Smoothness` already 1, and the weather never touched the ground. The builder now makes a `_Wet` twin of each ground material (road A/B/C, both concretes; constant smoothness) and hands the weather 13 ground renderers (road tiles, post apron, bay apron, island). `WeatherController` swaps in runtime copies on Drizzle (smoothness 0.55, albedo ×0.82, normals ×0.7) and Rain (0.72, ×0.68, ×0.5), and restores the exact dry materials on Dry; the assets never change in play. Checked on the Pixel: NightStorm road dark and glossy with lamp/headlight sheen (`Builds/Device/wet/rain_before_after.png`); its persistent flicker spots are departing cars, not the road. GoldenHour drizzle shows a soft sheen.
- **Fog was zero on the phone in every mood (found while fixing the above).** Cause: Awake order. The mood's Awake called `SetWeather` before `WeatherController.Awake` had read the base fog, so fog became 0 × scale, and Awake then re-rolled a random weather over the mood's. The mood now passes its fog density (`SetWeather(weather, fogDensity)`), and Awake only picks a weather when nothing has set one. Checked on the Pixel: `Weather: Rain, fog 0.0198` (NightStorm 0.0165 × 1.2) and `Drizzle, fog 0.0082` (GoldenHour), with no re-roll. The editor's review shots were never affected (they skip the weather), which is why this was not seen there.
- **Car turning fixed (user: cars "just slide when turning").** Cause: the mover put the car's middle on the path and pointed it along the path, so the rear tyres slid sideways in every bend (measured on the Pixel: 22-50 degrees). `VehiclePathMover` now keeps the rear axle on the path with the body along it (zero rear slip by construction), the front swings out and the front wheels steer (`atan(wheelbase x curvature)`, shown up to 40 degrees). The user's "tyre grip / lower centre of mass" maps to this plus lower body pitch/roll (the whole root rolls, wheels included; there is no rigidbody). Paths reshaped in the builder: to-pit gets a 1.2 m straight run-in (cars stop square over the pit), arrest U-turn centred lower (front clears the exit housing), pit turn-back widened from a 1.25 m corner to 4 m arcs and lost its too-close pull-forward point. `Tools/Dev/drive_sim.py` replicates the model (reproduces the Pixel's stop poses to 1 cm); use it before editing paths. Pixel NightStorm runs: rear slip 0-6 degrees on every path driven, `done`, 0 exceptions, pit shots framed. (Pit-arrest U-turn: superseded, see "OPEN — pit-arrest U-turn" at the top.)
- **Headlight beams.** Additive cone per lamp (`Shaders/HeadlightBeam.shader`: edge, length and ground fades, no fog), `HeadlightCone_*` built in `VehiclePrefabs.BuildHeadlights`, kept out of the LOD group (an 8 m cone inflated the group size), toggled by `VehicleLights` with the lamps (Low tier: only with the spot beams). `-nobeams` launch switch for cost checks. Measured NightStorm A/B on the Pixel: median 28.6 fps with, 28.5 without (both thermally capped at 30).
- **Pixel heat:** after back-to-back runs the Pixel sits at thermal level 1 (BIG cores 83 C), so `ThermalGovernor` caps 30 fps / render scale 0.92. FPS comparisons need a cool phone or an A/B within one session.
- **Rain on the cars.** `Editor/WetLook.cs` generates `T_VehDroplets_N.png` (2048, seeded bead normals, about 1 mm per pixel at the grime tiling: paint UVs measure 5.5-7.2 m per unit on every car, glass about 3.3; menu `BorderCheck/Dev/Log Vehicle Paint UV Density`). Paint takes it in the URP Lit detail normal (already sampled with the grime), glass as `_BumpMap` with `_BaseMap` tiling 1.7. Both rest at strength 0; `VehicleAppearance.SetWetness` (from `WeatherController`: dry 0, drizzle 0.6, rain 1) raises it per car by MaterialPropertyBlock, darkens the paint 10% and glosses it, and re-applies cars already alive. `_GlobalWetness` is set for future shaders. Review shots `mood_02/04_*_{dry,wet}_{bonnet,window,gaz}`.
- **Better rain.** Near drops use a soft generated streak (`T_RainStreak`), varied width and strength. New distant rain: `Shaders/RainSheet.shader` on a 14 m cylinder round the camera (two scrolling streak layers, tint from the mood's fog). New ripples: ring particles emitted only over wet-ground surfaces, 1 cm up, not over the pit, under the canopy or under cars. Sheet and ripples are `TierOptional` (Medium). Both are wired by the scene builder; `WeatherController.PreviewRain` drives them for the review shot `mood_*_rain_lane`. Not done: rain lit by lamps or beams (`Particles/Unlit` ignores lights).
- **Low-tier rain fix.** `WeatherController` set the rain rate after `DeviceQuality` cut particles to 35%, so Low tier got all 1100 drops a second; the weather now applies the cut itself.
- **`-uncapped` switch** (`ThermalGovernor`): never steps down and logs the heat, so A/B frame rates show cost. Pixel NightStorm, uncapped: rain median 57.1 / p10 43.7 (repeat 57.2 / 43.8) against dry 57.3 / 47.3, so rain costs about 8% at the slow end. Low tier runs at its own 30 fps cap, so its cost does not show there. Headroom reached 0.9 by the end (status 1).
- **No real nations (user decision).** All Cyrillic signs replaced by an invented local language with English beneath (VAMORSK / CUSTOMS, ORVÁSKA KERNEDA / STATE BORDER, KERNEDA STRAVIL, PREZVOD / INSPECTION, PST-3, kiosk TABAKI · BRENNA; notices in English), in `Tools/TextureGen/generate_post_textures.py`, `generate_border_signs.py`, `generate_vibe_textures.py`. Only the sign PNGs were copied in: re-running the vibe generator also drifts unrelated textures (asphalt, corrugated metal), so copy only what changed. Papers show "Tarvan 53" (GAZ model) and "Brosk 79" (Ukrainer model) via `ShiftController.ShownModelNames`. Seen on the Pixel (GoldenHour run): signs read right, the registration card shows "Tarvan 53". Plates already use the fictional country codes; the model's baked plate atlas (US state names) only shows in editor shots, never in game.
- **Rain lit by lamps.** `Shaders/RainLit.shader` (written by a Sonnet subagent, reviewed): the near rain adds URP additional lights per vertex (distance and spot falloff, forward-scatter boost, no shadows), fog to black for the additive blend; handles `_CLUSTER_LIGHT_LOOP`. `RainLook.RainMaterial` builds `M_Rain` with it. Compiles for Android; on the Pixel at night it renders without errors, but the glow is subtle and not yet judged side by side.
- **Pit-arrest U-turn: NOT finished.** See "OPEN — pit-arrest U-turn" at the top. The GAZ still clips the power pole, and `046dab4`'s message overstates the fix. Pixel results for each way out of the pit (0 exceptions on every run):

  | Exit | Steer | Rear slip |
  |---|---|---|
  | Arrest | 46 deg | 6 |
  | Let through | 34 deg | 8 |
  | Turned back | 36 deg | 2 |

  Pit exit and pit turn-back have now been driven on the device.
- `editor_cmd.ps1 -Done` patterns must not match the command's own echo (`Command: BorderCheck/...`): use `Android build (Succeeded|Failed)`, not `APK`, or it returns before the build has run.
- Rebuild noise not committed: `PlaceholderCar.prefab` and `Contraband_Alcohol.prefab` ID churn, TMP font atlases, `M_Window_LitWarm`/`Sky_OvercastDusk` (last mood left by the shot capture), `AC_DriverSeated.controller` IDs, Quality/UnityConnect settings. The GAZ paint material's unused `_MainTex` flips between two textures on alternate rebuilds.
- Unity on the desktop needs Unity Hub running (Store app) for its licence; launching the editor alone exits with "No valid Unity Editor license". The editor autoplay needs the Simulator/Game tab visible, or it waits forever for a frame.

### Next (in order)
1. Autoplay should fail loudly: FAILED when no driver renderer is visible at the window shot, and turn the pit-walk "blocked after 14s" and "stopped short" lines into failures once their cause is fixed. The Shvan van has no steering wheel part, so its driver's hands rest near the window.
2. Pit walk > 14 s: find the cause (route round the island/apron or the 14 s budget in the autoplay `Walk`) before changing anything.
3. Texture pass items still open from the plan: decals where the eye rests (stop line, oil, cracks), weather the flat booth walls and the glossy canopy/mast paint, break the 20 m ground tile; spruce trees still read low-poly/cartoon at the canopy-top band.
4. Contraband props are plain boxes (seen on the phone) — "not now" until the user says.
5. Then the user's next phase: proper gamification and game UI (competitor notes in `docs/MARKET_RESEARCH.md` §4).

### Tools added today (all in `Tools/Dev`, portable)
- `quick_compile.py <project root> Assembly-CSharp [Assembly-CSharp-Editor]`: compiles with the editor's bundled Roslyn without opening Unity. Set `UNITY_EDITOR_DIR` if the editor is not in `D:\Unity\Editors\6000.7.0f1\Editor`.
- `lum.py <shot dir> <shot names...>`: median luma, p10/p90, dark share, saturation, R/B per shot.
- `path_check.py`: Python replica of the spline mover; prints tightest radius and clearance per vehicle path against the layout obstacles.
- Gotcha (2026-12-18): one `cycle.ps1 -NoShots` rebuild flipped `M_Env_*` decal materials and `M_PH_Glass` to `_SrcBlend 1` / queue 3000 (committed and phone-checked: `_SrcBlend 5` / 2980). Not caused by a code change; it was reverted. If it shows up in a diff again, find out why before committing it.
- After editor runs, revert the noise files before committing: `ProjectSettings/QualitySettings.asset`, `AC_DriverSeated.controller`, TMP font assets. Never commit `Assets/_Recovery/` or `ProjectSettings/UnityConnectSettings.asset`.

### Earlier notes (2026-12-17 / 18 morning, kept for reference; the scene rework above supersedes layout and colour details here)
**Realistic drivers (Mixamo) are integrated, the two seat-clipping faults are fixed, and the drivers work on the Pixel 7** (2026-12-17, laptop APK; the app was uninstalled first with the user's OK because the PCs sign with different debug keys). Autoplay, two shifts, no exceptions: textured drivers seated with hands on the wheel, head turned to the officer with the window down, passport photo of the same person. That run, started on a warm phone, averaged about 35 FPS and ended at thermal status 3 (severe); the user reported the phone heating.

**Same evening, at the user's request (laptop):**
- **Real driver from arrival:** the silhouette swap is now by queue position, not camera distance (see "Realistic drivers").
- **Barrier lifts without walking:** "Lift barrier" is on the action bar wherever the officer stands on foot and in the desk close-up whenever a car waits at the entry barrier; the lever spot still offers it. The exit barrier still lifts from the Approve stamp. Note for Milestone C: the planned booth upgrade "Lv 0 manual lever outside → Lv 1–2 electric desk barrier switch" is now given from the start; that upgrade step needs a new reward (user to decide).
- **Camera turns to the car:** when a car stops at the inspection point, the officer's view eases round to it (`OfficerMotor.TurnToFace`), leaving the desk close-up if needed; a look drag or the stick cancels the turn. Not done within 15 m or with a panel open.
- **Heat:** `Core/ThermalGovernor.cs` (added at runtime by `DeviceQuality`) reads Android's thermal status and headroom every 5 s: level 1 (light / headroom 0.6) caps at 30 FPS, level 2 (moderate / headroom 0.8) also drops render scale 0.12 and shadow distance to 60 %; it steps back up after 45 s cooler. 30 FPS also while a full-screen panel covers the scene. Needs the built-in Android JNI module, enabled 2026-12-17 with the user's OK (`Packages/manifest.json`); `AndroidDevBuild` adds the `BORDERCHECK_ANDROID_JNI` define, which also turns on the tuned haptics. Logs `[BorderCheck] Thermal level N (...)` on each change. Pixel 7, cold start, 340 s autoplay (2 shifts): no exceptions, mean 50 FPS over 71 samples, level 1 once at headroom 0.60 (30 FPS) and back to 0 at 0.58, ended at thermal status 0 with skin 37 °C. Not like-for-like with the earlier warm run (35 FPS, status 3, 45 °C). Remote lift and the turn to the car ran (`camera mode Walk`), but from the desk spot the turn shows half booth window: see the queue.

**Gameplay and night-look pass (2026-12-17 late, laptop): written, compiled outside Unity, NOT yet built or run on the phone.** Plan and decisions: `docs/PLAN_GAMEPLAY_PASS.md` (the user chose all three ways to slow inspection, and UV now). In short: Lift barrier is the primary button; turn-to-car waits for the stick; new "Go to driver" walk round the car; autoplay lifts remotely (lever only for the run's first car); governor hysteresis (0.65 up / 0.55 down); headlamp parts glow at dusk/night with beams only on the barrier/stop/pit cars (`Vehicle/VehicleLights.cs`); torch is a HUD tool Off/Torch/UV (`Player/InspectionTorch.cs`); three search covers per bay with the package under one and a UV chalk mark (`Contraband/SearchCovers.cs`); papers gain an ENTRY PERMIT page, a UV LAMP and the passport state seal; questioning card at the window (`UI/QuestionsView.cs`, `Inspection/Interview.cs`). New faults: `ForgedPassport` (day 3+), `PermitExpired` and `StoryMismatch` (day 2+); a permit name typo counts as `NameMismatch`. Fairness check (same as `Editor/ShiftSmokeTest`, run outside Unity): 240 shifts, 1,200 travellers, 0 unfair.
- Compile without the editor: Roslyn in `D:\Unity\Editors\6000.7.0f1\Editor\Data\DotNetSdk` over `Assembly-CSharp.csproj` (script kept in the session scratchpad; recreate if needed: parse Compile/HintPath/DefineConstants, run `dotnet csc.dll`).
- A parallel session (`texture-pass`) is doing item 2 in this checkout and owns the editor, scene builder and environment art until it reports.

**Overnight realism pass (2026-12-18, done unless noted; full detail in `docs/PLAN_REALISM_PASS.md`):** cars drive smooth curves with bend speed and body pitch/roll (`VehiclePathMover`); booth 0.6 m west + canopy east columns on the shoulder (~2 m walkway beside a stopped car); east block (office, hangar, detention, trailer, impound) moved 6 m east (`EastShift`); arrested cars U-turn round the pit bay, drive the yard road and park in 2 impound bays, cleared only when off-camera (`VehicleQueueController.Impound`); texture-pass session's worn textures + grade for 4 moods committed (f8e39d6). Editor autoplay (`BorderCheck/Dev/Autoplay In Editor`) passes days 1-4, arrests log "Impounded". Route checker `Tools/Dev/path_check.py`, top-down `00_topdown` review shot, routes drawn on `docs/realism_topdown_routes.jpg`. NOT done: Pixel run (phone was on its lock screen all night), competitor screenshots (same), NightStorm still looks like Dusk, pit entry/exit bends still tight (R < 1 m, cars pivot into the pit), TurnBack R 2.5 m.

Arrest glitch cause (found 2026-12-18): `Arrest()`/`ArrestFromPit()` drive the car on `arrestPath`/`pitArrestPath`, which end on the apron ~2.4 m in front of `HangarShutter`, then `Depart()` calls `Destroy` at once, so the car vanishes in front of the hangar in full view. Fix planned: impounded cars stay parked (impound lot at x 12..20, z -17..-8, gate gap in its west fence at z -13.5..-10.5) or the shutter rolls up and the car drives in before it is removed out of sight. Layout research: `docs/CHECKPOINT_LAYOUT_RESEARCH.md` (lane 3.6 m, 1.5-2 m clear round a stopped car, no column within 2.5 m of the driver window line, pit in its own side bay). Pixel was locked at night (keyguard), so competitor screenshots wait for the user to unlock it.

Next step: when the texture session finishes, build the APK, run the Pixel autoplay (shots `queue_head`, `window_standing`, `questions*`, `papers_permit`, `papers_uv_*`, `uv_mark`, `*_uncovered`, `pit_under`), check headlamps in a Dusk or NightStorm run (`-mood Dusk`), then commit and push.

### Work in flight (in priority order)
| # | Item | State | Next action |
|---|---|---|---|
| 1 | **Realistic drivers** | Clipping fixed 2026-12-17 (laptop). Cause: the Ukrainer's wheel is named `Steernig_Wheel`, so the builder never found it and guessed the seat; the GAZ cab is one mesh with no wheel part. The builder now matches `steer`, and `Editor/DriverFit.cs` poses all six roster drivers in each seat and moves it inboard until none pokes out through the door (GAZ moved 19 cm; the other six cars 0 cm). Capture Close-up Shots logs a `Driver fit` line per car and driver (door clearance, hands-to-wheel). APK 103.3 MB (+6.6 MB). Checked on the Pixel 7 (see "Now"). | Still open: every car logs `[AutoPlay] walk to the driver's window blocked after 14s; placed there` (seen on the old desktop build too, so not from this fix); the pit-side shot shows torch glare rather than the driver. |
| 2 | **Environment texture pass** (started by Antigravity, continued by a Claude session) | Scripts fixed and run. New Poly Haven CC0 textures are staged in `Tools/TextureGen/staged/`, **not yet installed** in `Assets`. New grime/decal code (`Editor/EnvironmentDetail.cs`) and the morning grade compile but have **never run in Unity**. Source of truth: `docs/HANDOFF_ENVIRONMENT_TEXTURES.md`. | Follow that file's "Next, in order": before shots, install textures, `Tools/Dev/cycle.ps1`, look and retune. If the scene build throws in `EnvironmentDetail`, comment out its one `EnvironmentDetail.Apply(...)` line in `BorderPostSceneBuilder.Build()` to unblock the drivers work. |
| 3 | **Milestone C**: 6-pillar upgrades (§3C) | Approved, not started. Research done: `SaveData` already has `queueCapacityLevel`, `storageLevel`, `prisonLevel`, `payoutLevel`, `money`. | Plan first. Open question for the user: is today's approved look Tier 0, or must Tier 0 look worse than today? |
| 4 | **APK size pass** | Measured **59.2 MB** (from 96.7) on the desktop, then **parked by the user until the end**. Kept on branch `wip/size-pass-deferred` (a stash commit). | Only when the user asks: `git stash apply origin/wip/size-pass-deferred`. Before rebuilding, delete `Assets/_Project/Art/Fonts/TMP_*.asset` (+ `.meta`), then build the scene twice (the first build runs stale code). |

### Pixel 7 test plan (run after each of items 1 and 2 above)
The Pixel 7 is the only test phone. Nothing from today's driver or environment work has run on it yet; only the editor has been checked.

**Setup**
1. Turn on Wireless debugging on the Pixel (Developer options). Then `adb pair <ip>:<pair-port>` with the code shown and `adb connect <ip>:<port>`. adb lives in the Unity editor's `Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools`, and `Tools/Dev/common.ps1` finds it.
2. Each PC signs debug builds with its own key. An APK from the other PC will not install over the one on the phone (`INSTALL_FAILED_UPDATE_INCOMPATIBLE`); `adb uninstall com.arbisolapps.bordercheck` first, which wipes the save. `pixel_autoplay.ps1` now stops if the install fails.
3. Run `adb devices` and use the Pixel's serial with `-Serial`, or set `$env:BC_SERIAL`. If other phones are connected, never pick the RMX3939 or the Samsung.
4. Build the APK with **BorderCheck → Build Android APK** (Unity in Edit Mode, or via `Tools/Dev/editor_cmd.ps1`). Output: `Builds/Android/BorderCheck-dev.apk`. Note its size: the baseline is **96.7 MB**, and the drivers should add about 5–9 MB (an estimate).

**Automated run** (two full shifts with screenshots at every inspection step):
```powershell
.\Tools\Dev\pixel_autoplay.ps1 -Serial <serial>
.\Tools\Dev\pixel_autoplay.ps1 -Serial <serial> -NoInstall -Extra "-mood morning"
.\Tools\Dev\pixel_autoplay.ps1 -Serial <serial> -NoInstall -Extra "-mood nightstorm"
.\Tools\Dev\pixel_autoplay.ps1 -Serial <serial> -NoInstall -Extra "-qualityTier low"
```
It must end with `[AutoPlay] done` and no `Exception` lines. Screenshots land in `Builds/Device/autoplay/` (window, bonnet, boot or cargo, pit, papers, decision). Look at them; don't rely on the log alone.

**What to check**
| Area | Pass when |
|---|---|
| Drivers at the window | A real textured driver sits behind the wheel. No knee or arm through the door (the editor check is the `Driver fit` log lines). Hands on the wheel. Not floating or sunk in the seat. |
| Head turn | With the window down and the officer close, the driver turns their head toward the camera smoothly. With the window up, they face forward. |
| Driver budget (2 GB rule) | Only cars from the barrier onward show the full driver; queued cars further back keep the silhouette. No cartoon driver as a car pulls in. |
| Passport photo | The papers show the same person as in the car (same model, same tint, a man or woman matching the passport name): head and shoulders, not cropped, on the grey backdrop. |
| Environment pass (after item 2) | Morning no longer plasticky; road puddles not black blotches; grime where walls meet the ground; no floating or flickering decals; night not too dark; pit walls fine-grained. Compare with `Tools/TextureGen/staged_before_shots/`. |
| Frame rate | `.\Tools\Dev\fps_compare.ps1` (cold phone, about 8 minutes, results in `Builds/Device/fps_compare.txt`). Target 60 FPS on the Pixel 7, with no drop at the booth when a driver appears. |
| Memory | During a shift: `adb -s <serial> shell dumpsys meminfo com.arbisolapps.bordercheck`. Target **< 450 MB** total PSS with `-qualityTier low` (the 2 GB phone budget). |
| Regressions from Step 2 | Joystick and look, all close-ups, torch, contraband visible, stamps, shift summary, Day 2 start. |

**Manual pass** (hand-held, 5 minutes): play one shift yourself. Approve one car, deny one and arrest one; open every compartment and the papers. Watch for stutter when a car pulls up (the driver spawning) and when the papers open (the photo render).

Report results to the user with the screenshots. Anything that fails goes back into "Work in flight".

### Realistic drivers — how it fits together
- **Files:** `Assets/_Project/Art/Models/Drivers/` holds `Brian`, `David`, `Joe`, `Leonard` (men), `Kate`, `Megan` (women) and `Animations/Driving.fbx`, all Mixamo "FBX for Unity" (Mixamo licence: free for commercial games, no credit needed). Plus `Textures/<Name>/` (extracted, 1024 px on disk), `Materials/<Name>/` (external materials), `DriverRoster.asset`, and `AC_DriverSeated.controller`.
- **Import rules** (`Editor/DriverModels.cs`): Humanoid, high mesh compression, textures capped at **512 px ASTC 6x6** on Android, normal maps typed as NormalMap. **BorderCheck → Build Driver Roster** (also run by the scene build) extracts textures, makes the external materials, attaches textures by Mixamo naming (sheet `1001` = body, `1002` = hair cards when present), sorts men and women by file name, and builds the seated controller. **To add a character:** download from Mixamo ("FBX for Unity", T-pose), rename the file to the character's first name (women's names must be in `FemaleModels`), drop it in the folder, and run the roster.
- **Runtime:** `NPCDataGenerator` sets `Traveller.female` from the first name. `ShiftController.Assign` calls `DriverSeat.Seat`, which picks a stable model and tint from a hash of the passport name. `DriverSeat` shows the cheap silhouette until the car moves up to the entry barrier (`VehicleQueueController` calls `DriverSeat.Feature` as it drives to slot 0, about 18 m from the booth), then the full model for good. So only the barrier car, the inspected car, the pit car and a leaving car carry a full driver (2 GB phones). Changed 2026-12-17 at the user's request: the old 7.5 m camera-distance swap showed the cartoon silhouette as each car pulled in. `DriverLook` turns the head toward the officer when the window is down and the camera is within 4.5 m (`MotionTokens.DriverGlance`). `PassportPhotoBooth` (at y = 300 in the scene) renders a 256x320 photo per traveller into `DocumentsView`'s photo box.
- **Gotchas learned:**
  - Chrome silently drops Mixamo downloads made by automation. The user downloaded them by hand.
  - Mixamo names exports `ChNN_nonPBR.fbx`; rename them on arrival.
  - Textures cannot be linked to materials while an FBX is importing (`LoadAssetAtPath` returns null there), so they are attached afterwards in `WireMaterials`.
  - Edit mode does not run Animators: `CloseUpShots` bakes the pose with `AnimationClip.SampleAnimation`. Runtime uses the Animator normally.

### Dev tools added for this move (portable, no machine paths)
- `Tools/Dev/editor_cmd.ps1 -Commands "BorderCheck/..." -Done "<log regex>"` sends menu commands to the open editor and prints their `[BorderCheck]` log lines. After editing scripts, send the scene build first, wait for `Library/ScriptAssemblies/Assembly-CSharp-Editor.dll` to change, then send the real commands: the first command runs the old compiled code.
- `Tools/Dev/pixel_autoplay.ps1 [-Serial <adb serial>]` installs `Builds/Android/BorderCheck-dev.apk`, runs the `-autoplay` two-shift smoke test, and pulls screenshots to `Builds/Device/autoplay/`. The Pixel 7's wireless serial changes per pairing (read it from `adb devices`, or set `BC_SERIAL`). **Never use the RMX3939** (`0H54415I24100412`).
- Build the APK with **BorderCheck → Build Android APK** (managed stripping pinned to Minimal in `AndroidDevBuild.cs`; that is what every device run was verified with).
- Fairness check: **BorderCheck → Run Shift Fairness Check** (last result: 240 shifts / 1,200 travellers passed).

### Commit history for today
- `1e004e5`: playable shift loop and realistic inspection (Step 2 plus the six inspection fixes, verified on the Pixel).
- Next commit (this move): drivers, the environment texture pass in progress, the portable tools, and this handoff.

---

## 1. Project Identity & Hard Constraints

| Item | Finalized Decision |
|---|---|
| **Project Name** | `BorderCheck` (never use `"Contraband Police"` — trademarked) |
| **GitHub Repo** | `https://github.com/arbisolapps/BorderCheck.git` (branch: `main`) |
| **Git Author** | `itsaqeeldev <aqeelabbas34@gmail.com>` |
| **Local Path (Desktop PC)** | `C:\Users\workw\UnityProjects\BorderCheck` |
| **Engine & Version** | **Unity `6000.7.0f1` (URP 3D, C#)** — **MUST match exact version on both PCs** |
| **Target Platforms** | Android first (Pixel 7 `panther`, plus **2 GB RAM / older chip compatibility**), iOS App Store later |
| **Cash Budget** | **\$0** (CC0/MIT/Unity Personal, or CC BY credited in `CreditsList.cs`) |
| **Setting** | Early-1990s post-Soviet crumbling border checkpoint of a new fictional country; 4 dynamic shift moods (Morning, Golden Hour [default], Rainy Dusk, Night Storm) |
| **3D / Scene Workflow** | `BorderPost.unity` is **procedurally generated** by `Assets/_Project/Editor/BorderPostSceneBuilder.cs` + helpers (`BuildingKit.cs`, `PostDressing.cs`, `VehiclePrefabs.cs`, `PolyHavenProps.cs`). Never hand-edit `BorderPost.unity` directly or the next rebuild will overwrite your edits. |

---

## 2. What Is Complete & Approved (Latest Commit Before Handoff: `13c53eb`)

### A. Visual Direction Overhaul (APPROVED by User)
1. **Tightened Compound & Hero Landmarks (`31498a8`):**
   - `BorderPostSceneBuilder.cs`: Compacted compound (`EntryZ = -9.5f`, `ExitZ = 15.5f`, `FenceZ = 18.8f`, `PitMin = (6.55, 6.2)`, `PitMax = (7.45, 10.2)`).
   - Moved `CheckpointBooth_Concrete` onto the inspection island (`x = -1.65, z = 0.3`) facing `+X` straight at the driver's window, with a glowing red desk barrier switch, megaphone, roof fascia, and chimney smoke.
   - Added hero `OverheadCanopy_Customs` with 3× Poly Haven `hanging_industrial_lamp` fixtures and `T_Fascia_Customs.png`.
   - Switched skybox from `hausdorf_meadow_2k.hdr` to `dam_road_2k.hdr` (mountain forest backdrop).
   - Added warm mullioned `T_LitWindow.png` quads on `CustomsOffice` & `DetentionBlock`, `rollershutter_door` + apron light on `SearchHangar`, recessed pit light, relocated `Impound` to `z = -17..-8`, upgraded `ReflectionProbe_Post` to 256px box-projected.
   - `VehiclePrefabs.cs`: Weathered Soviet paint tints, bright headlights (`intensity 28f` + mist cones), ACES-tuned crimson taillights, soft radial under-car `ContactShadow` quad (`T_ContactShadow.png`), idling `ExhaustVapor` particles (`T_SoftPuff.png`), and properly seated `DriverSilhouette` (including forward cab on GAZ-53).
2. **4-Mood Anti-Dull Environment & World Life (`6012de6`):**
   - `Assets/_Project/Scripts/World/ShiftAtmosphereController.cs`: 4 live moods — `Morning`, `GoldenHour` (default hero look), `Dusk`, `NightStorm` (with lightning flash loop). Supports launch arg `-mood morning|goldenhour|dusk|nightstorm`.
   - World life & color accents: `LaneSignalLight.cs` (Red/Green canopy signals tied to `BarrierArm.IsOpen`), `RotatingBeacon.cs` (amber spinning beacons), `FlagWindWave.cs` (4-segment fluttering flags), booth `ChimneySmoke`, orange/white safety cones, painted blue/red/yellow oil drums, and `+8` saturation in `BorderPost_Volume.asset`.
   - `Assets/_Project/Editor/ReviewShots.cs` captures both standard shots and `mood_01_morning.png`..`mood_04_night_storm.png` into `Builds/Shots/`.
3. **Real CC0 Foliage & Forest Horizon (`13c53eb`):**
   - `Tools/TextureGen/download_nature_props.py` downloaded 4 lightweight (<1 MB) CC0 Poly Haven foliage assets (`shrub_02`, `shrub_03`, `fern_02`, `weed_plant_02`) into `Assets/_Project/Art/Models/PolyHaven/` with packed RGBA `*_diff_1k.png` for double-sided URP alpha cutout (`_AlphaClip = 1`, `_Cutoff = 0.38`, `_Cull = 0` in `PolyHavenProps.cs`).
   - Removed polka-dot `GrassPatch` tufts and flat `PerimeterHills` wall; replaced thin birch sticks with dense multi-tier `PostDressing.SpruceGrove` (`T_PineBough.png`).
4. **2 GB RAM / Low-End Device Protection (`6012de6` + `13c53eb`):**
   - `Assets/_Project/Scripts/Core/DeviceQuality.cs`: High tier = 2× MSAA, 2048 2-cascade soft shadows, `renderScale = 0.92f`, `shadowDistance = 36f`. Low tier (`QualityTier.Low`) sets `QualitySettings.globalTextureMipmapLimit = 1` (~75% less texture VRAM), MSAA 1x, disables ReflectionProbes/post-FX/`TierOptional` foliage & smoke particles while keeping all 4 moods and under-car contact shadows active.
   - Android **ASTC 6×6** enforced across road, building, prop, foliage, and vehicle texture importers (`ASTC_HDR_6x6` max 1024 on `dam_road_2k.hdr`).

### B. Quick Visual Polish Items (Do First Before Gameplay Pass 1) — all three done 2026-12-17
- **Done:** Booth-sill glow was both barrier beacons: `BuildWarningBeacon` takes a world position but `BuildBarrier` passed a local offset, so both sat at world (0, 1.05, 0) outside the booth window. They now sit on their barrier housings.
- **Done:** `Editor/VehicleWear.cs` generates `T_VehGrime_Detail.png` (tileable linear detail map on paint, URP `_DETAIL_SCALED`, per-car strength via `_DetailAlbedoMapScale`) and `T_VehMud_Atlas.png` (spray band, arch fan, two clumps), and builds one mud mesh per vehicle (`Art/Meshes/Vehicles/Mesh_Mud_*.asset`, one draw call, alpha-clipped `M_Veh_Mud`). Quads are ray-fitted to the body and dropped if they float.
- **Done:** `VehicleAppearance` rolls a `Look` per spawn (14-colour palette with no repeats among the last 5 cars, condition 0..1 → smoothness 0.18–0.58 and fade, metallic 0.05–0.28, primer-grey hood or boot on half the beaters, mud amount/wetness via `_Cutoff`/`_BaseColor`, muddy tyres) through `MaterialPropertyBlock`s only. `Apply(Look)` is public; `ReviewShots` uses fixed looks and writes `13_queue_variety` and `14_mud_closeup` (Golden Hour).
- **Done (item 1, no download):** skybox switched to the in-project `hausdorf_meadow_2k.hdr` (flat, open horizon) with `_Rotation` 90 so the approach road (-Z) faces its forest hill; its distant houses sit behind the side spruce belts plus three new groves at the far approach (`BuildLandscape`). Scene lighting barely changed (only the sky got brighter in frame). `dam_road_2k.hdr` is now unused; delete only with the user's OK. A puresky HDRI remains an option if the overcast clouds ever look wrong.
- Gotcha: `Mathf.SmoothStep(a, b, t)` interpolates between a and b; it is not the shader smoothstep. `VehicleWear.Edge` is.

#### Brief
1. **Replace `dam_road_2k.hdr` Skybox (GIANT Background Bushes Bug — Caught by User 2026-12-17):**
   - *Cause:* Looking down the inbound approach road (`-Z`, behind the kiosk and queued cars), `dam_road_2k.hdr` was shot next to a steep close-up dirt embankment with roadside weeds — projected onto the infinite skybox, those weeds look like **giant 50-foot bushes** towering behind the flat road!
   - *Fix:* Replace `dam_road_2k.hdr` with a Poly Haven **`puresky`** 2K HDRI (zero close-up embankments/bushes/houses — e.g. `qwantani_dusk_2_puresky_2k.hdr` or `kloofendal_48d_partly_cloudy_puresky_2k.hdr`, ASTC_HDR_6x6 max 1024 on Android). Then add a soft distant 3D treeline (`SpruceGrove`) + subtle low-poly distant mountain ridge silhouette far beyond the `-Z` approach and right-hand perimeter so the ground blends smoothly into fog + sky with zero horizon seam.
2. **Booth Window Sill Beacon:** In `mood_02_golden_booth.png` / `04_inbound_lane.png`, remove/reposition the tiny stray glowing yellow beacon cylinder near the booth window sill (`CheckpointBooth_Concrete` children near `x = -0.3, y = 1.2`).
3. **Weathered Vehicles + Random Color & Condition Variety (User Requested 2026-12-17):**
   - *Current gap:* In `Assets/_Project/Editor/VehiclePrefabs.cs`, `ConfigureOpaque()` hardcodes `Kind.Paint` to `smoothness = 0.72f`, `metallic = 0.25f` over clean `Generic_bodymat_dif.jpg`, and `MudLayer` (line 211) is an **empty GameObject** with no mud meshes/decals inside. In `Assets/_Project/Scripts/Vehicle/VehicleAppearance.cs`, `Awake()` only tints `_BaseColor` with no roughness/grime/rust variation, making every vehicle look showroom-new.
   - *Required fix:*
     - Add subtle tileable road-grime / dust / rust-speckle detail (`_DetailAlbedoMap` / weathered paint texture, ASTC 6×6) to vehicle paint materials so cars no longer look brand new.
     - Populate `MudLayer` in `VehiclePrefabs.cs` with real lower-door / rocker-panel / wheel-arch / bumper mud splatter decals + muddy tyre tinting so `IsMuddy` is unmistakably visible (also feeds the Mud Tracks smuggler clue).
     - Upgrade `VehicleAppearance.cs` to randomize **both color and wear condition per spawned vehicle** via `MaterialPropertyBlock` (no material copies, 2 GB RAM safe): wider 1990s car color palette (distinct hues like faded crimson, Soviet sky blue, mustard ochre, olive green, oxidized cream, burnt orange, forest teal, slate grey, worn maroon, rusty brown, etc.), per-car randomized `_Smoothness` (`0.18` oxidized beater → `0.58` maintained sedan) and `_Metallic` (`0.05–0.28`), optional mismatched primer-grey hood/door panel on beaters, and randomized dust/mud intensity. Also apply varied weathering/colors across queued vehicles so every car in the line looks distinct.

---

## 3. Finalized Gameplay & Upgrade Blueprint (Build Next!)

### A. Controls & Inspection Flow (Replaces `TapToWalkController`)
User explicitly decided against amber tap-to-walk ground rings and against clunky/twitchy joysticks (see `docs/MARKET_RESEARCH.md`):
- **Movement:** **Weighted FPS Virtual Joystick** on the left half of the screen (~2.4 m/s calm walking speed, gentle acceleration/deceleration curve, subtle head-bob) + **Right-half touch drag to look** (`LookDragInput`). Keep the player bounded inside the compound via `CharacterController` + simple perimeter colliders.
- **Snap-to-Inspect Close-Ups:** Approaching an interactive hotspot (or tapping its crisp context button when nearby: `Driver Window`, `Bonnet`, `Boot / Cargo`, `Under-Car Pit`, `Booth Desk / Barrier Switch`) smoothly transitions `CameraModeDirector` / `InspectionCameraRig` into a **steady, hands-free close-up anchor** so document inspection, UV flashlight sweeps, and crowbar tapping never fight movement. Include a clean `Back / Step Away` button.
- **Barriers (user, 2026-12-17):** the entry barrier lifts from anywhere ("Lift barrier" on the action bar), not only at the lever; the exit barrier lifts with the Approve stamp. When a car stops, the view turns to it.
- **Zero Wait Timers & Fair Monetization:** No 5-min/2-hr wait gates, no energy hard-locks, voluntary Rewarded Ads only (e.g., 2× shift bonus).

### B. Core Inspection Loop & Tactical TMP UI
Replace the temporary `LegacyRuntime.ttf` `UiTheme`/`ActionBarView` with crisp **TextMeshPro (TMP)** UI (using `Courier Prime` for documents & `Barlow Condensed` for tactical HUD):
1. **Top Tactical HUD:** `DAY 1 | $250 | Cars: 2/5 | Mood icon` + compact tool bar (`Documents`, `UV Torch`, `Crowbar/Knife`, `Radio Log`, `Daily Decree`, `Upgrades`).
2. **Physical Desk Documents (`DocumentsView`):** Large, high-contrast, easy-to-read **Passport**, **Vehicle Registration / Cargo Manifest**, and **Daily Decree** pinned on the clipboard, plus a live 3D mugshot (`RenderTexture` or crisp driver portrait). Tap mismatched fields to mark discrepancies (date expired, wrong plate, banned entry reason, misspelled name, wanted smuggler match via crackling **Booth Radio Bulletin**).
3. **Physical Vehicle & Contraband Search:**
   - Open hood, trunk, or GAZ-53 cargo doors (`VehicleAppearance` / `VehicleRig` animated lids).
   - Spawn real 3D contraband props (`Cash`, `Alcohol`, `Tobacco`, `Drugs` inside `ContrabandStash` zones: hood, trunk, spare tire/panel, cargo crates, under-car pit).
   - **UV Flashlight** reveals secret smuggler UV stamp/markings on suspicious panels/crates; **Crowbar / Knife** cracks open stashes with tactile tap + audio + haptic feedback.
4. **Decision & Physical Stamp Slam:** `APPROVE` (green stamp → lift exit barrier), `DENY / TURN BACK` (red stamp → U-turn out), `WAVE TO PIT` (pull car into side pit bay to inspect undercarriage or juggle 2 cars), `ARREST` (escort/send to Detention Block + confiscate contraband to Impound).
5. **Day-by-Day Escalation (4–5 cars/shift):**
   - **Day 1:** Passports, Plates, Daily Decree (Morning / Golden Hour).
   - **Day 2:** Trunk/Bonnet search + Crowbar/Knife + Arrests.
   - **Day 3:** UV Flashlight + hidden panels + Rainy Dusk shifts.
   - **Day 4:** Driver Bribes (Accept for risky cash vs. Arrest!) + GAZ-53 Cargo Trucks + Night Storm shifts.
   - **Day 5:** Under-Car Pit Bay checks + waving vehicles aside.
   - **Day 6+:** K-9 Sniffer Dog + multi-layer smugglers.

### C. Approved 6-Pillar Infrastructure Upgrade System (Visual + Mechanical)
Expand `SaveData` in `SaveManager.cs` and implement `Assets/_Project/Scripts/World/PostUpgradeController.cs` so every upgrade **visibly transforms `BorderPost.unity` AND changes gameplay**:

| Pillar | `SaveData` Field (0–3) | Visual Progression (`Tier_0` → `Tier_3` in `BorderPost.unity`) | Mechanical Gameplay Impact |
|---|---|---|---|
| **1. Road & Inbound Lanes** | `roadLevel` | Lv 0 cracked mud-edged tarmac + puddles → Lv 1–2 patched asphalt + lane stripes + curbs → Lv 3 clean dark highway apron + reflective markers + 2-stage queue | Faster car pull-in speed (`VehicleQueueController`), higher daily traffic cap, and **muddy smuggler tire tracks** pop visually on clean asphalt |
| **2. Guard Booth & Barriers** | `boothLevel` | Lv 0 rusty manual lever outside → Lv 1–2 electric desk barrier switch + intercom → Lv 3 reinforced booth + **auto-plate scanner** & red mismatch LED + dual-gate remote | Saves walking outside for every car; Lv 3 auto-flags plate mismatches on the desk |
| **3. Canopy & Floodlights** | `canopyLevel` | Lv 0 dim single bulb / bare posts → Lv 1–2 full CUSTOMS canopy + 3 cage lamps + Red/Green lane signals → Lv 3 bright LED floodlights + under-canopy UV strip | Massively improves visibility inside trunks/cabins during **Dusk** & **Night Storm** shifts |
| **4. Search Hangar & Pit Bay** | `hangarLevel` | Lv 0 open outdoor pit → Lv 1–2 covered Search Hangar + bright pit worklights + tool rack → Lv 3 hydraulic lift / **X-ray scanner gate** (outlines 1 contraband zone on trucks) + fast tool repair bench | Lets you wave suspicious cars/trucks into side bay; Lv 3 cuts GAZ-53 cargo search time in half |
| **5. Contraband Impound** | `storageLevel` | Lv 0 small wire pen (5 crates) → Lv 1–2 roofed warehouse (15 crates) → Lv 3 armored vault (35 crates) + auto-dispatch convoy | Higher capacity (no mid-shift full-storage interruptions) + **+25% contraband bounty** |
| **6. Detention & Security** | `prisonLevel` / `securityLevel` | Lv 0 2 cramped cells → Lv 1–2 5 reinforced cells + watchtower searchlight → Lv 3 10 cells + **K-9 Sniffer Dog kennel** at booth | Watchtower deters runners; **Sniffer Dog** barks near the exact zone (`Hood`/`Trunk`/`Cargo`/`Pit`) holding hidden contraband |

- **2 GB RAM Implementation Rule:** Do **NOT** create separate scenes per upgrade level. Use `Tier_0`..`Tier_3` child groups inside `BorderPost.unity` (`SetActive(tier == activeTier)`) + material swaps on the existing road mesh. Play a crisp 2-second camera pan + dust puff + construction clank SFX on purchase (no fake mobile build timers).

---

## 4. Recommended Implementation Order for Claude

1. **Milestone A — Vehicle Weathering/Variety + Controls + Core Playable Loop (Gameplay Pass 1):**
   - Clean up the stray yellow beacon on the booth sill (`BorderPostSceneBuilder.cs`).
   - Add real vehicle weathering/dirt/mud + wider randomized paint & wear variety (`VehiclePrefabs.cs` + `VehicleAppearance.cs` — see §2B).
   - Replace `TapToWalkController` / amber walk rings with **Weighted FPS Virtual Joystick** + `CharacterController` + **Snap-to-Inspect** anchors.
   - Wire `InspectionController`, `NPCDataGenerator`, `VehicleQueueController`, `ShiftAtmosphereController`, and `SaveManager` into a complete end-to-end 4–5 car shift loop (Day 1 → Shift Summary → Day 2).
   - Build crisp **TMP UI**: Top Tactical HUD, legible **Passport / Manifest / Daily Decree** desk panel, **Radio Bulletin** subtitle/log, physical **APPROVE / DENY / PIT / ARREST** stamp slam + haptics, and **End-of-Shift Summary**.
2. **Milestone B — 3D Contraband, Tools & Audio Feel:**
   - Add interactive 3D contraband props (`Cash`, `Alcohol`, `Tobacco`, `Drugs`) inside Hood/Trunk/Cargo/Pit (`ContrabandStash`), working **UV Flashlight** beam/reveal, and **Crowbar/Knife** crack-open interaction.
   - Add free CC0 audio SFX into `Assets/_Project/Audio/` (stamp thud, paper flip, metallic barrier clang, car idle/drive, rain/wind ambience, radio static, crowbar pry, dog bark).
3. **Milestone C — 6-Pillar Infrastructure Upgrade System:**
   - Extend `SaveData` & `GameConfig`, build `PostUpgradeController.cs` + `UpgradeBoardView` (accessible at booth desk or between shifts), author `Tier_0..Tier_3` toggles & road material swaps in `BorderPostSceneBuilder.cs`, and wire all 6 mechanical hooks (including Lv 3 Plate Scanner, X-Ray outline, and K-9 Sniffer Dog).
4. **Milestone D — Pixel 7 Live Device Build & Profiling:**
   - Install **Android Build Support** (OpenJDK + SDK & NDK) for Unity `6000.7.0f1` on this PC (see §5 below), then run **BorderCheck → Build and Run on Android Device** (`AndroidDevBuild.cs`, package `com.arbisolapps.bordercheck`) targeting Pixel 7 (`-s adb-29211FDH200FT8-mHOObS._adb-tls-connect._tcp`). Verify 60 FPS on Pixel 7 and test `QualityTier.Low` memory footprint (<450 MB RSS for 2 GB devices).
5. **Post-MVP Roadmap (Steps 6–10 → Google Play Launch & iOS):**
   - **Step 6 (Depth & Tutorial):** 30-second interactive Day 1 tutorial (guided first 2 cars), Day 4+ Bribe dilemmas, urgent Radio alerts, Career Ranks & Daily Quests.
   - **Step 7 (Polish & Game Feel):** Driver animations/short excuse bubbles matching passport mugshots, stamp slam + haptics + full audio mix, Settings menu (look sensitivity, invert-Y, manual Low/Med/High graphics preset, audio sliders, privacy policy link).
   - **Step 8 (Monetization & Compliance, \$0):** Google AdMob (**Rewarded Ads only** at launch), Firebase Analytics + Crashlytics (free Spark tier), UMP/GDPR consent, free GitHub Pages Privacy Policy.
   - **Step 9 (QA & Play Closed Testing):** Signed IL2CPP ARM64 `.aab` (<120 MB), 20-min thermal/RAM stress test on Pixel 7 + `QualityTier.Low` (<450 MB RAM), start Google Play's mandatory **14-day / 12-tester Closed Testing** early.
   - **Step 10 (ASO Launch & v1.1/iOS):** High-contrast store screenshots + 30s trailer (never use `"Contraband Police"` in metadata), v1.1 localization + extra vehicles/Axe + optional `Remove Ads` IAP, then iOS App Store Xcode build from same Unity project.

---

## 5. Dev Tooling, Automation & Gotchas on This PC

- **Automated Unity Rebuild & Screenshot Pipeline:**
  - `Assets/_Project/Editor/CommandFileRunner.cs` watches `Temp/BorderCheckCommand.txt` whenever Unity `6000.7.0f1` is open in **Edit Mode** (it skips while in Play Mode!).
  - Run `& 'C:\Users\workw\UnityProjects\BorderCheck\Tools\Dev\cycle.ps1'` from PowerShell to focus Unity, wait for compilation, run `BorderCheck/Build BorderPost Scene (Milestone 1)`, and render all review + 4-mood shots to `Builds/Shots/`.
- **Desktop Path (OneDrive):** On this Windows PC, Desktop is `C:\Users\workw\OneDrive\Desktop` (`[Environment]::GetFolderPath('Desktop')`), NOT `C:\Users\workw\Desktop`.
- **Android Build Support (Desktop PC):** installed 2026-12-17 (Android Build Support, OpenJDK, SDK & NDK) under `C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Data\PlaybackEngines\AndroidPlayer`; adb is in its `SDK\platform-tools`. `BorderCheck/Build Android APK` builds `Builds/Android/BorderCheck-dev.apk` without installing; install with `adb -s 29211FDH200FT8 install -r`.
- **Unity does not refresh while the PC is locked:** with the screen locked the editor never gets focus, so `Assets > Refresh` sees no file changes and nothing compiles. A clean editor restart (`Unity.exe -projectPath <repo> -logFile <repo>\Logs\Editor.log`) compiles at startup without focus. Launch with `-logFile` so `cycle.ps1` reads the right log.
- **Compile check without the editor:** Unity's own compiler runs on the response files in `Library/Bee/artifacts/<dag>/Assembly-CSharp*.rsp` (`DotNetSdk\dotnet.exe exec DotNetSdk\sdk\<ver>\Roslyn\bincore\csc.dll -nostdlib -noconfig @file.rsp`); swap the `.cs` list for the current files to check code Unity has not seen yet.
- **ADB Device Selection:** Several phones may be connected. The Pixel 7 is the only test device; its serial changes with each wireless pairing (it was `192.168.1.20:36305` on 2026-12-17, and USB serial `29211FDH200FT8`), so read it from `adb devices` and pass it with `-s`. Never use the Samsung (`RZCX727QWCX`) or the RMX3939 (`0H54415I24100412`).
- **Poly Haven & Unity Gotchas:**
  - Never overwrite a Poly Haven model's root scale (cm FBX files carry `×100` there).
  - Never mark moving parts (`BarrierArm`, `SearchlightSweep`, `RotatingBeacon`, `FlagWindWave`) as `Static` or Android static batching freezes them.
  - `desk_lamp_arm_01` was intentionally dropped (broken nested rig scale).
  - Unity `6000.7` may auto-add `com.unity.ai.*` packages to `Packages/manifest.json` — keep them removed before committing.
- **Never `git checkout` the scene while Unity has it open.** Unity then shows a "modified externally" dialog, which blocks every command until someone presses Reload. To drop scene noise, rebuild it again instead, or close the scene first.
- **Unity empties `Temp/` when it opens,** so a command queued while the editor is closed is lost. Queue it again once the editor has loaded. On 2026-12-19 the editor closed by itself some time after an editor autoplay, with no crash report; `Unity.exe` started with no arguments only opens the Hub, so reopen it with `-projectPath` and `-logFile`.
- **Editor autoplay:** `BorderCheck/Dev/Autoplay In Editor` runs fine with Unity in the background. `CommandFileRunner` skips commands during play, so to leave play mode from outside, use Edit > Play Mode > Play. Shots go to `%USERPROFILE%/AppData/LocalLow/ArbiSol/BorderCheck`.
- **2-PC Git Discipline (Desktop + Ryzen 5 7320U / 16 GB RAM Laptop):**
  - Always `git pull` before opening Unity; always commit `.meta` files together with assets; keep exact Unity `6000.7.0f1` on both machines.

---

## 6. Key Reference Files in This Repo
- `CLAUDE.md` — Concise project rules for Claude.
- `docs/MARKET_RESEARCH.md` — Competitor review analysis (why we chose weighted FPS joystick + Snap-to-Inspect + zero wait timers + big TMP fonts).
- `docs/GAME_DESIGN_AND_MODEL.md` — Full economy, documents, rules, and signature 1990s features (Radio Bulletins, Mud Tracks, Daily Decree).
- `docs/ASSET_KIT_AND_VISUAL_BIBLE.md` — Art direction, lighting recipe, and free CC0 asset sources.
- `docs/TECHNICAL_ARCHITECTURE.md` — Namespaces, scene hierarchy, and C# script layout.
- `Assets/_Project/Editor/BorderPostSceneBuilder.cs` — Master procedural scene generator.
- `Assets/_Project/Scripts/World/ShiftAtmosphereController.cs` — 4-mood atmosphere system.
- `Assets/_Project/Scripts/Core/DeviceQuality.cs` — 2 GB RAM / Low-Mid-High quality tier manager.
