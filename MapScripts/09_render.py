"""Render one named view in Cycles to a multilayer EXR. usage: -- shot width samples W"""
import bpy, sys, os, json, math, time, shutil, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from shots import SHOTS
from mathutils import Vector
SHOT, RW, SPP, W = sys.argv[-4], int(sys.argv[-3]), int(sys.argv[-2]), sys.argv[-1]
C = SHOTS[SHOT]
T0 = time.time()


def log(*a):
    print('%4ds' % (time.time() - T0), *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
h = np.load(f'{W}/w/h3.npy', mmap_mode='r')
M = np.load(f'{W}/w/masks.npy', mmap_mode='r')
LAYERS = json.load(open(f'{W}/w/layout.json'))['masks']
ex, ey, ez = C['eye']
eye = np.array([ex, ey, (float(at(h, ex, ey)) + ez) if ez < 1000 else ez])
t_, p_ = math.radians(90 - C['look'][0]), math.radians(C['look'][1])
tgt = eye + 1000 * np.array([math.cos(t_) * math.cos(p_), math.sin(t_) * math.cos(p_), math.sin(p_)])
cd = bpy.data.cameras.new('cam')
cd.lens = C.get('lens', 30)
cd.clip_start, cd.clip_end = .1, 40000
cam = bpy.data.objects.new('cam', cd)
cam.location = eye
cam.rotation_euler = Vector(tgt - eye).to_track_quat('-Z', 'Y').to_euler()
sc.collection.objects.link(cam)
sc.camera = cam
bpy.context.view_layer.update()          # otherwise matrix_world is still the identity when it is saved below
if C.get('dof'):
    cd.dof.use_dof = True
    cd.dof.focus_distance, cd.dof.aperture_fstop = C['dof']
RH = int(round(RW * 9 / 16))
hf = math.atan(18 / cd.lens)
az = math.atan2(tgt[1] - eye[1], tgt[0] - eye[0])
log('eye', eye.round(1), 'target', tgt.round(1))

# ---------------------------------------------------------------- terrain: fine near the camera, coarse far away
NA, NR = (1000, 1700) if RW > 1000 else (600, 1000)
pitch = math.asin((tgt[2] - eye[2]) / np.linalg.norm(tgt - eye))
spread = min(math.pi * .48, math.atan(math.tan(hf) / max(.35, math.cos(abs(pitch) + hf * .56))) * 1.12)
an = az + np.linspace(spread, -spread, NA)
r = .5 * (15500 / .5) ** (np.linspace(0, 1, NR))
R, A = np.meshgrid(r, an, indexing='ij')
x, y = eye[0] + R * np.cos(A), eye[1] + R * np.sin(A)
inside = (abs(x) < H) & (abs(y) < H)
x, y = np.clip(x, -H, H), np.clip(y, -H, H)
z = at(h, x, y).astype('f4')
w = at(M, x, y).astype('f4') / 255
nr = R < 600
xs, ys = x[nr], y[nr]
amp = w[nr] @ np.array([.10, .55, .22, .07, .07, .10, .10, .14, .04], 'f4')
z[nr] += (amp * (fbm(xs / 2.6, ys / 2.6, 4, 81) + .8 * fbm(xs / .7, ys / .7, 3, 82) * .35) * ss(600, 250, R[nr])).astype('f4')


def grid(name, V, ok, weights):
    nr_, na_ = ok.shape
    i = np.arange(nr_ * na_).reshape(nr_, na_)
    q = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1)
    k = ok[:-1, :-1] & ok[:-1, 1:] & ok[1:, 1:] & ok[1:, :-1]
    q = q[k]
    me = bpy.data.meshes.new(name)
    me.vertices.add(nr_ * na_)
    me.vertices.foreach_set('co', V.reshape(-1, 3).astype('f4').ravel())
    me.loops.add(q.size)
    me.loops.foreach_set('vertex_index', q[:, ::-1].astype('i4').ravel())
    me.polygons.add(len(q))
    me.polygons.foreach_set('loop_start', np.arange(0, q.size, 4, dtype='i4'))
    me.polygons.foreach_set('use_smooth', np.ones(len(q), bool))
    for j in range(3):
        a = me.attributes.new(f'W{j}', 'FLOAT_COLOR', 'POINT')
        c = weights[..., j * 3:j * 3 + 3].reshape(-1, 3)
        a.data.foreach_set('color', np.column_stack([c, np.ones(len(c), 'f4')]).astype('f4').ravel())
    me.update(calc_edges=True)
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o


ter = grid('Terrain', np.stack([x, y, z], -1), inside, w)
if ter.data.polygons[len(ter.data.polygons) // 2].normal.z < 0:
    ter.data.flip_normals()
del x, y, z, w, R, A, inside
# coarse rest of the map, only there to cast shadows and bounce light
g = np.array(h[::16, ::16]) - 8
n = g.shape[0]
X, Y = np.meshgrid(np.linspace(-H, H, n), np.linspace(H, -H, n))
da = np.abs((np.arctan2(Y - eye[1], X - eye[0]) - az + np.pi) % (2 * np.pi) - np.pi)
out = (da > spread + .02) & (np.hypot(X - eye[0], Y - eye[1]) > 60)
far = grid('TerrainFar', np.stack([X, Y, g], -1), out, np.array(M[::16, ::16]).astype('f4') / 255)
far.visible_camera = False
log('terrain', len(ter.data.polygons), len(far.data.polygons))

TILE = dict(snow=7, rock=8, scree=4.5, grass=3.2, drygrass=3.2, forest=3.4, autumn=3, riverbed=3.6, path=3)
mt = bpy.data.materials.new('M_Terrain')
mt.use_nodes = True
N, K = mt.node_tree.nodes, mt.node_tree.links
bs = next(i for i in N if i.type == 'BSDF_PRINCIPLED')
geo = N.new('ShaderNodeNewGeometry')
lp = N.new('ShaderNodeLightPath')


def math_(op, a, b=None, c=None):
    m = N.new('ShaderNodeMath')
    m.operation = op
    for i, v in enumerate((a, b, c)):
        if v is None:
            continue
        if isinstance(v, (int, float)):
            m.inputs[i].default_value = v
        else:
            K.new(v, m.inputs[i])
    return m.outputs[0]


def vec(op, a, b=None, scale=None):
    m = N.new('ShaderNodeVectorMath')
    m.operation = op
    K.new(a, m.inputs[0])
    if b is not None:
        if isinstance(b, (tuple, list)):
            m.inputs[1].default_value = b
        else:
            K.new(b, m.inputs[1])
    if scale is not None:
        if isinstance(scale, (int, float)):
            m.inputs['Scale'].default_value = scale
        else:
            K.new(scale, m.inputs['Scale'])
    return m.outputs[0]


def tx(path, co, nc):
    t = N.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(path, check_existing=True)
    if nc:
        t.image.colorspace_settings.name = 'Non-Color'
    t.projection = 'BOX'
    t.projection_blend = .35
    K.new(co, t.inputs[0])
    return t.outputs[0]


cdn = N.new('ShaderNodeCameraData')
farmix = math_('MULTIPLY', math_('MINIMUM', math_('DIVIDE', cdn.outputs['View Distance'], 420.), 1.), .75)
used = [i for i in range(9) if np.array(M[::64, ::64, i]).max() > 0]
at_ = []
for j in range(3):
    a = N.new('ShaderNodeAttribute')
    a.attribute_name = f'W{j}'
    s = N.new('ShaderNodeSeparateColor')
    K.new(a.outputs['Color'], s.inputs[0])
    at_ += list(s.outputs)
col = hsum = wsum = None
for i in used:
    nm = LAYERS[i]
    co = vec('SCALE', geo.outputs['Position'], scale=1 / TILE[nm])
    co2 = vec('SCALE', geo.outputs['Position'], scale=1 / (TILE[nm] * 11.3))
    d = tx(f'{W}/tex/T_L_{nm}_D_2k.jpg', co, False)
    d2 = tx(f'{W}/tex/T_L_{nm}_D_2k.jpg', co2, False)
    ht = tx(f'{W}/tex/T_L_{nm}_H_2k.jpg', co, True)
    mx = N.new('ShaderNodeMix')
    mx.data_type = 'RGBA'
    K.new(farmix, mx.inputs[0])
    ci = [s for s in mx.inputs if s.type == 'RGBA']
    K.new(d, ci[0])
    K.new(d2, ci[1])
    dc = next(s for s in mx.outputs if s.type == 'RGBA')
    ww = math_('MULTIPLY', at_[i], math_('POWER', math_('ADD', ht, math_('MULTIPLY', at_[i], 1.2)), 5.))
    cc = vec('SCALE', dc, scale=ww)
    hh = math_('MULTIPLY', ht, ww)
    col = cc if col is None else vec('ADD', col, cc)
    hsum = hh if hsum is None else math_('ADD', hsum, hh)
    wsum = ww if wsum is None else math_('ADD', wsum, ww)
inv = math_('DIVIDE', 1., math_('ADD', wsum, 1e-5))
col = vec('SCALE', col, scale=inv)
hgt = math_('MULTIPLY', hsum, inv)
n1 = N.new('ShaderNodeTexNoise')
n1.inputs['Scale'].default_value = 1 / 55
n1.inputs['Detail'].default_value = 7
K.new(geo.outputs['Position'], n1.inputs['Vector'])
fac = next(s for s in n1.outputs if s.type == 'VALUE')
col = vec('SCALE', col, scale=math_('ADD', math_('MULTIPLY', fac, 1.1), .46))
# weathering on bare rock: vertical water streaks and tilted rock beds
for sc3, lo_, amt in (((1 / 9, 1 / 9, 1 / 120), .30, 1.35), ((1 / 160, 1 / 160, 1 / 13), .45, 1.1)):
    ns_ = N.new('ShaderNodeTexNoise')
    ns_.inputs['Scale'].default_value = 1.
    ns_.inputs['Detail'].default_value = 8
    ns_.inputs['Roughness'].default_value = .62
    K.new(vec('MULTIPLY', geo.outputs['Position'], sc3), ns_.inputs['Vector'])
    v_ = math_('ADD', math_('MULTIPLY', next(s for s in ns_.outputs if s.type == 'VALUE'), amt), lo_)
    v_ = math_('ADD', 1., math_('MULTIPLY', at_[1], math_('SUBTRACT', math_('POWER', v_, 2.2), 1.)))
    col = vec('SCALE', col, scale=v_)
K.new(col, bs.inputs['Base Color'])
bs.inputs['Roughness'].default_value = .88
bs.inputs['Specular IOR Level'].default_value = .25
bp = N.new('ShaderNodeBump')
bp.inputs['Strength'].default_value = .9
bp.inputs['Distance'].default_value = .16
K.new(hgt, bp.inputs['Height'])
# rock relief that still reads kilometres away
n2 = N.new('ShaderNodeTexNoise')
n2.inputs['Scale'].default_value = 1 / 26
n2.inputs['Detail'].default_value = 9
n2.inputs['Roughness'].default_value = .68
K.new(geo.outputs['Position'], n2.inputs['Vector'])
bp2 = N.new('ShaderNodeBump')
bp2.inputs['Distance'].default_value = 9.
K.new(math_('MULTIPLY', math_('MINIMUM', math_('ADD', at_[1], math_('MULTIPLY', at_[2], .35)), 1.), .9), bp2.inputs['Strength'])
K.new(next(s for s in n2.outputs if s.type == 'VALUE'), bp2.inputs['Height'])
K.new(bp2.outputs[0], bp.inputs['Normal'])
K.new(bp.outputs[0], bs.inputs['Normal'])
for o in (ter, far):
    o.data.materials.append(mt)

# ---------------------------------------------------------------- water
with bpy.data.libraries.load(f'{W}/w/lib_water.blend') as (a, b):
    b.objects = a.objects
for o in b.objects:
    sc.collection.objects.link(o)
mw = bpy.data.materials.new('M_WaterR')
mw.use_nodes = True
NN, KK = mw.node_tree.nodes, mw.node_tree.links
wb = next(i for i in NN if i.type == 'BSDF_PRINCIPLED')
wo = next(i for i in NN if i.type == 'OUTPUT_MATERIAL')
ca = NN.new('ShaderNodeAttribute')
ca.attribute_name = 'Col'
sp = NN.new('ShaderNodeSeparateColor')
KK.new(ca.outputs['Color'], sp.inputs[0])
ramp = NN.new('ShaderNodeValToRGB')
ramp.color_ramp.elements[0].color = (.16, .34, .30, 1)
ramp.color_ramp.elements[1].color = (.012, .115, .125, 1)
e = ramp.color_ramp.elements.new(.3)
e.color = (.05, .27, .26, 1)
KK.new(sp.outputs[0], ramp.inputs[0])
g2 = NN.new('ShaderNodeNewGeometry')
wn = NN.new('ShaderNodeTexNoise')
wn.inputs['Scale'].default_value = 1.5
wn.inputs['Detail'].default_value = 10
wn.inputs['Roughness'].default_value = .66
KK.new(g2.outputs['Position'], wn.inputs['Vector'])
wv = next(s for s in wn.outputs if s.type == 'VALUE')
fo = NN.new('ShaderNodeMapRange')
fo.inputs['From Min'].default_value = .55
fo.inputs['From Max'].default_value = .68
KK.new(wv, fo.inputs['Value'])
fm = NN.new('ShaderNodeMath')
fm.operation = 'MULTIPLY'
KK.new(fo.outputs[0], fm.inputs[0])
KK.new(sp.outputs[1], fm.inputs[1])
mc = NN.new('ShaderNodeMix')
mc.data_type = 'RGBA'
KK.new(fm.outputs[0], mc.inputs[0])
ci = [s for s in mc.inputs if s.type == 'RGBA']
KK.new(ramp.outputs[0], ci[0])
ci[1].default_value = (.8, .87, .88, 1)
KK.new(next(s for s in mc.outputs if s.type == 'RGBA'), wb.inputs['Base Color'])
wb.inputs['Roughness'].default_value = .07
wb.inputs['IOR'].default_value = 1.33
wbp = NN.new('ShaderNodeBump')
wbp.inputs['Strength'].default_value = C.get('ripple', .35)
wbp.inputs['Distance'].default_value = .12
KK.new(wv, wbp.inputs['Height'])
KK.new(wbp.outputs[0], wb.inputs['Normal'])
tr = NN.new('ShaderNodeBsdfTransparent')
tr.inputs[0].default_value = (.75, .93, .9, 1)
ms = NN.new('ShaderNodeMixShader')
op = NN.new('ShaderNodeMapRange')
op.inputs['From Max'].default_value = .22
op.inputs['To Min'].default_value = .25
KK.new(sp.outputs[0], op.inputs['Value'])
KK.new(op.outputs[0], ms.inputs[0])
KK.new(tr.outputs[0], ms.inputs[1])
KK.new(wb.outputs[0], ms.inputs[2])
KK.new(ms.outputs[0], wo.inputs['Surface'])
for o in b.objects:
    o.data.materials.clear()
    o.data.materials.append(mw)

# ---------------------------------------------------------------- instances with per-shot LOD
lib = {}
for ff in ('lib_nature', 'lib_village'):
    with bpy.data.libraries.load(f'{W}/w/{ff}.blend') as (a, b):
        b.objects = [o for o in a.objects if o.startswith('SM_')]
    for o in b.objects:
        lib[o.name] = o
PL = np.load(f'{W}/w/place.npz')
hid = bpy.data.collections.new('lib')


def lods(nm):
    if nm.startswith(('SM_Fir', 'SM_Larch')):
        return [75, 300, 1e9], 1e9
    if any(k in nm for k in ('Grass', 'Daisy', 'Flower', 'Dandelion', 'Fern')):
        return [14, 45, 1e9], 230
    if 'Shrub' in nm or 'Sapling' in nm:
        return [30, 90, 1e9], 700
    if 'SmallRock' in nm:
        return [12, 40, 1e9], 500
    if any(k in nm for k in ('Boulder', 'MossRock', 'Stump', 'Log')):
        return [25, 90, 1e9], 5000
    if 'Cliff' in nm or 'Slab' in nm:
        return [200, 700, 1e9], 1e9
    if 'FlagLine' in nm or 'Stone' in nm or 'Table' in nm:
        return [60, 250, 1e9], 1500
    return [160, 600, 1e9], 1e9


f_ = np.array([math.cos(az), math.sin(az)])
tot = 0
for nm in PL.files:
    p = PL[nm]
    d3 = p[:, :3] - eye
    dist = np.linalg.norm(d3, axis=1)
    ang = np.abs((np.arctan2(d3[:, 1], d3[:, 0]) - az + np.pi) % (2 * np.pi) - np.pi)
    th, mxd = lods(nm)
    big = nm.startswith(('SM_Fir', 'SM_Larch', 'SM_House', 'SM_Mon', 'SM_Hall', 'SM_Lodge', 'SM_Cliff'))
    k = (dist < mxd) & ((ang < spread + .03) | (dist < (140 if big else 12)))
    if nm.startswith(('SM_Fir', 'SM_Larch', 'SM_Boulder', 'SM_Moss')):
        k &= ~((dist > 3500) & (np.arange(len(p)) % 3 == 0))         # thin the far distance a little
    clr = C.get('clear')
    if clr:      # keep the lens clear of foliage: no tall plants within this distance
        k &= ~((dist < clr) & (nm.startswith(('SM_Fir', 'SM_Larch', 'SM_Sapling', 'SM_Shrub', 'SM_Boulder', 'SM_Moss'))))
    p, dist = p[k], dist[k]
    nl = sum(1 for i in range(3) if f'{nm}_LOD{i}' in lib)
    lo = 0
    for i in range(nl):
        hi = th[i] if i < nl - 1 else 1e9
        q = p[(dist >= lo) & (dist < hi)]
        lo = hi
        if not len(q):
            continue
        me = bpy.data.meshes.new(f'P_{nm}_{i}')
        me.vertices.add(len(q))
        me.vertices.foreach_set('co', q[:, :3].astype('f4').ravel())
        me.attributes.new('rot', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', q[:, 3:6].astype('f4').ravel())
        me.attributes.new('scl', 'FLOAT', 'POINT').data.foreach_set('value', q[:, 6].astype('f4'))
        o = bpy.data.objects.new(me.name, me)
        sc.collection.objects.link(o)
        ng = bpy.data.node_groups.new(me.name, 'GeometryNodeTree')
        ng.interface.new_socket('Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
        ng.interface.new_socket('Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
        G = ng.nodes
        gi, go = G.new('NodeGroupInput'), G.new('NodeGroupOutput')
        ip, oi = G.new('GeometryNodeInstanceOnPoints'), G.new('GeometryNodeObjectInfo')
        oi.inputs['Object'].default_value = lib[f'{nm}_LOD{i}']
        oi.inputs['As Instance'].default_value = True
        ar, as_ = G.new('GeometryNodeInputNamedAttribute'), G.new('GeometryNodeInputNamedAttribute')
        ar.data_type, as_.data_type = 'FLOAT_VECTOR', 'FLOAT'
        ar.inputs['Name'].default_value, as_.inputs['Name'].default_value = 'rot', 'scl'
        e2r = G.new('FunctionNodeEulerToRotation')
        Ln = ng.links
        Ln.new(gi.outputs[0], ip.inputs['Points'])
        Ln.new(oi.outputs['Geometry'], ip.inputs['Instance'])
        Ln.new(next(s for s in ar.outputs if s.enabled and s.name == 'Attribute'), e2r.inputs[0])
        Ln.new(e2r.outputs[0], ip.inputs['Rotation'])
        Ln.new(next(s for s in as_.outputs if s.enabled and s.name == 'Attribute'), ip.inputs['Scale'])
        Ln.new(ip.outputs[0], go.inputs[0])
        o.modifiers.new('inst', 'NODES').node_group = ng
        tot += len(q)
log('instances', tot)

# ---------------------------------------------------------------- light
sa, se = math.radians(90 - C['sun'][0]), math.radians(C['sun'][1])      # compass azimuth, elevation
sd = Vector((math.cos(sa) * math.cos(se), math.sin(sa) * math.cos(se), math.sin(se)))
L = bpy.data.lights.new('Sun', 'SUN')
L.energy = C.get('sun_e', 4.2)
L.angle = math.radians(.6)
L.color = C.get('sun_c', (1, .88, .72))
lo = bpy.data.objects.new('Sun', L)
lo.rotation_euler = sd.to_track_quat('Z', 'Y').to_euler()
sc.collection.objects.link(lo)
wd = bpy.data.worlds.new('World')
sc.world = wd
wd.use_nodes = True
WN, WL = wd.node_tree.nodes, wd.node_tree.links
bg = next(i for i in WN if i.type == 'BACKGROUND')
env = WN.new('ShaderNodeTexEnvironment')
env.image = bpy.data.images.load(f'{W}/tex/sky_nosun.exr')
tc, mp = WN.new('ShaderNodeTexCoord'), WN.new('ShaderNodeMapping')
mp.inputs['Rotation'].default_value[2] = math.radians(C.get('sky_rot', 0))
WL.new(tc.outputs['Generated'], mp.inputs[0])
WL.new(mp.outputs[0], env.inputs[0])
WL.new(env.outputs[0], bg.inputs[0])
bg.inputs[1].default_value = C.get('sky_e', 1.)

# ---------------------------------------------------------------- render
sc.render.engine = 'CYCLES'
cy = sc.cycles
cy.samples = SPP
cy.use_adaptive_sampling = True
cy.adaptive_threshold = .03
cy.use_denoising = True
cy.max_bounces, cy.diffuse_bounces, cy.glossy_bounces, cy.transmission_bounces = 5, 2, 2, 2
cy.transparent_max_bounces = 24
cy.sample_clamp_indirect = 4
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y = RW, RH
vl = sc.view_layers[0]
vl.use_pass_position = True
ims = sc.render.image_settings
try:
    ims.media_type = 'MULTI_LAYER_IMAGE'
except Exception:
    pass
ims.file_format = 'OPEN_EXR_MULTILAYER'
ims.color_depth = '32'
sc.render.filepath = f'{W}/w/r_{SHOT}.exr'
json.dump(dict(eye=eye.tolist(), target=tgt.tolist(), sun=list(sd), mat=[list(r_) for r_ in cam.matrix_world.to_3x3()], lens=cd.lens, w=RW, h=RH, **{k: v for k, v in C.items() if k not in ('eye', 'look', 'sun', 'lens')}), open(f'{W}/w/r_{SHOT}.json', 'w'))
bpy.ops.render.render(write_still=True)
log('rendered', os.path.getsize(sc.render.filepath) // 1000, 'kB')
