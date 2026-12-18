# Scene rework (2026-12-18) - plan

User's words: "both games had plenty of room for playing unlike ours where we have a booth that makes the inspection area congested; we just need to realign things and fix colour grading and texture ... graphics and scene need to be reworked ... impress me."

Restore point: 1e8cf71 (everything before this rework).

## Measured (PIL, gameplay frames, HUD cropped)
| Frame | median luma | p10 | p90 | <30/255 | saturation | R/B |
|---|---|---|---|---|---|---|
| PlayWay checkpoint | 75 | 32 | 105 | 8% | 0.24 | 1.30 |
| Shockwave yard | 120 | 61 | 167 | 1% | 0.28 | 1.22 |
| Ours GoldenHour lane | 42 | 12 | 134 | 32% | 0.46 | 1.40 |
| Ours Dusk lane (post / no post) | 22 / 45 | 11 / 6 | 75 / 100 | 69% / 21% | 0.65 / 0.38 | 0.56 / 0.82 |

The post stack halves Dusk brightness and raises saturation although the grade asks for less: ACES compresses midtones and saturates darks. Low tier phones render without post, so lighting and albedo must carry the look first.

## Decisions
1. Layout realign, not a new post. West side (island, booth, outbound lane, verge) moves 2 m west (`WestShift`); booth ~3.8 m from a stopped car's side (was ~1.9 m). East shoulder beside the stop becomes an open light-concrete apron (x 4..9.4, z -5.5..5).
2. Two candidates, built from constants (`CanopyOverLane`):
   - A: canopy kept (user's pick) but raised to 5.0 m, spanning island + lane + apron, columns at the far edges (x -5.35 / 8.35), lighter soffit.
   - B: canopy over the island and booth only; the car stops under open sky, lit by two floodlight masts on the apron; signals on poles.
   Judged by eye-level shots at the four inspect positions, beside the PlayWay frame. User picks.
   **Picked: B** (user left it to Claude, 2026-12-18): open sky over the car, no dark soffit, least toll-gate-like. The EditorPref switches are removed; B and Neutral tonemapping are hard-coded.
6. GoldenHour orange is light, not albedo: the road texture is neutral grey (mean 72, R/B 1.0) and reads R/B 0.96 in Morning but 1.71 in GoldenHour (PlayWay road 1.22, verge 1.32, saturation 0.18-0.26). Causes: orange sky tint (also turns the HDRI clouds into brown smoke), orange sun, amber floodlights at 0.62. Fix in lighting so the Low tier gets it too: grey sky tint, softer warm sun, practicals at 0.3 in daylight, metal-halide white floodlights. Mud tinted grey-olive; grass strips along fence bases (TierOptional).
3. Grade: A/B ACES vs Neutral on one shot before touching saturation/contrast; raise ground/road albedo; then retune per mood. NightStorm must differ clearly from Dusk. Layout + GoldenHour first, other moods after the user approves.
4. Textures: break the 20 m ground tile with low-frequency tint, decals where the eye rests (stop line, tracks, oil, cracks), weather flat booth walls and glossy columns. CC0 only, ASTC 6x6, decor behind TierOptional.
5. Everything that moves with the west shift: road quad + regenerated road layout textures (lanes), island kerb, booth (BoothShift), outbound paths (TurnBack, PitTurnBack), Lamp_Outbound, west verge foliage, hedgehogs, Fence_West/Gate_West/post/sign, OfficerBounds west edge, canopy columns walls, path_check.py obstacles, ReviewShots cameras.

## Not now
Contraband props are plain boxes (seen on the phone); game UI; gamification.

## Status
- 07:05 Pixel run (APK with wide U-turn): days 6-7, no exceptions, every arrest impounded, 25.2 -> 26.3 C, thermal status 0, FPS median 52 (min 38 in close-ups, 8.6 on the first load sample). Dusk pass (-mood Dusk, days 7-8): no exceptions, headlamp lenses glow, cars readable under the canopy pool.
- 07:30 Builder: WestShift -2 (island -5.6..0, outbound lane x -7.7, road -9.5..4, road textures regenerated), BoothShift -2.2, apron x 4..9.4 z -5.5..5, candidates A/B behind EditorPrefs `bc_layout_canopy_over_lane` (Dev menu). path_check: TurnBack R 4.22 m (was 3.42); B masts at x 6.8 (z -2.6 / 2.2) and B signal posts at the island ends keep >= 1.9 m from ToPit. Eye-level shots 20-24 added. Building and shooting both candidates.
- 11:00 Pushed a024312 (layout B hard-coded, HDRI horizon painted to haze, GoldenHour light retune, grey-olive mud, grass strips). Pixel run 1 (GoldenHour, days 9-10): 0 exceptions, FPS median 54, skin 20.7 -> 26.3 C; 4 walks blocked by the booth canopy's front columns -> canopy cantilevered from two rear columns. Pixel run 2 (Dusk) cut short (phone taken away): no `Walk gave up` in what ran; pit walk still over the 14 s autoplay budget. Reference images: `docs/scene/`.
