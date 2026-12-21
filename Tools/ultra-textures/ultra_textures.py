"""Ultra textures for Everest Camp: downloads the 8K and 4K versions of the CC0 Poly Haven scans the map is made from, plus scanned
props, and writes them into a Unity project in the colours the map already uses.

    python ultra_textures.py get   <cache folder>                          download (about 6 GB, checked by MD5; safe to run again)
    python ultra_textures.py make  <cache folder> <project>/Assets/Namche  write the textures and props

Needs Python 3 with numpy and Pillow. The files are too big for Git, so every PC that builds the full game runs this once."""
import hashlib, json, os, shutil, sys, time, urllib.request
from concurrent.futures import ThreadPoolExecutor

UA = {'User-Agent': 'game-asset-script/1.0'}
CAP = 7.5e9

# game texture -> (scan, part of the scan, size). Same scan, same UVs: only sharper.
TILES = {'StoneWall': 'stacked_stone_wall', 'StoneBlock': 'stone_wall_04', 'Plaster': 'white_rough_plaster', 'PlasterMaroon': 'white_rough_plaster',
         'PlasterBlack': 'white_rough_plaster', 'Slate': 'roof_slates_03', 'MetalRust': 'rusty_corrugated_iron', 'MetalBlue': 'rusty_corrugated_iron',
         'MetalGreen': 'rusty_corrugated_iron', 'DarkWood': 'dark_wooden_planks', 'Wood': 'weathered_planks', 'BlueWood': 'blue_painted_planks',
         'RedWood': 'weathered_planks', 'Boulder': 'boulder_01', 'BoulderFlat': 'namaqualand_boulder_05', 'MossRock': 'rock_moss_set_01',
         'SmallRock': 'rock_moss_set_02', 'CliffWall': 'namaqualand_cliff_02', 'CliffFace': 'mountainside', 'RockSlab': 'rock_face_01',
         'Stump': 'tree_stump_01', 'FallenLog': 'dead_tree_trunk_02'}
PARTS = {'Fir_Bark': ('fir_tree_01', 'bark_'), 'Fir_Trunk_A': ('fir_tree_01', 'trunk_a_'), 'Fir_Trunk_B': ('fir_tree_01', 'trunk_b_'),
         'Fir_Trunk_C': ('fir_tree_01', 'trunk_c_'), 'Sapling_Bark': ('fir_sapling', 'branches_')}
LEAVES = {'Fir_Twig': ('fir_tree_01', 'twig_'), 'Larch_Twig': ('fir_tree_01', 'twig_'), 'Sapling_Twig': ('fir_sapling', 'twigs_'), 'Grass': ('grass_medium_01', ''),
          'GrassDry': ('grass_medium_01', 'dry_'), 'Fern': ('fern_02', ''), 'DaisyYellow': ('flower_ursinia', ''), 'FlowerWhite': ('flower_heliophila', ''),
          'Dandelion': ('dandelion_01', ''), 'Shrub': ('shrub_02', ''), 'ShrubLeafy': ('shrub_04', '')}
GROUND = {'snow': 'snow_02', 'rock': 'rock_face_03', 'scree': 'gray_rocks', 'grass': 'leafy_grass', 'drygrass': 'withered_grass', 'forest': 'forest_ground_04',
          'autumn': 'forest_leaves_02', 'riverbed': 'ganges_river_pebbles', 'path': 'rocky_trail'}
# new surfaces: runway, apron, trails, house walls, cloth
NEW = {'Asphalt': 'asphalt_04', 'Apron': 'hangar_concrete_floor', 'Flagstone': 'stone_pathway', 'TinNew': 'corrugated_iron_02', 'Rubble': 'rustic_stone_wall',
       'PlasterStone': 'plastered_stone_wall', 'PlasterWorn': 'worn_plaster_wall', 'Denim': 'denim_fabric_04', 'Leather': 'brown_leather'}
PROPS = ['modular_electricity_poles', 'modular_chainlink_fence', 'hand_truck', 'old_tyre', 'metal_jerrycan', 'metal_jerrycan_green', 'wooden_crate_01', 'wooden_crate_02',
         'plastic_crate_01', 'vintage_suitcase', 'wicker_basket_01', 'wicker_basket_02', 'Barrel_01', 'Barrel_02', 'barrel_03', 'street_lamp_01', 'concrete_road_barrier',
         'plastic_monobloc_chair_01', 'wooden_ladder', 'portable_generator', 'propane_tank', 'cement_bag', 'namaqualand_boulder_02', 'namaqualand_boulder_03',
         'namaqualand_rocks_01', 'pine_roots', 'flood_lights', 'wooden_bucket_01', 'plastic_jerrycan', 'brass_pot_01', 'painted_wooden_bench', 'dry_branches_medium_01']


def api(i):
    for k in range(6):
        try:
            with urllib.request.urlopen(urllib.request.Request('https://api.polyhaven.com/files/' + i, headers=UA), timeout=40) as r:
                return json.load(r)
        except Exception:
            if k == 5:
                raise
            time.sleep(1 + 2 * k)


def pick(d, *res):
    """The sharpest of the wanted sizes this map comes in, as jpg if there is one."""
    for r in res:
        for k in ('jpg', 'png'):
            if r in d and k in d[r]:
                return d[r][k]
    return None


def plan():
    jobs, names = {}, sorted(set(TILES.values()) | set(GROUND.values()) | set(NEW.values()) | {a for a, _ in list(PARTS.values()) + list(LEAVES.values())} | set(PROPS))
    F = dict(zip(names, ThreadPoolExecutor(8).map(api, names)))

    def add(path, e):
        if e:
            jobs[path] = (e['url'], e['size'], e['md5'])
        else:
            print('no file for', path)
    for t in set(TILES.values()) | set(NEW.values()):
        for m, res in (('Diffuse', ('8k', '4k')), ('nor_gl', ('8k', '4k')), ('arm', ('4k', '2k'))):
            add(f'{t}/{m}.jpg', pick(F[t][m], *res))
    for a, p in PARTS.values():
        for m in ('diff', 'nor_gl', 'arm'):
            add(f'{a}/{p}{m}.jpg', pick(F[a][p + m], '4k', '2k'))
    for n, (a, p) in LEAVES.items():
        plain = p in ('', 'dry_')
        for m in ('Diffuse', 'nor_gl', 'arm', 'Alpha') if plain else ('diff', 'nor_gl', 'arm', 'alpha'):
            k = m if plain else p + m
            add(f'{a}/{k}.{"png" if m.lower() == "alpha" else "jpg"}', (F[a][k].get('4k') or F[a][k].get('2k')).get('png') if m.lower() == 'alpha' else pick(F[a][k], '4k', '2k'))
        if p == 'dry_':
            add(f'{a}/dry_diff.jpg', pick(F[a]['dry_diff'], '4k', '2k'))
    for t in GROUND.values():
        for m in ('Diffuse', 'nor_gl', 'Displacement'):
            add(f'{t}/{m}_4k.jpg', pick(F[t][m], '4k'))
    for p in PROPS:
        f = F[p].get('fbx', {})
        size = lambda q: sum(v['size'] for v in f[q]['fbx'].get('include', {}).values()) + f[q]['fbx']['size'] if q in f else 9e9
        q = '4k' if size('4k') < 1.3e8 else '2k'
        if q not in f:
            print('no fbx', p)
            continue
        add(f'props/{p}/{p}.fbx', f[q]['fbx'])
        for k, v in F[p].items():                                          # the pictures as jpg; the FBX pack has half of them as EXR
            m = {'diffuse': 'diff'}.get(k.lower(), k.lower())
            if m.endswith(('diff', 'nor_gl', 'arm')):
                add(f'props/{p}/textures/{p}_{m}.jpg', pick(v, q, '2k', '1k'))
            elif m.endswith('alpha') and (q in v or '2k' in v):
                add(f'props/{p}/textures/{p}_{m}.png', (v.get(q) or v['2k']).get('png'))
    return jobs


def get(cache):
    jobs = plan()
    total = sum(j[1] for j in jobs.values())
    print(len(jobs), 'files,', round(total / 1e6), 'MB', flush=True)
    assert total < CAP, 'more than the download limit'
    done, t0 = [0], time.time()

    def one(j):
        path, (url, size, md5) = j
        p, err = os.path.join(cache, path), None
        os.makedirs(os.path.dirname(p), exist_ok=True)

        def ok():
            if not os.path.exists(p) or os.path.getsize(p) != size:
                return False
            with open(p, 'rb') as i:
                return hashlib.file_digest(i, 'md5').hexdigest() == md5
        for _ in range(6):
            if ok():
                done[0] += size
                print('%3d%%  %4d s  %s' % (100 * done[0] / total, time.time() - t0, path), flush=True)
                return None
            try:
                with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=180) as r, open(p, 'wb') as o:
                    shutil.copyfileobj(r, o, 1 << 20)
            except Exception as e:
                err = e
        return None if ok() else f'{path}: {err}'
    bad = [b for b in ThreadPoolExecutor(6).map(one, sorted(jobs.items())) if b]
    print('failed:', bad)
    return not bad


# ------------------------------------------------------------------ colours
def make(cache, out):
    import numpy as np
    from PIL import Image, ImageFilter
    Image.MAX_IMAGE_PIXELS = None
    here = os.path.dirname(os.path.abspath(__file__))
    old = os.path.join(here, '..', '..', 'Namche')                       # the 2K textures of the repo set the look
    T = os.path.join(out, 'Textures')

    def load(p, mode='RGB'):
        return Image.open(os.path.join(cache, p)).convert(mode)

    def match(hi, ref, w=None):
        """hi in the colours of ref, which was made from the same scan: a colour matrix, then what the matrix misses as a soft layer."""
        s = min(1024, ref.size[0])
        a = np.asarray(hi.resize((s, s), Image.BOX), 'f4').reshape(-1, 3)
        b = np.asarray(ref.resize((s, s), Image.BOX), 'f4').reshape(-1, 3)
        k = np.ones(len(a), bool) if w is None else np.asarray(w.resize((s, s), Image.BOX)).ravel() > 150
        A = np.column_stack([a, np.ones(len(a), 'f4')])
        M = np.linalg.lstsq(A[k], b[k], rcond=None)[0].astype('f4')
        res = b - A @ M
        res[~k] = 0
        err, had = float(np.abs(res[k]).mean()), float(np.abs(b[k] - b[k].mean(0)).mean())
        soft = Image.fromarray(np.clip(res.reshape(s, s, 3) + 128, 0, 255).astype('u1')).resize((256, 256), Image.BOX).resize(hi.size, Image.BICUBIC)
        H, R = np.asarray(hi), np.asarray(soft)
        o = np.empty_like(H)
        for y in range(0, H.shape[0], 512):                              # in strips: an 8K picture as floats would need 800 MB
            h = H[y:y + 512].astype('f4')
            o[y:y + 512] = np.clip(h @ M[:3] + M[3] + R[y:y + 512].astype('f4') - 128, 0, 255)
        return Image.fromarray(o), err, had

    def mask(arm, dst, size=4096):
        """Unity mask: R metallic, G ambient occlusion, B half, A smoothness."""
        r = load(arm)
        if r.size[0] > size:
            r = r.resize((size, size), Image.BOX)
        ao, rough, metal = r.split()
        Image.merge('RGBA', (metal, ao, Image.new('L', r.size, 128), rough.point([255 - i for i in range(256)]))).save(dst, compress_level=1)

    def reference(name):
        for e in ('.jpg', '.png'):
            p = os.path.join(old, 'Textures', name + e)
            if os.path.exists(p):
                return Image.open(p)
        raise FileNotFoundError(name)

    def fresh(*names):                                                    # already made by an earlier run
        return all(os.path.exists(os.path.join(T, n)) and os.path.exists(os.path.join(T, n) + '.ultra') for n in names)

    def mark(*names):
        for n in names:
            open(os.path.join(T, n) + '.ultra', 'w').close()
    os.makedirs(T, exist_ok=True)
    stamp = os.path.join(cache, 'made.json')
    made = json.load(open(stamp)) if os.path.exists(stamp) else {}

    def step(name, fn):
        if made.get(name) == out:
            return
        t = time.time()
        fn()
        made[name] = out
        json.dump(made, open(stamp, 'w'))
        print('%-16s %5.1f s' % (name, time.time() - t), flush=True)

    def opaque(n, d, nor, arm):
        hi, ref = load(d), reference(f'T_{n}_D').convert('RGB')
        im, err, had = match(hi, ref)
        if err > had * 0.6:                                                # painted by hand over the scan: keep the paint, add the scan's fine grain
            lum = hi.convert('L')
            soft, up, k = lum.filter(ImageFilter.BoxBlur(14)), ref.resize(hi.size, Image.LANCZOS), 0.3 if 'Plaster' in n else 0.55
            a, b, c = np.asarray(up), np.asarray(lum), np.asarray(soft)
            o = np.empty_like(a)
            for y in range(0, a.shape[0], 512):
                g = np.clip((b[y:y + 512].astype('f4') - c[y:y + 512]) * k, -34, 34)[..., None]
                o[y:y + 512] = np.clip(a[y:y + 512] * (1 + g / 110), 0, 255)
            im = Image.fromarray(o)
        print('  %s %s  colour error %.1f of %.1f' % (n, im.size, err, had))
        im.save(os.path.join(T, f'T_{n}_D.jpg'), quality=93, subsampling=0)
        shutil.copy(os.path.join(cache, nor), os.path.join(T, f'T_{n}_N.jpg'))
        mask(arm, os.path.join(T, f'T_{n}_Mask.png'))
    for n, s in TILES.items():
        step(n, lambda: opaque(n, f'{s}/Diffuse.jpg', f'{s}/nor_gl.jpg', f'{s}/arm.jpg'))
    for n, (a, p) in PARTS.items():
        step(n, lambda: opaque(n, f'{a}/{p}diff.jpg', f'{a}/{p}nor_gl.jpg', f'{a}/{p}arm.jpg'))

    def leaf(n, a, p):
        plain = p in ('', 'dry_')
        g = (lambda m: f'{a}/{m}') if plain else (lambda m: f'{a}/{p}{m.lower()}')
        d = load(f'{a}/dry_diff.jpg' if p == 'dry_' else g('Diffuse.jpg') if plain else f'{a}/{p}diff.jpg')
        al = load(g('Alpha.png') if plain else f'{a}/{p}alpha.png', 'L')
        if al.size != d.size:
            al = al.resize(d.size, Image.LANCZOS)
        ref = reference(f'T_{n}_D').convert('RGBA')
        if n == 'Larch_Twig':
            fir = np.asarray(Image.open(os.path.join(T, 'T_Fir_Twig_D.png')).convert('RGB'), 'f4') / 255
            lum = fir @ np.array([.3, .6, .1], 'f4')
            lum /= np.percentile(lum[np.asarray(al)[:lum.shape[0], :lum.shape[1]] > 128], 75)
            gold = np.clip(lum[..., None] ** .9 * np.array([.93, .70, .24], 'f4'), 0, 1)
            fir = np.where((fir[..., 1] >= fir[..., 0] * .86)[..., None], gold, fir)
            im, err, had = Image.fromarray((fir * 255).astype('u1')), 0, 0
        else:
            im, err, had = match(d, ref.convert('RGB'), al)
        print('  %s %s  colour error %.1f of %.1f' % (n, im.size, err, had))
        im.putalpha(al)
        im.save(os.path.join(T, f'T_{n}_D.png'), compress_level=1)
        shutil.copy(os.path.join(cache, f'{a}/nor_gl.jpg' if plain else f'{a}/{p}nor_gl.jpg'), os.path.join(T, f'T_{n}_N.jpg'))
        mask(f'{a}/arm.jpg' if plain else f'{a}/{p}arm.jpg', os.path.join(T, f'T_{n}_Mask.png'), 2048)
    for n, (a, p) in LEAVES.items():
        step(n, lambda: leaf(n, a, p))

    def new(n, s):
        shutil.copy(os.path.join(cache, f'{s}/Diffuse.jpg'), os.path.join(T, f'T_{n}_D.jpg'))
        shutil.copy(os.path.join(cache, f'{s}/nor_gl.jpg'), os.path.join(T, f'T_{n}_N.jpg'))
        mask(f'{s}/arm.jpg', os.path.join(T, f'T_{n}_Mask.png'))
    for n, s in NEW.items():
        step('new ' + n, lambda: new(n, s))

    # two ground scans are also used on meshes: the skin of loose boulders, and trodden earth
    def skin(n, t):
        for m, e in (('Diffuse', 'D'), ('nor_gl', 'N')):
            shutil.copy(os.path.join(cache, f'{t}/{m}_4k.jpg'), os.path.join(T, f'T_{n}_{e}.jpg'))

    # the ground: one 4K picture for each kind, with the height in the blue of the normal map
    G = os.path.join(out, 'Ground', 'Ultra')
    os.makedirs(G, exist_ok=True)
    nearD, nearN = None, None

    def ground(i, k, s):
        D, N = Image.open(os.path.join(old, 'Ground', 'Near_D.jpg')).convert('RGB'), Image.open(os.path.join(old, 'Ground', 'Near_N.jpg')).convert('RGB')
        box = (i % 3 * 2048, i // 3 * 2048, i % 3 * 2048 + 2048, i // 3 * 2048 + 2048)
        im, err, had = match(load(f'{s}/Diffuse_4k.jpg'), D.crop(box))
        nor, hgt = load(f'{s}/nor_gl_4k.jpg'), load(f'{s}/Displacement_4k.jpg', 'L').resize((4096, 4096), Image.BICUBIC)
        r = N.crop(box)
        red = [np.corrcoef(np.asarray(nor.resize((512, 512), Image.BOX), 'f4')[..., c].ravel(), np.asarray(r.resize((512, 512), Image.BOX), 'f4')[..., c].ravel())[0, 1] for c in (0, 1)]
        h, ref = np.asarray(hgt, 'f4'), np.asarray(r.split()[2], 'f4')
        lo, hi, rlo, rhi = np.percentile(h[::4, ::4], 2), np.percentile(h[::4, ::4], 98), np.percentile(ref[::4, ::4], 2), np.percentile(ref[::4, ::4], 98)
        h = np.clip((h - lo) / max(hi - lo, 1) * (rhi - rlo) + rlo, 0, 255).astype('u1')
        print('  %s colour error %.1f of %.1f, normal match %.2f %.2f' % (k, err, had, *red))
        im.save(os.path.join(G, k + '_D.jpg'), quality=94, subsampling=0)
        a, b, _ = nor.split()
        Image.merge('RGB', (a, b, Image.fromarray(h))).save(os.path.join(G, k + '_N.jpg'), quality=95, subsampling=0)
    for i, (k, s) in enumerate(GROUND.items()):
        step('ground ' + k, lambda: ground(i, k, s))

    # in the map's own grey, not the brown of the scan
    def graded(n, k):
        shutil.copy(os.path.join(G, k + '_D.jpg'), os.path.join(T, f'T_{n}_D.jpg'))
    step('new RockSkin', lambda: (skin('RockSkin', 'rock_face_03'), graded('RockSkin', 'rock')))
    step('new Trail', lambda: (skin('Trail', 'rocky_trail'), graded('Trail', 'path')))

    # props keep their own files; the packed ao/roughness/metal picture becomes a Unity mask
    def prop(p):
        src, dst = os.path.join(cache, 'props', p), os.path.join(out, 'Props', p)
        for r, _, fs in os.walk(src):
            to = os.path.join(dst, os.path.relpath(r, src))
            os.makedirs(to, exist_ok=True)
            for f in fs:
                if f.endswith('_arm.jpg'):
                    mask(os.path.relpath(os.path.join(r, f), cache), os.path.join(to, os.path.splitext(f.replace('_arm.', '_mask.'))[0] + '.png'))
                elif f.endswith('.exr'):
                    print('  skipped', f)
                else:
                    shutil.copy(os.path.join(r, f), to)
    for p in PROPS:
        if os.path.isdir(os.path.join(cache, 'props', p)):
            step('prop ' + p, lambda: prop(p))
    print('done')


if __name__ == '__main__':
    if len(sys.argv) >= 3 and sys.argv[1] == 'get':
        sys.exit(0 if get(sys.argv[2]) else 1)
    elif len(sys.argv) >= 4 and sys.argv[1] == 'make':
        make(sys.argv[2], sys.argv[3])
    else:
        print(__doc__)
