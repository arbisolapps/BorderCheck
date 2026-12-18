"""Border signage textures for BorderCheck.

Writes into the output directory given as the first argument:
  T_Sign_StateBorder.png   Old enamel "ORVÁSKA KERNEDA" (invented local language) board with a newer English "STATE BORDER" strip.
  T_Sign_Customs.png       Enamel "VAMORSK / CUSTOMS" fascia sign for the customs office.
  T_Sign_Inspection.png    Small "PREZVOD / INSPECTION" lane sign for the pit bay.
  T_BorderPost.png         Red and green bands of an old border post, chipped to bare concrete.
  T_Board_*.png            Enamel name boards for the compound buildings (invented local word over English), added 2026-12-19.

Needs Pillow, numpy and the Windows Bahnschrift font. Fixed seed, so re-runs are identical.
Run: python -I -X utf8 generate_border_signs.py <out_dir>
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT = "C:/Windows/Fonts/bahnschrift.ttf"
rng = np.random.default_rng(5521)


def font(size, variation=b"Bold Condensed"):
    f = ImageFont.truetype(FONT, size)
    f.set_variation_by_name(variation)
    return f


def noise(w, h, cells, octaves=4):
    out = np.zeros((h, w), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        gx, gy = max(2, int(cells * 2 ** o * w / max(w, h))), max(2, int(cells * 2 ** o * h / max(w, h)))
        g = (rng.random((gy, gx)) * 255).astype(np.uint8)
        out += np.asarray(Image.fromarray(g).resize((w, h), Image.BICUBIC), np.float32) / 255.0 * amp
        total += amp
        amp *= 0.5
    return out / total


def text_mask(w, h, text, size, cy, variation=b"Bold Condensed", tracking=0):
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    f = font(size, variation)
    if tracking:
        widths = [d.textbbox((0, 0), ch, font=f)[2] for ch in text]
        total = sum(widths) + tracking * (len(text) - 1)
        x = (w - total) / 2
        for ch, cw in zip(text, widths):
            b = d.textbbox((0, 0), ch, font=f)
            d.text((x, cy - (b[1] + b[3]) / 2), ch, font=f, fill=255)
            x += cw + tracking
    else:
        b = d.textbbox((0, 0), text, font=f)
        d.text(((w - (b[2] - b[0])) / 2 - b[0], cy - (b[1] + b[3]) / 2), text, font=f, fill=255)
    return np.asarray(img, np.float32) / 255.0


def streaks(w, h, count, strength):
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    for _ in range(count):
        x = rng.uniform(0, w)
        y0 = rng.uniform(-0.1, 0.6) * h
        d.line([(x, y0), (x + rng.normal(0, 3), y0 + rng.uniform(0.2, 0.9) * h)], fill=int(rng.uniform(60, 255)), width=int(rng.uniform(2, 7)))
    a = np.asarray(img.filter(ImageFilter.GaussianBlur(3)), np.float32) / 255.0
    return a * strength


def enamel(w, h, colour, chips_amount):
    """Enamel board colour with rust chips and grime; returns (rgb, chip mask)."""
    rgb = np.ones((h, w, 3), np.float32) * np.array(colour, np.float32)
    rgb *= (0.86 + 0.2 * noise(w, h, 6))[..., None]
    chips = (noise(w, h, 24, 3) > 1.0 - chips_amount).astype(np.float32)
    edge = np.zeros((h, w), np.float32)
    edge[:10, :] = edge[-10:, :] = 1
    edge[:, :10] = edge[:, -10:] = 1
    chips = np.maximum(chips, edge * (noise(w, h, 40, 2) > 0.45))
    rust = np.array([98, 56, 32], np.float32) * (0.8 + 0.4 * noise(w, h, 30, 2))[..., None]
    rgb = rgb * (1 - chips[..., None]) + rust * chips[..., None]
    return rgb, chips


def paint(rgb, mask, colour, chips):
    m = mask * (1 - chips)
    return rgb * (1 - m[..., None]) + np.array(colour, np.float32) * m[..., None]


def finish(rgb, w, h, grime):
    rgb = rgb * (1 - streaks(w, h, int(w / 12), grime))[..., None]
    return np.clip(rgb, 0, 255).astype(np.uint8)


def save(out, name, rgb):
    Image.fromarray(rgb, "RGB").save(os.path.join(out, name))


def state_border(out):
    w, h = 1024, 384
    rgb, chips = enamel(w, h, (128, 30, 26), 0.06)
    frame = np.zeros((h, w), np.float32)
    frame[18:26, 18:-18] = frame[-26:-18, 18:-18] = 1
    frame[18:-18, 18:26] = frame[18:-18, -26:-18] = 1
    rgb = paint(rgb, frame, (226, 220, 204), chips)
    rgb = paint(rgb, text_mask(w, h, "ORVÁSKA", 104, 92), (232, 226, 210), chips)
    rgb = paint(rgb, text_mask(w, h, "KERNEDA", 112, 196), (232, 226, 210), chips)
    # Newer English strip screwed on below, cleaner than the old enamel.
    strip = np.zeros((h, w), np.float32)
    strip[262:350, 120:904] = 1
    rgb = rgb * (1 - strip[..., None]) + np.array([214, 210, 198], np.float32) * strip[..., None] * (0.92 + 0.1 * noise(w, h, 8))[..., None]
    rgb = paint(rgb, text_mask(w, h, "STATE BORDER", 70, 306, b"Bold", tracking=8) * strip, (28, 30, 34), np.zeros((h, w), np.float32))
    for sx in (134, 890):
        yy, xx = np.mgrid[0:h, 0:w]
        bolt = ((xx - sx) ** 2 + (yy - 306) ** 2 < 36).astype(np.float32)
        rgb = rgb * (1 - bolt[..., None]) + np.array([70, 64, 58], np.float32) * bolt[..., None]
    save(out, "T_Sign_StateBorder.png", finish(rgb, w, h, 0.35))


def customs(out):
    w, h = 2048, 320
    rgb, chips = enamel(w, h, (30, 54, 96), 0.05)
    rgb = paint(rgb, text_mask(w, h, "VAMORSK", 190, 128, tracking=28), (230, 228, 218), chips)
    rgb = paint(rgb, text_mask(w, h, "CUSTOMS", 74, 262, b"Bold", tracking=22), (210, 206, 192), chips)
    save(out, "T_Sign_Customs.png", finish(rgb, w, h, 0.4))


def inspection(out):
    w, h = 512, 256
    rgb, chips = enamel(w, h, (32, 62, 112), 0.04)
    border = np.zeros((h, w), np.float32)
    border[12:20, 12:-12] = border[-20:-12, 12:-12] = 1
    border[12:-12, 12:20] = border[12:-12, -20:-12] = 1
    rgb = paint(rgb, border, (226, 224, 214), chips)
    rgb = paint(rgb, text_mask(w, h, "PREZVOD", 96, 98), (232, 230, 220), chips)
    rgb = paint(rgb, text_mask(w, h, "INSPECTION", 46, 184, b"Bold", tracking=4), (232, 230, 220), chips)
    save(out, "T_Sign_Inspection.png", finish(rgb, w, h, 0.3))


def border_post(out):
    w, h = 256, 1024
    bands = 8
    yy = np.arange(h)[:, None] * np.ones((1, w))
    red = ((yy // (h / bands)).astype(int) % 2 == 0)
    rgb = np.where(red[..., None], np.array([150, 34, 30], np.float32), np.array([40, 92, 52], np.float32))
    rgb = rgb * (0.82 + 0.25 * noise(w, h, 8))[..., None]
    bare = (noise(w, h, 20, 3) > 0.7).astype(np.float32)
    concrete = np.array([150, 146, 136], np.float32) * (0.8 + 0.3 * noise(w, h, 30, 2))[..., None]
    rgb = rgb * (1 - bare[..., None]) + concrete * bare[..., None]
    save(out, "T_BorderPost.png", finish(rgb, w, h, 0.45))


def name_board(out, file, word, english, colour, text=(232, 228, 216), w=1024, h=288):
    """Enamel building name board: local word large, English below, thin border. Drawn after the older signs, so
    their random sequence (and pixels) are unchanged."""
    rgb, chips = enamel(w, h, colour, 0.05)
    border = np.zeros((h, w), np.float32)
    border[14:22, 14:-14] = border[-22:-14, 14:-14] = 1
    border[14:-14, 14:22] = border[14:-14, -22:-14] = 1
    rgb = paint(rgb, border, text, chips)
    rgb = paint(rgb, text_mask(w, h, word, 118, 112, tracking=14), text, chips)
    rgb = paint(rgb, text_mask(w, h, english, 52, 220, b"Bold", tracking=10), text, chips)
    save(out, file, finish(rgb, w, h, 0.38))


def name_boards(out):
    name_board(out, "T_Board_Detention.png", "ZAVORNIK", "DETENTION", (34, 66, 48))
    name_board(out, "T_Board_Hangar.png", "PREZVOD AUTO", "VEHICLE INSPECTION", (32, 62, 112))
    name_board(out, "T_Board_Impound.png", "ODVAREN", "IMPOUND LOT", (128, 98, 28), text=(24, 22, 20))
    name_board(out, "T_Board_GuardPost.png", "STRAVIL", "GUARD POST", (34, 66, 48))
    name_board(out, "T_Board_Staff.png", "SLUVNIK", "STAFF ONLY", (214, 210, 198), text=(140, 30, 26), w=768)


if __name__ == "__main__":
    out_dir = sys.argv[1]
    os.makedirs(out_dir, exist_ok=True)
    state_border(out_dir)
    customs(out_dir)
    inspection(out_dir)
    border_post(out_dir)
    name_boards(out_dir)
