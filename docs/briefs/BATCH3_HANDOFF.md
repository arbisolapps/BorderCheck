# Batch 3 handoff: sky and depth (D5, D6, D8)

Branch `claude/visual-pass-batch3-841365`, cut from `visual-pass` at `6e4f126`. Plan: `docs/PLAN_VISUAL_PASS.md` (batch 3), brief: `docs/briefs/VISUAL_PASS_WORKER_HANDOFF.md` (batch 3).

**Now:** D5 cloud layer written; next D6 ambient occlusion.

**Written in write-only mode.** Batch 2 was being built in parallel in the main checkout, which held the only Unity editor and the Pixel. Nothing here has been compiled, imported or run in Unity. The cloud texture generator was run (Python only).

## What changed, per commit

1. **Cloud texture (D5).** `Tools/TextureGen/generate_sky_clouds.py` writes `T_CloudDeck.png` (1024, RGB, linear data, tiles both ways, fixed seed). Only that PNG is copied to `Assets/_Project/Art/Sky/`. It sits outside `Art/Textures/` on purpose: `ConfigureTextureImports` would otherwise force it to Clamp and sRGB on every rebuild. R: big cloud masses (median 0.48). G: finer torn wisps. B: soft blur of R (spare). The script checks that each channel tiles.

2. **Cloud dome (D5).**
   - `Shaders/CloudDome.shader` (`BorderCheck/CloudDome`): unlit, alpha blended, `Queue = Transparent-400` (after the skybox, before rain sheets and glass), no depth write, `Cull Off`. A unit hemisphere scaled to `_Radius` (200 m) and centred on `_WorldSpaceCameraPos` in the vertex shader, so it follows every camera (review camera and reflection probes included) with no script. Everything nearer than 200 m hides it. Two layers from one texture: R masses (slow), G wisps (faster, a different direction) eroding R. `_Cover` moves the threshold; above 0.85 the sky closes completely. Thick cloud darkens towards `_ShadeColor`, so a closed rain sky still shows shape. Thin cloud towards the sun picks up `_MainLightColor`. The lower edge lerps to `unity_FogColor`, then fades out by elevation 0-8 degrees, so the skybox's haze takes the horizon. Scene fog is not applied to it.
   - `Scripts/World/CloudDome.cs`: the per-mood cloud table (`LookFor`, starting values, colours gamma) and `Apply(mood, overcast, goldenSunVariant)`. Overcast (0 dry, 0.6 drizzle, 1 rain) closes the sky fully from 0.6, darkens the clouds and speeds them up 1.6x. Values go through a `MaterialPropertyBlock`, never the material asset. Low tier: `_LayerTwo = 0`, one texture sample.
   - `ShiftAtmosphereController`: new field `cloudDome`; `ApplyWeatherLight` calls `cloudDome.Apply` with the **raw** overcast in every mood (the sky closes in Dusk drizzle and NightStorm rain too; their light stays as approved). Lightning sets a flash on the clouds in step with the sun (2.2, 0.6, 1.6, 0).
   - `Editor/SkyDome.cs`: builds the `CloudDome` object under `--- LIGHTING & ATMOSPHERE ---`, with static flags cleared, shadows, probes and motion vectors off, `TierOptional` at **Low** (see questions), the material `Art/Materials/M_CloudDome.mat`, mesh `Art/Meshes/M_SkyDome.asset` (written only when missing; delete it to rebuild the shape; bounds 2000 m so it is never culled), and the texture import (sRGB off, Repeat, mipmaps, bilinear, 1024, Android ASTC 6x6, only written when different).
   - `BorderPostSceneBuilder.Build`: one line after `BuildShiftAtmosphere`: `SkyDome.Build(lighting.transform, ...)`.

## Not sure of (cannot compile here)

- `MaterialPropertyBlock.SetColor` converting gamma colours to linear in a linear project (the rain-sheet tint already relies on it). If the clouds look washed out, that is the first suspect.
- The switch-expression arm `ShiftMood.GoldenHour when goldenSunVariant` (C# 9 pattern with a guard) in `CloudDome.LookFor`.
- `_MainLightPosition` and `_MainLightColor` being set for a transparent unlit pass in the review-shot camera's `cam.Render()` and in realtime reflection probe renders. They are declared through `Core.hlsl` (checked in the URP 17.7 package source).
- Realtime road probes are `OnAwake`: they may capture the dome before the first `Apply` (shader defaults) and never refresh with the weather. Check a wet farroad picture for a cloud reflection that does not match the sky.
- `UNITY_BRANCH` on a uniform float (`_LayerTwo`) compiling to a real branch on GLES3 and Vulkan; at worst both samples run on Low.

## What the fixer must run and capture

## Questions for the owner
