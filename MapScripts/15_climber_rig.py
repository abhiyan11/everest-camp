"""Rigs the Everest climber (T-pose, no skeleton) and exports it for Unity. args: <climber folder> <Namche folder> <preview.png or ->"""
import bpy, sys, numpy as np, bmesh, math
from mathutils import Vector, Matrix
SRC, OUT, PREV = sys.argv[-3:]
J = {  # name: (parent, head, tail); blender space, facing -Y, left = +X
 'Hips':(None,(0,0,.98),(0,0,1.08)), 'Spine':('Hips',(0,0,1.08),(0,0,1.28)), 'Chest':('Spine',(0,0,1.28),(0,.01,1.52)),
 'Neck':('Chest',(0,.01,1.52),(0,-.01,1.61)), 'Head':('Neck',(0,-.01,1.61),(0,-.02,1.85))}
for s, k in (('L',1),('R',-1)):
    J['UpperArm'+s]=('Chest',(.17*k,.035,1.51),(.43*k,.05,1.525)); J['LowerArm'+s]=('UpperArm'+s,(.43*k,.05,1.525),(.70*k,.06,1.515))
    J['Hand'+s]=('LowerArm'+s,(.70*k,.06,1.515),(.80*k,.06,1.51))
    J['Thigh'+s]=('Hips',(.10*k,-.01,.93),(.145*k,.01,.50)); J['Shin'+s]=('Thigh'+s,(.145*k,.01,.50),(.195*k,.06,.12))
    J['Foot'+s]=('Shin'+s,(.195*k,.06,.12),(.205*k,-.10,.03)); J['Toe'+s]=('Foot'+s,(.205*k,-.10,.03),(.21*k,-.18,.03))
J['FingersL']=('HandL',(.80,.06,1.51),(.93,.07,1.50))
B=list(J); ix={b:i for i,b in enumerate(B)}
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def body(P):
    """smooth weights from position only"""
    n=len(P); W=np.zeros((n,len(B))); x,y,z=P.T; ax=abs(x)
    arm=ss(-.07,.12,(ax-.17)+.6*(z-1.5))*(z>1.12)
    neck=ss(1.50,1.57,z)*(1-arm)*(ax<.16); head=ss(1.575,1.64,z)*neck
    W[:,ix['Head']]=head; W[:,ix['Neck']]=neck-head
    rest=1-arm-neck
    leg=ss(.98,.80,z)*rest                                # below the belt
    up1=ss(.99,1.15,z); up2=ss(1.16,1.36,z); tor=rest-leg
    W[:,ix['Hips']]=tor*(1-up1); W[:,ix['Spine']]=tor*(up1-up2*up1); W[:,ix['Chest']]=tor*up2*up1
    left=ss(-.035,.035,x)
    knee=ss(.58,.42,z); ank=ss(.19,.10,z); toe=ss(-.07,-.13,y)*(z<.13)
    e=ss(.37,.49,ax); w=ss(.665,.735,ax)
    for s,m in (('L',left),('R',1-left)):
        W[:,ix['Thigh'+s]]=leg*m*(1-knee); W[:,ix['Shin'+s]]=leg*m*(knee-ank*knee)
        W[:,ix['Foot'+s]]=leg*m*ank*knee*(1-toe); W[:,ix['Toe'+s]]=leg*m*ank*knee*toe
        a=arm*((x>0) if s=='L' else (x<=0))
        W[:,ix['UpperArm'+s]]=a*(1-e); W[:,ix['LowerArm'+s]]=a*(e-w*e); W[:,ix['Hand'+s]]=a*w*e
    f=ss(.79,.83,x)*W[:,ix['HandL']]; W[:,ix['FingersL']]=f; W[:,ix['HandL']]-=f
    return W
def rigid(n,b): W=np.zeros((n,len(B))); W[:,ix[b]]=1; return W
def parts(me):
    """connected pieces, joined across UV seams"""
    P=np.array([v.co for v in me.vertices]); _,inv=np.unique(np.round(P,5),axis=0,return_inverse=True); inv=inv.ravel()
    par=list(range(inv.max()+1))
    def find(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in me.edges:
        a,b=find(inv[e.vertices[0]]),find(inv[e.vertices[1]])
        if a!=b: par[a]=b
    r=np.array([find(i) for i in inv]); return P,[np.where(r==k)[0] for k in np.unique(r)]
def weights(o):
    P,C=parts(o.data); n=o.name; W=body(P)
    if 'Hair' in n: return rigid(len(P),'Head')
    if 'Pack' in n:                                       # stiff backpack; its hip belt follows the waist a little
        W=rigid(len(P),'Chest'); b=ss(1.16,1.05,P[:,2])*(P[:,1]<.13)*.6; W[:,ix['Chest']]-=b; W[:,ix['Spine']]+=b; return W
    for c in C:
        lo,hi=P[c].min(0),P[c].max(0); m=(lo+hi)/2
        if 'Head' in n: W[c]=0; h=ss(1.55,1.62,P[c][:,2]); W[c,ix['Head']]=h; W[c,ix['Neck']]=1-h
        elif 'Clothing' in n and lo[2]>1.68: W[c]=rigid(len(c),'Head')                      # beanie
        elif 'Gear' in n:
            s='L' if m[0]>0 else 'R'
            if hi[2]<.35:
                f=ss(.22,.12,P[c][:,2]); t=ss(-.07,-.13,P[c][:,1])*(P[c][:,2]<.13); W[c]=0
                W[c,ix['Shin'+s]]=1-f; W[c,ix['Foot'+s]]=f*(1-t); W[c,ix['Toe'+s]]=f*t
                if len(c)<60 and lo[2]>.12: W[c]=rigid(len(c),'Shin'+s)
            elif m[0]<-.6: W[c]=rigid(len(c),'HandR')
            elif m[2]>1.1: W[c]=rigid(len(c),'Chest')
            elif hi[2]>.89 or len(c)<40: W[c]=rigid(len(c),'Hips')
    return W
bpy.ops.wm.read_factory_settings(use_empty=True)
ad=bpy.data.armatures.new('Rig'); arm=bpy.data.objects.new('Climber',ad); bpy.context.collection.objects.link(arm)
bpy.context.view_layer.objects.active=arm; bpy.ops.object.mode_set(mode='EDIT')
T=Matrix.Rotation(math.pi,4,'Z')                          # face north (+Y), which is Unity's forward
for b,(p,h,t) in J.items():
    e=ad.edit_bones.new(b); e.head=T@Vector(h); e.tail=T@Vector(t); e.parent=ad.edit_bones[p] if p else None
bpy.ops.object.mode_set(mode='OBJECT')
for L in range(3):
    old=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f'{SRC}/export/Climber_LOD{L}.fbx'); new=[o for o in bpy.data.objects if o not in old and o.type=='MESH']
    body_o=[]; 
    for o in new:
        o.data.transform(o.matrix_world); o.matrix_world=Matrix(); W=weights(o); W/=W.sum(1,keepdims=True)
        cut=np.sort(W,1)[:,-4][:,None]; W[W<np.maximum(cut,.01)]=0; W/=W.sum(1,keepdims=True)
        for i,b in enumerate(B):
            g=o.vertex_groups.new(name=b); nz=np.nonzero(W[:,i])[0]
            for v in nz: g.add([int(v)],float(W[v,i]),'REPLACE')
        for i,m in enumerate(o.data.materials): o.data.materials[i]=bpy.data.materials[m.name.split('.')[0]]
        if 'Gear' in o.name:                              # the ice axe becomes its own object so it can be put away
            P,C=parts(o.data); ids={int(i) for c in C if P[c][:,0].mean()<-.6 and P[c][:,0].max()<-.715 for i in c}
            bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
            for p in o.data.polygons: p.select=all(i in ids for i in p.vertices)
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_mode(type='FACE'); bpy.ops.object.mode_set(mode='OBJECT')
            for p in o.data.polygons: p.select=all(i in ids for i in p.vertices)
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
            ax=[q for q in bpy.context.selected_objects if q!=o][0]; ax.name=ax.data.name=f'Axe_LOD{L}'; ax.data.transform(T); ax.parent=arm; ax.modifiers.new('Rig','ARMATURE').object=arm
        body_o.append(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in body_o: o.select_set(True)
    bpy.context.view_layer.objects.active=body_o[0]; bpy.ops.object.join(); o=body_o[0]; o.name=o.data.name=f'Climber_LOD{L}'
    o.data.transform(T); o.parent=arm; o.modifiers.new('Rig','ARMATURE').object=arm
    print('LOD',L,sum(len(p.vertices)-2 for p in o.data.polygons),[m.name for m in o.data.materials])
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=f'{OUT}/Models/SK_Climber.fbx',use_selection=True,object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE',use_tspace=False)
# ---- textures: albedo, normal, and one packed mask (R metal, G occlusion, A smoothness)
import OpenImageIO as oiio
def load(n,ch,sz): 
    b=oiio.ImageBuf(f'{SRC}/textures/{n}.png'); b=oiio.ImageBufAlgo.channels(b,tuple(range(ch))); return oiio.ImageBufAlgo.resize(b,roi=oiio.ROI(0,sz,0,sz,0,1,0,ch)).get_pixels(oiio.FLOAT)
def save(a,p,q=None):
    a=np.ascontiguousarray(a.astype('f4')); s=oiio.ImageSpec(a.shape[1],a.shape[0],a.shape[2],oiio.UINT8)
    if q: s.attribute('CompressionQuality',q)
    b=oiio.ImageBuf(s); b.set_pixels(b.roi,a); assert b.write(p),b.geterror()
for k in ('Head','Jacket','Clothing','Pack','Gear'):
    t=f'{OUT}/Textures/T_Climber_{k}'; save(load(f'T_Climber_{k}_Albedo',3,2048),t+'_D.jpg',93); save(load(f'T_Climber_{k}_Normal',3,2048),t+'_N.jpg',94)
    m=load(f'T_Climber_{k}_ORM',3,1024); save(np.dstack([m[...,2],m[...,0],m[...,0]*0+.5,1-m[...,1]]),t+'_Mask.png')
save(load('T_Climber_Hair_AlbedoAlpha',4,1024),f'{OUT}/Textures/T_Climber_Hair_D.png')
# ---- pose test
if PREV!='-':
    for o in bpy.data.objects:
        if 'LOD' in o.name and 'LOD0' not in o.name: o.hide_render=True
    col={'Jacket':(.8,.1,.03),'Head':(.6,.35,.25),'Hair':(.1,.06,.04),'Clothing':(.06,.07,.09),'Pack':(.05,.2,.22),'Gear':(.25,.2,.15)}
    for m in [m for m in bpy.data.materials if m.users and '.' not in m.name and 'Climber' in m.name]:
        k=m.name.split('_')[-1]; p=f'{OUT}/Textures/T_Climber_{k}_D.'+('png' if k=='Hair' else 'jpg'); m.use_nodes=True; nt=m.node_tree; bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
        ti=nt.nodes.new('ShaderNodeTexImage'); ti.image=bpy.data.images.load(p); nt.links.new(ti.outputs[0],bs.inputs['Base Color'])
        if k=='Hair': nt.links.new(ti.outputs[1],bs.inputs['Alpha'])
    pb=arm.pose.bones
    def rot(b,axis,deg):  # rotate about an armature-space axis through the bone head
        bpy.context.view_layer.update(); h=pb[b].head.copy(); pb[b].matrix=Matrix.Translation(h)@Matrix.Rotation(math.radians(deg),4,axis)@Matrix.Translation(-h)@pb[b].matrix
    rot('UpperArmL','Y',-68); rot('UpperArmR','Y',68); rot('LowerArmL','X',35); rot('LowerArmR','X',75)
    rot('ThighL','X',75); rot('ShinL','X',-85); rot('ThighR','X',-20); rot('ShinR','X',-35); rot('Spine','X',-8); rot('Head','Z',20)
    sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=1500; sc.render.resolution_y=900; sc.render.filepath=PREV
    w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.6,.65,.75,1)
    l=bpy.data.lights.new('s','SUN'); l.energy=3; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(.8,.3,2.6); sc.collection.objects.link(lo)
    cd=bpy.data.cameras.new('c'); cd.type='ORTHO'; cd.ortho_scale=2.4; c=bpy.data.objects.new('c',cd); sc.collection.objects.link(c); sc.camera=c
    import os
    for i,a in enumerate((30,200)):
        r=math.radians(a); c.location=(math.sin(r)*5,math.cos(r)*5,1.5); c.rotation_euler=(Vector((0,0,.95))-c.location).to_track_quat('-Z','Y').to_euler(); sc.render.resolution_x=900; sc.render.filepath=PREV.replace('.png',f'{i}.png'); bpy.ops.render.render(write_still=True)
print('DONE')
