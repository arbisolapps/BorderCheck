# BorderCheck working notes — D:\ArbiSol Work\BorderCheck\NOTES.md

## Now
Overnight realism pass done and pushed (latest f3163b1). Pixel 7 at 02:50: High 60 FPS (luma 76), Low 30 FPS (luma 99), full screen on cold launch at both, no ground flicker with the camera still.
Next safe item: the in-game credits screen listing `CREDITS.md`. Everything else waits on the user (see below).
Cycle script: scratchpad `cycle.ps1` (bounces focus to Explorer and back so Unity refreshes; waits for a fresh DLL; builds the scene; captures shots; prints luma). `-NoShots -Extra "<menu>" -ExtraDone "<log regex>"`. Device: `devtest.ps1 -Tier high|low`, then `flicker.py <mp4>` (frames downscaled; the devtest's own video step hits OOM, which is harmless).

## Done (overnight 2026-12-17)
- Vehicles: 7 real prefabs (`Editor/VehiclePrefabs.cs`) in the queue; impounded estate and pulled-over flatbed parked.
- Lighting: blue-hour brightness in the light setup (works on Low without post); lamps at 70 so pools show; fake light cones removed; thinner, fainter rain.
- Compound: customs office, detention block, search hangar, staff trailer (`Editor/BuildingKit.cs`, catalog menu).
- Birches: sparse autumn crowns; field grass on open ground; orphaned old birch meshes removed.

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
