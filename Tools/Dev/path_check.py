"""Replica of VehiclePathMover's curve: reports the tightest bend radius and the closest obstacle for each
vehicle path, so path edits in BorderPostSceneBuilder can be checked without running Unity.
Usage: python path_check.py   (edit PATHS / OBSTACLES below to match the builder)."""
import math

def cr(p0, p1, p2, p3, u):
    d = lambda a, b: max(math.dist(a, b), 1e-4) ** 0.5
    t0 = 0; t1 = t0 + d(p0, p1); t2 = t1 + d(p1, p2); t3 = t2 + d(p2, p3)
    t = t1 + (t2 - t1) * u
    L = lambda a, b, ta, tb: tuple(((tb - t) * x + (t - ta) * y) / (tb - ta) for x, y in zip(a, b))
    a1 = L(p0, p1, t0, t1); a2 = L(p1, p2, t1, t2); a3 = L(p2, p3, t2, t3)
    b1 = L(a1, a2, t0, t2); b2 = L(a2, a3, t1, t3)
    return L(b1, b2, t1, t2)

def curve(start, heading_deg, pts):
    f = (math.sin(math.radians(heading_deg)), math.cos(math.radians(heading_deg)))
    knots = [start]
    for p in pts:
        if math.dist(p, knots[-1]) > 0.3: knots.append(p)
    tf = (knots[1][0] - start[0], knots[1][1] - start[1]); n = math.hypot(*tf)
    if (tf[0] * f[0] + tf[1] * f[1]) / n > 0.2:
        lead = min(1.5, n * 0.35)
        if lead > 0.3: knots.insert(1, (start[0] + f[0] * lead, start[1] + f[1] * lead))
    ctrl = [(start[0] - f[0], start[1] - f[1])] + knots + [(2 * knots[-1][0] - knots[-2][0], 2 * knots[-1][1] - knots[-2][1])]
    out = [start]
    for i in range(1, len(ctrl) - 2):
        steps = max(4, math.ceil(math.dist(ctrl[i], ctrl[i + 1]) / 0.25))
        out += [cr(ctrl[i - 1], ctrl[i], ctrl[i + 1], ctrl[i + 2], k / steps) for k in range(1, steps + 1)]
    return out

def min_radius(c):
    best = (1e9, None)
    for i in range(4, len(c) - 4):
        a, b, p = c[i - 4], c[i + 4], c[i]
        d0 = (p[0] - a[0], p[1] - a[1]); d1 = (b[0] - p[0], b[1] - p[1])
        ang = abs(math.atan2(d0[0] * d1[1] - d0[1] * d1[0], d0[0] * d1[0] + d0[1] * d1[1]))
        arc = math.dist(a, p) + math.dist(p, b)
        if ang > 1e-4 and arc / (2 * ang) < best[0]: best = (arc / (2 * ang), p)  # chord midpoints are arc/2 apart
    return best

def clearance(c, rects):
    best = (1e9, None, None)
    for p in c:
        for name, (x0, z0, x1, z1) in rects.items():
            dx = max(x0 - p[0], 0, p[0] - x1); dz = max(z0 - p[1], 0, p[1] - z1)
            d = math.hypot(dx, dz)
            if d < best[0]: best = (d, name, p)
    return best

PIT = (7.0, 8.2)

def arc(cx, cz, r, a0, a1, n):
    """Points on a circle, angles in degrees measured from +x towards +z."""
    return [(round(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), 2),
             round(cz + r * math.sin(math.radians(a0 + (a1 - a0) * k / n)), 2)) for k in range(n + 1)]

LEG_X = 13.0
# S-bend from the stop (x 2, z 0.3) to the pit (x 7, z 8.2): two arcs of radius R turning through T degrees each.
PIT_T = math.degrees(2 * math.atan2(5.0, 7.9)); PIT_R = 7.9 / (2 * math.sin(math.radians(PIT_T)))
SOUTH_LEG = [(LEG_X, 4.0), (LEG_X, -5.0)] + arc(LEG_X + 5.5, -5.0, 5.5, 180, 240, 3)[1:]
OBSTACLES = {  # x0, z0, x1, z1 (renderer bounds in the generated scene; east yard re-measured 2026-12-18)
    "Booth": (-5.35, -1.8, -2.35, 2.4), "Island": (-5.6, -4.1, 0.0, 4.7), "ColNW": (-5.63, 2.57, -5.07, 3.13), "Pit": (6.4, 6.05, 7.6, 10.35),
    # Booth canopy rear columns (canopy x -5.6..-2.0, cantilevered), the apron floodlight masts and the lane signal posts.
    "ColSW": (-5.63, -2.53, -5.07, -1.97),
    "MastS": (6.5, -2.9, 7.1, -2.3), "MastN": (6.5, 1.9, 7.1, 2.5), "SigS": (-0.43, -3.78, -0.07, -3.42), "SigN": (-0.43, 4.02, -0.07, 4.38),
    "Hedgehog": (10.1, 0.3, 11.1, 1.3), "ConeApronS": (8.8, -5.2, 9.2, -4.8), "ConeApronN": (8.8, 4.3, 9.2, 4.7), "LampBooth": (9.75, -5.35, 10.05, -5.05),
    "Hangar": (16.54, -7.19, 29.06, 2.19), "Office": (17.9, 0.8, 26.4, 18.2),
    "Trailer": (16.2, 10.6, 19.0, 18.4), "Pole0": (15.05, -0.15, 15.35, 0.15), "ConeB": (8.28, 10.58, 8.52, 10.82), "Kiosk": (8.0, -22.5, 11.6, -17.5),
    "Drums": (17.0, -6.9, 18.5, -5.5), "ImpoundN": (18, -8.1, 26, -7.9),
    "ExitHousing": (4.3, 15.2, 4.9, 15.8), "OfficeFlags": (15.6, 10.9, 15.8, 16.1), "StateFlag": (8.9, 3.9, 9.1, 4.1),
    "CoverCar": (20.1, -10.05, 24.5, -8.15), "HandTruck": (18.7, -9.3, 19.3, -8.7), "Drums2": (16.24, 8.64, 17.4, 9.8), "Shrub": (14.78, 9.42, 17.89, 16.58), "Pole1": (9.18, 15.88, 9.42, 16.12),
    "ImpoundS": (18, -17.1, 26, -16.9), "ImpoundE": (25.9, -17, 26.1, -8), "Crates": (24.7, -16.7, 25.9, -12.0),
}
MOVED = {}
PATHS = {  # name: (start, heading deg, waypoints)
    "Arrest(old)": ((2, 0.3), 0, [(2.5, 4.4), (5.2, 4.0), (8.4, 0.6), (6.7, -2.0), (8.09, -2.5)]),
    "ToPit": ((2, 0.3), 0, arc(2 + PIT_R, 0.3, PIT_R, 180, 180 - PIT_T, 6)[1:] + arc(7 - PIT_R, 8.2, PIT_R, -PIT_T, 0, 6)[1:]),
    "PitExit": ((7.0, 8.2), 0, arc(7 - PIT_R, 8.2, PIT_R, 0, PIT_T, 6)[1:] + arc(2 + PIT_R, 16.1, PIT_R, 180 + PIT_T, 180, 6)[1:] + [(2, 19.0)]),
    "Arrest": ((2, 0.3), 0, [(2, 4.0)] + arc(7.5, 8.5, 5.5, 180, 0, 6) + SOUTH_LEG),
    "PitArrest": ((7, 8.2), 0, [(7, 9.5)] + arc(10.0, 11.0, 3.0, 180, 0, 4) + SOUTH_LEG),
    "Bay0": (SOUTH_LEG[-1], 120, [(22.8, -12.8)]),
    "Bay1": (SOUTH_LEG[-1], 120, [(22.4, -15.3)]),
    "TurnBack": ((2, 0.3), 0, [(2, 4.0)] + arc(-2.85, 7.2, 4.85, 0, 180, 8) + [(-7.7, 3.0), (-7.7, -20)]),
    "PitTurnBack": ((7, 8.2), 0, [(7.2, 12.2), (4.2, 13.4), (1.2, 11.6), (-3.4, 9.6), (-7.0, 6), (-7.7, 0), (-7.7, -20)]),
}
if __name__ == "__main__":
    circle = [(5 * math.sin(t / 40), 5 * (1 - math.cos(t / 40))) for t in range(0, 120)]
    print(f"self-test: 5 m circle reads {min_radius(circle)[0]:.2f} m")
    for name, (s, h, pts) in PATHS.items():
        c = curve(s, h, pts)
        r, rp = min_radius(c); d, on, dp = clearance(c, {**OBSTACLES, **MOVED})
        print(f"{name:14s} tightest radius {r:5.2f} m at ({rp[0]:.1f},{rp[1]:.1f})  centreline {d:4.2f} m from {on} at ({dp[0]:.1f},{dp[1]:.1f})")
