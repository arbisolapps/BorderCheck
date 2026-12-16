"""Generate the hand-made textures for the BorderPost inspection post (signs, hazard stripes, chain-link).

Usage: python -I Tools/TextureGen/generate_post_textures.py <output dir>
Output goes to Assets/_Project/Art/Textures/Generated. Re-running overwrites the PNGs with the same result (fixed seed).
Needs Pillow + numpy and the Windows Bahnschrift font (Latin + Cyrillic).
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = sys.argv[1]
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
rng = np.random.default_rng(1991)


def font(size, variation=b"Bold Condensed"):
    f = ImageFont.truetype(FONT, size)
    f.set_variation_by_name(variation)
    return f


def noise(w, h, scale, octaves=4):
    """Cheap value noise in [0,1]: sum of upscaled random grids."""
    acc = np.zeros((h, w), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        gw, gh = max(2, w // (scale >> o or 1)), max(2, h // (scale >> o or 1))
        grid = Image.fromarray((rng.random((gh, gw)) * 255).astype(np.uint8))
        acc += np.asarray(grid.resize((w, h), Image.BICUBIC), np.float32) / 255.0 * amp
        total += amp
        amp *= 0.5
    return acc / total


def streaks(w, h, count, strength):
    """Vertical rain-run grime from the top edge."""
    acc = np.zeros((h, w), np.float32)
    for _ in range(count):
        x = int(rng.integers(0, w))
        length = int(rng.uniform(0.2, 1.0) * h)
        width = int(rng.integers(1, 5))
        fade = np.linspace(1.0, 0.0, length, dtype=np.float32) ** 0.6 * rng.uniform(0.2, 1.0)
        acc[:length, x:x + width] = np.maximum(acc[:length, x:x + width], fade[:, None])
    acc = np.asarray(Image.fromarray((acc * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5)), np.float32) / 255.0
    return acc * strength * (0.6 + 0.8 * noise(w, h, 64))


def save(name, arr):
    path = os.path.join(OUT, name)
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(path, optimize=True)
    print("wrote", path)


def hazard(w, h, period, worn=0.35):
    yy, xx = np.mgrid[0:h, 0:w]
    band = ((xx + yy) // (period // 2)) % 2 == 0
    col = np.where(band[..., None], np.array([212, 160, 32], np.float32), np.array([24, 22, 20], np.float32))
    wear = noise(w, h, 64) * worn
    return col * (1.0 - wear[..., None]) + np.array([120, 116, 108], np.float32) * wear[..., None]


# ------------------------------------------------------------ fascia: old word painted over, new word stencilled on top
W, H = 2048, 192
base = np.array([168, 166, 156], np.float32)
img = np.ones((H, W, 3), np.float32) * base
img *= (0.82 + 0.25 * noise(W, H, 256))[..., None]

text_layer = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(text_layer)
f_old = font(132)
bbox = d.textbbox((0, 0), "ТАМОЖНЯ", font=f_old)
d.text(((W - (bbox[2] - bbox[0])) // 2, 18 - bbox[1]), "ТАМОЖНЯ", font=f_old, fill=255)
old = np.asarray(text_layer, np.float32) / 255.0
img = img * (1 - old[..., None] * 0.85) + np.array([150, 36, 28], np.float32) * old[..., None] * 0.85

# Rough grey paint-over patch, a little wider than the old word, with brushy edges
patch = Image.new("L", (W, H), 0)
pd = ImageDraw.Draw(patch)
x0, x1 = (W - (bbox[2] - bbox[0])) // 2 + 70, (W + (bbox[2] - bbox[0])) // 2 + 60  # first old letter left uncovered
for i in range(40):
    y = 8 + i * 4
    pd.rectangle([x0 + int(rng.integers(-25, 25)), y, x1 + int(rng.integers(-25, 25)), y + 6], fill=255)
patch = np.asarray(patch.filter(ImageFilter.GaussianBlur(2)), np.float32) / 255.0
paint = np.array([128, 132, 124], np.float32) * (0.92 + 0.12 * noise(W, H, 128))[..., None]
cover = patch * 0.86  # the old red still ghosts through
img = img * (1 - cover[..., None]) + paint * cover[..., None]

# New stencil word on the patch
new_layer = Image.new("L", (W, H), 0)
nd = ImageDraw.Draw(new_layer)
f_new = font(104, b"Bold")
nb = nd.textbbox((0, 0), "C U S T O M S", font=f_new)
nd.text(((W - (nb[2] - nb[0])) // 2, 34 - nb[1]), "C U S T O M S", font=f_new, fill=255)
# stencil bridges: thin horizontal gaps through the letters
arr = np.asarray(new_layer, np.float32) / 255.0
arr[86:92, :] *= 0.0
arr *= np.clip(0.75 + 0.5 * noise(W, H, 32), 0, 1)
img = img * (1 - arr[..., None]) + np.array([26, 26, 24], np.float32) * arr[..., None]

# hazard band along the bottom edge, then grime streaks over everything
img[H - 30:, :, :] = hazard(W, 30, 60)
img *= (1 - streaks(W, H, 160, 0.45))[..., None]
save("T_Fascia_Customs.png", img)

# ------------------------------------------------------------ tiling hazard stripes (column bases, island ends, barrier post)
save("T_HazardStripes.png", hazard(256, 256, 128))

# ------------------------------------------------------------ enamel booth plate
W, H = 512, 256
img = np.ones((H, W, 3), np.float32) * np.array([30, 52, 92], np.float32)
layer = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(layer)
d.rounded_rectangle([10, 10, W - 11, H - 11], radius=18, outline=255, width=8)
f = font(128)
b = d.textbbox((0, 0), "КПП-3", font=f)
d.text(((W - (b[2] - b[0])) // 2, (H - (b[3] - b[1])) // 2 - b[1]), "КПП-3", font=f, fill=255)
t = np.asarray(layer, np.float32) / 255.0
img = img * (1 - t[..., None]) + np.array([226, 224, 214], np.float32) * t[..., None]
chips = (noise(W, H, 32, 3) > 0.66).astype(np.float32)  # chipped enamel showing rust
img = img * (1 - chips[..., None]) + np.array([92, 52, 30], np.float32) * chips[..., None]
img *= (1 - streaks(W, H, 30, 0.35))[..., None]
save("T_BoothPlate.png", img)

# ------------------------------------------------------------ STOP disc with alpha
S = 256
rgba = np.zeros((S, S, 4), np.float32)
yy, xx = np.mgrid[0:S, 0:S]
r = np.hypot(xx - S / 2 + 0.5, yy - S / 2 + 0.5)
rgba[..., 3] = (r < S / 2 - 2) * 255
rgba[..., :3] = np.where((r > S / 2 - 18)[..., None], [222, 220, 210], [168, 30, 26])
layer = Image.new("L", (S, S), 0)
d = ImageDraw.Draw(layer)
f = font(84)
b = d.textbbox((0, 0), "STOP", font=f)
d.text(((S - (b[2] - b[0])) // 2 - b[0], (S - (b[3] - b[1])) // 2 - b[1]), "STOP", font=f, fill=255)
t = np.asarray(layer, np.float32)[..., None] / 255.0
rgba[..., :3] = rgba[..., :3] * (1 - t) + np.array([230, 228, 220]) * t
rgba[..., :3] *= (0.8 + 0.25 * noise(S, S, 64))[..., None]
save("T_StopSign.png", rgba)

# ------------------------------------------------------------ chain-link mesh (alpha-clipped, tiles 1 m per repeat)
S = 256
rgba = np.zeros((S, S, 4), np.float32)
yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
cell = S / 4
u = np.mod(xx + yy, cell)
v = np.mod(xx - yy, cell)
wire = (np.minimum(u, cell - u) < 2.2) | (np.minimum(v, cell - v) < 2.2)
rgba[..., 3] = wire * 255
rgba[..., :3] = np.array([118, 116, 108]) * (0.7 + 0.4 * noise(S, S, 32))[..., None]
rust = noise(S, S, 64) > 0.62
rgba[..., :3] = np.where(rust[..., None], [104, 62, 36], rgba[..., :3])
save("T_ChainLink.png", rgba)

# ------------------------------------------------------------ entry sign: old enamel board facing incoming traffic
W, H = 1024, 410
img = np.ones((H, W, 3), np.float32) * np.array([38, 66, 52], np.float32)
img *= (0.85 + 0.25 * noise(W, H, 128))[..., None]
layer = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(layer)
d.rectangle([14, 14, W - 15, H - 15], outline=255, width=9)
for text, y, size in (("ПОГРАНИЧНЫЙ", 70, 132), ("КОНТРОЛЬ", 225, 132)):
    f = font(size)
    b = d.textbbox((0, 0), text, font=f)
    d.text(((W - (b[2] - b[0])) // 2 - b[0], y - b[1]), text, font=f, fill=255)
t = np.asarray(layer, np.float32) / 255.0
t *= np.clip(0.7 + 0.6 * noise(W, H, 48), 0, 1)  # faded paint
img = img * (1 - t[..., None]) + np.array([214, 210, 196], np.float32) * t[..., None]
chips = (noise(W, H, 40, 3) > 0.7).astype(np.float32)
img = img * (1 - chips[..., None]) + np.array([96, 56, 32], np.float32) * chips[..., None]
img *= (1 - streaks(W, H, 70, 0.4))[..., None]
save("T_Sign_BorderControl.png", img)
