# Step 2 — Gameplay Pass 1 (plan)

Source of truth for this step. Decisions here win over older notes. `AGENT_HANDOFF.md` §3 is the brief.

## The user's words (2026-12-17)
> 2. Gameplay Pass 1:
>    - Replace TapToWalkController & amber walk rings with a smooth Weighted FPS Virtual Joystick (~2.4 m/s, left half of screen) + right-half look drag + Snap-to-Inspect close-up anchors (Driver Window, Bonnet, Boot/Cargo, Under-Car Pit, Booth Desk).
>    - Wire the complete 4–5 car shift loop (InspectionController, NPCDataGenerator, VehicleQueueController, ShiftAtmosphereController, SaveManager) with zero wait timers.
>    - Replace LegacyRuntime.ttf HUD with crisp TextMeshPro UI (tactical top bar, large readable Passport / Cargo Manifest / Daily Decree desk clipboard, crackling Booth Radio Bulletin log, physical APPROVE / DENY / PIT / ARREST stamp slam + haptics, End-of-Shift Summary).

## Where each item stands in the code
| Item | State | Where |
|---|---|---|
| Walking | Built, to be replaced (tap-to-walk, rings) | `Player/TapToWalkController.cs`, `WalkGraph.cs`, `WalkPoint.cs`, builder `BuildOfficer` (~line 1832) |
| Look drag | Built, whole screen | `Player/LookDragInput.cs` |
| Close-up cameras | Built (Window, Hood, Trunk, Cargo, Overview) | `Vehicle/InspectionCameraRig.cs`, `Player/CameraModeDirector.cs` |
| Context actions | Built for tap-to-walk points | `Player/OfficerActions.cs`, `UI/ActionBarView.cs` (legacy font) |
| Queue, barriers, pit, U-turn | Built and used | `Vehicle/VehicleQueueController.cs` |
| NPC + documents generator | Built, never called | `Inspection/NPCDataGenerator.cs` |
| Scoring + save | Built, never called | `Inspection/InspectionController.cs`, `Core/SaveManager.cs` |
| Moods per shift | Built (launch arg only) | `World/ShiftAtmosphereController.cs` |
| Shift flow (start, 5 cars, summary, next day) | Missing | — |
| Rules / Daily Decree, wanted bulletins | Missing (generator only tampers fields) | — |
| TMP UI (HUD, documents, radio, stamps, summary) | Missing; no TMP essentials, no font files | — |
| Haptics | Missing | — |
| Under-car pit and booth-desk anchors | Missing | — |

## Decisions
1. Movement: `CharacterController` officer, 2.4 m/s, acceleration and deceleration eased over about 0.25 s, light head-bob. Floating joystick that appears where the left thumb lands on the left half; right half drags to look (existing `LookDragInput`, limited to the right half). No joystick art when idle.
2. Bounds: invisible box colliders for the compound edge, buildings, booth, island, canopy posts and each vehicle's existing body collider. No NavMesh.
3. Snap-to-Inspect: hotspots (Window, Bonnet, Boot/Cargo, Pit, Desk) show one context button when the officer is within about 2 m and facing them. The button glides into the existing `InspectionCameraRig` anchor; a Back button returns control. New anchors: `Pit` (under-car, from the pit bay) and `Desk` (booth desk, barrier switch).
4. Removed: `TapToWalkController`, `WalkGraph`, `WalkPoint`, the amber rings and their builder code, and the tap-to-walk parts of `OfficerActions`. `Milestone1Showcase` keeps working with `-showcase`.
5. Shift: 5 cars, no timers. Shift start = Daily Decree on the desk (1 rule on day 1, more later), then the queue opens. After the 5th decision: End-of-Shift Summary (cars, correct, money, XP), save, next day with a new mood (`ShiftAtmosphereController`).
6. Decisions map: APPROVE → `LetIn`, DENY → `TurnBack`, PIT → `SendToPit` (car finished later from the pit), ARREST → arrest outcome (car leaves to the impound side for now). Scoring stays in `InspectionController`.
7. Generator gains rules: expired passport, plate mismatch, misspelled name, banned entry reason, wanted match (radio bulletin). The decree lists which are active that day.
8. UI: TextMeshPro from the built-in `com.unity.ugui` 2.7 (TMP Essential Resources imported from the package, no download). One canvas, the existing safe-area handling, colours from `UiTheme`. Documents are large clipboard sheets readable on the Pixel at arm's length (body text at least 34 px at 1080p).
9. Stamps: tapping a stamp plays a press (scale down, slam, ink mark) and a short haptic. Haptics live behind one `Haptics` class: Android `VibrationEffect` one-shot, iOS fallback `Handheld.Vibrate`, no-op in the Editor.
10. Radio bulletin: text subtitle with a crackle animation and a replayable log. Sound comes in Step 3.
12. Basic search is in (user, 2026-12-17: "I need better product"): open the bonnet or boot (existing `ContrabandStash` lids), a hidden package shows inside when the car carries contraband, tap it to seize. That gives ARREST real grounds besides wanted matches. UV torch, crowbar, knife and real 3D contraband props stay in Step 3.
13. Fonts: Courier Prime and Barlow Condensed downloaded from Google Fonts (user approved 2026-12-17).
14. Android Build Support: installed through Unity Hub by Claude with computer use (user asked 2026-12-17).
11. Testing without a phone: a `BorderCheck/Run Shift Smoke Test` menu enters Play mode with a flag, drives a full 5-car shift through the public APIs, captures screenshots, logs a result line and leaves Play mode. Run through the command file like `cycle.ps1`.

## In
Items 1–11 above, built in three commits in this order: controls, shift loop, TMP UI.

## Not now
- UV torch, crowbar, knife, real contraband props (Step 3).
- Driver mugshot (needs real driver models; queued as "drivers in every car").
- Bribes, GAZ cargo manifest checks, pit undercarriage search (later days).
- Audio (Step 3), upgrades (Step 4), ads.

## Decided for you, not yet shown
- Joystick is floating (appears under the thumb) rather than fixed in a corner.
- The officer starts each shift at the booth desk with the decree open.
- PIT waves the car aside without a separate search in this pass.
- The joystick ring stays faintly visible at rest so new players can find it.
- Arrested cars drive to the search hangar apron and are impounded there.
- The entry barrier lever stays outside the booth (upgrade Lv0); the exit barrier opens by itself on APPROVE.
- Two new colours: StampGreen and StampRed for the stamps and their ink. Raise with the user.
- Contraband packages are primitive placeholders until Step 3's CC0 props.
- Tapping a field on a document to mark it is not in this pass.

## Now (inspection realism pass, 2026-12-17)
- User brief (6 bugs from device shots auto_d3_04..16): contraband clipping and buried, spoiler hints and Seize button,
  no torch, white headlight planks, floating taillights, tilted front plate, plate hidden by the bar, sunk driver,
  black pit underside. All written and compiled; Unity rebuild and close-up renders running, then APK and Pixel run.
- How it works now: VehiclePrefabs raycasts each bay through temporary mesh colliders for a level patch with room
  under the shut lid (StashSpot_{id}); boots get spare wheel, jack, rag (ContrabandStash.fittings). Stash contents are
  hidden until the lid starts opening. Packages are seized only by tapping them. InspectionTorch (ForcePixel spot on
  the camera) comes on in window, bonnet, boot, cargo and pit close-ups, with a Torch on/off button. Lamp lenses sit
  on the model's own lamp faces; ground cone quads removed. PlateMount per modelled plate follows its real tilt.
  Driver head sits in the window opening. Underside tint 0.2 -> 0.38. Cargo close-up uses the CargoBox stash on the
  GAZ (it was unsearchable). Seized toast no longer says how many are left.
- Pixel: wireless adb serial is now 192.168.1.20:36305 (port changes when the phone reconnects; adb mdns services).
- Decided for you, not yet shown: pause actually stops game time; PitWorkLight upgrade levels are a stub; red-pen
  marks never affect judging; autoplay forces one search car (dev only); UV lamp left for Step 3.

## Camera and inspection polish brief (user, 2026-12-17, verbatim; blocks later milestones)

> Stop and fix the camera viewing angles, camera transitions, autoplay feel, and inspection UX/UI right now — I reviewed the live builds in Builds/Device/autoplay/ (auto_d1_01..18) and the framing, transitions, and inspection feel very rough. Do NOT move to later milestones until these are fixed and verified with fresh screenshots.
>
> Fix these 4 areas cleanly:
>
> 1. FIX ALL CAMERA VIEWING ANGLES (BorderPostSceneBuilder.cs, VehiclePrefabs.cs, OfficerMotor.cs):
> - Driver Window (CamAnchor_Window): Stop staring over the car roof! Place the close-up outside the driver window at ~driver eye height (around window center Y + 0.08m, ~1.25m out, angled gently down ~8–12° toward the driver's face/upper torso & interior), so the driver is framed cleanly in the center-left and NEVER cut off behind the bottom buttons. Also animate the separate `*_Glass_Driver` mesh rolling down when the car stops at the booth!
> - Officer standing look pitch: Update `OfficerMotor.Teleport(Vector3 pos, Vector3 lookAt)` (or pitch param) so looking at a car/driver tilts pitch naturally toward the target instead of forcing `pitch = 0°` over the roof.
> - Under-Car Pit (PitUnderside in BorderPostSceneBuilder.cs): Right now auto_d1_11_pit_under.png is a pitch-black void between huge gravel walls. Add an upward-pointing pit work-light (dim warm strip at Lv 0 so the axle/exhaust/fuel tank/hidden stashes are actually visible, brighter with Hangar upgrades), pull the pit camera slightly back/higher with a clean ~30–40° upward angle along the car's underside, and ensure the UI hint has a dark readable backing pill.
> - Hood & Trunk Close-Ups (VehiclePrefabs.cs BuildAnchors): Lower from the unnatural ~2.4m bird's-eye height to natural officer standing eye height (~1.55–1.68m) at a front-quarter / rear-quarter angle (~30–36° pitch down) so the open hood/trunk lid NEVER blocks the camera and both the bay interior + rear license plate read clearly.
> - Entry Lever spot: Reposition the EntryLever hotspot / barrier beacon so that blinding yellow beacon cylinder does NOT block the bottom-center of the screen next to "Lift barrier" (auto_d1_02_lever.png).
>
> 2. FIX CAMERA TRANSITIONS & AUTOPLAY (InspectionCameraRig.cs, CameraModeDirector.cs, OfficerMotor.cs, ShiftAutoPlay.cs):
> - Replace `SmoothDamp` + mismatched `Slerp` in `InspectionCameraRig.cs` with a clean, deterministic eased transition (`0.38s` cubic ease-in-out from exact `startPos/startRot` to `targetPos/targetRot`), resetting cleanly every time `OnEnable()` or `SetPreset()` fires, and only applying subtle handheld breathing once arrived. Zero velocity whips or snaps.
> - On `ExitInspect()`, smoothly align `OfficerMotor`'s yaw/pitch with the direction the close-up camera was facing (clamped comfortably) so stepping back feels continuous instead of snapping away.
> - Fix `ShiftAutoPlay.cs` so it actually walks/glides smoothly between hotspots instead of hard instant teleports, properly enters `DriverWindow` close-up (`director.EnterInspect(DriverWindow)`), and actually performs at least one visible bonnet/boot search + contraband seizure during Day 1/2 smoke runs so we can visually verify search angles too.
>
> 3. FIX LICENSE PLATE BUG (VehiclePlate.cs):
> - `VehiclePlate.Apply()` currently only covers the rear plate, leaving the front bumper showing "MICHIGAN ZA2 6879" while Registration says "OS 9629"! Apply the generated plate cleanly to BOTH the front AND rear modelled plates on every vehicle.
>
> 4. UPGRADE THE INSPECTION UI & INTERACTION SO IT FEELS LIKE A REAL GAME (DocumentsView.cs, OfficerActions.cs, HudView.cs, GameUi.cs):
> - Side-by-Side Desk Spread (instead of flipping blind between plain beige full-screen tabs): Show **Passport on the LEFT** (with a distinct dark passport header/crest, styled **Driver Portrait/Mugshot box**, neat lined fields, and a dedicated bottom-right **Stamp Box**) and **Registration OR Daily Decree on the RIGHT** so players can visually compare Name, Expiry vs Today's Date (shown clearly at top of clipboard!), Vehicle Model, and Plate side-by-side without memorizing tabs!
> - Interactive Mismatch Checking: Let players tap a field on the Passport/Registration to toggle a red pen highlight/circle when spotting a discrepancy (optional helper that makes inspection feel tactile and detective-like).
> - Real Rubber Stamp Feel: Give `APPROVED` / `ENTRY DENIED` / `ARRESTED` / `TO PIT` a proper rectangular double-bordered inked rubber-stamp graphic landing inside the passport's Stamp Box (NOT plain text overlapping the passport number), with crisp punch-scale + slight ink tilt + haptic thud.
> - Direct 3D Touch Inspection: In Hood/Trunk/Cargo close-ups, let the player tap directly on the 3D hood/trunk lid to open/close it AND tap directly on the 3D contraband package inside to seize it (keep compact fallback action buttons at the bottom too for clarity).
> - Clean Up HUD Clutter: Remove the permanent "Credits" button from live gameplay (move it into a Pause/Settings menu), fix the unreadable grey-on-light-orange "PAPERS" button contrast in the top bar, and hide the `60 FPS` debug text unless `-fps` launch arg is passed.
>
> After implementing, run the rebuild + capture updated close-up shots (Entry Lever, Driver Window, Side-by-Side Papers + Stamp, Open Hood with Contraband, Open Trunk + Plate, Under-Car Pit) and show them so we can verify every single angle and the new inspection UI before moving on.

## Pixel 7 test (2026-12-17)
- First device run: 60 FPS steady, TMP HUD and decree crisp, joystick and right-half look behave with real swipes.
- Fixed from the device run: plates were written on the nose of some cars (model part names lie; now the rear-most plate); plate cards logged "MeshCollider doesn't exist" (stripped player; now a code-built quad); car exhaust logged a particle error every frame on every car (mixed velocity curve modes, older bug); SaveManager was not at the scene root.
- Haptics: the project ships without the Android JNI module, so phones get the default vibration for the firm pulse only. The short tuned pulse needs `com.unity.modules.androidjni` plus the BORDERCHECK_ANDROID_JNI define (user decision).
- `-autoplay` launch argument plays two shifts through the real UI paths on device and saves `auto_d*_*.png` to the app's files folder.
- adb `input motionevent` step-by-step injection made one large unexplained look turn; real-style `input swipe` gestures never did. Watch for it with real fingers.

## Waiting on the user
- Nothing.
