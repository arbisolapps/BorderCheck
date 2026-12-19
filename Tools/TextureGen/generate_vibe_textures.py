"""Generate the atmosphere textures for the BorderCheck checkpoint scene (birch forest, grass, corrugated
fences, rust, kiosk signs, window notices, booth mural, asphalt cracks).

Usage: python -I -X utf8 Tools/TextureGen/generate_vibe_textures.py <output dir>
Output goes to Assets/_Project/Art/Textures/Generated/Vibe. Re-running overwrites the PNGs with the same
result (fixed seed). Needs Pillow + numpy and the Windows Bahnschrift font.
Tiling textures (bark, corrugated metal, rust, asphalt cracks) are built from wrap-around noise and
wrap-around drawing, so they repeat without seams.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
FONT_HAND = "C:/Windows/Fonts/Inkfree.ttf"
rng = np.random.default_rng(7312)


# ------------------------------------------------------------------ helpers
def font(size, variation=b"Bold Condensed", path=FONT):
    f = ImageFont.truetype(path, size)
    if path == FONT:
        f.set_variation_by_name(variation)
    return f


def tnoise(w, h, sx, octaves=4, sy=None):
    """Wrap-around value noise normalised to [0,1]. sx/sy are the feature sizes in pixels."""
    sy = sy or sx
    acc = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        cx, cy = max(2, int(sx / (2 ** o))), max(2, int(sy / (2 ** o)))
        gw, gh = max(2, w // cx), max(2, h // cy)
        grid = rng.random((gh, gw)).astype(np.float32)
        big = Image.fromarray(np.tile(grid, (3, 3))).resize((3 * w, 3 * h), Image.BICUBIC)
        acc += np.asarray(big, np.float32)[h:2 * h, w:2 * w] * amp
        tot += amp
        amp *= 0.5
    n = acc / tot
    return (n - n.min()) / (n.max() - n.min() + 1e-6)


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a * (1 - t[..., None]) + np.asarray(b, np.float32) * t[..., None]


def wblur_x(a, r):
    """Horizontal box blur that wraps around the edges."""
    out = np.zeros_like(a)
    for k in range(-r, r + 1):
        out += np.roll(a, k, axis=1)
    return out / (2 * r + 1)


def wblur(a, r):
    out = wblur_x(a, r)
    acc = np.zeros_like(out)
    for k in range(-r, r + 1):
        acc += np.roll(out, k, axis=0)
    return acc / (2 * r + 1)


def smear_down(mask, steps, step_px, decay):
    """Drag a mask downwards (rain runs), wrapping vertically."""
    out = mask.copy()
    cur = mask
    for _ in range(steps):
        cur = np.roll(cur, step_px, axis=0) * decay
        out = np.maximum(out, cur)
    return out


def wrapped(w, h, fn):
    for dx in (-w, 0, w):
        for dy in (-h, 0, h):
            fn(dx, dy)


def lum_layer(w, h):
    img = Image.new("L", (w, h), 0)
    return img, ImageDraw.Draw(img)


def to_arr(img):
    return np.asarray(img, np.float32) / 255.0


def save_rgb(name, arr):
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(path, optimize=True)
    print("wrote", path, arr.shape[1], "x", arr.shape[0])


def save_rgba(name, rgb, alpha, bleed):
    """rgb float (h,w,3), alpha float 0..1. Transparent texels get a neutral bleed colour so mip filtering has no dark halo."""
    a = np.clip(alpha, 0, 1)
    out = np.zeros(rgb.shape[:2] + (4,), np.float32)
    t = smooth(a, 0.0, 0.12)
    out[..., :3] = np.asarray(bleed, np.float32) * (1 - t[..., None]) + rgb * t[..., None]
    out[..., 3] = a * 255
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA").save(path, optimize=True)
    print("wrote", path, rgb.shape[1], "x", rgb.shape[0])


def down2(img):
    """2x supersample reduction with premultiplied alpha."""
    return img.convert("RGBa").resize((img.width // 2, img.height // 2), Image.BOX).convert("RGBA")


def split_rgba(img):
    arr = np.asarray(img, np.float32)
    return arr[..., :3], arr[..., 3] / 255.0


def vstreaks(w, h, count, wmin=1, wmax=4):
    """Vertical grime streaks that wrap in both directions."""
    acc = np.zeros((h, w), np.float32)
    for _ in range(count):
        x = int(rng.integers(0, w))
        length = int(rng.uniform(0.15, 0.9) * h)
        wd = int(rng.integers(wmin, wmax + 1))
        y0 = int(rng.integers(0, h))
        fade = np.linspace(1.0, 0.0, length, dtype=np.float32) ** 0.6 * rng.uniform(0.2, 1.0)
        ys = (y0 + np.arange(length)) % h
        for k in range(wd):
            acc[ys, (x + k) % w] = np.maximum(acc[ys, (x + k) % w], fade)
    return wblur_x(acc, 2) * (0.6 + 0.8 * tnoise(w, h, 64))


# ------------------------------------------------------------------ 1. birch bark (tiles in both axes)
def make_bark():
    W, H = 512, 1024
    n1 = tnoise(W, H, 256, 5)
    fine = tnoise(W, H, 160, 3, sy=5)          # horizontal striations
    base = np.array([208, 203, 190], np.float32)
    col = base * (0.80 + 0.30 * n1)[..., None] * (0.90 + 0.16 * fine)[..., None]
    moss = smooth(tnoise(W, H, 200, 4), 0.55, 0.85)
    col = mix(col, np.array([150, 156, 128], np.float32), moss * 0.28)
    grey = smooth(tnoise(W, H, 90, 3, sy=40), 0.6, 0.9)
    col = mix(col, np.array([140, 138, 130], np.float32), grey * 0.35)

    # lenticels: short dark horizontal dashes, clustered in rows
    img, d = lum_layer(W, H)
    rows = rng.uniform(0, H, 38)
    for i in range(170):
        y = rows[int(rng.integers(0, len(rows)))] + rng.normal(0, 7) if rng.random() < 0.6 else rng.uniform(0, H)
        x = rng.uniform(0, W)
        w, h = rng.uniform(14, 90), rng.uniform(2.5, 6.5)
        v = int(rng.uniform(130, 255))
        wrapped(W, H, lambda dx, dy: d.ellipse([x - w / 2 + dx, y - h / 2 + dy, x + w / 2 + dx, y + h / 2 + dy], fill=v))
    m = to_arr(img.filter(ImageFilter.GaussianBlur(0.9)))
    m *= smooth(tnoise(W, H, 24, 3), 0.2, 0.6)
    col = mix(col, np.array([40, 36, 32], np.float32), np.clip(m * 0.9, 0, 1))

    # black scars (wide lens / chevron shapes and a few diamonds) with ragged edges and a grey halo
    img, d = lum_layer(W, H)
    for i in range(11):
        cx, cy = rng.uniform(0, W), rng.uniform(0, H)
        if rng.random() < 0.7:
            sw, sh = rng.uniform(60, 140), rng.uniform(20, 52)
        else:
            sw, sh = rng.uniform(30, 52), rng.uniform(70, 130)
        pts = []
        for k in range(16):
            a = 2 * math.pi * k / 16
            rr = rng.uniform(0.75, 1.1)
            pts.append((cx + math.cos(a) * sw / 2 * rr, cy + math.sin(a) * sh / 2 * rr))
        wrapped(W, H, lambda dx, dy: d.polygon([(x + dx, y + dy) for x, y in pts], fill=255))
        for side in (-1, 1):                              # thin cracks running out of the scar
            for _ in range(int(rng.integers(1, 4))):
                x0 = cx + side * sw / 2 * 0.8
                y0 = cy + rng.normal(0, sh * 0.25)
                ln = rng.uniform(14, 60)
                wrapped(W, H, lambda dx, dy: d.line([(x0 + dx, y0 + dy), (x0 + side * ln + dx, y0 + rng.normal(0, 2) + dy)], fill=255, width=2))
    soft = to_arr(img.filter(ImageFilter.GaussianBlur(2.4)))
    halo = to_arr(img.filter(ImageFilter.GaussianBlur(10)))
    rough = tnoise(W, H, 14, 4)
    scar = np.clip((soft + (rough - 0.5) * 1.1 - 0.5) * 5, 0, 1)
    col = mix(col, np.array([128, 126, 118], np.float32), np.clip(halo * 0.5, 0, 0.45))
    col = mix(col, np.array([20, 18, 16], np.float32), scar)

    # peeling curls: pale lip with a shadow underneath
    hi, dh = lum_layer(W, H)
    sh_, ds = lum_layer(W, H)
    for i in range(18):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        w, t = rng.uniform(70, 200), rng.uniform(5, 11)
        wrapped(W, H, lambda dx, dy: (dh.ellipse([x - w / 2 + dx, y - t / 2 + dy, x + w / 2 + dx, y + t / 2 + dy], fill=255),
                                      ds.ellipse([x - w / 2 + dx + 6, y + t * 0.1 + dy + 2, x + w / 2 + dx + 2, y + t * 0.8 + dy + 5], fill=255)))
    hi_a = to_arr(hi.filter(ImageFilter.GaussianBlur(1.1))) * smooth(tnoise(W, H, 30, 3), 0.15, 0.5)
    sh_a = to_arr(sh_.filter(ImageFilter.GaussianBlur(2.4))) * (1 - hi_a)
    col = mix(col, np.array([84, 78, 70], np.float32), sh_a * 0.55)
    col = mix(col, np.array([240, 236, 224], np.float32), hi_a * 0.85)
    col *= (0.94 + 0.10 * tnoise(W, H, 6, 2))[..., None]
    save_rgb("T_BirchBark.png", col)


# ------------------------------------------------------------------ 2. birch leaf cluster card
def make_leaves():
    """Sparse late-autumn birch twig card: drooping twigs with small yellow-olive / ochre / brown leaves and lots of gaps."""
    lr = np.random.default_rng(90210)          # local generator: leaves never disturb the shared seed stream
    S = 2
    N = 1024 * S
    canvas = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)
    segs = []
    # clumping field: leaves only grow where it is high, which leaves open gaps between clusters
    grid = lr.random((6, 6)).astype(np.float32)
    dens = np.asarray(Image.fromarray(grid).resize((1024, 1024), Image.BICUBIC), np.float32)
    dens = (dens - dens.min()) / (dens.max() - dens.min() + 1e-6)

    def twig(x, y, ang, length, order, droop):
        pts = [(x, y)]
        step = 12
        for _ in range(max(2, int(length / step))):
            # bend gradually toward straight down (pi/2 in image space): the drooping habit of birch
            target = math.pi / 2
            diff = (target - ang + math.pi) % (2 * math.pi) - math.pi
            ang += diff * droop + lr.normal(0, 0.07)
            x += math.cos(ang) * step
            y += math.sin(ang) * step
            pts.append((x, y))
            if order < 2 and lr.random() < 0.09:
                twig(x, y, ang + lr.choice([-1, 1]) * lr.uniform(0.5, 0.9), length * 0.5, order + 1, droop)
        segs.append((pts, order))

    for i in range(9):
        sx = lr.uniform(160, 864)
        sy = lr.uniform(30, 260)
        a0 = math.pi / 2 + lr.normal(0, 0.9)
        twig(sx, sy, a0, lr.uniform(380, 700), 0, lr.uniform(0.04, 0.09))

    # yellow-olive and ochre dominate, a few browns and a little leftover green
    palette = [(176, 158, 62), (196, 168, 66), (158, 142, 54), (186, 142, 52), (150, 106, 46),
               (118, 90, 44), (126, 128, 54), (206, 182, 84)]
    weights = np.array([0.22, 0.20, 0.17, 0.14, 0.09, 0.06, 0.07, 0.05])
    leaves = []

    def add_leaf(x, y, ang, scale):
        L = lr.uniform(40, 62) * scale
        Wd = L * lr.uniform(0.62, 0.8)
        ex, ey = x + math.cos(ang) * L, y + math.sin(ang) * L
        if not (14 < ex < 1010 and 14 < ey < 1010 and 14 < x < 1010 and 14 < y < 1010):
            return
        col = palette[int(lr.choice(len(palette), p=weights))]
        leaves.append((lr.random(), x, y, ang, L, Wd, col))

    for pts, order in segs:
        for i in range(1, len(pts)):
            x, y = pts[i]
            ang = math.atan2(pts[i][1] - pts[i - 1][1], pts[i][0] - pts[i - 1][0])
            sc = 1.0 - 0.15 * order
            g = dens[min(1023, int(y)), min(1023, int(x))]
            for side in (-1, 1):
                if lr.random() < 0.22 + 0.7 * g * g and g > 0.30:
                    add_leaf(x, y, ang + side * lr.uniform(0.5, 1.2), sc)
        x, y = pts[-1]
        ang = math.atan2(pts[-1][1] - pts[-2][1], pts[-1][0] - pts[-2][0])
        if lr.random() < 0.75:
            add_leaf(x, y, ang + lr.normal(0, 0.4), 0.9)

    # twigs first (dark), behind the leaves; thin and slender
    for pts, order in segs:
        wd = int((5 - 1.6 * order) * S)
        d.line([(px * S, py * S) for px, py in pts], fill=(44, 34, 26, 255), width=max(2, wd), joint="curve")

    for depth, x, y, ang, L, Wd, col in sorted(leaves):
        shade = 0.78 + 0.30 * depth
        c = tuple(int(min(255, v * shade * lr.uniform(0.94, 1.06))) for v in col)
        ca, sa = math.cos(ang), math.sin(ang)

        def tr(px, py):
            return ((x + px * ca - py * sa) * S, (y + px * sa + py * ca) * S)

        up, lo = [], []
        n = 18
        for i in range(n + 1):
            t = i / n
            prof = math.sin(math.pi * t ** 0.62) ** 0.8          # broad base, pointed tip: birch leaf
            teeth = 1 + (0.10 * (((t * 7) % 1) - 0.5) * 2 if 0.1 < t < 0.95 else 0)
            wv = Wd * 0.5 * prof * teeth
            up.append((t * L, wv))
            lo.append((t * L, -wv))
        d.line([tr(-5, 0), tr(2, 0)], fill=(60, 48, 30, 255), width=2 * S)       # petiole
        d.polygon([tr(*p) for p in up + lo[::-1]], fill=c + (255,))
        dark = tuple(int(v * 0.86) for v in c)
        d.polygon([tr(*p) for p in lo + [(0, 0)]], fill=dark + (255,))
        light = tuple(min(255, int(v * 1.15 + 12)) for v in c)
        d.line([tr(0, 0), tr(L * 0.88, 0)], fill=light + (255,), width=max(1, int(1.2 * S)))

    img = down2(canvas)
    rgb, a = split_rgba(img)
    a = np.clip((a - 0.3) * 2.2, 0, 1)
    # slight tonal variation so the cluster is not flat (local noise, deterministic)
    var = np.asarray(Image.fromarray(lr.random((24, 24)).astype(np.float32)).resize((1024, 1024), Image.BICUBIC), np.float32)
    rgb = rgb * (0.9 + 0.2 * var)[..., None]
    rgb = mix(rgb, np.array([96, 100, 80], np.float32), np.full(a.shape, 0.08, np.float32))   # dusk desaturation
    print("leaves opaque fraction (alpha>0.5): %.3f" % float((a > 0.5).mean()))
    save_rgba("T_BirchLeaves.png", rgb, a, (110, 100, 52))


# ------------------------------------------------------------------ 3. grass / weed clump card
def make_grass():
    S = 2
    N = 512 * S
    canvas = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)
    cx = N / 2

    def lerp(a, b, t):
        return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))

    greens = [(86, 100, 48), (98, 110, 52), (74, 88, 42)]
    straws = [(172, 150, 92), (196, 176, 118), (150, 128, 76), (184, 160, 100)]

    def bezier(p0, p1, p2, t):
        return ((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
                (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1])

    blades = []
    for i in range(200):
        bx = cx + rng.normal(0, 70)
        h = rng.uniform(260, 960) * (1.0 - 0.35 * abs(bx - cx) / 300)
        h = max(160, h)
        tipx = bx + (bx - cx) * rng.uniform(0.9, 2.6) + rng.normal(0, 50)
        droop = rng.uniform(-0.1, 0.5) if h > 600 else rng.uniform(-0.1, 0.2)
        wbase = rng.uniform(7, 15)
        base_col = greens[int(rng.integers(0, 3))] if rng.random() < 0.5 else straws[int(rng.integers(0, 4))]
        blades.append((h, bx, tipx, droop, wbase, base_col))
    blades.sort(key=lambda b: b[0])        # short ones behind

    def draw_blade(h, bx, tipx, droop, wbase, col):
        p0 = (bx, N + 4)
        p1 = (bx + (tipx - bx) * 0.15, N - h * 0.62)
        p2 = (tipx + droop * (tipx - bx) * 0.4, N - h * (1 - droop * 0.35))
        seg = 18
        prev = None
        for k in range(seg + 1):
            t = k / seg
            x, y = bezier(p0, p1, p2, t)
            x2, y2 = bezier(p0, p1, p2, min(1, t + 0.02))
            ang = math.atan2(y2 - y, x2 - x) + math.pi / 2
            wv = wbase * (1 - t) ** 0.8 * 0.5
            L = (x + math.cos(ang) * wv, y + math.sin(ang) * wv)
            R = (x - math.cos(ang) * wv, y - math.sin(ang) * wv)
            if prev is not None:
                tt = (k - 0.5) / seg
                c = lerp((34, 38, 22), col, min(1, tt * 2.4))
                c = lerp(c, tuple(min(255, v + 18) for v in col), max(0, tt - 0.7) * 1.2)
                d.polygon([prev[0], prev[1], R, L], fill=tuple(int(v) for v in c) + (255,))
            prev = (L, R)

    for b in blades:
        draw_blade(*b)

    # seed heads on some tall stalks
    tall = [b for b in blades if b[0] > 520]
    for h, bx, tipx, droop, wbase, col in tall[::2][:18]:
        p0 = (bx, N + 4)
        p1 = (bx + (tipx - bx) * 0.15, N - h * 0.62)
        p2 = (tipx, N - h)
        pts = [bezier(p0, p1, p2, k / 30) for k in range(31)]
        d.line(pts, fill=(160, 140, 84, 255), width=3)
        hx, hy = pts[-1]
        hx0, hy0 = pts[-6]
        ang = math.atan2(hy - hy0, hx - hx0)
        for k in range(26):
            t = k / 25
            x, y = hx0 + (hx - hx0) * 0 + math.cos(ang) * t * 80, hy0 + math.sin(ang) * t * 80
            r = 5.5 * (1 - 0.5 * t)
            side = rng.uniform(-1, 1) * 5
            ox, oy = -math.sin(ang) * side, math.cos(ang) * side
            c = (int(rng.uniform(118, 168)), int(rng.uniform(92, 132)), int(rng.uniform(52, 78)), 255)
            d.ellipse([x + ox - r, y + oy - r * 1.7, x + ox + r, y + oy + r * 1.7], fill=c)
            d.line([(x + ox, y + oy), (x + ox + math.cos(ang) * 16, y + oy + math.sin(ang) * 16)], fill=(176, 150, 96, 255), width=1)

    # a few broad weed leaves (dock) near the base
    for i in range(5):
        a = -math.pi / 2 + rng.uniform(-1.0, 1.0)
        L = rng.uniform(150, 260)
        x0, y0 = cx + rng.normal(0, 30), N + 4
        n = 20
        up, lo = [], []
        for k in range(n + 1):
            t = k / n
            wv = L * 0.17 * math.sin(math.pi * t ** 0.8) ** 0.9
            up.append((t * L, wv))
            lo.append((t * L, -wv))
        ca, sa = math.cos(a), math.sin(a)
        tr = lambda px, py: (x0 + px * ca - py * sa, y0 + px * sa + py * ca)
        c = (int(rng.uniform(52, 72)), int(rng.uniform(70, 88)), int(rng.uniform(34, 44)))
        d.polygon([tr(*p) for p in up + lo[::-1]], fill=c + (255,))
        d.polygon([tr(*p) for p in lo + [(0, 0)]], fill=tuple(int(v * 0.82) for v in c) + (255,))
        d.line([tr(0, 0), tr(L * 0.92, 0)], fill=tuple(min(255, v + 40) for v in c) + (255,), width=3)

    img = down2(canvas)
    rgb, a = split_rgba(img)
    a = np.clip((a - 0.3) * 2.2, 0, 1)
    rgb = rgb * (0.88 + 0.22 * tnoise(512, 512, 40, 3, sy=70))[..., None]
    rgb = mix(rgb, np.array([100, 102, 88], np.float32), np.full(a.shape, 0.08, np.float32))
    save_rgba("T_GrassCard.png", rgb, a, (96, 96, 56))


# ------------------------------------------------------------------ 4. corrugated galvanised sheet + normal map
def make_corrugated():
    W = H = 1024
    period = 64.0
    xx = np.arange(W, dtype=np.float32)[None, :].repeat(H, 0)
    phase = 2 * np.pi * xx / period
    dents = (tnoise(W, H, 300, 3) - 0.5) * 7.0 + (tnoise(W, H, 90, 3) - 0.5) * 1.6
    height = 6.0 * np.sin(phase) + dents
    dhdx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    dhdy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    nrm = np.stack([-dhdx, -dhdy, np.ones_like(dhdx)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    enc = (nrm * 0.5 + 0.5) * 255.0
    save_rgb("T_CorrugatedMetal_Normal.png", enc)

    light = np.array([-0.55, 0.35, 0.75], np.float32)
    light /= np.linalg.norm(light)
    lam = np.clip((nrm * light).sum(-1), 0, 1)
    base = np.array([132, 144, 152], np.float32)
    col = base * (0.42 + 0.85 * lam)[..., None]
    col *= (0.86 + 0.24 * tnoise(W, H, 200, 4, sy=400))[..., None]          # long galvanised sheen variation
    spec = smooth(nrm[..., 2], 0.985, 1.0) * 0.18
    col += spec[..., None] * 255 * np.array([0.8, 0.9, 1.0], np.float32)

    valley = 0.5 - 0.5 * np.sin(phase)                  # 1 in the grooves where water sits
    rn = tnoise(W, H, 200, 5) * 0.5 + tnoise(W, H, 50, 4) * 0.3 + tnoise(W, H, 12, 2) * 0.2
    patch = smooth(rn + 0.10 * valley, 0.60, 0.70)
    heavy = smooth(rn + 0.10 * valley, 0.68, 0.80)
    rust_a = np.array([128, 68, 34], np.float32)
    rust_b = np.array([92, 46, 26], np.float32)
    rust = mix(np.ones_like(col) * rust_a, rust_b, smooth(tnoise(W, H, 30, 4), 0.35, 0.75))
    rust *= (0.8 + 0.4 * tnoise(W, H, 8, 2))[..., None]
    col = mix(col, rust, patch * 0.8)
    col = mix(col, np.array([70, 38, 24], np.float32), heavy * 0.5)

    # rust runs and general grime streaks
    run = smear_down(patch, 70, 6, 0.972) * smooth(tnoise(W, H, 5, 3, sy=240), 0.35, 0.7)
    col = mix(col, np.array([112, 58, 30], np.float32), np.clip(run * 0.4, 0, 0.45))
    grime = vstreaks(W, H, 160, 1, 5)
    col *= (1 - np.clip(grime * 0.5, 0, 0.5) - 0.12 * valley * tnoise(W, H, 60, 3))[..., None]
    # dark soot lines along the groove bottoms
    col *= (1 - 0.10 * smooth(valley, 0.8, 1.0))[..., None]
    save_rgb("T_CorrugatedMetal.png", col)


# ------------------------------------------------------------------ 5. rusted painted steel
def make_rust():
    W = H = 512
    paint = np.array([92, 46, 36], np.float32)
    col = np.ones((H, W, 3), np.float32) * paint
    col *= (0.78 + 0.34 * tnoise(W, H, 128, 4))[..., None]
    col *= (0.92 + 0.14 * tnoise(W, H, 90, 3, sy=8))[..., None]           # old brush marks
    rn = tnoise(W, H, 120, 5) * 0.5 + tnoise(W, H, 36, 4) * 0.3 + tnoise(W, H, 10, 2) * 0.2
    flake = smooth(rn, 0.50, 0.54)                                          # paint lost, rust underneath
    deep = smooth(rn, 0.60, 0.66)
    orange = mix(np.ones_like(col) * np.array([150, 80, 36], np.float32), np.array([96, 50, 28], np.float32),
                 smooth(tnoise(W, H, 18, 4), 0.3, 0.7))
    orange *= (0.75 + 0.5 * tnoise(W, H, 4, 2))[..., None]
    col = mix(col, orange, flake)
    col = mix(col, np.array([58, 32, 22], np.float32), deep * 0.7)
    # lifted paint edges catch light, and cast a small shadow
    edge = np.clip(flake - np.roll(flake, 2, 0), 0, 1) + np.clip(flake - np.roll(flake, 2, 1), 0, 1)
    col = mix(col, np.array([142, 72, 56], np.float32), np.clip(edge * 0.6, 0, 0.55))
    shadow = np.clip(np.roll(flake, 3, 0) - flake, 0, 1)
    col *= (1 - 0.35 * shadow)[..., None]
    pits = smooth(tnoise(W, H, 4, 2), 0.70, 0.84) * (0.3 + flake)
    col = mix(col, np.array([26, 16, 12], np.float32), np.clip(pits, 0, 1) * 0.85)
    run = smear_down(flake, 50, 5, 0.965) * smooth(tnoise(W, H, 4, 3, sy=160), 0.4, 0.7)
    col = mix(col, np.array([112, 58, 28], np.float32), np.clip(run * 0.4, 0, 0.4))
    col *= (1 - np.clip(vstreaks(W, H, 60, 1, 3) * 0.4, 0, 0.4))[..., None]
    save_rgb("T_RustMetal.png", col)


# ------------------------------------------------------------------ 6. kiosk signs
def stain_and_wear(arr, W, H, nstreaks):
    arr = arr * (1 - np.clip(vstreaks_flat(W, H, nstreaks) * 0.5, 0, 0.5))[..., None]
    return arr


def vstreaks_flat(w, h, count):
    acc = np.zeros((h, w), np.float32)
    for _ in range(count):
        x = int(rng.integers(0, w))
        length = int(rng.uniform(0.15, 0.8) * h)
        y0 = int(rng.integers(0, max(1, h - length)))
        wd = int(rng.integers(1, 5))
        fade = np.linspace(1.0, 0.0, length, dtype=np.float32) ** 0.6 * rng.uniform(0.2, 1.0)
        acc[y0:y0 + length, x:x + wd] = np.maximum(acc[y0:y0 + length, x:x + wd], fade[:, None])
    acc = np.asarray(Image.fromarray((acc * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2)), np.float32) / 255.0
    return acc * (0.6 + 0.8 * tnoise(w, h, 64))


def letters_mask(W, H, text, fnt_fn, size, cx, cy, rot, tracking, jit_rot, jit_y, jit_size):
    """Hand-lettered line: every glyph gets its own size, rotation and baseline jitter. Returns a float mask."""
    glyphs = []
    total = 0
    for ch in text:
        s = size * rng.uniform(1 - jit_size, 1 + jit_size)
        f = fnt_fn(int(s))
        adv = f.getlength(ch) + tracking
        glyphs.append((ch, f, adv, s))
        total += adv
    layer = Image.new("L", (W * 2, H * 2), 0)
    x = W - total / 2
    for ch, f, adv, s in glyphs:
        if ch != " ":
            g = Image.new("L", (int(s * 2), int(s * 2)), 0)
            gd = ImageDraw.Draw(g)
            gd.text((s * 0.5, s * 0.4), ch, font=f, fill=255)
            g = g.rotate(rng.uniform(-jit_rot, jit_rot), resample=Image.BICUBIC, center=(s, s))
            layer.paste(255, (int(x - s * 0.5), int(H + rng.uniform(-jit_y, jit_y) - s * 0.9)), g)
        x += adv
    layer = layer.rotate(rot, resample=Image.BICUBIC, center=(W, H))
    layer = layer.crop((W - W // 2 + int(cx - W / 2) * 0 + 0, H - H // 2, W - W // 2 + W, H - H // 2 + H))
    return to_arr(layer)


def paint_mask(m, W, H, dry=0.5):
    """Roughen the edges of a letter mask and add dry-brush gaps and wear."""
    soft = to_arr(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.3)))
    rough = tnoise(W, H, 10, 3)
    out = np.clip((soft + (rough - 0.5) * 0.55 - 0.5) * 4.5 + 0.5, 0, 1)
    brush = tnoise(W, H, 90, 3, sy=3)
    out *= 1 - dry * smooth(brush, 0.62, 0.9)
    out *= np.clip(0.55 + 0.9 * tnoise(W, H, 70, 4), 0, 1)
    return out


def make_kiosk_a():
    W, H = 1024, 320
    # dark weathered planks
    col = np.ones((H, W, 3), np.float32) * np.array([62, 49, 38], np.float32)
    col *= (0.75 + 0.5 * tnoise(W, H, 200, 4))[..., None]
    col *= (0.82 + 0.3 * tnoise(W, H, 220, 3, sy=3))[..., None]          # grain
    for y in (107, 213):
        col[y - 2:y + 2, :, :] *= 0.35
        col[y + 2:y + 4, :, :] *= 1.2
    # paint: cream, uneven
    f = lambda s: font(s, b"Bold Condensed")
    size = 205
    total = sum(f(size).getlength(c) for c in "TABAKI · BRENNA") + 15 * 6
    size = int(size * min(1.0, 930 / total))
    m = letters_mask(W, H, "TABAKI · BRENNA", f, size, W / 2, H / 2, -0.8, 6, 3.2, 9, 0.06)
    mask = paint_mask(m, W, H, 0.55)
    paint = np.array([226, 219, 190], np.float32) * (0.85 + 0.2 * tnoise(W, H, 40, 3))[..., None]
    col = col * (1 - mask[..., None]) + paint * mask[..., None]
    # paint drips under a few letters
    drip = np.zeros((H, W), np.float32)
    ys, xs = np.where(mask > 0.9)
    for _ in range(14):
        i = int(rng.integers(0, len(ys)))
        x, y0 = xs[i], ys[i]
        ln = min(int(rng.uniform(8, 38)), H - y0)
        drip[y0:y0 + ln, x:x + 2] = np.maximum(drip[y0:y0 + ln, x:x + 2], np.linspace(1, 0.3, ln)[:, None])
    col = col * (1 - drip[..., None] * 0.8) + paint * drip[..., None] * 0.8
    # border chips, rust nail streaks, stains
    for nx, ny in ((22, 22), (W - 22, 22), (22, H - 22), (W - 22, H - 22)):
        yy, xx = np.mgrid[0:H, 0:W]
        r = np.hypot(xx - nx, yy - ny)
        col = mix(col, np.array([90, 50, 28], np.float32), np.clip((9 - r) / 3, 0, 1))
    col = stain_and_wear(col, W, H, 60)
    stain = smooth(tnoise(W, H, 220, 4), 0.62, 0.85)
    col = mix(col, np.array([30, 24, 18], np.float32), stain * 0.45)
    save_rgb("T_KioskSign_A.png", col)


def make_kiosk_b():
    W = H = 640
    col = np.ones((H, W, 3), np.float32) * np.array([160, 126, 86], np.float32)
    col *= (0.78 + 0.4 * tnoise(W, H, 160, 5))[..., None]
    col *= (0.92 + 0.14 * tnoise(W, H, 120, 3, sy=3))[..., None]
    col *= (0.94 + 0.10 * tnoise(W, H, 3, 1, sy=60))[..., None]           # corrugated card fibres
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)).astype(np.float32)
    col *= (0.62 + 0.38 * smooth(edge, 0, 60))[..., None]
    # water stains and a coffee ring
    for _ in range(2):
        sx, sy = rng.uniform(80, 560), rng.uniform(80, 560)
        r = np.hypot((xx - sx) / rng.uniform(0.8, 1.3), yy - sy)
        rr = rng.uniform(50, 120)
        col *= (1 - 0.10 * smooth(rr - np.abs(r - rr * 0.9) * 3.0, 0, rr * 0.2))[..., None]
    ring_r = np.hypot(xx - 470, yy - 560)
    col = mix(col, np.array([78, 52, 30], np.float32), np.clip(1 - np.abs(ring_r - 62) / 3.5, 0, 1) * 0.55 * smooth(tnoise(W, H, 40, 2), 0.2, 0.6))
    hand = lambda s: font(s, path=FONT_HAND) if os.path.exists(FONT_HAND) else font(s, b"Bold")
    mask = np.zeros((H, W), np.float32)
    lines = [("CIGARETTES", 0, 128, -2.6, 520), ("VODKA", 0, 322, 1.8, 440), ("SNACKS", 0, 496, -1.4, 430)]
    for text, tx, ty, rot, target in lines:
        size = int(100 * target / (hand(100).getlength(text) + 6 * len(text) * 100 / 130))
        m = letters_mask(W, H, text, hand, size, W / 2, ty, rot, 6, 4.5, 6, 0.05)
        # shift vertically to the requested row
        m = np.roll(m, int(ty - H / 2), axis=0)
        mask = np.maximum(mask, m)
    mask = paint_mask(mask, W, H, 0.18)
    ink = np.array([22, 24, 40], np.float32)
    col = col * (1 - mask[..., None] * 0.93) + ink * mask[..., None] * 0.93
    # marker bleed halo
    halo = to_arr(Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4)))
    col *= (1 - halo * 0.12)[..., None]
    # underline scribble under VODKA
    im = Image.new("L", (W, H), 0)
    dd = ImageDraw.Draw(im)
    pts = [(150 + i * 17, 412 + math.sin(i * 0.9) * 3 + i * 0.15 + rng.normal(0, 1.2)) for i in range(0, 19)]
    dd.line(pts, fill=255, width=5, joint="curve")
    sc = to_arr(im.filter(ImageFilter.GaussianBlur(1.0))) * 0.8
    col = col * (1 - sc[..., None]) + ink * sc[..., None]
    col = stain_and_wear(col, W, H, 14)
    save_rgb("T_KioskSign_B.png", col)


# ------------------------------------------------------------------ 7. window notices
def paper(w, h):
    base = np.array([222, 208, 160], np.float32)
    n = tnoise(w, h, 90, 4)
    col = np.ones((h, w, 3), np.float32) * base * (0.86 + 0.22 * n)[..., None]
    yy, xx = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy)).astype(np.float32)
    col = mix(col, np.array([160, 130, 70], np.float32), (1 - smooth(edge, 0, 30)) * 0.55)
    # fold creases
    col[h // 2 - 1:h // 2 + 1, :, :] *= 0.9
    col[:, w // 2 - 1:w // 2 + 1, :] *= 0.94
    stain = smooth(tnoise(w, h, 80, 3), 0.62, 0.85)
    col = mix(col, np.array([150, 112, 56], np.float32), stain * 0.35)
    return Image.fromarray(np.clip(col, 0, 255).astype(np.uint8))


def bar_text(d, x, y, w, rows, ink, gap=14, h=5):
    for i in range(rows):
        ww = w * rng.uniform(0.55, 1.0) if i % 4 != 3 else w * rng.uniform(0.25, 0.5)
        d.rectangle([x, y + i * gap, x + ww, y + i * gap + h], fill=ink)


def notice_wanted():
    w, h = 290, 420
    im = paper(w, h)
    d = ImageDraw.Draw(im)
    ink = (60, 56, 52)
    d.text((w / 2, 18), "WANTED", font=font(70), fill=(138, 30, 24), anchor="mt")
    d.rectangle([14, 100, w - 14, 104], fill=ink)
    # mugshot: grey rectangle with a head and shoulders silhouette
    d.rectangle([20, 118, 150, 270], fill=(128, 128, 124), outline=ink, width=3)
    d.ellipse([58, 140, 112, 204], fill=(86, 86, 84))
    d.pieslice([30, 200, 140, 300], 180, 360, fill=(86, 86, 84))
    d.rectangle([20, 262, 150, 270], fill=(128, 128, 124))
    d.line([(20, 150), (150, 150)], fill=(150, 150, 146), width=1)
    d.text((160, 118), "NAME", font=font(17, b"Condensed"), fill=ink)
    bar_text(d, 160, 142, 108, 2, (100, 96, 90), 16, 7)
    d.text((160, 182), "HEIGHT", font=font(17, b"Condensed"), fill=ink)
    bar_text(d, 160, 206, 70, 1, (100, 96, 90), 16, 7)
    d.text((160, 228), "MARKS", font=font(17, b"Condensed"), fill=ink)
    bar_text(d, 160, 252, 108, 1, (100, 96, 90), 16, 7)
    # grid table
    x0, y0, cw, rh = 20, 292, 62, 24
    for r in range(5):
        d.line([(x0, y0 + r * rh), (x0 + cw * 4, y0 + r * rh)], fill=ink, width=2 if r in (0, 4) else 1)
    for c in range(5):
        d.line([(x0 + c * cw, y0), (x0 + c * cw, y0 + rh * 4)], fill=ink, width=1)
    for r in range(4):
        for c in range(4):
            if rng.random() < 0.7:
                d.rectangle([x0 + c * cw + 6, y0 + r * rh + 9, x0 + c * cw + 6 + rng.uniform(14, 44), y0 + r * rh + 13], fill=(104, 100, 94))
    d.text((w / 2, h - 22), "REPORT TO THE POST", font=font(15, b"Condensed"), fill=ink, anchor="mm")
    return im


def notice_rules():
    w, h = 320, 410
    im = paper(w, h)
    d = ImageDraw.Draw(im)
    ink = (70, 66, 62)
    d.text((w / 2, 26), "CROSSING RULES", font=font(30, b"SemiBold Condensed"), fill=(52, 50, 48), anchor="mm")
    d.text((w / 2, 52), "BORDER  ·  PROCEDURE", font=font(14, b"Condensed"), fill=ink, anchor="mm")
    d.line([(20, 68), (w - 20, 68)], fill=ink, width=2)
    y = 84
    for sec in range(4):
        d.text((20, y), f"{sec + 1}.", font=font(16, b"SemiBold Condensed"), fill=(52, 50, 48))
        bar_text(d, 46, y + 3, w - 70, 4, (118, 114, 108), 14, 6)
        y += 78
    # red approval stamp
    st = Image.new("RGBA", (130, 130), (0, 0, 0, 0))
    sd = ImageDraw.Draw(st)
    sd.ellipse([6, 6, 124, 124], outline=(150, 40, 36, 200), width=5)
    sd.ellipse([20, 20, 110, 110], outline=(150, 40, 36, 170), width=2)
    sd.text((65, 65), "PST-3", font=font(30), fill=(150, 40, 36, 210), anchor="mm")
    st = st.rotate(18, resample=Image.BICUBIC)
    im.paste(st, (170, 262), st)
    return im


def notice_calendar():
    w, h = 230, 270
    im = paper(w, h)
    d = ImageDraw.Draw(im)
    ink = (64, 60, 56)
    d.rectangle([0, 0, w, 54], fill=(58, 72, 96))
    # March 1993 (the game date). Invented month and weekday words, with the English month and year beneath.
    d.text((w / 2, 28), "1993", font=font(46), fill=(224, 218, 196), anchor="mm")
    d.text((w / 2, 68), "MARVEN", font=font(19, b"SemiBold Condensed"), fill=ink, anchor="mm")
    d.text((w / 2, 86), "MARCH 1993", font=font(11, b"Condensed"), fill=(110, 104, 98), anchor="mm")
    cw, ch = 30, 27
    x0, y0 = 10, 104
    for i, dn in enumerate(("PEL", "DOV", "STR", "KAN", "VUS", "ZOR", "NIM")):
        d.text((x0 + i * cw + cw / 2, y0), dn, font=font(11, b"Condensed"), fill=(138, 36, 30) if i > 4 else ink, anchor="mm")
    for day in range(1, 32):
        idx = day - 1                                   # 1 March 1993 was a Monday
        r, c = idx // 7, idx % 7
        d.text((x0 + c * cw + cw / 2, y0 + 20 + r * ch), str(day), font=font(16, b"Condensed"), fill=(138, 36, 30) if c > 4 else ink, anchor="mm")
    # the 16th (a Tuesday) circled in red pen: two slightly uneven loops
    r16, c16 = 15 // 7, 15 % 7
    cx, cy = x0 + c16 * cw + cw / 2, y0 + 20 + r16 * ch
    pen = (190, 28, 22)
    d.ellipse([cx - 14, cy - 12, cx + 14, cy + 12], outline=pen, width=2)
    d.ellipse([cx - 12, cy - 13, cx + 15, cy + 11], outline=pen, width=2)
    return im


def place_paper(canvas, im, pos, rot, alpha=235):
    rgba = im.convert("RGBA")
    a = np.full((rgba.height, rgba.width), alpha, np.uint8)
    cut = rng.integers(2, 6)
    a[:cut, :cut] = 0
    a[-cut:, -cut:] = 0
    a[:cut, -cut:] = 0
    rgba.putalpha(Image.fromarray(a))
    rgba = rgba.convert("RGBa").rotate(rot, resample=Image.BICUBIC, expand=True).convert("RGBA")
    # soft drop shadow so the paper sits on the glass
    sh = Image.new("RGBA", rgba.size, (0, 0, 0, 0))
    sh.putalpha(rgba.getchannel("A").point(lambda v: int(v * 0.25)))
    sh = sh.filter(ImageFilter.GaussianBlur(3))
    canvas.alpha_composite(sh, (pos[0] + 3, pos[1] + 4))
    canvas.alpha_composite(rgba, pos)
    return rgba.size


def tape(canvas, cx, cy, rot):
    t = Image.new("RGBA", (74, 26), (0, 0, 0, 0))
    td = ImageDraw.Draw(t)
    td.rectangle([0, 0, 73, 25], fill=(214, 196, 138, 150))
    td.rectangle([0, 4, 73, 8], fill=(238, 224, 170, 80))
    for i in range(0, 74, 6):                                     # torn ends
        td.line([(0, i % 26), (3, (i + 3) % 26)], fill=(0, 0, 0, 0))
    t = t.rotate(rot, resample=Image.BICUBIC, expand=True)
    canvas.alpha_composite(t, (int(cx - t.width / 2), int(cy - t.height / 2)))


def make_notices():
    W, H = 1024, 512
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    w1 = place_paper(canvas, notice_wanted(), (26, 40), 2.5)
    place_paper(canvas, notice_rules(), (366, 30), -2.0)
    place_paper(canvas, notice_calendar(), (746, 72), 3.0)
    # a small scrap note
    scrap = paper(150, 90)
    sd = ImageDraw.Draw(scrap)
    sd.text((75, 24), "BREAK", font=font(30), fill=(70, 66, 62), anchor="mm")
    sd.text((75, 60), "13:00 - 14:00", font=font(20, b"Condensed"), fill=(70, 66, 62), anchor="mm")
    place_paper(canvas, scrap, (780, 366), -4.0)
    for cx, cy, r in ((38, 52, 35), (310, 46, -40), (380, 42, 38), (672, 40, -35), (760, 84, 40), (960, 80, -38),
                      (790, 372, 35), (918, 366, -40)):
        tape(canvas, cx, cy, r)
    rgb, a = split_rgba(canvas)
    save_rgba("T_WindowNotices.png", rgb, a, (200, 184, 138))


# ------------------------------------------------------------------ 8. booth mural: faded star under tricolour brush stripes
def make_mural():
    W = H = 1024
    S = 2
    st = Image.new("L", (W * S, H * S), 0)
    sd = ImageDraw.Draw(st)
    cx, cy, R = 512 * S, 500 * S, 500 * S
    pts = []
    for i in range(10):
        ang = -math.pi / 2 + i * math.pi / 5
        rr = R if i % 2 == 0 else R * 0.382
        pts.append((cx + math.cos(ang) * rr, cy + math.sin(ang) * rr))
    sd.polygon(pts, fill=255)
    star_a = to_arr(st.resize((W, H), Image.BOX))
    star_a *= 0.55 + 0.45 * smooth(tnoise(W, H, 120, 4), 0.2, 0.6)           # faded, peeled
    star_a *= 1 - 0.55 * smooth(tnoise(W, H, 40, 4), 0.66, 0.8)
    scol = np.ones((H, W, 3), np.float32) * np.array([150, 34, 30], np.float32)
    scol *= (0.75 + 0.4 * tnoise(W, H, 80, 4))[..., None]
    scol = mix(scol, np.array([186, 120, 104], np.float32), smooth(tnoise(W, H, 60, 3), 0.6, 0.85) * 0.22)  # sun-bleached
    scol = mix(scol, np.array([90, 40, 34], np.float32), smooth(tnoise(W, H, 200, 3), 0.65, 0.9) * 0.4)    # grime
    rgb = scol * star_a[..., None]                     # premultiplied accumulators
    alpha = star_a.copy()

    bands = [(470, 650, (0x2E, 0x6E, 0x6A)), (630, 810, (0xD9, 0xD6, 0xCF)), (790, 960, (0xC0, 0x8A, 0x2E))]
    xs = np.arange(W, dtype=np.float32)
    for y0, y1, base in bands:
        y = y0 - 6
        while y < y1 - 14:
            sh = int(rng.integers(30, 46))
            x0 = int(rng.integers(20, 90))
            x1 = int(rng.integers(900, 1010))
            c = np.array(base, np.float32) * rng.uniform(0.94, 1.06)
            for r in range(sh):
                yy = y + r
                if not 0 <= yy < H:
                    continue
                bristle = rng.random()
                end_r = x1 - rng.random() ** 2 * 130
                start_r = x0 + rng.random() ** 2 * 50
                ramp = np.clip((end_r - xs) / (50 + rng.random() * 90), 0, 1) * np.clip((xs - start_r) / 18, 0, 1)
                wob = np.convolve(rng.random(W + 24), np.ones(25) / 25, "valid")[:W]
                a_row = ramp * (0.82 + 0.18 * bristle) * (1 - 0.45 * smooth(wob, 0.56, 0.64))
                shade = 0.93 + 0.14 * bristle
                if r < 3 or r > sh - 4:
                    a_row *= 0.55
                rgb[yy] = rgb[yy] * (1 - a_row[:, None]) + c * shade * a_row[:, None]
                alpha[yy] = alpha[yy] + a_row - alpha[yy] * a_row
            y += 22

    # drips running down from the bottom edge of every band
    dl = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dl)
    for y0, y1, base in bands:
        for _ in range(11):
            x = rng.uniform(40, 984)
            ln = rng.uniform(40, 140) if y1 < 900 else rng.uniform(20, 50)
            wd = rng.uniform(5, 11)
            ys = y1 - 24
            pts = [((x + math.sin(k * 0.5) * 1.2) * S, (ys + k * ln / 12) * S) for k in range(13)]
            dd.line(pts, fill=base + (255,), width=int(wd * S), joint="curve")
            ex, ey = pts[-1]
            dd.ellipse([ex - wd * 0.8 * S, ey - wd * 0.8 * S, ex + wd * 0.8 * S, ey + wd * 1.1 * S], fill=base + (255,))
    dl = dl.convert("RGBa").resize((W, H), Image.BOX).convert("RGBA")
    drgb, da = split_rgba(dl)
    da *= 0.95
    rgb = rgb * (1 - da[..., None]) + drgb * da[..., None]
    alpha = alpha + da - alpha * da
    final = rgb / np.maximum(alpha, 1e-4)[..., None]
    # old paint: grime + weathering over the stripes
    final *= (0.86 + 0.18 * tnoise(W, H, 100, 4))[..., None]
    final *= (1 - np.clip(vstreaks_flat(W, H, 40) * 0.25, 0, 0.3))[..., None]
    final = mix(final, np.array([110, 100, 86], np.float32), np.full((H, W), 0.08, np.float32))
    save_rgba("T_BoothMural.png", final, alpha, (110, 100, 90))


# ------------------------------------------------------------------ 9. asphalt crack decal (tiles)
def make_cracks():
    W = H = 1024
    S = 2
    img = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(img)

    def seg(x1, y1, x2, y2, wd):
        wi = max(1, int(wd * S))
        for dx in (-W, 0, W):
            for dy in (-H, 0, H):
                a = ((x1 + dx) * S, (y1 + dy) * S)
                b = ((x2 + dx) * S, (y2 + dy) * S)
                if max(a[0], b[0]) < -20 or min(a[0], b[0]) > W * S + 20 or max(a[1], b[1]) < -20 or min(a[1], b[1]) > H * S + 20:
                    continue
                d.line([a, b], fill=255, width=wi)
                d.ellipse([b[0] - wi / 2, b[1] - wi / 2, b[0] + wi / 2, b[1] + wi / 2], fill=255)

    def crack(x, y, ang, length, wd, depth):
        done = 0.0
        while done < length and wd > 0.35:
            step = rng.uniform(5, 13)
            ang += rng.normal(0, 0.28)
            nx, ny = x + math.cos(ang) * step, y + math.sin(ang) * step
            seg(x, y, nx, ny, wd)
            x, y = nx, ny
            done += step
            wd *= 0.992 - 0.003 * (1 - length / 900)
            if depth < 3 and rng.random() < 0.07:
                crack(x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.2), (length - done) * rng.uniform(0.3, 0.6), wd * 0.6, depth + 1)

    for i in range(6):
        crack(rng.uniform(0, W), rng.uniform(0, H), rng.uniform(0, 2 * math.pi), rng.uniform(450, 1100), rng.uniform(4.0, 7.0), 0)
    for i in range(6):
        crack(rng.uniform(0, W), rng.uniform(0, H), rng.uniform(0, 2 * math.pi), rng.uniform(120, 320), rng.uniform(2.2, 3.4), 1)

    cr = to_arr(img.resize((W, H), Image.BOX))
    rough = tnoise(W, H, 16, 4)
    crack_a = np.clip((cr + (rough - 0.5) * 0.35 - 0.1) * 1.6, 0, 1)
    crack_a = np.clip(wblur(crack_a, 1) * 1.15, 0, 1)

    # tar-sealed lines: periodic wobble so they close seamlessly
    tar = np.zeros((H, W), np.float32)
    yy = np.arange(H, dtype=np.float32)
    xx = np.arange(W, dtype=np.float32)[None, :]
    for x0, k1, k2 in ((260, 2, 5), (780, 1, 3)):
        p1, p2 = rng.uniform(0, 6.28, 2)
        cx = x0 + 22 * np.sin(2 * np.pi * k1 * yy / H + p1) + 9 * np.sin(2 * np.pi * k2 * yy / H + p2)
        wd = 6.0 + 2.4 * np.sin(2 * np.pi * 3 * yy / H + p1 * 2) + 1.2 * np.sin(2 * np.pi * 11 * yy / H + p2)
        dist = np.abs(xx - cx[:, None])
        line = np.clip((wd[:, None] - dist) / 1.4 + 0.5, 0, 1)
        tar = np.maximum(tar, line)
    tar *= 0.9 + 0.1 * tnoise(W, H, 8, 2)
    tar *= smooth(tnoise(W, H, 4, 2, sy=60), 0.05, 0.3)          # patchy where the sealant wore away
    tar = np.clip(tar, 0, 1)

    alpha = np.maximum(crack_a, tar * 0.93)
    cc = np.ones((H, W, 3), np.float32) * np.array([12, 12, 13], np.float32)
    cc = cc * (0.8 + 0.5 * tnoise(W, H, 6, 3))[..., None]
    tarcol = np.ones((H, W, 3), np.float32) * np.array([30, 30, 33], np.float32) * (0.8 + 0.5 * tnoise(W, H, 40, 3, sy=10))[..., None]
    sheen = smooth(tnoise(W, H, 30, 3, sy=100), 0.62, 0.9)
    tarcol = mix(tarcol, np.array([66, 68, 74], np.float32), sheen * 0.35)
    rgb = mix(cc, tarcol, np.clip(tar / np.maximum(alpha, 1e-3), 0, 1))
    save_rgba("T_AsphaltCracks.png", rgb, alpha, (14, 14, 15))


if __name__ == "__main__":
    # Optional: pass texture names after the output dir (for example "leaves") to regenerate only those.
    # make_leaves uses its own generator, so a full run shifts the shared seed stream for the textures after it.
    only = set(sys.argv[2:])
    for name, fn in (("bark", make_bark), ("leaves", make_leaves), ("grass", make_grass),
                     ("corrugated", make_corrugated), ("rust", make_rust), ("kiosk_a", make_kiosk_a),
                     ("kiosk_b", make_kiosk_b), ("notices", make_notices), ("mural", make_mural),
                     ("cracks", make_cracks)):
        if not only or name in only:
            fn()
