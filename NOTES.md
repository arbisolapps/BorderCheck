# BorderCheck working notes — D:\ArbiSol Work\BorderCheck\NOTES.md

## Now
Realism pass, overnight. Done in code: brighter blue-hour lighting (sky 0.55, ambient 1.05, moon 0.95, fog #465264), light cones removed, thinner and fainter rain, street lamps at 70 (distance-squared falloff), darker foliage and bark. Vehicle prefabs come from `Editor/VehiclePrefabs.cs` (BuildAll) and are wired into the queue; two vehicles are parked as dressing.
Pushed through d99f05e. The compound is placed: customs office (MidCity_Commercial_4), detention block (Rural_StoreSmall_3), search hangar (Quonset), staff trailer.
Device check, Pixel 7 at 02:43: High 60 FPS with luma 70, Low 30 FPS with luma 93. Both full screen on a cold launch (crop not seen). Ground flicker with the camera still: 1 pixel (blink fixed). Device test script: scratchpad `devtest.ps1 -Tier high|low` plus `flicker.py`.
Next realism targets: birch crowns are still blobby cards; the wide flat mud field; editor shots show white cars (paint is applied at runtime, fine on device).
Earlier: pushed as 5414cff. Shot brightness went from 8-41 to 29-85 (mean luma of 0-255); the vehicles read as real.
Next: `Editor/BuildingKit.cs` (uncommitted until it compiles) has menu `BorderCheck/Render Building Catalog`, which writes `Builds/Shots/catalog_buildings.png` and logs `Catalog i: name size`. Pick pieces (customs office, detention hut, site trailer), place them with `BuildingKit.Place(piece, parent, pos, yaw)` from the scene builder, and call `BuildingKit.Prepare()` next to `PostDressing.Prepare()`. Then build to the Pixel (`BorderCheck/Build and Run on Android Device`), record 15 s at High and Low, and check blinking, crop and brightness on the device.
Cycle script: scratchpad `cycle.ps1` (focus Unity, wait for compile, build scene, shots, print luma). `-NoShots -Extra "<menu path>"` runs an extra menu item.
Known weak spots: blobby birch crowns (PostDressing.Birch); the wide flat mud field in the middle distance; editor shots show cars white because paint is applied in Awake.

## Queue
- Place buildings: Midcity block as customs office, Rural arched hut as detention, trailer as site office.
- Waiting queue of cars behind the active one needs a moving queue (Milestone 2), not static dressing, because arriving cars drive down the same lane.
- Zil 130: convert the .glb (Unity has no glTF importer installed) and place it as a parked show piece by the impound.
- Rebuild scene, build to Pixel, confirm the ground no longer blinks and the High-tier crop is gone.
- Commit locally (check `.mat` diffs restore `_EMISSION` first).
- Realism pass, optimised for low-end devices.
- Credits screen in game, listing every entry in `CREDITS.md`.
- Later: sniffer dog (Milestone 3+). Hints that a car hides drugs or explosives, with limited uses per shift. Needs a free rigged and animated dog in the semi-realistic style.
- Later: Milestone 2 tap-to-walk, DOTween, contraband list.

## Overnight restart steps (unattended run, 2026-12-17)
- The user approved pushing to GitHub after each finished item ("keep pushing code so nothing is lost").
- An hourly heartbeat at :17 resumes work in this chat session. A background `sleep` task keeps the PC awake.
- On restart: read this file, check `git status` and the latest `Builds/Shots`, then carry on with the Queue.
- Drive Unity through `Temp/BorderCheckCommand.txt`. Focus Unity first (Alt key tap, then SetForegroundWindow) so it compiles and imports.
- The Pixel is on wireless adb; reconnect with `adb connect` via mdns if it is missing.
- Morning summary for the user: what is live, pushed, built, not started, and what is parked.

## Waiting on the user
- Push the local commits to GitHub.
- Rotation test on the Pixel (changes a phone setting).
- Delete unused assets: dam_road HDRI, rollershutter_door model.

## Decisions
- Cars come from one artist (Daniel Zhabotinsky) so their quality matches: Ukrainer '79, Shvan '92, Fairheaven LT '80, Fairheaven SW '84, Riverside '88, Lightbody '90 flatbed.
- The cargo truck is the GAZ-53 (lelkinbrain); the artist has no period lorry. LCT 3000 rejected as too modern.
- Zil 130 is a static show piece only (single mesh, no interior).
- Rural set (arched hut, site trailer) for detention and storage; Midcity set for the customs office. Downtown and Brownstone sets skipped (American city style).
- Car side doors do not open (fused to the body); bonnet and boot do. Papers go through the driver's window.

## Gotchas
- Sketchfab downloads only start from a real click, not a script click; wait for each to finish before navigating away.
- URP render scale must stay below 1 at runtime or the Pixel draws into a strip (workaround; cause not identified).
- Coplanar ground layers need at least 1 cm separation; large ground meshes must be tiled (four extra lights per object on mobile).

## Where things are
- Scene builder: `Assets/_Project/Editor/BorderPostSceneBuilder.cs`. Drive Unity menus by writing paths to `Temp/BorderCheckCommand.txt`.
- Device tiers: `Assets/_Project/Scripts/Core/DeviceQuality.cs`.
- Credits: `CREDITS.md`.
