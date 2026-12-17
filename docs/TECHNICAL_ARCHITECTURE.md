# BorderCheck — Technical Architecture

## 1. Folder Structure
```text
Assets/
  _Project/
    Scenes/
      Loading.unity              # Bootstrap + splash + async load
      BorderPost.unity           # Main checkpoint gameplay scene
    Scripts/
      Core/
        GameConfig.cs            # [DONE] ScriptableObject balancing & tuning
        SaveManager.cs           # [DONE] SaveData + JSON persistence
      Inspection/
        InspectionTypes.cs       # [DONE] Enums, DocumentField, NPCData, InspectionResult
        NPCDataGenerator.cs      # [DONE] Procedural NPC, document typo & contraband generator
        InspectionController.cs  # [DONE] Orchestrates inspection lifecycle & scoring
      Vehicle/
        VehiclePathMover.cs      # [DONE] Smooth waypoint movement + wheel spin
        InspectionCameraRig.cs   # [DONE] Damped camera preset transitions + handheld bob
        VehicleQueueController.cs# [DONE - M1] Visible queue of slots, entry/exit barriers, pit side bay, turn-back U-turn, demo loop
        VehicleAppearance.cs     # [DONE - M1] Random faded paint + mud-layer clue
        VehicleController.cs     # [TODO - M2] Ties VehiclePathMover + Stashes + LicensePlate + Driver
      Player/                    # Tap-to-walk (decided 2026-12-17, no joystick)
        WalkPoint.cs             # [TODO - M2] Named spot (Booth, BarrierLever, CarDriverSide, CarRear, Kiosk, Impound, Cell): stand position, default look target, neighbours, optional inspection preset to enter on arrival
        WalkGraph.cs             # [TODO - M2] Holds WalkPoints; shortest path over neighbours (BFS). No NavMesh package needed
        TapToWalkController.cs   # [TODO - M2] Tap (not drag) raycasts a WalkPoint or the ground (snaps to nearest point); glides the camera along the path at ~2.2 m/s, eye height 1.7 m, light head-bob; interruptible by a new tap
        LookDragInput.cs         # [TODO - M2] One-finger drag = look (yaw +/-70, pitch +/-35 around the point's default look); Input System touch
        CameraModeDirector.cs    # [TODO - M2] Switches between Walk mode (TapToWalkController drives the camera) and Inspect mode (InspectionCameraRig anchors); hides walk-point markers while inspecting
      Contraband/
        ContrabandStash.cs       # [DONE] Clickable openable Hood/Trunk/Cargo + UV mark
        ContrabandSearcher.cs    # [TODO - M3] Raycast tap handler + UV flashlight + Tool usage
      Meta/
        UpgradeSystem.cs         # [TODO - M4] 4 core building upgrades
        WarehouseSystem.cs       # [TODO - M4] Contraband/prisoner storage + transport timer
        QuestSystem.cs           # [TODO - M4] Daily quests & career milestones
      UI/
        DocumentsView.cs         # [TODO - M2] Tactile passport/cargo desk UI + stamp slam
        ReportPanel.cs           # [TODO - M2] Player checklist & decision buttons
        InspectionResultView.cs  # [TODO - M2] Bad/Good/Perfect summary & payout animation
        HudController.cs         # [TODO - M2] Money, XP, Energy, Camera switcher bar
      Audio/
        AudioSystem.cs           # [TODO - M3] Pooled SFX + ambience + engine pitch loop
    Art/
      Models/
      Materials/
      Textures/
      UI/
    Audio/
    Prefabs/
    Data/
```

---

## 2. Target `BorderPost.unity` Scene Hierarchy
```text
BorderPost
├── --- MANAGERS ---
│   ├── SaveManager (SaveManager)
│   ├── InspectionController (InspectionController, NPCDataGenerator)
│   ├── VehicleQueueController (VehicleQueueController)
│   └── AudioSystem (AudioSystem)
├── --- LIGHTING & ATMOSPHERE ---
│   ├── DirectionalLight_MoonDusk
│   ├── GlobalVolume (ACES, Bloom, Vignette)
│   ├── BoothFloodlight_Spot (Warm Amber)
│   └── Fog / Skybox (Poly Haven Dusk HDRI)
├── --- ENVIRONMENT ---
│   ├── Road_WetAsphalt
│   ├── CheckpointBooth_Concrete
│   ├── EntryBarrier / ExitBarrier (BarrierArm, pivot for open/close animation)
│   └── Props_CratesBarrelsFences
├── --- PATHS & CAMERAS ---
│   ├── Waypoint_Spawn, Waypoints_QueueSlots (5), Waypoints_Enter, _LetIn, _ToPit, _PitExit, _Depart, _TurnBack
│   ├── Waypoints_LetIn (P0_PastGate -> P1_Despawn)
│   ├── Waypoints_TurnBack (P0_Reverse -> P1_UTurn -> P2_Despawn)
│   ├── MainCamera (InspectionCameraRig, TapToWalkController, LookDragInput, CameraModeDirector)
│   ├── WalkGraph (WalkPoints: Booth, BarrierLever, CarDriverSide, CarRear, CarPassengerSide, Kiosk, Impound, Cell)
│   └── CameraAnchors (PostOverview, DriverWindow, Hood, Trunk, CargoBay)
└── --- UI CANVAS (Scale With Screen Size: 1080x1920 or 1920x1080) ---
    ├── HUD_TopBar (Money, XP, Energy, Day)
    ├── CameraSwitchBar (Booth | Window | Hood | Trunk | UV)
    ├── DocumentsView (Passport + Cargo Manifest + Live Mugshot)
    ├── DecisionBar (Let In | Turn Back | Arrest)
    └── InspectionResultView
```

---

## 3. Performance & Mobile Guardrails (Pixel 7 & Low-End Android)
- Target **60 FPS** (`Application.targetFrameRate = 60`).
- Texture max size **1024** (2048 only for hero UI atlases / HDRI).
- Static batching / baked lightmaps on all checkpoint buildings & props.
- Single dynamic shadow caster; disable shadows on small debris/crates.
- Keep all scripts cleanly decoupled via C# `event Action<...>` so UI, audio, haptics, and analytics subscribe without tight coupling.
