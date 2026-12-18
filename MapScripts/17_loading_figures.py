"""Renders the climber and the bike as cut-out figures for the loading screen. args: <Namche folder> <out folder>"""
import bpy, sys, math
from mathutils import Vector as V
N, OUT = sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
for f in ('SK_Climber','SK_Bike'): bpy.ops.import_scene.fbx(filepath=f'{N}/Models/{f}.fbx')
for o in list(bpy.data.objects):
    if o.type=='MESH' and 'LOD0' not in o.name: bpy.data.objects.remove(o)
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE'); bike=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('Bike')]; man=[o for o in bpy.data.objects if o.type=='MESH' and o not in bike]
T=f'{N}/Textures/'
for m in bpy.data.materials:
    k=m.name.split('.')[0]; m.use_nodes=True; nt=m.node_tree; bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'); t='T_Bike' if k=='M_Bike' else 'T_'+k[2:]
    def im(n,raw=False):
        x=nt.nodes.new('ShaderNodeTexImage'); x.image=bpy.data.images.load(T+n); 
        if raw: x.image.colorspace_settings.name='Non-Color'
        return x
    a=im(t+('_D.png' if k in('M_Bike','M_Climber_Hair') else '_D.jpg')); nt.links.new(a.outputs[0],bs.inputs['Base Color'])
    if 'Hair' in k: nt.links.new(a.outputs[1],bs.inputs['Alpha']); continue
    q=im(t+'_Mask.png',True); sp=nt.nodes.new('ShaderNodeSeparateColor'); iv=nt.nodes.new('ShaderNodeInvert'); nt.links.new(q.outputs[0],sp.inputs[0]); nt.links.new(sp.outputs[0],bs.inputs['Metallic']); nt.links.new(q.outputs[1],iv.inputs['Color']); nt.links.new(iv.outputs[0],bs.inputs['Roughness'])
    if k!='M_Bike': n=im(t+'_N.jpg',True); nm=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(n.outputs[0],nm.inputs['Color']); nt.links.new(nm.outputs[0],bs.inputs['Normal'])
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; b=next(n for n in w.node_tree.nodes if n.type=='BACKGROUND'); b.inputs[0].default_value=(.55,.7,1,1); b.inputs[1].default_value=.55
def sun(d,c,e,a): l=bpy.data.lights.new('s','SUN'); l.color=c; l.energy=e; l.angle=a; o=bpy.data.objects.new('s',l); sc.collection.objects.link(o); o.rotation_euler=V(d).to_track_quat('-Z','Y').to_euler()
sun((-.7,-.8,-.7),(1,.82,.6),5.5,.05); sun((.9,.5,-.25),(.5,.7,1),2.5,.1)
cd=bpy.data.cameras.new('c'); cam=bpy.data.objects.new('c',cd); sc.collection.objects.link(cam); sc.camera=cam
sc.render.engine='CYCLES'; sc.cycles.samples=48; sc.cycles.use_denoising=True; sc.render.film_transparent=True; sc.view_settings.view_transform='AgX'
P=arm.pose.bones
def empty(p): e=bpy.data.objects.new('e',None); e.location=p; sc.collection.objects.link(e); return e
def ik(bone,target,pole,ang):
    for c in list(P[bone].constraints): P[bone].constraints.remove(c)
    c=P[bone].constraints.new('IK'); c.target=empty(target); c.chain_count=2
def turn(bone,rx=0,ry=0,rz=0):
    """rotate a bone about the world axes"""
    from mathutils import Euler, Matrix
    bpy.context.view_layer.update(); p=P[bone]; M=arm.matrix_world@p.matrix; R=Euler([math.radians(a) for a in (rx,ry,rz)]).to_matrix().to_4x4(); h=M.translation.copy()
    p.matrix=arm.matrix_world.inverted()@Matrix.Translation(h)@R@Matrix.Translation(-h)@M; bpy.context.view_layer.update()
def reset():
    for p in P:
        for c in list(p.constraints): p.constraints.remove(c)
        p.matrix_basis.identity()
    bpy.context.view_layer.update()
def shot(name,loc,at,lens,size,show):
    for o in bpy.data.objects:
        if o.type=='MESH': o.hide_render=o not in show
    cam.location=loc; cam.rotation_euler=(V(at)-V(loc)).to_track_quat('-Z','Y').to_euler(); cd.lens=lens; sc.render.resolution_x,sc.render.resolution_y=size; sc.render.filepath=f'{OUT}/{name}.png'; bpy.ops.render.render(write_still=True); print('shot',name)
side={s:(1 if (arm.matrix_world@P['Hand'+s].matrix).translation.x>0 else -1) for s in 'LR'}; print('sides',side)
noaxe=[o for o in man if not o.name.startswith('Axe')]
# standing, axe over the shoulder side, chest open
for s in 'LR': turn('UpperArm'+s,ry=side[s]*62)
turn('LowerArmR',rx=95); turn('LowerArmL',rx=18); turn('ThighL',rx=-0); turn('ThighR',ry=side['R']*-7); turn('ThighL',ry=side['L']*-7); turn('Head',rz=-12); turn('Chest',rz=10)
shot('hero',(-.9,3.4,.75),(0,0,1.02),50,(1000,1500),man)
shot('portrait',(.75,1.5,1.62),(0,0,1.60),58,(1300,1300),man)
shot('bike',(-1.9,2.5,.62),(0,.05,.58),50,(1700,1300),bike)
# riding
reset(); turn('Hips',rx=-14); P['Hips'].matrix=P['Hips'].matrix.copy(); bpy.context.view_layer.update()
from mathutils import Matrix
M=arm.matrix_world@P['Hips'].matrix; P['Hips'].matrix=arm.matrix_world.inverted()@Matrix.Translation(V((0,-.25,1.04))-M.translation)@M; turn('Spine',rx=-10); turn('Chest',rx=-10); turn('Neck',rx=10); turn('Head',rx=16)
for s in 'LR':
    k=side[s]; turn('UpperArm'+s,rz=k*55); turn('UpperArm'+s,rx=-32); turn('LowerArm'+s,rz=k*20); ik('LowerArm'+s,(k*.31,.165,1.165),None,0); turn('Thigh'+s,rx=62); turn('Shin'+s,rx=-75); ik('Shin'+s,(k*.2,-.19,.50),None,0); turn('Foot'+s,rx=8)
shot('rider',(-2.3,3.0,.75),(0,0,.95),50,(1500,1500),noaxe+bike)
shot('rider_side',(-4.2,.5,.9),(0,0,.95),52,(1600,1400),noaxe+bike)
