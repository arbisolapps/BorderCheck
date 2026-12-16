# BorderCheck

High-polish 3D mobile border-inspection simulator built in **Unity 6 LTS (URP)** for Android (Google Play) and future iOS (App Store).

## 2-PC Development Setup
1. Install **Unity Hub** and the **exact same Unity 6 LTS (`6000.0.xxf1`)** Editor version with **Android Build Support** (OpenJDK + Android SDK & NDK Tools) on both PCs.
2. Clone this repo:
   ```bash
   git clone https://github.com/arbisolapps/BorderCheck.git
   ```
3. In Unity Hub, click **Add → Add project from disk** and select the `BorderCheck` folder.
4. Always `git pull` before opening Unity, and save/close Unity before `git push`.

## Planned Project Structure
```text
Assets/
  _Project/
    Scenes/           # Loading.unity, BorderPost.unity
    Scripts/
      Core/           # GameConfig, GameState, SaveData, SaveManager
      Inspection/     # NPCData, NPCDataGenerator, DocumentData, RegulationRule, InspectionController
      Vehicle/        # VehicleSplineRider, VehicleController, VehicleQueueController, VehicleCameraRig
      Contraband/     # ContrabandType, ContrabandItem, ContrabandSearcher
      Meta/           # BuildingSystem, ToolSystem, QuestSystem, WarehouseSystem
      UI/             # DocumentsView, ReportPanel, StampController, HUD
      Audio/          # AudioSystem, SFXLibrary, VehicleSounds
    Art/              # Models, Materials, Textures (1K-2K PBR), UI
    Audio/            # SFX, Ambience, Engine
    Prefabs/
    Data/             # ScriptableObjects & JSON configs
```

## 21-Day MVP Sprint Plan
- **Days 1–3**: Unity 6 URP setup, Pixel 7 USB build, dusk/fog border post scene, 1 car on Spline
- **Days 4–7**: Cinemachine cameras, procedural `NPCDataGenerator`, Passport/Cargo UI, live 3D mugshot, 6 rules, `Let In` / `Turn Back`
- **Days 8–12**: 4–5 cars with openable hood/trunk/cargo, UV flashlight, 4 contraband types, Knife/Crowbar durability, `Arrest`, SFX + haptics
- **Days 13–17**: Money/XP/Levels, Warehouse/Prison transport timer, 4 building upgrades, Daily Quests, Wanted Smugglers, local JSON save
- **Days 18–21**: 60s tutorial, AdMob (Rewarded + Interstitial), Pixel 7 60 FPS pass, Play Console Closed Testing
