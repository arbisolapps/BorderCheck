# Batch 3 handoff: sky and depth (D5, D6, D8)

Branch `claude/visual-pass-batch3-841365`, cut from `visual-pass` at `6e4f126`. Plan: `docs/PLAN_VISUAL_PASS.md` (batch 3), brief: `docs/briefs/VISUAL_PASS_WORKER_HANDOFF.md` (batch 3).

**Now:** D5 cloud texture committed; next the cloud dome shader, runtime driver and builder hook.

**Written in write-only mode.** Batch 2 was being built in parallel in the main checkout, which held the only Unity editor and the Pixel. Nothing here has been compiled, imported or run in Unity. The cloud texture generator was run (Python only).

## What changed, per commit

1. **Cloud texture (D5).** `Tools/TextureGen/generate_sky_clouds.py` writes `T_CloudDeck.png` (1024, RGB, linear data, tiles both ways, fixed seed). Only that PNG is copied to `Assets/_Project/Art/Sky/`. It sits outside `Art/Textures/` on purpose: `ConfigureTextureImports` would otherwise force it to Clamp and sRGB on every rebuild. R: big cloud masses (median 0.48). G: finer torn wisps. B: soft blur of R (spare). The script checks that each channel tiles.

## Not sure of (cannot compile here)

## What the fixer must run and capture

## Questions for the owner
