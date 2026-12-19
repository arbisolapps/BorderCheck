"""Steps VehiclePathMover's model (rear axle on the curve, body along the curve there, front swinging out) along
each vehicle path as BorderPostSceneBuilder lays it out, for every car size. Reports the front-wheel angle needed,
the body's closest approach to the obstacles in path_check.py (car sizes are measured from the prefabs) and where and how square the car stops.
Usage: python drive_sim.py   (edit PATHS below to match the builder)."""
import math
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import path_check as pc

arc = pc.arc
OBS = {k: v for k, v in pc.OBSTACLES.items() if k != "Pit"}  # cars drive over the pit
# name: (front axle z, rear axle z, half width, front overhang past the axle, rear overhang). Measured 2026-12-19 from
# the prefabs: wheel pivots for the axles, renderer bounds above 0.15 m (mirrors included, ground shadow excluded).
CARS = {"Saloon": (1.33, -1.33, 0.93, 1.07, 1.30), "Riverside": (1.33, -1.33, 0.95, 1.13, 1.12),
        "Ukrainer": (1.07, -1.07, 0.75, 0.66, 0.95), "Shvan": (1.57, -1.57, 1.17, 0.67, 1.09),
        "Flatbed": (1.58, -1.58, 1.00, 0.80, 1.31), "Gaz": (1.71, -1.71, 1.11, 0.77, 1.53)}


def resample(c):
    s = [0.0]
    for a, b in zip(c, c[1:]):
        s.append(s[-1] + math.dist(a, b))

    def at(d):
        if d >= s[-1]:
            a, b = c[-2], c[-1]; n = math.dist(a, b); e = d - s[-1]
            return (b[0] + (b[0] - a[0]) / n * e, b[1] + (b[1] - a[1]) / n * e)
        if d <= 0:
            a, b = c[0], c[1]; n = math.dist(a, b)
            return (a[0] + (b[0] - a[0]) / n * d, a[1] + (b[1] - a[1]) / n * d)
        lo, hi = 0, len(s) - 1
        while hi - lo > 1:
            m = (lo + hi) // 2
            lo, hi = (m, hi) if s[m] <= d else (lo, m)
        t = (d - s[lo]) / max(s[hi] - s[lo], 1e-9)
        return (c[lo][0] + (c[hi][0] - c[lo][0]) * t, c[lo][1] + (c[hi][1] - c[lo][1]) * t)
    return at, s[-1]


def body_clear(o, h, car):
    fz, rz, hw, fo, ro = car
    f = (math.sin(h), math.cos(h)); r = (f[1], -f[0]); best = (1e9, None)
    back, front = rz - ro, fz + fo
    # Both long sides plus the bumpers: a thin pole can sit mid-face between the corners.
    pts = [(back + k * (front - back) / 10, s) for k in range(11) for s in (-hw, hw)]
    pts += [(a, -hw + k * 2 * hw / 6) for a in (back, front) for k in range(1, 6)]
    for along, side in pts:
            p = (o[0] + f[0] * along + r[0] * side, o[1] + f[1] * along + r[1] * side)
            for name, (x0, z0, x1, z1) in OBS.items():
                d = math.hypot(max(x0 - p[0], 0, p[0] - x1), max(z0 - p[1], 0, p[1] - z1))
                if d < best[0]: best = (d, name)
    return best


def drive(start, heading_deg, pts, car):
    fz, rz = car[0], car[1]; wheelbase = fz - rz
    at, length = resample(pc.curve(start, heading_deg, pts))

    def direction(d):
        a, b = at(d - 0.15), at(d + 0.15); return math.atan2(b[0] - a[0], b[1] - a[1])
    steer = 0.0; clear = (1e9, None); s = 0.0
    while s < length:
        s = min(length, s + 0.25); d = s + rz; h = direction(d)
        k = ((direction(d + 0.5) - direction(d - 0.5) + math.pi) % (2 * math.pi) - math.pi)
        steer = max(steer, abs(math.degrees(math.atan(wheelbase * k))))
        rear = at(d); o = (rear[0] - math.sin(h) * rz, rear[1] - math.cos(h) * rz)
        if s > 1.5: clear = min(clear, body_clear(o, h, car))
    return steer, clear, o, math.degrees(h) % 360, math.dist(o, at(length))


SOUTH = pc.SOUTH_LEG
def s_bend(run_in):
    side, run = 5.0, 7.9 - run_in
    t = math.degrees(2 * math.atan2(side, run)); r = run / (2 * math.sin(math.radians(t)))
    return arc(2 + r, 0.3, r, 180, 180 - t, 8)[1:] + arc(7 - r, 8.2 - run_in, r, -t, 0, 8)[1:] + ([(7, 8.2)] if run_in else [])

GATE = SOUTH[-1]  # impound gate on the yard road, heading south
def bay(z, x=21.8, r=5.5):
    return (GATE, 180, [(pc.LEG_X, z + r)] + arc(pc.LEG_X + r, z + r, r, 180, 270, 6)[1:] + [(x, z)])

PATHS = {  # name: (start, heading deg, waypoints), as built
    "ToPit": ((2, 0.3), 0, s_bend(1.2)),
    "PitExit": ((7.0, 8.2), 0, arc(7 - pc.EXIT_R1, 8.2, pc.EXIT_R1, 0, pc.EXIT_T, 6)[1:] + arc(2.6 + pc.EXIT_R2, pc.EXIT_MZ, pc.EXIT_R2, 180 + pc.EXIT_T, 180, 6)[1:] + [(2, 19.0), (2, 23.0)]),
    "Arrest": ((2, 0.3), 0, [(2, 3.0)] + arc(7.5, 7.5, 5.5, 180, 0, 8) + SOUTH),
    "PitArrest": ((7, 8.2), 0, [(7, 9.5), (7, 10.2)] + arc(9.8, 10.2, 2.8, 180, 0, 10)[1:] + [(12.6, 7.2)] + SOUTH),
    "Bay0": bay(-12.2),
    "Bay1": bay(-15.5),
    "TurnBack": ((2, 0.3), 0, [(2, 4.0)] + arc(-2.85, 7.2, 4.85, 0, 180, 8) + [(-7.7, 3.0), (-7.7, -20)]),
    "PitTurnBack": ((7, 8.2), 0, arc(3.0, 8.2, 4.0, 0, 90, 8) + arc(-3.7, 8.2, 4.0, 90, 180, 8) + [(-7.7, 0), (-7.7, -20)]),
}

if __name__ == "__main__":
    for name, (s, h, pts) in PATHS.items():
        row = []
        for cn, car in CARS.items():
            st, (d, on), o, yaw, miss = drive(s, h, pts, car)
            row.append(f"{cn[:4]} {st:3.0f}deg clr {d:4.2f} {on[:6]:6s} stop {miss:4.2f}m off, yaw {yaw:5.1f}")
        print(f"{name:12s} " + " | ".join(row))
