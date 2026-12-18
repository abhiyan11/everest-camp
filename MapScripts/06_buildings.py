"""Parametric Sherpa village kit: houses, lodge, monastery, chortens, flags, walls, bridges.
LOD0-2 of every piece come from the same code, so the simpler versions stay clean."""
import bpy, sys, os, math, json, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

W = sys.argv[-1]
TX = f'{W}/tex'
PT = f'{W}/ph/textures'
os.makedirs(TX, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
rng = np.random.default_rng(5)
LAY = json.load(open(f'{W}/w/layout.json'))


# ---------------------------------------------------------------- textures
def rd(p):
    b = oiio.ImageBuf(p)
    a = b.get_pixels(oiio.FLOAT)
    assert a.size, p
    return a


def jpg(p, a, q=94):
    a = np.ascontiguousarray(np.clip(a, 0, 1).astype('f4'))
    sp = oiio.ImageSpec(a.shape[1], a.shape[0], a.shape[2], 'uint8')
    sp.attribute('CompressionQuality', q)
    o = oiio.ImageOutput.create(p)
    assert o.open(p, sp)
    o.write_image(a)
    o.close()


def tex(name, srcn, sat=1., tint=(1, 1, 1), gain=1., colour=None, even=0., zinc=0.):
    d = rd(f'{PT}/{srcn}/{srcn}_Diffuse.jpg')[..., :3]
    d = lerp(d, np.median(d, (0, 1)), even)          # calm down strong blotches
    l = (d @ np.array([.3, .59, .11], 'f4'))[..., None]
    if zinc:                                         # patches of bare metal between the rust
        yy, xx = np.mgrid[0:d.shape[0], 0:d.shape[1]]
        u, v = xx / d.shape[1] * 2 * np.pi, yy / d.shape[0] * 2 * np.pi
        n = fbm(np.cos(u) * 1.6 + 5 + np.sin(v) * 2.1, np.sin(u) * 1.6 + np.cos(v) * 2.1, 5, 3)
        d = lerp(d, l * np.array([2.5, 2.42, 2.3], 'f4'), (ss(-.1, .25, n) * zinc)[..., None])
    if colour is not None:
        rust = ss(.06, .16, d[..., :1] - d[..., 2:3] - .10)
        d = lerp(np.clip(l / np.median(l), 0, 1.8) * np.array(colour, 'f4'), d * 1.5, rust * .35)
    else:
        d = (l + (d - l) * sat) * np.array(tint, 'f4') * gain
    jpg(f'{TX}/T_{name}_D.jpg', d)
    shutil.copy(f'{PT}/{srcn}/{srcn}_nor_gl.jpg', f'{TX}/T_{name}_N.jpg')
    shutil.copy(f'{PT}/{srcn}/{srcn}_arm.jpg', f'{TX}/T_{name}_ORM.jpg')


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


def mat(n, color=None, rough=.8, metal=0.):
    m = bpy.data.materials.new('M_' + n)
    m.use_nodes = True
    N = m.node_tree.nodes
    L = m.node_tree.links
    b = next(x for x in N if x.type == 'BSDF_PRINCIPLED')
    if color is not None:
        b.inputs['Base Color'].default_value = (*color, 1)
        b.inputs['Roughness'].default_value = rough
        b.inputs['Metallic'].default_value = metal
        return m

    def ti(s, nc):
        x = N.new('ShaderNodeTexImage')
        x.image = bpy.data.images.load(f'{TX}/T_{n}_{s}.jpg', check_existing=True)
        if nc:
            x.image.colorspace_settings.name = 'Non-Color'
        return x
    L.new(ti('D', 0).outputs[0], b.inputs['Base Color'])
    if n != 'Flags':
        nm = N.new('ShaderNodeNormalMap')
        L.new(ti('N', 1).outputs[0], nm.inputs['Color'])
        L.new(nm.outputs[0], b.inputs['Normal'])
        s = N.new('ShaderNodeSeparateColor')
        L.new(ti('ORM', 1).outputs[0], s.inputs[0])
        L.new(s.outputs[1], b.inputs['Roughness'])
    return m


TILE = {'StoneWall': 2.2, 'StoneBlock': 2.6, 'Plaster': 3., 'PlasterMaroon': 3., 'PlasterBlack': 3., 'Slate': 2.4, 'MetalRust': 2.,
        'MetalBlue': 2., 'MetalGreen': 2., 'DarkWood': 2., 'Wood': 2., 'BlueWood': 2., 'RedWood': 2., 'DirtPath': 3.}
SOLID = {'Glass': ((.02, .03, .035), .08, 0.), 'Gold': ((.83, .52, .12), .28, 1.), 'Rope': ((.12, .10, .08), .9, 0.),
         'Steel': ((.32, .33, .34), .45, 1.), 'White': ((.78, .76, .71), .85, 0.), 'TarpBlue': ((.02, .11, .42), .5, 0.)}
MATS = {k: mat(k) for k in TILE}
MATS['Flags'] = mat('Flags')
for k, v in SOLID.items():
    MATS[k] = mat(k, *v)


# ---------------------------------------------------------------- mesh builder
class B:
    def __init__(s):
        s.v = []; s.f = []; s.m = []; s.uv = []; s.sm = []

    def face(s, p, m, uv=None, smooth=False):
        i = len(s.v)
        s.v += [tuple(map(float, q)) for q in p]
        s.f.append(tuple(range(i, i + len(p))))
        s.m.append(m); s.uv.append(uv); s.sm.append(smooth)

    def box(s, a, b, m, skip=''):
        x0, y0, z0 = a
        x1, y1, z1 = b
        q = {'b': [(x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (x1, y0, z0)], 't': [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)],
             's': [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], 'n': [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
             'w': [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], 'e': [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)]}
        for k, p in q.items():
            if k not in skip:
                s.face(p, m)

    def beam(s, a, b, w, h, m):
        a, b = np.array(a, 'f8'), np.array(b, 'f8')
        d = (b - a) / np.linalg.norm(b - a)
        u = np.cross([0, 0, 1.], d)
        u = u / np.linalg.norm(u) if np.linalg.norm(u) > 1e-3 else np.array([1., 0, 0])
        v = np.cross(d, u)
        c = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
        A = [a + u * w / 2 * i + v * h / 2 * j for i, j in c]
        E = [b + u * w / 2 * i + v * h / 2 * j for i, j in c]
        for i in range(4):
            j = (i + 1) % 4
            s.face([A[i], A[j], E[j], E[i]], m)
        s.face(A[::-1], m)
        s.face(E, m)

    def lathe(s, prof, n, m, c=(0, 0, 0), smooth=True):
        for (r0, z0), (r1, z1) in zip(prof[:-1], prof[1:]):
            for k in range(n):
                a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
                p = [(c[0] + r * math.cos(t), c[1] + r * math.sin(t), c[2] + z) for r, t, z in ((r0, a, z0), (r0, b, z0), (r1, b, z1), (r1, a, z1))]
                if r1 < 1e-4:
                    p = p[:3]
                elif r0 < 1e-4:
                    p = [p[0], p[2], p[3]]
                s.face(p, m, None, smooth)

    def tf(s, fn, i0=0):
        s.v[i0:] = [fn(*p) for p in s.v[i0:]]

    def rot(s, ang, c, i0):
        ca, sa = math.cos(ang), math.sin(ang)
        s.tf(lambda x, y, z: (c[0] + x * ca - y * sa, c[1] + x * sa + y * ca, c[2] + z), i0)

    def mesh(s, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(s.v, [], s.f)
        used = sorted(set(s.m))
        for k in used:
            me.materials.append(MATS[k])
        me.polygons.foreach_set('material_index', [used.index(k) for k in s.m])
        me.polygons.foreach_set('use_smooth', s.sm)
        uv = []
        for f, m, c in zip(s.f, s.m, s.uv):
            if c:
                uv += c
                continue
            p = np.array([s.v[i] for i in f])
            n = np.cross(p[1] - p[0], p[2] - p[0])
            n = n / (np.linalg.norm(n) + 1e-12)
            u = np.cross([0, 0, 1.], n)
            u = u / np.linalg.norm(u) if np.linalg.norm(u) > .05 else np.array([1., 0, 0])
            v = np.cross(n, u)
            t = TILE.get(m, 2.)
            uv += [(float(q @ u / t), float(q @ v / t)) for q in p]
        me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.array(uv, 'f4').ravel())
        me.update()
        return me


# ---------------------------------------------------------------- architecture
def flaguv(c, v0=0., v1=1.):
    return [(c / 5 + .01, v0), (c / 5 + .19, v0), (c / 5 + .19, v1), (c / 5 + .01, v1)]


def facade(b, o, d, L, z0, z1, ops, m, lod, frame='DarkWood', tib=True, depth=.28):
    """Wall from origin o along unit direction d (outside = d rotated -90 degrees) with recessed openings (u0,u1,v0,v1,kind)."""
    n = (d[1], -d[0])

    def P(u, v, k=0.):
        return (o[0] + d[0] * u + n[0] * k, o[1] + d[1] * u + n[1] * k, v)
    us = sorted({0, L, *[x for q in ops for x in q[:2]]})
    vs = sorted({z0, z1, *[x for q in ops for x in q[2:4]]})
    for i in range(len(us) - 1):
        for j in range(len(vs) - 1):
            u, v = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
            if not any(q[0] < u < q[1] and q[2] < v < q[3] for q in ops):
                b.face([P(us[i], vs[j]), P(us[i + 1], vs[j]), P(us[i + 1], vs[j + 1]), P(us[i], vs[j + 1])], m)

    def bx(u0, u1, v0, v1, k0, k1, mm):
        c = [P(u, v, k) for k in (k1, k0) for u, v in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
        b.face(c[:4], mm)
        for i in range(4):
            j = (i + 1) % 4
            b.face([c[i + 4], c[j + 4], c[j], c[i]], mm)
    for u0, u1, v0, v1, kind in ops:
        w = u1 - u0
        g = -depth if lod < 2 else -.02
        if lod < 2:
            for a, e in (((u0, v0), (u1, v0)), ((u1, v0), (u1, v1)), ((u1, v1), (u0, v1)), ((u0, v1), (u0, v0))):
                b.face([P(*a, 0), P(*a, g), P(*e, g), P(*e, 0)], m)
        pane = [P(u0, v0, g), P(u1, v0, g), P(u1, v1, g), P(u0, v1, g)]
        if kind == 'w':
            b.face(pane, 'Glass')
            f = .09
            if lod < 2:
                for a in ((u0, u1, v0, v0 + f), (u0, u1, v1 - f, v1), (u0, u0 + f, v0, v1), (u1 - f, u1, v0, v1)):
                    bx(*a, g, g + .1, frame)
            if lod < 1:
                nb = max(1, round(w / .55))
                for k in range(1, nb):
                    x = u0 + w * k / nb
                    bx(x - .03, x + .03, v0, v1, g, g + .07, frame)
                vm = v0 + (v1 - v0) * .66
                bx(u0, u1, vm - .03, vm + .03, g, g + .07, frame)
        else:
            b.face(pane, 'DarkWood')
            if lod < 1:
                bx(u0, u0 + .12, v0, v1, g, .05, frame)
                bx(u1 - .12, u1, v0, v1, g, .05, frame)
        if lod < 2:
            bx(u0 - .18, u1 + .18, v1, v1 + .14, -.02, .16, frame)
            if tib:
                bx(u0 - .26, u1 + .26, v1 + .14, v1 + .24, -.02, .30, 'RedWood')
            if kind == 'w':
                bx(u0 - .12, u1 + .12, v0 - .1, v0, -.02, .12, frame)
        if tib and kind == 'w':      # flared black Tibetan surround
            for q in ([(u0 - .26, v0 - .12), (u0, v0 - .12), (u0, v1), (u0 - .17, v1)], [(u1, v0 - .12), (u1 + .26, v0 - .12), (u1 + .17, v1), (u1, v1)]):
                b.face([P(*x, .015) for x in q], 'PlasterBlack')
            if lod < 1:              # cloth valance
                nn = max(4, int(w / .18))
                for i in range(nn):
                    a, e = u0 + w * i / nn, u0 + w * (i + 1) / nn
                    zz = (.26, .30)[i % 2]
                    b.face([P(a, v1 + .05 - zz, .17), P(e, v1 + .05 - zz, .19), P(e, v1 + .05, .17), P(a, v1 + .05, .17)], 'Flags', flaguv(i % 5, .1, .9))


def wins(L, n, w, z, h, door=None, marg=.9):
    s = (L - 2 * marg) / n
    o = []
    for i in range(n):
        c = marg + s * (i + .5)
        o.append((c - .5, c + .5, z - .83, z + h, 'd') if i == door else (c - w / 2, c + w / 2, z, z + h, 'w'))
    return o


def walls(b, L, W_, z0, z1, fr, bk, sd, m, lod, **k):
    """Front faces +x, the long axis runs along y."""
    x, y = W_ / 2, L / 2
    facade(b, (x, -y), (0, 1), L, z0, z1, fr, m, lod, **k)
    facade(b, (-x, y), (0, -1), L, z0, z1, bk, m, lod, **k)
    facade(b, (-x, -y), (1, 0), W_, z0, z1, sd, m, lod, **k)
    facade(b, (x, y), (-1, 0), W_, z0, z1, sd, m, lod, **k)


def gable(b, L, W_, z, rise, ov, m, wall, lod, front=0.):
    """Pitched roof; overhang follows the slope below the wall top. Rafters underneath, weight stones on top."""
    x, y = W_ / 2, L / 2
    t = .07
    sl = rise / x
    R = z + rise + .04
    for sx, xe in ((1, x + ov + front), (-1, x + ov)):
        s2 = sl if sx < 0 or not front else min(sl, (rise + .5) / xe)
        ze = R - s2 * xe
        P = [(sx * xe, -sx * (y + ov), ze), (sx * xe, sx * (y + ov), ze), (0, sx * (y + ov), R), (0, -sx * (y + ov), R)]
        b.face([(p[0], p[1], p[2] + t) for p in P], m)
        b.face(P[::-1], 'Wood')
        for i in range(4):
            j = (i + 1) % 4
            b.face([P[i], P[j], (*P[j][:2], P[j][2] + t), (*P[i][:2], P[i][2] + t)], 'DarkWood')
        if lod < 1:
            n = int((L + 2 * ov) / .9)
            for i in range(n + 1):
                yy = -(y + ov) + .06 + i * (L + 2 * ov - .12) / n
                b.beam((sx * .05, yy, R - .08), (sx * (xe - .02), yy, ze - .05), .09, .12, 'DarkWood')
        if lod < 2:
            for i in range(int(L * (1.6 if lod < 1 else .7))):
                yy = rng.uniform(-y, y)
                xx = rng.uniform(.3, xe - .2)
                r = rng.uniform(.1, .2)
                i0 = len(b.v)
                b.lathe([(0, 0), (r, .03), (r * .8, r * .7), (0, r * .85)], 6, 'StoneBlock', (0, 0, 0), False)
                zz = R - s2 * xx + t - .02
                b.tf(lambda a, c, d: (a + sx * xx, c + yy, d + zz), i0)
        # wall infill up to the roof plane (gable triangle half)
        for sy in (-1, 1):
            tri = [(sx * x, sy * y, z), (0, sy * y, z), (0, sy * y, R - .02), (sx * x, sy * y, max(z, R - s2 * x - .02))]
            b.face(tri if sx * sy < 0 else tri[::-1], wall)
        zt = R - s2 * x - .02
        if zt > z + .02:
            q = [(sx * x, -sx * y, z), (sx * x, sx * y, z), (sx * x, sx * y, zt), (sx * x, -sx * y, zt)]
            b.face(q, wall)
    b.beam((0, -(y + ov), R + t), (0, y + ov, R + t), .35, .07, m)


def rail(b, p0, p1, z, m, lod, h=1.):
    p0, p1 = np.array(p0), np.array(p1)
    L = np.linalg.norm(p1 - p0)

    def q(t, zz):
        return (*(p0 + (p1 - p0) * t), zz)
    b.beam(q(0, z + h), q(1, z + h), .1, .08, m)
    b.beam(q(0, z + .14), q(1, z + .14), .07, .07, m)
    if lod < 1:
        n = int(L / .17)
        for i in range(n + 1):
            b.beam(q(i / n, z + .14), q(i / n, z + h), .05, .05, m)
    elif lod < 2:
        n = max(2, int(L / .7))
        for i in range(n + 1):
            b.beam(q(i / n, z + .14), q(i / n, z + h), .09, .09, m)


def joists(b, L, W_, z, lod):
    x, y = W_ / 2, L / 2
    b.box((-x - .06, -y - .06, z - .1), (x + .06, y + .06, z + .1), 'DarkWood')
    if lod < 1:
        for i in range(int(L / .45) + 1):
            yy = -y + i * .45
            b.box((x, yy - .07, z - .09), (x + .28, yy + .07, z + .07), 'RedWood')


def flagpole(b, x, y, z, h, lod):
    b.beam((x, y, z), (x, y, z + h), .08, .08, 'Wood')
    for i in range(int(h * .62 / .45)):
        zz = z + h - .2 - i * .45
        b.face([(x, y, zz - .45), (x + .38, y + .06 * math.sin(i * 2.), zz - .47), (x + .36, y + .1 * math.sin(i * 2. + 1), zz - .03), (x, y, zz)], 'Flags', flaguv(i % 5))


def base(b, L, W_, top=.45):
    b.box((-W_ / 2 - .18, -L / 2 - .18, -3), (W_ / 2 + .18, L / 2 + .18, top), 'StoneWall', 'b')


def woodpile(b, x, y0, y1, z, h, lod):
    if lod > 1:
        return
    if lod == 1:
        b.box((x, y0, z), (x + .5, y1, z + h), 'Wood')
        return
    r = .07
    for j in range(int(h / (2 * r))):
        for i in range(int((y1 - y0) / (2 * r))):
            yy, zz = y0 + r + i * 2 * r, z + r + j * 2 * r
            b.beam((x, yy, zz), (x + .45 + rng.uniform(-.05, .08), yy, zz), .12, .12, 'Wood')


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


def tblock(b, x, y, L, W_, z0, fl, lod, n, ns, bat=.018):
    """Tibetan block: inward-leaning white walls, maroon frieze, dark cornice."""
    i0 = len(b.v)
    b.box((-W_ / 2 - .1, -L / 2 - .1, z0 - 4), (W_ / 2 + .1, L / 2 + .1, z0), 'StoneWall', 'b')
    z = z0
    for k in range(fl):
        walls(b, L, W_, z, z + 3.3, wins(L, n, 1.05, z + 1.1, 1.5, n // 2 if k == 0 and n % 2 else None), wins(L, n, .9, z + 1.3, 1.2), wins(W_, ns, .95, z + 1.2, 1.35), 'Plaster', lod)
        z += 3.3
    walls(b, L, W_, z, z + 1.15, [], [], [], 'PlasterMaroon', lod)
    b.box((-W_ / 2 - .16, -L / 2 - .16, z - .12), (W_ / 2 + .16, L / 2 + .16, z + .02), 'White')
    b.box((-W_ / 2 - .22, -L / 2 - .22, z + 1.15), (W_ / 2 + .22, L / 2 + .22, z + 1.32), 'DarkWood')

    def lean(a, c, d):
        k = 1 - bat * max(0, d - z0)
        return (a * k + x, c * k + y, d)
    b.tf(lean, i0)
    return z + 1.32


def pagoda(b, x, y, z, s):
    b.box((x - s * .36, y - s * .36, z), (x + s * .36, y + s * .36, z + s * .42), 'PlasterMaroon', 'b')
    z += s * .42
    q = math.sqrt(2)
    for k, r in ((0, .68), (1, .42)):
        a = r * s
        c = a * .45
        h = s * .30
        for e in range(4):
            an = [math.pi / 4 + (e + i) * math.pi / 2 for i in (0, 1)]
            lo = [(x + a * q * math.cos(t), y + a * q * math.sin(t), z + .12 * s) for t in an]
            hi = [(x + c * q * math.cos(t), y + c * q * math.sin(t), z + h) for t in an]
            mid = ((lo[0][0] + lo[1][0]) / 2, (lo[0][1] + lo[1][1]) / 2, z)
            hm = ((hi[0][0] + hi[1][0]) / 2, (hi[0][1] + hi[1][1]) / 2, z + h - .03 * s)
            b.face([lo[0], mid, hm, hi[0]], 'Gold')
            b.face([mid, lo[1], hi[1], hm], 'Gold')
            b.face([lo[1], mid, lo[0], (x, y, z + .08 * s)], 'RedWood')
        z += h - .02 * s
        b.box((x - c * .95, y - c * .95, z - .1), (x + c * .95, y + c * .95, z + s * .12), 'PlasterMaroon' if k == 0 else 'Gold', 'b')
        z += s * .12
    b.lathe([(s * .12, 0), (s * .16, s * .06), (s * .07, s * .14), (s * .10, s * .2), (s * .04, s * .28), (0, s * .5)], 12, 'Gold', (x, y, z))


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
        rng = np.random.default_rng(sum(map(ord, k)))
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
