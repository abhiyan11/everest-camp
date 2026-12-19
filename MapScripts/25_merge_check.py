"""Merge a staged Unity export (14_export_unity.py with NAMCHE_OUT) into the repo's Namche/ package without disturbing it.
usage: python3 25_merge_check.py W [NAMCHE] [--dry-run]      (staging = $NAMCHE_OUT or W/unity_out)

Checks whether the staging run reproduces the shipped data: the original village.csv rows in order, the terrain heights
of every tile (within 1 cm) and every instance and tree row (as a set, rounded to 1 mm).
 - all match: copy the staged tiles, trees, village.csv and instances over the originals
 - otherwise: keep the original files and add only the new rows: village rows go at the end of village.csv (the baked
   interiors rooms.bin / village.bin index the original rows), new instance and tree rows are mixed in at random places
   so that a lower density setting, which keeps the first part of each file, thins old and new alike.
Either way: copy the new models (FBX) to Namche/Models, add them to Data~/manifest.json with the new villageCount, tree
counts and villageBase (= the original row count, so Unity can tell landmark houses from the ones with interiors), and
copy w/landmarks.json to Data~/landmarks.json. A report goes to W/merge_report.json."""
import sys, os, json, gzip, shutil, math, numpy as np

args = [a for a in sys.argv[1:] if not a.startswith('--')]
DRY = '--dry-run' in sys.argv
W = os.path.abspath(os.path.expanduser(args[0]))
NAM = os.path.abspath(os.path.expanduser(args[1])) if len(args) > 1 else os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'Namche')
STG = os.environ.get('NAMCHE_OUT') or f'{W}/unity_out'
H, Z0, ZLOW, ZR = 8128., 3000., 2560., 4096.
TREES = [f'SM_{s}_{v}' for s in ('Fir', 'Larch') for v in 'ABC'] + ['SM_Sapling_A', 'SM_Sapling_B']
REP = {'staging': STG, 'namche': NAM, 'checks': {}}


def rows(p, n):
    return np.fromfile(p, '<f4').reshape(-1, n) if os.path.exists(p) else np.zeros((0, n), '<f4')


def missing(a, b):
    """How many rows of a (as a multiset, rounded to 1 mm / 0.001) are not in b."""
    if not len(a):
        return 0
    ua, ca = np.unique(np.round(a.astype('f8'), 3), axis=0, return_counts=True)
    ub, cb = np.unique(np.round(b.astype('f8'), 3), axis=0, return_counts=True) if len(b) else (np.zeros((0, a.shape[1])), np.zeros(0, int))
    u, inv = np.unique(np.vstack([ua, ub]), axis=0, return_inverse=True)
    have = np.zeros(len(u), int)
    have[inv.ravel()[len(ua):]] = cb
    return int(np.maximum(ca - have[inv.ravel()[:len(ua)]], 0).sum())


def uquat(e):
    """Blender XYZ euler -> Unity quaternion (x, y, z, w), the same mapping as 14_export_unity.py."""
    hx, hy, hz = (np.asarray(e[:, i], 'f8') / 2 for i in range(3))
    cx, sx, cy, sy, cz, sz = np.cos(hx), np.sin(hx), np.cos(hy), np.sin(hy), np.cos(hz), np.sin(hz)
    w, x = cx * cy * cz + sx * sy * sz, sx * cy * cz - cx * sy * sz
    y, z = cx * sy * cz + sx * cy * sz, cx * cy * sz - sx * sy * cz
    return np.column_stack([-x, -z, -y, w])


def inst(p):
    """place.npz rows (x, y, z, rx, ry, rz, s) -> Unity instance rows (x, y, z, qx, qy, qz, qw, s)."""
    return np.column_stack([p[:, 0], p[:, 2] - Z0, p[:, 1], uquat(p[:, 3:6]), p[:, 6]]).astype('<f4')


def mix(old, new, seed):
    """old rows in their order with new rows slotted in at random places."""
    if not len(new):
        return old
    r = np.random.default_rng(seed)
    pos = np.sort(r.integers(0, len(old) + 1, len(new)))
    return np.insert(old, pos, new, axis=0)


man_o = json.load(open(f'{NAM}/Data~/manifest.json'))
man_s = json.load(open(f'{STG}/Data~/manifest.json'))
if 'villageBase' in man_o and not DRY:
    sys.exit('Namche/ is already merged (its manifest has villageBase): restore the original Data~ and Instances first, '
             'or the landmark rows would be added twice. --dry-run still reports the checks.')
UD = json.load(open(f'{W}/w/unity_data.json'))
NEW = np.load(f'{W}/w/place_new.npz')
kind = {m['name']: m['kind'] for m in man_s['models']}
TS, TN, HR, AR = man_o['tileSize'], man_o['tileCount'], man_o['heightRes'], man_o['alphaRes']

# ---------------------------------------------------------------- 1. village.csv: original rows, in order
vo = open(f'{NAM}/Data~/village.csv').read().split('\n')[:-1]
vs = open(f'{STG}/Data~/village.csv').read().split('\n')[:-1]
base = UD.get('villageBase', len(vs))


def same_row(a, b):
    a, b = a.split(','), b.split(',')
    return a[0] == b[0] and len(a) == len(b) and all(abs(float(p) - float(q)) < 2e-4 for p, q in zip(a[1:], b[1:]))


bad = [i for i, (a, b) in enumerate(zip(vo, vs[:base])) if not same_row(a, b)]
REP['checks']['village'] = dict(original=len(vo), staging_base=base, staging_total=len(vs), new=len(vs) - base, mismatched_rows=len(bad) + abs(len(vo) - base), first_bad=bad[:5])
ok_v = len(vo) == base and not bad
# the new village rows must equal what this script would compute from place_new.npz: proves uquat() matches Blender's
vn = [(nm, r) for nm in NEW.files if kind.get(nm) == 'village' for r in inst(NEW[nm])]
REP['checks']['quaternion_mapping'] = dict(compared=len(vn), staged=len(vs) - base, mismatched=sum(not same_row(f'{nm},' + ','.join('%.5f' % v for v in r), q) for (nm, r), q in zip(vn, vs[base:])))
assert len(vn) == len(vs) - base and REP['checks']['quaternion_mapping']['mismatched'] == 0, REP['checks']['quaternion_mapping']

# ---------------------------------------------------------------- 2. terrain tiles: heights within 1 cm
tile_ok, tinfo = True, {}
for tx in range(TN):
    for tz in range(TN):
        f = f'tile_{tx}_{tz}.gz'
        a = np.frombuffer(gzip.open(f'{NAM}/Data~/{f}').read()[:HR * HR * 2], '<u2').astype('i4')
        b = np.frombuffer(gzip.open(f'{STG}/Data~/{f}').read()[:HR * HR * 2], '<u2').astype('i4')
        d = np.abs(a - b) * ZR / 65535
        tinfo[f] = dict(max_m=round(float(d.max()), 4), pixels_over_1cm=int((d > .01).sum()))
        tile_ok &= bool(d.max() <= .01)
REP['checks']['tiles'] = dict(ok=tile_ok, per_tile=tinfo)

# ---------------------------------------------------------------- 3. instances and trees: every original row still there
inst_ok, iinfo = True, {}
for f in sorted(os.listdir(f'{NAM}/Instances')):
    if not f.endswith('.bytes'):
        continue
    nm = f[:-6]
    o, s = rows(f'{NAM}/Instances/{f}', 8), rows(f'{STG}/Instances/{f}', 8)
    nn = len(NEW[nm]) if nm in NEW.files else 0
    m = missing(o, s)
    iinfo[nm] = dict(original=len(o), staging=len(s), new=nn, missing=m)
    inst_ok &= m == 0 and len(s) == len(o) + nn
newtrees = {nm: NEW[nm] for nm in NEW.files if nm in TREES}
tr_ok, trinfo = True, {}
for t in man_o['tiles']:
    f = f"trees_{t['x']}_{t['z']}.bytes"
    o, s = rows(f'{NAM}/Data~/{f}', 6), rows(f'{STG}/Data~/{f}', 6)
    m = missing(o, s)
    trinfo[f] = dict(original=len(o), staging=len(s), missing=m)
    tr_ok &= m == 0
REP['checks']['instances'] = dict(ok=inst_ok, per_mesh=iinfo)
REP['checks']['trees'] = dict(ok=tr_ok, per_tile=trinfo)
FULL = ok_v and tile_ok and inst_ok and tr_ok
REP['path'] = 'full copy' if FULL else 'append'
print('village rows match:', ok_v, '| tiles within 1 cm:', tile_ok, '| instances:', inst_ok, '| trees:', tr_ok, '->', REP['path'])
for f, v in tinfo.items():
    if v['pixels_over_1cm']:
        print('  ', f, v)

# new models may only use materials whose textures the package already ships
have_m = {m['name'] for m in man_o['materials']}
newmat = [m for m in man_s['materials'] if m['name'] not in have_m]
lack = [m['name'] for m in newmat for k in ('albedo', 'normal', 'mask') if m.get(k) and not any(f.startswith(m[k] + '.') for f in os.listdir(f'{NAM}/Textures'))]
REP['new_materials'], REP['materials_without_textures'] = [m['name'] for m in newmat], sorted(set(lack))
if lack:
    json.dump(REP, open(f'{W}/merge_report.json', 'w'), indent=1)
    sys.exit(f'new models need materials whose textures are not in Namche/Textures: {sorted(set(lack))} (nothing written)')

# ---------------------------------------------------------------- 4. write
man = json.loads(json.dumps(man_o))
if not DRY:
    if FULL:
        for f in os.listdir(f'{STG}/Data~'):
            if f.startswith(('tile_', 'trees_')) or f == 'village.csv':
                shutil.copy(f'{STG}/Data~/{f}', f'{NAM}/Data~/{f}')
        for f in os.listdir(f'{STG}/Instances'):
            shutil.copy(f'{STG}/Instances/{f}', f'{NAM}/Instances/{f}')
        man['tiles'] = man_s['tiles']
        final_v = len(vs)
    else:
        open(f'{NAM}/Data~/village.csv', 'w', newline='\n').write('\n'.join(vo + vs[base:]) + '\n')
        final_v = len(vo) + len(vs) - base
        for nm in NEW.files:
            if kind.get(nm) in ('nature',):
                p = f'{NAM}/Instances/{nm}.bytes'
                mix(rows(p, 8), inst(NEW[nm]), sum(map(ord, nm))).astype('<f4').tofile(p)
        cnt = {}
        for t in man['tiles']:
            tx, tz = t['x'], t['z']
            x0, y0 = -H + tx * TS, -H + tz * TS
            add = []
            for k, nm in enumerate(TREES):
                p = newtrees.get(nm, np.zeros((0, 7)))
                i = (np.clip((p[:, 0] + H) // TS, 0, TN - 1) == tx) & (np.clip((p[:, 1] + H) // TS, 0, TN - 1) == tz)
                p = p[i]
                add.append(np.column_stack([np.full(len(p), k), (p[:, 0] - x0) / TS, (p[:, 2] - ZLOW) / ZR, (p[:, 1] - y0) / TS, (-p[:, 5]) % (2 * np.pi), p[:, 6]]))
            add = np.vstack(add).astype('<f4')
            f = f'{NAM}/Data~/trees_{tx}_{tz}.bytes'
            allr = mix(rows(f, 6), add, 1000 + tx * 10 + tz).astype('<f4')
            allr.tofile(f)
            t['trees'] = len(allr)
            cnt[f'{tx}_{tz}'] = len(add)
        REP['new_trees_per_tile'] = cnt
    # models: new FBX and manifest entries
    have = {m['name'] for m in man['models']}
    newm = [m for m in man_s['models'] if m['name'] not in have]
    for m in newm:
        shutil.copy(f"{STG}/Models/{m['name']}.fbx", f"{NAM}/Models/{m['name']}.fbx")
    man['models'] += newm
    man['materials'] += newmat
    man['villageCount'] = final_v
    man['villageBase'] = len(vo)
    json.dump(man, open(f'{NAM}/Data~/manifest.json', 'w'), indent=1)
    shutil.copy(f'{W}/w/landmarks.json', f'{NAM}/Data~/landmarks.json')
    REP['new_models'] = [m['name'] for m in newm]
    REP['villageCount'], REP['villageBase'] = final_v, len(vo)
    # read back what Unity will read
    assert len(open(f'{NAM}/Data~/village.csv').read().split('\n')) - 1 == man['villageCount']
    assert open(f'{NAM}/Data~/village.csv').read().split('\n')[:len(vo)] == vo
    for t in man['tiles']:
        assert os.path.getsize(f"{NAM}/Data~/trees_{t['x']}_{t['z']}.bytes") == t['trees'] * 24
    print('merged:', len(newm), 'new models,', final_v - len(vo), 'new village rows, villageCount', final_v, 'villageBase', len(vo))
json.dump(REP, open(f'{W}/merge_report.json', 'w'), indent=1)
print('report:', f'{W}/merge_report.json')
