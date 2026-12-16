# BorderCheck — Asset Kit & Visual Bible (\$0 Budget)

## 1. Visual Direction (Locked In, 2026-12-16)
**Early-1990s Post-Soviet Border Post: Gritty Semi-Realistic Dusk**

A crumbling ex-Soviet checkpoint in the first months after the union collapsed, now the border post of a brand-new fictional country. Dusk into night, just after rain. The player is the officer of the new state, keeping order while the old system falls apart. Mood: uncertain, lawless, transitional; tense rather than oppressive.

**How this differs from the reference game (Contraband Police, 1980s authoritarian state):** the era is the *collapse*, not the regime. Old symbols are being painted over, rules change daily because the country is new, the queue mixes old Soviet sedans with Western cars, and the 90s smuggling boom (cash, alcohol, tobacco, drugs) drives the contraband. No military parades, no propaganda, no soldiers with guns.

### Scene Layout
| Zone | Contents |
|---|---|
| **Road** | Cracked, patched wet asphalt with tar-filled cracks and a faded centre line. Pothole puddle at the stop line (every arriving car splashes through it). Muddy gravel shoulders, wet birch leaves at the kerb. Oil stain and skid marks at the stop line. |
| **Mud tracks (gameplay clue)** | Brown tyre tracks dragged onto the tarmac from a forest side track. Muddy vehicles took the back route and deserve a closer inspection. |
| **Barrier** | Red/white striped arm with a visible hand-made repair, rusty counterweight, small red/green light controlled by the player. A new bilingual STOP sign bolted over an old Cyrillic one. |
| **Booth** | Weathered concrete guard booth, rust streaks, peeling grey-green paint. Faded old state emblem on the wall, half painted over with the hand-painted new national flag. Inside: small CRT TV, cassette radio, kettle, handwritten notices and wanted posters taped to the glass, sliding document hatch. |
| **Inspection bay** | Covered lane beside the booth, flickering fluorescent tubes, oil-stained concrete floor. Hood / trunk / cargo checks happen here. |
| **Roadside kiosk** | Small metal kiosk selling cigarettes and vodka, hand-written price cards. Sets the smuggling-boom tone. |
| **Impound lot** | Fenced gravel lot with seized cars under tarps and stacked crates of confiscated goods. Fills up visibly as the player progresses. |
| **Remnants of the old regime** | Abandoned watchtower, rusted barbed wire lying unused on the ground, concrete anti-vehicle blocks pushed aside. |
| **Backdrop** | Flat birch and pine forest, power lines, fog on the horizon. Fog hides draw distance cheaply. |

### Vehicle Mix (the queue tells the story)
- Old boxy Soviet-style sedans and vans (worn, mismatched panels, roof racks loaded with bags).
- Battered early-90s Western hatchbacks and sedans arriving from the other side.
- No real brand badges or logos on any vehicle (fictional makes only).

### Palette & Light
- Cold blue-grey fog (`#1D2836`), warm amber floodlights and booth glow (`#FFAE52`, one floodlight flickering), crisp white/warm-yellow headlights, red/white barrier, cool-white fluorescent tubes in the bay, violet **UV flashlight** (`#8A2BE2`).
- Weathered concrete, grey-green Soviet paint, rusted steel, wet asphalt, birch whites; the fresh new flag is the only saturated colour in the scene.

### Weather & Seasons
- **Launch:** late autumn, drizzle, drifting fog.
- **Post-launch updates:** winter (snow, slush, frozen puddles), summer (dust, cracked dry road, holiday traffic). Each season is a lighting preset + weather particles + material swap on the same scene, not a new level.

### Audio Mood
Idling old engines, tyre hiss on wet road, puddle splash at the stop line, gravel crunch into the bay, wind, a cassette radio playing early-90s local pop through static, a TV news murmur, heavy stamp thud.

### Concept Art Prompt (reference image)
```
Semi-realistic mobile game screenshot, 3D render, Unity URP. A crumbling ex-Soviet border checkpoint in the early 1990s, just after the collapse of the union, at dusk after rain. A weathered concrete guard booth with rust streaks and peeling grey-green paint; a faded hammer-and-sickle emblem on the wall half painted over with a fresh, hand-painted new national flag. Warm amber light (#FFAE52) glowing through the booth window, a small TV and a cassette radio inside, handwritten notices taped to the glass. A red-and-white striped barrier arm with a hand-made repair, a new bilingual STOP sign bolted over an old Cyrillic one. Cracked, patched wet asphalt with puddles and muddy shoulders. A queue of mixed cars waiting at the barrier: an old boxy Soviet sedan, a battered Western hatchback, a van loaded with bags on its roof rack, headlights on, exhaust vapour in the cold air. Tall concrete floodlight poles, one flickering, cast amber cones through blue-grey fog (#1D2836). An abandoned old watchtower, rusted barbed wire lying unused on the ground, a kiosk selling cigarettes and vodka beside the road. Birch forest and power lines on the horizon. Uncertain, lawless, transitional mood. Grounded PBR materials, weathered concrete, rusted metal, muted desaturated tones, subtle bloom, cinematic three-quarter elevated view.
```
Negative: `cartoon, low-poly, flat colours, military parade, soldiers, guns, propaganda posters, modern 2020s cars, snow mountains, alpine, neon, purple-blue gradient, oversaturated, text artifacts, watermark`

### Hero Vehicle Candidates (checked 2026-12-16 via Sketchfab API)
| Model | Role | Licence | Tris | Opening parts |
|---|---|---|---|---|
| [Ukrainer '79](https://sketchfab.com/3d-models/soviet-compact-car-low-poly-model-7129af29b710479ca62cd5376fbc4aa4) | Soviet-style sedan (generic design, no real brand) | CC Attribution (credit required) | 13.8k | Not stated: check after download, split doors/hood/trunk if merged |
| [Low-Poly Style Car (Clio 1995)](https://sketchfab.com/3d-models/low-poly-style-car-renault-clio-1995-57d8a8ab30a0404492cc5247fd8d5927) | Western 90s hatchback | CC Attribution (credit required) | 8.4k | Separate doors, hood, trunk, interior (confirmed in description). Remove/avoid brand badge |
| [Low-Poly Sedan car](https://sketchfab.com/3d-models/low-poly-sedan-car-aeb2699532b4402e8b75ec8888b800b9) | Western sedan, backup | CC Attribution (credit required) | 6.3k | Separate doors, wheels, steering wheel |

Rejected: GAZ-24 Volga (109k tris, too heavy for mobile), "Russian car - Low Poly" (PS1 pixel style breaks the visual rule), LADA VAZ 2107 by dograaman999 (drug and religious stickers baked into textures).

- **Rule #1 (Never Look Cheap):** Never mix cartoon flat-color assets with photorealistic PBR assets. Apply cohesive 1K–2K PBR roughness/normal maps and muted desaturated albedo tones across all scene props.

---

## 2. URP Mobile Lighting & Post-Processing Recipe (Costs \$0)
Configure in `Assets/Settings/Mobile_RPAsset.asset` and a Global `Volume`:
- **Tonemapping:** ACES Filmic
- **Bloom:** Subtle (`Threshold: 1.0`, `Intensity: 0.35`) so headlights, floodlights, and UV markings pop
- **Vignette:** Subtle (`Intensity: 0.25`) to frame the inspection view
- **Fog:** Exponential Squared (`#1B2430`, density tuned to soften the far road horizon)
- **Shadows:** Baked lightmaps for static booth/barriers + 1 real-time shadow-casting key light for incoming cars
- **UV Flashlight:** SpotLight (purple-violet) + custom shader/emissive layer on hidden contraband markings & passport security seals

---

## 3. Verified Free Unity Asset Store Kit
Add these to your Unity account in the browser, then import via **Window → Package Manager → My Assets**:

### Verified Direct Links (page title and FREE price checked 2026-12-16)
- **DOTween (HOTween v2):** https://assetstore.unity.com/packages/tools/animation/dotween-hotween-v2-27676
- **Free-FlashLight:** https://assetstore.unity.com/packages/3d/props/electronics/free-flashlight-293680 *(Standard Shader materials: convert to URP after import)*
- **Yughues Free Concrete Materials:** https://assetstore.unity.com/packages/2d/textures-materials/concrete/yughues-free-concrete-materials-12951 *(import the included URP unitypackage)*

### Live Free-Filtered Category Searches (Never 404)
- **Vehicles (Cars / Trucks):** https://assetstore.unity.com/3d/vehicles/land?free=true&orderBy=1 *(look for models with separate wheels/doors/trunk)*
- **Industrial / Checkpoint Props:** https://assetstore.unity.com/3d/environments/industrial?free=true&orderBy=1
- **Exterior Crates / Barrels / Cargo:** https://assetstore.unity.com/3d/props/exterior?free=true&orderBy=1
- **Tools (Crowbar / Knife):** https://assetstore.unity.com/3d/props/tools?free=true&orderBy=1
- **Humanoid Characters (Drivers):** https://assetstore.unity.com/3d/characters/humanoids?free=true&orderBy=1

*(Note: For any Built-in Render Pipeline pack, convert materials in 1 click via `Edit → Rendering → Materials → Convert Selected Built-in Materials to URP`.)*

---

## 4. Direct CC0 Sources (No Login Required)
- **Sketchfab Free Cars (with doors/interior):** https://sketchfab.com/3d-models?features=downloadable&sort_by=-likeCount&q=car+interior *(filter License: CC0 or CC-BY; prefer Rigged/Animated models with separate hood/trunk/doors)*
- **ambientCG (100% CC0 PBR Textures — download 1K JPG):** https://ambientcg.com
  - 1× Wet Asphalt / Road
  - 1× Weathered Concrete
  - 1× Rusted Painted Metal
  - 1× Cardboard / Wood Crate
- **Poly Haven (100% CC0 HDRI Skybox — download 2K):** https://polyhaven.com/hdris *(pick Overcast / Dusk / Misty evening)*
- **Google Fonts (OFL):** https://fonts.google.com
  - `Courier Prime` or `Special Elite` (Passports, dates, stamps)
  - `Barlow Condensed` (Crisp mobile HUD numbers & buttons)
- **Freesound (filter by Creative Commons 0):** https://freesound.org
  - Rain/wind booth ambience (loop)
  - Muffled car engine idle (loop)
  - Heavy stamp thud, paper flip, metallic hood/trunk latch, flashlight click, gate creak, contraband reveal sting

---

## 5. Asset Shortlist: 1990s Post-Soviet Setting (checked 2026-12-16)

Licence, author and triangle count were read from the Sketchfab / Poly Haven / ambientCG APIs. **Visual style has not been inspected yet:** open each link in the 3D viewer and reject anything that breaks Rule #1 before importing. Mobile budget guide: hero car ≤ 25k tris, props ≤ 10k, background props ≤ 3k.

### Vehicles (all CC Attribution: credit required)
| Asset | Role | Tris | Notes |
|---|---|---|---|
| [Ukrainer '79](https://sketchfab.com/3d-models/soviet-compact-car-low-poly-model-7129af29b710479ca62cd5376fbc4aa4) (DanielZhabotinsky) | Soviet compact sedan, **hero car** | 13.8k | Fictional design, no real brand. Opening parts not stated |
| [Shvan '92](https://sketchfab.com/3d-models/09d718c9cf72401b8534d265a06a803f) (DanielZhabotinsky) | Early-90s car | 23.0k | Same author/series as Ukrainer: consistent style |
| [LCT 3000 '95](https://sketchfab.com/3d-models/663a0953c038434a918cb85725c88ffa) (DanielZhabotinsky) | Mid-90s truck | 18.9k | Same series. Cargo inspection vehicle |
| [Zil 130](https://sketchfab.com/3d-models/f0eb399e57a249a7b7dd4058c64cf7b5) (javanilga) | Soviet cargo truck, open bed | 7.3k | Civilian version. Source is .blend: use Sketchfab's auto-converted glTF/FBX download. Remove ZIL badge |
| [Żuk van](https://sketchfab.com/3d-models/bb4OJb5V4L0hgYjM3vtGvPB7ZMt) (lionsharp) | Eastern Bloc delivery van | 11.8k | Roof-rack / bags van in the queue |
| [Low-Poly Style Car (Clio 1995)](https://sketchfab.com/3d-models/low-poly-style-car-renault-clio-1995-57d8a8ab30a0404492cc5247fd8d5927) | Western hatchback | 8.4k | Separate doors, hood, trunk, interior (confirmed). Hide brand badge |
| [Low-Poly Sedan car](https://sketchfab.com/3d-models/low-poly-sedan-car-aeb2699532b4402e8b75ec8888b800b9) | Western sedan, backup | 6.3k | Separate doors, wheels |

Rejected: VAZ-2104 FREE (27.5k tris, real brand), Ukrainian UAZ-452 (pixel-art textures), GAZ-24 Volga (109k tris), Russian ZIL-130 by 42manako and Kamaz 5330 (military versions; the ZIL carries 2024 war markings).

### Checkpoint Structure
| Asset | Source / Licence | Tris | Notes |
|---|---|---|---|
| **Guard booth** | Build in Unity with **ProBuilder** (free package) + ambientCG concrete/paint | — | No free booth matches the spec (emblem, hatch, big window). [Small Guard Booth](https://sketchfab.com/3d-models/422ec83e0bd64687a0026c67abb6bc07) (CC-BY, 960 tris) as blockout reference only |
| [Concrete Barrier / Drum Barrel / Fences](https://sketchfab.com/3d-models/0b6775113093414c8174982c4d9337a4) | Sketchfab, CC-BY | 13.2k | Anti-vehicle blocks + drums |
| [Modular Chain Link Fence Set](https://sketchfab.com/3d-models/bd85a8005ff0403cab2f1e9845016b8f) | Sketchfab, CC-BY | 3.1k | Impound lot fence |
| [Barbed wire wooden](https://sketchfab.com/3d-models/0b8ae84babcf402ebc55e1b55d4a84a3) | Sketchfab, CC-BY | 9.6k | Unused wire lying on ground |
| [Watchtower](https://sketchfab.com/3d-models/3b32a0bd560743c38f27882fa94575c3) | Sketchfab, CC-BY | 3.9k | Abandoned background tower |
| [Soviet Streetlight Pack](https://sketchfab.com/3d-models/209fb45b77434af4b6830ff4da7d58b2) | Sketchfab, CC-BY | 1.5k | Road lamps |
| [Flood light 02](https://sketchfab.com/3d-models/95ad365a60434015a8700efbdaa90893) | Sketchfab, CC-BY | 2.8k | PBR. Mount on concrete poles |
| [Simple 90's Kiosk](https://sketchfab.com/3d-models/a04e69a838054f7cb39a635943ab9b0d) / [Rusty Kiosk 01](https://sketchfab.com/3d-models/882bfc1b677f48eb82d6dc9f7516c299) | Sketchfab, CC-BY | 1.7k / 0.3k | Roadside cigarette/vodka kiosk |
| [Road Signs](https://sketchfab.com/3d-models/c39bf97110494b5db3de84165211f592) | Sketchfab, CC-BY | 14.3k | Retexture for bilingual / Cyrillic STOP |
| Barrier arm, traffic light | Build in ProBuilder | — | Simple shapes, needs custom pivot anyway |

### Props (Poly Haven = CC0, no credit needed)
| Asset | Tris | Use |
|---|---|---|
| [Barrel 01](https://polyhaven.com/a/Barrel_01) / [Barrel 03](https://polyhaven.com/a/barrel_03) | 2.7k / 1.5k | Roadside, impound |
| [Wooden Crate 02](https://polyhaven.com/a/wooden_crate_02) | 5.2k | Contraband crates |
| [Old Tyre](https://polyhaven.com/a/old_tyre) | 2.9k | Impound clutter |
| [Oil Tin](https://polyhaven.com/a/oil_tin), [Can Rusted](https://polyhaven.com/a/can_rusted) | 2.8k / 3.5k | Bay clutter |
| [Industrial Wall Lamp](https://polyhaven.com/a/industrial_wall_lamp) | 4.4k | Booth exterior light |
| [Utility Box 01](https://polyhaven.com/a/utility_box_01) | 4.4k | Power box on booth wall |
| [Trashbag](https://polyhaven.com/a/trashbag) | 4.5k | Roof-rack bags, roadside |
| [Crates And Barrels](https://sketchfab.com/3d-models/5ae3c72285474862a89d69c2f2ad2246) (Sketchfab, CC-BY) | 7.5k | Cargo bay filler |

### Booth Interior (visible through window / document view)
| Asset | Source / Licence | Tris |
|---|---|---|
| [Metal Office Desk](https://polyhaven.com/a/metal_office_desk) | Poly Haven CC0 | 6.9k |
| [Painted Wooden Chair 01](https://polyhaven.com/a/painted_wooden_chair_01) | Poly Haven CC0 | 0.7k |
| [Painted Wooden Shelves](https://polyhaven.com/a/painted_wooden_shelves) | Poly Haven CC0 | 0.5k |
| [Office Notepads](https://polyhaven.com/a/office_notepads) | Poly Haven CC0 | 0.7k |
| [Vintage Stapler](https://polyhaven.com/a/vintage_stapler) | Poly Haven CC0 | 4.4k |
| [Retro CRT TV](https://sketchfab.com/3d-models/6bc462b233ce4c78904dfcadf5123e29) | Sketchfab CC-BY | 1.7k (tagged stylized: check style) |
| [Stereo Cassette Deck](https://sketchfab.com/3d-models/624e0a2e69ed475d85f0492f4341f3ea) | Sketchfab CC-BY | 6.7k |
| Kettle | [Vintage Electric Kettle](https://polyhaven.com/a/vintage_electric_kettle) (CC0) is 14.8k tris: decimate or replace | 14.8k |

### Drivers
- **Mixamo** (free with an Adobe ID, royalty-free in commercial games, no attribution needed): pick 4–6 adult characters in casual/work clothes, plus `Sitting`, `Idle`, `Talking`, `Hands Up` animations. Only the window/upper body is visible, so download at the lowest poly option and retexture clothes to muted 90s tones.

### Textures (ambientCG, CC0, download 1K JPG)
| Surface | Asset IDs |
|---|---|
| Wet asphalt road | `Asphalt025C`, `Asphalt025B`, `Asphalt024C` |
| Booth concrete | `Concrete049`, `Concrete048`, `Concrete034` |
| Grey-green Soviet paint over metal | `PaintedMetal006`, `PaintedMetal016`, `PaintedMetal012` |
| Peeling painted walls | `PaintedPlaster017`, `PaintedPlaster015` |
| Gravel shoulder / impound | `Gravel043`, `Ground111` |
| Mud | `Ground109`, `Ground106` |

### Sky (Poly Haven HDRI, CC0, download 2K)
- [Dam Road](https://polyhaven.com/a/dam_road) (dusk, road): first choice
- [Overcast Soil (Pure Sky)](https://polyhaven.com/a/overcast_soil_puresky), [Mud Road (Pure Sky)](https://polyhaven.com/a/mud_road_puresky): overcast fallbacks
- [Fish Eagle Hill](https://polyhaven.com/a/fish_eagle_hill): sunset alternative

### Still Open
- Hero-car opening parts: download Ukrainer '79 and check whether doors/hood/trunk are separate meshes.
- Audio: Freesound searches listed in §4 (filter Creative Commons 0). Add a cassette-radio static loop and TV news murmur.
- **Credits screen:** every CC Attribution asset above needs "Title by Author, CC BY 4.0, link" in the in-game credits.

---

## 6. Reference Analysis: Contraband Police Mobile (studied 2026-12-16)

Sources: Google Play listing `com.playway.contrabandpolicemobile` (2 store screenshots, 3.8 stars, 18.8K reviews, 1M+ installs), App Store listing, TapTap and PC reviews.

**What it looks like**
- Overcast daylight, muted olive/brown palette, worn Soviet vehicles (GAZ-style truck cab, green Lada-style sedan). Textures are photo-real and grimy; lighting is flat.
- Inspection uses fixed camera views switched by icon tabs at the top centre (engine, seats, cab). The hood view looks straight down into the open engine bay.
- UV flashlight is a soft violet circle over the surface; hidden marks glow inside it.
- UI: black panels with rough brush-stroke edges, condensed stencil-style font, cream and green text. Left column: back, flashlight, notebook. Right column: documents, clipboard. "End Inspection" top left. Pop-up: "Contraband found! Tobacco, Put in storage 0/2".

**What players criticise (mobile)**
- "Actions are reduced to simply clicking on the screen"; feels like a basic tycoon.
- Too many ads; waiting times for cars; daily limits.
- Small, hard-to-read text.

**How BorderCheck differs (decisions)**
1. **Mood:** dusk, drizzle, wet asphalt, amber sodium floodlights against cool fog, not flat daylight. Light is the signature.
2. **Setting:** 1990s collapse, not 1981 Cold War: half-painted-over emblems, a brand-new flag, bilingual signs with the old Cyrillic stencilled on the back.
3. **Touch that feels physical:** drag the UV torch, pry with the crowbar by swiping, tap the barrier lever; no menu-only actions.
4. **Signature features:** booth radio bulletins, mud-track clue, daily decree (see `GAME_DESIGN_AND_MODEL.md`).
5. **Respect the player:** rewarded ads only by choice, interstitials rare; the queue never makes the player wait with nothing to do (the next car is always visible in the fog).
6. **Readable UI:** minimum 14sp body text on documents; documents zoom on tap.
7. **Hood camera:** use the reference's top-down "into the engine bay" framing once real cars with opening bonnets are in.

**Played on the Pixel 7 (2026-12-17, v installed on device)**
- Runs at a locked 60 FPS on the Pixel 7 (its own on-screen counter).
- Hub: third-person view of the post from the road (wooden booth "BORDER KARIKATKA", barbed-wire fences, junk props, poppies, pines, snowy mountains). Calendar page "1983 DEC 16", level/XP bar, gems, cash, shop, menu. Bottom: Infrastructure, Queue ("Cars in the queue 1/2, Next car in 04m 49s"), Raise the barrier.
- Infrastructure: camera pulls back; floating labels over each building (Detention centre, Office + Tools, Road, Gate, Storage), each with Details/upgrade; chevrons pan between building groups. Panning triggered a full-screen interstitial ad.
- Inspection: raising the barrier drives the car to the booth. HUD: Finish Inspection, "Check" energy 17/20 with "+" (refill), Documents, notebook (rules), clipboard (checklist), "Inspect the car" / "Inspect the cargo".
- Documents: a red ledger opens flat: Entry Permit (name, passport no., expiry, entry reason, seal) beside the Passport (3D-rendered mugshot, name, country, birth date, expiry, number, stamp). Pure 2D comparison.
- Car inspection: side-on shot with the driver visible; tabs for engine / seats / cab; engine view looks top-down into the bay; UV torch is a violet spot dragged by finger.

**Takeaways for BorderCheck**
- Match: one-thumb landscape UI, big readable buttons, side-on car shot with the driver visible, top-down engine view, draggable UV spot, a flat ledger for documents.
- Beat: their look is flat overcast daylight; ours is dusk, rain and amber light. Their wait is minutes with nothing to do; ours keeps the next car visible in the fog and lets the player read the decree or radio while waiting. No ads on navigation taps.

### 6b. Two other border sims (played on Pixel 7, 2026-12-17)

| | Shockwave "Border Patrol Police Simulator" | Ironbyte "Border Patrol Simulator" |
|---|---|---|
| Camera | First-person free roam, virtual joystick | First-person free roam, joystick + crosshair + interact button |
| Look | Bright summer daylight, saturated, semi-cartoon faces | Sunny snow, flat unlit black car, low-poly |
| Flow | Mission card "Vehicle 2/3: check the driver's documents"; interactables outlined in yellow | Task card "CHECK DOCUMENTS", "Day 1", cars 0/3; raw prompts like "OPEN LEFTFRONTDOOR" |
| Documents | Ledger with Vehicle Card + passport; drag a line between fields to mark MATCH (green) | Not reached |
| Extras | Guard in watchtower, caravan, clock and calendar props | Sniffer dog, guards on the tower |
| Ads | Permanent top banner | Permanent top banner with a fake "reward received" ad |

**Decisions for BorderCheck**
- No joystick: free-roam walking on a phone is slow and fiddly in both sims and the joystick covers a quarter of the screen. BorderCheck uses tap-to-walk between walk points plus fixed close-up inspection cameras (decided 2026-12-17, see `GAME_DESIGN_AND_MODEL.md` §1).
- Borrow: drag-to-link fields on documents (a satisfying, physical way to flag a mismatch, but the player finds it; the game never auto-highlights the answer).
- Borrow later (v1.1 candidate): a sniffer dog as an upgrade at the kennel, sniffs one stash per car.
- Never: permanent banner ads over the play view, debug-style prompt text, unlit vehicles.

---

## 7. Inspection Post v3 Layout (concept-art pass, 2026-12-17)

The v2 canopy design was dropped. The target is now the approved concept render (squat concrete booth, corrugated kiosk, Soviet street lamps, birch forest, pylons, razor wire, queue of cars), plus the watchtower and anti-tank obstacles from the second concept.

**Layout** (road runs along +Z; inbound lane x = 2, outbound x = -5.5; the booth island sits between them):
1. **Approach chicane** (z -37 to -19): staggered concrete road barriers; razor-wire coils and Czech hedgehogs on the verges.
2. **Speed bump and stop line** (z -4.5 / +2.7).
3. **Booth** (island centre x -1.8): squat concrete box with a thick overhanging slab roof, stovepipe and cable run. Service window faces the inbound lane; the south wall (facing arriving cars) has a barred window with taped notices and the painted-over red star under the new teal/white/ochre stripes. Interior unchanged (desk, radio, phone, binoculars).
4. **Barrier**: rusty motor housing, red-white arm with the STOP disc bolted to it, striped fork post at the far kerb.
5. **Street lamps**: four curved concrete lamps with sodium heads and faint light shafts.
6. **Kiosk** (right verge, x 10): corrugated shack, sloped roof, rusty awning, hand-painted "СИГАРЕТЫ · ВОДКА" board and a "CIGARETTES / VODKA / SNACKS" card, crates and a barrel.
7. **Impound lot** behind chain-link and razor wire: covered cars, crates, barrels.
8. **Watchtower** (left, x -17 z 22): rusted lattice legs with bracing, railing platform, corrugated cabin, sweeping searchlight.
9. **Landscape**: procedural birch groves both sides, two lines of lattice pylons in the distance, wooden poles along the right verge, weed patches, asphalt crack decals.
10. **Sky**: Poly Haven `hausdorf_meadow` (overcast, bare tree line), darkened and tinted blue.

**Where it is built**: `Editor/BorderPostSceneBuilder.cs` (layout, booth, kiosk, barrier, watchtower), `Editor/PostDressing.cs` (birches, pylons, razor wire, hedgehogs, street lamps, grass), textures from `Tools/TextureGen/generate_post_textures.py` and `generate_vibe_textures.py`.

**Low-end devices**: `Core/DeviceQuality` picks a tier at startup (RAM and core count, or `-qualityTier low|medium|high`). Low: 30 FPS cap, render scale 0.7, no shadows, no post-processing, half rain. Medium: render scale 0.75, shadows to 25 m. High: render scale 0.85, shadows to 40 m. Render scale stays below 1 on every tier: switching URP to 1.0 at runtime left the Pixel 7 drawing into a portrait-width strip after the launch rotation (cause inside URP not identified; the clamp is a workaround). Cosmetic objects (light shafts, weeds, the kiosk light, the searchlight beam) carry `TierOptional` and switch off below Medium.

**Mobile rules for models**: CC0 Poly Haven only; 1K textures; Unity Mesh LOD generated on import; nothing over ~45K triangles unless it is a single hero prop seen close up (the radio). Trees, pylons, lamps, razor wire and grass are procedural meshes (birch about 300 triangles, pylon about 800).
