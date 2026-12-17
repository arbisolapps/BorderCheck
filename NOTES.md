# BorderCheck working notes — D:\ArbiSol Work\BorderCheck\NOTES.md

## Now
Layout v2 (user chose 2026-12-17): two barriers, officer on foot, queue of 5, guard booth on the right verge at the entry barrier, pit side bay, office/impound/detention inside the zone, fence moved north (z 34). Pushed (9d05224). Pixel: High 60 FPS, Low 30; queue, entry barrier, stop, pit bay in and out, and exit barrier all seen working. Turn-back U-turn not yet seen running (the tour never refuses a car).
Cycle script: scratchpad `cycle.ps1` (bounces focus so Unity refreshes; waits until the runtime or editor assembly is newer than every .cs; builds the scene; captures shots; prints luma). `-NoShots -Extra "<menu>" -ExtraDone "<log regex>"`. Device: `devtest.ps1 -Tier high|low`, then `flicker_static.py <mp4>`; `deviceview.ps1 -Name x -View "px,py,pz,tx,ty,tz"` pins the camera (`-view` launch flag) and screenshots.

## Done (overnight 2026-12-17)
- Vehicles: 7 real prefabs (`Editor/VehiclePrefabs.cs`) in the queue; impounded estate and pulled-over flatbed parked.
- Lighting: blue-hour brightness in the light setup (works on Low without post); lamps at 70 so pools show; fake light cones removed; thinner, fainter rain.
- Compound: customs office, detention block, search hangar, staff trailer (`Editor/BuildingKit.cs`, catalog menu).
- Birches: sparse autumn crowns; field grass on open ground; orphaned old birch meshes removed.
- Road: three generated layout textures per 20 m tile (ruts, sealed cracks, soft repair patches, puddles, faded dashes) with Asphalt025C as a detail layer; `Tools/TextureGen/generate_road_textures.py`. Old crack decals and puddle discs removed.
- Border look: fence line with gate, red State Border board, red-green border post, CUSTOMS sign and flags on the office, inspection pit bay (no canopy: user kept the approved concept).
- Weather: dry 40%, drizzle 30%, rain 30% per shift (`WeatherController`, `-weather` launch flag); checked on the Pixel.
- Credits screen: corner button and scrollable panel generated from `CREDITS.md` (`BorderCheck/Update Credits`, run by the scene builder).

## Queue
- Next: watch a refused car U-turn round the island once a turn-back button exists (Milestone 2).
- Later (user, 2026-12-17): drivers in every car, also the person who hands papers at the window. Best free source: Mixamo (semi-realistic, has a seated driving animation; needs the user's Adobe sign-in in Chrome).
- Design question for the user: should upgrades also change how the post looks (road potholed > patched > fresh asphalt; office trailer > refurbished; booth roof)? The design doc has 4 upgrades that are numbers only: queue capacity, storage, prison slots, payout.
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
- Zil 130 show piece: needs the glTFast package to import the .glb (a new dependency). Do not install unasked.
- Rotation test on the Pixel (changes a phone setting).
- Delete unused assets: dam_road HDRI, rollershutter_door model.

## Decided for you, not yet shown
- Layout v2 positions: entry barrier z -12, inspection stop z 0.3, exit barrier z 30, fence z 34; queue slots 8 m apart from z -15.5. The kiosk moved down beside the queue (z -20) and the "Border control" sign to the left verge (z -22).
- Refused cars U-turn round the north end of the island instead of reversing, so they never back into the queue.
- The showcase tour waves every third car into the pit bay.
- Credits screen look: bottom-right "Credits" button inside the safe area; full-screen near-black panel (90%); cream body text #E8DFC8, sage headings #9EB08A, amber buttons #FFAE52; built-in sans font; body 30 px at 1080p. Placeholder until the menu UI is designed.
- Credits final home: main menu (Settings > About > Credits). The game has no ending, so there is no end roll (user, 2026-12-17). The corner button is removed once the menu exists.
- The Zil stays listed in the credits even though it is not in the game yet (over-attribution is harmless and keeps the list identical to `CREDITS.md`).

## Decisions
- Cars come from one artist (Daniel Zhabotinsky) so their quality matches: Ukrainer '79, Shvan '92, Fairheaven LT '80, Fairheaven SW '84, Riverside '88, Lightbody '90 flatbed.
- The cargo truck is the GAZ-53 (lelkinbrain); the artist has no period lorry. LCT 3000 rejected as too modern.
- Zil 130 is a static show piece only (single mesh, no interior).
- Rural set (arched hut, site trailer) for detention and storage; Midcity set for the customs office. Downtown and Brownstone sets skipped (American city style).
- Car side doors do not open (fused to the body); bonnet and boot do. Papers go through the driver's window.
- The player is the inspection officer on foot, never working from inside the booth (user, 2026-12-17). Two barriers: lift the entry barrier to bring a car in, lift the exit barrier to let it through. The booth is a guard hut on the verge.
- The pit is a side bay: waving a car aside frees the stop for the next car (user chose "pit bay off to the side", 2026-12-17).
- No canopy over the lanes: the approved concept stays (user, 2026-12-17). The border reads through the fence line, gate, signs, flags and striped post.

## Gotchas
- Sketchfab downloads only start from a real click, not a script click; wait for each to finish before navigating away.
- URP render scale must stay below 1 at runtime or the Pixel draws into a strip (workaround; cause not identified).
- Glass materials: the builder writes `_SrcBlend` 5, URP re-validates it to 1 on the next import, so each rebuild shows a one-line diff. Harmless.
- Coplanar ground layers need at least 1 cm separation; large ground meshes must be tiled (four extra lights per object on mobile).

## Where things are
- Scene builder: `Assets/_Project/Editor/BorderPostSceneBuilder.cs`. Drive Unity menus by writing paths to `Temp/BorderCheckCommand.txt`.
- Device tiers: `Assets/_Project/Scripts/Core/DeviceQuality.cs`.
- Credits: `CREDITS.md`.
