# BorderCheck — Game Design & Full Game Model

## 1. Core Concept & Scope Philosophy
BorderCheck is a **3D mobile border-checkpoint inspection simulator** inspired by the proven mobile architecture of *Contraband Police Mobile* (2 scenes, spline-driven vehicles, fixed camera switching, procedural documents, UV contraband search, and idle/tycoon checkpoint upgrades)—with **zero open-world driving/shooting bloat**.

### Why This Architecture Wins for Solo + \$0 Dev
- **2 Scenes Total:** `Loading.unity` and `BorderPost.unity`.
- **No Rigidbody Car Physics:** Vehicles slide smoothly along waypoint paths (`VehiclePathMover`) and spin wheels.
- **No Free-Roam Character Movement:** Camera blends smoothly between fixed inspection anchors (`BoothOverview`, `DriverWindow`, `Hood`, `Trunk`, `CargoBay`) with subtle handheld breathing (`InspectionCameraRig`).
- **Procedural Infinite Replayability:** `NPCDataGenerator` generates unique combinations of drivers, vehicles, colors, plates, documents, deliberate typos/mismatches, and hidden contraband.
- **Zero Backend Server Cost:** Local JSON persistence (`SaveManager`) + Google Play Games / AdMob.

---

## 2. Core + Meta Game Loop

```text
1. Car Queue (spawn timer + daily limit)
     ↓
2. Car Pulls Up to Booth (VehiclePathMover + idle engine loop)
     ↓
3. Inspect Documents (Passport + Cargo Manifest + Live 3D Mugshot)
   vs. Daily Rules & Wanted Smuggler Clues
   (Optional: spend Auto-Check Energy for automated field verification)
     ↓
4. Switch Cameras -> Inspect Hood / Trunk / Cargo with UV Flashlight
   -> Open Stashes -> Confiscate Contraband with Knife / Crowbar (durability)
     ↓
5. Final Decision: Let In | Turn Back | Arrest
     ↓
6. InspectionResult (Bad / Good / Perfect) -> Money + XP + Leaderboard Score
     ↓
7. Warehouse & Prison -> Timed Transport Cash-Out
     ↓
8. Upgrades & Repairs (4 MVP Buildings + Tool Repairs/Upgrades + Daily Quests)
```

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
