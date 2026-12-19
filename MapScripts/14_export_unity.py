"""Write the Unity package. usage: -- part W   (part = data | tex | mesh | all)
World convention in Unity: X = east, Y = altitude - 3000 m, Z = north, metres."""
import bpy, sys, os, json, glob, gzip, shutil, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from mathutils import Euler
PART, W = sys.argv[-2], sys.argv[-1]
# NAMCHE_TOP: folder that holds NamcheMap/UE5 (default: three levels above this script, i.e. TOP/NamcheMap/scripts)
# NAMCHE_OUT: write the Unity package here instead of TOP/NamcheUnity/Namche (use a staging folder, then 25_merge_check.py)
TOP = os.environ.get('NAMCHE_TOP') or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('NAMCHE_OUT') or f'{TOP}/NamcheUnity/Namche'
UE = json.load(open(f'{TOP}/NamcheMap/UE5/manifest.json'))
Z0, ZLOW, ZR = 3000., 2560., 4096.
TILES, HR, AR = 4, 2049, 1024
SIZE = 2 * H / TILES
TREES = [f'SM_{s}_{v}' for s in ('Fir', 'Larch') for v in 'ABC'] + ['SM_Sapling_A', 'SM_Sapling_B']
for d in ('Data~', 'Instances', 'Models', 'Textures', 'Editor', 'Runtime'):
    os.makedirs(f'{OUT}/{d}', exist_ok=True)
T0 = time.time()


def log(*a):
    print('%4ds' % (time.time() - T0), *a, flush=True)


def uquat(e):
    """Blender XYZ euler -> Unity quaternion (x, y, z, w); Unity swaps the Y and Z axes, which mirrors the rotation."""
    q = np.array([Euler(i, 'XYZ').to_quaternion()[:] for i in e], 'f4').reshape(-1, 4)
    return np.column_stack([-q[:, 1], -q[:, 3], -q[:, 2], q[:, 0]])


if PART in ('data', 'all'):
    h = np.load(f'{W}/w/h3.npy', mmap_mode='r')
    M = np.load(f'{W}/w/masks.npy', mmap_mode='r')
    P = np.load(f'{W}/w/place.npz')
    rng = np.random.default_rng(6)
    tiles = []
    for tx in range(TILES):
        for tz in range(TILES):
            x0, y0 = -H + tx * SIZE, -H + tz * SIZE
            g = np.linspace(0, SIZE, HR)
            X, Y = np.meshgrid(x0 + g, y0 + g)                      # row 0 = south, as Unity wants it
            z = np.rint((at(h, X, Y) - ZLOW) / ZR * 65535).astype('<u2')
            g = (np.arange(AR) + .5) / AR * SIZE
            X, Y = np.meshgrid(x0 + g, y0 + g)
            s = at(M, X, Y)
            s /= s.sum(-1, keepdims=True)
            use = [k for k in range(9) if s[..., k].max() > .02]
            s = s[..., use]
            s = np.rint(s / s.sum(-1, keepdims=True) * 255).astype('i2')
            b = s.argmax(-1)[..., None]
            np.put_along_axis(s, b, np.take_along_axis(s, b, -1) + (255 - s.sum(-1, keepdims=True)).astype('i2'), -1)
            with gzip.open(f'{OUT}/Data~/tile_{tx}_{tz}.gz', 'wb', 5) as f:
                f.write(z.tobytes())
                f.write(s.astype('u1').tobytes())
            T = []
            for k, nm in enumerate(TREES):
                p = P[nm]
                i = (np.clip(((p[:, 0] + H) // SIZE), 0, TILES - 1) == tx) & (np.clip(((p[:, 1] + H) // SIZE), 0, TILES - 1) == tz)
                p = p[i]
                T.append(np.column_stack([np.full(len(p), k), (p[:, 0] - x0) / SIZE, (p[:, 2] - ZLOW) / ZR, (p[:, 1] - y0) / SIZE, (-p[:, 5]) % (2 * np.pi), p[:, 6]]))
            T = np.vstack(T)
            T = T[rng.permutation(len(T))].astype('<f4')            # shuffled, so a lower density thins evenly
            T.tofile(f'{OUT}/Data~/trees_{tx}_{tz}.bytes')
            tiles.append(dict(x=tx, z=tz, layers=[UE['layers'][k] for k in use], trees=len(T)))
        log('terrain column', tx)
    # rows that 07_scatter.py placed before its landmark section come first, so the original village.csv order holds
    BASE = json.load(open(f'{W}/w/place_base.json')) if os.path.exists(f'{W}/w/place_base.json') else {}
    vil, extra, counts = [], [], {}
    for nm in P.files:
        p = P[nm]
        if nm in TREES:
            continue
        a = np.column_stack([p[:, 0], p[:, 2] - Z0, p[:, 1], uquat(p[:, 3:6]), p[:, 6]]).astype('<f4')
        if UE['meshes'][nm]['kind'] == 'village':
            r = [nm + ',' + ','.join('%.5f' % v for v in q) for q in a]
            k = BASE.get(nm, 0) if BASE else len(r)
            vil += r[:k]
            extra += r[k:]
        else:
            a[rng.permutation(len(a))].tofile(f'{OUT}/Instances/{nm}.bytes')
            counts[nm] = len(a)
    base = len(vil)
    vil += extra
    open(f'{OUT}/Data~/village.csv', 'w', newline='\n').write('\n'.join(vil) + '\n')
    json.dump(dict(tiles=tiles, counts=counts, village=len(vil), villageBase=base), open(f'{W}/w/unity_data.json', 'w'))
    log('objects: trees', sum(t['trees'] for t in tiles), 'instances', sum(counts.values()), 'village', len(vil))

if PART in ('tex', 'all'):
    def rd(p):
        return oiio.ImageBuf(p).get_pixels(oiio.FLOAT)

    def mask(src, dst, half, height):
        """Unity mask map: R metallic, G ambient occlusion, B height, A smoothness."""
        a = rd(src)[..., :3]
        if half and a.shape[0] > 1024:
            a = (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4
        o = np.stack([np.zeros_like(a[..., 0]) if height else a[..., 2], a[..., 0], a[..., 2] if height else np.full_like(a[..., 0], .5), 1 - a[..., 1]], -1)
        wimg(dst, o.astype('f4'))
    for m in UE['materials'].values():
        if m['type'] == 'solid':
            continue
        for k in ('D', 'N'):
            if m[k]:
                f = glob.glob(f'{W}/tex/{m[k]}.*')[0]
                shutil.copy(f, f'{OUT}/Textures/{os.path.basename(f)}')
        if m['ORM']:
            mask(f'{W}/tex/{m["ORM"]}.jpg', f'{OUT}/Textures/{m["ORM"][:-3]}Mask.png', True, False)
    for l in UE['layers']:
        for k in 'DN':
            shutil.copy(f'{W}/tex/T_L_{l}_{k}.jpg', f'{OUT}/Textures/')
        mask(f'{W}/tex/T_L_{l}_ORH.jpg', f'{OUT}/Textures/T_L_{l}_Mask.png', True, True)
    shutil.copy(f'{TOP}/NamcheMap/UE5/Textures/T_Water_N.png', f'{OUT}/Textures/')
    shutil.copy(f'{W}/ph/hdri/kloofendal_48d_partly_cloudy_puresky.hdr', f'{OUT}/Textures/Sky.hdr')
    log('textures', len(os.listdir(f'{OUT}/Textures')), '%d MB' % (sum(os.path.getsize(f) for f in glob.glob(f'{OUT}/Textures/*')) / 1e6))

if PART in ('mesh', 'all'):
    def export(obs, path):
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs:
            o.select_set(True)
        # Blender +Y becomes FBX +Z; Unity mirrors X on import, which gives X east, Y up, Z north with clean transforms
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, use_custom_props=False, mesh_smooth_type='FACE', colors_type='LINEAR', path_mode='STRIP', bake_anim=False,
                                 axis_forward='Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL')

    def info(obs, kind, pos=(0, 0, 0)):
        b = np.array([c[:] for c in obs[0].bound_box])
        lo, hi = b.min(0), b.max(0)
        return dict(name=obs[0].name.split('_LOD')[0], kind=kind, lods=len(obs), tris=[sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs],
                    min=[float(lo[i]) for i in (0, 2, 1)], max=[float(hi[i]) for i in (0, 2, 1)], position=[float(i) for i in pos])
    models = []
    LIBS = ['lib_nature', 'lib_village', 'lib_water'] + (['lib_landmarks'] if os.path.exists(f'{W}/w/lib_landmarks.blend') else [])
    for lib in LIBS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        with bpy.data.libraries.load(f'{W}/w/{lib}.blend') as (a, b):
            b.objects = [o for o in a.objects if o.startswith('SM_')]
        for o in b.objects:
            o.hide_render = False
            o.parent = None
            sc.collection.objects.link(o)
            o.data.validate()
        names = sorted({o.name.split('_LOD')[0] for o in b.objects})
        for nm in names:
            if lib == 'lib_water':
                o = bpy.data.objects[nm]
                c = np.empty(len(o.data.vertices) * 3, 'f4')
                o.data.vertices.foreach_get('co', c)
                c = c.reshape(-1, 3)
                piv = np.array([*np.rint((c.min(0) + c.max(0))[:2] / 2), round(float(c[:, 2].min()))], 'f8')
                o.data.vertices.foreach_set('co', (c - piv).astype('f4').ravel())
                o.data.update()
                bpy.context.view_layer.update()
                o.name = nm + '_LOD0'
                obs, pos = [o], (piv[0], piv[2] - Z0, piv[1])
            else:
                obs, pos = sorted([o for o in b.objects if o.name.split('_LOD')[0] == nm], key=lambda o: o.name), (0, 0, 0)
            export(obs, f'{OUT}/Models/{nm}.fbx')
            models.append(info(obs, {'lib_nature': 'tree' if nm in TREES else 'nature', 'lib_village': 'village', 'lib_landmarks': 'village', 'lib_water': 'water'}[lib], pos))
        log(lib, len(names))
    D = json.load(open(f'{W}/w/unity_data.json'))
    mats = []
    for k, m in UE['materials'].items():
        c = m.get('color', [1, 1, 1])
        mats.append(dict(name=k, type=m['type'], color=c, smoothness=1 - m.get('roughness', 0.), metallic=m.get('metallic', 0.), albedo=m.get('D') or '', normal=m.get('N') or '', mask=(m['ORM'][:-3] + 'Mask') if m.get('ORM') else ''))
    TILE = dict(snow=7, rock=8, scree=4.5, grass=3.2, drygrass=3.2, forest=3.4, autumn=3, riverbed=3.6, path=3)
    # Unity's built-in JSON reader needs plain lists, no dictionaries
    json.dump(dict(tileCount=TILES, tileSize=SIZE, mapHalf=H, heightRes=HR, alphaRes=AR, heightMin=ZLOW - Z0, heightRange=ZR, tiles=D['tiles'], villageCount=D['village'], villageBase=D.get('villageBase', D['village']),
                   layers=[dict(name=l, size=TILE[l]) for l in UE['layers']], treeNames=TREES, models=models, materials=mats), open(f'{OUT}/Data~/manifest.json', 'w'), indent=1)
    log('models', len(models), '%d MB' % (sum(os.path.getsize(f) for f in glob.glob(f'{OUT}/Models/*')) / 1e6))
