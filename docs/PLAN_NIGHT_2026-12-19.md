# Night plan — 2026-12-19 (laptop, unattended)

User's words (2026-12-19, before sleep): "ok finalze the full work list for night as i am going to sleep after putting you to thiss". Scope answer: **all** (the scene batch, then the search gameplay, planned and then built). CC0 downloads from Poly Haven / ambientCG are allowed. Editor checks only; no Pixel. The guard hut uses the existing rural kit.

The full user feedback list is in `AGENT_HANDOFF.md` §0 "Queue — user requests 2026-12-19".

## Rules for the run
- Follow the project CLAUDE.md: the scene is changed only through `BorderPostSceneBuilder.cs`; ASTC 6x6; decorative items behind `TierOptional` Medium; CC0 assets credited in `CREDITS.md` / `CreditsList.cs`.
- Commit and push after each finished item. Revert the rebuild noise listed in the handoff ("Rebuild noise not committed"). Never commit `Assets/_Recovery*` or `ProjectSettings/UnityConnectSettings.asset`.
- Delete `Assets/_Project/Editor/TempYardProbe.cs` before the first commit. Reuse its probe code for later measurements, then delete it again.
- Every path change is checked with `Tools/Dev/drive_sim.py`, using the car sizes measured from the prefabs. Target: at least 0.25 m clearance for every car on every path, steer at most 52.
- Check each batch with `Tools/Dev/cycle.ps1` shots plus a top-down yard shot, looked at.
- Two failed tries at the same thing: park it in the handoff with the reason, and move on.

## Decisions (these win over older notes)
1. **The east yard is fixed before the U-turn props.** The layout, measured from the top-down probe and the building catalog:
   - DetentionBlock moves south of the impound (yaw 90, about x 12.5-26, z -24 to -18), next to the impound and in view from the booth.
   - StaffTrailer moves to the west verge beside the new guard hut, as the staff rest area.
   - SearchHangar is scaled to about 0.8 so it sits between the impound fence (z -6.86) and the office (z >= 1.2). The office moves about 0.4 m north (fence line at z 18.8).
   - The hangar-door drums move out of the hangar's footprint.
   Building catalog sizes are in the editor log ("Catalog N:"). The probe shows StaffTrailer (x 16.2-19.0, z 10.6-18.4) and DetentionBlock (x 16.7-30.3, z 12.6-18.6) both overlapping CustomsOffice (x 18.0-26.4, z 0.8-18.2). Each building gets its own footprint. Then the U-turn props are re-solved in the simulator against the new layout.
2. **U-turn props (found in the simulator against the current layout; recheck after decision 1).**
   - PowerPole_1: z 16 to 16.8.
   - SafetyCone_4: to (5.0, 8.2).
   - SafetyCone_1 and NewStateFlag: x +0.8.
   - shrub_02_13: out from under the trailer, to a visible spot.
   - PitTurnBack swingZ: 1.8 to 0 (radius 4 stays).
3. **Impound bays get a run-in so cars park square, nose to the east fence.** Bays are spaced for the GAZ (2.22 m wide). As built, two parked cars overlap by up to 0.91 m, and no single-point bay clears.
   - `VehicleQueueController` drives the path [Bay_N_RunIn, Bay_N].
   - The builder creates the run-in point as a child of, or next to, each bay.
4. **Name boards** on CustomsOffice, DetentionBlock, StaffTrailer, the hangar and the guard hut. They use the invented language with English below, made with the existing sign generators.
5. **West side.**
   - A guard hut from the rural kit on the west verge, with a bench, a lit window and chimney smoke (Medium tier).
   - The shift-end walk goes there; the day summary shows after the walk. If the walk is more than a small change, park it and only build the hut.
   - Barriers on the outbound lane too.
6. **Far road.** Find the cause first: a different material or tile past some distance, mipmap, or fog. Then fix it by matching material and colour, adding a distance detail blend, and starting the fog where the change happens.
7. **Rain.** Near drops spawn in a 16 x 14 m box and the distant sheet is a fixed cylinder, which leaves a sparse ring. Fill the gap: widen the near volume or add a mid layer, fade the sheet's near edge, and thin the sheet in daylight moods. The Low-tier particle cut stays.
8. **Window close-up exit.** On any verdict, the view leaves the close-up first; the car moves after the exit has finished (~0.4 s).
9. **Pit spot.** Steps into the pit and a standing point under the car's middle. The Pit close-up snaps to it.
10. **Look extras.**
    - Ground wear: oil, ruts, cracks, faded stop line, patches that break the 20 m tile.
    - Era clutter: sandbags, concrete blocks, pallets, tarp, posters, a fire drum at night.
    - Night lighting: sodium road lamps, lit windows, one flickering lamp.
11. **Search gameplay.** Write `docs/PLAN_SEARCH_GAMEPLAY.md` first, then build it.
    - Hiding spots per car: door panels, under the seats, behind the air filter, the spare wheel, the battery tray, inside cargo.
    - Free-aim torch and UV (drag to aim). UV shows tool marks and seals on hiding spots.
    - An Interior close-up through the driver's door.
    - Varied cargo for each car, some of it hiding goods.
    - Contraband never sits in plain view.

## Not now
- The body-search booth (recommended later, as a pat-down screen).
- Better spruce, unless a CC0 model is a drop-in.
- Baked AO.
- Milestone C.
- Gamification and UI.

## Order
Each batch is checked with shots and committed before the next starts.
1. Batch 1: decisions 1, 2, 3.
2. Batch 2: decisions 4, 5, 6, 7.
3. Batch 3: decisions 8, 9, 10.
4. Batch 4: decision 11.
5. Morning summary at the top of `AGENT_HANDOFF.md` §0.

## Decided for you, not yet shown
- Back seat: searched from the rear door, not the driver's window, because the driver's head is in the way there. A coat, a blanket and a string bag lie on the seat; there are no door cards or floor mats. Built on four of the seven cars; vans and trucks have no back seat.
- Back-seat smuggling starts on day 4, and from then the decree says "bonnets, boots and back seats".
- The interiors of the four searched cars now show on the Low tier too, so the seat can be searched there.
- Window close-up exit: the view leaves the moment the car is released, with no delay added to the car (its pull-away covers about 0.2 m in the 0.38 s glide).
- Far road: read as the bare horizon at both road ends and closed with spruce. The cause is not confirmed with you.
- Pit view: you now stand under the car's rear third instead of at the end wall (`docs/scene/2026-12-19_pit_view.jpg`).
- Board words: ZAVORNIK (detention), ODVAREN (impound), SLUVNIK (staff), STRAVIL (guard post), PREZVOD AUTO (inspection hangar).
- The shrub's new spot and the new building footprints. Pictures will be in `docs/scene/`.
- The guard-hut model and where it stands.
- The order in which contraband hides: easy spots in early days, door panels and UV-only spots from about day 4.
