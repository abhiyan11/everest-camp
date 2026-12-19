"""Parametric Sherpa village kit: houses, lodge, monastery, chortens, flags, walls, bridges.
LOD0-2 of every piece come from the same code, so the simpler versions stay clean.
The shared mesh builder and helpers live in kit.py."""
import bpy, sys, os, math, json, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import kit
from kit import B, TILE, SOLID, MATS, tex, jpg, flaguv, facade, wins, walls, gable, rail, joists, flagpole, base, woodpile, tblock, pagoda

W = sys.argv[-1]
TX = f'{W}/tex'
kit.init(W)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
rng = np.random.default_rng(5)
LAY = json.load(open(f'{W}/w/layout.json'))


# ---------------------------------------------------------------- textures
# colours below are display-referred (sRGB) values because they are written straight to JPEG
tex('StoneWall', 'stacked_stone_wall', .35, (.95, .97, 1.), 1.7)
tex('StoneBlock', 'stone_wall_04', .8, gain=1.1)
tex('Plaster', 'white_rough_plaster', .8, (1, .985, .95), 1.08, even=.6)
tex('PlasterMaroon', 'white_rough_plaster', colour=(.42, .17, .13), even=.5)
tex('PlasterBlack', 'white_rough_plaster', colour=(.15, .13, .13), even=.5)
tex('Slate', 'roof_slates_03', .7)
tex('MetalRust', 'rusty_corrugated_iron', .62, (1, .95, .9), 1.5, zinc=.75)
tex('MetalBlue', 'rusty_corrugated_iron', colour=(.20, .43, .66))
tex('MetalGreen', 'rusty_corrugated_iron', colour=(.27, .47, .38))
tex('DarkWood', 'dark_wooden_planks', gain=1.1)
tex('Wood', 'weathered_planks', gain=1.3, tint=(1.08, 1, .9))
tex('BlueWood', 'blue_painted_planks', gain=1.05)
tex('RedWood', 'weathered_planks', colour=(.55, .24, .17))
tex('DirtPath', 'stony_dirt_path')

# prayer flags: the five traditional colours with an abstract block-print pattern (no real scripture)
F = np.zeros((512, 1280, 3), 'f4')
for i, c in enumerate([(.18, .36, .70), (.90, .88, .83), (.74, .20, .17), (.20, .56, .33), (.90, .74, .22)]):
    t = np.ones((512, 256, 1), 'f4')
    for rw in range(9):
        y = 60 + rw * 44
        x = 26
        while x < 225:
            wd = int(rng.integers(5, 17))
            hh = int(rng.integers(9, 24))
            t[y + int(rng.integers(0, 8)):y + hh, x:x + wd] = .6
            x += wd + int(rng.integers(3, 8))
    t[180:330, 78:180] = 1
    yy, xx = np.mgrid[0:512, 0:256]
    q = np.hypot(yy - 255, xx - 128)
    t[(q < 52) & (q > 44)] = .55
    t[q < 20] = .6
    F[:, i * 256:(i + 1) * 256] = np.array(c, 'f4') * t * (1 + .12 * fbm(xx / 30, yy / 30, 3, i))[..., None]
jpg(f'{TX}/T_Flags_D.jpg', F)

kit.make_mats()


def houseA(roof, wall):
    def f(b, lod):
        L, W_ = 8, 6.2
        base(b, L, W_)
        walls(b, L, W_, .45, 3.1, wins(L, 4, .95, 1.28, 1.15, 1), wins(L, 2, .8, 1.4, .9), wins(W_, 1, .8, 1.4, .9), wall, lod)
        joists(b, L, W_, 3.1, lod)
        gable(b, L, W_, 3.2, 1.55, .65, roof, 'Wood', lod)
        woodpile(b, W_ / 2 + .2, 1.6, 3.8, -.05, 1.1, lod)
        b.box((-1.5, 2.2, 3.5), (-1., 2.7, 5.3), 'StoneWall', 'b')
        if lod < 2:
            b.box((W_ / 2 + .18, -1.8, -.3), (W_ / 2 + 1., -.2, .28), 'StoneBlock', 'b')
    return f


def houseB(roof, trim):
    def f(b, lod):
        L, W_ = 11.5, 6.
        x, y = W_ / 2, L / 2
        k = dict(frame=trim, tib=False)
        base(b, L, W_)
        walls(b, L, W_, .45, 3.1, wins(L, 5, 1.2, 1.3, 1.35, 2), wins(L, 3, .9, 1.4, 1), wins(W_, 2, .9, 1.4, 1.05), 'Plaster', lod, **k)
        joists(b, L, W_, 3.15, lod)
        walls(b, L, W_, 3.25, 5.8, wins(L, 5, 1.25, 4.15, 1.25, 1), wins(L, 3, .9, 4.2, 1), wins(W_, 2, .9, 4.2, 1.05), 'Plaster', lod, **k)
        gable(b, L, W_, 5.8, 1.35, .6, roof, 'Plaster', lod, 1.35)
        b.box((x, -y, 3.05), (x + 1.7, y, 3.25), 'Wood')
        for yy in np.linspace(-y + .08, y - .08, 5):
            b.beam((x + 1.6, yy, -.5), (x + 1.6, yy, 5.45), .14, .14, trim)
        rail(b, (x + 1.6, -y), (x + 1.6, y), 3.25, trim, lod)
        rail(b, (x, -y), (x + 1.6, -y), 3.25, trim, lod)
        rail(b, (x, y), (x + 1.6, y), 3.25, trim, lod)
        b.box((x, -y, -.6), (x + 2., y, .1), 'StoneBlock', 'b')
        if lod < 2:
            for i in range(12):
                b.box((x - 2.6 + i * .28, y + .2, -.4), (x - 2.32 + i * .28, y + 1.3, 3.2 - i * .27), 'StoneBlock', 'b')
    return f


def houseC(roof, up='Plaster'):
    def f(b, lod):
        L, W_ = 12.5, 8
        base(b, L, W_)
        walls(b, L, W_, .45, 3.2, wins(L, 5, 1.05, 1.3, 1.3, 2), wins(L, 3, .8, 1.5, .9), wins(W_, 2, .8, 1.5, 1), 'StoneWall', lod)
        joists(b, L, W_, 3.25, lod)
        walls(b, L, W_, 3.35, 6.1, wins(L, 6, 1.2, 4.2, 1.35), wins(L, 4, .9, 4.3, 1.1), wins(W_, 3, .95, 4.3, 1.2), up, lod)
        joists(b, L, W_, 6.15, lod)
        gable(b, L, W_, 6.25, 1.75, .75, roof, 'Wood', lod)
        flagpole(b, W_ / 2 + .6, L / 2 + .4, -.5, 8.5, lod)
        woodpile(b, W_ / 2 + .2, -5.6, -3.6, -.05, 1.3, lod)
        if lod < 2:
            b.box((W_ / 2 + .18, -.9, -.3), (W_ / 2 + 1.1, .9, .28), 'StoneBlock', 'b')
    return f


def lodge(b, lod):
    L, W_ = 12, 10
    X, Y = W_ / 2, L / 2
    base(b, L, W_)
    z = .45
    for fl in range(4):
        fr = [(1, L - 1, z + .8, z + 2.35, 'w')] if fl == 3 else wins(L, 5, 1.35, z + .95, 1.35, 2 if fl == 0 else None)
        walls(b, L, W_, z, z + 2.85, fr, wins(L, 4, 1., z + 1, 1.15), wins(W_, 3, 1.15, z + .95, 1.3), 'Plaster', lod, frame='Wood', tib=False)
        z += 2.85
        b.box((-X - .22, -Y - .22, z - .12), (X + .22, Y + .22, z + .1), 'White')
        z += .1
    for a, c in (((-X - .1, -Y - .1), (X + .1, -Y + .12)), ((-X - .1, Y - .12), (X + .1, Y + .1)), ((-X - .1, -Y), (-X + .12, Y)), ((X - .12, -Y), (X + .1, Y))):
        b.box((*a, z), (*c, z + .8), 'Plaster')
    b.box((-3, -3, z), (1, 1.5, z + 2.3), 'Plaster', 'b')
    b.box((-3.3, -3.3, z + 2.3), (1.3, 1.8, z + 2.42), 'MetalBlue')
    flagpole(b, X - .5, Y - .5, z, 4.5, lod)
    b.box((X, -Y, 2.95), (X + 3., Y, 3.05), 'MetalRust')
    for y in np.linspace(-5.8, 5.8, 5):
        b.beam((X + 2.8, y, -.8), (X + 2.8, y, 2.95), .14, .14, 'Wood')
    rail(b, (X + 2.8, 1.2), (X + 2.8, 5.8), .05, 'Wood', lod)
    rail(b, (X + 2.8, -5.8), (X + 2.8, -1.2), .05, 'Wood', lod)
    b.box((X, -Y, -1.), (X + 3., Y, .05), 'StoneBlock', 'b')


def hall(roof):
    def f(b, lod):
        L, W_ = 18, 8
        base(b, L, W_)
        walls(b, L, W_, .45, 3.5, wins(L, 9, 1.45, 1.28, 1.6, 4), wins(L, 5, 1, 1.5, 1.1), wins(W_, 3, 1.2, 1.3, 1.4), 'StoneBlock', lod, frame='Wood', tib=False)
        joists(b, L, W_, 3.5, lod)
        gable(b, L, W_, 3.6, 1.9, .9, roof, 'Wood', lod)
        woodpile(b, W_ / 2 + .25, 5.2, 8.2, -.05, 1.2, lod)
        if lod < 2:
            b.box((W_ / 2 + .18, -1.1, -.3), (W_ / 2 + 1.2, 1.1, .28), 'StoneBlock', 'b')
    return f


def shed(b, lod):
    L, W_ = 5, 4
    base(b, L, W_, .2)
    walls(b, L, W_, .2, 2.3, [(1.8, 2.9, .25, 2.05, 'd')], [], [], 'StoneWall', lod)
    gable(b, L, W_, 2.3, .9, .45, 'MetalRust', 'Wood', lod)



def monastery(b, lod):
    z = tblock(b, -4, 0, 26, 15, 0, 3, lod, 7, 4)
    pagoda(b, -4, 0, z, 6.2)
    z1 = tblock(b, 5.2, -9.8, 11, 11, -.6, 2, lod, 3, 3)
    z2 = tblock(b, 5.2, 10.2, 12, 11, -.6, 2, lod, 3, 3)
    tblock(b, -5, 19.5, 11, 10, -.8, 1, lod, 3, 3)
    tblock(b, -5, -19, 10, 9, -.8, 1, lod, 3, 3)
    for x, y, zz in ((9.4, -14, z1), (9.4, 14.8, z2), (1.6, -10, z), (1.6, 10, z)):
        b.lathe([(.28, 0), (.3, .5), (.2, .6), (.26, .9), (.08, 1.1), (.05, 1.6), (0, 1.7)], 10 if lod < 1 else 6, 'Gold', (x, y, zz))
    b.box((3.4, -4, 2.9), (7.6, 4, 3.2), 'RedWood')
    for y in (-3.6, -1.3, 1.3, 3.6):
        b.beam((7.2, y, -1), (7.2, y, 2.9), .35, .35, 'RedWood')
    b.box((3.2, -4.4, 3.2), (8., 4.4, 3.5), 'Gold')
    for i in range(8):
        b.box((3.4, -4.2, -3), (8.4 + i * .38, 4.2, -.02 - i * .19), 'StoneBlock', 'b')


def chorten(h):
    def f(b, lod):
        n = (28, 16, 8)[lod]
        s = h / 9.
        b.box((-3.4 * s, -3.4 * s, -2.5), (3.4 * s, 3.4 * s, .8 * s), 'StoneBlock', 'b')
        for r, z in ((2.8, .8), (2.45, 1.3), (2.1, 1.8), (1.8, 2.3)):
            b.box((-r * s, -r * s, z * s), (r * s, r * s, (z + .5) * s), 'Plaster', 'b')
        b.lathe([(r * s, z * s) for r, z in ((1.35, 2.8), (1.75, 3.2), (1.9, 3.8), (1.75, 4.4), (1.3, 4.85), (.7, 5.05))], n, 'White')
        b.box((-.62 * s, -.62 * s, 4.95 * s), (.62 * s, .62 * s, 5.75 * s), 'Gold')
        b.box((-.75 * s, -.75 * s, 5.75 * s), (.75 * s, .75 * s, 5.87 * s), 'RedWood')
        if lod < 2:
            for a in range(4):
                i0 = len(b.v)
                for sy in (-.16, .16):
                    b.face([(.63 * s, (sy + u) * s, v * s) for u, v in ((-.11, 5.35), (0, 5.29), (.11, 5.35), (0, 5.42))], 'White')
                    b.face([(.635 * s, (sy + u) * s, v * s) for u, v in ((-.035, 5.32), (.035, 5.32), (.035, 5.4), (-.035, 5.4))], 'PlasterBlack')
                b.rot(a * math.pi / 2, (0, 0, 0), i0)
        p = []
        for i in range(13):
            r = (.6 - .038 * i) * s
            z = (5.87 + i * .17) * s
            p += [(r * .8, z), (r, z + .03 * s), (r, z + .12 * s), (r * .8, z + .15 * s)]
        b.lathe(p, max(8, n // 2), 'Gold')
        z = 8.1 * s
        b.lathe([(.1 * s, z), (.45 * s, z), (.45 * s, z + .12 * s), (.12 * s, z + .2 * s), (.16 * s, z + .4 * s), (0, z + .9 * s)], 12, 'Gold')
    return f


def cairn(b, lod):
    """Dry-stone ridge shrine, laid stone by stone in LOD0."""
    for r, z0, z1 in ((1.55, -1., .7), (1.15, .7, 2.6), (1.4, 2.6, 2.85), (.8, 2.85, 3.5), (1.0, 3.5, 3.65), (.55, 3.65, 4.1)):
        rows = max(1, int((z1 - z0) / .16)) if lod < 1 else 1
        for k in range(rows):
            za, zb = z0 + (z1 - z0) * k / rows, z0 + (z1 - z0) * (k + 1) / rows
            t = r * (1 - .06 * k / rows)
            if lod >= 1:
                b.box((-t, -t, za), (t, t, zb), 'StoneWall')
                continue
            for e in range(4):
                i1 = len(b.v)
                y = -t
                while y < t - .05:
                    w = min(rng.uniform(.22, .55), t - y)
                    b.box((t - .35, y + .008, za + .005), (t + rng.uniform(-.05, .05), y + w - .008, zb - .005), 'StoneWall', 'wb')
                    y += w
                b.rot(e * math.pi / 2, (0, 0, 0), i1)
            b.box((-t + .12, -t + .12, za), (t - .12, t - .12, zb), 'StoneWall')
    b.lathe([(.35, 4.1), (.4, 4.2), (.12, 4.35), (.08, 4.9), (0, 5.)], 8, 'Gold')


def flagline(span, sag):
    def f(b, lod):
        n = (24, 10, 6)[lod]

        def P(t):
            return np.array([(t - .5) * span, 0, -4 * sag * t * (1 - t)])
        for i in range(n):
            b.beam(P(i / n), P((i + 1) / n), .015, .015, 'Rope')
        k = int(span / .34)
        h = .34
        for i in range(k):
            a, e = P((i + .06) / k), P((i + .94) / k)
            c = i % 5
            r, r2 = rng.uniform(-.16, .16, 2)
            if rng.random() < .04:
                continue
            if lod:
                b.face([a + [0, r, -h], e + [0, r2, -h], e, a], 'Flags', flaguv(c))
                continue
            b.face([a + [0, r * .5, -h * .5], e + [0, r2 * .5, -h * .5], e, a], 'Flags', flaguv(c, .5, 1))
            b.face([a + [.01, r, -h], e + [-.01, r2, -h * .97], e + [0, r2 * .5, -h * .5], a + [0, r * .5, -h * .5]], 'Flags', flaguv(c, 0, .5))
    return f


def pole(b, lod):
    flagpole(b, 0, 0, -1, 7, lod)


def banner(b, lod):
    b.lathe([(.08, -1), (.05, 8.5), (0, 8.6)], 8, 'Wood')
    n = 14 if lod < 1 else 5
    for i in range(n):
        z0, z1 = 1.6 + 6.6 * i / n, 1.6 + 6.6 * (i + 1) / n
        s0, s1 = .14 * math.sin(z0 * 1.7), .14 * math.sin(z1 * 1.7)
        b.face([(.05, 0, z0), (.75, s0, z0 - .05), (.75, s1, z1 - .05), (.05, 0, z1)], 'Flags', flaguv(int(i * 5 / n), (i % 3) / 3, (i % 3 + 1) / 3))


def wallseg(b, lod):
    if lod > 0:
        b.box((-2, -.28, -.9), (2, .28, .95), 'StoneWall', 'b')
        return
    b.box((-2, -.22, -.9), (2, .22, .85), 'StoneWall', 'b')
    for sy in (-1, 1):
        z = -.1
        while z < .85:
            h = rng.uniform(.11, .19)
            x = -2.
            while x < 1.97:
                w = min(rng.uniform(.18, .5), 2 - x)
                y = .22 + rng.uniform(.02, .1)
                b.box((x + .006, min(0, sy * y), z), (x + w - .006, max(0, sy * y), z + h - .006), 'StoneWall', 'b')
                x += w
            z += h
    x = -2.
    while x < 1.95:
        w = min(rng.uniform(.3, .6), 2 - x)
        b.box((x, -.3, .86), (x + w - .01, .3, .94 + rng.uniform(0, .07)), 'StoneBlock')
        x += w


def fence(b, lod):
    for x in (-1.5, 0):
        b.beam((x, 0, -.5), (x + .03, 0, 1.1), .11, .11, 'Wood')
    for z in (.4, .85):
        b.beam((-1.6, .07, z), (1.6, .07, z + .04), .06, .1, 'Wood')


def stairs(b, lod):
    """3 m wide, climbs 2.4 m over 4.8 m toward -x."""
    for i in range(16):
        b.box((-2.4, -1.5, -1.2), (2.4 - i * .3, 1.5, i * .15 + .15), 'StoneBlock', 'b')
    for s in (-1, 1):
        b.box((-2.4, s * 1.5 - .2, -1.5), (2.4, s * 1.5 + .2, .5), 'StoneWall', 'b')


def stall(b, lod):
    for x in (-1.2, 1.2):
        for y in (-1.6, 1.6):
            b.beam((x, y, -.2), (x, y, 2.3 if x < 0 else 2.), .08, .08, 'Wood')
    b.face([(-1.5, -1.9, 2.35), (1.6, -1.9, 1.95), (1.6, 1.9, 1.95), (-1.5, 1.9, 2.35)], 'TarpBlue')
    b.box((-.2, -1.5, .75), (1., 1.5, .85), 'Wood')
    b.box((-.1, -1.4, 0), (.9, 1.4, .75), 'DarkWood')
    if lod < 1:
        for i in range(14):
            x, y = rng.uniform(0, .7), rng.uniform(-1.3, 1.2)
            b.box((x, y, .85), (x + rng.uniform(.12, .3), y + rng.uniform(.12, .3), .85 + rng.uniform(.06, .3)), ('Wood', 'RedWood', 'BlueWood', 'Plaster', 'DarkWood')[i % 5])


def table(b, lod):
    b.box((-.4, -1, .7), (.4, 1, .78), 'Wood')
    for x in (-.75, .75):
        b.box((x - .15, -1, .42), (x + .15, 1, .48), 'Wood')
    for y in (-.75, .75):
        b.beam((-.75, y, .38), (.75, y, .38), .08, .08, 'Wood')
        b.beam((.45, y, -.1), (-.3, y, .7), .08, .08, 'Wood')
        b.beam((-.45, y, -.1), (.3, y, .7), .08, .08, 'Wood')


def mani(b, lod):
    b.box((-3, -.8, -.8), (3, .8, 1.1), 'StoneWall', 'b')
    b.box((-3.1, -.9, 1.1), (3.1, .9, 1.2), 'StoneBlock')
    for i in range(22 if lod < 1 else 8):
        x = rng.uniform(-2.8, 2.4)
        s = 1 if i % 2 else -1
        w, h = rng.uniform(.3, .6), rng.uniform(.4, .85)
        p = [(x, s * .95, .05), (x + w, s * .95, .05), (x + w * .9, s * .84, h), (x + w * .1, s * .84, h)]
        b.face(p if s < 0 else p[::-1], 'Slate')


def bridge(Ln):
    """Steel-rope suspension footbridge along x; deck ends at z=0."""
    def f(b, lod):
        n = max(10, int(Ln / 1.2))
        sag = Ln * .035

        def P(t, y, z=0.):
            return ((t - .5) * Ln, y, -4 * sag * t * (1 - t) + z)
        for s in (-1, 1):
            for i in range(n):
                a, e = i / n, (i + 1) / n
                b.beam(P(a, s * .75, 1.15), P(e, s * .75, 1.15), .06, .06, 'Steel')
                b.beam(P(a, s * .65, -.08), P(e, s * .65, -.08), .07, .07, 'Steel')
            if lod < 2:
                m = n * (2 if lod < 1 else 1)
                for i in range(m + 1):
                    b.beam(P(i / m, s * .75, 1.15), P(i / m, s * .65, -.08), .02, .02, 'Steel')
            k = int(Ln / .4)
            for i in range(k):
                if rng.random() < .25:
                    continue
                a, e = (i + .1) / k, (i + .9) / k
                r = rng.uniform(0, .15) * s
                b.face([P(a, s * .77 + r, .83), P(e, s * .77 + r, .85), P(e, s * .77, 1.14), P(a, s * .77, 1.14)], 'Flags', flaguv(i % 5))
        m = int(Ln / .3) if lod < 1 else n
        for i in range(m):
            p, q = P(i / m, -.65), P((i + (.9 if lod < 1 else 1)) / m, -.65)
            top = [p, q, (q[0], .65, q[2]), (p[0], .65, p[2])]
            b.face(top, 'Wood')
            b.face([(v[0], v[1], v[2] - .04) for v in top[::-1]], 'Wood')
        for s in (-1, 1):
            x = s * Ln / 2
            b.box((min(x, x + s * 2.6), -1.5, -4), (max(x, x + s * 2.6), 1.5, .02), 'StoneBlock', 'b')
            for y in (-1.1, 1.1):
                b.box((x - .3 + s * .4, y - .25, 0), (x + .3 + s * .4, y + .25, 1.9), 'StoneBlock', 'b')
    return f


KIT = {'SM_House_A1': houseA('Slate', 'StoneWall'), 'SM_House_A2': houseA('MetalRust', 'StoneWall'), 'SM_House_B1': houseB('MetalRust', 'BlueWood'),
       'SM_House_B2': houseB('MetalGreen', 'RedWood'), 'SM_House_C1': houseC('MetalRust'), 'SM_House_C2': houseC('MetalBlue'), 'SM_House_C3': houseC('Slate', 'StoneBlock'),
       'SM_Lodge': lodge, 'SM_Hall_1': hall('MetalBlue'), 'SM_Hall_2': hall('MetalRust'), 'SM_Shed': shed, 'SM_Monastery': monastery, 'SM_Stupa': chorten(9.5),
       'SM_Chorten': chorten(4.5), 'SM_ShrineCairn': cairn, 'SM_FlagLine_10m': flagline(10, .9), 'SM_FlagLine_20m': flagline(20, 2.2), 'SM_FlagPole': pole,
       'SM_FlagBanner': banner, 'SM_StoneWall_4m': wallseg, 'SM_Fence_3m': fence, 'SM_StoneStairs': stairs, 'SM_MarketStall': stall, 'SM_Table': table, 'SM_ManiWall': mani}
for i, q in enumerate(LAY['bridges']):
    KIT[f'SM_Bridge_{i + 1:02d}'] = bridge(q['len'])

INF = {}
for k, fn in KIT.items():
    col = bpy.data.collections.new(k)
    sc.collection.children.link(col)
    tr = []
    for l in range(3):
        rng = kit.rng = np.random.default_rng(sum(map(ord, k)))      # the helpers in kit.py draw from the same stream
        b = B()
        fn(b, l)
        me = b.mesh(f'{k}_tmp')
        t = sum(len(p.vertices) - 2 for p in me.polygons)
        if tr and t > tr[-1] * .8:
            continue
        me.name = f'{k}_LOD{len(tr)}'
        col.objects.link(bpy.data.objects.new(me.name, me))
        tr.append(t)
    bpy.context.view_layer.update()
    o = col.objects[0]
    INF[k] = dict(tris=tr, dim=[round(x, 2) for x in o.dimensions], mats=[m.name for m in o.data.materials])
    print(k, tr, INF[k]['dim'], flush=True)
json.dump(INF, open(f'{W}/w/lib_village.json', 'w'), indent=1)
bpy.ops.wm.save_as_mainfile(filepath=f'{W}/w/lib_village.blend')
print('SAVED', len(INF))
