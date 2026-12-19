"""Shared Sherpa building kit, used by 06_buildings.py and 06b_landmarks.py: texture and material helpers, the B mesh
builder and the architectural pieces (facades, gables, rails, Tibetan blocks, ...).
Call init(W) once, then make_mats() after the T_* textures exist. Builders draw random numbers from kit.rng: callers that
need repeatable output re-seed it (kit.rng = np.random.default_rng(...)) before building each model."""
import bpy, os, math, shutil, numpy as np
from common import *

TX = PT = None          # set by init()
rng = np.random.default_rng(5)
MATS = {}


def init(W):
    global TX, PT
    TX = f'{W}/tex'
    PT = f'{W}/ph/textures'
    os.makedirs(TX, exist_ok=True)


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


# ---------------------------------------------------------------- materials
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


def make_mats():
    """Create every kit material (M_<TILE key>, M_Flags, M_<SOLID key>) into MATS, in a fixed order."""
    MATS.update({k: mat(k) for k in TILE})
    MATS['Flags'] = mat('Flags')
    for k, v in SOLID.items():
        MATS[k] = mat(k, *v)
    return MATS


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
