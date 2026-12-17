# BorderCheck — Game Design & Full Game Model

## 1. Core Concept & Scope Philosophy
BorderCheck is a **3D mobile border-checkpoint inspection simulator** inspired by the proven mobile architecture of *Contraband Police Mobile* (2 scenes, spline-driven vehicles, fixed camera switching, procedural documents, UV contraband search, and idle/tycoon checkpoint upgrades)—with **zero open-world driving/shooting bloat**.

### Why This Architecture Wins for Solo + \$0 Dev
- **2 Scenes Total:** `Loading.unity` and `BorderPost.unity`.
- **No Rigidbody Car Physics:** Vehicles slide smoothly along waypoint paths (`VehiclePathMover`) and spin wheels.
- **Two-Barrier Checkpoint, Officer on Foot (decided 2026-12-17):** The player is the inspection officer, never a clerk in the booth. Cars queue at a closed entry barrier, the officer lifts it at its lever, inspects the car at the stop beside the island, then lifts the exit barrier at its lever, waves the car into the pit side bay, or turns it back. The guard booth stands on the verge beside the entry barrier. The customs office, impound and detention block sit inside the control zone between the barriers, and the border fence with its gate crosses the road just past the exit barrier. Why: two physical actions per car instead of watching, the pit bay lets the officer juggle two cars, and the fence line makes the post read as a border rather than a toll gate.
- **Tap-to-Walk, No Joystick (decided 2026-12-17, replaces "no free-roam"):** The player walks the post in first person by tapping a destination: a glowing walk point (booth, barrier lever, car sides, kiosk, impound lot, holding cell) or the ground nearby. The camera glides there at walking pace with head-bob; a one-finger drag looks around (clamped). No virtual joystick ever covers the screen. Close inspection work (documents, hood, trunk, cargo, UV torch) still snaps to fixed anchors (`DriverWindow`, `Hood`, `Trunk`, `CargoBay`) with subtle handheld breathing (`InspectionCameraRig`), so precise touches never fight movement. Why: Contraband Police Mobile's top complaint is "stuck in one place"; the joystick sims' top control complaint is clunky, over-sensitive movement (see `docs/MARKET_RESEARCH.md`).
- **Procedural Infinite Replayability:** `NPCDataGenerator` generates unique combinations of drivers, vehicles, colors, plates, documents, deliberate typos/mismatches, and hidden contraband.
- **Zero Backend Server Cost:** Local JSON persistence (`SaveManager`) + Google Play Games / AdMob.

---

## 2. Core + Meta Game Loop

```text
1. Car Queue: up to 5 cars wait in view at the closed entry barrier (spawn timer + daily limit)
     ↓
2. Officer walks to the entry lever and lifts it; the head car drives to the inspection stop
   beside the island while the queue creeps forward (VehiclePathMover + idle engine loop)
     ↓
3. Inspect Documents (Passport + Cargo Manifest + Live 3D Mugshot)
   vs. Daily Rules & Wanted Smuggler Clues
   (Optional: spend Auto-Check Energy for automated field verification)
     ↓
4. Switch Cameras -> Inspect Hood / Trunk / Cargo with UV Flashlight
   -> Open Stashes -> Confiscate Contraband with Knife / Crowbar (durability)
     ↓
5. Final Decision: Let In (officer lifts the exit barrier) | Wave Aside to the pit bay
   (frees the stop for the next car; the pit car is finished later) | Turn Back (U-turn round
   the island, out by the outbound lane) | Arrest
     ↓
6. InspectionResult (Bad / Good / Perfect) -> Money + XP + Leaderboard Score
     ↓
7. Warehouse & Prison -> Timed Transport Cash-Out
     ↓
8. Upgrades & Repairs (4 MVP Buildings + Tool Repairs/Upgrades + Daily Quests)
```

### Signature Features (Setting-Specific, decided 2026-12-16)
These tie the core loop to the early-1990s post-Soviet setting and are part of v1.0.

1. **Booth Radio Bulletins (wanted smugglers):** Wanted-smuggler clues arrive as crackling broadcasts on the booth's cassette radio ("...male, about forty, plate ending 7-3..."), shown as a short subtitle and kept in a radio log the player can replay. Replaces a plain "wanted list" screen. Audio: static burst + voice-style bleeps (no voice acting needed for v1.0).
2. **Mud Tracks Clue:** Some vehicles arrive with mud-caked tyres and lower panels, meaning they used the forest smuggler's track instead of the main road. Mud is a *soft* clue: it raises the chance of contraband (tunable in `GameConfig`) but is never proof on its own, so honest farmers sometimes have muddy cars too. Visual: mud decal/material layer on the vehicle; on the road, mud tyre tracks lead in from the side track.
3. **Daily Decree:** Each shift's rules arrive as a typed government decree pinned to the booth desk (new state seal, stamped date, 1–3 rules), opened from the desk at shift start and re-readable anytime. Fits the "new country changes its laws daily" story and replaces a plain rules list. The decree is the tutorial vehicle too: day 1 has one simple rule.

---

## 3. Content Scope: v1.0 MVP vs. v1.1

### v1.0 MVP (21-Day Sprint)
- **1 Border Post Scene** (gritty dusk/fog checkpoint)
- **4–5 Vehicles** × 6 paint colors + randomized license plates (Sedan, Pickup, Van, Truck)
- **2 Documents:** Passport + Cargo Manifest (10 checkable fields: Name, BirthDate, Country, ExpirationDate, PassportNumber, EntryReason, RegistrationNumber, VehicleModel, CargoList, Stamp)
- **4 Contraband Types:** `Cash`, `Alcohol`, `Tobacco`, `Drugs`
- **2 Inspection Tools:** `Knife` + `Crowbar` (durability + repair timer/cost)
- **6+ Rotating Daily Rules** (expired passport, mismatched plate, misspelled name, banned entry reason, weight/cargo limit, wanted smuggler)
- **5 Wanted-Smuggler Clue Types:** Age, Name, Surname, Partial Plate, Partial Passport #
- **4 Core Building Upgrades:** Queue Capacity, Contraband Storage, Prison Slots, Inspection Payout
- **Auto-Check Energy Bar:** Optional convenience shortcut (never hard-locks playing)
- **Daily Quests + Career Milestones**
- **Language:** English-only at v1.0 launch

### Deferred to v1.1 (Post-Launch)
- Extra vehicles (8+ total), 3rd tool (`Axe`), 17-language Unity Localization
- IAP packs (`WelcomePack`, `StarterPack`, `NoAds`, `VIP` subscription)
- Dynamic day/night/rain weather cycle
- iOS App Store port (via macOS/Xcode build from same Unity project)

---

## 4. Economy & Monetization Blueprint

### Currencies
- **Money** (soft currency): Earned from inspections, confiscated contraband transport, prisoner transport, quests. Spent on building upgrades, tool repairs/upgrades.
- **Premium** (hard currency): Earned from level-ups & rewarded ads. Spent on skipping timers / refilling Auto-Check energy.
- **XP**: Drives Player Levels (`LevelData`), unlocking upgrades & granting currency bonuses.

### AdMob Placements (v1.0)
- **Rewarded Ads (Voluntary, High-Intent):**
  1. Speed up incoming car queue
  2. Refill Auto-Check Energy
  3. Speed up Warehouse/Prison Transport or Tool Repair
  4. 2× Inspection Cash bonus on Perfect runs
- **Interstitial Ads:** Paced every N inspections (never during tutorial or mid-inspection).
