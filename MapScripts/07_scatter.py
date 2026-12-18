"""Place every tree, rock, cliff, plant, building and prop. Writes w/place.npz: one (n,7) array per mesh
(x east, y north, z up, rot x, rot y, rot z in radians [Blender XYZ euler], uniform scale)."""
import sys, os, json, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
W = sys.argv[-1]
T0 = time.time()
h = np.load(f'{W}/w/h3.npy')
M = np.load(f'{W}/w/masks.npy', mmap_mode='r')
TREE = np.load(f'{W}/w/tree.npy')
AUT = np.load(f'{W}/w/aut.npy')
TD = np.load(f'{W}/w/td.npy')
LAY = json.load(open(f'{W}/w/layout.json'))
f = np.load(f'{W}/w/river_fields.npz')
D4, HW4, LK4 = f['D'], f['HW'], f['LK']
LAKE = LAY['lake_level']
rng = np.random.default_rng(11)
PL = {}


def add(name, x, y, z, rx=0, ry=0, rz=0, s=1.):
    x = np.atleast_1d(np.asarray(x, 'f8'))
    if len(x):
        PL.setdefault(name, []).append(np.column_stack([np.broadcast_to(np.asarray(v, 'f8'), x.shape) for v in (x, y, z, rx, ry, rz, s)]))


def near(a, x, y):
    return a[np.clip(np.rint((H - y) / 2).astype(int), 0, 8128), np.clip(np.rint((x + H) / 2).astype(int), 0, 8128)]


def mk(x, y):
    return near(M, x, y).astype('f4') / 255


def slope(x, y, e=3.):
    gx = (at(h, x + e, y) - at(h, x - e, y)) / (2 * e)
    gy = (at(h, x, y + e) - at(h, x, y - e)) / (2 * e)
    return gx, gy


def jit(cell, x0=-H + 10, x1=H - 10, y0=-H + 10, y1=H - 10):
    gx, gy = np.meshgrid(np.arange(x0, x1, cell), np.arange(y0, y1, cell))
    gx = gx.ravel() + rng.uniform(-.48, .48, gx.size) * cell
    gy = gy.ravel() + rng.uniform(-.48, .48, gy.size) * cell
    return np.clip(gx, -H + 2, H - 2), np.clip(gy, -H + 2, H - 2)


def wet(x, y, z, m=1.):
    d, w, l = at(D4, x, y), at(HW4, x, y), at(LK4, x, y)
    return ((l > .3) & (z < LAKE + .4) & (d < 480)) | ((l <= .3) & (d < w + m))


hs = LAY['houses']
hx, hy, hr = (np.array([o[k] for o in hs]) for k in ('x', 'y', 'r'))


def clear_of_houses(x, y, m=1.5):
    ok = np.ones(len(x), bool)
    k = np.where(np.hypot(x + 190, y + 190) < 450)[0]
    for i in range(0, len(k), 20000):
        q = k[i:i + 20000]
        ok[q] = (np.hypot(x[q][:, None] - hx, y[q][:, None] - hy) > hr + m).all(1)
    return ok & (np.hypot(x - 40, y + 395) > 33) & (np.hypot(x + 196, y + 190) > 8)


POIS = {'village': (-190, -190, 330), 'lake': (1865, 92, 200), 'meadow': (-420, 980, 330), 'ridge': (LAY['pads'][2]['x'], LAY['pads'][2]['y'], 170), 'pines': (4700, 3780, 260), 'river_camp': (-2350, 300, 180), 'autumn_river': (2960, 2400, 170)}


def poi_dist(x, y):
    return np.min([np.hypot(x - a, y - b) for a, b, _ in POIS.values()], axis=0)


# ------------------------------------------------------------ forest
x, y = jit(7.6)
d = near(TREE, x, y) / 255.
k = rng.random(len(x)) < d ** .8 * .92
x, y = x[k], y[k]
z = at(h, x, y)
k = ~wet(x, y, z, 3) & clear_of_houses(x, y, 3) & (near(TD, x, y) > 3.2)
x, y, z = x[k], y[k], z[k]
au = near(AUT, x, y) / 255.
gold = rng.random(len(x)) < au * .85 + .015
s = rng.lognormal(0, .2, len(x)) * 1.05 * (1 - .5 * ss(3650, 4100, z))
s = np.where(rng.random(len(x)) < .16, s * .5, s)
t = rng.choice(3, len(x), p=[.52, .36, .12])
for g, sp in ((False, 'Fir'), (True, 'Larch')):
    for i, c in enumerate('ABC'):
        k = (gold == g) & (t == i)
        n = k.sum()
        add(f'SM_{sp}_{c}', x[k], y[k], z[k] - .12 * s[k], rng.normal(0, .025, n), rng.normal(0, .025, n), rng.uniform(0, 6.283, n), s[k])
print('trees', len(x), 'gold', int(gold.sum()))
# saplings along forest edges near the points of interest
x, y = jit(5.)
k = poi_dist(x, y) < 900
x, y = x[k], y[k]
d = near(TREE, x, y) / 255.
k = (rng.random(len(x)) < .16 * ss(.03, .3, d) * ss(1., .5, d)) & clear_of_houses(x, y, 2) & (near(TD, x, y) > 3)
x, y = x[k], y[k]
z = at(h, x, y)
k = ~wet(x, y, z, 2)
x, y, z = x[k], y[k], z[k]
t = rng.integers(0, 2, len(x))
for i in (0, 1):
    k = t == i
    add('SM_Sapling_' + 'AB'[i], x[k], y[k], z[k] - .03, 0, 0, rng.uniform(0, 6.28, k.sum()), rng.uniform(.7, 2.1, k.sum()))

# ------------------------------------------------------------ rocks
x, y = jit(13.)
m = mk(x, y)
p = m @ np.array([.0, .05, .085, .02, .03, .05, .05, .75, .0], 'f4')
k = (rng.random(len(x)) < p) & (near(TD, x, y) > 4) & clear_of_houses(x, y, 2.5)
x, y, m = x[k], y[k], m[k]
z = at(h, x, y)
names = ['SM_Boulder', 'SM_BoulderFlat', 'SM_MossRock_A', 'SM_MossRock_B', 'SM_MossRock_C', 'SM_MossRock_D']
t = np.where(m[:, 5] + m[:, 6] + m[:, 3] > .5, rng.integers(2, 6, len(x)), rng.choice(6, len(x), p=[.42, .34, .06, .06, .06, .06]))
s = rng.lognormal(-.15, .5, len(x)).clip(.3, 3.2) * np.where(m[:, 7] > .5, .72, 1)
for i, nm in enumerate(names):
    k = t == i
    n = k.sum()
    add(nm, x[k], y[k], z[k] - .28 * s[k], rng.normal(0, .18, n), rng.normal(0, .18, n), rng.uniform(0, 6.28, n), s[k])
print('boulders', len(x))
# small stones: river banks and trails near points of interest
x, y = jit(2.6)
k = poi_dist(x, y) < 520
x, y = x[k], y[k]
m = mk(x, y)
p = m @ np.array([0, .05, .16, .012, .03, .03, .02, .34, .02], 'f4')
k = (rng.random(len(x)) < p) & clear_of_houses(x, y, 1) & (near(TD, x, y) > 1.8)
x, y = x[k], y[k]
z = at(h, x, y)
t = rng.integers(0, 4, len(x))
s = rng.lognormal(-.75, .5, len(x)).clip(.12, 1.5)
for i in range(4):
    k = t == i
    n = k.sum()
    add('SM_SmallRock_' + 'ABCD'[i], x[k], y[k], z[k] - .12 * s[k], rng.normal(0, .25, n), rng.normal(0, .25, n), rng.uniform(0, 6.28, n), s[k])
print('stones', len(x))

# ------------------------------------------------------------ cliff pieces: set into steep rock, facing downhill
x, y = jit(26.)
gx, gy = slope(x, y, 8.)
sl = np.hypot(gx, gy)
m = mk(x, y)
p = ss(.95, 1.45, sl) * m[:, 1] * np.where(poi_dist(x, y) < 2600, .5, .10)
k = rng.random(len(x)) < p
x, y, gx, gy, sl = x[k], y[k], gx[k], gy[k], sl[k]
z = at(h, x, y)
yaw = np.arctan2(-gy, -gx) + np.pi / 2 + rng.normal(0, .3, len(x))      # meshes face local -Y
t = rng.choice(3, len(x), p=[.38, .34, .28])
s = rng.uniform(.8, 1.7, len(x))
for i, (nm, sink, inset) in enumerate((('SM_CliffWall', 4.5, 2.5), ('SM_CliffFace', 6.5, 2.), ('SM_RockSlab', 1.8, .8))):
    k = t == i
    ux, uy = gx[k] / sl[k], gy[k] / sl[k]
    add(nm, x[k] + ux * inset * s[k], y[k] + uy * inset * s[k], z[k] - sink * s[k] + inset * s[k] * sl[k] * .5, -np.clip(np.pi / 2 - np.arctan(sl[k] * 1.5), 0, .7) * .55, rng.normal(0, .08, k.sum()), yaw[k], s[k])
print('cliffs', len(x))

# ------------------------------------------------------------ ground plants around the points of interest
for nm, (cx, cy, R) in POIS.items():
    x, y = jit(.9 if nm == 'village' else 1.25, cx - R, cx + R, cy - R, cy + R)
    rr = np.hypot(x - cx, y - cy) / R
    k = (rr < 1) & (rng.random(len(x)) < ss(1., .72, rr))
    x, y = x[k], y[k]
    m = mk(x, y)
    k = clear_of_houses(x, y, .8) & (near(TD, x, y) > 1.9)
    x, y, m = x[k], y[k], m[k]
    z = at(h, x, y)
    k = ~wet(x, y, z, 1.5)
    x, y, z, m = x[k], y[k], z[k], m[k]
    gx, gy = slope(x, y, 1.)
    rx, ry = np.arctan(gy).clip(-.7, .7) * .8, -np.arctan(gx).clip(-.7, .7) * .8
    yaw = rng.uniform(0, 6.28, len(x))
    # tilt expressed after the yaw spin: rotate the slope tilt into the plant's own frame
    c, s_ = np.cos(yaw), np.sin(yaw)
    rx, ry = rx * c + ry * s_, -rx * s_ + ry * c
    n1 = fbm(x / 22, y / 22, 3, 71)
    n2 = fbm(x / 9, y / 9, 3, 72)
    mead = nm in ('meadow', 'ridge')
    dens = m[:, 3] * .95 + m[:, 4] * .8 + (m[:, 5] + m[:, 6]) * .42 + m[:, 2] * .08
    r = rng.random(len(x))
    g = r < dens * np.clip(.82 + .5 * n2, .25, 1)
    dry = rng.random(len(x)) < np.clip(m[:, 4] * .8 + .1 + .35 * n1 + (.25 if nm == 'ridge' else 0), 0, 1)
    tall = rng.random(len(x)) < np.clip(.5 + n1 * .9 + (.2 if mead else -.1), .08, .95)
    for a, A in ((True, 'GrassDry'), (False, 'Grass')):
        for b, Bn in ((True, 'Tall'), (False, 'Short')):
            k = g & (dry == a) & (tall == b)
            add(f'SM_{A}_{Bn}', x[k], y[k], z[k] - .02, rx[k], ry[k], yaw[k], rng.uniform(.75, 1.35, k.sum()))
    r = rng.random(len(x))
    fl = np.clip(n1 * 1.6 + (.42 if mead else -.15), 0, 1) * (m[:, 3] + m[:, 4] * .7) * (.62 if mead else .2)
    k = r < fl
    q = rng.choice(6, len(x), p=[.2, .16, .12, .24, .18, .1])
    for i, F in enumerate(('DaisyYellow_A', 'DaisyYellow_B', 'DaisyYellow_C', 'FlowerWhite_A', 'FlowerWhite_B', 'Dandelion_A')):
        w = k & (q == i)
        add('SM_' + F, x[w] + rng.uniform(-.5, .5, w.sum()), y[w] + rng.uniform(-.5, .5, w.sum()), z[w] - .02, rx[w], ry[w], yaw[w], rng.uniform(1.1, 2.1, w.sum()))
    fo = m[:, 5] + m[:, 6]
    for F, pr in (('Fern_A', fo * .05), ('Fern_B', fo * .05), ('Shrub_A', fo * .010 + m[:, 4] * .012), ('Shrub_B', fo * .008 + m[:, 4] * .012), ('Shrub_C', m[:, 4] * .01), ('Shrub_D', m[:, 4] * .008), ('ShrubLeafy_A', fo * .012 + m[:, 3] * .006), ('ShrubLeafy_B', fo * .012 + m[:, 3] * .006), ('Stump', fo * .0012), ('FallenLog', fo * .0012)):
        k = rng.random(len(x)) < pr
        n = k.sum()
        add('SM_' + F, x[k], y[k], z[k] - (.1 if F == 'FallenLog' else .02), rx[k] * .6, ry[k] * .6, yaw[k], rng.uniform(.75, 1.5, n))
    print('plants', nm, len(x))

# dense flower carpets: the spots the player will stop at
for cx, cy, R, dn in ((-250, 815, 120, .62), (-420, 980, 130, .5), (5068, 3085, 60, .3)):
    x, y = jit(.55, cx - R, cx + R, cy - R, cy + R)
    rr = np.hypot(x - cx, y - cy) / R
    m = mk(x, y)
    n1 = fbm(x / 13, y / 13, 3, 74)
    k = rng.random(len(x)) < dn * ss(1, .55, rr) * np.clip(.5 + n1 * 1.5, .08, 1) * np.clip(m[:, 3] + m[:, 4] + .3 * m[:, 2], 0, 1)
    x, y = x[k], y[k]
    k = (near(TD, x, y) > 1.6) & clear_of_houses(x, y, 1)
    x, y = x[k], y[k]
    z = at(h, x, y)
    n2 = fbm(x / 17, y / 17, 3, 75)
    white = rng.random(len(x)) < np.clip(.5 + n2 * 1.8, .08, .92)
    q = rng.integers(0, 3, len(x))
    for i, F in enumerate(('DaisyYellow_A', 'DaisyYellow_B', 'DaisyYellow_C', 'FlowerWhite_A', 'FlowerWhite_B', 'FlowerWhite_A')):
        w = (white == (i > 2)) & (q == i % 3)
        add('SM_' + F, x[w], y[w], z[w] - .02, 0, 0, rng.uniform(0, 6.28, w.sum()), rng.uniform(1.2, 2.2, w.sum()))
    print('flower carpet', len(x))

# ------------------------------------------------------------ village
var = {'A': ['SM_House_A1', 'SM_House_A2'], 'B': ['SM_House_B1', 'SM_House_B2', 'SM_House_B1'], 'C': ['SM_House_C1', 'SM_House_C2', 'SM_House_C3'], 'D': ['SM_Lodge'], 'E': ['SM_Hall_1', 'SM_Hall_2'], 'S': ['SM_Shed']}
for o in hs:
    add(str(rng.choice(var[o['type']])), o['x'], o['y'], o['z'], 0, 0, o['yaw'])
P = {p['name']: p for p in LAY['pads']}
mo, pz, sh = P['monastery'], P['plaza_stupa'], P['ridge_shrine']
add('SM_Monastery', mo['x'] + 3, mo['y'], mo['z'], 0, 0, math.radians(158))       # faces the village and the lower valley
add('SM_Stupa', pz['x'], pz['y'], pz['z'])
add('SM_ShrineCairn', sh['x'], sh['y'], sh['z'], 0, 0, .3)


def G(x, y):
    return float(at(h, x, y))


def line(a, b, sagmesh=None):
    """Hang a flag line between two 3D points."""
    a, b = np.array(a, 'f8'), np.array(b, 'f8')
    d = b - a
    L = np.linalg.norm(d)
    nm = 'SM_FlagLine_20m' if L > 14 else 'SM_FlagLine_10m'
    c = (a + b) / 2
    add(nm, c[0], c[1], c[2], 0, -math.asin(d[2] / L), math.atan2(d[1], d[0]), L / (20 if L > 14 else 10))


def ring(cx, cy, cz, top, R, n, a0=0., pole=True):
    for i in range(n):
        a = a0 + 2 * math.pi * i / n + rng.normal(0, .06)
        r = R * rng.uniform(.9, 1.1)
        x, y = cx + r * math.cos(a), cy + r * math.sin(a)
        g = G(x, y)
        if pole:
            add('SM_FlagPole', x, y, g, 0, 0, rng.uniform(0, 6.28), .75)
            line((cx, cy, cz + top), (x, y, g + 4.2))
        else:
            line((cx, cy, cz + top), (x, y, g + .9))


ring(pz['x'], pz['y'], pz['z'], 8.6, 19, 7)
ring(sh['x'], sh['y'], sh['z'], 4.5, 11, 6, .5, False)
for a in (.2, 1.2, 2.3, 3.6, 5.):
    x, y = sh['x'] + 5 * math.cos(a), sh['y'] + 5 * math.sin(a)
    add('SM_FlagBanner', x, y, G(x, y), rng.normal(0, .05), rng.normal(0, .05), rng.uniform(0, 6.28), rng.uniform(.6, .85))
for a in np.arange(0, 6.28, .7):
    x, y = mo['x'] + 31 * math.cos(a), mo['y'] + 31 * math.sin(a)
    add('SM_FlagBanner', x, y, G(x, y), 0, 0, rng.uniform(0, 6.28), 1.)
for nm_, (px, py) in (('a', (-345, -250)), ('b', (-60, 40)), ('c', (-420, 975)), ('d', (1862, 105)), ('e', (4690, 3790))):
    x, y = px + 5.5, py + 4
    add('SM_Chorten', x, y, G(x, y), 0, 0, rng.uniform(0, .5))
    ring(x, y, G(x, y), 6.2, 11, 4, rng.uniform(0, 1), False)
    add('SM_ManiWall', x - 2, y - 11, G(x - 2, y - 11), 0, 0, rng.uniform(-.3, .3))
# flag lines strung between neighbouring roofs
nl = 0
strung = set()
for i, o in enumerate(hs):
    if o['type'] not in 'BCD' or rng.random() < .45:
        continue
    d = np.hypot(hx - o['x'], hy - o['y'])
    js = [j for j in np.argsort(d)[1:6] if hs[j]['type'] in 'BCDE' and 13 < d[j] < 34]
    if js and frozenset((i, int(js[0]))) not in strung:          # two roofs can pick each other: string one line only
        strung.add(frozenset((i, int(js[0]))))
        q = hs[js[0]]
        ht = {'B': 6.6, 'C': 7.4, 'D': 13.5, 'E': 5.}
        line((o['x'], o['y'], o['z'] + ht[o['type']]), (q['x'], q['y'], q['z'] + ht[q['type']]))
        nl += 1
# walls, steps and fences along the village trails; market on the plaza
nw = ns = nf = 0
for nm, tr in LAY['trails'].items():
    t = np.array(tr)
    dx, dy = np.gradient(t[:, 0]), np.gradient(t[:, 1])
    a = np.arctan2(dy, dx)
    i = 2
    while i < len(t) - 2:
        x, y, zt = t[i]
        dv = math.hypot(x + 190, y + 190)
        if zt > 0 and dv < 420:
            g = (t[i + 1][2] - t[i - 1][2]) / max(1e-3, math.hypot(*(t[i + 1] - t[i - 1])[:2]))
            if abs(g) > .3 and t[i + 1][2] > 0 and t[i - 1][2] > 0:
                add('SM_StoneStairs', x, y, zt - 1.2 + .05, 0, 0, a[i] + (math.pi if g > 0 else 0), 1.)
                ns += 1
            for sd in (-1, 1):
                wx, wy = x - sd * math.sin(a[i]) * 3.1, y + sd * math.cos(a[i]) * 3.1
                if fbm(np.array([x / 40.]), np.array([y / 40. + sd * 9]), 2, 91)[0] > -.12 and (np.hypot(wx - hx, wy - hy) > hr + 1.6).all() and math.hypot(wx + 196, wy + 190) > 14 and math.hypot(wx - 40, wy + 395) > 34:
                    e = .9
                    g2 = (G(wx + math.cos(a[i]) * e, wy + math.sin(a[i]) * e) - G(wx - math.cos(a[i]) * e, wy - math.sin(a[i]) * e)) / (2 * e)
                    add('SM_StoneWall_4m', wx, wy, G(wx, wy) - .08, 0, -math.atan(max(-.6, min(.6, g2))), a[i], 1.02)
                    nw += 1
        elif zt > 0 and dv < 900 and i % 3 == 0 and fbm(np.array([x / 60.]), np.array([y / 60.]), 2, 92)[0] > .2:
            wx, wy = x - math.sin(a[i]) * 2.6, y + math.cos(a[i]) * 2.6
            add('SM_Fence_3m', wx, wy, G(wx, wy), 0, 0, a[i])
            nf += 1
        i += 1
# dry-stone retaining walls that follow the terrace steps
occ, nt = set(), 0
sx, sy = jit(7., -190 - 300, -190 + 300, -190 - 300, -190 + 300)


def snap(x, y):
    gx, gy = slope(np.array([x]), np.array([y]), 1.5)
    gx, gy = float(gx[0]), float(gy[0])
    s_ = math.hypot(gx, gy) + 1e-6
    t_ = np.linspace(-3, 3, 13)
    a_, b_ = slope(x + gx / s_ * t_, y + gy / s_ * t_, 1.2)
    q = np.hypot(a_, b_) - .03 * np.abs(t_)
    j = int(q.argmax())
    return x + gx / s_ * t_[j], y + gy / s_ * t_[j], float(a_[j]), float(b_[j]), float(q[j])


for x0, y0 in zip(sx, sy):
    for sd in (1, -1):
        x, y = x0, y0
        for st in range(14):
            x, y, gx_, gy_, q = snap(x, y)
            s_ = math.hypot(gx_, gy_)
            key = (round(x / 4.), round(y / 4.))
            if q < .72 or any((key[0] + i, key[1] + j) in occ for i in (-1, 0, 1) for j in (-1, 0, 1) if st == 0 or (i, j) == (0, 0)):
                break
            if not (np.hypot(x - hx, y - hy) > hr + 1.8).all() or float(near(TD, np.array([x]), np.array([y]))[0]) < 3.4 or math.hypot(x + 196, y + 190) < 13 or math.hypot(x - 40, y + 395) < 35 or math.hypot(x + 190, y + 190) > 300:
                break
            occ.add(key)
            ux, uy = gx_ / s_, gy_ / s_
            al_ = math.atan2(ux, -uy)          # along the contour
            e_ = (G(x + math.cos(al_) * 2, y + math.sin(al_) * 2) - G(x - math.cos(al_) * 2, y - math.sin(al_) * 2)) / 4
            add('SM_StoneWall_4m', x - ux * .6, y - uy * .6, G(x - ux * .9, y - uy * .9) - .1, 0, -math.atan(max(-.35, min(.35, e_))), al_, 1.3)
            nt += 1
            x, y = x + sd * math.cos(al_) * 4.9, y + sd * math.sin(al_) * 4.9
print('terrace walls', nt)
for i in range(14):
    a = i * 2 * math.pi / 14
    x, y = pz['x'] + 10.5 * math.cos(a), pz['y'] + 10.5 * math.sin(a)
    if abs(G(x, y) - pz['z']) < .35 and (np.hypot(x - hx, y - hy) > hr + 1.5).all():
        add('SM_MarketStall', x, y, G(x, y), 0, 0, a + math.pi)
for o in hs:
    if o['type'] in 'DE' or (o['type'] == 'B' and rng.random() < .4):
        for k in (-2.6, 2.6):
            r = o['W'] / 2 + (4.6 if o['type'] == 'D' else 3.4)
            x, y = o['x'] + math.cos(o['yaw']) * r - math.sin(o['yaw']) * k, o['y'] + math.sin(o['yaw']) * r + math.cos(o['yaw']) * k
            add('SM_Table', x, y, G(x, y), 0, 0, o['yaw'] + rng.normal(0, .1))
for i, b in enumerate(LAY['bridges']):
    a, c = np.array(b['a']), np.array(b['b'])
    add(f'SM_Bridge_{i + 1:02d}', *(a + c) / 2, 0, 0, math.atan2(c[1] - a[1], c[0] - a[0]))
print('flag lines', nl, 'walls', nw, 'steps', ns, 'fences', nf)
PL = {k: np.vstack(v) for k, v in PL.items()}
assert all(np.isfinite(v).all() for v in PL.values())
np.savez(f'{W}/w/place.npz', **PL)
lib = {**json.load(open(f'{W}/w/lib_nature.json')), **json.load(open(f'{W}/w/lib_village.json'))}
print('missing meshes:', set(PL) - set(lib), '| unused:', set(lib) - set(PL))
print('TOTAL', sum(len(v) for v in PL.values()), 'instances of', len(PL), 'meshes', '%ds' % (time.time() - T0))
