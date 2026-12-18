"""Lake and river surface meshes in world coordinates (lib_water.blend). Vertex colour: R = depth 0-1 (10 m), G = rapids/foam."""
import bpy, sys, os, json, pickle, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
W = sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
h = np.load(f'{W}/w/h3.npy')
f = np.load(f'{W}/w/river_fields.npz')
LAY = json.load(open(f'{W}/w/layout.json'))
LAKE = LAY['lake_level']
lines = pickle.load(open(f'{W}/w/lines.pkl', 'rb'))
m = bpy.data.materials.new('M_Water')
info = {}


def obj(name, v, fa, uv, col):
    me = bpy.data.meshes.new(name)
    me.from_pydata(v.tolist(), [], fa.tolist())
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv[fa.ravel()].astype('f4').ravel())
    a = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
    a.data.foreach_set('color', np.column_stack([col, np.zeros(len(col)), np.ones(len(col))]).astype('f4').ravel())
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    me.materials.append(m)
    me.update()
    assert me.polygons[0].normal.z > 0, name
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    info[name] = dict(tris=len(fa) * 2, min=v.min(0).round(1).tolist(), max=v.max(0).round(1).tolist())


# lake: 8 m cells touching water, found by flood fill from the middle of the lake so nothing downstream is included
s = 4
a = h[::s, ::s]
n = a.shape[0]
L = np.repeat(np.repeat(f['LK'], 1, 0), 1, 1)[::2, ::2]
D = f['D'][::2, ::2]
ok = (a < LAKE + .2) & (D < 520)
P = lines[0]
lk = P[P[:, 5] > .5]
mid = lk[len(lk) // 2]
dam = lk[-1]
down = P[np.argmax(P[:, 5]) + int(P[:, 5].sum())] if False else None
# stop the fill at the dam: ignore cells closer to a downstream river point than to any lake point
i, j = np.where(ok)
x, y = j * 2. * s - H, H - i * 2. * s
near_l = np.full(len(x), 1e9)
near_o = np.full(len(x), 1e9)
win = (abs(x - mid[0]) < 2500) & (abs(y - mid[1]) < 2500)
for p in P[::3]:
    d = np.hypot(x[win] - p[0], y[win] - p[1])
    if p[5] > .5:
        near_l[win] = np.minimum(near_l[win], d)
    elif p[4] < LAKE - .01:
        near_o[win] = np.minimum(near_o[win], d)
g = np.zeros((n, n), bool)
k = win & (near_l < near_o)
g[i[k], j[k]] = True
c = (int(round((H - mid[1]) / (2 * s))), int(round((mid[0] + H) / (2 * s))))
assert g[c], 'lake centre is dry'
seen = np.zeros_like(g)
st = [c]
seen[c] = True
while st:
    q = st.pop()
    for e in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        t = (q[0] + e[0], q[1] + e[1])
        if g[t] and not seen[t]:
            seen[t] = True
            st.append(t)
w = seen.copy()
for e in ((1, 0), (-1, 0), (0, 1), (0, -1)):
    w |= np.roll(seen, e, (0, 1))
ci, cj = np.where(w)
idx = {}


def vid(i, j):
    return idx.setdefault((i, j), len(idx))


fa = np.array([[vid(i + 1, j), vid(i + 1, j + 1), vid(i, j + 1), vid(i, j)] for i, j in zip(ci, cj)])
ij = np.array(list(idx))
v = np.column_stack([ij[:, 1] * 2. * s - H, H - ij[:, 0] * 2. * s, np.full(len(ij), LAKE)])
dep = np.clip((LAKE - at(h, v[:, 0], v[:, 1])) / 10, 0, 1)
obj('SM_Lake', v, fa, v[:, :2] / 20, np.column_stack([dep, np.zeros(len(v))]))
print('lake km2 %.2f' % (w.sum() * (2 * s) ** 2 / 1e6))

# rivers: ribbons that follow the carved channels, skipping the lake
A = 8
for q, P in enumerate(lines):
    t = np.arange(len(P))
    runs = np.split(t, np.where(np.diff((P[:, 5] > .5).astype(int)) != 0)[0] + 1)
    for r, run in enumerate(runs):
        if P[run[0], 5] > .5 or len(run) < 6:
            continue
        Q = P[run]
        k = (abs(Q[:, 0]) < H - 8) & (abs(Q[:, 1]) < H - 8)
        Q = Q[k]
        if len(Q) < 6:
            continue
        T = np.gradient(Q[:, :2], axis=0)
        T /= np.linalg.norm(T, axis=1)[:, None] + 1e-9
        N = np.column_stack([-T[:, 1], T[:, 0]])
        for _ in range(3):
            N[1:-1] = (N[:-2] + 2 * N[1:-1] + N[2:]) / 4
        hw = (3 + .36 * np.sqrt(Q[:, 3])) * 1.08
        z = Q[:, 4] - .42
        u = np.linspace(-1, 1, A + 1)
        V = np.stack([Q[:, 0, None] + N[:, 0, None] * hw[:, None] * u, Q[:, 1, None] + N[:, 1, None] * hw[:, None] * u, np.repeat(z[:, None], A + 1, 1)], -1).reshape(-1, 3)
        L_ = np.r_[0, np.cumsum(np.hypot(*np.diff(Q[:, :2], axis=0).T))]
        uv = np.stack([np.repeat((u * .5 + .5)[None], len(Q), 0) * (hw[:, None] / 6), np.repeat(L_[:, None] / 12, A + 1, 1)], -1).reshape(-1, 2)
        a_ = np.arange(len(Q) - 1)[:, None] * (A + 1) + np.arange(A)[None]
        fa = np.stack([a_, a_ + 1, a_ + A + 2, a_ + A + 1], -1).reshape(-1, 4)
        e1, e2 = V[fa[0, 1]] - V[fa[0, 0]], V[fa[0, 2]] - V[fa[0, 0]]
        if np.cross(e1, e2)[2] < 0:
            fa = fa[:, ::-1]
        sl = -np.gradient(z, L_ + np.arange(len(L_)) * 1e-6)
        foam = ss(.04, .16, sl)
        dep = np.clip((V[:, 2] - at(h, V[:, 0], V[:, 1])) / 10, 0, 1)
        obj(f'SM_River_{q:02d}' + (f'_{r}' if len(runs) > 1 else ''), V, fa, uv, np.column_stack([dep, np.repeat(foam, A + 1)]))
json.dump(info, open(f'{W}/w/lib_water.json', 'w'), indent=1)
bpy.ops.wm.save_as_mainfile(filepath=f'{W}/w/lib_water.blend')
print('water meshes', len(info), 'tris', sum(i['tris'] for i in info.values()))
