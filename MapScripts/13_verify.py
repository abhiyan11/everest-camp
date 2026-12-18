"""Read the finished Unreal package back from disk and check it. usage: -- W"""
import bpy, sys, os, json, glob, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
W = sys.argv[-1]
UE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'UE5')
MAN = json.load(open(f'{UE}/manifest.json'))
bad = 0


def check(name, ok, info=''):
    global bad
    bad += not ok
    print('PASS' if ok else 'FAIL', name, info, flush=True)


# --- landscape
h = np.load(f'{W}/w/h3.npy')
for n in (8129, 4033):
    b = oiio.ImageBuf(f'{UE}/Landscape/{n}/Height_{n}.png')
    a = b.get_pixels(oiio.UINT16)[..., 0]
    z = 4608 + (a.astype('f4') - 32768) / 128 * 8
    ref = h if n == 8129 else None
    e = float(np.abs(z - h).max()) if n == 8129 else float(np.abs(z[::64, ::64] - at(h, *np.meshgrid(np.linspace(-H, H, n)[::64], np.linspace(H, -H, n)[::64]))).max())
    check(f'heightmap {n}', a.shape == (n, n) and str(b.spec().format) == 'uint16' and e < .07, f'{a.shape} {b.spec().format} {z.min():.0f}-{z.max():.0f} m, error {e:.3f} m')
    s = np.zeros((n, n), 'u2')
    for l in MAN['layers']:
        m = oiio.ImageBuf(f'{UE}/Landscape/{n}/W_{l}.png')
        assert m.spec().nchannels == 1 and m.spec().width == n
        s += m.get_pixels(oiio.UINT8)[..., 0]
    check(f'ground masks {n} add up to 255', int(s.min()) == 255 and int(s.max()) == 255, f'{s.min()}-{s.max()}')

# --- placement
f = np.load(f'{W}/w/river_fields.npz')
LAY = json.load(open(f'{W}/w/layout.json'))
P = np.load(f'{W}/w/place.npz')
T = {}
for p in glob.glob(f'{UE}/Placement/SM_*.csv'):
    T[os.path.basename(p)[:-4]] = np.loadtxt(p, delimiter=',', skiprows=1, ndmin=2)
check('placement counts', set(T) == set(P.files) and all(len(T[k]) == len(P[k]) for k in T), f'{sum(map(len, T.values()))} objects, {len(T)} types')
check('every placed object has a model', set(T) <= set(MAN['meshes']), str(set(T) - set(MAN['meshes'])))
tr = np.vstack([v for k, v in T.items() if k.startswith(('SM_Fir', 'SM_Larch'))])
x, y, z = tr[:, 0] / 100, -tr[:, 1] / 100, tr[:, 2] / 100 + 3000
dz = z - at(h, x, y)
check('trees stand on the ground', dz.max() < .1 and dz.min() > -.6, f'{dz.min():.2f} to {dz.max():.2f} m')
d, w, l = at(f['D'], x, y), at(f['HW'], x, y), at(f['LK'], x, y)
check('no trees in water', not (((l > .3) & (z < LAY['lake_level'])) | ((l <= .3) & (d < w))).any(), f'{len(x)} trees')
hs = LAY['houses']
near = np.hypot(x + 190, y + 190) < 450
dm = min((np.hypot(x[near] - o['x'], y[near] - o['y']) - o['r']).min() for o in hs)
check('no trees in houses', dm > 0, f'closest {dm:.1f} m from a building edge')
hz = [o['z'] - float(at(h, o['x'], o['y'])) for o in hs]
check('houses sit on their pads', max(map(abs, hz)) < .35, f'{min(hz):.2f} to {max(hz):.2f} m, {len(hs)} buildings')


# rotations: the Unreal angles must give the mirrored Blender rotation
def ue(r, p, y):
    r, p, y = np.radians([r, p, y])
    sr, cr, sp, cp, sy, cy = math.sin(r), math.cos(r), math.sin(p), math.cos(p), math.sin(y), math.cos(y)
    return np.array([[cp * cy, cp * sy, sp], [sr * sp * cy - cr * sy, sr * sp * sy + cr * cy, -sr * cp], [-(cr * sp * cy + sr * sy), cy * sr - cr * sp * sy, cr * cp]]).T


from mathutils import Euler
F, worst = np.diag([1, -1, 1]), 0
for nm in ('SM_CliffWall', 'SM_FlagLine_20m', 'SM_House_A1', 'SM_FallenLog'):
    b0 = {(round(r[0] * 100), round(-r[1] * 100)): r for r in P[nm]}
    for r in T[nm][:60]:
        s = b0.get((round(r[0]), round(r[1])))
        if s is not None:
            worst = max(worst, np.abs(ue(*r[3:6]) - F @ np.array(Euler(s[3:6], 'XYZ').to_matrix()) @ F).max())
check('rotations convert correctly', 0 < worst < .003, f'max error {worst:.5f}')

# --- models, imported back
n_ok = 0
for nm, d in MAN['meshes'].items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f'{UE}/Meshes/{nm}.fbx')
    ob = sorted([o for o in bpy.data.objects if o.type == 'MESH'], key=lambda o: o.name)
    bpy.context.view_layer.update()
    tris = [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in ob]
    co = np.array([o.matrix_world @ __import__('mathutils').Vector(c) for o in ob[:1] for c in o.bound_box])
    size = (co.max(0) - co.min(0)) * 100
    e = []
    if tris != d['tris']:
        e.append(f'tris {tris} != {d["tris"]}')
    if np.abs(size - d['size_cm']).max() > 1 + .005 * max(d['size_cm']):
        e.append(f'size {size.round(1)} != {d["size_cm"]}')
    if not all(o.data.uv_layers for o in ob):
        e.append('no UVs')
    sl = {m.name.split('.')[0] for m in ob[0].data.materials}
    if sl != set(d['materials']):
        e.append(f'materials {sl ^ set(d["materials"])}')
    if d['lods'] > 1 and not any(o.type == 'EMPTY' for o in bpy.data.objects):
        e.append('LOD group missing')
    if d['kind'] == 'water' and not ob[0].data.color_attributes:
        e.append('no vertex colours')
    if e:
        check('model ' + nm, False, '; '.join(e))
    n_ok += not e
check('models read back', n_ok == len(MAN['meshes']), f'{n_ok} of {len(MAN["meshes"])} FBX files with the right triangles, size, UVs, materials and LODs')
miss = [t for m in MAN['materials'].values() for t in (m.get('D'), m.get('N'), m.get('ORM')) if t and not glob.glob(f'{UE}/Textures/{t}.*')]
miss += [f'T_L_{l}_{s}' for l in MAN['layers'] for s in ('D', 'N', 'ORH') if not glob.glob(f'{UE}/Textures/T_L_{l}_{s}.jpg')]
check('all textures present', not miss, str(miss))
lp = max((os.path.relpath(p, os.path.dirname(UE)) for p in glob.glob(f'{UE}/**/*', recursive=True)), key=len)
check('short paths', len(lp) < 62, f'{len(lp)}: {lp}')
print('FAILED CHECKS:', bad)
