"""Build the nature asset library (lib_nature.blend + packed textures) from the Poly Haven sources."""
import bpy,sys,os,glob,math,json,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from common import *
from mathutils import Matrix,Vector
W=sys.argv[-1]; PH=f'{W}/ph/models'; TX=f'{W}/tex'; os.makedirs(TX,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; rng=np.random.default_rng(3)
def rd(p):
    cf=oiio.ImageSpec(); cf.attribute('oiio:UnassociatedAlpha',1); b=oiio.ImageBuf(p,0,0,cf); a=b.get_pixels(oiio.FLOAT); assert a.size,p; return a
def src(asset,key):
    g=[f for f in glob.glob(f'{PH}/{asset}/textures/*') if f'{key}' in os.path.basename(f)]; return g[0] if g else None
def jpg(p,a,q=94):
    a=np.ascontiguousarray(np.clip(a,0,1).astype('f4')); sp=oiio.ImageSpec(a.shape[1],a.shape[0],a.shape[2],'uint8'); sp.attribute('CompressionQuality',q); o=oiio.ImageOutput.create(p); assert o.open(p,sp); o.write_image(a); o.close()
def tex(name,asset,part='',tint=None,sat=1,gain=1,alpha=False):
    g=lambda k:src(asset,f'{asset}{part}_{k}')
    d=rd(g('diff'))[...,:3]; l=d@np.array([.3,.59,.11],'f4'); d=l[...,None]+(d-l[...,None])*sat; d*=gain
    if tint is not None: d=d*np.array(tint,'f4')
    if alpha:
        a=rd(g('alpha'))[...,:1]; a=a if a.shape[:2]==d.shape[:2] else np.repeat(np.repeat(a,2,0),2,1)[:d.shape[0],:d.shape[1]]; wimg(f'{TX}/T_{name}_D.png',np.clip(np.concatenate([d,a],2),0,1).astype('f4'))
    else: jpg(f'{TX}/T_{name}_D.jpg',d)
    jpg(f'{TX}/T_{name}_N.jpg',rd(g('nor_gl'))[...,:3]); r=rd(g('rough'))[...,:1]; jpg(f'{TX}/T_{name}_ORM.jpg',np.concatenate([np.ones_like(r),r,np.zeros_like(r)],2))
def img(p,nc=False):
    i=bpy.data.images.load(p,check_existing=True)
    if nc: i.colorspace_settings.name='Non-Color'
    return i
def mat(name,alpha=False,tn=None):
    t=tn or name; m=bpy.data.materials.new('M_'+name); m.use_nodes=True; n=m.node_tree.nodes; L=m.node_tree.links; b=next(x for x in n if x.type=='BSDF_PRINCIPLED'); o=next(x for x in n if x.type=='OUTPUT_MATERIAL')
    ti=lambda s,nc:(lambda x:(setattr(x,'image',img(s,nc)),x)[1])(n.new('ShaderNodeTexImage'))
    D=ti(f'{TX}/T_{t}_D.'+('png' if alpha else 'jpg'),False); L.new(D.outputs['Color'],b.inputs['Base Color']); N=ti(f'{TX}/T_{t}_N.jpg',True); nm=n.new('ShaderNodeNormalMap'); L.new(N.outputs['Color'],nm.inputs['Color']); L.new(nm.outputs['Normal'],b.inputs['Normal'])
    R=ti(f'{TX}/T_{t}_ORM.jpg',True); sp=n.new('ShaderNodeSeparateColor'); L.new(R.outputs['Color'],sp.inputs[0]); L.new(sp.outputs[1],b.inputs['Roughness'])
    if alpha:
        tr=n.new('ShaderNodeBsdfTranslucent'); mx=n.new('ShaderNodeMixShader'); mx.inputs[0].default_value=.35; L.new(D.outputs['Color'],tr.inputs['Color']); L.new(b.outputs[0],mx.inputs[1]); L.new(tr.outputs[0],mx.inputs[2]); tp=n.new('ShaderNodeBsdfTransparent'); m2=n.new('ShaderNodeMixShader'); ma=n.new('ShaderNodeMath'); ma.operation='GREATER_THAN'; ma.inputs[1].default_value=.35
        L.new(D.outputs['Alpha'],ma.inputs[0]); L.new(ma.outputs[0],m2.inputs[0]); L.new(tp.outputs[0],m2.inputs[1]); L.new(mx.outputs[0],m2.inputs[2]); L.new(m2.outputs[0],o.inputs['Surface'])
    return m
def load(asset):
    with bpy.data.libraries.load(f'{PH}/{asset}/{asset}.blend') as (a,b): b.objects=list(a.objects)
    out={o.name:o for o in b.objects if o and o.type=='MESH'}
    for o in out.values():
        for m in list(o.modifiers): o.modifiers.remove(m)
    return out
def mesh(o,scale=1.,center=True,sink=0.):
    me=o.data.copy()
    if not me.uv_layers:   # geometry-node exports keep UVs as a plain vector attribute; make a real UV map
        at_=me.attributes['UVMap']; assert at_.domain=='CORNER'; v=np.empty(len(me.loops)*(3 if at_.data_type=='FLOAT_VECTOR' else 2),'f4'); at_.data.foreach_get('vector',v); v=v.reshape(len(me.loops),-1)[:,:2].copy(); me.attributes.remove(at_); me.uv_layers.new(name='UVMap').data.foreach_set('uv',v.ravel())
    M=Matrix.Diagonal((*(o.scale*scale),1)); me.transform(M)
    if center:
        a=np.empty(len(me.vertices)*3,'f4'); me.vertices.foreach_get('co',a); a=a.reshape(-1,3); z=a[:,2].min(); lo=a[a[:,2]<z+(a[:,2].max()-z)*.15]; c=(lo.min(0)+lo.max(0))/2; me.transform(Matrix.Translation((-c[0],-c[1],-z-sink)))
    return me
LIB={}
def setmats(me,mats):   # materials.clear() zeroes the per-face index, so keep it
    ix=np.empty(len(me.polygons),'i4'); me.polygons.foreach_get('material_index',ix); me.materials.clear(); [me.materials.append(m) for m in mats]; me.polygons.foreach_set('material_index',np.minimum(ix,len(mats)-1)); me.update()
def add(name,lods,mats):
    col=bpy.data.collections.new(name); sc.collection.children.link(col)
    for i,me in enumerate(lods):
        me.name=f'{name}_LOD{i}'; setmats(me,mats)
        while len(me.color_attributes): me.color_attributes.remove(me.color_attributes[0])
        o=bpy.data.objects.new(me.name,me); col.objects.link(o); o.hide_render=True
    LIB[name]=dict(tris=[sum(len(p.vertices)-2 for p in me.polygons) for me in lods],dim=[round(x,2) for x in col.objects[0].dimensions],mats=[m.name for m in mats]); print(name,LIB[name],flush=True)
def deci(me,r):
    o=bpy.data.objects.new('t',me.copy()); sc.collection.objects.link(o); d=o.modifiers.new('d','DECIMATE'); d.ratio=r; e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); n=bpy.data.meshes.new_from_object(e); bpy.data.objects.remove(o); return n
def join(parts):   # [(mesh,matrix)] -> one mesh, keeps UVs and material slots
    obs=[]
    for me,M in parts: m2=me.copy(); m2.transform(M); o=bpy.data.objects.new('j',m2); sc.collection.objects.link(o); obs.append(o)
    with bpy.context.temp_override(active_object=obs[0],selected_editable_objects=obs,selected_objects=obs): bpy.ops.object.join()
    me=obs[0].data; bpy.data.objects.remove(obs[0]); return me
# ------------ firs
tex('Fir_Bark','fir_tree_01','_bark'); tex('Fir_Twig','fir_tree_01','_twig',alpha=True,gain=1.35); [tex(f'Fir_Trunk_{c.upper()}','fir_tree_01',f'_trunk_{c}') for c in 'abc']
a=rd(f'{TX}/T_Fir_Twig_D.png'); l=(a[...,:3]@np.array([.3,.6,.1],'f4')); l=l/np.percentile(l[a[...,3]>.5],75); g=a.copy(); g[...,:3]=np.clip(l[...,None]**.9*np.array([.93,.70,.24]),0,1); gm=(a[...,1]>=a[...,0]*.86)[...,None]; g[...,:3]=np.where(gm,g[...,:3],a[...,:3]); wimg(f'{TX}/T_Larch_Twig_D.png',g.astype('f4'))
import shutil
for s in('N','ORM'): shutil.copy(f'{TX}/T_Fir_Twig_{s}.jpg',f'{TX}/T_Larch_Twig_{s}.jpg')
mb,mt,ml=mat('Fir_Bark'),mat('Fir_Twig',True),mat('Larch_Twig',True); mk={c:mat(f'Fir_Trunk_{c}') for c in 'ABC'}
F=load('fir_tree_01')
def thin(me,keep,grow):   # drop most foliage cards and enlarge the rest
    n=len(me.vertices); e=np.empty(len(me.edges)*2,'i4'); me.edges.foreach_get('vertices',e); e=e.reshape(-1,2); lab=np.arange(n)
    while True:
        m=np.minimum(lab[e[:,0]],lab[e[:,1]]); nw=lab.copy(); np.minimum.at(nw,e[:,0],m); np.minimum.at(nw,e[:,1],m); nw=nw[nw]
        if (nw==lab).all(): break
        lab=nw
    import bmesh
    u,inv,ct=np.unique(lab,return_inverse=True,return_counts=True); co=np.empty(n*3,'f4'); me.vertices.foreach_get('co',co); co=co.reshape(-1,3); cen=np.stack([np.bincount(inv,co[:,k])/ct for k in range(3)],1); small=ct<60; kp=(rng.random(len(u))<keep)|~small; s=np.where(small,grow,1.)[inv][:,None]; co=cen[inv]+(co-cen[inv])*s
    m2=me.copy(); m2.vertices.foreach_set('co',co.ravel()); bm=bmesh.new(); bm.from_mesh(m2); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[bm.verts[i] for i in np.where(~kp[inv])[0]],context='VERTS'); bm.to_mesh(m2); bm.free(); return m2
firs={}
for c in 'abc':
    s0,s1=F[f'fir_tree_01_{c}_LOD1'],F[f'fir_tree_01_{c}_LOD2']; names=[m.name.split('.')[0] for m in s0.data.materials]; conv={'fir_tree_01_bark':mb,'fir_tree_01_twig':mt,'fir_tree_01_dead_branches':mb,f'fir_tree_01_trunk_{c}':mk[c.upper()]}
    l0,l1=mesh(s0,1,False),mesh(s1,1,False); l2=thin(l1,.33,1.65); mm=[conv[x] for x in names]; firs[c]=(l0,l1,l2,mm)
# impostor: flat-albedo orthographic render of the whole tree
sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.use_denoising=False; sc.render.film_transparent=True; sc.view_settings.view_transform='Standard'; sc.cycles.transparent_max_bounces=24
wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; next(x for x in wd.node_tree.nodes if x.type=='BACKGROUND').inputs[0].default_value=(1,1,1,1)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); cam.data.type='ORTHO'; sc.collection.objects.link(cam); sc.camera=cam; sc.render.resolution_x,sc.render.resolution_y=512,1024
for sp,tw in(('Fir',mt),('Larch',ml)):
    for c in 'abc':
        l0,l1,l2,mm=firs[c]; mm=[tw if m is mt else m for m in mm]; o=bpy.data.objects.new('i',l0.copy()); setmats(o.data,mm); sc.collection.objects.link(o); hh=o.dimensions.z or 19; bpy.context.view_layer.update(); hh=max(v[2] for v in o.bound_box); cam.data.ortho_scale=hh*1.02; cam.location=(0,-40,hh*.51); cam.rotation_euler=(math.pi/2,0,0)
        nm=f'{sp}_{c.upper()}_Imp'; sc.render.filepath=f'{TX}/T_{nm}_D.png'; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'; bpy.ops.render.render(write_still=True); bpy.data.objects.remove(o)
        p=rd(f'{TX}/T_{nm}_D.png'); aa=p[...,3:]; av=(p[...,:3]*aa).sum((0,1))/aa.sum(); p[...,:3]=np.where(aa>.05,p[...,:3],av); p[...,3]=np.clip(p[...,3]*1.6,0,1); wimg(f'{TX}/T_{nm}_D.png',p.astype('f4')); jpg(f'{TX}/T_{nm}_N.jpg',np.ones((64,32,3),'f4')*[.5,.5,1]); jpg(f'{TX}/T_{nm}_ORM.jpg',np.ones((64,32,3),'f4')*[1,.9,0]); mi=mat(nm,True)
        v=[];f_=[];uv=[]; w2=hh*1.02/4
        for k in range(3):
            an=k*math.pi/3; dx,dy=math.cos(an)*w2,math.sin(an)*w2; i=len(v); v+=[(-dx,-dy,0),(dx,dy,0),(dx,dy,hh*1.02),(-dx,-dy,hh*1.02)]; f_.append((i,i+1,i+2,i+3)); uv+=[(0,0),(1,0),(1,1),(0,1)]
        me=bpy.data.meshes.new('imp'); me.from_pydata(v,[],f_); ul=me.uv_layers.new(name='UVMap'); ul.data.foreach_set('uv',np.array(uv,'f4').ravel()); me.polygons.foreach_set('material_index',[len(mm)]*3); me.normals_split_custom_set([(0.,-.35,.94)]*12)
        add(f'SM_{sp}_{c.upper()}',[l0.copy(),l1.copy(),l2.copy(),me],mm+[mi]); me.polygons.foreach_set('material_index',[len(mm)]*3)
# ------------ saplings
tex('Sapling_Bark','fir_sapling','_branches'); tex('Sapling_Twig','fir_sapling','_twigs',alpha=True,gain=1.1); S=load('fir_sapling'); ms=[mat('Sapling_Bark'),mat('Sapling_Twig',True)]
for c in 'ab': m0=mesh(S[f'fir_sapling_{c}'],1.5,False); add(f'SM_Sapling_{c.upper()}',[m0,deci(m0,.28),deci(m0,.08)],ms)
# ------------ rocks (toned toward Khumbu grey granite)
def rocks(asset,name,objs,scale,sat=.45,tint=(.93,.97,1.03),gain=1.,own=True):
    tex(name,asset,sat=sat,tint=tint,gain=gain); O=load(asset); m=mat(name)
    for i,(chain) in enumerate(objs):
        ls=[mesh(O[x],scale,True,0) for x in chain]
        if len(ls)==1: ls=[ls[0],deci(ls[0],.35),deci(ls[0],.1)]
        add(f'SM_{name}'+(f'_{chr(65+i)}' if len(objs)>1 else ''),ls,[m])
rocks('boulder_01','Boulder',[[f'boulder_01_LOD{i}' for i in(0,1,3)]],2.2); rocks('namaqualand_boulder_05','BoulderFlat',[[f'namaqualand_boulder_05_LOD{i}' for i in(0,1,2)]],2.6,.35,(.8,.85,.92))
rocks('rock_moss_set_01','MossRock',[[f'rock_moss_set_01_rock0{i}'] for i in(1,2,4,5)],1,.75,(.92,1,.98)); rocks('rock_moss_set_02','SmallRock',[[f'rock_moss_set_02_rock{i}'] for i in('07','10','11','13')],.8,.6)
rocks('namaqualand_cliff_02','CliffWall',[[f'namaqualand_cliff_02_LOD{i}' for i in(0,1,3)]],1.6,.3,(.78,.82,.88)); rocks('mountainside','CliffFace',[[f'mountainside_LOD{i}' for i in(0,1,3)]],1.5,.5); rocks('rock_face_01','RockSlab',[['rock_face_01']],1.1,.45)
rocks('tree_stump_01','Stump',[['tree_stump_01']],1,.9,(1,1,1)); rocks('dead_tree_trunk_02','FallenLog',[['dead_tree_trunk_02_LOD0']],1.6,.9,(1,1,1))
# ------------ ground plants
def plants(asset,name,objs,scale=1.,**k):
    tex(name,asset,alpha=True,**k); O=load(asset); m=mat(name,True)
    for i,chain in enumerate(objs):
        ls=[mesh(O[x],scale) for x in chain]
        if len(ls)==1: ls+=[deci(ls[0],.4)]
        add(f'SM_{name}_{chr(65+i)}',ls,[m])
plants('fern_02','Fern',[[f'fern_02_{c}'] for c in 'bc'],1.1); plants('flower_ursinia','DaisyYellow',[[f'flower_ursinia_{c}_LOD{i}' for i in(0,1,2)] for c in 'abc'],1.3,tint=(1.1,1.65,.8))
plants('flower_heliophila','FlowerWhite',[[f'flower_heliophila_{c}_LOD3'] for c in('medium','small')],1.1,gain=1.2); plants('dandelion_01','Dandelion',[[f'dandelion_01_{c}_LOD{i}' for i in(1,2,3)] for c in 'ab'],1.4); plants('shrub_02','Shrub',[[f'shrub_02_{c}_LOD{i}' for i in(0,1,2)] for c in 'abcd'],1.1); plants('shrub_04','ShrubLeafy',[[f'shrub_04_{c}_LOD{i}' for i in(0,1,2)] for c in 'bd'],4.5)
G=load('grass_medium_01'); tex('Grass','grass_medium_01',alpha=True,gain=1.35); ad=rd(src('grass_medium_01','dry_diff')); a=rd(f'{TX}/T_Grass_D.png'); wimg(f'{TX}/T_GrassDry_D.png',np.clip(np.concatenate([(ad[...,:3]*.6+ad[...,:3].mean(-1,keepdims=True)*.4)*[1.28,1.2,.92],a[...,3:]],2),0,1).astype('f4'))
for s in('N','ORM'): shutil.copy(f'{TX}/T_Grass_{s}.jpg',f'{TX}/T_GrassDry_{s}.jpg')
mg,md=mat('Grass',True),mat('GrassDry',True)
def patch(k,l,R,n,sc_):
    ks=[x for x in G if any(f'_{t}_' in x for t in k) and x.endswith(f'LOD{l}')]; r=np.random.default_rng(n); P=[]
    for i in range(n): q=R*math.sqrt(r.random()); t=r.random()*6.283; P.append((mesh(G[ks[r.integers(len(ks))]],1),Matrix.Translation((q*math.cos(t),q*math.sin(t),-.01))@Matrix.Rotation(r.random()*6.28,4,'Z')@Matrix.Scale(sc_*r.uniform(.75,1.3),4)))
    return join(P)
assert all(len(o.data.uv_layers) for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('SM_')),'missing UVs'
for nm,m in(('Grass',mg),('GrassDry',md)):
    add(f'SM_{nm}_Tall',[patch(('tall','mid'),1,.5,60,1.5),patch(('tall','mid'),2,.62,24,1.75),patch(('tall',),2,.62,12,2.1)],[m]); add(f'SM_{nm}_Short',[patch(('mid','small','tiny'),1,.5,55,1.15),patch(('mid','small'),2,.6,20,1.3),patch(('mid',),2,.6,8,1.7)],[m])
for o in list(bpy.data.objects):
    if not o.users_collection or o is cam: bpy.data.objects.remove(o)
for _ in range(3): bpy.data.orphans_purge()
json.dump(LIB,open(f'{W}/w/lib_nature.json','w'),indent=1); bpy.ops.wm.save_as_mainfile(filepath=f'{W}/w/lib_nature.blend'); print('SAVED',len(LIB))
