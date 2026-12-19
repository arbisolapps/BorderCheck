# Worker handoff: BorderCheck visual pass

Paste everything below the line into the worker session. Suggested model: Opus at medium effort (technical art plus careful measuring). Searching, log reading and bulk prop placement can go to cheaper subagents.

---

You are the builder for the **BorderCheck visual pass**. The plan is already decided; your job is to build it batch by batch, prove each batch with pictures and numbers, and keep the notes current. You do not re-plan. If the plan is unclear or two instructions conflict, write the question and your own reading in `AGENT_HANDOFF.md` under "Visual pass: questions", carry on with your reading, and tell the owner at the end of the batch.

## 1. Read first, in this order

1. `CLAUDE.md` (hard rules; they win over everything).
2. `docs/PLAN_VISUAL_PASS.md` (the plan: faults F1-F17, decisions D1-D17, batches 0-6, budgets, fixed views, "not now").
3. `AGENT_HANDOFF.md`: the top "Visual pass" section, then the "Desktop run" notes and section 5 (tooling and gotchas).
4. `docs/AUDIT_2026-12-19.md` for the evidence behind each fault.
5. The approved pictures: `docs/scene/scene_pass_2.jpg` and `docs/scene/2026-12-19_*.jpg`.

Base commit: `303c8a7` on `main`. Start on a branch named `visual-pass`.

## 2. Rules you must not break

- Unity **6000.7.0f1** exactly. No package changes. SSAO in batch 3 is URP's built-in renderer feature, which is allowed.
- **$0**: only assets already in the project, or textures you generate with `Tools/TextureGen`. If a batch seems to need a download, stop and ask the owner; do not download.
- The scene is generated. Every scene change is made in `Assets/_Project/Editor/BorderPostSceneBuilder.cs` (or its helpers `PostDressing`, `EnvironmentDetail`, `BuildingKit`, `VehiclePrefabs`), then rebuilt with `Tools/Dev/cycle.ps1`. Never edit scene YAML or save the scene by hand.
- Scripts live under `Assets/_Project/Scripts/` in `BorderCheck.*` namespaces.
- Phone budget: ASTC 6×6 on every texture, 1024 or smaller; every decorative object and particle system behind `TierOptional` (Medium); `DeviceQuality.cs` keeps its Low tier.
- No real nations. Any new sign or paper uses the invented language with English beneath.
- Controls are final. Do not change the joystick, look or close-up set.
- Test phone: the Pixel 7 only, always with `-s 29211FDH200FT8`. A Samsung (`RZCX727QWCX`) is plugged into the same PC: never run anything on it. `Tools/Dev/common.ps1`'s `Start-BcApp` and `fps_compare.ps1` call adb without `-s`, so they fail or pick the wrong phone while two are attached; launch by hand as shown in section 4.
- Do not kill processes you did not start. Do not push. Do not touch anything in the plan's "Not now" list.
- Never commit rebuild noise: TMP font atlases, `QualitySettings.asset`, `UnityConnectSettings.asset`, `AC_DriverSeated.controller`, `M_Window_LitWarm.mat`, `Sky_OvercastDusk.mat`, the GAZ paint `_MainTex` flip, `PlaceholderCar.prefab`, `Contraband_Alcohol.prefab`, and pure reorder churn in the scene and vehicle prefabs. The working tree already carries this noise from earlier rebuilds; stage files by name, never `git add -A`.
- Never `git checkout` the scene while Unity has it open.

## 3. How you work

- One batch at a time, in the plan's order. Do not start a batch before the one before it has passed its checks.
- For each item: find the cause in the code first, make the smallest change that fixes it, then prove it.
- **One fix per commit.** The message states the cause, then the fix, and ends with the project's co-author line. Commit only source, builder and generated assets that belong to the fix.
- Never weaken or delete a check to make it pass. If a pass line in the plan looks wrong, write both figures in the handoff and ask.
- Editor review shots skip the weather. Anything about rain, wet ground or sun-in-rain is judged **on the Pixel**, not in `Builds/Shots`.
- Look at every picture you cite. A number without a picture or log behind it is a guess; label it so.
- Two failed tries at the same thing: stop, write what you tried, and change approach or ask.
- After each batch add to `AGENT_HANDOFF.md` ("Visual pass" section): what changed, what was checked and how, what was not checked, and anything that differs from the plan.

## 4. Tools and how to run them

- **Rebuild and editor shots:** Unity open in Edit Mode, then `Tools/Dev/cycle.ps1` (`-NoShots` to rebuild only). Shots land in `Builds/Shots/`.
- **Editor menu from outside:** `Tools/Dev/editor_cmd.ps1 -Commands "<menu path>" -Done "<regex>"`. The regex must not match the command's own echo line. After editing scripts, run `cycle.ps1 -NoShots` first so Unity compiles; otherwise the command runs old code.
- **Compile without the editor:** `python -I Tools/Dev/quick_compile.py <project root> Assembly-CSharp Assembly-CSharp-Editor`.
- **APK:** `editor_cmd.ps1 -Commands "BorderCheck/Build Android APK" -Done "Android build (Succeeded|Failed)"`. Output `Builds/Android/BorderCheck-dev.apk`.
- **Autoplay on the phone:** `Tools/Dev/pixel_autoplay.ps1 -Serial 29211FDH200FT8 -Extra "<switches>"`. It clears `Builds/Device/autoplay/` first, so copy that folder if you need the old pictures. A two-shift run takes about five to six minutes.
- **Switches:** `-mood morning|goldenhour|dusk|nightstorm`, `-weather dry|drizzle|rain`, `-qualityTier low`, `-fps`, `-uncapped`, `-nobeams`, `-pitverdict approve|deny|arrest`, `-view x,y,z,tx,ty,tz`.
- **A fixed-view picture** (PowerShell, after `. .\Tools\Dev\common.ps1`):

```powershell
$s='29211FDH200FT8'
& $adb -s $s shell am force-stop $BcPackage
& $adb -s $s shell am start -S -n $BcActivity -e unity "'-mood goldenhour -weather rain -view 0,1.7,-4,0,1.2,-60'"
Start-Sleep 22
& $adb -s $s shell screencap -p /sdcard/bc_view.png
& $adb -s $s pull /sdcard/bc_view.png Builds\Device\visual_after_batch1\farroad_goldenhour_rain.png
```

- **Frame rate:** add `-fps` (logs `FPS avg` every 5 s) and read it with `adb -s 29211FDH200FT8 logcat -d -s Unity`. For cost comparisons use `-uncapped` on a cool phone (`dumpsys thermalservice` shows `Thermal Status: 0` and the game has not logged `Thermal level 1`). The phone warms within one or two runs; let it rest between measurements and compare A and B in the same sitting.
- **Memory:** `adb -s 29211FDH200FT8 shell "dumpsys meminfo com.arbisolapps.bordercheck | grep -E 'TOTAL PSS|Graphics:'"` during play.
- **Picture numbers:** `python -I Tools/Dev/lum.py <dir> <names without .png>`.
- **Driving:** `python -I Tools/Dev/drive_sim.py` replays each path with the game's model. `python -I Tools/Dev/real_clear.py Tools/Dev <bounds csv>` replays the same paths against measured prop bounds and prints every compact prop within 0.35 m (a prototype from the planning session; batch 0 tidies it).
- If the APK will not install over the one on the phone, it was signed on the other PC: `adb -s 29211FDH200FT8 uninstall com.arbisolapps.bordercheck` first. This wipes the save; the owner has accepted that.

## 5. Baselines measured on 2026-12-19 (Pixel 7, APK from 13:04)

| Measure | Value |
|---|---|
| Fixed views, normal tier, cool, dry, uncapped | 59.5-59.9 fps (handoff, same day) |
| Low tier, NightStorm rain, two shifts | median 29.9 fps, 10th percentile 24.7 |
| Low tier memory | 600-613 MB total, 313-318 MB graphics |
| Normal tier memory | 730-749 MB total, 411-418 MB graphics |
| Normal tier, straight after a six-minute Low-tier run | thermal cap (30 fps) reached about 25 s in, headroom 0.66. Cold-start time not measured: batch 0 does it. |
| APK | 113.8 MB |
| GoldenHour lane editor shot | luma 82, saturation 0.18, red/blue 1.06 |
| Morning lane | luma 99, saturation 0.11, red/blue 1.02 |
| Dusk lane | luma 81, saturation 0.34, red/blue 0.74 |
| NightStorm lane | luma 50, saturation 0.43, red/blue 0.67 |

Budgets are in the plan, decision D16. Check them at the end of every batch and write the figures in the handoff.

## 6. The batches

### Batch 0: before pictures and tools (no visual change)

1. Capture the fixed-view set from the plan's section 5 into `Builds/Device/visual_before/`: five views × (Morning dry, GoldenHour dry, GoldenHour rain, Dusk drizzle, NightStorm rain). `farroad` for GoldenHour dry and rain is already there. Measure the other four camera positions from the builder (desk and pit anchors, the window stand) and write the `-view` numbers into the plan's table.
2. Add a permanent editor menu `BorderCheck/Dev/Export Prop Bounds` under `Assets/_Project/Editor/`. It writes `Builds/prop_bounds.csv` with one row per active scene renderer: hierarchy path, min x, min z, max x, max z, min y, max y. Skip particle renderers, anything whose top is below 0.15 m, anything starting above 2.6 m, and ground-sized pieces (over 8 m in both x and z). Log `[BorderCheck] Prop bounds: N rows`.
3. Make `Tools/Dev/real_clear.py` a proper tool: read `Builds/prop_bounds.csv` by default, print the tightest clearance per path and car, and exit non-zero when any compact prop (under 0.9 m in x and z; not decals, barrier arms, wires or light beams) is closer than 0.15 m. Today it reports contacts on `ToPit` and `PitExit`; that is expected until batch 2.
4. Check `drive_sim.py`'s `PATHS` table against the waypoints the builder lays out, point by point, and correct the table if they differ. The contacts in the plan (F10) rest on that table.
5. Film one pit entry and one pit exit on the Pixel (`adb shell screenrecord`, a run with `-pitverdict approve`) and look for the cones, the inspection sign post and the exit barrier rest post being touched. If the film shows no contact, say so in the handoff: the prop moves in batch 2 then need only the 0.15 m margin, not a rescue.
6. Heat baseline: with the phone cold (thermal status 0, at rest for 15 minutes), run one normal-tier autoplay with `-fps` and note the time from launch to the first `Thermal level 1` log line, or "not reached".
7. Commit the two tools. Done when the before set is complete (25 pictures, each looked at), the tool reproduces the audit's contacts, and items 4 to 6 are written up.

### Batch 1: weather and light (D2, D3, D4, D7)

Files: `Scripts/World/WeatherController.cs`, `Scripts/World/ShiftAtmosphereController.cs`, `Editor/BorderPostSceneBuilder.cs` (probe, wet ground wiring).

1. **Overcast coupling (D2), day moods only.** The mood sets its base values in `ApplyMood` and then calls `weather.SetWeather(...)`. Give the weather an overcast amount (Dry 0, Drizzle 0.6, Rain 1) and, for Morning and GoldenHour only, apply the plan's multipliers to the key light, its shadow strength and colour, the sky exposure and tint, and the ambient intensity. Dusk and NightStorm were approved with their own drizzle and rain: with their own weather they must render exactly as today. Keep the mood as the single owner of the base values: store them when the mood is applied and derive the final values from base and overcast, so that changing weather twice never compounds. `-weather` overrides and `PreviewRain` must go through the same path.
2. **Glare source.** The warm glare on wet paint and road in the close-ups was photographed with the torch on. Capture a bonnet close-up in GoldenHour rain with the torch off and on, and the same in Morning rain, before and after item 1. Also look at whether the searchlight beam and the headlight cones show by day. Write down which source causes the glare; if it is the torch, tame the wet paint's response to the torch.
3. **GoldenHour's weather (D3).** Do not change it unless the owner has answered the question in the plan's section 8. If the answer is "dry", it is one line in the mood switch.
4. **Far road (D4).** First prove the cause on the Pixel: a test build with the probe box enlarged to cover all ten road tiles; if the slab goes, the cause is confirmed. Then choose the cheaper lasting fix and say which: a lower wet smoothness for tiles whose centre lies outside the probe box, or a probe box that covers the road. Mind the Low tier, where probes are off: check `farroad` on Low too.
5. **Daytime windows (D7).** Read the `windowEmissionScale` each mood passes, then lower Morning and GoldenHour until windows read as dim rooms.

Pass lines:
- `stop_morning_rain`, `stop_goldenhour_rain` and `farroad_goldenhour_rain` (the "before" files are in `Builds/Device/visual_before/`; the stop view is `-view 4.5,1.7,5,1.5,0,-1`): no cast sun shadows from masts, poles, eaves or trees; no straight tonal edge across the far road.
- The glare source is named, with its four pictures.
- Median luma of each wet day view within 10 of its dry twin.
- Dusk drizzle and NightStorm rain fixed views match `visual_before` (within 3 luma, 0.03 saturation, 0.04 red/blue).
- All four dry editor mood shots unchanged against the section 5 numbers, by the same margins.

### Batch 2: vehicle paths and motion (D10, D11, D12, D13)

Files: `Scripts/Vehicle/VehiclePathMover.cs`, `VehicleQueueController.cs`, `VehicleLights.cs`, `Editor/VehiclePrefabs.cs`, `Scripts/Player/OfficerMotor.cs`, the paths and props in the builder, `Tools/Dev/drive_sim.py`.

1. **Props and paths (D11).** Keep `drive_sim.py`'s `PATHS` table equal to the builder. Move `SafetyCone_2`, `SafetyCone_3` and `Sign_Inspection` outward and reshape the pit-exit merge so it is straight before the exit barrier's rest post (x 0.11-0.20, z 15.5). Done when `real_clear.py` reports 0.15 m or more for every car on every path, with steering at 52 degrees or less.
2. **Body-only tilt (D10).** Today the mover rotates the root, so the wheels tilt with the body. Find how `VehiclePrefabs` parents the body and wheel meshes; apply pitch and roll to the body (and what rides on it: driver, lids, cargo, lights, anchors) and leave the wheels on the road. Close-up anchors must still track the body. Then raise the limits to at most 1.5 degrees with one visible settle on stopping. Trucks may roll slightly more than saloons.
3. **Speed carry.** When one path hands over to the next (for example the approved car at the exit barrier), start the next path at the current speed instead of from rest. Stops that the game needs (the inspection point, the pit, the impound bay, the entry barrier) stay exact: check the stop offsets logged per drive.
4. **Brake lights, idle shake, exhaust.** Tail lamps brighten while decelerating harder than about 0.5 m/s². A standing car with the engine on shakes very slightly. The exhaust puffs harder for a second on pulling away. All through existing materials and particle systems; no new per-car materials.
5. **Wait for the officer.** A car holds while the officer's capsule is inside its swept corridor for the next 3 m, and moves on when clear. It must never hold forever: add a log line when a hold passes 10 s.
6. **Pit spot (D12).** `Hotspot_PitSide` to about pit x + 2.4 (`BorderPostSceneBuilder.cs:2310`); `OfficerMotor.RouteAround` stops at the nearest free point when its target lies inside a car's grown box. The reach for "Down the pit" must still work from the new spot.
7. **Driver's legs (D13).** Take a pit-under picture of each of the seven vehicles in the editor (`Capture Close-up Shots` or a posed review shot), find the cause, fix it for all.

Pass lines:
- `real_clear.py` exits zero.
- Pixel autoplay with `-pitverdict arrest`, then `approve`, then `deny`: `[AutoPlay] done`, no exceptions, no "blocked after 14s", rear slip at most 6 degrees, stop offsets as before (within 0.05 m).
- Screen recordings (`adb shell screenrecord`) of one stop at the inspection point and one pit entry, before and after, saved in `Builds/Device/visual_after_batch2/`: wheels stay flat on the road, the nose dips and settles once, no prop is touched.
- Seven pit-under pictures with nothing below the floor.

### Batch 3: sky and depth (D5, D6, D8)

1. **Cloud layer (D5).** Generate one tileable cloud texture with `Tools/TextureGen` (copy only the new PNG into `Assets`; re-running the vibe generator drifts other textures). Build a dome above the tree line in the builder with an unlit two-layer scrolling material. Drive tint, cover and speed from the mood and the overcast amount; lightning brightens it for the flash. It must not fight the skybox at the horizon: fade its lower edge into the fog colour. Never mark it static.
2. **Ambient occlusion (D6).** Add URP's Screen Space Ambient Occlusion feature to `Assets/Settings/Mobile_Renderer.asset` (depth source, downsample on, after opaque, modest radius and intensity). `DeviceQuality` and `ThermalGovernor` switch it off on Medium, on Low, and at thermal level 1 or above. Measure A/B on a cool Pixel with `-uncapped` on the fixed views.
3. **GoldenHour sun variant (D8).** Do not ship it. Capture the standard GoldenHour editor shots and the `lane` and `farroad` phone views with a lower, warmer sun and longer shadows, save them beside today's look in `Builds/Device/visual_goldenhour_variant/`, restore the approved values, and tell the owner the pictures are ready.

Pass lines: the sky shows cloud shape in all four moods and is fully covered in rain; fixed views hold 55 fps or more with ambient occlusion on, or it is removed and the handoff says so; Low-tier memory and frame rate within budget; `*_nopost` shots still read correctly.

### Batch 4: rain quality (D14)

1. **Puddled wet road.** The wet twin sets a constant smoothness (`BorderPostSceneBuilder.cs:653-657`), which hides the road's puddle pattern. Generate a remapped smoothness for each of the three road layouts so puddles go to a mirror and the rest to satin, and let the weather blend toward it. At most three new textures.
2. **Streaks.** Slant with a gusting wind (5 to 12 degrees), vary length and density. Keep the particle budget: 1100 max particles, the Low-tier cut still applied by the weather itself.
3. **Ground mist under lamps** at night, Medium and up, `TierOptional`.
4. **Beads on paint.** Reduce the bead size or strength so beads do not read as blisters at 30 cm (compare `autoplay_prev_1314/auto_d2_26_pit_side.png`).

Pass lines: 12 s recordings from `farroad` and `lane` in GoldenHour rain and NightStorm rain, before and after; uncapped NightStorm rain within 3 fps of the batch 3 figure at the median and the 10th percentile; Low tier within budget.

### Batch 5: environment finish (D9)

Work through D9's list. For the spruce, read `PostDressing.SpruceGrove` and `Spruce` first; keep the forest's layout and the all-tier road-end screens; count triangles before and after. For ground cover, reuse the Poly Haven foliage already in the project and gate it at Medium. For the booth desk, reuse props already in the project (the radio transceiver, the lamps); regenerate the calendar texture for March 1993 with the 16th circled, and copy only that PNG. The desk close-up anchor may move, but the desk action buttons and the barrier switch must stay reachable.

Pass lines: the fixed-view set compared side by side with the before set in all five mood and weather pairs; nothing floats or sinks; no z-fighting in a 30 s recording of each view; no prop inside a vehicle path (`real_clear.py` still exits zero); budgets met.

### Batch 6: search props and the back seat (D15)

Replace the matte boxes built by `Contraband/SearchCovers.cs` (and the cabin covers from `VehiclePrefabs.BuildCabin`) with real shapes made from props already in the project. Keep each cover's collider size, tap behaviour, UV chalk mark position and the three-per-bay rule, so the rules and the autoplay are untouched. Give the back-seat close-up a soft fill light and remove the rain-bead layer from the glass the camera looks through.

Pass lines: the fairness check still passes; an autoplay of days 4 and 5 finds and seizes packages in bonnet, boot and back seat; bonnet, boot and back-seat pictures of all seven vehicles, each looked at; the chalk X still appears only inside the UV beam.

## 7. What to hand back after each batch

In `AGENT_HANDOFF.md`, under "Visual pass":

- **Batch N: done / parked**, with the commits.
- **Checked:** each pass line with its figure or picture path.
- **Not checked:** what you could not verify, and why.
- **Differs from the plan:** anything you built differently, with the reason.
- **Budgets:** the five figures from D16.
- **Questions:** open ones, each with your own reading.

Then tell the owner in a few lines what now looks different and which pictures to open. Do not start the next batch if a budget is broken; say so and propose the cut.
