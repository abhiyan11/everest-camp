#!/usr/bin/env python3
"""Writes Sculta-Pipe scripts for Namche lodges and tea houses, then runs Sculta to make one OBJ each.

Sculta is Z-up with the front of every building facing +Y. Every part is named <material>__<n>;
parts named ...__body<n> also become colliders. namche-gen turns the OBJs into game meshes.
Run:  python3 make_buildings.py   (needs `npx -y sculta-3d`)
"""
import os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
FH = 2.7  # floor height


class Model:
    def __init__(self):
        self.lines, self.k = [], 0

    def add(self, mat, expr, body=False):
        self.k += 1
        self.lines.append(f'{mat}__{"body" if body else ""}{self.k} = {expr}')


def window(m, x, y, z, side, frame, w=1.0, h=1.2):
    """A Sherpa window on the wall plane y (side = +1 front, -1 back): black trapezoid surround,
    painted frame, layered lintel and a glass pane with a cross mullion."""
    o = side * 0.03
    m.add("M_PlasterBlack", f"extrude2d([({x - w/2 - 0.32},{z - h/2 - 0.12}),({x + w/2 + 0.32},{z - h/2 - 0.12}),({x + w/2 + 0.16},{z + h/2 + 0.1}),({x - w/2 - 0.16},{z + h/2 + 0.1})], 0, 0.04) | rot(90,0,0) | move(0,{y + o + side * 0.02},0)")
    m.add(frame, f"box({w + 0.16}, 0.08, {h + 0.16}, at=({x},{y + o * 2},{z}))")
    m.add("M_Glass", f"box({w}, 0.04, {h}, at=({x},{y + o * 2.6},{z}))")
    m.add("M_DarkWood", f"box(0.06, 0.06, {h}, at=({x},{y + o * 3},{z}))")
    m.add("M_DarkWood", f"box({w}, 0.06, 0.06, at=({x},{y + o * 3},{z + 0.1}))")
    m.add("M_X_Paint_Red", f"box({w + 0.5}, 0.14, 0.12, at=({x},{y + o * 3},{z + h/2 + 0.16}))")
    m.add(frame, f"box({w + 0.7}, 0.2, 0.1, at=({x},{y + o * 4},{z + h/2 + 0.27}))")
    m.add("M_StoneBlock", f"box({w + 0.4}, 0.22, 0.08, at=({x},{y + o * 4},{z - h/2 - 0.12}))")  # sill


def building(name, w, d, floors, roof, frame, sign, sunroom=False, balcony=True, seed=0):
    m = Model()
    h = FH * floors
    # plinth sinking into the slope, a stone course on top, stone ground floor, whitewashed floors above
    m.add("M_StoneBlock", f"box({w + 0.5}, {d + 0.5}, 2.4, z0=-2.3)", body=True)
    m.add("M_StoneBlock", f"box({w + 0.62}, {d + 0.62}, 0.16, z0=0.04)")
    m.add("M_StoneBlock", f"box({w}, {d}, {FH}, z0=0.1)", body=True)
    if floors > 1:
        m.add("M_Plaster", f"box({w - 0.06}, {d - 0.06}, {h - FH}, z0={FH + 0.1})", body=True)
        for sx in (-1, 1):  # stone corner quoins up the whitewashed floors
            for sy in (-1, 1):
                for i in range(int((h - FH) / 0.5)):
                    l = 0.5 if i % 2 else 0.32
                    m.add("M_StoneBlock", f"box({l if True else 0}, {0.32 if i % 2 else 0.5}, 0.46, at=({sx * (w/2 - l/2 + 0.04)},{sy * (d/2 - 0.12)},{FH + 0.35 + i * 0.5}))")
    for f in range(floors):  # dark timber floor bands
        m.add("M_DarkWood", f"box({w + 0.14}, {d + 0.14}, 0.16, z0={f * FH + FH + 0.02})")
    # windows on front and back; the ground-floor front keeps the middle for the door
    n = max(1, int((w - 1.0) // 2.1))
    for f in range(floors):
        z = f * FH + 1.55
        for i in range(n):
            x = -w/2 + w / (n + 1) * (i + 1)
            if f == 0 and abs(x) < 1.3:
                continue
            if f == 0 and sunroom:
                continue
            window(m, x, d/2, z, 1, frame)
            window(m, x, -d/2, z, -1, frame, 0.8, 1.0)
        for side in (-1, 1):  # one window on each end wall per floor
            m.add(frame, f"box(0.08, 0.86, 1.06, at=({side * (w/2 + 0.04)},0,{z}))")
            m.add("M_Glass", f"box(0.05, 0.7, 0.9, at=({side * (w/2 + 0.07)},0,{z}))")
    # the door: dark planks, painted frame, a black surround, two stone steps
    m.add("M_DarkWood", f"box(1.05, 0.1, 2.15, at=(0,{d/2 + 0.04},1.18))")
    m.add(frame, f"box(1.35, 0.12, 0.14, at=(0,{d/2 + 0.07},2.33))")
    m.add("M_X_Paint_Red", f"box(1.6, 0.16, 0.12, at=(0,{d/2 + 0.09},2.48))")
    for i, (yy, zz) in enumerate([(0.5, 0.0), (1.05, -0.28)]):
        m.add("M_StoneBlock", f"box(2.0, 0.6, 0.3, at=(0,{d/2 + yy},{zz}))")
    if sunroom:  # glazed dining room along the front, the Namche tea-house look
        sd = 2.2
        m.add("M_StoneBlock", f"box({w}, {sd}, 0.6, at=(0,{d/2 + sd/2},0.4))", body=True)
        posts = [(-w/2 + i * w / 6) for i in range(7)]
        for x in posts:
            m.add(frame, f"box(0.1, 0.1, 2.0, at=({x},{d/2 + sd - 0.05},1.7))")
        m.add("M_Glass", f"box({w - 0.1}, 0.04, 1.9, at=(0,{d/2 + sd - 0.05},1.7))")
        for s in (-1, 1):
            m.add("M_Glass", f"box(0.04, {sd - 0.1}, 1.9, at=({s * (w/2 - 0.05)},{d/2 + sd/2},1.7))")
        m.add(roof, f"box({w + 0.3}, {sd + 0.4}, 0.08, at=(0,{d/2 + sd/2},2.75), rot=(-8,0,0))")
    if balcony and floors > 1:
        z = FH + 0.12
        m.add("M_DarkWood", f"box({w * 0.8}, 1.2, 0.12, at=(0,{d/2 + 0.6},{z}))")
        for i in range(11):
            x = -w * 0.4 + w * 0.8 * i / 10
            m.add("M_DarkWood", f"box(0.06, 0.06, 1.0, at=({x},{d/2 + 1.15},{z + 0.55}))")
        m.add(frame, f"box({w * 0.8}, 0.1, 0.1, at=(0,{d/2 + 1.15},{z + 1.05}))")
    # low-pitched tin roof on rafters, ridge cap, gable ends
    span, over, rise = w / 2 + 0.55, 0.5, 1.1
    ang = 180 / 3.14159 * (rise / (w / 2))
    slope = ((w / 2 + 0.55) ** 2 + (rise + 0.1) ** 2) ** 0.5
    for s in (-1, 1):
        m.add(roof, f"box({slope}, {d + 2 * over}, 0.07, at=({s * (w/4 + 0.25)},0,{h + 0.15 + rise / 2}), rot=(0,{s * ang},0))")
        for j in range(int(d + 2 * over) * 2):  # corrugation ribs
            y = -d/2 - over + 0.25 + j * 0.5
            m.add(roof, f"box({slope}, 0.04, 0.04, at=({s * (w/4 + 0.25)},{y},{h + 0.2 + rise / 2}), rot=(0,{s * ang},0))")
    m.add("M_Steel", f"cyl(0.09, {d + 2 * over + 0.1}, segs=8, axis=y, at=(0,0,{h + 0.16 + rise}))")
    for s in (-1, 1):
        m.add("M_DarkWood", f"extrude2d([({-w/2},0),({w/2},0),(0,{rise})], 0, 0.1) | rot(90,0,0) | move(0,{s * (d/2 - 0.02) + (0.1 if s > 0 else 0)},{h + 0.1})")
    # chimney, solar water heater, prayer-flag mast
    m.add("M_StoneBlock", f"box(0.6, 0.6, {rise + 1.2}, at=({w/2 - 1.2},{-d/4},{h + rise / 2 + 0.7}))")
    m.add("M_PlasterBlack", f"box(0.72, 0.72, 0.1, at=({w/2 - 1.2},{-d/4},{h + rise + 1.3}))")
    m.add("M_Glass", f"box(1.6, 1.0, 0.06, at=({-w/4},{-d/4},{h + rise * 0.6 + 0.5}), rot=(0,{-ang},0))")
    m.add("M_Steel", f"cyl(0.18, 1.7, segs=10, axis=x, at=({-w/4},{-d/4 + 0.55},{h + rise * 0.6 + 0.85}))")
    m.add("M_Wood", f"cyl(0.04, 5.0, segs=6, at=({-w/2 + 0.4},{d/2 - 0.4},{h + 2.4}))")
    for i, c in enumerate(["Blue", "White", "Red", "Green", "Yellow"]):
        m.add(f"M_X_Flag_{c}", f"box(0.04, 0.5, 0.36, at=({-w/2 + 0.4},{d/2 - 0.15},{h + 4.6 - i * 0.4}))")
    # signboard over the door, painted lettering
    m.add("M_X_RoofBlue" if roof != "M_X_RoofBlue" else "M_X_Paint_Red", f"box({min(w - 1, len(sign) * 0.34 + 0.6)}, 0.08, 0.6, at=(0,{d/2 + 0.12},{FH + 0.55 if floors > 1 else 2.85}))")
    m.add("M_White", f'text3d("{sign}", height=0.36, depth=0.05) | rot(90,0,0) | move(0,{d/2 + 0.2},{FH + 0.42 if floors > 1 else 2.72})')
    # stacked firewood under a slate shelf on one end wall
    for i in range(12):
        m.add("M_Wood", f"cyl(0.09, 1.0, segs=7, axis=y, at=({-w/2 - 0.3 - (i % 3) * 0.17},{d/4},{0.12 + (i // 3) * 0.17}))")
    m.add("M_StoneBlock", f"box(0.8, 1.3, 0.06, at=({-w/2 - 0.45},{d/4},{0.95}))")
    return m


SIGNS = ["KHUMBU LODGE", "SHERPA GUEST HOUSE", "EVEREST VIEW LODGE", "YETI LODGE",
         "HIMALAYAN TEA HOUSE", "NAMCHE BAKERY", "AMA DABLAM TEA HOUSE", "THAMSERKU TEA HOUSE"]
ROOFS = ["M_X_RoofBlue", "M_X_RoofGreen", "M_X_RoofRed", "M_X_RoofBlue"]
FRAMES = ["M_X_Paint_Green", "M_BlueWood", "M_X_Paint_Yellow", "M_X_Paint_Red"]

if __name__ == "__main__":
    out = os.path.join(HERE, "obj")
    os.makedirs(out, exist_ok=True)
    jobs = []
    for i in range(4):
        jobs.append((f"Bld_Lodge{i}", building(f"Bld_Lodge{i}", 12.0, 8.0, 3, ROOFS[i], FRAMES[(i + 1) % 4], SIGNS[i], balcony=True)))
        jobs.append((f"Bld_Teahouse{i}", building(f"Bld_Teahouse{i}", 8.0, 6.0, 2 if i % 2 == 0 else 1, ROOFS[(i + 2) % 4], FRAMES[i], SIGNS[4 + i], sunroom=True, balcony=False)))
    for name, m in jobs:
        src = os.path.join(out, name + ".sculta")
        open(src, "w").write("\n".join(m.lines) + "\n")
        r = subprocess.run(["npx", "-y", "sculta-3d", "eval", "--scene", "--out", os.path.join(out, name + ".obj"), src], capture_output=True, text=True)
        status = "ok" if r.returncode == 0 else "FAILED"
        print(f"{name}: {len(m.lines)} parts, {status}")
        if r.returncode != 0:
            print(r.stdout[-800:], r.stderr[-800:])
            sys.exit(1)
