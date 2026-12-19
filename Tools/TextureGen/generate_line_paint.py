"""Worn stop-line paint mask for BorderCheck (original, procedural).

Writes ONE file, <out_dir>/T_LinePaintWorn.png, 1024x128 RGBA. It is mapped once over the top face of the stop-line
box (3.6 m x 0.35 m), so u runs along the line. RGB is grey, dirty road paint. Alpha is the wear mask for alpha clipping:
chipped, ragged long edges, bites where the paint is gone, extra wear in the two wheel tracks of the lane (the lane
centre is the middle of the line, tracks +-0.8 m of it) and pin-holes.

Run: python -I -X utf8 generate_line_paint.py <out_dir>   (normally Assets/_Project/Art/Textures/Generated)
"""
import os
import sys

import numpy as np
from PIL import Image

W, H = 1024, 128
LINE_LEN, LINE_W = 3.6, 0.35


def pnoise(rng, w, h, cx, cy, octaves=3, pers=0.5):
    """Value noise in [0, 1], not periodic; cx/cy = feature count at the first octave."""
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    ys0 = np.arange(h, dtype=np.float32) / h
    xs0 = np.arange(w, dtype=np.float32) / w
    for o in range(octaves):
        gx, gy = max(1, int(cx * 2 ** o)), max(1, int(cy * 2 ** o))
        g = rng.random((gy + 1, gx + 1)).astype(np.float32)
        ys, xs = ys0 * gy, xs0 * gx
        y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
        fy, fx = ys - y0, xs - x0
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        a = g[y0][:, x0] * (1 - fx)[None, :] + g[y0][:, x0 + 1] * fx[None, :]
        b = g[y0 + 1][:, x0] * (1 - fx)[None, :] + g[y0 + 1][:, x0 + 1] * fx[None, :]
        out += (a * (1 - fy)[:, None] + b * fy[:, None]) * amp
        tot += amp
        amp *= pers
    return out / tot


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def main(out_dir):
    rng = np.random.default_rng(1993)
    u = ((np.arange(W, dtype=np.float32) + 0.5) / W)[None, :]
    v = ((np.arange(H, dtype=np.float32) + 0.5) / H)[:, None]
    edge = np.minimum(v, 1.0 - v) * 2.0            # 0 on a long edge, 1 along the middle
    endd = np.minimum(u, 1.0 - u) * LINE_LEN        # metres from a short end

    # Ragged long edges: the paint is eaten back by a wandering amount.
    reach = 0.04 + 0.26 * pnoise(rng, W, 1, 9, 1, 3)[0][None, :]
    ragged = pnoise(rng, W, H, 40, 6, 4)
    health = smooth(edge - reach + (ragged - 0.5) * 0.6, 0.0, 0.30)

    # Chunks gone completely: low-frequency blobs plus ragged fringes.
    blobs = pnoise(rng, W, H, 11, 2, 3)
    health = np.minimum(health, 1.0 - smooth(blobs, 0.70, 0.78))

    # Wheel tracks (lane centre = middle of the line, tracks +-0.8 m of it) rub the paint thin.
    for tu in (0.5 - 0.8 / LINE_LEN, 0.5 + 0.8 / LINE_LEN):
        track = np.exp(-((u - tu) / 0.055) ** 2)
        rub = pnoise(rng, W, H, 30, 5, 3)
        health = np.minimum(health, 1.0 - smooth(track * (0.30 + rub) - 0.70, 0.0, 0.25))

    # Short ends crumble too.
    end_noise = pnoise(rng, W, H, 22, 4, 3)
    health = np.minimum(health, smooth(endd * 14.0 + (end_noise - 0.5) * 1.2, 0.0, 0.9))

    # Pin-holes and flecks.
    pins = smooth(pnoise(rng, W, H, 150, 20, 1), 0.86, 0.89)
    health = np.minimum(health, 1.0 - pins)

    alpha = smooth(health, 0.42, 0.58)

    # Grey, slightly warm road paint with dirt variation; lower where it is thin.
    base = np.array([0.66, 0.65, 0.62], np.float32)
    mott = pnoise(rng, W, H, 18, 3, 4)
    fine = pnoise(rng, W, H, 120, 16, 2)
    dirt = np.clip((0.55 - health) * 0.9 + (mott - 0.5) * 0.6, 0.0, 0.7)[..., None]
    grime = np.array([0.36, 0.33, 0.29], np.float32)
    rgb = base * (0.80 + 0.30 * fine[..., None])
    rgb = rgb * (1.0 - dirt) + grime * dirt

    rgba = np.dstack([np.clip(rgb, 0, 1), alpha])
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, "T_LinePaintWorn.png")
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)
    print("wrote", os.path.basename(path), W, "x", H, "opaque fraction", round(float((alpha > 0.5).mean()), 3))


if __name__ == "__main__":
    main(sys.argv[1])
