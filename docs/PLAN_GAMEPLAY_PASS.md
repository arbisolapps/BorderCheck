# Gameplay and night-look pass (2026-12-17, laptop)

## The user's words
- "player still goes to the barrier and when come back the view is toward the booth ... the game feels glitchy at many places" (it was the autoplay run they watched: it still walked to the lever for 4 of 5 cars).
- "currently the inspection is too fast and also there is no torch light or uv torch feature in game"
- "in night the vehicles headlights dont seem visible and vehicles look too dark ... in car the part is not glowing"
- Answers: slower inspection through **searching the car, checking the papers and questioning the driver** (all three); **UV torch now**, not as an upgrade.

## Lanes
- This session: `Scripts/Player`, `Scripts/Vehicle`, `Scripts/UI`, `Scripts/Inspection`, `Scripts/Shift`, `Scripts/Core`, `Editor/VehiclePrefabs.cs`, vehicle materials and prefabs.
- Texture session (`texture-pass`, same checkout): the Unity editor, `BorderPostSceneBuilder`, `EnvironmentDetail`, `PostDressing`, `ShiftAtmosphereController`, environment art, the scene. Night ambient is theirs.
- Compile checks here run outside Unity (Roslyn from the editor install), so the editor stays theirs until they finish.

## Decisions (win over older notes)
1. **Lift barrier is the primary button** whenever a car waits at the entry barrier, on foot and at the desk.
2. **Turn to the arriving car** waits while the stick is held and is dropped after 4 s; a look drag still cancels it.
3. **"Go to driver"** is the primary button when a car is at the stop and the officer is not at its window: a short walk that steers round the car, cancelled by the stick or a look drag, and given up if stuck. It ends facing the driver.
4. **Autoplay plays like a player:** it lifts the barrier from the booth and uses Go to driver; only the first car of a run uses the lever (keeps the `lever` shot).
5. **Heat governor hysteresis:** level 1 from headroom 0.65 (was 0.60), back down only after 45 s below 0.55, so it no longer flips at status 0.
6. **Headlights at dusk and night:** the model's own headlamp parts glow (emission from the lamp texture), all cars. Spot beams only on cars from the entry barrier onward (at most two cars, four spots), off by day. No lens cards (they read as white planks on device).
7. **Torch is a held tool:** a TORCH button on the HUD cycles Off, Torch, UV. Works on foot and in every close-up; no longer switches itself on. UV is a dim violet light.
8. **UV on cars:** a bay that hides a package carries smugglers' chalk marks that show only under UV.
9. **UV on papers:** genuine passports carry the state seal that shows only under UV (the papers tint violet while UV is on). From day 3 a forged passport (no seal) is a new fault, `ForgedPassport` → Deny. Decree line: "Passports must show the state seal under UV light."
10. **Deeper search:** each bay has three spots to check (tap to look under or behind); a package sits under one of them and shows only when that spot is checked. No timers: every check is a tap.
11. **Papers:** a new **entry permit** card (holder, purpose, valid until). New faults from day 2: permit expired, permit name mismatch.
12. **Questioning:** "Question" at the driver's window (and its close-up) asks purpose, length of stay and anything to declare. A driver whose stated purpose differs from the papers is a new fault `StoryMismatch` → Deny. Smugglers sometimes give a nervous answer (a tell, not a fault).

## Order
A: decisions 1–5 (glitches) → B: 6 → C: 7–9 → D: 10 → E: 11 → F: 12 → build, Pixel autoplay, handoff, commit after each.

## Decided for you, not yet shown
- Pit close-up starts dark now that the torch is manual; the hint says to use the torch.
- Forged passports appear from day 3, permits from day 2.
- Questions are fixed three; answers are short typed lines in the papers style.

## Not now
Photo mismatch (a different face in the passport), driver animations while answering, voiced answers.
