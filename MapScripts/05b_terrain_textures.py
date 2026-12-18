"""Colour-match the nine landscape layers (4K for Unreal, 2K for the Blender previews) and remove the sun from the sky image."""
import sys, os, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
W = sys.argv[-1]
PT, TX = f'{W}/ph/textures', f'{W}/tex'


def rd(p):
    b = oiio.ImageBuf(p)
    a = b.get_pixels(oiio.FLOAT)
    assert a.size, p
    return a


def jpg(p, a, q=93):
    a = np.ascontiguousarray(np.clip(a, 0, 1).astype('f4'))
    sp = oiio.ImageSpec(a.shape[1], a.shape[0], a.shape[2], 'uint8')
    sp.attribute('CompressionQuality', q)
    o = oiio.ImageOutput.create(p)
    assert o.open(p, sp)
    o.write_image(a)
    o.close()


def half(a):
    return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4


# layer: source, saturation, tint, target mean brightness (display-referred)
L = {'snow': ('snow_02', .5, (.97, .99, 1.03), .90), 'rock': ('rock_face_03', .22, (.97, .99, 1.03), .41), 'scree': ('gray_rocks', .45, (1, .99, .97), .43),
     'grass': ('leafy_grass', .85, (.95, 1.06, .72), .34), 'drygrass': ('withered_grass', .62, (1.03, 1.0, .80), .43), 'forest': ('forest_ground_04', .85, (.95, 1.0, .85), .28),
     'autumn': ('forest_leaves_02', 1.05, (1.1, .96, .72), .37), 'riverbed': ('ganges_river_pebbles', .45, (1, 1, 1), .46), 'path': ('rocky_trail', .7, (1.02, 1, .95), .48)}
for n, (s, sat, tint, mean) in L.items():
    d = rd(f'{PT}/{s}/{s}_Diffuse.jpg')[..., :3]
    l = (d @ np.array([.3, .59, .11], 'f4'))[..., None]
    d = (l + (d - l) * sat) * np.array(tint, 'f4')
    d *= mean / d.mean()
    if n == 'snow':
        d = .90 + (d - .90) * .5
    jpg(f'{TX}/T_L_{n}_D.jpg', d)
    jpg(f'{TX}/T_L_{n}_D_2k.jpg', half(d))
    shutil.copy(f'{PT}/{s}/{s}_nor_gl.jpg', f'{TX}/T_L_{n}_N.jpg')
    a = rd(f'{PT}/{s}/{s}_arm.jpg')[..., :3].copy()
    e = rd(f'{PT}/{s}/{s}_Displacement.jpg')[..., :1]
    e = np.clip((e - np.percentile(e, 1)) / (np.percentile(e, 99) - np.percentile(e, 1)), 0, 1)
    if a.shape[:2] != e.shape[:2]:
        print('size mismatch', n, a.shape, e.shape)
    a[..., 2:] = e                                        # pack: R=AO, G=roughness, B=height (none of the layers is metallic)
    jpg(f'{TX}/T_L_{n}_ORH.jpg', a)
    jpg(f'{TX}/T_L_{n}_H_2k.jpg', half(e))
    print(n, d.mean((0, 1)).round(2))
k = rd(f'{W}/ph/hdri/kloofendal_48d_partly_cloudy_puresky.hdr')[..., :3]
i = np.unravel_index(k.sum(-1).argmax(), k.shape[:2])
print('sky', k.shape, 'sun pixel', i, 'peak', k.max(), 'median', np.median(k, (0, 1)))
k = np.minimum(k, 2.2)
hh = k.shape[0]
k[hh // 2:] = k[hh // 2 - 6:hh // 2 - 2].mean((0, 1)) * .55      # ground half: dim horizon colour, the terrain covers it anyway
o = oiio.ImageOutput.create(f'{TX}/sky_nosun.exr')
o.open(f'{TX}/sky_nosun.exr', oiio.ImageSpec(k.shape[1], k.shape[0], 3, 'half'))
o.write_image(np.ascontiguousarray(k))
o.close()
