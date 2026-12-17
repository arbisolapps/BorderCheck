"""Upgrades BorderCheck world surfaces with photographed CC0 Poly Haven 1K PBR textures.

Each existing file keeps its name (so the Unity .meta GUIDs, importer settings and material links survive) and its
pixel size / aspect ratio. Every download is Poly Haven (CC0, no credit needed) at 1K or less.

  Concrete049 <- concrete_floor_worn_001     pit walls, island, fence base
  Concrete034 <- concrete_floor_02           kerbs, footings        (original is 1024x512; desaturated, the photo is olive)
  PaintedPlaster017 <- painted_plaster_wall  booth plaster          (original is 1024x512)
  PaintedMetal006 <- green_metal_rust        weathered green metal
  Gravel043 <- rocky_trail_02                shoulder gravel
  Ground109 <- brown_mud_03                  mud
  Asphalt025C <- asphalt_02                  road detail layer (run generate_road_textures.py afterwards)
  Generated/Vibe/T_CorrugatedMetal(+_Normal) <- worn_corrugated_iron
  Generated/Vibe/T_RustMetal <- rust_coarse_01

Poly Haven /files/<id> keys (checked): Diffuse, nor_gl, Rough, AO, arm (AO/Rough/Metal packed), each {"1k": {"jpg": {"url"}}}.
There is no separate Metal key; metalness is the blue channel of "arm".

The rollershutter door atlas is NOT touched (it is a UV atlas, not a tile).

Run:  python -I -X utf8 upgrade_world_textures.py [--out <Textures dir>] [--only Concrete049,Gravel043,...]
The default --out is the project's Assets/_Project/Art/Textures. Point --out at a scratch folder to stage the files
without Unity noticing; sizes are still read from the project's current files.
"""
import argparse
import io
import json
import os
import sys
import urllib.request

from PIL import Image, ImageEnhance

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
TEX_PROJECT = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures")
UA = {"User-Agent": "BorderCheckTextureUpgrader/1.1"}


def fetch(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60) as r:
        return r.read()


def file_url(files, key):
    """URL of the 1k jpg (png fallback) for a Poly Haven channel key, or None."""
    res = files.get(key, {}).get("1k", {})
    for fmt in ("jpg", "png"):
        if fmt in res:
            return res[fmt]["url"]
    return None


def fit(im, size):
    """Return `im` at exactly `size` without distorting it.

    Same aspect: plain resample. Target is a whole number of squares wide (e.g. 1024x512 from a square source):
    scale uniformly to the target height and tile across, which keeps the texture seamless and undistorted
    (the old 1024x512 files are mapped over the same UV area, so footprint and texel density stay put).
    """
    tw, th = size
    if im.size == size:
        return im
    sw, sh = im.size
    if abs(sw / sh - tw / th) < 1e-3:
        return im.resize(size, Image.LANCZOS)
    scaled_w = round(sw * th / sh)
    if tw % scaled_w == 0:
        unit = im.resize((scaled_w, th), Image.LANCZOS)
        out = Image.new(im.mode, size)
        for x in range(0, tw, scaled_w):
            out.paste(unit, (x, 0))
        return out
    raise ValueError(f"cannot fit {im.size} into {size} without distortion")


def save(im, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if path.lower().endswith((".jpg", ".jpeg")):
        im.save(path, "JPEG", quality=90, optimize=True, subsampling=0)
    else:
        im.save(path, "PNG", optimize=True)


def target_size(rel_path, src_size):
    """Size of the file we are replacing (project copy), else the source's own size, capped at 1024."""
    existing = os.path.join(TEX_PROJECT, rel_path)
    if os.path.exists(existing):
        with Image.open(existing) as e:
            return e.size
    return (min(src_size[0], 1024), min(src_size[1], 1024))


def install(rel_path, data, mode, out_root, post=None, channel=None):
    im = Image.open(io.BytesIO(data))
    if channel is not None:           # unpack one channel of a packed map ("arm")
        im = im.convert("RGB").split()[channel]
    im = im.convert(mode)
    im = fit(im, target_size(rel_path, im.size))
    if post:
        im = post(im)
    save(im, os.path.join(out_root, rel_path))
    print(f"  OK {rel_path} {im.size}")


def install_set(ph_id, folder, out_root, with_ao=True, with_metal=False, sat=1.0):
    print(f"[PH] {ph_id} -> {folder}/")
    files = json.loads(fetch(f"https://api.polyhaven.com/files/{ph_id}"))
    chans = [("Color", "Diffuse", "RGB"), ("NormalGL", "nor_gl", "RGB"), ("Roughness", "Rough", "L")]
    if with_ao:
        chans.append(("AmbientOcclusion", "AO", "L"))
    for suffix, key, mode in chans:
        url = file_url(files, key)
        if not url:
            raise SystemExit(f"{ph_id}: missing channel {key}")
        grade = (lambda im: ImageEnhance.Color(im).enhance(sat)) if (suffix == "Color" and sat != 1.0) else None
        install(f"{folder}/{folder}_1K-JPG_{suffix}.jpg", fetch(url), mode, out_root, post=grade)
    if with_metal:
        url = file_url(files, "arm")
        if not url:
            raise SystemExit(f"{ph_id}: missing channel arm")
        install(f"{folder}/{folder}_1K-JPG_Metalness.jpg", fetch(url), "L", out_root, channel=2)


def install_vibe(ph_id, diff_rel, norm_rel, out_root, darken=1.0, sat=1.0):
    print(f"[PH] {ph_id} -> {diff_rel}")
    files = json.loads(fetch(f"https://api.polyhaven.com/files/{ph_id}"))

    def grade(im):
        if sat != 1.0:
            im = ImageEnhance.Color(im).enhance(sat)
        if darken != 1.0:
            im = ImageEnhance.Brightness(im).enhance(darken)
        return im

    install(diff_rel, fetch(file_url(files, "Diffuse")), "RGB", out_root, post=grade)
    if norm_rel:
        install(norm_rel, fetch(file_url(files, "nor_gl")), "RGB", out_root)


SETS = {
    "Concrete049": lambda o: install_set("concrete_floor_worn_001", "Concrete049", o),
    "Concrete034": lambda o: install_set("concrete_floor_02", "Concrete034", o, with_ao=False, sat=0.45),
    "PaintedPlaster017": lambda o: install_set("painted_plaster_wall", "PaintedPlaster017", o, with_ao=False),
    "PaintedMetal006": lambda o: install_set("green_metal_rust", "PaintedMetal006", o, with_metal=True),
    "Gravel043": lambda o: install_set("rocky_trail_02", "Gravel043", o),
    "Ground109": lambda o: install_set("brown_mud_03", "Ground109", o),
    "Asphalt025C": lambda o: install_set("asphalt_02", "Asphalt025C", o),
    "Corrugated": lambda o: install_vibe("worn_corrugated_iron", "Generated/Vibe/T_CorrugatedMetal.png",
                                         "Generated/Vibe/T_CorrugatedMetal_Normal.png", o, darken=0.92, sat=1.05),
    "Rust": lambda o: install_vibe("rust_coarse_01", "Generated/Vibe/T_RustMetal.png", None, o, darken=0.82, sat=0.95),
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=TEX_PROJECT)
    ap.add_argument("--only", default="")
    args = ap.parse_args()
    names = [n for n in args.only.split(",") if n] or list(SETS)
    for n in names:
        SETS[n](args.out)
    print("[DONE]", ", ".join(names), "->", args.out)


if __name__ == "__main__":
    sys.exit(main())
