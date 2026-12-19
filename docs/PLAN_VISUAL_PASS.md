# Plan: visual pass (environment, lighting, weather, vehicle motion)

Written 2026-12-19 by the planning session, on base commit `303c8a7`. The worker's brief is `docs/briefs/VISUAL_PASS_WORKER_HANDOFF.md`. The evidence behind this plan is `docs/AUDIT_2026-12-19.md`.

Decisions here win over older notes. The project's hard rules (`CLAUDE.md`) win over everything.

## 1. The owner's words (2026-12-19)

> "your points number 1 5 are planned for next milestone before that i wanted a perfect environment and physics and also there was issue that in rain sun rays were showing ... analyze and give me solution how to make it 'VISUALLY' better with better graphics and physics and wheather and lighting etc ... create detailed handoff for the worker who will work on this you will plan it"

Reading: sound (audit point 1) and progression or money (point 5) wait for the next milestone. This pass is about what the player sees: the environment, how light and weather behave, and how cars move.

## 2. What is wrong today, with proof

All pictures are on the desktop PC under `Builds/` (not in git). Phone numbers are from the Pixel 7 on 2026-12-19.

| # | Fault | Proof | Cause |
|---|---|---|---|
| F1 | Sun in the rain: hard cast shadows from the sun on the ground and walls while it rains. | `Builds/Device/visual_before/stop_morning_rain.png` and `stop_goldenhour_rain.png` (mast, pole and eave shadows in rain; Morning has every lamp off, so the sun is the only source); `farroad_goldenhour_rain.png` (tree shadows on the wet road). | Confirmed. The mood sets the sun (GoldenHour: intensity 2.0, shadow strength 0.8, `ShiftAtmosphereController.cs:97-100`) and then its weather (`:112`, Drizzle). `WeatherController` never touches the sun, shadows or sky. It happens in normal play: `ShiftController.MoodFor` (`:120-126`) gives GoldenHour, which always brings drizzle, on days 1, 5, 9 and so on. **Not yet isolated:** the warm glare on wet paint and road in the close-ups (`Builds/Device/autoplay_prev_1314/auto_d2_09_hood_closed.png`) was shot with the torch on, so it may be the torch, the sun or both. The searchlight beam (`M_LightShaft_Cool`) is in the scene and was not checked by day. |
| F2 | Far road turns pale blue with a straight edge in rain. | Same view dry and wet: `Builds/Device/visual_before/farroad_goldenhour_dry.png` and `..._rain.png`. | Wetness is the trigger (proved by the pair). The edge sits on a road tile boundary. Likely: tiles outside the reflection probe box (z -25.7 to 26.3, `BorderPostSceneBuilder.cs:1287-1292`) reflect the bright sky. Not yet confirmed by a test. |
| F3 | Sky is a flat white or flat blue sheet in every mood. No cloud shape, no depth. | `Builds/Shots/mood_01..04_*_lane.png`. | The HDRI's horizon band was painted out on 18 Dec and exposure lowered; nothing replaced the cloud structure. |
| F4 | Morning and GoldenHour look alike. | `lum.py`: luma 99 vs 82, saturation 0.11 vs 0.18, red/blue 1.02 vs 1.06. | GoldenHour was made a grey overcast day in the 18 Dec colour pass (an owner decision). |
| F5 | Windows glow orange in full daylight. | `Builds/Shots/mood_01_morning_officer.png`. | `windowEmissionScale` per mood is too high for Morning and GoldenHour. Not confirmed; read the values first. |
| F6 | Flat contact between objects and ground; props look placed, not grounded. | `Builds/Shots/21_eye_bonnet.png`, `23_eye_apron.png`. | No ambient occlusion; `Assets/Settings/Mobile_Renderer.asset` has no renderer features. |
| F7 | Spruce trees are stacked cones; bare brown ground beyond the apron; a heavy brown mud band down the lane; a clean white stop line. | `Builds/Shots/24_wide_post.png`, `21_eye_bonnet.png`, `00_topdown.png`. | Known open texture-pass items. |
| F8 | Booth desk view (the start of every shift) is the weakest view: bare wall, plain desk, calendar reads January 1992 while the game date is March 1993. | `Builds/Shots/06_booth_interior.png`; `Tools/TextureGen/generate_vibe_textures.py:710-711`. | Less dressing than the yard. |
| F9 | Entry lever is a flat yellow cylinder. | `Builds/Device/autoplay_prev_1314/auto_d2_02_lever.png`. | Placeholder shape. |
| F10 | Cars drive through the two pit cones, brush the inspection sign post and the exit barrier rest post. | Path replay against 469 measured prop bounds (audit VEH-02, VEH-03). Simulated, not filmed. | Nose swing on the pit S-bend and the pit-exit merge; `drive_sim.py`'s obstacle list is stale. |
| F11 | Cars look stiff: the body barely moves when braking or turning, and the whole car (wheels included) tilts as one block. | `VehiclePathMover.cs:31-36`: pitch and roll are limited to 0.7 degrees and applied to the root. | Set that way on 18 Dec in answer to the owner's "cars slide when turning". |
| F12 | After Approve the car stops just past the exit barrier, then pulls away again. | From code: every `FollowPath` ends at speed 0. Not filmed. | No speed carried between paths. |
| F13 | A car does not wait for the officer standing in its lane. | From code: nothing in `Scripts/Vehicle` refers to the officer. | Cars follow paths only. |
| F14 | Driver's legs hang through the floor in the pit view. | `Builds/Device/autoplay_low_nightrain/auto_d3_28_pit_under.png` (Riverside 88). | Not confirmed. |
| F15 | Search views show flat coloured boxes; the back seat is hard to read. | `Builds/Device/autoplay_prev_1314/auto_d2_10_hood_open.png`, `auto_d2_33_bay_riverside88_cabin.png`. | `SearchCovers` builds matte boxes. |
| F16 | Pit standing spot is 0.33 m from a van's side; the screen fills with paint. | `auto_d2_26_pit_side.png`; `BorderPostSceneBuilder.cs:2310`. | Spot at pit x + 1.5. |
| F17 | Rain is thin vertical lines; the wet road is one even gloss with no puddles; rain beads look like blisters up close. | `Builds/Shots/mood_04_night_storm_rain_lane.png`, `auto_d2_26_pit_side.png`. | The wet twin uses a constant smoothness (`BorderPostSceneBuilder.cs:656`), which drops the road texture's puddle pattern. |

## 3. Numbered decisions

**D1. Scope.** In: lighting and sky, weather, environment finish, vehicle motion and paths, search-view props, the officer's pit spot. Not in: see section 6.

**D2. Weather drives the light.** `WeatherController` gains an overcast amount: Dry 0, Drizzle 0.6, Rain 1. The mood stays the owner of the base values; the overcast amount scales them:
- sun intensity × (1 − 0.9 × overcast);
- sun shadow strength × (1 − 0.85 × overcast);
- sun colour blended toward the mood's fog colour by the overcast amount;
- sky exposure × (1 − 0.2 × overcast) and sky tint blended toward grey;
- ambient intensity × (1 + 0.15 × overcast) so the scene does not go dark.

These are starting values; tune on the Pixel.

**The coupling applies to the two day moods only (Morning, GoldenHour).** Dusk and NightStorm were tuned and approved with their own drizzle and rain, and NightStorm's moon fill was lifted on purpose so the queue stays readable. Their values must not change: with their own weather they render exactly as today.

Pass lines: in Morning rain and GoldenHour rain no cast sun shadow is visible on the road or walls; median luma of each wet day view stays within 10 of its dry twin; the Dusk drizzle and NightStorm rain fixed views match `visual_before` (within 3 luma, 0.03 saturation, 0.04 red/blue).

Also in this decision: find the source of the warm close-up glare (torch off against torch on, GoldenHour rain against Morning rain) and check whether the searchlight beam or headlight cones show by day. If the glare is the torch on wet paint, lower the wet paint's gloss response to the torch rather than the sun.

**D3. GoldenHour is dry on day 1 (owner, 2026-12-19, superseded by D3a).** First it was "GoldenHour always dry"; now every mood is dry four days in five and day 1 (GoldenHour) is always dry. `-weather` still overrides, and D2 applies to every wet day mood.

**D3a. Most of the time there is no rain, and rain is random (owner, 2026-12-19).** Weather is rolled per shift, one wet day in five (day 1 dry); the mood is the time of day only. Dry views are the first measure of every look change; wet-weather work must never cost the dry look. Wet GoldenHour is back in play, so the GoldenHour rain views count again. Low NightStorm budget runs pass `-weather rain`.

**D4. Far road.** First prove the cause: with the probe box widened to cover the whole road in a test build, the slab should go. Then fix it the cheaper way: far tiles get a lower wet smoothness (start at 0.45) or the probe box covers them. Pass line: `farroad_goldenhour_rain` shows no straight tonal edge across the road.

**D5. A cloud layer.** One generated tileable cloud texture (1024, ASTC 6×6) on a dome above the tree line, two scrolling layers, unlit, one draw call, tinted and thickened per mood and by the overcast amount. The HDRI stays for ambient light. Lightning brightens it. All tiers get it (it replaces a blank sky, and one unlit dome is cheap); Low uses one layer.

**D6. Ambient occlusion on High only.** URP's built-in SSAO (no new package): depth source, downsampled, after opaque. `DeviceQuality` switches it off on Medium and Low and under thermal level 1 or more. Pass line: fixed-view frame rate on a cool Pixel, dry, uncapped, stays at 55 or more (today 59.5-59.9). If it does not, drop it and say so.

**D7. Daytime windows.** Lower the lit-window glow for Morning and GoldenHour so windows read as dim interiors, not night lamps.

**D8. GoldenHour sun is the owner's call, shown not shipped.** Build a variant with a lower, warmer sun and longer shadows, capture it from the standard views beside today's look, and stop. It ships only on the owner's yes. **Owner's yes, 2026-12-19:** the warm sun ships for GoldenHour; the grey look stays behind `-goldengrey` for comparison (batch 3, `docs/briefs/BATCH3_HANDOFF.md`).

**D9. Environment finish.**
- Spruce: break the cone silhouette (irregular tier radii and droop, a top leader, two more shapes, small lean). Triangle count per tree may rise by at most 20%.
- Ground beyond the apron: grass tufts, stones and shallow puddle decals (Medium tier and up, `TierOptional`).
- Mud band down the lane: cut its opacity by about 40% and break its edges.
- Stop line and lane paint: worn, chipped, slightly grey.
- Booth desk: lamp, stamp pad, ledger, phone or radio; shift the desk view so the bare wall takes less than a quarter of the frame; calendar printed for March 1993.
- Entry lever: a lever box with a handle in weathered paint.
- Review-shot fault (bright patch under the red saloon in `mood_*_queue.png`): find out whether it is real or only the posed shot.

**D10. Vehicle motion stays kinematic.** No rigidbodies. Within the current model:
- Body pitch and roll move the body only; the wheels stay on the road. Today the whole root tilts.
- Limits rise from 0.7 to at most 1.5 degrees, with a visible nose dip and one settle when stopping. This reverses part of an earlier choice, so it is filmed before and after and listed for the owner in section 7.
- Speed carries from one path into the next, so an approved car rolls through the exit instead of stopping twice.
- Brake lights brighten while slowing.
- A light idle shake at standstill and a stronger exhaust puff on pulling away.
- A car waits while the officer stands in its next 3 m.

**D11. Paths and props.** Add a permanent dev menu that exports prop bounds to `Builds/prop_bounds.csv`, and make `drive_sim.py` read it instead of the hand-kept list. Then move the two pit cones and the inspection sign outward, and reshape the pit-exit merge, until every car clears every compact prop by 0.15 m or more with steering at 52 degrees or less.

**D12. Pit spot.** Move `Hotspot_PitSide` to about pit x + 2.4 and let the walk planner stop at the nearest free point when its target is inside a car. Pass line: the autoplay no longer logs "blocked after 14s", and the pit-side shot shows the whole side of the car.

**D13. Driver in the pit view.** Find out why legs show under the Riverside; fix for every model. Pass line: a pit-under shot of each of the seven vehicles with no body parts below the floor.

**D14. Rain quality.**
- The wet twin keeps the road's puddle pattern: puddles become mirrors, the rest satin. Use a remapped copy of each road layout's smoothness (three textures at most).
- Near streaks slant with a gusting wind (5 to 12 degrees), vary in length and density.
- A low mist of splash near the ground under lamps at night (Medium and up).
- Bead size on paint reduced so beads do not read as blisters at 30 cm.

**D15. Search props are in.** Bonnet, boot and back-seat covers become real shapes built from CC0 props already in the project (rag, toolbox, jerrycan, crate, spare wheel, tarp, coat, blanket, bag). The handoff's "contraband props: not now" note stays for the contraband itself. The back-seat close-up gets a soft fill light and no rain-bead layer on the glass in front of the camera.

**D16. Budgets, checked at the end of every batch.**
- Normal tier, cool phone, dry, fixed views, uncapped: 55 fps or more.
- Low tier, NightStorm rain autoplay: median 29 or more (today 29.9); total memory not above 625 MB (today 600-613). This pass must not make Low memory worse; cutting it is a separate job (section 6).
- Normal tier memory not above 770 MB (today 730-749).
- APK not above 120 MB (today 113.8 MB).
- Autoplay ends with `[AutoPlay] done` and no exception lines.
- Every new decorative object or particle system carries `TierOptional`. Every new texture is ASTC 6×6 on Android, 1024 or smaller.

**D17. What enforces the old look, and must be updated with each lighting change:**
- the mood table in `ShiftAtmosphereController.cs` (lines 70-160);
- the `lum.py` baselines recorded in `AGENT_HANDOFF.md` (GoldenHour lane: luma 82, saturation 0.17-0.18, red/blue 1.05-1.06);
- the Low tier, which has no post-processing: check the `*_nopost` shots as well;
- the approved reference `docs/scene/scene_pass_2.jpg` and the `docs/scene/2026-12-19_*.jpg` set. Dry Morning, Dusk and NightStorm must still match them. GoldenHour dry no longer has to match: the owner approved D8 (warm sun). The clouds (D5) change every sky; the owner accepted that (2026-12-19), so the skies are judged on the batch 3 pictures and the ground and buildings against these references.

## 4. Batches, in order

One worker, one batch at a time. Each batch ends with its checks and a short entry in `AGENT_HANDOFF.md`. Nearly every batch edits `BorderPostSceneBuilder.cs`, so batches are not run in parallel.

| Batch | Contents | Decisions | Size |
|---|---|---|---|
| 0 | Before pictures and tools: fixed-view set per mood and weather on the Pixel; prop-bounds export; the path table checked against the builder; one filmed pit entry and pit exit; cold-start heat baseline. No visual change. | D11 (tool part), D16 | Small |
| 1 | Weather and light: overcast coupling for the day moods, glare source, far road, daytime windows. GoldenHour dry only if the owner says so. | D2, D3, D4, D7 | Small |
| 2 | Vehicle paths and motion: prop moves, pit-exit merge, body-only tilt, speed carry, brake lights, idle shake, wait for the officer, pit spot, driver's legs. | D10, D11, D12, D13 | Medium |
| 3 | Sky and depth: cloud layer, ambient occlusion on High, the GoldenHour sun variant pictures. | D5, D6, D8 | Medium |
| 4 | Rain quality: puddled wet road, slanted streaks, ground mist, bead size. | D14 | Medium |
| 5 | Environment finish: spruce, ground cover, mud band, paint wear, booth desk, lever. | D9 | Large |
| 6 | Search props and the back-seat view. | D15 | Medium |

Batch 1 goes first because it fixes the fault the owner named. Batch 2 goes before the art batches because it moves props that later batches dress around.

## 5. Fixed views for before and after

Launch with `-view x,y,z,tx,ty,tz` plus `-mood` and `-weather`, wait 22 s, then `adb shell screencap`. Save to `Builds/Device/visual_before/` and `visual_after_batchN/` with the same names.

| Name | View | Used for |
|---|---|---|
| farroad | `0,1.7,-4,0,1.2,-60` | F1, F2, sky, spruce |
| stop (the lane) | `4.5,1.7,5,1.5,0,-1` | grounding, windows, paint wear |
| desk | `-3.55,1.65,-0.15,2.3,1.2,1.4` (the `PostOverview` anchor) | F8 |
| yard | `12,1.7,6,20,0.8,-8` | ground cover, hangar, impound |
| pit | `10.6,1.7,11.8,6.8,0.4,6.5` | F16, cones, sign |

`Tools/Dev/fixed_views.ps1 -Out <folder> -Serial <serial>` captures the whole set (it keeps pictures already in the folder). The lane view is named `stop` to match the first pictures taken by the planning session. `-view` runs the showcase loop, so cars pass through the views; a picture is taken 22 s after launch, so the same car is at the same place in every set.

Moods and weather for the full set: Morning dry, Morning rain, GoldenHour dry, GoldenHour rain, Dusk drizzle, NightStorm rain (Morning rain added so each wet day view has a dry twin). Five views × six = 30 pictures per set.

## 6. Not now (by name)

- Sound of any kind (audit AUD-01): next milestone.
- Day curve, a fail state, money and upgrades (GP-01, GP-02, Milestone C): next milestone.
- Rules fixes: replaying a day for pay, the fairness check reading real prefabs, pit stashes (GP-03, GP-04, GP-05).
- UI: briefing overflow, pen-row size, UV seal position, back button, small print, naming (UI-01 to UI-08).
- Cutting Low-tier memory toward 450 MB (PERF-01), per-frame garbage (PERF-03), tier thresholds (PERF-04), atomic save (SAVE-01).
- Rigidbody or wheel-collider physics.
- Contraband models themselves, snow, weather profiles, the APK size pass, new vehicles, new drivers.
- Deleting the unused razor-wire meshes (needs the owner's yes).

## 7. Decided for you, not yet shown

Raise these when the owner reviews.

1. **"Sun rays in rain" is read as F1**: the sun and its cast shadows staying on while it rains (pictures: `Builds/Device/visual_before/stop_goldenhour_rain.png`, `stop_morning_rain.png`). If the owner meant something else (for example the searchlight beam, or glare in the close-ups), say so and it changes D2.
2. **Rain dims the sun only in the day moods (D2).** Dusk and NightStorm keep today's approved numbers.
3. **Body tilt goes up a little (D10)**, from 0.7 to at most 1.5 degrees, on the body only. On 18 Dec it was lowered in answer to "cars slide when turning". The slide itself was fixed separately by putting the rear axle on the path, so this should not bring it back. Before and after films will be ready.
4. **Search-view props are in this pass (D15)** although the handoff parked contraband props. Only the covers and the back-seat view are touched.
5. **Ambient occlusion is High tier only (D6)** and is dropped if it costs more than 5 fps on the Pixel.
6. **Heat.** On the normal tier the Pixel reached the 30 fps thermal cap about 25 s into a session that followed straight after a six-minute Low-tier run (headroom 0.66, thermal status still 0). How long a cold phone lasts was not measured. This pass must not make it worse: at the end of batches 3 and 5, a cold-start normal-tier autoplay must reach thermal level 1 no sooner than the same run on the batch 0 build (measure that baseline in batch 0).

## 8. Waiting on the owner

| Question | Recommendation |
|---|---|
| Torch beam in close-ups: narrow from 62 to about 35 degrees so aiming matters? | Yes, tried on the phone first. Not in this pass unless approved. |
