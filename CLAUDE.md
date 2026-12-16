# CLAUDE.md — BorderCheck Project Instructions

Read `AGENT_HANDOFF.md` and `docs/` before making any architectural or asset decisions.

## Core Rules
- **Engine:** Unity `6000.7.0f1` (Mobile 3D URP, C#). Never upgrade the Unity version without user approval (must match across 2 PCs).
- **Budget:** \$0. Only recommend/use free CC0/MIT/Unity Personal assets and tools.
- **Quality Bar:** Gritty Semi-Realistic Dusk Checkpoint. Never settle for flat default lighting or mismatched cartoon/realistic assets.
- **Code Location:** Put all project scripts under `Assets/_Project/Scripts/` using `BorderCheck.*` namespaces.
- **Platform:** Android first (Pixel 7 test device, 60 FPS target), iOS App Store later (keep everything cross-platform, no Android-only gameplay code).
- **Testing:** Encourage daily USB builds to the Pixel 7 after each milestone.
