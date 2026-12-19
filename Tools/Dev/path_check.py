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
# Pit exit: a left arc of radius EXIT_R1 and a right arc 1.7 times wider, 54 degrees each, ending at x 2.6 (0.6 m right of
# the lane) at z EXIT_MZ, then onto the lane at (2, 19). As BorderPostSceneBuilder lays it out.
EXIT_T = 54.0
_EXIT_SUM = (7.0 - 2.6) / (1 - math.cos(math.radians(EXIT_T)))
EXIT_R1 = _EXIT_SUM / 2.7; EXIT_R2 = _EXIT_SUM - EXIT_R1; EXIT_MZ = 8.2 + _EXIT_SUM * math.sin(math.radians(EXIT_T))
SOUTH_LEG = [(LEG_X, 4.0), (LEG_X, -5.0)]  # ends at the impound gate; each bay has its own approach
OBSTACLES = {  # x0, z0, x1, z1 (renderer bounds in the generated scene; re-measured 2026-12-19 after the yard layout fix)
    "Booth": (-5.35, -1.8, -2.35, 2.4), "Island": (-5.6, -4.1, 0.0, 4.7), "ColNW": (-5.63, 2.57, -5.07, 3.13), "Pit": (6.4, 6.05, 7.6, 10.35),
    # Booth canopy rear columns (canopy x -5.6..-2.0, cantilevered), the apron floodlight masts and the lane signal posts.
    "ColSW": (-5.63, -2.53, -5.07, -1.97),
    "MastS": (6.5, -2.9, 7.1, -2.3), "MastN": (6.5, 1.9, 7.1, 2.5), "SigS": (-0.43, -3.78, -0.07, -3.42), "SigN": (-0.43, 4.02, -0.07, 4.38),
    "Hedgehog": (10.1, 0.3, 11.1, 1.3), "ConeApronS": (8.8, -5.2, 9.2, -4.8), "ConeApronN": (9.62, 4.32, 9.98, 4.68), "LampBooth": (9.75, -5.35, 10.05, -5.05),
    "Hangar": (16.55, -6.56, 26.55, 0.96), "Office": (18.02, 1.21, 26.38, 18.59),
    "Pole0": (15.05, -0.15, 15.35, 0.15), "ConeB": (4.82, 8.02, 5.18, 8.38), "Kiosk": (8.0, -22.5, 11.6, -17.5),
    "Drums": (15.3, -6.9, 16.6, -5.4), "ImpoundN": (18, -8.1, 26, -7.9),
    "ExitHousing": (4.3, 15.2, 4.9, 15.8), "StateFlag": (9.7, 3.9, 9.9, 4.1),
    "FlagS": (15.73, 11.31, 15.91, 11.49), "FlagBare": (15.73, 13.81, 15.91, 13.99), "FlagN": (15.73, 16.31, 15.91, 16.49),
    "CoverCar": (20.0, -10.6, 24.6, -8.2), "HandTruck": (18.7, -9.3, 19.3, -8.7), "Drums2": (16.24, 8.64, 17.4, 9.8), "Shrub": (16.67, 3.25, 17.93, 8.55),
    "Pole1": (9.18, 16.68, 9.42, 16.92), "Detention": (13.3, -26.25, 26.9, -20.15),
    "ImpoundS": (18, -19.1, 26, -18.9), "ImpoundE": (25.9, -19.0, 26.1, -8), "RoadS": (17.9, -19.0, 18.1, -18.2), "RoadN": (17.9, -8.6, 18.1, -8.0),
    "MilCrate": (24.81, -13.51, 25.79, -11.69), "Crates": (24.7, -18.7, 25.9, -17.5),
    # Outbound barrier (stands open): motor housing on the west shoulder, rest post short of the island kerb.
    "OutHousing": (-10.45, -9.75, -9.95, -9.25), "OutRest": (-5.8, -9.55, -5.7, -9.45), "Barrels": (24.8, -10.3, 25.5, -8.8), "BarrelTipped": (24.8, -11.56, 25.9, -10.64),
}
MOVED = {}
PATHS = {  # name: (start, heading deg, waypoints)
    "Arrest(old)": ((2, 0.3), 0, [(2.5, 4.4), (5.2, 4.0), (8.4, 0.6), (6.7, -2.0), (8.09, -2.5)]),
    "ToPit": ((2, 0.3), 0, arc(2 + PIT_R, 0.3, PIT_R, 180, 180 - PIT_T, 6)[1:] + arc(7 - PIT_R, 8.2, PIT_R, -PIT_T, 0, 6)[1:]),
    "PitExit": ((7.0, 8.2), 0, arc(7 - EXIT_R1, 8.2, EXIT_R1, 0, EXIT_T, 6)[1:] + arc(2.6 + EXIT_R2, EXIT_MZ, EXIT_R2, 180 + EXIT_T, 180, 6)[1:] + [(2, 19.0), (2, 23.0)]),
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
