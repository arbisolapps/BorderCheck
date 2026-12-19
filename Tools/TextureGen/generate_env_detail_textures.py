"""Procedural dirt/wear textures for the environment pass (all original, no downloads).

Writes into <out_dir> (normally Assets/_Project/Art/Textures/Generated/Env):

  T_EnvTile_DetailMacro.png   512x512  tileable mid-grey mottling for the second (macro) detail layer, multiplied x2
  T_EnvTile_EdgeBlend.png     512x256  tileable along U: ragged mud/dust band that hides hard material seams
  T_Env_Grime.png             512x128  contact grime: dense at the bottom row, fading upwards (also used on the ground)
  T_Env_RainStreaks.png       256x512  dark and rust-tinged streaks hanging from the top row
  T_EnvTile_EdgeWear.png      512x64   tileable along U: chipped, dusty lighter edge for concrete kerbs and plinths
  T_Env_Litter.png            512x512  scattered dry leaves, twigs and pebbles on transparency
  T_EnvTile_PaintWear.png     512x512  tileable weathering (grime, drips, bleach, rust bloom) for painted surfaces, linear, x2

Run: python -I -X utf8 generate_env_detail_textures.py <out_dir>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def pnoise(rng, w, h, cx, cy, octaves=4, pers=0.5, periodic=True):
    """Value noise in [0,1]; with periodic=True the result tiles seamlessly in both directions."""
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    ys0 = np.arange(h, dtype=np.float32) / h
    xs0 = np.arange(w, dtype=np.float32) / w
    for o in range(octaves):
        gx, gy = max(1, int(cx * 2 ** o)), max(1, int(cy * 2 ** o))
        g = rng.random((gy + (0 if periodic else 1), gx + (0 if periodic else 1))).astype(np.float32)
        ys, xs = ys0 * gy, xs0 * gx
        y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
        fy, fx = ys - y0, xs - x0
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        if periodic:
            y1, x1 = (y0 + 1) % gy, (x0 + 1) % gx
            y0, x0 = y0 % gy, x0 % gx
        else:
            y1, x1 = y0 + 1, x0 + 1
        a = g[y0][:, x0] * (1 - fx)[None, :] + g[y0][:, x1] * fx[None, :]
        b = g[y1][:, x0] * (1 - fx)[None, :] + g[y1][:, x1] * fx[None, :]
        out += (a * (1 - fy)[:, None] + b * fy[:, None]) * amp
        tot += amp
        amp *= pers
    return out / tot


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def save_rgba(rgb, alpha, path):
    rgba = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(path, optimize=True)
    print("wrote", os.path.basename(path), rgba.shape[1], "x", rgba.shape[0])


def detail_macro(out):
    rng = np.random.default_rng(1701)
    n = 512
    big = pnoise(rng, n, n, 3, 3, 4)
    mid = pnoise(rng, n, n, 8, 8, 3)
    streak = pnoise(rng, n, n, 36, 2, 2)              # long vertical rain streaks
    fine = pnoise(rng, n, n, 96, 96, 2)
    v = 0.5 + (big - 0.5) * 0.55 + (mid - 0.5) * 0.30 + (streak - 0.5) * 0.28 + (fine - 0.5) * 0.14
    v = 0.5 + (v - v.mean()) * 0.42              # x2 blend: keep it within roughly 0.3..0.7 so walls stay readable
    # Tiny warm/cool drift so the dirt is not a pure grey multiply.
    drift = (pnoise(rng, n, n, 4, 4, 2) - 0.5) * 0.05
    rgb = np.dstack([v + drift, v, v - drift])
    Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, "T_EnvTile_DetailMacro.png"), optimize=True)
    print("wrote T_EnvTile_DetailMacro.png mean", round(float(v.mean()), 3), "range", round(float(v.min()), 2), round(float(v.max()), 2))


def edge_blend(out):
    rng = np.random.default_rng(1702)
    w, h = 512, 256
    v = (np.arange(h, dtype=np.float32) + 0.5) / h
    v = v[:, None]
    # centre line and half width wander along U (periodic in U only: 1 cell tall noise tiles trivially in V too)
    cen = 0.5 + (pnoise(rng, w, 1, 5, 1, 3)[0] - 0.5)[None, :] * 0.22
    half = 0.17 + pnoise(rng, w, 1, 9, 1, 3)[0][None, :] * 0.15
    d = np.abs(v - cen) / half
    fine = pnoise(rng, w, h, 28, 14, 4)
    coarse = pnoise(rng, w, h, 6, 3, 3)
    cover = smooth((1.0 - d) + (fine - 0.5) * 0.7, 0.0, 0.5)
    cover *= 0.55 + 0.6 * coarse
    mud = np.array([0.19, 0.145, 0.10], np.float32)
    dust = np.array([0.31, 0.265, 0.205], np.float32)
    mix = np.clip((coarse - 0.35) * 2.0, 0, 1)[..., None]
    rgb = (mud * (1 - mix) + dust * mix) * (0.78 + 0.5 * fine[..., None])
    # pebbles along the fringe
    pe = pnoise(rng, w, h, 70, 35, 1)
    pebble = smooth(pe, 0.80, 0.84) * smooth(d, 0.5, 0.9) * smooth(1.25 - d, 0.0, 0.3)
    rgb = rgb * (1 - pebble[..., None]) + np.array([0.36, 0.34, 0.31], np.float32) * pebble[..., None]
    # Bites: patches where the band is missing, so its edge and body break up instead of running as a ruled stripe.
    # Drawn after every other noise so the rest of the texture is unchanged.
    bite = pnoise(rng, w, h, 7, 3, 3)
    cover = cover * (1.0 - 0.9 * smooth(bite, 0.58, 0.72))
    alpha = np.clip(cover + pebble * 0.8, 0, 1) * 0.92
    save_rgba(rgb, alpha, os.path.join(out, "T_EnvTile_EdgeBlend.png"))


def grime(out):
    rng = np.random.default_rng(1703)
    w, h = 512, 128
    d = 1.0 - (np.arange(h, dtype=np.float32) + 0.5) / h     # 0 at the bottom row, 1 at the top row
    d = d[:, None]
    mottle = pnoise(rng, w, h, 7, 2, 4, periodic=False)
    fine = pnoise(rng, w, h, 40, 10, 3, periodic=False)
    profile = (1.0 - d) ** 1.7
    a = profile * (0.45 + 1.1 * mottle) + (fine - 0.5) * 0.18 * profile - 0.06
    # splash flecks thrown up from the ground
    splash = smooth(pnoise(rng, w, h, 90, 30, 1, periodic=False), 0.72, 0.78) * smooth(0.55 - d, 0.0, 0.3)
    a = np.clip(a + splash * 0.6, 0, 1) * 0.86
    dark = np.array([0.085, 0.072, 0.058], np.float32)
    warm = np.array([0.17, 0.13, 0.085], np.float32)
    mix = np.clip(mottle * 1.3 - 0.3, 0, 1)[..., None]
    rgb = dark * (1 - mix) + warm * mix
    save_rgba(rgb, a, os.path.join(out, "T_Env_Grime.png"))


def rain_streaks(out):
    rng = np.random.default_rng(1704)
    w, h = 256, 512
    y = (np.arange(h, dtype=np.float32) + 0.5) / h            # 0 at the top row
    y = y[:, None]
    col = pnoise(rng, w, 1, 22, 1, 3, periodic=False)[0]
    s = smooth(col, 0.52, 0.72)[None, :]
    length = (0.30 + 0.70 * pnoise(rng, w, 1, 7, 1, 2, periodic=False)[0])[None, :]
    wobble = (pnoise(rng, w, h, 3, 8, 2, periodic=False) - 0.5) * 0.18
    run = np.clip(1.0 - (y + wobble) / length, 0, 1) ** 1.3
    a = s * run
    # blur sideways a little so the streaks are not razor thin
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.9))
    a = np.asarray(im, np.float32) / 255.0 * 0.75
    rust = smooth(pnoise(rng, w, h, 5, 5, 3, periodic=False), 0.55, 0.72)[..., None]
    dark = np.array([0.11, 0.095, 0.08], np.float32)
    orange = np.array([0.30, 0.15, 0.065], np.float32)
    rgb = dark * (1 - rust) + orange * rust
    save_rgba(rgb, a, os.path.join(out, "T_Env_RainStreaks.png"))


def edge_wear(out):
    rng = np.random.default_rng(1705)
    w, h = 512, 64
    y = ((np.arange(h, dtype=np.float32) + 0.5) / h)[:, None]   # 0 at the outer edge row (top), 1 inwards
    ragged = pnoise(rng, w, h, 26, 3, 4, periodic=False)
    reach = 0.12 + 0.55 * pnoise(rng, w, 1, 12, 1, 3, periodic=False)[0][None, :]
    chip = smooth((reach - y) + (ragged - 0.5) * 0.5, 0.0, 0.25)
    speck = smooth(pnoise(rng, w, h, 120, 12, 1, periodic=False), 0.7, 0.76) * smooth(0.9 - y, 0, 0.3)
    a = np.clip(chip + speck * 0.5, 0, 1) * 0.8
    base = np.array([0.64, 0.62, 0.575], np.float32)
    rgb = base * (0.82 + 0.3 * ragged[..., None])
    save_rgba(rgb, a, os.path.join(out, "T_EnvTile_EdgeWear.png"))


def paint_wear(out):
    """Tileable weathering for painted and flat-coloured surfaces (barrier arms, poles, signs, drums, fascia).

    Imported as linear (sRGB off), as URP expects of a detail albedo map, and multiplied x2, so 0.5 is neutral:
    darker = grime, drips and rust bloom; lighter = sun-bleached, chalky paint. Rust spots are warm so they read
    as rust through red, white and green paint alike.
    """
    rng = np.random.default_rng(1707)
    n = 512
    big = pnoise(rng, n, n, 3, 3, 4)
    mid = pnoise(rng, n, n, 9, 9, 3)
    fine = pnoise(rng, n, n, 110, 110, 2)
    v = 0.5 + (big - 0.5) * 0.30 + (mid - 0.5) * 0.18 + (fine - 0.5) * 0.08
    # Chalky sun-bleached patches (lighter).
    bleach = smooth(pnoise(rng, n, n, 4, 4, 3), 0.55, 0.75)
    v = v + bleach * 0.08
    # Vertical drip streaks: columns of dirt running down the full tile.
    col = pnoise(rng, n, 1, 40, 1, 2)[0][None, :]
    run = pnoise(rng, n, n, 40, 3, 2)
    drips = smooth(col, 0.55, 0.75) * smooth(run, 0.35, 0.7)
    v = v - drips * 0.16
    # Scuffs and scratches: short light horizontal flecks.
    scuff = smooth(pnoise(rng, n, n, 70, 220, 1), 0.78, 0.82)
    v = v + scuff * 0.08
    # Rust bloom: blotches with a warm halo and a dark core.
    rust_n = pnoise(rng, n, n, 14, 14, 3)
    rust = smooth(rust_n, 0.68, 0.80)
    core = smooth(rust_n, 0.78, 0.86)
    v = v - core * 0.16
    r = v + rust * 0.03
    g = v - rust * 0.06
    b = v - rust * 0.12
    rgb = np.dstack([r, g, b])
    rgb = 0.5 + (rgb - rgb.mean()) * 1.0
    Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, "T_EnvTile_PaintWear.png"), optimize=True)
    print("wrote T_EnvTile_PaintWear.png mean", round(float(rgb.mean()), 3), "range", round(float(rgb.min()), 2), round(float(rgb.max()), 2))


def litter(out):
    rng = np.random.default_rng(1706)
    S, SS = 512, 2
    im = Image.new("RGBA", (S * SS, S * SS), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    palette = [(108, 77, 33), (79, 52, 27), (82, 86, 38), (142, 121, 74), (96, 62, 30), (64, 52, 34)]

    def leaf(cx, cy, ln, wd, ang, colr):
        pts = []
        for t in np.linspace(0, 2 * np.pi, 22, endpoint=False):
            x, y = np.cos(t) * ln, np.sin(t) * wd * (1.0 - 0.25 * np.cos(t))
            pts.append((cx + x * np.cos(ang) - y * np.sin(ang), cy + x * np.sin(ang) + y * np.cos(ang)))
        dr.polygon(pts, fill=colr + (255,))
        dr.line([(cx - np.cos(ang) * ln, cy - np.sin(ang) * ln), (cx + np.cos(ang) * ln, cy + np.sin(ang) * ln)],
                fill=tuple(int(c * 0.62) for c in colr) + (255,), width=2)

    for _ in range(95):
        cx, cy = rng.random(2) * S * SS
        ln = (6 + rng.random() * 12) * SS
        base = palette[rng.integers(len(palette))]
        jitter = 0.8 + rng.random() * 0.4
        leaf(cx, cy, ln, ln * (0.38 + rng.random() * 0.2), rng.random() * np.pi, tuple(min(255, int(c * jitter)) for c in base))
    for _ in range(26):                                             # twigs
        cx, cy = rng.random(2) * S * SS
        ln = (14 + rng.random() * 30) * SS
        ang = rng.random() * np.pi
        dr.line([(cx, cy), (cx + np.cos(ang) * ln, cy + np.sin(ang) * ln)], fill=(70, 52, 36, 255), width=2 * SS)
    for _ in range(60):                                             # pebbles
        cx, cy = rng.random(2) * S * SS
        r = (1.5 + rng.random() * 3.2) * SS
        g = int(95 + rng.random() * 70)
        dr.ellipse([cx - r, cy - r * 0.8, cx + r, cy + r * 0.8], fill=(g, g - 4, g - 10, 255))
    im = im.resize((S, S), Image.LANCZOS)
    arr = np.asarray(im, np.float32) / 255.0
    arr[..., :3] *= (0.85 + 0.3 * pnoise(rng, S, S, 10, 10, 3, periodic=False))[..., None]
    save_rgba(arr[..., :3], arr[..., 3], os.path.join(out, "T_Env_Litter.png"))


if __name__ == "__main__":
    out_dir = sys.argv[1]
    os.makedirs(out_dir, exist_ok=True)
    if len(sys.argv) > 2 and sys.argv[2] == "--only-edge-blend":
        edge_blend(out_dir)          # rewrite just this one file; every other output stays byte-identical
        sys.exit(0)
    detail_macro(out_dir)
    edge_blend(out_dir)
    grime(out_dir)
    rain_streaks(out_dir)
    edge_wear(out_dir)
    litter(out_dir)
    paint_wear(out_dir)
