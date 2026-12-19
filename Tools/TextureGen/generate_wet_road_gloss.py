"""Wet-road gloss maps for BorderCheck.

The road layouts (T_RoadMacro_A/B/C.png) keep their smoothness in alpha: dusty edges low, worn wheel tracks and
sealed cracks higher, puddles near a mirror. In the rain the whole road is wet, so the wet twin of each road material
needs more gloss everywhere, but it must keep the layout's pattern: the puddles go to a mirror, everything else to a wet sheen a little below it.

For each layout this writes T_RoadMacro_<v>_WetGloss.png, a URP Lit metallic/smoothness map (R = metallic 0,
A = remapped smoothness) at half the layout's size; the weather scales it by the material's smoothness value
(1 in rain, lower in drizzle).

Run: python -I -X utf8 generate_wet_road_gloss.py <road texture dir>
"""
import os
import sys

import numpy as np
from PIL import Image


def smoothstep(x, a, b):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def wet_gloss(dry):
    """Dry smoothness (0..1) to wet smoothness: 0.62-0.74 by how worn the surface is (the old constant 0.72 read
    well as wet road under headlights), puddles up to 0.95."""
    satin = 0.62 + 0.12 * np.clip(dry / 0.72, 0.0, 1.0)
    return satin + (0.95 - satin) * smoothstep(dry, 0.8, 0.93)


def main():
    root = sys.argv[1]
    for v in ("A", "B", "C"):
        src = Image.open(os.path.join(root, f"T_RoadMacro_{v}.png")).convert("RGBA")
        half = src.resize((src.width // 2, src.height // 2), Image.LANCZOS)
        dry = np.asarray(half, dtype=np.float32)[..., 3] / 255.0
        wet = wet_gloss(dry)
        out = np.zeros(dry.shape + (4,), dtype=np.uint8)
        out[..., 3] = (wet * 255.0 + 0.5).astype(np.uint8)
        Image.fromarray(out, "RGBA").save(os.path.join(root, f"T_RoadMacro_{v}_WetGloss.png"))
        print(v, half.size, "dry mean", round(float(dry.mean()), 2), "wet mean", round(float(wet.mean()), 2),
              "mirror share", round(float((wet > 0.85).mean()), 3))


if __name__ == "__main__":
    main()
