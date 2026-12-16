# BorderCheck working notes — D:\ArbiSol Work\BorderCheck\NOTES.md

## Now
Vehicle and building assets are downloaded into `Assets/_Project/Art/Models/{Cars,Buildings}`, not yet imported or placed.
Next: focus Unity so it imports them and runs the queued scene rebuild, then build to the Pixel and re-record the ground.

## Queue
- Import cars, GAZ-53 and building sets: texture caps (1024 on Low), strip brand badges, LODs, colliders, swap the queue car prefabs.
- Zil 130: convert the .glb (Unity has no glTF importer installed) and place it as a parked show piece by the impound.
- Rebuild scene, build to Pixel, confirm the ground no longer blinks and the High-tier crop is gone.
- Commit locally (check `.mat` diffs restore `_EMISSION` first).
- Realism pass, optimised for low-end devices.
- Credits screen in game, listing every entry in `CREDITS.md`.
- Later: sniffer dog (Milestone 3+). Hints that a car hides drugs or explosives, with limited uses per shift. Needs a free rigged and animated dog in the semi-realistic style.
- Later: Milestone 2 tap-to-walk, DOTween, contraband list.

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
