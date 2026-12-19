"""Write the Unreal Engine 5 package. usage: -- part W   (part = land | place | tex | mesh | all)
World convention in Unreal: X = east, Y = south (north is -Y), Z = altitude - 3000 m, centimetres."""
import bpy, sys, os, json, glob, shutil, pickle, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
PART, W = sys.argv[-2], sys.argv[-1]
# NAMCHE_TOP: folder that holds NamcheMap/ (default: two levels above this script, i.e. TOP/NamcheMap/scripts)
# NAMCHE_UE_OUT: write the Unreal package here instead of TOP/NamcheMap/UE5
TOP = os.environ.get('NAMCHE_TOP')
OUT = os.environ.get('NAMCHE_UE_OUT') or (f'{TOP}/NamcheMap/UE5' if TOP else os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'UE5'))
Z0, ZLOW, ZRANGE = 3000., 2560., 4096.
T0 = time.time()
go = lambda p: PART in (p, 'all')
LAY = json.load(open(f'{W}/w/layout.json'))
NAT, VIL = json.load(open(f'{W}/w/lib_nature.json')), json.load(open(f'{W}/w/lib_village.json'))
WAT = json.load(open(f'{W}/w/lib_water.json'))
for d in ('Landscape/8129', 'Landscape/4033', 'Meshes', 'Textures', 'Placement'):
    os.makedirs(f'{OUT}/{d}', exist_ok=True)


def log(*a):
    print('%4ds' % (time.time() - T0), *a, flush=True)


def rows(n, N_):
    """Bilinear resample of an N_ x N_ array to n x n, one output band at a time."""
    c = np.linspace(0, N_ - 1, n)
    i = np.minimum(c.astype(int), N_ - 2)
    return i, (c - i).astype('f4')


def resize(a, n):
    i, f = rows(n, a.shape[0])
    o = np.empty((n, n), 'f4')
    for s, e in bands(n):
        r0, r1 = a[i[s:e]].astype('f4'), a[i[s:e] + 1].astype('f4')
        r = r0 + (r1 - r0) * f[s:e, None]
        o[s:e] = r[:, i] + (r[:, i + 1] - r[:, i]) * f
    return o


if go('land'):
    h = np.load(f'{W}/w/h3.npy')
    assert h.min() > ZLOW and h.max() < ZLOW + ZRANGE, (h.min(), h.max())
    for n in (8129, 4033):
        g = h if n == 8129 else resize(h, n)
        wimg(f'{OUT}/Landscape/{n}/Height_{n}.png', np.rint((g - ZLOW) / ZRANGE * 65536).clip(0, 65535).astype('u2'), 'uint16')
    log('height', h.min(), h.max())
    M = np.load(f'{W}/w/masks.npy', mmap_mode='r')
    for k, nm in enumerate(LAY['masks']):
        wimg(f'{OUT}/Landscape/8129/W_{nm}.png', np.ascontiguousarray(M[..., k]))
    S = np.stack([resize(np.ascontiguousarray(M[..., k]), 4033) for k in range(9)], -1)
    S = np.rint(S / S.sum(-1, keepdims=True) * 255).astype('i2')
    big = S.argmax(-1)
    np.put_along_axis(S, big[..., None], np.take_along_axis(S, big[..., None], -1) + (255 - S.sum(-1, keepdims=True)).astype('i2'), -1)
    assert S.min() >= 0 and (S.sum(-1) == 255).all()
    for k, nm in enumerate(LAY['masks']):
        wimg(f'{OUT}/Landscape/4033/W_{nm}.png', np.ascontiguousarray(S[..., k].astype('u1')))
    log('weight maps')

if go('place'):
    P = np.load(f'{W}/w/place.npz')
    for f in glob.glob(f'{OUT}/Placement/SM_*.csv'):
        os.remove(f)
    rng = np.random.default_rng(5)
    for nm in P.files:
        p = P[nm][rng.permutation(len(P[nm]))]          # shuffled, so "the first 25 %" is an even thinning
        deg = np.degrees(p[:, 3:6])
        q = np.column_stack([p[:, 0] * 100, -p[:, 1] * 100, (p[:, 2] - Z0) * 100, deg[:, 0], -deg[:, 1], -deg[:, 2], p[:, 6]])
        q[:, 3:6] = (q[:, 3:6] + 180) % 360 - 180
        np.savetxt(f'{OUT}/Placement/{nm}.csv', q, fmt=['%.0f', '%.0f', '%.0f', '%.2f', '%.2f', '%.2f', '%.3f'], delimiter=',', header='x_cm,y_cm,z_cm,roll,pitch,yaw,scale', comments='')
    log('placement', sum(len(P[n]) for n in P.files), 'rows in', len(P.files), 'files')
    tr = {k: [[round(a * 100), round(-b * 100), round((c - Z0) * 100) if c > 0 else None] for a, b, c in v] for k, v in LAY['trails'].items()}
    ln = pickle.load(open(f'{W}/w/lines.pkl', 'rb'))
    rv = {f'river_{i:02d}': [[round(a * 100), round(-b * 100), round((c - Z0) * 100)] for a, b, c in L[::4, [0, 1, 4]]] for i, L in enumerate(ln)}
    pk = {k: [round(v[0] * 100), round(-v[1] * 100), round((float(at(np.load(f'{W}/w/h3.npy', mmap_mode='r'), *v)) - Z0) * 100)] for k, v in LAY['poi'].items()}
    json.dump(dict(units='cm, Unreal axes; z null = on a bridge', trails=tr, rivers=rv, places=pk), open(f'{OUT}/Placement/splines.json', 'w'))

if go('tex'):
    for f in sorted(glob.glob(f'{W}/tex/T_*')):
        b = os.path.basename(f)
        if '_2k.' in b or (b.startswith('T_L_') and '_H' in b):
            continue
        shutil.copy(f, f'{OUT}/Textures/{b}')
    # tileable water ripples and macro variation: sums of whole-number waves repeat perfectly
    n = 1024
    rng = np.random.default_rng(9)
    u = np.arange(n) / n * 2 * np.pi
    X, Y = np.meshgrid(u, u)
    w, mac = np.zeros((n, n), 'f4'), np.zeros((n, n), 'f4')
    for _ in range(90):
        a, k = rng.uniform(-1.1, 1.1), rng.uniform(5, 46)
        w += (np.sin(round(k * math.cos(a)) * X + round(k * math.sin(a)) * Y + rng.uniform(0, 6.28)) / k ** .95).astype('f4')
        a, k = rng.uniform(0, 6.28), 1.5 * 2 ** rng.uniform(0, 4.5)
        mac += (np.sin(round(k * math.cos(a)) * X + round(k * math.sin(a)) * Y + rng.uniform(0, 6.28)) / k ** .9).astype('f4')
    gx, gy = (np.roll(w, -1, 1) - np.roll(w, 1, 1)), (np.roll(w, 1, 0) - np.roll(w, -1, 0))
    s = 3.2 / np.percentile(np.hypot(gx, gy), 90) * .12
    v = np.stack([-gx * s, -gy * s, np.ones_like(gx)], -1)
    v /= np.linalg.norm(v, axis=-1, keepdims=True)
    wimg(f'{OUT}/Textures/T_Water_N.png', (v * .5 + .5).astype('f4'))
    wimg(f'{OUT}/Textures/T_Macro.png', np.clip(mac / mac.std() * .16 + .5, 0, 1).astype('f4'))
    log('textures', len(os.listdir(f'{OUT}/Textures')), '%d MB' % (sum(os.path.getsize(f) for f in glob.glob(f'{OUT}/Textures/*')) / 1e6))

if go('mesh'):
    sc = bpy.context.scene

    def export(root_children, path):
        bpy.ops.object.select_all(action='DESELECT')
        for o in root_children:
            o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, use_custom_props=False, mesh_smooth_type='FACE', use_tspace=False,
                                 colors_type='LINEAR', path_mode='STRIP', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y')

    man = {}
    LIBS = [('lib_nature', NAT), ('lib_village', VIL)]
    if os.path.exists(f'{W}/w/lib_landmarks.json'):       # optional: built by 06b_landmarks.py
        LIBS.append(('lib_landmarks', json.load(open(f'{W}/w/lib_landmarks.json'))))
    for lib, info in LIBS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        with bpy.data.libraries.load(f'{W}/w/{lib}.blend') as (a, b):
            b.objects = [o for o in a.objects if o.startswith('SM_')]
        ob = {o.name: o for o in b.objects}
        for nm, i in info.items():
            e = bpy.data.objects.new(nm, None)
            e['fbx_type'] = 'LodGroup'
            sc.collection.objects.link(e)
            kids = []
            for k in range(len(i['tris'])):
                o = ob[f'{nm}_LOD{k}']
                o.hide_render = False
                o.data.validate()          # drops doubled faces left by the polygon reduction
                sc.collection.objects.link(o)
                o.parent = e
                kids.append(o)
            if len(kids) == 1:
                kids[0].parent = None
                kids[0].name = nm + '_'
                export(kids, f'{OUT}/Meshes/{nm}.fbx')
            else:
                export([e] + kids, f'{OUT}/Meshes/{nm}.fbx')
            bb = np.array([c[:] for c in kids[0].bound_box])
            man[nm] = dict(kind='nature' if lib == 'lib_nature' else 'village', lods=len(kids), tris=[sum(len(p.vertices) - 2 for p in o.data.polygons) for o in kids], materials=sorted(set(i['mats'])), size_cm=((bb.max(0) - bb.min(0)) * 100).round(1).tolist())
            for o in kids + [e]:
                sc.collection.objects.unlink(o)
        log(lib, 'exported')
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    with bpy.data.libraries.load(f'{W}/w/lib_water.blend') as (a, b):
        b.objects = a.objects
    for o in b.objects:
        sc.collection.objects.link(o)
        c = np.empty(len(o.data.vertices) * 3, 'f4')
        o.data.vertices.foreach_get('co', c)
        c = c.reshape(-1, 3)
        piv = np.array([*np.rint((c.min(0) + c.max(0))[:2] / 2), round(float(c[:, 2].min()))], 'f8')      # local pivot keeps vertex precision high
        o.data.vertices.foreach_set('co', (c - piv).astype('f4').ravel())
        o.data.update()
        export([o], f'{OUT}/Meshes/{o.name}.fbx')
        man[o.name] = dict(kind='water', lods=1, tris=[WAT[o.name]['tris']], materials=['M_Water'], size_cm=((c.max(0) - c.min(0)) * 100).round(1).tolist(), location_cm=[piv[0] * 100, -piv[1] * 100, (piv[2] - Z0) * 100])
    SOLID = {'Glass': ((.02, .03, .035), .08, 0.), 'Gold': ((.83, .52, .12), .28, 1.), 'Rope': ((.12, .10, .08), .9, 0.),
             'Steel': ((.32, .33, .34), .45, 1.), 'White': ((.78, .76, .71), .85, 0.), 'TarpBlue': ((.02, .11, .42), .5, 0.)}
    mats = {}
    for m in sorted({m for i in man.values() for m in i['materials']}):
        n = m[2:]
        if m == 'M_Water':
            continue
        if n in SOLID:
            mats[m] = dict(type='solid', color=SOLID[n][0], roughness=SOLID[n][1], metallic=SOLID[n][2])
        else:
            leaf = os.path.exists(f'{W}/tex/T_{n}_D.png')
            assert leaf or os.path.exists(f'{W}/tex/T_{n}_D.jpg'), n
            mats[m] = dict(type='leaf' if leaf else 'tex', D=f'T_{n}_D', N=f'T_{n}_N' if os.path.exists(f'{W}/tex/T_{n}_N.jpg') else None, ORM=f'T_{n}_ORM' if os.path.exists(f'{W}/tex/T_{n}_ORM.jpg') else None)
    json.dump(dict(origin_altitude_m=Z0, layers=LAY['masks'], meshes=man, materials=mats), open(f'{OUT}/manifest.json', 'w'), indent=1)
    log('meshes', len(man), 'materials', len(mats), '%d MB' % (sum(os.path.getsize(f) for f in glob.glob(f'{OUT}/Meshes/*')) / 1e6))
