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

# ============================================================ landmarks across the wider valley (models: 06b_landmarks.py)
# Hamlets, kharkas (summer pastures), hill gompas, trail shrines, ruins, water mills, boulder fields and groves.
# This section runs after every placement above and draws from its own random stream, so all earlier rows stay exactly as
# they were. w/place_base.json keeps each mesh's row count from before this section (14_export_unity.py writes those
# village rows first, so their order in village.csv does not change); w/place_new.npz holds only the rows added here.
# w/landmarks.json is read by the Unity NPC code (JsonUtility, so one top-level object and plain float arrays):
# {"sites": [{type, name, x, y, z, r, door, work, pray, doors, fields, pastures, kora}]} in Unity coordinates (X east,
# Y = altitude - 3000, Z north). type: hamlet kharka gompa ruin kani mani lhatse chautara watermill. door: ground point
# 1.5 m in front of the main door; work: field / pasture / courtyard; pray: centre to walk a kora round (each [] if none).
# doors, fields, pastures, kora: every such point as flat x,y,z lists (kora clockwise seen from above).
T1 = time.time()
from collections import Counter
BASE = {k: int(sum(len(a) for a in v)) for k, v in PL.items()}
rng = np.random.default_rng(23)          # jit() and everything below draw from this stream
LMK = json.load(open(f'{W}/w/lib_landmarks.json'))
VC = (-190., -190.)                      # village centre


class Occ:
    """Circles (x, y, r) in a sorted grid hash; hit(x, y, r) tells whether a new circle would touch one of them."""

    def __init__(s, x, y, r, cell=16.):
        s.c = cell
        k = s.key(x, y)
        o = np.argsort(k, kind='stable')
        s.k, s.x, s.y, s.r = k[o], x[o], y[o], r[o]
        s.rm = float(r.max())

    def key(s, x, y):
        return np.floor(np.asarray(x) / s.c).astype('i8') * 4096 + np.floor(np.asarray(y) / s.c).astype('i8')

    def hit(s, x, y, r):
        n = int(math.ceil((r + s.rm) / s.c))
        i0, j0 = math.floor(x / s.c), math.floor(y / s.c)
        for i in range(i0 - n, i0 + n + 1):
            a, b = np.searchsorted(s.k, [i * 4096 + j0 - n, i * 4096 + j0 + n + 1])
            if b > a and ((s.x[a:b] - x) ** 2 + (s.y[a:b] - y) ** 2 < (s.r[a:b] + r) ** 2).any():
                return True
        return False


# everything placed so far that a building must not stand on (ground plants, small stones and flag lines may)
RAD = {'SM_House_A': 6., 'SM_House_B': 7.5, 'SM_House_C': 8., 'SM_Lodge': 8.5, 'SM_Hall': 10.5, 'SM_Shed': 3.5, 'SM_Monastery': 26., 'SM_Stupa': 6.,
       'SM_ShrineCairn': 2.5, 'SM_FlagPole': .6, 'SM_FlagBanner': .6, 'SM_Chorten': 3.5, 'SM_ManiWall': 3.5, 'SM_StoneWall_4m': 2.3, 'SM_StoneStairs': 3.,
       'SM_Fence_3m': 1.8, 'SM_MarketStall': 2.2, 'SM_Table': 1.2, 'SM_Fir': 2., 'SM_Larch': 2., 'SM_Sapling': .8, 'SM_BoulderFlat': 2., 'SM_Boulder': 1.7,
       'SM_MossRock': .9, 'SM_CliffWall': 5., 'SM_CliffFace': 6., 'SM_RockSlab': 3., 'SM_Stump': .6, 'SM_FallenLog': 2.6}


def rad(nm):
    if nm.startswith('SM_Bridge_'):
        return LAY['bridges'][int(nm[10:]) - 1]['len'] / 2 + 4
    for k in sorted(RAD, key=len, reverse=True):
        if nm.startswith(k):
            return RAD[k]


oc = [(np.vstack(v), rad(nm)) for nm, v in PL.items() if rad(nm)]
OCC = Occ(np.concatenate([a[:, 0] for a, r in oc]), np.concatenate([a[:, 1] for a, r in oc]), np.concatenate([r * a[:, 6] for a, r in oc]))
TRS = {k: np.array(v, 'f8') for k, v in LAY['trails'].items()}
TP = np.vstack(list(TRS.values()))
TRL = Occ(TP[:, 0], TP[:, 1], np.full(len(TP), 2.2))
# coarse distance to the nearest trail (64 m cells, chamfer distance)
C64 = 64.
NC = int(2 * H / C64) + 1
dT = np.full((NC + 80, NC + 80), 1e9)
dT[np.clip(((H - TP[:, 1]) / C64).astype(int), 0, NC - 1) + 40, np.clip(((TP[:, 0] + H) / C64).astype(int), 0, NC - 1) + 40] = 0
for _ in range(40):
    for di, dj, w_ in ((0, 1, 1.), (1, 0, 1.), (1, 1, 1.414), (1, -1, 1.414)):
        for sg in (1, -1):
            dT = np.minimum(dT, np.roll(np.roll(dT, sg * di, 0), sg * dj, 1) + w_)
dT = dT[40:-40, 40:-40] * C64


def trail_dist(x, y):
    return dT[np.clip(((H - np.asarray(y)) / C64).astype(int), 0, NC - 1), np.clip(((np.asarray(x) + H) / C64).astype(int), 0, NC - 1)]


HOUSE = {'SM_House_A1': (0., 6.), 'SM_House_A2': (0., 6.), 'SM_House_B1': (1., 7.4), 'SM_House_B2': (1., 7.4), 'SM_House_C1': (0., 7.6), 'SM_House_C2': (0., 7.6),
         'SM_House_C3': (0., 7.6), 'SM_Shed': (0., 3.4), 'SM_Chorten': (0., 3.6)}
DOOR = {'SM_House_A1': (3.4, -.775, .45), 'SM_House_A2': (3.4, -.775, .45), 'SM_House_B1': (3.3, 0., .45), 'SM_House_B2': (3.3, 0., .45), 'SM_House_C1': (4.3, 0., .45),
        'SM_House_C2': (4.3, 0., .45), 'SM_House_C3': (4.3, 0., .45), 'SM_Shed': (2.3, -.15, .2)}     # front door sills of the 06 houses, local frame


def foot(nm):
    """Footprint circle of a mesh in its own frame: (centre x, centre y, radius)."""
    if nm in LMK:
        lo, hi = LMK[nm]['lo'], LMK[nm]['hi']
        return (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, .46 * math.hypot(hi[0] - lo[0], hi[1] - lo[1])
    return HOUSE[nm][0], 0., HOUSE[nm][1]


def U(x, y, z):
    """Blender world (x east, y north, z up) -> Unity [X, Y, Z]."""
    return [round(float(x), 2), round(float(z) - 3000, 2), round(float(y), 2)]


DIRS = ['east', 'north-east', 'north', 'north-west', 'west', 'south-west', 'south', 'south-east']
NOUN = {'hamlet': 'hamlet', 'kharka': 'kharka', 'gompa': 'gompa', 'kani': 'kani gate', 'mani': 'mani stones', 'lhatse': 'pass cairn', 'chautara': 'resting place',
        'watermill': 'water mill', 'houses': 'abandoned farm', 'ruin_gompa': 'old gompa ruin', 'tower': 'old watchtower ruin', 'chorten': 'broken chorten'}
NAMES = set()


def place_name(noun, x, y, z):
    """Short readable name for NPC directions: height band, direction from Namche and what is there."""
    d = DIRS[int(round(math.atan2(y - VC[1], x - VC[0]) / (math.pi / 4))) % 8]
    hb = 'lower' if z < 3300 else '' if z < 3900 else 'upper' if z < 4400 else 'high'
    rv = float(at(D4, x, y) - at(HW4, x, y))
    ridge = z - np.mean([float(at(h, x + 120 * math.cos(a), y + 120 * math.sin(a))) for a in np.arange(8) * math.pi / 4]) > 15
    hint = 'river' if rv < 150 else 'ridge' if ridge else 'pine' if near(TREE, np.array([x]), np.array([y]))[0] > 60 else 'stony' if mk(np.array([x]), np.array([y]))[0][2] > .4 else 'meadow'
    for words in ((hb, d, noun), (hb, d, hint, noun), (hint, d, noun), (hb, 'far' if math.hypot(x - VC[0], y - VC[1]) > 4000 else 'near', d, hint, noun)):
        n = ' '.join(w for w in words if w)
        n = n[0].upper() + n[1:]
        if n not in NAMES:
            break
    k = 2
    while n in NAMES:
        n = f'{" ".join(w for w in (hb, d, hint, noun) if w).capitalize()} {k}'
        k += 1
    NAMES.add(n)
    return n


NEW = [[], [], []]                       # footprints placed in this section
OUT, COUNT, PTS = [], {}, {}


def clear(x, y, r, trail=True):
    if math.hypot(x - VC[0], y - VC[1]) < 520 + r or OCC.hit(x, y, r) or (trail and TRL.hit(x, y, r)):
        return False
    if NEW[0]:
        a = np.array(NEW)
        if ((a[0] - x) ** 2 + (a[1] - y) ** 2 < (a[2] + r) ** 2).any():
            return False
    return True


def lrow(a, b):
    """Flag line row between two 3D points (same rule as line() above)."""
    a, b = np.array(a, 'f8'), np.array(b, 'f8')
    d = b - a
    L = np.linalg.norm(d)
    c = (a + b) / 2
    return ('SM_FlagLine_20m' if L > 14 else 'SM_FlagLine_10m', c[0], c[1], c[2], 0, -math.asin(d[2] / L), math.atan2(d[1], d[0]), L / (20 if L > 14 else 10))


def downhill(x, y, e=6.):
    gx, gy = slope(np.array([x]), np.array([y]), e)
    return math.atan2(-gy[0], -gx[0])


def ring_pts(x, y, r0, r1, n):
    """n random points in an annulus, nearest first."""
    a = rng.uniform(0, 2 * math.pi, n)
    r = np.sqrt(rng.uniform(r0 ** 2, r1 ** 2, n))
    o = np.argsort(r)
    return x + r[o] * np.cos(a[o]), y + r[o] * np.sin(a[o])


class Site:
    """One landmark site. Rows, footprints and anchors are collected first and only kept (commit) when the layout worked."""

    def __init__(s, kind, x, y, noun=None):
        s.kind, s.noun, s.x, s.y = kind, noun or kind, float(x), float(y)
        s.rows, s.fp, s.anch, s.trees, s.core = [], [], [], [], []
        s.work = s.pray = None

    def free(s, x, y, r, trail=True):
        return clear(x, y, r, trail) and all((x - a) ** 2 + (y - b) ** 2 >= (r + c) ** 2 for a, b, c in s.fp)

    def fit(s, nm, x, y, yaw, tol, trail=True):
        """Ground heights under mesh nm at (x, y) turned by yaw, or None when it does not fit: the footprint must be free,
        dry and off snow, bare rock and river gravel, and the ground under it may not vary by more than tol metres."""
        cx, cy, r = foot(nm)
        c, s_ = math.cos(yaw), math.sin(yaw)
        fx, fy = x + cx * c - cy * s_, y + cx * s_ + cy * c
        if abs(fx) > H - 30 or abs(fy) > H - 30 or not s.free(fx, fy, r, trail):
            return None
        a = np.r_[0, np.arange(8) * math.pi / 4]
        q = np.r_[0, np.full(8, .75 * r)]
        px, py = fx + q * np.cos(a), fy + q * np.sin(a)
        z = at(h, px, py)
        if z.max() - z.min() > tol or wet(px, py, z, 3).any():
            return None
        m_ = mk(px, py)
        if m_[:, 0].max() > .3 or m_[:, 1].mean() > .45 or m_[:, 7].max() > .25:
            return None
        return z

    def put(s, nm, x, y, z, yaw=0., rx=0., ry=0., sc=1., r=None):
        s.rows.append((nm, x, y, z, rx, ry, yaw, sc))
        if r is not None:
            cx, cy, rr = foot(nm) if r == 'auto' else (0., 0., r)
            c, s_ = math.cos(yaw), math.sin(yaw)
            s.fp.append((x + cx * c - cy * s_, y + cx * s_ + cy * c, rr))

    def place(s, nm, x, y, yaw, tol, sink=.1, low=False, trail=True):
        """Put mesh nm here if it fits; low: settle toward the lowest corner (fronts face downhill). Returns ground z."""
        z = s.fit(nm, x, y, yaw, tol, trail)
        if z is None:
            return None
        g = float((z.min() + np.median(z)) / 2 if low else np.median(z)) - sink
        s.put(nm, x, y, g, yaw, r='auto')
        s.core.append(s.fp[-1])
        s.local_anchors(nm, x, y, g, yaw)
        return g

    def anchor(s, kind, x, y, z, yaw=None):
        s.anch.append((kind, float(x), float(y), float(z), yaw))

    def local_anchors(s, nm, x, y, g, yaw):
        pts = {'door': [[*DOOR[nm], 0.]]} if nm in DOOR else LMK.get(nm, {}).get('anchors', {})
        c, s_ = math.cos(yaw), math.sin(yaw)
        for k, L_ in pts.items():
            if k in ('front', 'flume', 'tree'):
                continue
            for ax, ay, az, af in L_:
                s.anchor(k, x + ax * c - ay * s_, y + ax * s_ + ay * c, g + az, yaw + af if k in ('door', 'gate', 'rest', 'pass') else None)

    def kora(s, x, y, r, n, a0=0.):
        """Circumambulation path: n points, clockwise seen from above, starting at angle a0."""
        for k in range(n):
            a = a0 - 2 * math.pi * k / n
            px, py = x + r * math.cos(a), y + r * math.sin(a)
            s.anchor('kora', px, py, G(px, py))

    def tree(s, x, y):
        """Plant a fir (sometimes a larch) if the spot is free, dry, below the tree line and not too steep."""
        if not s.free(x, y, 1.8):
            return False
        z = G(x, y)
        gx, gy = slope(np.array([x]), np.array([y]), 2.)
        m_ = mk(np.array([x]), np.array([y]))[0]
        if z > 4080 or wet(np.array([x]), np.array([y]), np.array([z]), 2)[0] or math.hypot(gx[0], gy[0]) > 1. or m_[1] > .5 or m_[0] > .2 or m_[7] > .2:
            return False
        sz = float(rng.lognormal(0, .2) * 1.05 * (1 - .5 * ss(3650, 4100, z)))
        nm = ('SM_Larch_' if rng.random() < .2 else 'SM_Fir_') + 'ABC'[rng.choice(3, p=[.52, .36, .12])]
        s.trees.append((nm, x, y, z - .12 * sz, rng.normal(0, .025), rng.normal(0, .025), rng.uniform(0, 2 * math.pi), sz))
        s.fp.append((x, y, 1.5))
        return True

    def grove(s, x, y, n, R):
        k = 0
        px, py = ring_pts(x, y, 0, R, n * 3)
        for qx, qy in zip(px, py):
            k += s.tree(qx, qy)
            if k >= n:
                break
        return k

    def commit(s, record=True):
        for r in s.rows + s.trees:
            add(*r)
        for x, y, r in s.fp:
            for i, v in enumerate((x, y, r)):
                NEW[i].append(v)
        COUNT[s.kind] = COUNT.get(s.kind, 0) + 1
        COUNT['trees'] = COUNT.get('trees', 0) + len(s.trees)
        for k, n in Counter(r[0] for r in s.rows + s.trees).items():
            PTS[k] = PTS.get(k, 0) + n
        if record:
            OUT.append(s.record())
        return True

    def record(s):
        """The site as the NPC code reads it (see the header of this section)."""
        if s.core:
            s.x, s.y = float(np.mean([c[0] for c in s.core])), float(np.mean([c[1] for c in s.core]))
        r = max([math.hypot(c[0] - s.x, c[1] - s.y) + c[2] for c in s.core] + [3.])
        flat = lambda k: [v for a in s.anch if a[0] == k for v in U(*a[1:4])]
        fronts = [(x + 1.5 * math.cos(f), y + 1.5 * math.sin(f)) for k, x, y, z, f in s.anch if k == 'door']
        g = lambda p: U(p[0], p[1], G(p[0], p[1])) if p else []
        return dict(type=s.kind, name=place_name(NOUN.get(s.noun, s.noun), s.x, s.y, G(s.x, s.y)), **dict(zip('xyz', U(s.x, s.y, G(s.x, s.y)))), r=round(min(r, 150.), 1),
                    door=g(fronts[0] if fronts else None), work=g(s.work), pray=g(s.pray), doors=[v for p in fronts for v in g(p)],
                    fields=flat('field'), pastures=flat('pasture'), kora=flat('kora'))


# candidate sites on a jittered 40 m grid
cx_, cy_ = jit(40.)
cz_ = at(h, cx_, cy_)
gx_, gy_ = slope(cx_, cy_, 10.)
csl = np.hypot(gx_, gy_)
cm = mk(cx_, cy_)
tpi = cz_ - np.mean([at(h, cx_ + 120 * math.cos(a), cy_ + 120 * math.sin(a)) for a in np.arange(8) * math.pi / 4], 0)     # + on spurs and knolls
cdv = np.hypot(cx_ - VC[0], cy_ - VC[1])
cpoi = np.min([np.hypot(cx_ - a, cy_ - b) - R for a, b, R in POIS.values()], 0)
criv = at(D4, cx_, cy_) - at(HW4, cx_, cy_)
ctree = near(TREE, cx_, cy_) / 255.
ctrd = trail_dist(cx_, cy_)
inside = (np.abs(cx_) < H - 300) & (np.abs(cy_) < H - 300)
PICKED = {}


def pick(kind, ok, score, n, sep, away, make, tries=500):
    """Best-scoring candidates first, at least sep metres apart and `away` metres from sites of other kinds."""
    idx = np.where(ok)[0]
    idx = idx[np.argsort(-score[idx])]
    got = PICKED.setdefault(kind, [])
    others = [p for k, v in PICKED.items() if k != kind for p in v]
    for i in idx[:tries]:
        x, y = cx_[i], cy_[i]
        if any(math.hypot(x - a, y - b) < sep for a, b in got) or any(math.hypot(x - a, y - b) < away for a, b in others):
            continue
        if make(i):
            got.append((x, y))
            if len(got) >= n:
                break
    return len(got)


# ------------------------------------------------------------ hamlets: village houses, fields, woodpiles, a chorten, groves
HTYPES = ['SM_House_A1', 'SM_House_A2', 'SM_House_C3', 'SM_House_A1', 'SM_House_C1', 'SM_House_B1', 'SM_House_A2', 'SM_House_C2', 'SM_House_B2']


def chorten_spot(S, x0, y0, r0, r1, nm=None):
    """Chorten near the site, facing the way in; kora path, sometimes mani stones and a ring of flag lines."""
    nm = nm or ('SM_Chorten_B' if rng.random() < .6 else 'SM_Chorten')
    d = np.hypot(TP[:, 0] - x0, TP[:, 1] - y0)
    j = int(d.argmin())
    toward = math.atan2(TP[j, 1] - y0, TP[j, 0] - x0) if d[j] < 400 else downhill(x0, y0)
    for k in range(14):
        a = toward + rng.normal(0, .5)
        r = rng.uniform(r0, r1)
        x, y = x0 + r * math.cos(a), y0 + r * math.sin(a)
        g = S.place(nm, x, y, a, 1.6)
        if g is None:
            continue
        S.kora(x, y, 5.5 if nm == 'SM_Chorten_B' else 5., 8, a)
        if S.pray is None:
            S.pray = (x, y)
        if rng.random() < .6:
            for k2 in range(6):
                b_ = a + rng.choice([-1, 1]) * rng.uniform(.6, 1.4)
                if S.place('SM_ManiStones', x + 8 * math.cos(b_), y + 8 * math.sin(b_), b_ + math.pi / 2, .9) is not None:
                    break
        if rng.random() < .45:
            top = g + (6.9 if nm == 'SM_Chorten_B' else 4.4)
            for k2 in range(4):
                b_ = a + .4 + k2 * math.pi / 2
                ex, ey = x + 10 * math.cos(b_), y + 10 * math.sin(b_)
                if S.free(ex, ey, .5):
                    S.rows.append(lrow((x, y, top), (ex, ey, G(ex, ey) + .9)))
        return x, y, g
    return None


def make_hamlet(i):
    x0, y0 = cx_[i], cy_[i]
    S = Site('hamlet', x0, y0)
    want, houses = int(rng.integers(3, 7)), []
    for x, y in zip(*ring_pts(x0, y0, 0, 75, 160)):
        if len(houses) >= want:
            break
        nm = 'SM_Shed' if len(houses) > 1 and rng.random() < .1 else str(rng.choice(HTYPES))
        yaw = downhill(x, y) + rng.normal(0, .08)
        g = S.place(nm, x, y, yaw, 1.8, .1, low=True)
        if g is not None:
            houses.append((nm, x, y, g, yaw))
    if sum(nm != 'SM_Shed' for nm, *_ in houses) < 3:
        return False
    for nm, x, y, g, yaw in houses:
        if nm != 'SM_Shed' and rng.random() < .5:
            sd = rng.choice([-1, 1])
            d = HOUSE[nm][1] + 1.9                 # just outside the house's footprint circle, beside a side wall
            S.place('SM_Woodpile', x - math.sin(yaw) * sd * d, y + math.cos(yaw) * sd * d, yaw, .9)
    # potato fields: anchor points, a dry-stone wall along the lower edge, a field hut and haystacks
    nf, fields = int(rng.integers(2, 5)), []
    for x, y in zip(*ring_pts(x0, y0, 30, 110, 80)):
        if len(fields) >= nf:
            break
        if not S.free(x, y, 11):
            continue
        gx, gy = slope(np.array([x]), np.array([y]), 6.)
        sl, z = math.hypot(gx[0], gy[0]), G(x, y)
        m_ = mk(np.array([x]), np.array([y]))[0]
        if sl > .4 or wet(np.array([x]), np.array([y]), np.array([z]), 8)[0] or m_[0] > .05 or m_[1] > .3 or m_[7] > .1:
            continue
        a = math.atan2(gy[0], gx[0]) if sl > .02 else 0.
        al = a + math.pi / 2
        for u in (-6, 0, 6):
            for v in (-2.5, 2.5):
                px, py = x + math.cos(al) * u + math.cos(a) * v, y + math.sin(al) * u + math.sin(a) * v
                S.anchor('field', px, py, G(px, py))
        ex, ey = x - math.cos(a) * 6.5, y - math.sin(a) * 6.5
        for k in (-1, 0, 1):
            wx, wy = ex + math.cos(al) * 4.1 * k, ey + math.sin(al) * 4.1 * k
            if S.free(wx, wy, 2.1) and not wet(np.array([wx]), np.array([wy]), np.array([G(wx, wy)]), 2)[0]:
                g2 = (G(wx + math.cos(al) * .9, wy + math.sin(al) * .9) - G(wx - math.cos(al) * .9, wy - math.sin(al) * .9)) / 1.8
                S.put('SM_StoneWall_4m', wx, wy, G(wx, wy) - .1, al, 0, -math.atan(max(-.6, min(.6, g2))), 1.02, r=2.1)
        S.fp.append((x, y, 10.))
        S.core.append((x, y, 10.))
        S.work = S.work or (x, y)
        fields.append((x, y, a))
    if fields:
        x, y, a = fields[0]
        for k in range(10):
            b_ = rng.uniform(0, 2 * math.pi)
            hx_, hy_ = x + 14 * math.cos(b_), y + 14 * math.sin(b_)
            if S.place('SM_FieldHut', hx_, hy_, b_ + math.pi, 1.0) is not None:
                break
        for x, y, a in fields[:2]:
            if rng.random() < .6:
                for k in range(6):
                    b_ = rng.uniform(0, 2 * math.pi)
                    if S.place('SM_HayStack', x + 13 * math.cos(b_), y + 13 * math.sin(b_), 0., .8) is not None:
                        break
    chorten_spot(S, x0, y0, 30, 55)
    for k in range(int(rng.integers(1, 3))):
        nm, x, y, g, yaw = houses[k % len(houses)]
        bx_, by_ = x + math.cos(yaw) * 9 + rng.normal(0, 2), y + math.sin(yaw) * 9 + rng.normal(0, 2)
        if S.free(bx_, by_, .7):
            S.put('SM_FlagBanner', bx_, by_, G(bx_, by_), rng.uniform(0, 2 * math.pi), r=.7)
    if cz_[i] < 3950:
        b_ = rng.uniform(0, 2 * math.pi)
        S.grove(x0 + 85 * math.cos(b_), y0 + 85 * math.sin(b_), int(rng.integers(25, 50)), 32)
    return S.commit()


ok = inside & (cz_ > 2800) & (cz_ < 4000) & (csl < .3) & (cdv > 1000) & (cpoi > 150) & (cm[:, 0] < .05) & (cm[:, 1] < .3) & (cm[:, 7] < .2) & (criv > 60) & (ctrd < 900)
n_ham = pick('hamlet', ok, -csl * 2 - ctrd / 1200 - ctree * 1.2 + (cm[:, 3] + cm[:, 4]) * .3 + .25 * (gy_ > 0) + rng.random(len(cx_)) * .6, int(rng.integers(8, 13)), 1100, 0, make_hamlet)
print('hamlets', n_ham, '%ds' % (time.time() - T1), flush=True)


# water mills on streams, near the hamlets first, then by the trails: the flume (-x) reaches toward the water
def make_mill(x0, y0, r1=900):
    for x, y in zip(*ring_pts(x0, y0, 40, r1, 400)):
        rv = float(at(D4, x, y) - at(HW4, x, y))
        if not 9 < rv < 40 or not 2700 < G(x, y) < 3950 or any(math.hypot(x - o['x'], y - o['z']) < 800 for o in OUT if o['type'] == 'watermill'):
            continue
        yaw = math.atan2(float(at(D4, x, y + 3) - at(D4, x, y - 3)), float(at(D4, x + 3, y) - at(D4, x - 3, y)))
        S = Site('watermill', x, y)
        if S.place('SM_WaterMill', x, y, yaw, 1.4, .1) is not None:
            S.work = (x + 4.5 * math.cos(yaw), y + 4.5 * math.sin(yaw))
            return S.commit()
    return False


for x0, y0 in PICKED['hamlet']:
    if COUNT.get('watermill', 0) < 7 and rng.random() < .7:
        make_mill(x0, y0)
for j in rng.permutation(np.where(inside & (cz_ > 2700) & (cz_ < 3900) & (criv > 9) & (criv < 60) & (ctrd < 500) & (cdv > 900) & (cpoi > 100))[0])[:60]:
    if COUNT.get('watermill', 0) >= 6:
        break
    make_mill(cx_[j], cy_[j], 60)


# ------------------------------------------------------------ kharkas: herder hut, sheep pen, sometimes a yak tent
def make_kharka(i):
    x0, y0 = cx_[i], cy_[i]
    S = Site('kharka', x0, y0)
    hut = None
    for x, y in zip(*ring_pts(x0, y0, 0, 30, 40)):
        yaw = downhill(x, y) + rng.normal(0, .15)
        nm = 'SM_HerderHut_A' if rng.random() < .55 else 'SM_HerderHut_B'
        if S.place(nm, x, y, yaw, 1.0, .08) is not None:
            hut = (x, y, yaw, foot(nm)[2])
            break
    if hut is None:
        return False
    for x, y in zip(*ring_pts(hut[0], hut[1], 11, 26, 40)):
        if S.place('SM_SheepPen', x, y, downhill(x, y) + rng.normal(0, .3), 1.3, .05) is not None:
            break
    else:
        return False
    if rng.random() < .4:
        for x, y in zip(*ring_pts(hut[0], hut[1], 14, 34, 30)):
            if S.place('SM_YakTent', x, y, downhill(x, y) + rng.normal(0, .4), .9, .05) is not None:
                break
    if rng.random() < .35:                        # dung cakes and juniper for the fire
        sd = rng.choice([-1, 1])
        d = hut[3] + 1.9
        S.place('SM_Woodpile', hut[0] - math.sin(hut[2]) * sd * d, hut[1] + math.cos(hut[2]) * sd * d, hut[2], .8)
    if rng.random() < .5:
        x, y = hut[0] + math.cos(hut[2]) * 6 + rng.normal(0, 1.5), hut[1] + math.sin(hut[2]) * 6 + rng.normal(0, 1.5)
        if S.free(x, y, .6):
            S.put('SM_FlagPole', x, y, G(x, y), rng.uniform(0, 2 * math.pi), sc=.75, r=.6)
    k = 0
    for x, y in zip(*ring_pts(x0, y0, 50, 240, 80)):
        m_ = mk(np.array([x]), np.array([y]))[0]
        gx, gy = slope(np.array([x]), np.array([y]), 6.)
        z = G(x, y)
        if m_[3] + m_[4] > .5 and math.hypot(gx[0], gy[0]) < .45 and not wet(np.array([x]), np.array([y]), np.array([z]), 4)[0] and S.free(x, y, 2):
            S.anchor('pasture', x, y, z)
            k += 1
            if k >= 6:
                break
    pp = [(a[1], a[2]) for a in S.anch if a[0] == 'pasture']
    if pp:
        m_ = np.mean(pp, 0)
        S.work = min(pp, key=lambda p: math.hypot(p[0] - m_[0], p[1] - m_[1]))
    return S.commit()


ok = inside & (cz_ > 3900) & (cz_ < 4700) & (cm[:, 3] + cm[:, 4] > .55) & (csl < .3) & (cm[:, 0] < .05) & (cm[:, 1] < .2) & (cdv > 1500) & (cpoi > 150) & (criv > 25)
n_kh = pick('kharka', ok, cm[:, 3] + cm[:, 4] - csl + .2 * (criv < 400) + rng.random(len(cx_)) * .5, int(rng.integers(25, 41)), 380, 600, make_kharka)
print('kharkas', n_kh, '%ds' % (time.time() - T1), flush=True)


# ------------------------------------------------------------ hill gompas on spurs: wheel house, chorten, flag ring, kora, grove
def make_gompa(i):
    x0, y0 = cx_[i], cy_[i]
    S = Site('gompa', x0, y0)
    gy0 = None
    for x, y in [(x0, y0)] + list(zip(*ring_pts(x0, y0, 3, 18, 14))):
        yaw = downhill(x, y, 10.) + rng.normal(0, .1)
        g = S.place('SM_Gompa_Small', x, y, yaw, 2.6, .2, low=True)
        if g is not None:
            gx0, gy0, gz, gyaw = x, y, g, yaw
            break
    if gy0 is None:
        return False
    S.x, S.y = gx0, gy0
    S.pray = (gx0, gy0)
    S.work = (gx0 + 13 * math.cos(gyaw), gy0 + 13 * math.sin(gyaw))          # courtyard in front of the porch
    S.kora(gx0, gy0, 12.5, 16, gyaw)
    for x, y in zip(*ring_pts(gx0, gy0, 16.5, 25, 30)):
        if S.place('SM_PrayerWheelHouse', x, y, math.atan2(gy0 - y, gx0 - x), 1.0) is not None:
            break
    c = chorten_spot(S, gx0, gy0, 17, 28, 'SM_Chorten_B')
    for k in range(2):
        a = gyaw + (k - .5) * .9
        x, y = gx0 + 16 * math.cos(a), gy0 + 16 * math.sin(a)          # outside the 12.5 m kora path
        if S.free(x, y, .7):
            S.put('SM_FlagBanner', x, y, G(x, y), rng.uniform(0, 2 * math.pi), r=.7)
    a0 = rng.uniform(0, 2 * math.pi)
    for k in range(6):
        a = a0 + k * math.pi / 3 + rng.normal(0, .06)
        x, y = gx0 + 21 * math.cos(a), gy0 + 21 * math.sin(a)
        z = G(x, y)
        if S.free(x, y, .6) and not wet(np.array([x]), np.array([y]), np.array([z]), 1)[0]:
            S.put('SM_FlagPole', x, y, z, rng.uniform(0, 2 * math.pi), sc=.75, r=.6)
            S.rows.append(lrow((gx0, gy0, gz + 9.), (x, y, z + 4.2)))
    if gz < 4050:
        b_ = gyaw + math.pi + rng.normal(0, .6)
        S.grove(gx0 + 70 * math.cos(b_), gy0 + 70 * math.sin(b_), int(rng.integers(20, 40)), 28)
    return S.commit()


ok = inside & (tpi > 14) & (csl < .3) & (cz_ > 3300) & (cz_ < 4400) & (cm[:, 0] < .05) & (cm[:, 1] < .25) & (cdv > 1300) & (cpoi > 200)
n_go = pick('gompa', ok, tpi / 30 - csl + rng.random(len(cx_)) * .4, int(rng.integers(5, 8)), 1500, 350, make_gompa)
print('gompas', n_go, '%ds' % (time.time() - T1), flush=True)


# ------------------------------------------------------------ along the trails: kani gates, mani stones, chautaras, lhatse on the passes
def tdir(T, i, k=5):
    a, b = T[max(0, i - k)], T[min(len(T) - 1, i + k)]
    return math.atan2(b[1] - a[1], b[0] - a[0])


def trail_free(x, y, z):
    return z > 0 and math.hypot(x - VC[0], y - VC[1]) > 700 and min(math.hypot(x - a, y - b) - R for a, b, R in POIS.values()) > 40 and abs(x) < H - 100 and abs(y) < H - 100


def kani_at(T, i):
    x, y, z = T[i]
    if not (6 <= i < len(T) - 6) or not trail_free(x, y, z) or min(T[i - 6:i + 7, 2]) <= 0:
        return False
    a1, a2 = math.atan2(*(T[i] - T[i - 6])[1::-1]), math.atan2(*(T[i + 6] - T[i])[1::-1])
    if abs((a1 - a2 + math.pi) % (2 * math.pi) - math.pi) > .25 or abs(T[i + 5, 2] - T[i - 5, 2]) / max(1., math.hypot(*(T[i + 5] - T[i - 5])[:2])) > .12:
        return False
    a = tdir(T, i, 6)
    S = Site('kani', x, y)
    if S.fit('SM_KaniGate', x, y, a, 1.4, trail=False) is None:
        return False
    S.put('SM_KaniGate', x, y, G(x, y) - .05, a, r='auto')
    S.core.append(S.fp[-1])
    S.local_anchors('SM_KaniGate', x, y, G(x, y), a)
    return S.commit()


def side_at(T, i, kind, nm, off, face, tol):
    """Feature beside the trail, somewhere in the next 120 m, up to 4 m further out than `off` when trees or the slope
    are in the way. face: 'along' (parallel to the trail) or 'trail' (front toward it)."""
    for j in range(i, min(len(T) - 2, i + 30), 2):
        x, y, z = T[j]
        if not trail_free(x, y, z):
            continue
        a = tdir(T, j)
        for sd in rng.permutation([-1, 1]):
            for o_ in (off, off + 2, off + 4):
                n = a + sd * math.pi / 2
                px, py = x + o_ * math.cos(n), y + o_ * math.sin(n)
                S = Site(kind, px, py)
                g = S.place(nm, px, py, a if face == 'along' else n + math.pi, tol, .05)
                if g is None:
                    continue
                if kind in ('mani', 'lhatse'):
                    S.pray = (px, py)
                if kind == 'chautara':
                    S.work = next((a_[1], a_[2]) for a_ in S.anch if a_[0] == 'rest')
                    if g < 4050:
                        sz = float(rng.uniform(.8, 1.05))
                        S.trees.append(('SM_Fir_' + 'AB'[int(rng.integers(0, 2))], px, py, g + .7, 0, 0, rng.uniform(0, 2 * math.pi), sz))
                return S.commit()
    return False


for tn, T in TRS.items():
    if len(T) < 30:
        continue
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(T[:, :2], axis=0).T))]
    # passes: trail points that top everything else within +-250 m, above 3500 m
    for i in range(len(T)):
        lo_, hi_ = np.searchsorted(d, [d[i] - 250, d[i] + 250])
        if T[i, 2] > 3500 and T[i, 2] >= T[lo_:hi_ + 1, 2].max() and 0 < i < len(T) - 1:
            x, y, z = T[i]
            gx, gy = slope(np.array([x]), np.array([y]), 8.)
            up = math.atan2(gy[0], gx[0])
            for off in (5, 7, 9):
                px, py = x + off * math.cos(up), y + off * math.sin(up)
                if trail_free(x, y, z):
                    S = Site('lhatse', px, py)
                    if S.place('SM_Lhatse', px, py, up + math.pi, 1.0, .1) is not None:
                        S.pray = (px, py)
                        S.commit()
                        break
    s0 = rng.uniform(150, 400)
    while s0 < d[-1] - 60:
        i = int(np.searchsorted(d, s0))
        x, y, z = T[i]
        near_h = any(math.hypot(x - a, y - b) < 350 for a, b in PICKED.get('hamlet', []))
        kani_far = all(math.hypot(x - o['x'], y - o['z']) > 1200 for o in OUT if o['type'] == 'kani')
        kinds = (['kani'] if near_h and kani_far else []) + list(rng.choice(['mani', 'chautara', 'kani'], 3, replace=False, p=[.3, .55, .15]) if z < 3900 else rng.choice(['mani', 'lhatse', 'kani'], 3, replace=False, p=[.55, .3, .15]))
        for kd in kinds:
            if kd == 'kani' and kani_far and any(kani_at(T, j) for j in range(i, min(len(T) - 6, i + 25), 3)):
                break
            if kd == 'mani' and side_at(T, i, 'mani', 'SM_ManiStones', 4.6, 'along', 1.2):
                break
            if kd == 'chautara' and side_at(T, i, 'chautara', 'SM_Chautara', 7., 'trail', 1.4):
                break
            if kd == 'lhatse' and side_at(T, i, 'lhatse', 'SM_Lhatse', 5., 'trail', 1.2):
                break
        s0 += rng.uniform(450, 800)
# the trails stay low, so most lhatse go on the crests above the kharkas
crest = np.where(inside & (tpi > 12) & (cz_ > 4100) & (cz_ < 5000) & (csl < .45) & (cm[:, 0] < .2))[0]
for x0, y0 in PICKED.get('kharka', []):
    if COUNT.get('lhatse', 0) >= 10 or rng.random() < .35:
        continue
    d = np.hypot(cx_[crest] - x0, cy_[crest] - y0)
    for j in crest[(d > 150) & (d < 800)][:12]:
        if any(math.hypot(cx_[j] - o['x'], cy_[j] - o['z']) < 600 for o in OUT if o['type'] == 'lhatse'):
            continue
        S = Site('lhatse', cx_[j], cy_[j])
        if S.place('SM_Lhatse', cx_[j], cy_[j], rng.uniform(0, 2 * math.pi), 1.2, .1) is not None:
            S.pray = (cx_[j], cy_[j])
            S.commit()
            break
print('trail features', {k: COUNT.get(k, 0) for k in ('kani', 'mani', 'chautara', 'lhatse')}, '%ds' % (time.time() - T1), flush=True)


# ------------------------------------------------------------ ruins: abandoned houses, a fallen gompa, watchtowers, broken chortens
def make_ruin(i, kind):
    x0, y0 = cx_[i], cy_[i]
    S = Site('ruin', x0, y0, 'ruin_gompa' if kind == 'gompa' else kind)
    main = {'houses': None, 'gompa': ('SM_Ruin_Gompa', 2.4), 'tower': ('SM_Ruin_Tower', 1.8), 'chorten': ('SM_Ruin_Chorten', 1.4)}[kind]
    if main:
        for x, y in [(x0, y0)] + list(zip(*ring_pts(x0, y0, 3, 20, 12))):
            g = S.place(main[0], x, y, downhill(x, y) + rng.normal(0, .3), main[1], .25)
            if g is not None:
                break
        else:
            return False
    else:
        n = 0
        for x, y in zip(*ring_pts(x0, y0, 0, 45, 60)):
            if S.place('SM_Ruin_House_A' if rng.random() < .55 else 'SM_Ruin_House_B', x, y, downhill(x, y) + rng.normal(0, .25), 1.5, .2) is not None:
                n += 1
                if n >= int(rng.integers(2, 5)):
                    break
        if n < 2:
            return False
    extra = {'houses': [('SM_RubblePile', 2), ('SM_Ruin_Chorten', rng.random() < .35)], 'gompa': [('SM_Ruin_Chorten', 1), ('SM_RubblePile', 2), ('SM_ManiStones', rng.random() < .5)],
             'tower': [('SM_RubblePile', int(rng.integers(1, 3)))], 'chorten': [('SM_RubblePile', int(rng.integers(1, 3))), ('SM_ManiStones', rng.random() < .6)]}[kind]
    for nm, k in extra:
        for _ in range(int(k)):
            for x, y in zip(*ring_pts(S.x, S.y, 8, 30, 20)):
                if S.place(nm, x, y, rng.uniform(0, 2 * math.pi), 1.2, .1) is not None:
                    break
    return S.commit()


RK = ['houses', 'gompa', 'tower', 'houses', 'chorten', 'houses', 'gompa', 'tower', 'houses', 'chorten', 'houses', 'tower', 'gompa', 'houses', 'chorten']
n_ru_want = int(rng.integers(10, 16))


def make_ruin_i(i):
    kind = RK[COUNT.get('ruin', 0) % len(RK)]
    if kind == 'tower' and tpi[i] < 8:
        kind = 'houses'
    return make_ruin(i, kind)


ok = inside & (cz_ > 3000) & (cz_ < 4500) & (csl < .3) & (cm[:, 0] < .05) & (cm[:, 1] < .3) & (cdv > 1200) & (cpoi > 150) & (criv > 30)
n_ru = pick('ruin', ok, -csl + tpi / 60 + rng.random(len(cx_)), n_ru_want, 700, 400, make_ruin_i)
print('ruins', n_ru, '%ds' % (time.time() - T1), flush=True)


# ------------------------------------------------------------ boulder fields on scree, loose rock on the high pastures
def make_field(i):
    x0, y0 = cx_[i], cy_[i]
    S = Site('boulder_field', x0, y0)
    R, n = rng.uniform(20, 45), int(rng.integers(15, 40))
    for x, y in zip(*ring_pts(x0, y0, 0, R, n)):
        z = G(x, y)
        sz = float(np.clip(rng.lognormal(-.05, .45), .4, 3.))
        nm = str(rng.choice(['SM_Boulder', 'SM_BoulderFlat', 'SM_MossRock_' + 'ABCD'[int(rng.integers(0, 4))]], p=[.45, .35, .2])) if z < 4300 else str(rng.choice(['SM_Boulder', 'SM_BoulderFlat']))
        if wet(np.array([x]), np.array([y]), np.array([z]), 1)[0] or not S.free(x, y, rad(nm) * sz * .6):
            continue
        S.put(nm, x, y, z - .28 * sz, 0., rng.normal(0, .18), rng.normal(0, .18), sz)
    if len(S.rows) < 8:
        return False
    COUNT['boulders'] = COUNT.get('boulders', 0) + len(S.rows)
    return S.commit(record=False)


ok = inside & (cm[:, 2] > .45) & (cz_ > 3700) & (csl > .12) & (csl < .75) & (cdv > 900) & (cpoi > 100)
n_bf = pick('boulder_field', ok, rng.random(len(cx_)), int(rng.integers(30, 41)), 300, 120, make_field, 3000)
x, y = jit(70.)
z = at(h, x, y)
m = mk(x, y)
gx, gy = slope(x, y, 4.)
k = (rng.random(len(x)) < .2 * (m[:, 3] + m[:, 4]) * ss(3500, 3900, z)) & (np.hypot(gx, gy) < .6) & (np.hypot(x - VC[0], y - VC[1]) > 700) & (poi_dist(x, y) > 250)
k &= ~wet(x, y, z, 2)
nr = 0
for x, y, z in zip(x[k], y[k], z[k]):
    sz = float(np.clip(rng.lognormal(-.25, .45), .35, 2.5))
    nm = 'SM_Boulder' if rng.random() < .5 else 'SM_BoulderFlat'
    if clear(x, y, rad(nm) * sz * .6):
        add(nm, x, y, z - .28 * sz, rng.normal(0, .18), rng.normal(0, .18), rng.uniform(0, 2 * math.pi), sz)
        nr += 1
COUNT['boulders'] = COUNT.get('boulders', 0) + nr
print('boulder fields', n_bf, 'pasture rocks', nr, '%ds' % (time.time() - T1), flush=True)

json.dump(dict(sites=OUT), open(f'{W}/w/landmarks.json', 'w'), indent=0)
added = {k: sum(len(a) for a in v) - BASE.get(k, 0) for k, v in PL.items()}
print('landmarks:', COUNT, '| rows added', {k: v for k, v in added.items() if v}, '| sites in json', len(OUT), '%ds' % (time.time() - T1), flush=True)
PL = {k: np.vstack(v) for k, v in PL.items()}
assert all(np.isfinite(v).all() for v in PL.values())
np.savez(f'{W}/w/place.npz', **PL)
json.dump(BASE, open(f'{W}/w/place_base.json', 'w'))
np.savez(f'{W}/w/place_new.npz', **{k: v[BASE.get(k, 0):] for k, v in PL.items() if len(v) > BASE.get(k, 0)})
lib = {**json.load(open(f'{W}/w/lib_nature.json')), **json.load(open(f'{W}/w/lib_village.json')), **LMK}
print('missing meshes:', set(PL) - set(lib), '| unused:', set(lib) - set(PL))
print('TOTAL', sum(len(v) for v in PL.values()), 'instances of', len(PL), 'meshes', '%ds' % (time.time() - T0))
