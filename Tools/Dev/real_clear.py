"""Replays every vehicle path (drive_sim.py's model: rear axle on the curve, body along the curve there) for every car
size against the props as built, and checks drive_sim's PATHS table against the waypoints the builder lays out.

Inputs come from the editor menu BorderCheck/Dev/Export Prop Bounds: Builds/prop_bounds.csv and Builds/paths.csv.
Usage: python -I Tools/Dev/real_clear.py [--bounds CSV] [--paths CSV] [--near 0.35] [--margin 0.15] [-v]
Prints the tightest clearance per path and car. Exits 1 when a compact prop (under 0.9 m in x and z; not decals,
barrier arms, wires or light beams) comes closer than --margin to any car body, or when the PATHS table differs
from the scene's waypoints; 0 otherwise."""
import argparse
import csv
import math
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import drive_sim as ds  # noqa: E402
import path_check as pc  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
COMPACT = 0.9
SKIP = re.compile(r"Decal|Beam|Arm_Seg|Pivot|Wire|Cable|Shaft|Cone_Light|Glow")
# drive_sim name -> exported path name. Despawn legs are shortened in drive_sim (the last point may differ in z only).
SCENE_NAME = {"ToPit": "Waypoints_ToPit", "PitExit": "Waypoints_PitExit", "Arrest": "Waypoints_Arrest",
              "PitArrest": "Waypoints_PitArrest", "Bay0": "Bay_0", "Bay1": "Bay_1",
              "TurnBack": "Waypoints_TurnBack", "PitTurnBack": "Waypoints_PitTurnBack"}


def load_boxes(path):
    boxes = []
    for r in csv.DictReader(open(path, newline="")):
        x0, z0, x1, z1 = (float(r[k]) for k in ("minx", "minz", "maxx", "maxz"))
        if x1 - x0 > COMPACT or z1 - z0 > COMPACT or SKIP.search(r["path"]):
            continue
        boxes.append((r["path"], x0, z0, x1, z1, float(r["miny"]), float(r["maxy"])))
    return boxes


def load_paths(path):
    out = {}
    for r in csv.DictReader(open(path, newline="")):
        out.setdefault(r["path"], []).append((float(r["x"]), float(r["z"])))
    return out


def check_table(scene):
    """Point-by-point comparison of drive_sim.PATHS with the exported waypoints; returns a list of differences."""
    bad = []
    for name, (_, _, pts) in ds.PATHS.items():
        got = scene.get(SCENE_NAME[name])
        if got is None:
            bad.append(f"{name}: {SCENE_NAME[name]} not in the scene export"); continue
        if len(got) != len(pts):
            bad.append(f"{name}: {len(pts)} points in drive_sim, {len(got)} in the scene"); continue
        for i, (a, b) in enumerate(zip(pts, got)):
            last = i == len(pts) - 1
            if last and abs(a[0] - b[0]) < 0.02 and b[1] < -30:  # despawn point: same lane, shortened on purpose
                continue
            if math.dist(a, b) > 0.02:
                bad.append(f"{name}[{i}]: drive_sim ({a[0]:.2f}, {a[1]:.2f}) scene ({b[0]:.2f}, {b[1]:.2f})")
    return bad


def sweep(start, hd, pts, car, boxes, near):
    fz, rz, hw, fo, ro = car
    at, length = ds.resample(pc.curve(start, hd, pts))
    xs = [p[0] for p in pts] + [start[0]]; zs = [p[1] for p in pts] + [start[1]]
    reach = 4.0  # a car body reaches at most ~3.3 m from its rear axle
    local = [b for b in boxes if b[3] > min(xs) - reach and b[1] < max(xs) + reach and b[4] > min(zs) - reach and b[2] < max(zs) + reach]

    def direction(d):
        a, b = at(d - 0.15), at(d + 0.15); return math.atan2(b[0] - a[0], b[1] - a[1])
    hits, s = {}, 0.0
    back, front = rz - ro, fz + fo
    outline = [(back + k * (front - back) / 14, sd) for k in range(15) for sd in (-hw, hw)]
    outline += [(a, -hw + k * 2 * hw / 8) for a in (back, front) for k in range(1, 8)]
    while s < length:
        s = min(length, s + 0.2); d = s + rz; h = direction(d)
        rear = at(d); o = (rear[0] - math.sin(h) * rz, rear[1] - math.cos(h) * rz)
        f = (math.sin(h), math.cos(h)); r = (f[1], -f[0])
        for along, side in outline:
            p = (o[0] + f[0] * along + r[0] * side, o[1] + f[1] * along + r[1] * side)
            for name, x0, z0, x1, z1, y0, y1 in local:
                dd = math.hypot(max(x0 - p[0], 0, p[0] - x1), max(z0 - p[1], 0, p[1] - z1))
                key = name.rsplit("/", 1)[0]  # one entry per prop, not per piece
                if dd < near and dd < hits.get(key, (9,))[0]:
                    hits[key] = (dd, p[0], p[1], y0, y1)
    return hits


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bounds", default=os.path.join(ROOT, "Builds", "prop_bounds.csv"))
    ap.add_argument("--paths", default=os.path.join(ROOT, "Builds", "paths.csv"))
    ap.add_argument("--near", type=float, default=0.35)
    ap.add_argument("--margin", type=float, default=0.15)
    ap.add_argument("-v", action="store_true", help="list every compact prop within --near")
    a = ap.parse_args()

    failed = False
    if os.path.exists(a.paths):
        diffs = check_table(load_paths(a.paths))
        print("PATHS table vs scene waypoints: " + ("match" if not diffs else f"{len(diffs)} differences"))
        for line in diffs:
            print("  " + line)
        failed |= bool(diffs)
    else:
        print(f"PATHS table not checked: {a.paths} missing (run BorderCheck/Dev/Export Prop Bounds)")

    boxes = load_boxes(a.bounds)
    print(f"{len(boxes)} compact props from {os.path.relpath(a.bounds, ROOT)}; margin {a.margin:.2f} m")
    for name, (st, hd, pts) in ds.PATHS.items():
        cells = []
        for cn, car in ds.CARS.items():
            hits = sweep(st, hd, pts, car, boxes, a.near)
            best = min(hits.items(), key=lambda kv: kv[1][0]) if hits else None
            if best is None:
                cells.append(f"{cn[:5]:5s} >{a.near:.2f}")
                continue
            cells.append(f"{cn[:5]:5s} {best[1][0]:.2f}")
            for prop, (dd, x, z, y0, y1) in sorted(hits.items(), key=lambda kv: kv[1][0]):
                if dd < a.margin:
                    failed = True
                    print(f"  CONTACT {name} {cn}: {dd:.2f} m at ({x:.1f}, {z:.1f}) y {y0:.2f}-{y1:.2f}  {prop[-80:]}")
                elif a.v:
                    print(f"  near    {name} {cn}: {dd:.2f} m at ({x:.1f}, {z:.1f}) y {y0:.2f}-{y1:.2f}  {prop[-80:]}")
        print(f"{name:11s} " + " | ".join(cells))
    print("FAIL" if failed else "PASS")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
