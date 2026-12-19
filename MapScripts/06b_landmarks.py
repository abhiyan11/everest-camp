"""Landmark kit for the wider valley: shepherd huts, sheep pen, yak tent, woodpile, haystack, a small gompa, prayer-wheel
house, kani gate, chorten, lhatse cairn, mani stones, ruins, rubble, a water mill, a field hut and a chautara.
Built with the shared kit (kit.py) from the village materials only (no new textures); LOD0-2 come from the same code.
Run after 06_buildings.py (it reuses the T_* textures in W/tex). Writes w/lib_landmarks.blend and w/lib_landmarks.json
(per model: tris, dim, materials and local anchor points such as doors).
Local frame: +x is the front (doors face +x), z = 0 is the ground at the model origin, foundations reach below it."""
import bpy, sys, os, math, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import kit
from kit import B, flaguv, gable, flagpole, woodpile, tblock, pagoda


# ---------------------------------------------------------------- helpers
def shape():
    """Generator for the layout of one model. Seeded from the first draw of kit.rng (which the build loop re-seeds for
    every LOD), so all three LODs get the same shape even when the finer LODs draw extra numbers for detail."""
    return np.random.default_rng(int(kit.rng.integers(1 << 31)))


def hexa(b, bot, top, m, skip=''):
    """Six-sided solid from a bottom and a top quad, both counter-clockwise seen from above. skip: 'b' bottom, 't' top."""
    if 'b' not in skip:
        b.face(bot[::-1], m)
    if 't' not in skip:
        b.face(top, m)
    for i in range(4):
        j = (i + 1) % 4
        b.face([bot[i], bot[j], top[j], top[i]], m)


def dface(b, p, m, uv=None):
    """Two-sided face (cloth, thin boards)."""
    b.face(p, m, uv)
    b.face(p[::-1], m, uv[::-1] if uv else None)


def slab(b, quad, t, top='Slate', bot='Wood', side='DarkWood'):
    """Plate of thickness t on a bottom quad (counter-clockwise seen from above, any slope)."""
    hi = [(p[0], p[1], p[2] + t) for p in quad]
    b.face(quad[::-1], bot)
    b.face(hi, top)
    for i in range(4):
        j = (i + 1) % 4
        b.face([quad[i], quad[j], hi[j], hi[i]], side)


def rock(b, x, y, z, r, m='StoneBlock', flat=.75, n=6):
    """Rough stone: a squashed low-poly lathe, stretched and turned at random."""
    g = kit.rng
    i0 = len(b.v)
    b.lathe([(0, 0), (r, .05 * r), (r * .82, r * .75 * flat), (0, r * flat)], n, m, (0, 0, 0), False)
    sx, sy, a = g.uniform(.7, 1.3), g.uniform(.7, 1.3), g.uniform(0, 2 * math.pi)
    ca, sa = math.cos(a), math.sin(a)
    b.tf(lambda px, py, pz: (x + px * sx * ca - py * sy * sa, y + px * sx * sa + py * sy * ca, z + pz), i0)


def crumble(S, L, lo, hi, step=1.1, ends=None):
    """Broken wall top: random heights between lo and hi about every `step` metres, joined linearly."""
    k = max(2, int(L / step) + 1)
    u = np.linspace(0, L, k)
    z = S.uniform(lo, hi, k)
    if ends:
        z[0], z[-1] = ends
    return lambda q: float(np.interp(q, u, z))


def dwall(b, p0, p1, z0, top, t, lod, m='StoneWall', ops=(), cap=None):
    """Thick wall from p0 to p1 (x, y), bottom z0, thickness t.
    top: a height, (start, end) heights, or a function of u (metres from p0) for broken ruin walls.
    ops: openings (u0, u1, v0, v1). cap: material of the LOD0 capstones along an intact top; broken tops get loose stones."""
    p0, p1 = np.array(p0, 'f8'), np.array(p1, 'f8')
    L = float(np.linalg.norm(p1 - p0))
    ang = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
    if callable(top):
        ht = top
    elif isinstance(top, (tuple, list)):
        ht = lambda u, a=top: a[0] + (a[1] - a[0]) * u / L
    else:
        ht = lambda u, a=top: a
    n = max(1, int(round(L / (.6, 1.1, 2.2)[lod]))) if callable(top) else 1
    us = sorted({0., L, *[L * k / n for k in range(n)], *[min(max(v, 0.), L) for o in ops for v in o[:2]]})
    e = t / 2
    i0 = len(b.v)
    for ua, ub in zip(us[:-1], us[1:]):
        if ub - ua < 1e-3:
            continue
        um = (ua + ub) / 2
        spans = [(z0, ht(ua), ht(ub))]
        for u0, u1, v0, v1 in ops:
            if u0 < um < u1:
                nw = []
                for lo, ta, tb in spans:
                    if v0 > lo + .05:
                        nw.append((lo, min(ta, v0), min(tb, v0)))
                    if min(ta, tb) > v1 + .12:
                        nw.append((v1, ta, tb))
                spans = nw
        for lo, ta, tb in spans:
            if max(ta, tb) < lo + .05:
                continue
            ta, tb = max(ta, lo + .02), max(tb, lo + .02)
            hexa(b, [(ua, -e, lo), (ub, -e, lo), (ub, e, lo), (ua, e, lo)], [(ua, -e, ta), (ub, -e, tb), (ub, e, tb), (ua, e, ta)], m, 'b' if lo == z0 else '')
    if lod == 0 and cap and not callable(top):
        u = 0.
        while u < L - .05:
            w = min(kit.rng.uniform(.3, .6), L - u)
            um = u + w / 2
            if not any(o[0] < um < o[1] and o[3] > ht(um) - .13 for o in ops):
                z = ht(um)
                b.box((u + .01, -e - .04, z - .02), (u + w - .01, e + .04, z + kit.rng.uniform(.06, .12)), cap)
            u += w
    elif lod < 2 and callable(top):
        for k in range(int(L / (.9 if lod == 0 else 2.5))):
            u = kit.rng.uniform(.2, L - .2)
            if not any(o[0] - .2 < u < o[1] + .2 for o in ops):
                rock(b, u, kit.rng.uniform(-e * .5, e * .5), ht(u) - .05, kit.rng.uniform(.13, .24), 'StoneWall')
    b.rot(ang, (p0[0], p0[1], 0), i0)


def room(b, L, Wd, top, t, lod, z0=-1.2, m='StoneWall', cap=None, ops=None):
    """Four thick walls of an L (along y) x Wd (along x) room, outer faces on the footprint, front = +x.
    top/ops: dicts keyed f(ront) b(ack) s(outh, -y) n(orth); u runs from -y on the front, from +y on the back, from -x on the sides."""
    x, y = Wd / 2, L / 2
    tp = top if isinstance(top, dict) else {k: top for k in 'fbsn'}
    ops = ops or {}
    dwall(b, (x - t / 2, -y), (x - t / 2, y), z0, tp['f'], t, lod, m, ops.get('f', ()), cap)
    dwall(b, (-x + t / 2, y), (-x + t / 2, -y), z0, tp['b'], t, lod, m, ops.get('b', ()), cap)
    dwall(b, (-x + t, -y + t / 2), (x - t, -y + t / 2), z0, tp['s'], t, lod, m, ops.get('s', ()), cap)
    dwall(b, (-x + t, y - t / 2), (x - t, y - t / 2), z0, tp['n'], t, lod, m, ops.get('n', ()), cap)


def mound(b, S, rx, ry, h, lod, m='StoneWall', rocks=(30, 10, 0), z=0., cx=0., cy=0.):
    """Rubble heap with a wobbly outline and loose stones on it."""
    n = (14, 9, 6)[lod]
    prof = [(1., -.6 / h), (.97, .05), (.72, .45), (.4, .8), (0, 1.)]
    i0 = len(b.v)
    b.lathe([(r, q * h) for r, q in prof], n, m, (0, 0, 0), False)
    ph = S.uniform(0, 6.28, 2)
    b.tf(lambda px, py, pz: (cx + px * rx * (1 + .14 * math.sin(3 * math.atan2(py, px) + ph[0])), cy + py * ry * (1 + .1 * math.sin(2 * math.atan2(py, px) + ph[1])), z + pz), i0)
    for _ in range(rocks[lod]):
        a, q = kit.rng.uniform(0, 6.28), kit.rng.uniform(0, .95)
        rr = np.interp(q, [0, .05, .45, .8, 1.], [1, .97, .72, .4, 0])
        rock(b, cx + math.cos(a) * rr * rx, cy + math.sin(a) * rr * ry, z + q * h - .06, kit.rng.uniform(.1, .3), 'StoneWall')


def beams_fallen(b, S, segs, lod):
    """Roof timbers lying where they fell: segs = [(p0, p1)], LOD2 keeps the first."""
    for k, (p, q) in enumerate(segs):
        if lod == 2 and k:
            break
        b.beam(p, q, .2, .18, 'DarkWood')


def wheel(b, x, y, z, r, h, lod, body='RedWood'):
    """Prayer wheel: drum with gilded rims on a spindle."""
    n = (12, 8, 6)[lod]
    b.lathe([(0, z), (r * .9, z), (r, z + .04), (r, z + h - .04), (r * .9, z + h), (0, z + h + .03)], n, body, (x, y, 0))
    if lod < 2:
        for zz in (z + .06, z + h - .12):
            b.lathe([(r + .012, zz), (r + .012, zz + .06)], n, 'Gold', (x, y, 0), False)
        b.lathe([(r * .35, z + h + .03), (0, z + h + .12)], n, 'Gold', (x, y, 0))


def stupa(b, cx, cy, z, H, lod, base='Plaster', dome='White'):
    """Compact Tibetan stupa of height H on a stepped square base."""
    s = H / 9.
    n = (20, 12, 8)[lod]
    for r, z0 in ((2.6, 0), (2.25, .55), (1.9, 1.05), (1.6, 1.5)):
        b.box((cx - r * s, cy - r * s, z + z0 * s), (cx + r * s, cy + r * s, z + (z0 + .55) * s), base, 'b')
    b.lathe([(r * s, z + q * s) for r, q in ((1.25, 2.0), (1.6, 2.4), (1.72, 3.0), (1.58, 3.6), (1.15, 4.0), (.6, 4.2))], n, dome, (cx, cy, 0))
    b.box((cx - .55 * s, cy - .55 * s, z + 4.1 * s), (cx + .55 * s, cy + .55 * s, z + 4.8 * s), 'Gold')
    k = (9, 5, 0)[lod]
    if k:
        p = []
        for i in range(k):
            r = (.5 - .3 * i / k) * s
            q = z + (4.8 + i * 2.6 / k) * s
            p += [(r * .8, q), (r, q + .06 * s), (r, q + 2.2 / k * s), (r * .8, q + 2.6 / k * s)]
        b.lathe(p, max(6, n // 2), 'Gold', (cx, cy, 0))
    else:
        b.lathe([(.5 * s, z + 4.8 * s), (.2 * s, z + 7.4 * s)], 6, 'Gold', (cx, cy, 0), False)
    b.lathe([(.08 * s, z + 7.4 * s), (.35 * s, z + 7.45 * s), (.1 * s, z + 7.7 * s), (.12 * s, z + 7.95 * s), (0, z + 8.5 * s)], max(6, n // 2), 'Gold', (cx, cy, 0))


ANCH = {}       # local anchor points: {model: {kind: [[x, y, z, facing radians], ...]}}


def anchor(nm, kind, x, y, z, face=0.):
    ANCH.setdefault(nm, {}).setdefault(kind, [])
    p = [round(float(v), 3) for v in (x, y, z, face)]
    if p not in ANCH[nm][kind]:
        ANCH[nm][kind].append(p)


# ---------------------------------------------------------------- herding
def herder_hut_a(b, lod):
    """Kharka shack: low dry-stone walls, plank roof weighted with stones, woodpile and bench."""
    shape()
    L, Wd, h, t = 5.2, 4.2, 1.7, .5
    x, y = Wd / 2, L / 2
    b.box((-x + t, -y + t, -1.2), (x - t, y - t, .1), 'Slate', 'b')
    room(b, L, Wd, h, t, lod, ops={'f': [(y - .45, y + .45, .1, 1.4)], 's': [(1.4, 1.8, .85, 1.2)] if lod < 2 else []})
    b.box((x - t - .04, -.72, 1.38), (x + .08, .72, 1.52), 'DarkWood')
    gable(b, L, Wd, h, .75, .35, 'Wood', 'StoneWall', lod)
    if lod < 2:
        woodpile(b, -x - .5, -1.8, .6, -.05, 1.0, lod)
        b.box((x + .05, -y + .3, -.3), (x + .5, -y + 1.6, .42), 'StoneBlock', 'b')
    if lod < 1:
        i0 = len(b.v)
        b.box((0, -.03, .12), (.85, .03, 1.36), 'Wood')
        b.rot(math.radians(80), (x + .02, .45, 0), i0)
    anchor('SM_HerderHut_A', 'door', x + .15, 0, .1)


def herder_hut_b(b, lod):
    """Kharka shack with a single-pitch slate roof and a walled yard in front."""
    S = shape()
    L, Wd, t = 6., 4.6, .55
    hb, hf = 2.15, 1.6
    x, y = Wd / 2, L / 2
    zr = lambda xx: hb + (hf - hb) * (xx + x) / Wd           # underside of the roof
    dy = -.9
    b.box((-x + t, -y + t, -1.2), (x - t, y - t, .1), 'Slate', 'b')
    room(b, L, Wd, {'f': zr(x - t), 'b': hb, 's': (zr(-x + t), zr(x - t)), 'n': (zr(-x + t), zr(x - t))}, t, lod,
         ops={'f': [(y + dy - .45, y + dy + .45, .1, 1.35)] + ([(y + 1.6 - .25, y + 1.6 + .25, .8, 1.15)] if lod < 2 else [])})
    b.box((x - t - .04, dy - .7, 1.33), (x + .08, dy + .7, 1.47), 'DarkWood')
    x0, x1 = -x - .25, x + .45
    slab(b, [(x0, -y - .25, zr(x0)), (x1, -y - .25, zr(x1)), (x1, y + .25, zr(x1)), (x0, y + .25, zr(x0))], .14)
    for _ in range((8, 4, 0)[lod]):
        xx, yy = kit.rng.uniform(x0 + .3, x1 - .3), kit.rng.uniform(-y, y)
        rock(b, xx, yy, zr(xx) + .1, kit.rng.uniform(.12, .2))
    # walled yard with a gap for the animals
    yw, xe = .95, x + 3.3
    dwall(b, (x - .05, -y + .22), (xe, -y + .22), -1., yw, .44, lod, 'StoneWall', (), 'StoneBlock')
    dwall(b, (x - .05, y - .22), (xe, y - .22), -1., yw, .44, lod, 'StoneWall', (), 'StoneBlock')
    le = L - .88
    dwall(b, (xe - .22, -y + .44), (xe - .22, y - .44), -1., yw, .44, lod, 'StoneWall', [(le - 1.6, le - .3, -2, 3)], 'StoneBlock')
    if lod < 2:
        for yy in (y - .44 - .3, y - .44 - 1.6):
            b.beam((xe - .22, yy, -.3), (xe - .22, yy, 1.2), .1, .1, 'Wood')
    anchor('SM_HerderHut_B', 'door', x + .15, dy, .1)
    anchor('SM_HerderHut_B', 'yard', x + 1.7, 0, 0)


def sheep_pen(b, lod):
    """Oval dry-stone enclosure with a gate facing +x."""
    S = shape()
    n, A, Bm, t = 12, 6.2, 4.6, .55
    ang = (np.arange(n) - .5) * 2 * math.pi / n + S.uniform(-.06, .06, n)
    rad = 1 + S.uniform(-.07, .07, n)
    hs = 1.12 + S.uniform(-.1, .1, n)
    P = [(A * r * math.cos(a), Bm * r * math.sin(a)) for a, r in zip(ang, rad)]
    for i in range(n):
        j = (i + 1) % n
        Ls = math.dist(P[i], P[j])
        ops = [(Ls / 2 - .75, Ls / 2 + .75, -2, 3)] if i == 0 else []
        dwall(b, P[i], P[j], -.9, (hs[i], hs[j]), t, lod, 'StoneWall', ops, 'StoneBlock')
        b.lathe([(t * .62, -.9), (t * .62, hs[i] + .06), (0, hs[i] + .12)], 8 if lod == 0 else 6, 'StoneWall', (*P[i], 0), False)
    gx = (P[0][0] + P[1][0]) / 2
    gy = (P[0][1] + P[1][1]) / 2
    if lod < 2:
        for s in (-1, 1):
            b.beam((gx, gy + s * .8, -.3), (gx, gy + s * .8, 1.35), .12, .12, 'Wood')
    if lod < 1:
        for z in (.45, .85):
            b.beam((gx + .15, gy + .9, z), (gx + 1.4, gy + 1.9, z - .3), .08, .08, 'Wood')
        b.box((-2.5, 1.4, -.3), (-1.0, 2.0, .45), 'StoneBlock', 'b')         # water trough
    anchor('SM_SheepPen', 'gate', gx + .5, gy, 0)
    anchor('SM_SheepPen', 'pen', 0, 0, 0)


def yak_tent(b, lod):
    """Black yak-hair tent (ridge along x, door on the +x end), smoke slit along the ridge, guy ropes and a windbreak."""
    S = shape()
    L, Wd = 6.4, 5.0
    x, y = L / 2, Wd / 2
    zr, ze, gp = 2.35, .95, .16
    ns = (6, 3, 1)[lod]
    xs = np.linspace(-x, x, ns + 1)
    pull = [(k % 2 == 1 and 0 < k < ns) for k in range(ns + 1)]
    for sy in (-1, 1):
        ey = [sy * (y + (.22 if p else 0)) for p in pull]
        ez = [ze + (.1 if p else 0) for p in pull]
        for k in range(ns):
            dface(b, [(xs[k], sy * gp, zr), (xs[k], ey[k], ez[k]), (xs[k + 1], ey[k + 1], ez[k + 1]), (xs[k + 1], sy * gp, zr)], 'PlasterBlack')
            dface(b, [(xs[k], ey[k], ez[k]), (xs[k], sy * y, -.1), (xs[k + 1], sy * y, -.1), (xs[k + 1], ey[k + 1], ez[k + 1])], 'PlasterBlack')
    zt = lambda yy: ze + (zr - ze) * (y - abs(yy)) / (y - gp)
    dface(b, [(-x, -y, -.1), (-x, -y, ze), (-x, -gp, zr), (-x, gp, zr), (-x, y, ze), (-x, y, -.1)], 'PlasterBlack')
    dw = .5
    for sy in (-1, 1):
        dface(b, [(x, sy * y, -.1), (x, sy * dw, -.1), (x, sy * dw, zt(dw)), (x, sy * y, ze)], 'PlasterBlack')
    dface(b, [(x, -dw, 1.75), (x, dw, 1.75), (x, dw, zt(dw)), (x, gp, zr), (x, -gp, zr), (x, -dw, zt(dw))], 'PlasterBlack')
    if lod < 2:
        b.beam((x + .05, -dw - .05, 1.82), (x + .05, dw + .05, 1.82), .16, .16, 'PlasterBlack')       # rolled-up door flap
    for xx in (-x + .6, x - .6):
        b.beam((xx, 0, -.3), (xx, 0, zr + .25), .1, .1, 'DarkWood')
    b.beam((-x - .1, 0, zr - .06), (x + .1, 0, zr - .06), .09, .09, 'DarkWood')
    if lod < 2:
        flagpole(b, -x - .5, 0, -.3, 3.8, lod)
        for sy in (-1, 1):
            for k in range(ns + 1):
                if pull[k] or (lod == 1 and 0 < k < ns):
                    ex, ey_ = xs[k], sy * (y + .22)
                    b.beam((ex, sy * (y + 1.4), -.1), (ex, sy * (y + 1.4), 1.1), .06, .06, 'Wood')
                    if lod == 0:
                        b.beam((ex, ey_, ze + .1), (ex, sy * (y + 1.4), 1.1), .025, .025, 'Rope')
                        b.beam((ex, sy * (y + 1.4), 1.1), (ex, sy * (y + 2.3), 0), .025, .025, 'Rope')
        dwall(b, (-x - .9, -y - .7), (-x - .9, y + .7), -.8, .55, .45, lod, 'StoneWall')
        for sy in (-1, 1):
            dwall(b, (-x - .9, sy * (y + .7)), (x - .4, sy * (y + .7)), -.8, .5, .45, lod, 'StoneWall')
    if lod < 1:
        for sy in (-1, 1):
            for xx in np.arange(-x + .3, x, .75):
                rock(b, xx, sy * (y + .05), -.08, kit.rng.uniform(.14, .22), 'StoneBlock')
    anchor('SM_YakTent', 'door', x + .3, 0, 0)
    anchor('SM_YakTent', 'hearth', 0, 0, 0)


def woodpile_m(b, lod):
    """Firewood stack on a stone footing under a slate cap."""
    shape()
    L, D, h = 2.6, .95, 1.25
    b.box((-D / 2 - .05, -L / 2 - .05, -.6), (D / 2 + .05, L / 2 + .05, .05), 'StoneWall', 'b')
    if lod == 0:
        woodpile(b, -D / 2, -L / 2, L / 2, .05, h, 0)
        woodpile(b, -D / 2 + .48, -L / 2, L / 2, .05, h, 0)
    else:
        b.box((-D / 2, -L / 2, .05), (D / 2, L / 2, .05 + h), 'Wood')
    x0, x1 = -D / 2 - .25, D / 2 + .3
    slab(b, [(x0, -L / 2 - .25, h + .16), (x1, -L / 2 - .25, h + .04), (x1, L / 2 + .25, h + .04), (x0, L / 2 + .25, h + .16)], .07)
    for _ in range((5, 2, 0)[lod]):
        rock(b, kit.rng.uniform(x0 + .2, x1 - .2), kit.rng.uniform(-L / 2, L / 2), h + .14, kit.rng.uniform(.1, .16))


def haystack(b, lod):
    """Winter fodder stacked round a pole on a stone ring, tied down with weighted ropes."""
    shape()
    n = (20, 12, 8)[lod]
    b.lathe([(1.75, -.6), (1.85, .3), (1.75, .42), (0, .42)], n, 'StoneWall', (0, 0, 0), False)
    prof = [(1.55, .4), (1.7, .9), (1.65, 1.6), (1.35, 2.3), (.85, 2.85), (.3, 3.15), (0, 3.22)]
    b.lathe(prof, n, 'Wood')
    b.lathe([(.45, 3.0), (.5, 3.1), (.2, 3.35), (0, 3.42)], max(6, n // 2), 'DarkWood')
    b.beam((0, 0, 3.2), (0, 0, 4.1), .1, .1, 'DarkWood')
    if lod < 2:
        for k in range(4 if lod == 0 else 2):
            a = k * math.pi / (4 if lod == 0 else 2) + .3
            ca, sa = math.cos(a), math.sin(a)
            pts = [(r + .03, z) for r, z in prof[::-1]] + [(1.6, .7)]
            for (r0, z0), (r1, z1) in zip(pts[:-1], pts[1:]):
                for s in (1, -1):
                    b.beam((s * r0 * ca, s * r0 * sa, z0), (s * r1 * ca, s * r1 * sa, z1), .03, .03, 'Rope')
            for s in (1, -1):
                rock(b, s * 1.62 * ca, s * 1.62 * sa, .3, .16, 'StoneBlock', 1.1)


# ---------------------------------------------------------------- religious
def gompa_small(b, lod):
    """Hill gompa: white battered walls, maroon frieze, gilded roof and finial, prayer-wheel galleries on both long sides."""
    shape()
    L, Wd = 11., 9.
    z = tblock(b, 0, 0, L, Wd, 0, 1, lod, 3, 3)
    pagoda(b, -1, 0, z, 3.0)
    k = 1 - .018 * z                     # tblock leans its walls in by 1.8 % per metre
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.lathe([(.2, 0), (.22, .4), (.15, .5), (.18, .75), (.06, .9), (.04, 1.25), (0, 1.32)], 10 if lod < 1 else 6, 'Gold', (sx * (Wd / 2 * k - .1), sy * (L / 2 * k - .1), z))
    # entrance: steps and a red porch with a gilded edge
    for i in range(3):
        b.box((Wd / 2 - .3, -1.4, -1.5), (Wd / 2 + .9 - i * .3, 1.4, .27 - i * .09), 'StoneBlock', 'b')
    for yy in (-1.25, 1.25):
        b.beam((Wd / 2 + .75, yy, .0), (Wd / 2 + .75, yy, 2.9), .22, .22, 'RedWood')
    b.box((Wd / 2 - .2, -1.6, 2.9), (Wd / 2 + 1.1, 1.6, 3.1), 'RedWood')
    b.box((Wd / 2 - .2, -1.7, 3.1), (Wd / 2 + 1.2, 1.7, 3.22), 'Gold')
    # prayer-wheel galleries: wheels on a stone shelf against the wall, a walkway under a lean-to roof
    x0, x1 = -Wd / 2 + .3, Wd / 2 - .5
    for sy in (-1, 1):
        q = [(x0, sy * (L / 2 - .35), 2.85), (x1, sy * (L / 2 - .35), 2.85), (x1, sy * (L / 2 + 1.85), 2.45), (x0, sy * (L / 2 + 1.85), 2.45)]
        slab(b, q if sy > 0 else q[::-1], .1, 'Slate', 'Wood', 'RedWood')
        b.box((x0 + .1, min(sy * L / 2, sy * (L / 2 + .75)), -1.), (x1 - .1, max(sy * L / 2, sy * (L / 2 + .75)), .5), 'StoneBlock', 'b')
        for xx in np.linspace(x0 + .2, x1 - .2, 4):
            b.beam((xx, sy * (L / 2 + 1.65), -.3), (xx, sy * (L / 2 + 1.65), 2.5), .16, .16, 'RedWood')
        if lod < 2:
            yw = sy * (L / 2 + .42)
            b.beam((x0 + .2, yw, 1.78), (x1 - .2, yw, 1.78), .08, .08, 'DarkWood')
            for xx in np.linspace(x0 + .7, x1 - .7, 8):
                wheel(b, xx, yw, .55, .22, .6, lod)
                b.beam((xx, yw, .5), (xx, yw, 1.78), .035, .035, 'DarkWood')
    anchor('SM_Gompa_Small', 'door', Wd / 2 + 1.0, 0, .27)


def prayer_wheel_house(b, lod):
    """Small whitewashed house round one big prayer wheel, pyramid slate roof with a gilded finial."""
    shape()
    a, h, t = 1.6, 2.3, .28
    b.box((-a - .15, -a - .15, -1.2), (a + .15, a + .15, .15), 'StoneBlock', 'b')
    room(b, 2 * a, 2 * a, h, t, lod, .15, 'Plaster', None, {'f': [(a - .6, a + .6, .15, 1.85)]})
    for p, q in (((a - .01, -a - .04), (a + .04, a + .04)), ((-a - .04, -a - .04), (-a + .01, a + .04)), ((-a - .04, -a - .04), (a + .04, -a + .01)), ((-a - .04, a - .01), (a + .04, a + .04))):
        b.box((*p, h - .32), (*q, h), 'PlasterMaroon', 'b')
    e = a + .35
    tip = (0, 0, h + 1.3)
    c = [(-e, -e, h), (e, -e, h), (e, e, h), (-e, e, h)]
    for i in range(4):
        j = (i + 1) % 4
        b.face([c[i], c[j], tip], 'Slate')
        b.face([c[j], c[i], (0, 0, h + .6)], 'Wood')
    b.lathe([(.18, h + 1.2), (.2, h + 1.35), (.1, h + 1.5), (.12, h + 1.7), (0, h + 1.95)], 10 if lod < 1 else 6, 'Gold')
    wheel(b, 0, 0, .45, .75, 1.4, lod)
    b.beam((0, 0, .15), (0, 0, h + .5), .07, .07, 'DarkWood')
    anchor('SM_PrayerWheelHouse', 'door', a + .25, 0, .15)


def kani_gate(b, lod):
    """Gateway chorten over a trail: the path runs through it along x. Painted ceiling, stupas on the roof."""
    shape()
    D, g, pw, hp = 3.2, 1.6, 1.1, 3.1
    for sy in (-1, 1):
        ya, yb = sorted((sy * g, sy * (g + pw)))
        b.box((-D / 2 - .12, ya - .12 * (sy < 0), -2.5), (D / 2 + .12, yb + .12 * (sy > 0), .35), 'StoneWall', 'b')
        b.box((-D / 2, ya, .35), (D / 2, yb, hp), 'Plaster', 'b')
        if lod < 1:
            for xx in (-.9, 0, .9):
                wheel(b, xx, sy * (g - .14), 1.0, .14, .42, lod)
                b.box((xx - .3, min(sy * g, sy * (g - .3)), .9), (xx + .3, max(sy * g, sy * (g - .3)), .98), 'DarkWood')
    b.box((-D / 2, -g, hp), (D / 2, g, hp + .35), 'DarkWood', 'b')
    b.face([(-D / 2, -g, hp - .005), (-D / 2, g, hp - .005), (D / 2, g, hp - .005), (D / 2, -g, hp - .005)], 'Flags', [(0, 0), (1, 0), (1, 1), (0, 1)])
    Y = g + pw
    b.box((-D / 2 - .1, -Y - .1, hp + .35), (D / 2 + .1, Y + .1, hp + .5), 'White')
    b.box((-D / 2, -Y, hp + .5), (D / 2, Y, hp + 1.2), 'PlasterMaroon', 'b')
    b.box((-D / 2 - .14, -Y - .14, hp + 1.2), (D / 2 + .14, Y + .14, hp + 1.38), 'DarkWood')
    stupa(b, 0, 0, hp + 1.38, 3.6, lod)
    for sy in (-1, 1):
        stupa(b, 0, sy * 2.0, hp + 1.38, 2.0, max(lod, 1))
    anchor('SM_KaniGate', 'pass', -D / 2 - 1.2, 0, 0, math.pi)
    anchor('SM_KaniGate', 'pass', D / 2 + 1.2, 0, 0, 0)


def chorten_b(b, lod):
    """Khumbu trail chorten: rough stone plinth, whitewashed steps, bell dome, thirteen white rings, gilded sun and moon."""
    shape()
    n = (24, 14, 8)[lod]
    b.box((-2.0, -2.0, -2.2), (2.0, 2.0, .7), 'StoneWall', 'b')
    b.box((-1.75, -1.75, .7), (1.75, 1.75, 1.6), 'Plaster', 'b')
    if lod < 2:
        b.box((1.72, -.35, .95), (1.78, .35, 1.42), 'PlasterBlack')
    b.box((-1.95, -1.95, 1.6), (1.95, 1.95, 1.78), 'PlasterMaroon')
    for r, z in ((1.6, 1.78), (1.4, 2.08), (1.2, 2.38)):
        b.box((-r, -r, z), (r, r, z + .3), 'Plaster', 'b')
    b.lathe([(.95, 2.68), (1.25, 2.85), (1.3, 3.25), (1.12, 3.75), (.78, 4.05), (.45, 4.15)], n, 'White')
    b.box((-.48, -.48, 4.1), (.48, .48, 4.6), 'PlasterMaroon')
    b.box((-.58, -.58, 4.6), (.58, .58, 4.7), 'DarkWood')
    k = (13, 7, 0)[lod]
    if k:
        p = []
        for i in range(k):
            r = .42 - .26 * i / k
            q = 4.7 + i * 1.55 / k
            p += [(r * .82, q), (r, q + .03), (r, q + 1.55 / k * .8), (r * .82, q + 1.55 / k)]
        b.lathe(p, max(8, n // 2), 'Plaster')
    else:
        b.lathe([(.42, 4.7), (.16, 6.25)], 6, 'Plaster', smooth=False)
    b.lathe([(.06, 6.25), (.34, 6.3), (.36, 6.36), (.1, 6.42), (.13, 6.55), (0, 6.75)], max(8, n // 2), 'Gold')
    if lod < 2:
        b.lathe([(0, 6.78), (.1, 6.84), (.09, 6.92), (0, 6.98)], 8, 'Gold')
    anchor('SM_Chorten_B', 'front', 2.4, 0, 0)


def lhatse(b, lod):
    """Pass cairn: a heap of stones bristling with flag sticks and white scarves."""
    S = shape()
    mound(b, S, 1.5, 1.4, 1.6, lod, 'StoneWall', (40, 12, 0))
    dirs = [(S.uniform(0, 6.28), S.uniform(.1, .45), S.uniform(2.4, 3.3)) for _ in range(6)]
    for k, (a, sp, top) in enumerate(dirs):
        if lod == 2 and k > 1:
            break
        p0 = (0, 0, 1.0)
        p1 = (math.cos(a) * sp * top, math.sin(a) * sp * top, top)
        b.beam(p0, p1, .06, .06, 'Wood')
        if lod < 2:
            for i in range(4 if lod == 0 else 2):
                q = .55 + .1 * i
                c = [p0[j] + (p1[j] - p0[j]) * q for j in range(3)]
                d = (math.cos(a + 1.2), math.sin(a + 1.2))
                m = 'White' if (k + i) % 3 == 0 else 'Flags'
                dface(b, [(c[0], c[1], c[2]), (c[0] + d[0] * .34, c[1] + d[1] * .34, c[2] - .05), (c[0] + d[0] * .32, c[1] + d[1] * .32, c[2] - .4), (c[0], c[1], c[2] - .38)], m, flaguv((k + i) % 5) if m == 'Flags' else None)
    anchor('SM_Lhatse', 'front', 2.0, 0, 0)


def mani_stones(b, lod):
    """Heap of carved and painted mani tablets leaning on a low stone bank."""
    S = shape()
    b.box((-1.6, -.8, -.6), (1.6, .8, .45), 'StoneWall', 'b')
    b.box((-1.4, -.45, .45), (1.4, .45, .75), 'StoneWall', 'b')
    tabs = []
    for i in range(26):
        sd = 1 if i % 2 else -1
        tabs.append((sd, S.uniform(-1.4, 1.3), S.uniform(.28, .55), S.uniform(.3, .65), math.radians(S.uniform(10, 24)), str(S.choice(['Slate', 'Slate', 'Slate', 'Plaster', 'PlasterMaroon']))))
    for i, (sd, x, w, h, ln, m) in enumerate(tabs[:(26, 12, 0)[lod]]):
        i0 = len(b.v)
        b.box((-w / 2, -.03, 0), (w / 2, .03, h), m)
        th = sd * ln
        c, s = math.cos(th), math.sin(th)
        b.tf(lambda u, v, w_: (x + u, sd * (.82 + h * math.sin(ln)) + v * c - w_ * s, -.05 + v * s + w_ * c), i0)
    if lod == 0:
        for i in range(6):
            x = S.uniform(-1.2, 1.2)
            b.box((x - .22, -.18, .75), (x + .22, .18, .8), str(S.choice(['Slate', 'Plaster'])))
    anchor('SM_ManiStones', 'front', 0, 1.6, 0, math.pi / 2)


# ---------------------------------------------------------------- ruins
def ruin_house_a(b, lod):
    """Roofless house: broken dry-stone walls, a collapsed corner, fallen timbers and rubble."""
    S = shape()
    L, Wd, t = 8., 6.2, .55
    x, y = Wd / 2, L / 2
    tops = {'f': crumble(S, L, .4, 2.6, ends=(.15, 2.2)), 'b': crumble(S, L, 1.3, 3.0), 's': crumble(S, Wd - 2 * t, .1, 1.6, ends=(.6, .2)), 'n': crumble(S, Wd - 2 * t, 1.1, 3.1)}
    room(b, L, Wd, tops, t, lod, ops={'f': [(y + .35, y + 1.25, .1, 1.7)], 'b': [(2.2, 2.9, .9, 1.8)], 'n': [(1.6, 2.3, 1.0, 1.9)]})
    mounds = [(S.uniform(-1.5, 1.5), S.uniform(-2.5, 2.5), S.uniform(1.0, 1.6), S.uniform(.35, .7)) for _ in range(2)]
    for cx, cy, r, h in mounds:
        mound(b, S, r, r * .8, h, lod, 'StoneWall', (14, 5, 0), -.05, cx, cy)
    mound(b, S, 1.9, 1.4, .8, lod, 'StoneWall', (16, 6, 0), -.1, x + .6, -y + .4)
    beams_fallen(b, S, [((-x + .3, y - 1.5, 2.2), (1.2, -1.0, .15)), ((-x + .3, -1.2, 2.0), (1.8, .8, .1)), ((x + .2, -2.6, .2), (x + 2.6, -1.4, .08))], lod)


def ruin_house_b(b, lod):
    """Bigger ruin: two rooms and a lean-to annex, one gable end still standing, a lone door frame."""
    S = shape()
    L, Wd, t = 10.5, 7., .6
    x, y = Wd / 2, L / 2
    gab = lambda u, f=crumble(S, Wd - 2 * t, -.4, .2): 2.9 + 1.5 * max(0., 1 - abs(u - (Wd - 2 * t) / 2) / ((Wd - 2 * t) / 2)) + f(u)
    tops = {'f': crumble(S, L, .6, 2.7), 'b': crumble(S, L, 1.0, 3.0, ends=(2.9, .8)), 's': crumble(S, Wd - 2 * t, .3, 1.9), 'n': gab}
    room(b, L, Wd, tops, t, lod, ops={'f': [(y - 2.6 - .5, y - 2.6 + .5, .1, 1.8), (y + 2.0 - .4, y + 2.0 + .4, .9, 1.8)], 'n': [((Wd - 2 * t) / 2 - .3, (Wd - 2 * t) / 2 + .3, 2.2, 3.0)]})
    dwall(b, (-x + t, .2), (x - t, .2), -1.2, crumble(S, Wd - 2 * t, .5, 1.6), .45, lod, 'StoneWall', [(2.4, 3.3, -2, 3)])
    ax = (-x, -x + 4.2)
    dwall(b, (ax[0] - 4.0 + .25, -y), (ax[0] - 4.0 + .25, -y + 4.2), -1.2, crumble(S, 4.2, .2, 1.3), .5, lod)
    dwall(b, (-x, -y + 4.2 - .25), (-x - 4.0, -y + 4.2 - .25), -1.2, crumble(S, 4.0, .2, 1.2), .5, lod)
    if lod < 2:
        yd = -2.6
        for s in (-1, 1):
            b.beam((x + .1, yd + s * .55, -.2), (x + .1, yd + s * .55, 1.9), .16, .16, 'DarkWood')
        b.box((x - .05, yd - .8, 1.9), (x + .25, yd + .8, 2.05), 'DarkWood')
    for cx, cy, r, h in [(S.uniform(-1.5, 1.5), S.uniform(-4, -1), 1.5, .6), (S.uniform(-1.5, 1.5), S.uniform(1, 4), 1.3, .8), (-x - 2, -y + 2, 1.4, .5)]:
        mound(b, S, r, r * .85, h, lod, 'StoneWall', (14, 5, 0), -.05, cx, cy)
    beams_fallen(b, S, [((-x + .4, 3.5, 2.6), (2.0, 1.0, .15)), ((x - .4, -3.2, 2.2), (-1.0, -4.3, .1)), ((-x + .4, -1.5, 2.3), (.5, -.3, .12)), ((-x - 3.6, -y + 1, .9), (-x - .8, -y + 3, .1))], lod)


def ruin_gompa(b, lod):
    """Ruined gompa: thick broken walls with patches of whitewash and a maroon frieze on the tallest corner,
    toppled pillars, timbers and rubble."""
    S = shape()
    L, Wd, t = 14., 11., .8
    x, y = Wd / 2, L / 2
    tops = {'f': crumble(S, L, .4, 3.4, 1.3), 'b': crumble(S, L, 2.4, 5.3, 1.3, ends=(5.6, 3.0)), 's': crumble(S, Wd - 2 * t, .8, 3.8, 1.3), 'n': crumble(S, Wd - 2 * t, 1.6, 4.6, 1.3, ends=(5.4, 2.0))}
    room(b, L, Wd, tops, t, lod, -2.0, ops={'f': [(y - .9, y + .9, .4, 2.6)], 'b': [(3.5, 4.3, 1.6, 2.8), (9.7, 10.5, 1.6, 2.8)], 's': [(4.3, 5.1, 1.6, 2.8)]})
    b.box((-x - .25, -y - .25, -2.2), (x + .25, y + .25, .4), 'StoneWall', 'b')
    for i in range(3):
        b.box((x - .2, -1.6 + .5 * (i == 2), -1.5), (x + 1.1 - i * .35, 1.6 - .3 * (i == 1), .4 - i * .13), 'StoneBlock', 'b')
    # surviving whitewash: thin skins where the wall still stands tall; the frieze on the back-north corner
    for side, p0, d, nrm, Lw in (('b', (-x, y), (0, -1), (-1, 0), L), ('n', (-x + t, y), (1, 0), (0, 1), Wd - 2 * t), ('f', (x, -y), (0, 1), (1, 0), L)):
        f = tops[side]
        for u0 in S.uniform(0, Lw - 2.5, 2):
            u1 = u0 + S.uniform(1.2, 2.5)
            zt = min(f(u) for u in np.linspace(u0, u1, 6)) - .35
            if zt < 1.0:
                continue
            q = [(p0[0] + d[0] * u + nrm[0] * .03, p0[1] + d[1] * u + nrm[1] * .03) for u in (u0, u1)]
            pts = [(*q[0], .45), (*q[1], .45), (*q[1], zt), (*q[0], zt)]
            outward = (q[1][1] - q[0][1]) * nrm[0] - (q[1][0] - q[0][0]) * nrm[1] > 0     # this winding faces (dy, -dx)
            b.face(pts if outward else pts[::-1], 'Plaster')
    zt = min(tops['b'](u) for u in np.linspace(0, 1.8, 5)) - .1
    if zt > 4.2:
        b.box((-x - .04, y - 1.8, 3.7), (-x + .3, y + .04, min(zt, 4.5)), 'PlasterMaroon', 'b')
    for px, py, hh in ((-1.0, -2.5, 1.3), (-1.0, 2.5, 2.2)):
        b.beam((px, py, -.2), (px, py, hh), .32, .32, 'RedWood')
    if lod < 2:
        b.beam((1.0, -1.5, .18), (3.2, .4, .18), .3, .3, 'RedWood')
    for cx, cy, r, h in [(S.uniform(-2.5, 1), S.uniform(-4.5, -1), 1.8, .9), (S.uniform(-2.5, 1), S.uniform(1, 4.5), 2.0, 1.1), (x - 2, y - 2.5, 1.5, .7), (-x - .6, y - 3, 1.6, .9)]:
        mound(b, S, r, r * .85, h, lod, 'StoneWall', (18, 6, 0), .3, cx, cy)
    beams_fallen(b, S, [((-x + .5, 4.0, 3.3), (1.5, 2.0, .5)), ((-x + .5, -3.0, 3.0), (2.0, -.5, .5)), ((x - .5, 5.0, 2.0), (-.5, 6.0, .45)), ((2.5, -5.5, .5), (-1.5, -6.0, .5))], lod)


def ruin_tower(b, lod):
    """Ruined watchtower: tapering hollow stone tower with a broken top, slit windows and a rubble-choked door."""
    S = shape()
    a, t = 2.4, .75
    i0 = len(b.v)
    tops = {'f': crumble(S, 2 * a, 3.2, 5.6, .9), 'b': crumble(S, 2 * a, 5.0, 7.8, .9), 's': crumble(S, 2 * a - 2 * t, 4.2, 7.0, .9), 'n': crumble(S, 2 * a - 2 * t, 4.6, 7.6, .9)}
    sl = [(a - .12, a + .12, 2.6, 3.4), (a - .12, a + .12, 4.7, 5.5)]
    room(b, 2 * a, 2 * a, tops, t, lod, -2.0, ops={'f': [(a - .45, a + .45, .0, 1.8), *sl], 'b': sl, 's': [(a - t - .12, a - t + .12, 3.6, 4.4)], 'n': [(a - t - .12, a - t + .12, 3.6, 4.4)]})
    b.tf(lambda px, py, pz: (px * (1 - .022 * max(0, pz)), py * (1 - .022 * max(0, pz)), pz), i0)
    if lod < 2:
        for yy in (-.9, .5):
            b.beam((-a + .4, yy, 3.05), (a - .4 - S.uniform(0, 1.4), yy, 3.05), .2, .2, 'DarkWood')
    mound(b, S, 1.4, 1.1, .9, lod, 'StoneWall', (14, 5, 0), -.05, a + .5, 0)
    mound(b, S, 2.2, 1.5, .7, lod, 'StoneWall', (16, 6, 0), -.1, -a - .8, S.uniform(-1, 1))
    mound(b, S, 1.0, 1.0, .6, lod, 'StoneWall', (8, 3, 0), -.05, 0, 0)


def ruin_chorten(b, lod):
    """Crumbling chorten: broken stone plinth with scraps of whitewash, a dome split open, spire rings in the grass."""
    S = shape()
    n = (18, 12, 8)[lod]
    b.box((-2.2, -2.2, -2.0), (2.2, 2.2, .6), 'StoneWall', 'b')
    b.box((-1.9, -1.9, .6), (1.9, .6, 1.1), 'StoneWall', 'b')
    b.box((-1.9, .6, .6), (.4, 1.9, 1.05), 'StoneWall', 'b')
    b.box((-1.6, -1.6, 1.1), (1.2, 1.6, 1.5), 'StoneWall', 'b')
    b.box((2.2, -2.0, -.2), (2.23, .4, .55), 'Plaster')
    b.box((-1.6, -2.23, -.1), (.8, -2.2, .5), 'Plaster')
    i0 = len(b.v)
    b.lathe([(1.15, 1.5), (1.42, 1.8), (1.46, 2.05)], n, 'Plaster')
    b.lathe([(1.46, 2.05), (1.46, 2.3), (1.3, 2.7)], n, 'StoneWall')
    b.lathe([(1.3, 2.7), (1.0, 2.72), (0, 2.6)], n, 'StoneWall', smooth=False)
    tl = math.radians(5)
    b.tf(lambda px, py, pz: (px * math.cos(tl) + (pz - 1.5) * math.sin(tl), py, 1.5 - px * math.sin(tl) + (pz - 1.5) * math.cos(tl)), i0)
    if lod < 2:
        for k in range(3 if lod == 0 else 1):
            cx, cy, a = S.uniform(2.6, 4.0) * (1 if k % 2 else -1), S.uniform(-2, 2), S.uniform(0, 3.1)
            j0 = len(b.v)
            r = .4 - .06 * k
            b.lathe([(r * .8, 0), (r, .04), (r, .14), (r * .8, .18)], 10, 'Plaster')
            ca, sa = math.cos(a), math.sin(a)
            b.tf(lambda px, py, pz: (cx + pz * ca - py * sa, cy + pz * sa + py * ca, r * .8 - px), j0)      # ring lying on its side
    mound(b, S, 1.15, 1.0, .75, lod, 'StoneWall', (12, 4, 0), 2.45, -.15, .1)      # the broken crown of the dome
    mound(b, S, 2.0, 1.5, .9, lod, 'StoneWall', (20, 7, 0), -.05, 2.4, 1.6)


def rubble_pile(b, lod):
    """Heap of fallen stones and a broken beam."""
    S = shape()
    mound(b, S, 1.9, 1.4, .9, lod, 'StoneWall', (30, 10, 0), -.05)
    beams_fallen(b, S, [((-1.6, -.4, .25), (1.1, .5, .75)), ((.2, -1.2, .4), (1.9, -.6, .08))], lod)


# ---------------------------------------------------------------- work and rest
def water_mill(b, lod):
    """Sherpa water mill: stone hut with a slate roof on a plinth over the wheel pit; a wooden flume comes in from -x."""
    shape()
    L, Wd, h, t = 3.4, 3.2, 1.9, .45
    x, y = Wd / 2, L / 2
    b.box((-x - .15, -y - .15, -2.0), (x + .15, y + .15, .3), 'StoneWall', 'b')
    b.box((-.5, -y - .18, -.7), (.5, -y - .14, .15), 'PlasterBlack')
    room(b, L, Wd, h, t, lod, ops={'f': [(y - .4, y + .4, .3, 1.6)]})
    b.box((x - t - .04, -.62, 1.58), (x + .08, .62, 1.72), 'DarkWood')
    gable(b, L, Wd, h, .75, .3, 'Slate', 'StoneWall', lod)
    p0, p1 = np.array((-x - 7.0, 0, 1.7)), np.array((-x - .1, 0, .05))
    if lod < 2:
        b.beam(p0, p1, .36, .05, 'Wood')
        for s in (-1, 1):
            b.beam(p0 + (0, s * .18, .12), p1 + (0, s * .18, .12), .05, .26, 'Wood')
        for q in np.linspace(.12, .8, 4):
            c = p0 + (p1 - p0) * q
            b.beam((c[0], 0, -1.2), (c[0], 0, c[2] - .03), .12, .12, 'DarkWood')
        flagpole(b, x + .35, y + .3, -.2, 3.6, lod)
    else:
        b.beam(p0 + (0, 0, .1), p1 + (0, 0, .1), .4, .25, 'Wood')
    anchor('SM_WaterMill', 'door', x + .3, 0, .3)
    anchor('SM_WaterMill', 'flume', -x - 7.0, 0, 1.7)


def field_hut(b, lod):
    """Field shelter by the potato terraces: stone walls, rusty iron lean-to roof held down with stones, a carrying basket."""
    shape()
    L, Wd, t = 3.6, 2.8, .42
    hb, hf = 1.95, 1.55
    x, y = Wd / 2, L / 2
    zr = lambda xx: hb + (hf - hb) * (xx + x) / Wd
    b.box((-x + t, -y + t, -1.0), (x - t, y - t, .08), 'Slate', 'b')
    room(b, L, Wd, {'f': zr(x - t), 'b': hb, 's': (zr(-x + t), zr(x - t)), 'n': (zr(-x + t), zr(x - t))}, t, lod, -1.0,
         ops={'f': [(y + .2 - .4, y + .2 + .4, .08, 1.3)]})
    b.box((x - t - .04, -.4, 1.28), (x + .06, .8, 1.4), 'DarkWood')
    x0, x1 = -x - .2, x + .4
    slab(b, [(x0, -y - .2, zr(x0)), (x1, -y - .2, zr(x1)), (x1, y + .2, zr(x1)), (x0, y + .2, zr(x0))], .04, 'MetalRust', 'MetalRust', 'MetalRust')
    for _ in range((6, 3, 0)[lod]):
        xx = kit.rng.uniform(x0 + .2, x1 - .2)
        rock(b, xx, kit.rng.uniform(-y, y), zr(xx) + .02, kit.rng.uniform(.12, .18))
    if lod < 2:
        b.lathe([(.12, 0), (.2, .06), (.3, .65), (.28, .68)], 8, 'Wood', (x + .5, -y + .5, 0), False)
    anchor('SM_FieldHut', 'door', x + .2, .2, .08)


def chautara(b, lod):
    """Porters' resting platform built round a tree (07 plants the tree in the middle): two stone tiers, a seat
    along the front and a ledge for setting down loads."""
    shape()
    A, Bh, h0 = 1.9, 3.1, .6
    def frame(a, bh, z0, z1, m):
        b.box((-a, -bh, z0), (a, -h0, z1), m, 'b')
        b.box((-a, h0, z0), (a, bh, z1), m, 'b')
        b.box((-a, -h0, z0), (-h0, h0, z1), m, 'b')
        b.box((h0, -h0, z0), (a, h0, z1), m, 'b')
    frame(A, Bh, -1.5, .55, 'StoneWall')
    frame(A - .45, Bh - .45, .55, 1.0, 'StoneWall')
    b.box((-h0, -h0, -1.5), (h0, h0, .9), 'StoneWall', 'b')
    if lod < 2:
        for yy in np.arange(-Bh + .45, Bh - .5, .7):
            b.box((A - .45 - .02, yy + .02, 1.0), (A - .45 + .14, yy + .68, 1.06), 'StoneBlock')
        for yy in np.arange(-Bh + .45, Bh - .5, .7):
            b.box((-A + .45 - .14, yy + .02, 1.0), (-A + .45 + .02, yy + .68, 1.06), 'StoneBlock')
    b.box((A, -Bh + .3, -.5), (A + .45, Bh - .3, .42), 'StoneBlock', 'b')
    anchor('SM_Chautara', 'rest', A + .3, 0, .42)
    anchor('SM_Chautara', 'tree', 0, 0, .9)


KIT = {'SM_HerderHut_A': herder_hut_a, 'SM_HerderHut_B': herder_hut_b, 'SM_SheepPen': sheep_pen, 'SM_YakTent': yak_tent, 'SM_Woodpile': woodpile_m,
       'SM_HayStack': haystack, 'SM_Gompa_Small': gompa_small, 'SM_PrayerWheelHouse': prayer_wheel_house, 'SM_KaniGate': kani_gate, 'SM_Chorten_B': chorten_b,
       'SM_Lhatse': lhatse, 'SM_ManiStones': mani_stones, 'SM_Ruin_House_A': ruin_house_a, 'SM_Ruin_House_B': ruin_house_b, 'SM_Ruin_Gompa': ruin_gompa,
       'SM_Ruin_Tower': ruin_tower, 'SM_Ruin_Chorten': ruin_chorten, 'SM_RubblePile': rubble_pile, 'SM_WaterMill': water_mill, 'SM_FieldHut': field_hut,
       'SM_Chautara': chautara}


def build(sc, names=None):
    """Build every model (3 LODs, a coarser LOD is kept only when it cuts the triangles by a fifth) into its own collection."""
    INF = {}
    for k, fn in KIT.items():
        if names and k not in names:
            continue
        col = bpy.data.collections.new(k)
        sc.collection.children.link(col)
        tr = []
        for l in range(3):
            kit.rng = np.random.default_rng(sum(map(ord, k)))
            b = B()
            fn(b, l)
            me = b.mesh(f'{k}_tmp')
            t = sum(len(p.vertices) - 2 for p in me.polygons)
            if tr and t > tr[-1] * .8:
                bpy.data.meshes.remove(me)
                continue
            me.name = f'{k}_LOD{len(tr)}'
            col.objects.link(bpy.data.objects.new(me.name, me))
            tr.append(t)
        bpy.context.view_layer.update()
        o = col.objects[0]
        bb = np.array([c[:] for c in o.bound_box])
        INF[k] = dict(tris=tr, dim=[round(x, 2) for x in o.dimensions], lo=bb.min(0).round(2).tolist(), hi=bb.max(0).round(2).tolist(), mats=[m.name for m in o.data.materials], anchors=ANCH.get(k, {}))
        print(k, tr, INF[k]['dim'], flush=True)
    return INF


if __name__ == '__main__':
    W = sys.argv[-1]
    kit.init(W)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    kit.make_mats()
    for m in list(kit.MATS):
        assert os.path.exists(f'{kit.TX}/T_{m}_D.jpg') or m in kit.SOLID, f'run 06_buildings.py first: T_{m}_D.jpg missing'
    INF = build(sc)
    json.dump(INF, open(f'{W}/w/lib_landmarks.json', 'w'), indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=f'{W}/w/lib_landmarks.blend')
    print('SAVED', len(INF))
