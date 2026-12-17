# BorderCheck — Agent Handoff & Context Briefing

> **Read this file first** when continuing **BorderCheck** on another PC or in a new agent session. Everything decided so far is documented here and in `docs/`.

---

## 1. Project Identity & Constraints

| Item | Finalized Decision |
|---|---|
| **Project Name** | `BorderCheck` |
| **GitHub Repo** | `https://github.com/arbisolapps/BorderCheck.git` (branch: `main`) |
| **Git Author** | `itsaqeeldev <aqeelabbas34@gmail.com>` (collaborator with write access) |
| **Engine & Version** | **Unity `6000.7.0f1` (URP 3D, C#)** — **MUST match exact version on both PCs** |
| **Target Platforms** | Android (Google Play first, tested on Pixel 7 `panther`) → iOS App Store later from same codebase |
| **Cash Budget** | **\$0** (User already has Google Play Console, Claude, Gemini, Git, and Android testing device) |
| **Time Commitment** | **8–12 hours/day** (Target: **21-day sprint** to polished Play Store Closed Testing MVP) |
| **Setting (decided 2026-12-16)** | **Early-1990s post-Soviet border post**: crumbling ex-Soviet checkpoint of a brand-new fictional country, dusk after rain, mixed Soviet/Western traffic, 90s smuggling boom. Deliberately the *collapse* era, not the 1980s regime of the reference game. Replaces the earlier alpine "Kessel Pass" idea. Full spec in `docs/ASSET_KIT_AND_VISUAL_BIBLE.md` §1. |
| **Quality Bar** | **High visual polish required** — user explicitly rejected "vibe-coded" / cheap low-poly looks. Use cohesive gritty semi-realistic dusk lighting, real 1K–2K CC0 PBR materials, tactile desk UI, and strong audio/haptic game feel. |
| **3D Workflow** | Prefer free cars/props that **already have separate doors/hood/trunk/wheels** so Blender UI isn't needed. Use Python (`trimesh` / headless Blender script) for simple scale/pivot fixes if ever required. |

---

## 2. Second PC Setup Checklist (Ryzen 5 7320U, 16 GB RAM)

Follow these exact steps on the laptop before opening the project:
1. Install **Unity Hub** (`winget install --id Unity.UnityHub -e --accept-source-agreements --accept-package-agreements`).
2. Sign in to Unity Hub with the user's free **Unity Personal** account.
3. Install **exact Editor version `6000.7.0f1`** with **Android Build Support** (check **OpenJDK** + **Android SDK & NDK Tools**).
4. Clone the repo:
   ```bash
   git clone https://github.com/arbisolapps/BorderCheck.git
   ```
5. In Unity Hub → **Projects → Add → Add project from disk** → select `BorderCheck`.
6. **Laptop Performance Tips (16 GB RAM / Radeon 610M):**
   - Use `Assets/Settings/Mobile_RPAsset.asset` as the active URP asset for fast preview and accurate Pixel 7 performance.
   - Keep lightmap baking resolution at `512–1024`.
   - Close heavy browser tabs during Android Gradle builds.
7. **2-PC Git Discipline:**
   - Always `git pull` before opening Unity.
   - Always save scenes and close Unity (or ensure `.meta` files are flushed) before `git push`.
   - **One-time fix (2026-12-16):** script `.meta` files were first committed on 2026-12-16. If Unity was opened on the laptop before that, close Unity there, delete the local untracked `Assets/_Project/**/*.meta` files, then `git pull`. Otherwise each PC keeps different script GUIDs and scenes show "Missing script".
   - Unity 6.7 may auto-add AI packages (`com.unity.ai.assistant`, `com.unity.ai.inference`) on first open. They are not used by BorderCheck: remove them from `Packages/manifest.json` before committing.

---

## 3. What Is Already Built & Pushed

- **Unity `6000.7.0f1` URP project** bootstrapped from `com.unity.template.urp-blank-17.3.2.tgz` (`Assets/`, `Packages/`, `ProjectSettings/`).
- **Repo hygiene**: Unity `.gitignore`, `.gitattributes`, `README.md`.
- **7 Milestone 1 Core C# Scripts** (zero external package dependencies, compile cleanly on first open):
  - `Assets/_Project/Scripts/Core/GameConfig.cs`
  - `Assets/_Project/Scripts/Core/SaveManager.cs` (includes `SaveData`)
  - `Assets/_Project/Scripts/Inspection/InspectionTypes.cs`
  - `Assets/_Project/Scripts/Inspection/NPCDataGenerator.cs`
  - `Assets/_Project/Scripts/Inspection/InspectionController.cs`
  - `Assets/_Project/Scripts/Vehicle/VehiclePathMover.cs`
  - `Assets/_Project/Scripts/Vehicle/InspectionCameraRig.cs`
  - `Assets/_Project/Scripts/Contraband/ContrabandStash.cs`

---

## 4. Immediate Next Steps for the Next Agent

1. **Verify Unity `6000.7.0f1` + Android Build Support** on the active PC, open `BorderCheck`, and verify zero console compile errors.
2. **Import User's Free Asset Store Packs** (Window → Package Manager → My Assets): `DOTween (HOTween v2)`, `Free-FlashLight`, `Yughues Free Concrete Materials`, plus the user's chosen free vehicle/prop/character packs.
3. **Download Direct CC0 Assets** into `Assets/_Project/Art/` & `Assets/_Project/Audio/`:
   - `ambientCG.com` 1K Wet Asphalt, Weathered Concrete, Rusted Metal
   - `polyhaven.com` 2K Dusk/Overcast HDRI skybox
   - `fonts.google.com` `Courier Prime` (passports) + `Barlow Condensed` (HUD)
   - `freesound.org` (CC0) stamp thud, paper flip, metallic latch, rain/wind ambience, car idle loop
4. **Milestone 1 `BorderPost.unity` — greybox done (2026-12-16):**
   - The scene is generated, never hand-edited: menu **BorderCheck → Build BorderPost Scene (Milestone 1)** (`Assets/_Project/Editor/BorderPostSceneBuilder.cs`). Re-run it after changing the builder; it overwrites the scene, materials, volume profile and `PlaceholderCar.prefab`.
   - Contents: dusk HDRI sky, exp² fog, ACES/Bloom/Vignette/colour grade, amber floodlights with fake light shafts, wet asphalt with puddles, mud tyre tracks from the smuggler track, booth with half-painted-over emblem, new-state flag, bilingual sign (Cyrillic stencil on the back), power lines, leaning concrete fence, pine line, watchtower, barrier (`BarrierArm`), placeholder car with random paint and 30% mud (`VehicleAppearance`).
   - `Milestone1Showcase` runs the automatic tour (lift entry, window, hood, trunk, let in or pit) only when launched with `-showcase` or `-view`; without them the officer walks the post. `FpsOverlay` stays for device checks.
   - Device build: menu **BorderCheck → Build and Run on Android Device** (`AndroidDevBuild.cs`, IL2CPP ARM64, package `com.arbisolapps.bordercheck`). The Pixel 7 connects over wireless ADB.
   - Built-in modules **Particle System** and **Audio** were disabled in the template and are now enabled in `Packages/manifest.json` (user approved 2026-12-16).
   - Look pass (2026-12-17): inspection post v2 per `docs/ASSET_KIT_AND_VISUAL_BIBLE.md` §7 — canopy over both lanes with the painted-over CUSTOMS fascia and fluorescent tubes, approach chicane, speed bump, STOP disc, kiosk with roller shutter, chain-link impound, watchtower searchlight (`SearchlightSweep`), furnished booth interior. 21 CC0 Poly Haven models live in `Art/Models/PolyHaven/<id>/` (FBX 1K + `Textures/` with diff, nor_gl and packed `_ms_` maps); `Editor/PolyHavenProps.cs` configures their import (Mesh LODs on) and remaps their materials. Sign, hazard and fence textures come from `Tools/TextureGen/generate_post_textures.py` (Pillow + Bahnschrift, fixed seed).
   - Concept-art pass (2026-12-17): canopy removed; post rebuilt to the approved concept render per `docs/ASSET_KIT_AND_VISUAL_BIBLE.md` §7 (v3). Procedural dressing in `Editor/PostDressing.cs`; textures from `Tools/TextureGen/generate_vibe_textures.py`. Low-end support: `Core/DeviceQuality` + `TierOptional` (see §7). Review shots: BorderCheck > Capture Review Shots, `08_concept_angle` matches the concept. Not yet measured on the Pixel (wireless adb was down).
   - Review renders: menu **BorderCheck/Capture Review Shots** writes 7 fixed 20:9 shots to `Builds/Shots/` (git-ignored); **BorderCheck/Log Prop Bounds** lists where every Poly Haven prop actually landed.
   - Gotchas: never overwrite a Poly Haven model's root scale (centimetre FBX files carry x100 there). `desk_lamp_arm_01` was dropped: its rig has nested scales that throw a part 15 m into the sky. Moving parts (barrier arm, searchlight) must not be static or Android static batching bakes them in place.
   - Next for M1: swap the placeholder car for the shortlisted models (needs the user's Sketchfab downloads).
5. **Controls decision (2026-12-17):** tap-to-walk between walk points + fixed close-up inspection cameras; never a virtual joystick. Spec in `docs/GAME_DESIGN_AND_MODEL.md` §1 and `docs/TECHNICAL_ARCHITECTURE.md` (`Player/`). Evidence in `docs/MARKET_RESEARCH.md`. Adds roughly a week to Milestone 2 (estimate).
6. **Build Milestone 2 (Days 4–7):**
   - Tap-to-walk: `WalkPoint`, `WalkGraph`, `TapToWalkController`, `LookDragInput`, `CameraModeDirector`, `OfficerActions`, `UI/ActionBarView` — done 2026-12-17 and played through on the Pixel (walk, re-tap, look, both barriers, pit, turn back, bonnet and boot lids, cargo close-up).
   - Tactile Passport + Cargo Manifest UI (`DocumentsView`), live 3D mugshot (`RenderTexture`), stamp slam + checklist (`ReportPanel`), 6 rules, `Let In` / `Turn Back` / `Arrest` wired to `InspectionController`.

---

## 5. Additional Reference Docs in This Repo
- `docs/GAME_DESIGN_AND_MODEL.md` — Full core loop, meta loop, economy, retention, and monetization blueprint.
- `docs/ASSET_KIT_AND_VISUAL_BIBLE.md` — Art direction, lighting recipe, and verified \$0 asset links.
- `docs/TECHNICAL_ARCHITECTURE.md` — C# architecture, namespaces, scene hierarchy, and Milestone 2–5 script plan.
