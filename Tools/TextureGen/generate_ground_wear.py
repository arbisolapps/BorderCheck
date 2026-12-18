"""Ground wear and wall bills for BorderCheck (all original, no downloads).

Writes into the output directory given as the first argument:
  T_OilStains.png   1024x1024  2x2 atlas of oil and fuel stains on transparency (dark core, thin spreading rim)
  T_Poster_A.png    512x768    faded customs notice: invented local language over English, pasted bill
  T_Poster_B.png    512x768    faded public notice with a simple printed emblem, invented local language

Needs Pillow, numpy and the Windows Bahnschrift font. Fixed seed, so re-runs are identical.
Run: python -I -X utf8 generate_ground_wear.py <out_dir>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT = "C:/Windows/Fonts/bahnschrift.ttf"
rng = np.random.default_rng(7213)


def font(size, variation=b"Bold Condensed"):
    f = ImageFont.truetype(FONT, size)
    try:
        f.set_variation_by_name(variation)
    except (OSError, ValueError):
        pass
    return f


def blobs(w, h, count, rmin, rmax, cx, cy, spread, blur=6, stretch=0.8):
    """Soft union of random discs round (cx, cy): the body of a stain."""
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        r = rng.uniform(rmin, rmax)
        x = cx + rng.normal(0, spread)
        y = cy + rng.normal(0, spread * stretch)
        d.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return np.asarray(img.filter(ImageFilter.GaussianBlur(blur)), np.float32) / 255.0


def grain(w, h, scale):
    small = rng.random((max(2, h // scale), max(2, w // scale))).astype(np.float32)
    return np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255.0


def oil_cell(size, seed_shift):
    body = blobs(size, size, 22 + seed_shift * 4, size * 0.03, size * 0.1, size / 2, size / 2, size * 0.1, blur=16, stretch=1.6)
    drips = blobs(size, size, 12, size * 0.01, size * 0.03, size / 2, size / 2, size * 0.09, blur=5, stretch=2.2)
    mask = np.clip(body * 1.3 + drips * 0.6, 0, 1)
    noise = grain(size, size, 18) * 0.5 + grain(size, size, 5) * 0.5
    core = np.clip((mask - 0.45) * 2.2, 0, 1)
    alpha = np.clip(mask * (0.6 + 0.4 * noise), 0, 1) * 0.72
    # Rim: oil spreading thin at the edge reads browner and fainter than the black core.
    rim = np.clip(mask * 4 - 0.2, 0, 1) * (1 - core)
    rgb = np.zeros((size, size, 3), np.float32)
    rgb[..., 0] = 14 + 26 * rim
    rgb[..., 1] = 13 + 20 * rim
    rgb[..., 2] = 12 + 12 * rim
    # Fade to nothing before the cell border, so no stain is cut off by its neighbour in the atlas.
    yy, xx = np.mgrid[0:size, 0:size]
    r = np.hypot(xx - size / 2, yy - size / 2) / size
    alpha *= np.clip((0.48 - r) / 0.12, 0, 1)
    edge = (alpha < 0.02)
    alpha[edge] = 0
    return np.dstack([rgb, alpha * 255])


def oil_stains(out):
    cell = 512
    atlas = np.zeros((cell * 2, cell * 2, 4), np.float32)
    for i in range(4):
        y, x = divmod(i, 2)
        atlas[y * cell:(y + 1) * cell, x * cell:(x + 1) * cell] = oil_cell(cell, i)
    Image.fromarray(atlas.astype(np.uint8), "RGBA").save(os.path.join(out, "T_OilStains.png"))


def paper(w, h, tint):
    base = np.ones((h, w, 3), np.float32) * np.array(tint, np.float32)
    base *= (0.94 + 0.07 * grain(w, h, 40))[..., None]
    # Rain-washed streaks and a dirty lower edge.
    streak = grain(w, 1, 6)[0][None, :] * np.linspace(0.6, 1.0, h)[:, None]
    base *= (0.9 + 0.1 * streak)[..., None]
    base *= np.linspace(1.0, 0.78, h)[:, None, None]
    return base


def text(img, s, size, y, colour, variation=b"Bold Condensed"):
    d = ImageDraw.Draw(img)
    f = font(size, variation)
    tw = d.textlength(s, font=f)
    d.text(((img.width - tw) / 2, y), s, font=f, fill=colour)


def torn(arr):
    """Ragged edges and a torn corner: alpha cut-out, then wear on the ink."""
    h, w = arr.shape[:2]
    a = np.ones((h, w), np.float32)
    edge = grain(w, h, 3)
    border = np.minimum.reduce([np.arange(w)[None, :] * np.ones((h, 1)), (w - 1 - np.arange(w))[None, :] * np.ones((h, 1)),
                               np.arange(h)[:, None] * np.ones((1, w)), (h - 1 - np.arange(h))[:, None] * np.ones((1, w))])
    a[border < 4 + edge * 10] = 0
    yy, xx = np.mgrid[0:h, 0:w]
    a[(xx > w * 0.72) & (yy < (xx - w * 0.72) * 0.9 + 6 * edge)] = 0
    return np.dstack([arr, a * 255])


def poster_a(out):
    w, h = 512, 768
    img = Image.fromarray(paper(w, h, (214, 204, 178)).astype(np.uint8))
    d = ImageDraw.Draw(img)
    d.rectangle((0, 0, w, 150), fill=(128, 38, 30))
    text(img, "VELNA!", 104, 18, (232, 222, 200))
    text(img, "NOTICE", 40, 196, (40, 34, 30), b"Bold")
    text(img, "Tovren ka valvor", 42, 270, (40, 34, 30))
    text(img, "dekla vamorska ostren", 42, 318, (40, 34, 30))
    text(img, "All goods and currency", 30, 392, (70, 62, 54), b"Bold")
    text(img, "must be declared", 30, 430, (70, 62, 54), b"Bold")
    d.line((60, 500, w - 60, 500), fill=(128, 38, 30), width=6)
    text(img, "VAMORSK", 64, 530, (40, 34, 30))
    text(img, "CUSTOMS SERVICE", 28, 610, (70, 62, 54), b"Bold")
    arr = np.asarray(img, np.float32)
    # Ink fade where the sun and rain have had it.
    arr = arr * 0.82 + np.array([214, 204, 178], np.float32) * 0.18 * (0.6 + 0.4 * grain(w, h, 30))[..., None]
    Image.fromarray(torn(arr).astype(np.uint8), "RGBA").save(os.path.join(out, "T_Poster_A.png"))


def poster_b(out):
    w, h = 512, 768
    img = Image.fromarray(paper(w, h, (196, 206, 196)).astype(np.uint8))
    d = ImageDraw.Draw(img)
    cx, cy = w // 2, 250
    d.ellipse((cx - 150, cy - 150, cx + 150, cy + 150), fill=(36, 74, 58))
    d.polygon([(cx, cy - 110), (cx + 34, cy - 20), (cx + 120, cy - 20), (cx + 50, cy + 34), (cx + 76, cy + 120),
               (cx, cy + 66), (cx - 76, cy + 120), (cx - 50, cy + 34), (cx - 120, cy - 20), (cx - 34, cy - 20)],
              fill=(214, 186, 96))
    text(img, "ORVENA", 92, 440, (36, 74, 58))
    text(img, "KERNEDA", 92, 530, (36, 74, 58))
    text(img, "AN HONEST BORDER", 32, 650, (60, 66, 60), b"Bold")
    arr = np.asarray(img, np.float32)
    arr = arr * 0.78 + np.array([196, 206, 196], np.float32) * 0.22 * (0.6 + 0.4 * grain(w, h, 26))[..., None]
    Image.fromarray(torn(arr).astype(np.uint8), "RGBA").save(os.path.join(out, "T_Poster_B.png"))


if __name__ == "__main__":
    out_dir = sys.argv[1]
    os.makedirs(out_dir, exist_ok=True)
    oil_stains(out_dir)
    poster_a(out_dir)
    poster_b(out_dir)
