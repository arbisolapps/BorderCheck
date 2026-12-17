# Realism pass (overnight 2026-12-18) - plan

User's words: "the inspection area is too congested ... make it better so I can play comfortably"; "when I arrest, the car turns and suddenly disappears into a building"; "I want realism ... best physics"; "a lot of work needed on colour grading and lighting". Scene, graphics and game loop first; gamification and game UI come after.

## Lanes
- texture-pass session (local_c3426f7d...): textures, colour grading, lighting for the 4 moods (ShiftAtmosphereController, Volume, env materials, lights). Owns the Unity editor until it reports idle.
- this session: vehicle motion (Scripts/Vehicle), vehicle paths + inspection-area spacing in BorderPostSceneBuilder (only after texture-pass is idle), build, Pixel run.

## Decisions
1. Vehicle motion: replace the straight-line-plus-slerp mover (cars crab sideways and pivot on the spot at full speed) with arc-length following of a centripetal Catmull-Rom spline through the waypoints, starting along the car's current heading; heading = path tangent; speed capped by curvature (lateral accel ~2.5 m/s2) and by braking distance to the end. Same public API (FollowPath, CurrentSpeed, IsMoving).
2. Paths: every path checked by script for minimum turn radius (target >= 4.5 m cars) and clearance from canopy columns, booth, pit, buildings, fences. No path ends past FenceZ.
3. Arrest: the car must not vanish in view. Arrested cars drive into the impound lot (gate gap in its west fence) and stay parked; cap the parked count (2 GB rule), remove the oldest only when off-screen. OnVehicleDeparted still fires (only VehicleQueueController raises it; no external subscribers found).
4. Congestion: keep the approved layout choices; use 1.5-2 m clear round a stopped car and no column within 2.5 m of the driver-window line as the acceptance test; move props/columns only where the test fails. Do not adopt the research table's 56 m layout wholesale (estimates).

## Status
- DONE (compiled outside Unity, not run): VehiclePathMover rewritten per decision 1, plus body pitch/roll spring (nose dips braking, leans out of bends, settles after stop).
- Facts from the scene: SearchHangar bounds x 10.54..23.06, z -7.19..2.19; HangarShutter at x 10.49, z -2.5; arrest apron = (8.09, -2.5) so a car nose ends at the shutter and is destroyed there. CustomsOffice x 11.9..20.4, z 0.8..18.2; Kiosk x 8..11.6, z -22.5..-17.5; StaffTrailer x 10.2..13, z 10.6..18.4. Impound fence x 12..20, z -17..-8, west gate gap z -13.5..-10.5; its props (covered_car 15.2,-10.5; hand_truck 13,-9; crates ~14,-16; barrels ~19,-9.5) must move to make 2-3 parking bays. Drums at (11.3..12.2, -5.8..-6.6) by the hangar corner sit on the obvious impound route.
- NEXT: when texture-pass is idle, (a) top-down editor shot of the compound, (b) arrest + pit-arrest paths into impound bays with parked cars kept (cap 3), (c) check ToPit/PitExit/TurnBack radii with the new mover, (d) clearance fixes, (e) build + autoplay.
- 191e458 (local) also swept in texture-pass's in-progress ShiftAtmosphereController.cs; not rewritten (history is ask-first). Do not push until the combined tree is built.
- Pending checks: fairness re-run (lead fault), Unity Editor.log compile verdict, APK build, Pixel autoplay (Pixel locked at night; dismiss-keyguard or park).
