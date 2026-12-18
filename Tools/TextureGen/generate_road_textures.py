"""Road surface textures for BorderCheck.

Writes, into the output directory given as the first argument:
  T_RoadMacro_A/B/C.png         RGBA 1024x2048, one 13.5 m x 20 m road tile. RGB is the large-scale layout
                                (worn wheel tracks, repair patches, tar-sealed cracks, potholes, crumbling edges,
                                faded centre dashes). Alpha is smoothness: wet ruts and puddles high, dusty edges low.
  T_RoadMacro_A/B/C_Normal.png  Matching tangent-space normal maps (OpenGL, green up) from the layout height.
  T_AsphaltDetail.png           Asphalt025C colour re-centred on mid grey, used as a x2 detail map on top of the layout.

The tile is mapped u = across the road (x -9.5 .. 4 m), v = along it (z). Lanes: outbound driving line x -7.7,
centre line x -5.9, inbound driving line x 2.0 (the builder's WestShift moved the outbound side 2 m west). Every tile has a sealed transverse joint at v = 0 so tiles of
different variants meet without a visible seam.

Run: python -I -X utf8 generate_road_textures.py <out_dir> <asphalt025c_color.jpg>
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 1024, 2048
ROAD_W, ROAD_L = 13.5, 20.0
X0 = -9.5
OUT_X, IN_X, ISLAND_X, CENTRE_LINE_X = -7.7, 2.0, -2.8, -5.9
PX_X = W / ROAD_W          # pixels per metre across
PX_Z = H / ROAD_L          # pixels per metre along


def u_of(x):
    return (x - X0) / ROAD_W * W


def row_of(z):
    # PNG row 0 is v = 1 (the far end of the tile).
    return (1.0 - z / ROAD_L) * H


def noise(rng, sx, sy, octaves=4, persistence=0.55):
    """Value noise in [0,1], sx/sy = feature count across/along the tile at the first octave."""
    out = np.zeros((H, W), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        gx, gy = max(2, int(sx * 2 ** o)), max(2, int(sy * 2 ** o))
        g = rng.random((gy + 1, gx + 1)).astype(np.float32)
        img = Image.fromarray((g * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)
        out += np.asarray(img, np.float32) / 255.0 * amp
        total += amp
        amp *= persistence
    return out / total


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blur(a, r):
    img = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(img.filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


def lane_profile(xs, centre, half_track=0.8, track_w=0.42):
    """Weights for the two wheel tracks of a lane and the oily strip between them."""
    d = np.abs(xs - centre)
    tracks = np.exp(-((d - half_track) / (track_w * 0.5)) ** 2)
    oil = np.exp(-(d / 0.35) ** 2)
    return tracks, oil


def draw_crack_mask(rng, count_long, count_short, along_bias):
    S = 2
    img = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(img)

    def crack(x, y, ang, length, wd, depth):
        done = 0.0
        while done < length and wd > 0.35:
            step = rng.uniform(6, 14)
            ang += rng.normal(0, 0.25)
            nx, ny = x + math.cos(ang) * step, y + math.sin(ang) * step
            d.line([(x * S, y * S), (nx * S, ny * S)], fill=255, width=max(1, int(wd * S)))
            x, y = nx, ny
            done += step
            wd *= 0.993
            if depth < 2 and rng.random() < 0.06:
                crack(x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.2), (length - done) * 0.4, wd * 0.6, depth + 1)

    margin = 0.06 * H
    for _ in range(count_long):
        x = rng.uniform(0, W)
        ang = math.pi / 2 + rng.normal(0, 0.15) if rng.random() < along_bias else rng.uniform(0, math.pi)
        crack(x, rng.uniform(margin, H - margin), ang, rng.uniform(250, 700), rng.uniform(2.5, 4.5), 0)
    for _ in range(count_short):
        crack(rng.uniform(0, W), rng.uniform(margin, H - margin), rng.uniform(0, 2 * math.pi), rng.uniform(60, 200), rng.uniform(1.6, 2.6), 1)
    return np.asarray(img.resize((W, H), Image.BOX), np.float32) / 255.0


def wobble_line_mask(rng, horizontal, pos, width_px, amp):
    """A sealed crack following a wobbling line; horizontal=True runs across the road at row pos."""
    m = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(m)
    pts = []
    if horizontal:
        for x in np.linspace(-10, W + 10, 60):
            pts.append((x, pos + amp * math.sin(x / 70 + rng.uniform(0, 0.4)) + rng.normal(0, amp * 0.25)))
    else:
        for y in np.linspace(-10, H + 10, 90):
            pts.append((pos + amp * math.sin(y / 90) + rng.normal(0, amp * 0.25), y))
    d.line(pts, fill=255, width=int(width_px), joint="curve")
    return blur(np.asarray(m, np.float32) / 255.0, 0.8)


def make_variant(name, seed, out):
    rng = np.random.default_rng(seed)
    xs = (np.arange(W, dtype=np.float32) + 0.5) / PX_X + X0          # metres across, per column
    X = np.broadcast_to(xs[None, :], (H, W))

    # Fade large noise towards its mean within 1.2 m of each tile end so different variants meet cleanly.
    rows_m = (1.0 - (np.arange(H, dtype=np.float32) + 0.5) / H) * ROAD_L
    end_fade = np.minimum(smooth(rows_m, 0.0, 1.2), smooth(ROAD_L - rows_m, 0.0, 1.2))[:, None]

    base_var = 0.5 + (noise(rng, 3, 5, 4) - 0.5) * end_fade
    fine_var = noise(rng, 40, 70, 3)

    # Colour (sRGB 0..1) and height (0..1, 0.5 = road level) and smoothness.
    # Rich damp weathered charcoal tarmac (avoids pale plastic grey in Morning daylight).
    grey = np.array([0.30, 0.30, 0.305], np.float32)
    col = np.ones((H, W, 3), np.float32) * grey
    col *= (0.84 + 0.30 * base_var)[..., None]
    col *= (0.91 + 0.18 * fine_var)[..., None]
    # Micro-stone aggregate grain so close-up tarmac never looks smooth or blurry.
    micro = noise(rng, 160, 280, 2)
    col *= (0.92 + 0.16 * micro)[..., None]
    height = 0.5 + (fine_var - 0.5) * 0.08 + (micro - 0.5) * 0.05
    smooth_a = 0.34 + 0.16 * (noise(rng, 6, 10, 3) - 0.5)

    # Wheel tracks: polished, slightly sunken ruts that hold water; oily strip between them.
    rut_vary = 0.75 + 0.5 * noise(rng, 1, 6, 2)
    for centre in (OUT_X, IN_X):
        tracks, oil = lane_profile(X, centre)
        tracks = tracks * rut_vary
        col *= (1.0 - 0.16 * tracks)[..., None]
        height -= 0.11 * tracks
        smooth_a = smooth_a + (0.72 - smooth_a) * np.clip(tracks * 0.85, 0, 1)
        oil = oil * (0.6 + 0.6 * noise(rng, 2, 30, 3))
        col = col * (1.0 - 0.18 * oil)[..., None] + np.array([0.02, 0.014, 0.005], np.float32) * oil[..., None]
        smooth_a = smooth_a + 0.10 * oil

    # Crumbling, muddy-gravel edges on both sides matching rocky_trail_02 so no sharp ribbon seam shows.
    edge_noise = noise(rng, 10, 48, 4)
    left = smooth(0.85 + (edge_noise - 0.5) * 1.1 - (X - X0), 0.0, 0.55)
    right = smooth(0.85 + (edge_noise - 0.5) * 1.1 - (4.0 - X), 0.0, 0.55)
    edge = np.maximum(left, right)
    # Grey-brown trodden grit: a warmer brown read as an orange stripe along the apron under low sun.
    dust = np.array([0.29, 0.27, 0.24], np.float32) * (0.85 + 0.30 * micro[..., None])
    col = col * (1 - edge[..., None] * 0.82) + dust * (edge[..., None] * 0.82)
    height -= 0.20 * edge * (edge_noise > 0.45)
    smooth_a = smooth_a * (1 - 0.72 * edge)

    # Repair patches: darker, fresher asphalt with a raised rim of tar sealant.
    patch_any = np.zeros((H, W), np.float32)
    rim_any = np.zeros((H, W), np.float32)
    for _ in range(rng.integers(2, 5)):
        lane = rng.choice([OUT_X, IN_X, ISLAND_X])
        cx = u_of(lane + rng.uniform(-1.0, 1.0))
        cy = rng.uniform(0.12, 0.88) * H
        pw, ph = rng.uniform(0.9, 2.6) * PX_X, rng.uniform(1.0, 3.5) * PX_Z
        img = Image.new("L", (W, H), 0)
        d = ImageDraw.Draw(img)
        # Roughly rectangular (cut with a saw) but with uneven, worn corners.
        poly = []
        for k in range(14):
            t = k / 14 * 2 * math.pi
            c, s_ = math.cos(t), math.sin(t)
            r = 1.0 / max(abs(c), abs(s_)) ** 0.6
            poly.append((cx + c * r * pw / 2 + rng.normal(0, 6), cy + s_ * r * ph / 2 + rng.normal(0, 6)))
        d.polygon(poly, fill=255)
        mask = blur(np.asarray(img, np.float32) / 255.0, 1.5)
        rim = Image.new("L", (W, H), 0)
        ImageDraw.Draw(rim).line(poly + [poly[0]], fill=255, width=4)
        patch_any = np.maximum(patch_any, mask)
        rim_any = np.maximum(rim_any, blur(np.asarray(rim, np.float32) / 255.0, 1.0))
    rim_any *= smooth(noise(rng, 20, 40, 2), 0.35, 0.6)
    patch_any *= 0.75 + 0.25 * noise(rng, 12, 20, 3)
    tone = rng.uniform(0.84, 0.91)
    col = col * (1 - patch_any[..., None] * (1 - tone))
    smooth_a = smooth_a + (0.55 - smooth_a) * patch_any * 0.7
    height += 0.03 * patch_any

    # Cracks: open ones are dark and sunken; a share of them is sealed with shiny tar.
    cracks = draw_crack_mask(rng, 7, 14, along_bias=0.6)
    tracks_all = sum(lane_profile(X, c)[0] for c in (OUT_X, IN_X))
    alligator = draw_crack_mask(rng, 0, 40, along_bias=0.0) * np.clip(tracks_all * 1.4, 0, 1)
    open_cr = np.clip(np.maximum(cracks * (noise(rng, 4, 8, 2) > 0.45), alligator), 0, 1) * (1 - patch_any)
    sealed = np.zeros((H, W), np.float32)
    sealed = np.maximum(sealed, wobble_line_mask(rng, True, H - 3, 9, 5))      # joint at the tile start (v = 0)
    sealed = np.maximum(sealed, wobble_line_mask(rng, True, 3, 9, 5))          # and its mirror at v = 1
    for _ in range(rng.integers(1, 3)):
        sealed = np.maximum(sealed, wobble_line_mask(rng, False, u_of(rng.uniform(-6.8, 3.3)), rng.uniform(7, 12), rng.uniform(6, 16)))
    sealed = np.maximum(sealed, rim_any * 0.9)
    sealed *= smooth(noise(rng, 3, 30, 2), 0.25, 0.45)                         # sealant worn away in places
    tar = np.array([0.11, 0.11, 0.12], np.float32)
    col = col * (1 - open_cr[..., None] * 0.75)
    height -= 0.35 * open_cr
    col = col * (1 - sealed[..., None]) + tar * sealed[..., None]
    smooth_a = smooth_a + (0.82 - smooth_a) * sealed
    height += 0.04 * sealed

    # Potholes and puddles: water sits in ruts and low spots.
    holes = np.zeros((H, W), np.float32)
    for _ in range(rng.integers(1, 3)):
        lane = rng.choice([OUT_X, IN_X])
        cx = u_of(lane + rng.choice([-0.8, 0.8]) + rng.normal(0, 0.2))
        cy = rng.uniform(0.15, 0.85) * H
        r = rng.uniform(0.12, 0.3)
        img = Image.new("L", (W, H), 0)
        ImageDraw.Draw(img).ellipse([cx - r * PX_X, cy - r * PX_Z * 0.8, cx + r * PX_X, cy + r * PX_Z * 0.8], fill=255)
        holes = np.maximum(holes, blur(np.asarray(img, np.float32) / 255.0, 2.5))
    puddle_field = noise(rng, 6, 11, 5, persistence=0.62)
    puddles = smooth(puddle_field + tracks_all * 0.14 - 0.68, 0.0, 0.08) * end_fade[:, :]
    puddles = np.maximum(puddles * (1 - edge), holes * 0.75)
    # Realistic damp wet-sheen darkening + mirror smoothness (instead of harsh black ink blotches).
    col = col * (1.0 - puddles[..., None] * 0.38)
    smooth_a = smooth_a + (0.94 - smooth_a) * puddles
    height -= 0.28 * holes

    # Faded centre dashes at z = 2, 6, 10, 14, 18 m (2 m long, 12 cm wide), worn and dirty.
    paint = np.zeros((H, W), np.float32)
    for k in range(5):
        z = 2.0 + 4.0 * k
        img = Image.new("L", (W, H), 0)
        ImageDraw.Draw(img).rectangle([u_of(CENTRE_LINE_X - 0.06), row_of(z + 1.0), u_of(CENTRE_LINE_X + 0.06), row_of(z - 1.0)], fill=255)
        paint = np.maximum(paint, np.asarray(img, np.float32) / 255.0)
    wear = smooth(noise(rng, 30, 80, 3), 0.18, 0.42)
    paint = blur(paint, 0.6) * wear * (1 - open_cr) * (1 - sealed)
    paint_col = np.array([0.74, 0.72, 0.64], np.float32)
    col = col * (1 - paint[..., None] * 0.9) + paint_col * paint[..., None] * 0.9
    smooth_a = smooth_a * (1 - 0.35 * paint)

    col = np.clip(col, 0, 1)
    smooth_a = np.clip(smooth_a, 0, 1)
    rgba = np.dstack([col, smooth_a])
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(out, f"T_RoadMacro_{name}.png"))

    # Normal map from height: OpenGL convention, +green points to +v (far end of the tile = up the image).
    h = blur(np.clip(height, 0, 1), 1.0)
    strength = 6.0
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy_img = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    dv = -dy_img
    n = np.dstack([-dx, -dv, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, f"T_RoadMacro_{name}_Normal.png"))

    coverage = {"puddles": float((puddles > 0.5).mean()), "patches": float(patch_any.mean()), "sealed": float((sealed > 0.5).mean())}
    print(name, "mean rgb", np.round(col.mean(axis=(0, 1)) * 255).astype(int).tolist(), "smoothness", round(float(smooth_a.mean()), 2), coverage)


def make_detail(src, out):
    a = np.asarray(Image.open(src).convert("RGB"), np.float32)
    lum = a.mean(axis=2, keepdims=True)
    a = lum + (a - lum) * 0.5                       # half the saturation; the layout carries the colour
    a = 128.0 + (a - a.mean(axis=(0, 1))) * 1.4     # centre on mid grey for the x2 detail blend
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8), "RGB").save(os.path.join(out, "T_AsphaltDetail.png"))


if __name__ == "__main__":
    out_dir, asphalt_src = sys.argv[1], sys.argv[2]
    os.makedirs(out_dir, exist_ok=True)
    for i, n in enumerate("ABC"):
        make_variant(n, 4101 + i * 17, out_dir)
    make_detail(asphalt_src, out_dir)
