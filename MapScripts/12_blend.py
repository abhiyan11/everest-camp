"""Light overview scene for Blender: whole map (12 m grid, baked colours), full village, 1 in 5 trees as billboards, water, cameras."""
import bpy, sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from shots import SHOTS
from mathutils import Vector
W = sys.argv[-1]
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
h = np.load(f'{W}/w/h3.npy', mmap_mode='r')
M = np.load(f'{W}/w/masks.npy', mmap_mode='r')
LAY = json.load(open(f'{W}/w/layout.json'))


def coll(n):
    c = bpy.data.collections.new(n)
    sc.collection.children.link(c)
    return c


# baked ground colour
m = np.array(M[::2, ::2]).astype('f4') / 255
pal = np.array([oiio.ImageBuf(f'{W}/tex/T_L_{n}_D_2k.jpg').get_pixels(oiio.FLOAT)[::16, ::16, :3].mean((0, 1)) for n in LAY['masks']], 'f4')
c = m @ pal
del m
yy, xx = np.mgrid[0:c.shape[0], 0:c.shape[1]].astype('f4')
c *= (1 + .28 * fbm(xx / 14, yy / 14, 5, 3))[..., None]
os.makedirs(f'{ROOT}/UE5/Textures', exist_ok=True)
wimg(f'{ROOT}/previews/ground_colour.png', np.clip(c, 0, 1).astype('f4'))
del c, xx, yy
n = 1355
g = np.linspace(-H, H, n)
X, Y = np.meshgrid(g, g[::-1])
Z = at(h, X, Y)
me = bpy.data.meshes.new('Terrain')
i = np.arange(n * n).reshape(n, n)
q = np.stack([i[1:, :-1], i[1:, 1:], i[:-1, 1:], i[:-1, :-1]], -1).reshape(-1, 4)
me.vertices.add(n * n)
me.vertices.foreach_set('co', np.stack([X, Y, Z], -1).astype('f4').ravel())
me.loops.add(q.size)
me.loops.foreach_set('vertex_index', q.astype('i4').ravel())
me.polygons.add(len(q))
me.polygons.foreach_set('loop_start', np.arange(0, q.size, 4, dtype='i4'))
me.polygons.foreach_set('use_smooth', np.ones(len(q), bool))
uv = np.stack([(X + H) / (2 * H), (Y + H) / (2 * H)], -1).reshape(-1, 2)
me.uv_layers.new(name='UVMap').data.foreach_set('uv', uv[q.ravel()].astype('f4').ravel())
me.update(calc_edges=True)
mt = bpy.data.materials.new('M_Terrain')
mt.use_nodes = True
N = mt.node_tree.nodes
b = next(x for x in N if x.type == 'BSDF_PRINCIPLED')
t = N.new('ShaderNodeTexImage')
t.image = bpy.data.images.load(f'{ROOT}/previews/ground_colour.png')
mt.node_tree.links.new(t.outputs[0], b.inputs['Base Color'])
b.inputs['Roughness'].default_value = .9
me.materials.append(mt)
coll('Terrain').objects.link(bpy.data.objects.new('Terrain', me))

cw = coll('Water')
with bpy.data.libraries.load(f'{W}/w/lib_water.blend') as (a, b_):
    b_.objects = a.objects
for o in b_.objects:
    cw.objects.link(o)
wm = b_.objects[0].data.materials[0]
wm.use_nodes = True
p = next(x for x in wm.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
p.inputs['Base Color'].default_value = (.02, .17, .17, 1)
p.inputs['Roughness'].default_value = .08

PL = np.load(f'{W}/w/place.npz')
VIL = json.load(open(f'{W}/w/lib_village.json'))
lib = {}
with bpy.data.libraries.load(f'{W}/w/lib_village.blend') as (a, b_):
    b_.objects = [o for o in a.objects if o.startswith('SM_') and o.endswith('_LOD0')]
lib.update({o.name[:-5]: o for o in b_.objects})
TREES = [f'SM_{s}_{v}' for s in ('Fir', 'Larch') for v in 'ABC']
with bpy.data.libraries.load(f'{W}/w/lib_nature.blend') as (a, b_):
    b_.objects = [f'{t}_LOD3' for t in TREES]
lib.update({o.name[:-5]: o for o in b_.objects})
cv, ct = coll('Village'), coll('Trees (1 in 5)')
for nm in VIL:
    if nm in PL.files:
        for k, r in enumerate(PL[nm]):
            o = bpy.data.objects.new(f'{nm[3:]}_{k + 1:03d}', lib[nm].data)
            o.location, o.rotation_euler, o.scale = r[:3], r[3:6], [r[6]] * 3
            cv.objects.link(o)
for nm in TREES:
    r = PL[nm][::5]
    pm = bpy.data.meshes.new(f'pts_{nm}')
    pm.vertices.add(len(r))
    pm.vertices.foreach_set('co', r[:, :3].astype('f4').ravel())
    pm.attributes.new('rz', 'FLOAT', 'POINT').data.foreach_set('value', r[:, 5].astype('f4'))
    pm.attributes.new('scl', 'FLOAT', 'POINT').data.foreach_set('value', r[:, 6].astype('f4'))
    o = bpy.data.objects.new(f'Forest_{nm[3:]}', pm)
    ct.objects.link(o)
    ng = bpy.data.node_groups.new(o.name, 'GeometryNodeTree')
    ng.interface.new_socket('Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
    ng.interface.new_socket('Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
    G, L = ng.nodes, ng.links
    gi, go, ip, oi = G.new('NodeGroupInput'), G.new('NodeGroupOutput'), G.new('GeometryNodeInstanceOnPoints'), G.new('GeometryNodeObjectInfo')
    oi.inputs['Object'].default_value = lib[nm]
    oi.inputs['As Instance'].default_value = True
    cx = G.new('ShaderNodeCombineXYZ')
    e = G.new('FunctionNodeEulerToRotation')
    for attr, dst in (('rz', cx.inputs[2]), ('scl', ip.inputs['Scale'])):
        a = G.new('GeometryNodeInputNamedAttribute')
        a.data_type = 'FLOAT'
        a.inputs['Name'].default_value = attr
        L.new(next(s for s in a.outputs if s.enabled and s.name == 'Attribute'), dst)
    L.new(cx.outputs[0], e.inputs[0])
    L.new(e.outputs[0], ip.inputs['Rotation'])
    L.new(gi.outputs[0], ip.inputs['Points'])
    L.new(oi.outputs['Geometry'], ip.inputs['Instance'])
    L.new(ip.outputs[0], go.inputs[0])
    o.modifiers.new('trees', 'NODES').node_group = ng
cc = coll('Cameras and light')
for k, s in SHOTS.items():
    ex, ey, ez = s['eye']
    ez = float(at(h, ex, ey)) + ez if ez < 1000 else ez
    cd = bpy.data.cameras.new(k)
    cd.lens, cd.clip_start, cd.clip_end = s['lens'], .5, 40000
    o = bpy.data.objects.new('Cam_' + k, cd)
    o.location = (ex, ey, ez)
    a, e = math.radians(90 - s['look'][0]), math.radians(s['look'][1])
    o.rotation_euler = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))).to_track_quat('-Z', 'Y').to_euler()
    cc.objects.link(o)
sc.camera = bpy.data.objects['Cam_village']
sn = bpy.data.lights.new('Sun', 'SUN')
sn.energy, sn.color = 4., (1, .9, .78)
o = bpy.data.objects.new('Sun', sn)
a, e = math.radians(90 - 228), math.radians(30)
o.rotation_euler = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))).to_track_quat('Z', 'Y').to_euler()
cc.objects.link(o)
w = bpy.data.worlds.new('World')
w.use_nodes = True
next(x for x in w.node_tree.nodes if x.type == 'BACKGROUND').inputs[0].default_value = (.35, .5, .75, 1)
sc.world = w
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = 1600, 900
# textures point at the Unreal package, so nothing is stored twice
bpy.data.orphans_purge(do_recursive=True)
out = f'{ROOT}/Namche_overview.blend'
for im in bpy.data.images:
    if im.filepath:
        f = os.path.basename(bpy.path.abspath(im.filepath))
        p = f'{ROOT}/previews/{f}' if f == 'ground_colour.png' else f'{ROOT}/UE5/Textures/{f}'
        assert os.path.exists(p), f
        im.filepath = p
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
bpy.ops.file.make_paths_relative()
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
print('blend', os.path.getsize(out) // 1000000, 'MB', len(bpy.data.objects), 'objects', {i.filepath[:14] for i in bpy.data.images if i.filepath})
if '--test' in sys.argv:
    sc.render.resolution_percentage = 50
    sc.render.filepath = f'{W}/w/blend_test.png'
    bpy.ops.render.render(write_still=True)
