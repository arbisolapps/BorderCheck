# BorderCheck — Asset Kit & Visual Bible (\$0 Budget)

## 1. Visual Direction (Locked In)
**Gritty Semi-Realistic Dusk Checkpoint**
- **Palette:** Cool blue-grey evening fog (`#1D2836`), dark wet asphalt, weathered Soviet/Eastern-European concrete, warm amber checkpoint floodlights (`#FFAE52`), crisp white/warm-yellow car headlights, red/white striped barrier arm, and high-contrast neon-purple **UV flashlight** (`#8A2BE2`).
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

### Verified Live Direct Links (200 OK)
- **DOTween (HOTween v2):** https://assetstore.unity.com/packages/tools/animation/dotween-hotween-v2-27676
- **Free-FlashLight:** https://assetstore.unity.com/packages/3d/props/electronics/free-flashlight-292150
- **Yughues Free Concrete Materials:** https://assetstore.unity.com/packages/2d/textures-materials/concrete/yughues-free-concrete-materials-10731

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
