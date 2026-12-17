import json
import math
import os
import random
import urllib.request
from PIL import Image, ImageDraw, ImageFilter

ROOT = r"C:\Users\workw\UnityProjects\BorderCheck"
PH_ROOT = os.path.join(ROOT, "Assets", "_Project", "Art", "Models", "PolyHaven")
VIBE_TEX = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "Generated", "Vibe")

ASSETS = ["shrub_02", "shrub_03", "fern_02", "weed_plant_02"]


def fetch_json(url):
    req = urllib.request.Request(url, headers={"User-Agent": "BorderCheck/1.0"})
    with urllib.request.urlopen(req, timeout=20) as r:
        return json.loads(r.read().decode("utf-8"))


def download_file(url, dest):
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    if os.path.exists(dest) and os.path.getsize(dest) > 0:
        return
    req = urllib.request.Request(url, headers={"User-Agent": "BorderCheck/1.0"})
    with urllib.request.urlopen(req, timeout=30) as r, open(dest, "wb") as f:
        f.write(r.read())


def download_polyhaven_vegetation():
    for aid in ASSETS:
        print(f"Fetching {aid}...")
        data = fetch_json(f"https://api.polyhaven.com/files/{aid}")
        fbx_info = data.get("fbx", {}).get("1k", {}).get("fbx", {})
        if not fbx_info or "url" not in fbx_info:
            print(f"  Skipping {aid}: no 1k fbx")
            continue
        out_dir = os.path.join(PH_ROOT, aid)
        fbx_dest = os.path.join(out_dir, f"{aid}_1k.fbx")
        download_file(fbx_info["url"], fbx_dest)
        includes = fbx_info.get("include", {})
        for rel_path, info in includes.items():
            # Normalize relative paths (e.g. textures/shrub_02_diff_1k.png -> Textures/...)
            parts = rel_path.replace("\\", "/").split("/")
            if len(parts) > 1 and parts[0].lower() == "textures":
                parts[0] = "Textures"
            dest = os.path.join(out_dir, *parts)
            download_file(info["url"], dest)
        print(f"  OK {aid}: fbx + {len(includes)} textures")


def generate_pine_bough_texture():
    """Generate a rich, realistic 512x512 alpha-cutout spruce/pine branch frond texture."""
    os.makedirs(VIBE_TEX, exist_ok=True)
    w, h = 512, 512
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rng = random.Random(42)

    # Central woody stem from bottom-center (256, 495) to top-center (256, 36)
    def draw_needle_spray(x0, y0, x1, y1, width_base, width_tip, count):
        dx, dy = x1 - x0, y1 - y0
        length = math.hypot(dx, dy)
        if length < 1:
            return
        ux, uy = dx / length, dy / length
        px, py = -uy, ux

        # Woody twig underneath
        draw.line([(x0, y0), (x1, y1)], fill=(64, 48, 36, 255), width=max(2, int(width_base * 0.14)))

        # Dense overlapping pine needles fanning outward along both sides
        for i in range(count):
            t = i / max(1, count - 1)
            bx = x0 + dx * t
            by = y0 + dy * t
            span = width_base * (1.0 - t) + width_tip * t
            for side in (-1, 1):
                for _ in range(3):
                    angle_jitter = rng.uniform(-0.22, 0.22)
                    # Needles point forward ~50 deg from twig
                    ang = math.atan2(dy, dx) + side * (0.78 + angle_jitter)
                    nlen = span * rng.uniform(0.65, 1.15)
                    ex = bx + math.cos(ang) * nlen
                    ey = by + math.sin(ang) * nlen
                    # Depth shading: darker pine green near base/center, fresher conifer green toward tips
                    shade = rng.uniform(0.75, 1.18) * (0.72 + 0.35 * t)
                    r = int(max(14, min(95, 34 * shade)))
                    g = int(max(28, min(135, 62 * shade)))
                    b = int(max(18, min(92, 36 * shade)))
                    draw.line([(bx, by), (ex, ey)], fill=(r, g, b, 255), width=rng.choice([2, 3]))

    # Main central bough
    draw_needle_spray(256, 485, 256, 42, 72, 18, 85)

    # Side branchlets fanning outward in natural conifer tiers
    branches = [
        (256, 430, 88, 325, 48, 14, 48),
        (256, 430, 424, 325, 48, 14, 48),
        (256, 365, 76, 250, 46, 13, 46),
        (256, 365, 436, 250, 46, 13, 46),
        (256, 295, 98, 185, 42, 12, 42),
        (256, 295, 414, 185, 42, 12, 42),
        (256, 225, 125, 128, 36, 11, 36),
        (256, 225, 387, 128, 36, 11, 36),
        (256, 155, 165, 82, 28, 10, 28),
        (256, 155, 347, 82, 28, 10, 28),
    ]
    for b in branches:
        draw_needle_spray(*b)

    out_path = os.path.join(VIBE_TEX, "T_PineBough.png")
    img.save(out_path)
    print(f"Generated {out_path}")


if __name__ == "__main__":
    download_polyhaven_vegetation()
    generate_pine_bough_texture()
