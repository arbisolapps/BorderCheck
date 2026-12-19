"""Tileable cloud deck for BorderCheck's sky dome (visual pass D5; all original, no downloads).

Writes into the output directory given as the first argument:
  T_CloudDeck.png   1024x1024 RGB, linear data (import with sRGB off), tiles seamlessly in both directions
    R  large cloud masses: the coarse, slow layer (and the only layer on Low-tier phones)
    G  finer broken wisps: the second, faster layer, which erodes and breaks up the first
    B  a soft blur of R: spare, for a cheap thickness term if one is ever needed

Each octave is random noise on a small periodic grid, upsampled from a 3x3 tiling and cropped to the middle tile, so
the result wraps exactly. Fixed seed, so re-runs are byte-identical. Needs Pillow and numpy.
Run: python -I -X utf8 generate_sky_clouds.py <out_dir>
Copy only T_CloudDeck.png into Assets/_Project/Art/Sky/ (re-running other generators drifts unrelated textures).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

SIZE = 1024
rng = np.random.default_rng(51993)


def periodic_octave(cells):
    """Smooth random field with `cells` grid cells across the tile; wraps exactly at the tile edge."""
    grid = rng.random((cells, cells)).astype(np.float32)
    tiled = np.tile(grid, (3, 3))
    big = np.asarray(Image.fromarray(tiled, "F").resize((SIZE * 3, SIZE * 3), Image.BICUBIC), np.float32)
    return big[SIZE:SIZE * 2, SIZE:SIZE * 2]


def fbm(cells_list, gain=0.5, warp=None):
    total = np.zeros((SIZE, SIZE), np.float32)
    amp, norm = 1.0, 0.0
    for cells in cells_list:
        octave = periodic_octave(cells)
        if warp is not None:
            octave = np.roll(octave, warp, axis=(0, 1))
        total += octave * amp
        norm += amp
        amp *= gain
    return total / norm


def stretch(a, lo=1.0, hi=99.0):
    """Percentile stretch to 0..1, so the coverage threshold in the shader means the same share of sky."""
    p0, p1 = np.percentile(a, [lo, hi])
    return np.clip((a - p0) / (p1 - p0), 0.0, 1.0)


def wrap_seam_error(a):
    """Largest jump across the tile seam and the largest jump inside the tile (both directions). A seam that tiles
    is no rougher than the inside; the margin allows for the seam row happening to hold the steepest step."""
    inner = max(np.abs(np.diff(a, axis=0)).max(), np.abs(np.diff(a, axis=1)).max())
    seam = max(np.abs(a[0] - a[-1]).max(), np.abs(a[:, 0] - a[:, -1]).max())
    return seam, inner


def main(out):
    # R: coarse masses. Low cell counts give a few big clouds per tile; the dome shows about two tiles across the sky.
    # Plain fBm, not billowed: billowing turned the masses into an overcast sheet with holes and white veins. The
    # shader's coverage threshold cuts the masses out of this field, so it only needs an even spread round 0.5.
    masses = fbm([4, 8, 16, 32, 64, 128], gain=0.55)
    detail = fbm([16, 32, 64], gain=0.5)
    r = stretch(0.8 * stretch(masses) + 0.2 * detail)

    # G: finer wisps, ridged so they read as torn streaks rather than blobs.
    wisps = fbm([12, 24, 48, 96, 192], gain=0.55)
    ridged = 1.0 - np.abs(wisps * 2.0 - 1.0)
    g = stretch(ridged ** 1.6)

    # A plain blur does not wrap: blur a 3x3 tiling and keep the middle, so B stays seamless too.
    tiled = Image.fromarray(np.tile((r * 255).astype(np.uint8), (3, 3))).filter(ImageFilter.GaussianBlur(10))
    b = np.asarray(tiled, np.float32)[SIZE:SIZE * 2, SIZE:SIZE * 2] / 255.0

    for name, ch in (("R", r), ("G", g), ("B", b)):
        seam, inner = wrap_seam_error(ch)
        if seam > inner * 1.25:
            raise SystemExit(f"{name} does not tile: seam step {seam:.3f} > largest inner step {inner:.3f}")
        print(f"{name}: mean {ch.mean():.3f}, seam step {seam:.3f}, largest inner step {inner:.3f}")

    rgb = np.dstack([r, g, b])
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, "T_CloudDeck.png")
    Image.fromarray((rgb * 255 + 0.5).astype(np.uint8), "RGB").save(path, optimize=True)
    print("wrote", path)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("usage: python -I -X utf8 generate_sky_clouds.py <out_dir>")
    main(sys.argv[1])
