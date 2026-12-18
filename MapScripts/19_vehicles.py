# The hill vehicles: a boxy seven-seat 4x4 and a hill pickup, right-hand drive. Original shapes, no maker's badges.
# blender -b --factory-startup --python 19_vehicles.py -- <folder of the Unity package> <preview prefix or ->
import bpy,bmesh,math,sys,os
from mathutils import Vector as V, Matrix as M
OUT,PREV=sys.argv[sys.argv.index('--')+1:][:2]
COL={'Paint':(.05,.06,.07),'Trim':(.02,.02,.022),'Glass':(.02,.03,.035),'Chrome':(.75,.76,.78),'Rubber':(.018,.018,.018),'Rim':(.42,.43,.45),'Lamp':(.95,.97,1),'Tail':(.55,.01,.01),'Amber':(.9,.32,.03),
     'Seat':(.10,.085,.07),'Inside':(.045,.045,.05),'Plate':(.55,.02,.02),'White':(.85,.85,.85),'Canvas':(.16,.19,.09),'Wood':(.30,.18,.09),'Blue':(.03,.10,.42)}
bpy.ops.wm.read_factory_settings(use_empty=True)
mats={}
for k,c in COL.items():
    m=bpy.data.materials.new('V_'+k); m.use_nodes=True; b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'); b.inputs['Base Color'].default_value=(*c,1)
    b.inputs['Metallic'].default_value={'Chrome':1,'Rim':.9,'Paint':.5}.get(k,0); b.inputs['Roughness'].default_value={'Paint':.22,'Glass':.04,'Chrome':.12,'Rim':.3,'Lamp':.1,'Tail':.15,'Amber':.2}.get(k,.65)
    if k=='Glass': b.inputs['Alpha'].default_value=.55
    if k=='Lamp': b.inputs['Emission Color'].default_value=(1,1,1,1); b.inputs['Emission Strength'].default_value=.6
    mats[k]=m
ORDER=list(COL)

class Part:
    def __init__(s,name,o=(0,0,0)): s.n=name; s.o=V(o); s.b=bmesh.new()
    def take(s,bm,mat,x=None):
        me=bpy.data.meshes.new('t')
        if mat is not None:
            for f in bm.faces: f.material_index=ORDER.index(mat)
        bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
        me.transform(M.Translation(-s.o)@(x or M()));
        if x is not None and x.determinant()<0: me.flip_normals()
        s.b.from_mesh(me); bpy.data.meshes.remove(me)
    def box(s,c,d,mat,rot=(0,0,0),bev=.012,seg=2,both=False,taper=None):
        for k in ((1,-1) if both else (1,)):
            bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1)
            for v in bm.verts:
                if taper and v.co.z>0: v.co.x*=taper[0]; v.co.y*=taper[1]
                v.co=V((v.co.x*d[0],v.co.y*d[1],v.co.z*d[2]))
            if bev: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=min(bev,min(d)*.45),segments=seg,profile=.5,affect='EDGES')
            from mathutils import Euler
            x=M.Translation(c)@Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()
            s.take(bm,mat,M.Scale(k,4,(1,0,0))@x)
    def tube(s,pts,r,mat,seg=12,both=False,square=None):
        for k in ((1,-1) if both else (1,)):
            bm=bmesh.new(); P=[V(p) for p in pts]; rings=[]; up=None
            for i,p in enumerate(P):
                t=((P[min(i+1,len(P)-1)]-p).normalized()+(p-P[max(i-1,0)]).normalized()).normalized()
                a=(t.cross(V((1,0,0))) if abs(t.x)<.9 else t.cross(V((0,0,1)))).normalized() if up is None else (up-t*up.dot(t)).normalized(); up=a; c=t.cross(a)
                if square: w,h=square; q=[(w,h),(-w,h),(-w,-h),(w,-h)]; rings.append([bm.verts.new(p+c*u+a*v) for u,v in q])
                else: rings.append([bm.verts.new(p+(a*math.cos(6.28318*j/seg)+c*math.sin(6.28318*j/seg))*r) for j in range(seg)])
            n=len(rings[0])
            for A,B in zip(rings,rings[1:]):
                for j in range(n): bm.faces.new((A[j],A[(j+1)%n],B[(j+1)%n],B[j]))
            bm.faces.new(rings[0]); bm.faces.new(rings[-1])
            if square: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=min(square)*.35,segments=2,profile=.5,affect='EDGES')
            s.take(bm,mat,M.Scale(k,4,(1,0,0)))
    def lathe(s,prof,mat,c=(0,0,0),seg=48,axis='X',closed=False):
        bm=bmesh.new(); R=[]
        for j in range(seg):
            a=6.283185*j/seg; row=[]
            for r,x in prof: row.append(bm.verts.new(V((x,math.cos(a)*r,math.sin(a)*r)) if axis=='X' else V((math.cos(a)*r,x,math.sin(a)*r)) if axis=='Y' else V((math.cos(a)*r,math.sin(a)*r,x))))
            R.append(row)
        for j in range(seg):
            A,B=R[j],R[(j+1)%seg]
            for i in range(len(prof)-(0 if closed else 1)): bm.faces.new((A[i],A[(i+1)%len(prof)],B[(i+1)%len(prof)],B[i]))
        bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); s.take(bm,mat,M.Translation(c))
    def sheet(s,pts,mat,both=False,n=6,bulge=.0,out=None):                      # a gently curved window
        for k in ((1,-1) if both else (1,)):
            a,b,c,d=[V(p) for p in pts]; nn=V(out) if out else (b-a).cross(d-a).normalized(); bm=bmesh.new()
            g=[[bm.verts.new(a.lerp(b,i/n).lerp(d.lerp(c,i/n),j/n)+nn*(bulge*math.sin(math.pi*i/n)*math.sin(math.pi*j/n))) for i in range(n+1)] for j in range(n+1)]
            for j in range(n):
                for i in range(n): bm.faces.new((g[j][i],g[j][i+1],g[j+1][i+1],g[j+1][i]))
            s.take(bm,mat,M.Scale(k,4,(1,0,0)))
    def text(s,t,at,size,mat,rot,font):
        cu=bpy.data.curves.new('t','FONT'); cu.body=t; cu.size=size; cu.extrude=.002; cu.align_x='CENTER'; cu.align_y='CENTER'
        if os.path.exists(font): cu.font=bpy.data.fonts.load(font,check_existing=True)
        o=bpy.data.objects.new('t',cu); bpy.context.collection.objects.link(o); bpy.context.view_layer.update(); me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bm=bmesh.new(); bm.from_mesh(me)
        from mathutils import Euler
        s.take(bm,mat,M.Translation(at)@Euler([math.radians(a) for a in rot]).to_matrix().to_4x4()); bpy.data.objects.remove(o)
    def join(s,o):                                                               # a finished Blender object
        me=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); me.transform(M.Translation(-s.o)@o.matrix_world); s.b.from_mesh(me)
    def done(s):
        me=bpy.data.meshes.new(s.n); s.b.to_mesh(me); s.b.free()
        for k in ORDER: me.materials.append(mats[k])
        for p in me.polygons: p.use_smooth=True
        me.set_sharp_from_angle(angle=math.radians(38)); uv=me.uv_layers.new(name='UVMap')
        for p in me.polygons:                                                    # simple box mapping, one unit = one metre
            ax=max(range(3),key=lambda i:abs(p.normal[i]))
            for l in p.loop_indices: c=me.vertices[me.loops[l].vertex_index].co; uv.data[l].uv=(c[(ax+1)%3],c[(ax+2)%3])
        used=sorted({p.material_index for p in me.polygons}); mp={u:i for i,u in enumerate(used)}; idx=[mp[p.material_index] for p in me.polygons]; me.materials.clear()
        for u in used: me.materials.append(mats[ORDER[u]])
        for p,i in zip(me.polygons,idx): p.material_index=i
        o=bpy.data.objects.new(s.n,me); o.location=s.o; bpy.context.collection.objects.link(o); m=o.modifiers.new('w','WEIGHTED_NORMAL'); m.keep_sharp=True; return o

def temp(bm,mat,name='b'):
    me=bpy.data.meshes.new(name); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    for k in ORDER: me.materials.append(mats[k])
    for p in me.polygons: p.material_index=ORDER.index(mat)
    o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); return o
def cutter(boxes=(),cyls=()):
    bm=bmesh.new()
    for c,d in boxes:
        r=bmesh.ops.create_cube(bm,size=1)
        for v in r['verts']: v.co=V((v.co.x*d[0]+c[0],v.co.y*d[1]+c[1],v.co.z*d[2]+c[2]))
    for c,r_,w in cyls: bmesh.ops.create_cone(bm,cap_ends=True,segments=40,radius1=r_,radius2=r_,depth=w,matrix=M.Translation(c)@M.Rotation(math.pi/2,4,'Y'))
    return temp(bm,'Trim','cut')
def cut(o,c,op='DIFFERENCE'):
    m=o.modifiers.new('b','BOOLEAN'); m.operation=op; m.object=c; m.solver='EXACT'; m.use_self=True
    bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier=m.name)
def soften(o,w=.012):
    m=o.modifiers.new('v','BEVEL'); m.width=w; m.segments=2; m.limit_method='ANGLE'; m.angle_limit=math.radians(32); m.use_clamp_overlap=True; m.harden_normals=False

def shell(S,mat='Paint'):                                                        # S: (y, half width, bottom, top)
    bm=bmesh.new(); R=[]
    for y,w,b,t in S:
        h=t-b; half=[(w-.13,b),(w-.05,b+.015),(w-.015,b+.09),(w,b+h*.30),(w+.004,b+h*.62),(w-.004,b+h*.66),(w-.012,b+h*.84),(w-.045,t-.035),(w-.12,t),(w*.45,t+.018)]
        ring=[(x,z) for x,z in half]+[(-x,z) for x,z in reversed(half)]; R.append([bm.verts.new((x,y,z)) for x,z in ring])
    n=len(R[0])
    for A,B in zip(R,R[1:]):
        for j in range(n): bm.faces.new((A[j],A[(j+1)%n],B[(j+1)%n],B[j]))
    bm.faces.new(R[0]); bm.faces.new(R[-1]); return temp(bm,mat,'shell')

def wheel(name,R,W,at):
    p=Part(name); h=W/2
    p.lathe([(R*.62,-h*.80),(R*.80,-h*1.02),(R*.93,-h*.98),(R*.975,-h*.80),(R*.985,0),(R*.975,h*.80),(R*.93,h*.98),(R*.80,h*1.02),(R*.62,h*.80)],'Rubber',seg=56)
    n=30
    for i in range(n):                                                           # off-road tread blocks
        a=6.283185*i/n
        for k,(x,w,off) in enumerate(((-h*.72,h*.46,0),(h*.72,h*.46,.5),(-h*.22,h*.34,.35),(h*.22,h*.34,.85))):
            bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); L=6.283185*R/n*(.62 if k<2 else .55)
            for v in bm.verts: v.co=V((v.co.x*w+x,v.co.y*L*(1 if v.co.z<0 else .82),v.co.z*.030+R*.992))
            p.take(bm,'Rubber',M.Rotation(a+6.283185*off/n,4,'X'))
    p.lathe([(R*.645,-h*.82),(R*.66,-h*.70),(R*.60,-h*.55),(R*.58,h*.40),(R*.64,h*.70),(R*.665,h*.80),(R*.64,h*.86),(R*.61,h*.74)],'Rim',seg=48)
    p.lathe([(0,h*.10),(R*.40,h*.08),(R*.585,h*.02)],'Trim',seg=32); p.lathe([(R*.36,-h*.1),(R*.42,-h*.1),(R*.42,h*.12),(R*.36,h*.12)],'Chrome',seg=32,closed=True)
    for i in range(6):
        for s in (-1,1):
            bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1)
            for v in bm.verts: t=v.co.z+.5; v.co=V((v.co.x*.028+h*(.62-.14*(1-t)),v.co.y*(.052-.012*t)*R/.4+s*(.018+.045*t)*R/.4,R*(.10+.52*t)))
            bmesh.ops.bevel(bm,geom=bm.edges[:],offset=.006,segments=1,affect='EDGES'); p.take(bm,'Rim',M.Rotation(6.283185*i/6,4,'X'))
    p.lathe([(0,h*.74),(R*.10,h*.73),(R*.15,h*.64),(R*.16,h*.30)],'Trim',seg=24)
    for i in range(5): a=6.283185*i/5; p.lathe([(0,h*.69),(.011,h*.69),(.012,h*.55)],'Chrome',(0,math.cos(a)*R*.19,math.sin(a)*R*.19),8)
    p.o=V(at); return p

def arc(c,r,a0,a1,n): return [(c[0],c[1]+r*math.cos(math.radians(a0+(a1-a0)*i/n)),c[2]+r*math.sin(math.radians(a0+(a1-a0)*i/n))) for i in range(n+1)]
def rounded(p,c,d,mat,**k): p.box(c,d,mat,bev=min(d)*.35,seg=3,**k)
NIR='C:/Windows/Fonts/Nirmala.ttc'
NIR=NIR if os.path.exists(NIR) else 'C:/Windows/Fonts/Nirmala.ttf'

def vehicle(T):
    suv=T=='Hill4x4'; hf,hr,R,tw=(1.36,-1.36,.405,.265) if suv else (1.52,-1.50,.39,.25); track=.775 if suv else .74
    zb=.46; belt=1.14 if suv else 1.12; rz=1.90 if suv else 1.84; W=.905 if suv else .86
    rear=-2.16 if suv else -.42; cowl=.98 if suv else 1.08; at=.44 if suv else .56; nose=2.14 if suv else 2.30; top=.70 if suv else .675
    body=Part('Car_Body'); door=Part('Car_Door',(W-.03,cowl-.06,.85)); steer=Part('Car_Steer',(.36,cowl-.46,1.03))
    S=[(rear,W-.045,zb+.04,belt),(rear+.05,W-.005,zb,belt),(rear+.5,W,zb,belt),(0,W,zb,belt),(cowl,W,zb,belt),(cowl+.08,W-.002,zb,belt-.005),(hf+.2,W-.008,zb,belt-.035),(nose-.14,W-.035,zb+.03,belt-.085),(nose-.03,W-.075,zb+.06,belt-.125),(nose,W-.12,zb+.10,belt-.17)]
    b=shell(S); di=W-.085
    cut(b,cutter([((0,(rear+cowl)/2,(.60+1.5)/2),(di*2,cowl-rear-.16,.90))]))                       # the cabin
    arches=[((s*(W-.10),y,R+.005),R+.085,.5) for s in (1,-1) for y in ((hf,hr) if suv else (hf,))]
    cut(b,cutter(cyls=arches)); cut(b,cutter([((0,nose+.02,.80),(1.16,.12,.20))]))                  # wheel arches and grille opening
    y0,y1=(-.12,cowl-.04) if suv else (-.10,cowl-.04); dz0=zb+.10
    g=.004; grooves=[]
    def ring(x,ya,yb,za,zb_): return [((x,(ya+yb)/2,za),(.05,yb-ya,g*2)),((x,ya,(za+zb_)/2),(.05,g*2,zb_-za)),((x,yb,(za+zb_)/2),(.05,g*2,zb_-za))]
    for s in (1,-1):
        if s<0: grooves+=ring(s*W,y0,y1,dz0,belt+.1)
        if suv: grooves+=ring(s*W,-.98,y0-.0001,dz0,belt+.1)
        grooves.append(((s*(W-.10),(cowl+nose)/2+.02,belt-.015),(g*2,nose-cowl-.12,.08)))           # bonnet shut lines
    grooves.append(((0,cowl+.05,belt+.01),(W*2-.2,g*2,.05)))
    cut(b,cutter(grooves))
    box=[((W-.02,(y0+y1)/2,(dz0+belt+.3)/2),(.20,y1-y0,belt+.3-dz0))]
    d=b.copy(); d.data=b.data.copy(); bpy.context.collection.objects.link(d); cut(d,cutter(box),'INTERSECT')
    cut(b,cutter([(box[0][0],(.24,y1-y0+.012,box[0][1][2]+.012))]))
    soften(b,.010); soften(d,.006); bpy.context.view_layer.update(); body.join(b); door.join(d)

    # pillars, roof and glass. x follows the lean of the cabin
    X=lambda z,i=0.: (W-.055)+(top-(W-.055))*(z-belt)/(rz-.05-belt)-i
    zt=rz-.055; A0,A1=V((X(belt),cowl+.02,belt-.01)),V((X(zt),at,zt)); re=rear+.06; rt=rear+.13 if suv else rear+.10
    P=lambda p,a,c,w,m='Paint',both=True: p.tube([a,c],0,m,both=both,square=(.026,w))
    P(body,A0,A1,.036); P(body,(X(belt),re,belt-.02),(X(zt),rt,zt),.06)
    rail=lambda ya,yb,p=body,m='Paint',both=True: p.tube([(X(zt-.01),ya,zt-.01),(X(zt-.01),yb,zt-.01)],0,m,both=both,square=(.024,.030))
    rail(at,rt)
    pill=(-.15,-.98) if suv else (-.12,)
    for y in pill: P(body,(X(belt)-.012,y,belt-.02),(X(zt)-.012,y,zt),.045,'Trim')
    secs=[(at+.05,top-.03,.0),(at-.04,top+.01,.028),(at-.35,top+.018,.05),((at+rt)/2,top+.02,.058),(rt+.10,top+.015,.045),(rt-.05,top-.01,.02)]
    bm=bmesh.new(); rr=[]
    for y,w,h in secs:
        half=[(0,zt-.03),(w-.03,zt-.03),(w,zt-.005),(w-.004,zt+.02+h*.3),(w-.05,zt+.025+h*.75),(w*.55,zt+.03+h),(0,zt+.035+h)]
        ringp=half+[(-x,z) for x,z in reversed(half[1:-1])]; rr.append([bm.verts.new((x,y,z)) for x,z in ringp])
    for A,B in zip(rr,rr[1:]):
        for j in range(len(A)): bm.faces.new((A[j],A[(j+1)%len(A)],B[(j+1)%len(A)],B[j]))
    bm.faces.new(rr[0]); bm.faces.new(rr[-1]); body.take(bm,'Paint')
    i=.016
    body.sheet([(-X(belt,i+.01),cowl+.015,belt),(X(belt,i+.01),cowl+.015,belt),(X(zt,i+.01),at+.0,zt),(-X(zt,i+.01),at+.0,zt)],'Glass',bulge=.035,out=(0,.8,.6),n=8)
    spans=[(-.10,None)]+([(-.93,-.20),(rear+.18,-1.03)] if suv else [])
    for k,(ya,yb) in enumerate(spans):
        if yb is None: q=[(X(belt,i),ya,belt),(X(belt,i),cowl-.03,belt),(X(zt,i),at-.05,zt),(X(zt,i),ya,zt)]; door.sheet(q,'Glass',bulge=.012,out=(1,0,.1)); body.sheet([(-x,y,z) for x,y,z in q],'Glass',bulge=.012,out=(-1,0,.1))
        else: body.sheet([(X(belt,i),ya,belt),(X(belt,i),yb,belt),(X(zt,i),yb,zt),(X(zt,i),ya,zt)],'Glass',both=True,bulge=.012,out=(1,0,.1))
    body.sheet([(X(belt,.05),re-.012,belt+.02),(-X(belt,.05),re-.012,belt+.02),(-X(zt,.04),rt-.012,zt-.02),(X(zt,.04),rt-.012,zt-.02)],'Glass',bulge=.02,out=(0,-1,.1))
    door.tube([(X(belt)+.004,y1-.02,belt-.004),(X(belt)+.004,y0+.02,belt-.004)],0,'Trim',square=(.010,.012)); body.tube([(-X(belt)-.004,y1-.02,belt-.004),(-X(belt)-.004,re+.1,belt-.004)],0,'Trim',square=(.010,.012))
    if suv: body.tube([(X(belt)+.004,y0-.03,belt-.004),(X(belt)+.004,re+.1,belt-.004)],0,'Trim',square=(.010,.012))
    # handles, mirrors, mouldings, steps
    for s,p in ((1,door),(-1,body)):
        rounded(p,(s*(W+.014),y0+.12,belt-.14),(.026,.17,.034),'Chrome'); p.box((s*(W+.004),y0+.12,belt-.145),(.012,.12,.06),'Trim',bev=.004)
        p.tube([(s*(W-.06),cowl-.10,belt+.01),(s*(W+.07),cowl-.12,belt+.07)],.014,'Trim',8); rounded(p,(s*(W+.135),cowl-.12,belt+.13),(.20,.085,.16),'Paint'); p.box((s*(W+.135),cowl-.166,belt+.13),(.165,.006,.125),'Chrome',bev=.002)
        rounded(p,(s*(W+.135),cowl-.076,belt+.10),(.10,.012,.02),'Amber'); p.box((s*(W+.006),(y0+y1)/2,.74),(.022,y1-y0-.02,.085),'Trim',bev=.006)
    if suv:
        for s in (1,-1): rounded(body,(s*(W+.014),-.86,belt-.14),(.026,.17,.034),'Chrome'); body.box((s*(W+.006),-.56,.74),(.022,.80,.085),'Trim',bev=.006)
    body.tube([(W+.02,hf-.56,.44),(W+.065,hf-.62,.40),(W+.065,(hr+.62) if suv else -.30,.40),(W+.02,(hr+.56) if suv else -.24,.44)],.034,'Trim',12,both=True)
    for y in ((hf,hr) if suv else (hf,)):                                        # wheel arch flares
        for s in (1,-1): body.tube(arc((s*(W+.012),y,R+.005),R+.105,-6,186,22),0,'Trim',square=(.032,.030))
    # face: grille, lamps, bumper
    gz,gy=.80,nose-.03; body.box((0,gy-.05,gz),(1.14,.04,.21),'Inside',bev=.004)
    nb=9 if suv else 0
    for k in range(nb): x=(k-(nb-1)/2)*.118; body.box((x,gy+.012,gz),(.040,.035,.185),'Chrome',rot=(0,10 if x>0 else -10 if x<0 else 0,0),bev=.010)
    if not suv:
        for k in range(4): body.box((0,gy+.01,gz-.07+.047*k),(1.10,.030,.018),'Chrome' if k in (0,3) else 'Trim',bev=.006)
        rounded(body,(0,gy+.025,gz),(.12,.02,.07),'Chrome')
    body.tube([(-.585,gy+.015,gz-.11),(.585,gy+.015,gz-.11),(.60,gy+.015,gz),(.585,gy+.015,gz+.11),(-.585,gy+.015,gz+.11),(-.60,gy+.015,gz),(-.585,gy+.015,gz-.11)],.011,'Chrome',8)
    for s in (1,-1):
        body.box((s*(W-.16),nose-.055,.835),(.25,.11,.20),'Trim',rot=(0,0,-s*14),bev=.03,seg=3)
        for k,(dx,r) in enumerate(((-.052,.062),(.062,.050))):
            c=(s*(W-.16+dx),nose+.006-(.016 if dx>0 else 0),.84); body.lathe([(r,.0),(r+.008,.012),(r+.008,-.03),(r,-.03)],'Chrome',c,28,'Y',closed=True); body.lathe([(0,.012),(r*.7,.008),(r,-.004)],'Lamp',c,28,'Y')
        body.box((s*(W-.10),nose-.075,.715),(.17,.09,.035),'Amber',rot=(0,0,-s*16),bev=.01)
    rounded(body,(0,nose+.02,.545),(W*2-.10,.22,.23),'Trim'); body.box((0,nose+.125,.50),(.92,.03,.11),'Rim',rot=(-18,0,0),bev=.012)
    for s in (1,-1): body.box((s*(W-.02),nose-.17,.545),(.10,.34,.22),'Trim',bev=.04,seg=3); body.lathe([(.056,.0),(.062,.012),(.062,-.02),(.056,-.02)],'Chrome',(s*.62,nose+.135,.56),24,'Y',closed=True); body.lathe([(0,.01),(.056,.0)],'Lamp',(s*.62,nose+.135,.56),24,'Y')
    body.tube([(-.46,nose+.14,.47),(-.46,nose+.21,.66),(-.40,nose+.20,.90),(-.30,nose+.17,.985),(.30,nose+.17,.985),(.40,nose+.20,.90),(.46,nose+.21,.66),(.46,nose+.14,.47)],.030,'Trim',12)   # bull bar
    body.tube([(-.45,nose+.205,.72),(.45,nose+.205,.72)],.024,'Trim',12)
    for s in (1,-1): body.lathe([(0,.052),(.075,.05),(.083,.038),(.083,-.02),(.05,-.05),(0,-.052)],'Trim',(s*.21,nose+.19,1.07),24,'Y'); body.lathe([(0,.058),(.070,.053)],'Lamp',(s*.21,nose+.19,1.07),24,'Y')
    body.box((0,nose+.135,.60),(.44,.012,.12),'Plate',bev=.004); body.text('सगरमाथा १',(0,nose+.143,.60),.075,'White',(90,0,180),NIR)
    if suv: body.box((0,(cowl+nose)/2-.05,belt-.005),(.46,.36,.085),'Paint',taper=(.8,.85),bev=.028,seg=3,rot=(-3,0,0)); body.box((0,(cowl+nose)/2+.125,belt-.012),(.36,.02,.036),'Trim',bev=.006)   # bonnet scoop
    for x in (-.28,.30): body.tube([(x,cowl+.07,belt+.015),(x-.28,cowl-.05,belt+.135)],.007,'Trim',6)
    body.box((0,cowl+.075,belt+.0),(W*1.7,.09,.03),'Trim',bev=.01)
    # snorkel on the left
    body.tube([(-(W-.02),cowl+.30,belt-.12),(-(W+.045),cowl+.22,belt-.04),(-(W+.03),cowl+.03,belt+.10),(-(X(zt)+.05),at+.07,zt),(-(X(zt)+.05),at+.05,zt+.11)],.034,'Trim',12); rounded(body,(-(X(zt)+.05),at+.075,zt+.16),(.085,.12,.11),'Trim')
    # inside
    fl=.60; body.box((0,(rear+cowl)/2,fl-.01),(di*2+.02,cowl-rear-.12,.03),'Inside',bev=0)
    body.box((0,cowl-.16,.97),(di*2,.34,.24),'Inside',rot=(8,0,0),bev=.05,seg=3); body.box((0,cowl-.34,.93),(.28,.03,.20),'Trim',bev=.01); body.box((.36,cowl-.34,1.04),(.34,.10,.12),'Trim',rot=(20,0,0),bev=.03); body.box((0,cowl-.62,.70),(.20,.70,.20),'Inside',bev=.03)
    body.tube([(.02,cowl-.50,.78),(.02,cowl-.54,.95)],.010,'Chrome',8); body.lathe([(0,.03),(.022,.018),(.026,0),(.018,-.02),(0,-.026)],'Trim',(.02,cowl-.545,.965),12,'Z')
    def seat(x,y,w,thin=False):
        rounded(body,(x,y+.02,.78),(w,.50,.16),'Seat'); body.box((x,y,.66),(w*.8,.40,.12),'Trim',bev=.01)
        body.box((x,y-.27,1.07),(w,.10 if thin else .13,.56),'Seat',rot=(12,0,0),bev=.045,seg=3); body.box((x,y-.345,1.43),(.25,.08,.15),'Seat',rot=(12,0,0),bev=.03,seg=3)
        for k in (-1,1): body.box((x+k*w*.43,y-.235,1.05),(.07,.10,.46),'Trim',rot=(12,0,0),bev=.03,seg=2)
    sy=cowl-.96; seat(.36,sy,.50,True); seat(-.36,sy,.50,True)
    if suv: rounded(body,(0,-.78,.78),(1.36,.50,.16),'Seat'); body.box((0,-1.05,1.07),(1.36,.13,.58),'Seat',rot=(12,0,0),bev=.045,seg=3); [body.box((x,-1.12,1.43),(.24,.08,.14),'Seat',rot=(12,0,0),bev=.03) for x in (-.42,0,.42)]
    tilt=M.Rotation(math.radians(-62),4,'X')                                     # steering wheel
    q=Part('x'); q.lathe([(.185+.016*math.cos(a*.5236),.016*math.sin(a*.5236)) for a in range(12)],'Trim',(0,0,0),36,'Z',closed=True); rounded(q,(0,0,-.015),(.12,.10,.04),'Trim')
    for a in (0,120,240): q.tube([(0,0,-.012),(math.sin(math.radians(a+180))*.18,math.cos(math.radians(a+180))*.18,0)],.013,'Rim',8)
    steer.b.from_mesh((lambda me:(q.b.to_mesh(me),me.transform(M.Rotation(math.radians(62),4,'X')),me)[2])(bpy.data.meshes.new('q')))
    body.tube([(.36,cowl-.22,.93),(.36,cowl-.45,1.02)],.025,'Trim',10)
    # under the car
    for y in (hf,hr): body.tube([(-track+.08,y,R),(track-.08,y,R)],.045,'Trim',12); body.lathe([(0,.14),(.09,.11),(.13,0),(.09,-.11),(0,-.14)],'Trim',(.12,y,R),16,'Y')
    end=rear if suv else -2.46
    body.box((0,(hf+end)/2-.1,.47),(.80,hf-end-.3,.10),'Trim',bev=.02); body.tube([(-.50,0,.42),(-.52,end+.5,.43),(-.60,end+.02,.42)],.028,'Rim',10)
    for s in (1,-1):
        for y in (hf,hr): body.box((s*track,y-R-.10,.40),(.24,.012,.30),'Trim',bev=.003)
        body.box((s*(W-.26),hf,.76),(.30,.98,.02),'Trim',bev=0)
    if suv:                                                                      # roof basket with luggage, spare wheel, back door
        z=rz+.095
        for s in (1,-1): body.tube([(s*.60,at-.22,rz+.0),(s*.60,at-.22,z),(s*.60,rt+.22,z),(s*.60,rt+.22,rz+.0)],.016,'Trim',10); body.tube([(s*.60,at-.22,z+.13),(s*.60,rt+.22,z+.13)],.014,'Trim',10)
        for k in range(9): y=at-.24+(rt-at+.46)*k/8; body.tube([(-.60,y,z),(.60,y,z)],.010,'Trim',8); [body.tube([(s*.60,y,z),(s*.60,y,z+.13)],.009,'Trim',6) for s in (1,-1)]
        for y in (at-.24,rt+.22): body.tube([(-.60,y,z+.13),(.60,y,z+.13)],.014,'Trim',10)
        body.box((0,at-.16,z+.19),(.98,.055,.075),'Trim',bev=.015)
        for k in range(10): body.box(((k-4.5)*.093,at-.128,z+.19),(.080,.012,.055),'Lamp',bev=.004)
        rounded(body,(-.18,-1.30,z+.17),(.66,.78,.30),'Canvas'); rounded(body,(.36,-1.42,z+.14),(.28,.48,.22),'Plate'); body.lathe([(0,-.36),(.10,-.35),(.115,-.30),(.115,.30),(.10,.35),(0,.36)],'Blue',(0,-.74,z+.13),20)
        for x in (-.36,-.02): body.tube([(x,-.91,z+.01),(x,-.915,z+.325),(x,-1.69,z+.325),(x,-1.695,z+.01)],.010,'Amber',6)
        w=wheel('sp',.385,.24,(0,0,0)); me=bpy.data.meshes.new('sp'); w.b.to_mesh(me); me.transform(M.Translation((.10,rear-.14,.93))@M.Rotation(-math.pi/2,4,'Z')); body.b.from_mesh(me); body.box((.10,rear-.02,.93),(.26,.10,.26),'Trim',bev=.02)
        rounded(body,(0,rear-.03,.53),(W*2-.08,.20,.19),'Trim'); body.box((-.62,rear-.012,.80),(.36,.012,.11),'Plate',bev=.004); body.text('सगरमाथा १',(-.62,rear-.020,.80),.062,'White',(90,0,0),NIR)
        for s in (1,-1): body.box((s*(W-.075),rear+.035,1.02),(.11,.10,.34),'Tail',bev=.025,seg=3); body.box((s*(W-.072),rear+.033,1.26),(.085,.09,.11),'Amber',bev=.02,rot=(0,-s*9,0)); body.box((s*(W-.075),rear+.03,.81),(.10,.10,.06),'Lamp',bev=.015)
        body.box((.66,rear-.012,belt-.15),(.14,.03,.035),'Chrome',bev=.01)
    else:                                                                        # load bed with slatted sides, sacks and crates
        y0b,y1b=rear-.07,-2.46; m=(y0b+y1b)/2; L=y0b-y1b; BW=.86; z=.86
        body.box((0,m,z),(BW*2,L,.07),'Trim',bev=.01); [body.box((0,y0b-.15-k*(L-.3)/5,z-.08),(BW*1.9,.07,.10),'Trim',bev=.01) for k in range(6)]
        for s in (1,-1):
            body.box((s*BW,m,z+.20),(.035,L,.36),'Paint',bev=.010)
            for k in range(8): body.box((s*(BW+.022),y0b-.10-k*(L-.2)/7,z+.20),(.018,.045,.34),'Paint',bev=.006)
            body.box((s*(BW+.034),m,z+.385),(.05,L,.035),'Paint',bev=.010)
            for k in range(4): body.tube([(s*(BW-.01),y0b-.06-k*(L-.12)/3,z+.38),(s*(BW-.01),y0b-.06-k*(L-.12)/3,z+.80)],.017,'Blue',8)
            for zz in (.60,.80): body.tube([(s*(BW-.01),y0b-.06,z+zz),(s*(BW-.01),y1b+.06,z+zz)],.017,'Blue',8)
            body.box((s*(BW-.12),y1b-.02,z-.10),(.22,.05,.10),'Tail',bev=.015); body.box((s*(BW-.32),y1b-.02,z-.10),(.13,.05,.10),'Amber',bev=.015); body.box((s*track,hr,.83),(.30,.95,.02),'Trim',bev=0)
        for yy in (y0b-.02,y1b+.0): body.box((0,yy,z+.20),(BW*2,.035,.36),'Paint',bev=.010)
        for x in (-.42,0,.42): body.tube([(x,y0b-.03,z+.36),(x,y0b-.03,rz+.10)],.017,'Blue',8)
        body.tube([(-BW+.02,y0b-.03,z+.36),(-BW+.06,y0b-.03,rz+.10),(BW-.06,y0b-.03,rz+.10),(BW-.02,y0b-.03,z+.36)],.020,'Blue',10)
        import random; random.seed(4)
        for k in range(9): x,y=-.52+.52*(k%3),y0b-.36-.62*(k//3); body.box((x,y,z+.14+random.uniform(0,.02)),(.50,.58,.23),'Canvas' if k%2 else 'Seat',rot=(0,0,random.uniform(-5,5)),bev=.09,seg=4)
        for k in range(3): body.box((-.40+.42*k,y0b-.55-.30*k,z+.40),(.46,.52,.25),'White' if k!=1 else 'Canvas',rot=(random.uniform(-4,4),0,random.uniform(-14,14)),bev=.09,seg=4)
        body.box((.35,y1b+.36,z+.45),(.50,.42,.34),'Wood',bev=.006,rot=(0,0,8))
        for s in (1,-1): body.box((s*(W+.0055),(rear+cowl)/2+.05,1.0),(.006,0.0+cowl-rear-.28,.035),'Blue',bev=.001) if s<0 else door.box((W+.0055,(y0+y1)/2,1.0),(.006,y1-y0-.02,.035),'Blue',bev=.001)
        body.box((0,y1b-.03,.60),(.44,.012,.12),'Plate',bev=.004); body.text('सगरमाथा २',(0,y1b-.038,.60),.075,'White',(90,0,0),NIR); body.box((0,y1b+.02,.60),(1.3,.06,.09),'Trim',bev=.015)
        rounded(body,(0,at-.15,rz+.02),(.60,.10,.07),'Amber')
    # door inside panel
    door.box((W-.075,(y0+y1)/2,.86),(.03,y1-y0-.05,.46),'Inside',bev=.01); door.box((W-.105,(y0+y1)/2-.05,.92),(.05,.42,.05),'Seat',bev=.015)
    w=wheel('Car_Wheel',R,tw,(track,hf,R)); w2=Part('Car_Back',(0,hr,R)); w2.box((0,hr,R),(.02,.02,.02),'Trim',bev=0)
    obs=[p.done() for p in (body,door,steer,w,w2)]
    for o in list(bpy.data.objects):
        if o.name.startswith(('shell','cut')): bpy.data.objects.remove(o)
    tot=sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in obs); print(T,'triangles',tot,{o.name:sum(len(f.vertices)-2 for f in o.data.polygons) for o in obs})
    for o in obs:
        q=o.copy(); q.data=o.data.copy(); q.name=o.name+'_LOD1'; q.data.name=q.name; bpy.context.collection.objects.link(q); m_=q.modifiers.new('d','DECIMATE'); m_.ratio=.16; o.name+='_LOD0'; o.data.name=o.name
    bpy.ops.object.select_all(action='DESELECT'); sel=[o for o in bpy.data.objects if o.name.startswith('Car_')]
    for o in sel: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/Models/SM_{T}.fbx',use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',use_mesh_modifiers=True,bake_anim=False,mesh_smooth_type='OFF')
    if PREV!='-':
        sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.use_denoising=True
        if not sc.world:
            wd=bpy.data.worlds.new('w'); sc.world=wd; wd.use_nodes=True; n=wd.node_tree.nodes.new('ShaderNodeTexEnvironment'); n.image=bpy.data.images.load(f'{OUT}/Textures/Sky.hdr'); wd.node_tree.links.new(n.outputs[0],next(x for x in wd.node_tree.nodes if x.type=='BACKGROUND').inputs[0])
            bpy.ops.mesh.primitive_plane_add(size=60); gm=bpy.data.materials.new('g'); gm.use_nodes=True; next(x for x in gm.node_tree.nodes if x.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.22,.19,.15,1); bpy.context.object.data.materials.append(gm)
            cd=bpy.data.cameras.new('c'); cd.lens=50; c=bpy.data.objects.new('cam',cd); sc.collection.objects.link(c); sc.camera=c
        sc.render.resolution_x=1100; sc.render.resolution_y=700; c=bpy.data.objects['cam']; ex=[]
        lod0=[o for o in sel if o.name.endswith('LOD0')]
        for o in sel: o.hide_render=o.name.endswith('LOD1') or 'Back' in o.name
        wo=next(o for o in lod0 if 'Wheel' in o.name)
        for x,y,f in ((-track,hf,-1),(track,hr,1),(-track,hr,-1)): q=wo.copy(); q.location=(x,y,R); q.scale=(f,1,1); q.name='ex'; bpy.context.collection.objects.link(q); ex.append(q)
        for k,l in enumerate(((4.6,5.2,1.9),(-5.4,-4.6,2.2),(6.5,.3,1.3))):
            c.location=l; c.rotation_euler=(V((0,-.05,.95))-V(l)).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f'{PREV}{T}{k}.png'; bpy.ops.render.render(write_still=True)
        for q in ex: bpy.data.objects.remove(q)
    for o in sel: bpy.data.objects.remove(o)
vehicle('Hill4x4'); vehicle('Pickup'); print('DONE')
