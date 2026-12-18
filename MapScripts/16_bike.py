"""Crossfire Tracker 250 style trail bike. Forward = +Y, metres, ground at z 0. args: <Namche folder> <preview prefix or ->"""
import bpy, bmesh, sys, math, numpy as np
from mathutils import Vector as V, Matrix
OUT, PREV = sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
# ------------------------------------------------ one small atlas = one material for the whole bike
COL={ # name: (linear colour, metal, smoothness, emission)
 'plastic':((.016,.016,.018),0,.45,0),'gloss':((.008,.008,.010),0,.88,0),'red':((.62,.020,.008),0,.80,0),'rim':((.60,.022,.012),.35,.72,0),
 'steel':((.56,.56,.57),1,.72,0),'engine':((.030,.030,.032),.55,.50,0),'pipe':((.50,.36,.22),1,.68,0),'rubber':((.013,.013,.013),0,.12,0),
 'alu':((.62,.63,.65),1,.58,0),'seat':((.060,.062,.066),0,.22,0),'lens':((.85,.90,1.0),0,.95,1),'orange':((.95,.28,.01),0,.85,.15),
 'tail':((.65,.01,.01),0,.85,.5),'mirror':((.85,.87,.9),1,.97,0),'darklens':((.02,.02,.025),.2,.95,0),'fin':((.055,.055,.058),.7,.45,0)}
KEYS=list(COL); S=1024; C=128
alb=np.zeros((S,S,3),'f4'); msk=np.zeros((S,S,4),'f4'); emi=np.zeros((S,S,3),'f4'); msk[...,1]=1
srgb=lambda a: np.where(a<.0031308,a*12.92,1.055*np.power(np.maximum(a,1e-6),1/2.4)-.055)
def uvc(k): i=KEYS.index(k); return ((i%8+.5)*C/S, 1-(i//8+.5)*C/S-.5)          # swatches: third quarter of the picture
for i,k in enumerate(KEYS):
    c,m,s,e=COL[k]; r=S//2+(i//8)*C; q=(i%8)*C; alb[r:r+C,q:q+C]=srgb(np.array(c)); msk[r:r+C,q:q+C]=(m,1,.5,s); emi[r:r+C,q:q+C]=srgb(np.array(c)*e)
import OpenImageIO as oiio
def buf(a): a=np.ascontiguousarray(a.astype('f4')); b=oiio.ImageBuf(oiio.ImageSpec(a.shape[1],a.shape[0],a.shape[2],oiio.FLOAT)); b.set_pixels(b.roi,a); return b
# tank panel art, 512 x 512 per side. left picture = right side of the bike (front is on the right)
yy,xx=np.mgrid[0:512,0:512]/512.
for side in (0,1):
    u=xx if side==0 else 1-xx                                              # u: 0 = rear, 1 = front
    art=np.zeros((512,512,3),'f4')+srgb(np.array((.010,.010,.012)))
    d=u*.55+yy; red=(d>.80)&(d<1.18); art[red]=srgb(np.array((.62,.020,.008)))
    art[(d>1.195)&(d<1.215)]=.85; art[(d>.765)&(d<.782)]=.85
    for k in range(3): art[(d>1.25+k*.045)&(d<1.272+k*.045)]=srgb(np.array((.62,.02,.008)))
    import os; t=oiio.ImageBuf(os.path.join(os.path.dirname(os.path.abspath(__file__)),f'bike_text{side}.png')).get_pixels(oiio.FLOAT)[...,:1]; art=art*(1-t)+.93*t
    alb[0:512,side*512:side*512+512]=art; msk[0:512,side*512:side*512+512]=(0,1,.5,.84)
def save(a,n):
    b=buf(a); b.set_write_format(oiio.UINT8); assert b.write(f'{OUT}/Textures/{n}.png'),b.geterror()
save(alb,'T_Bike_D'); save(msk,'T_Bike_Mask'); save(emi,'T_Bike_E')
mat=bpy.data.materials.new('M_Bike')
# ------------------------------------------------ geometry helpers
class Part:
    def __init__(s,name,org): s.n=name; s.o=V(org); s.bm=bmesh.new(); s.uv=s.bm.loops.layers.uv.new('UVMap')
    def paint(s,fs,k):
        c=uvc(k)
        for f in fs:
            f.smooth=True
            for l in f.loops: l[s.uv].uv=c
    def grid(s,rings,k,cap=True,loop=True):
        vs=[[s.bm.verts.new(p) for p in r] for r in rings]; fs=[]; n=len(rings[0])
        for a,b in zip(vs,vs[1:]):
            for i in range(n if loop else n-1): fs.append(s.bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i])))
        if cap and loop: fs+=[s.bm.faces.new(vs[0][::-1]),s.bm.faces.new(vs[-1])]
        s.paint(fs,k); return fs
    def tube(s,pts,r,k,n=10,smooth=0):
        pts=[V(p) for p in pts]
        if smooth:                                                         # Catmull-Rom
            q=[]; P=[2*pts[0]-pts[1]]+pts+[2*pts[-1]-pts[-2]]
            for i in range(1,len(P)-2):
                for t in np.arange(0,1,1/smooth):
                    a,b,c,d=P[i-1:i+3]; q.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
            pts=q+[pts[-1]]
        r=r if hasattr(r,'__len__') else [r]*len(pts); up=None; rings=[]
        for i,p in enumerate(pts):
            d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
            up=(up-d*up.dot(d)).normalized() if up else d.orthogonal().normalized(); w=d.cross(up)
            rings.append([p+(up*math.cos(2*math.pi*j/n)+w*math.sin(2*math.pi*j/n))*r[i*(len(r)-1)//max(1,len(pts)-1)] for j in range(n)])
        return s.grid(rings,k)
    def lathe(s,c,axis,prof,k,n=24,closed=False,a0=0,a1=2*math.pi):
        """prof: (offset along axis, radius)"""
        ax=V(axis).normalized(); u=ax.orthogonal().normalized(); 
        if abs(ax.x)>.9: u=V((0,1,0))
        w=ax.cross(u); c=V(c)
        rings=[[c+ax*o+(u*math.cos(2*math.pi*j/n)+w*math.sin(2*math.pi*j/n))*max(r,1e-4) for j in range(n)] for o,r in prof]
        if closed: rings.append(rings[0]); 
        return s.grid(rings,k,cap=not closed)
    def box(s,c,size,k,rot=None,bev=.006):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); M=Matrix.Translation(c)@(rot.to_4x4() if rot else Matrix())@Matrix.Diagonal((*size,1)); bm.transform(M)
        if bev: bmesh.ops.bevel(bm,geom=bm.edges[:],offset=bev,segments=2,affect='EDGES',profile=.6)
        m={v:s.bm.verts.new(v.co) for v in bm.verts}; fs=[s.bm.faces.new([m[v] for v in f.verts]) for f in bm.faces]; s.paint(fs,k); bm.free(); return fs
    def both(s,f):
        for k in (1,-1): f(k)
    def done(s):
        bm=s.bm; bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
        for e in bm.edges:
            if len(e.link_faces)==2 and e.calc_face_angle(0)>math.radians(38): e.smooth=False
        bm.transform(Matrix.Translation(-s.o)); me=bpy.data.meshes.new(s.n); bm.to_mesh(me); bm.free(); me.materials.append(mat)
        o=bpy.data.objects.new(s.n,me); o.location=s.o; bpy.context.collection.objects.link(o); return o
FH=V((0,.735,.345)); RH=V((0,-.715,.325)); ST=V((0,-math.sin(math.radians(27)),math.cos(math.radians(27)))); FW=V((0,ST.z,-ST.y))
STEER=FH-FW*.045+ST*.64
parts=[]
# ------------------------------------------------ wheels
def wheel(name,hub,R,tw,disc):
    p=Part(name,hub); rr=R-.062; h=hub; X=(1,0,0)
    prof=[(math.sin(a)*tw/2*(1.0 if abs(math.sin(a))<.97 else .98),rr+.004+(R-.012-rr)*(.5+.5*math.cos(a))) for a in np.linspace(-math.pi*.93,math.pi*.93,17)]
    p.lathe(h,X,prof,'rubber',56,closed=True)
    n=40
    for i in range(n):
        for off,wd,ln,ph in ((0,.30,.60,0),(.31,.24,.55,.5),(-.31,.24,.55,.5),(.45,.12,.5,0),(-.45,.12,.5,0)):
            a=2*math.pi*(i+ph)/n; drop=(abs(off)/.5)**2.2*.030; rad=V((0,math.cos(a),math.sin(a))); tan=V((0,-math.sin(a),math.cos(a)))
            tilt=off*1.5; ex=V((1,0,0))*math.cos(tilt)-rad*math.sin(tilt); up=ex.cross(tan)*-1
            if up.dot(rad)<0: up=-up
            M=Matrix((ex,tan,up)).transposed(); p.box(h+rad*(R-.007-drop)+V((off*tw,0,0)),(wd*tw,ln*2*math.pi*R/n,.016),'rubber',M,bev=0)
    w=tw*.36
    p.lathe(h,X,[(-w,rr+.012),(-w,rr-.004),(-w*.7,rr-.012),(0,rr-.022),(w*.7,rr-.012),(w,rr-.004),(w,rr+.012),(w*.6,rr+.002),(-w*.6,rr+.002)],'rim',56,closed=True)
    p.lathe(h,X,[(-.062,.012),(-.062,.030),(-.050,.048),(-.030,.030),(.030,.030),(.050,.048),(.062,.030),(.062,.012)],'alu',20)
    for i in range(36):
        sd=1 if i%2 else -1; a=2*math.pi*i/36; b=a+(.42 if (i//2)%2 else -.42)
        p.tube([h+V((sd*.044,math.cos(b)*.044,math.sin(b)*.044)),h+V((sd*.004,math.cos(a)*(rr-.016),math.sin(a)*(rr-.016)))],.0021,'steel',4)
    dx=-.075; p.lathe(h,X,[(dx-.002,disc),(dx+.002,disc),(dx+.002,disc*.72),(dx-.002,disc*.72)],'steel',40,closed=True)
    for i in range(6): a=i*math.pi/3; p.tube([h+V((dx,math.cos(a)*disc*.74,math.sin(a)*disc*.74)),h+V((dx+.012,math.cos(a+.5)*.04,math.sin(a+.5)*.04))],.005,'alu',5)
    if 'R' in name[-1]:
        sx=.078; p.lathe(h,X,[(sx-.003,.100),(sx+.003,.100),(sx+.003,.070),(sx-.003,.070)],'steel',44,closed=True)
        for i in range(44): a=2*math.pi*i/44; p.box(h+V((sx,math.cos(a)*.103,math.sin(a)*.103)),(.005,.007,.010),'steel',Matrix.Rotation(a-math.pi/2,3,'X'),bev=0)
        p.lathe(h,X,[(sx-.004,.072),(sx+.002,.072),(sx-.010,.03)],'engine',24)
    parts.append(p)
wheel('Bike_WheelF',FH,.345,.085,.132); wheel('Bike_WheelR',RH,.325,.118,.101)
# ------------------------------------------------ fork, bars, headlight, front fender (turn with the steering)
p=Part('Bike_Fork',STEER); lo=Part('Bike_ForkLow',FH); at=lambda x,f,s: FH-FW*.045+V((x,0,0))+FW*f+ST*s
def leg(k):
    x=.100*k
    p.tube([at(x,0,.335),at(x,0,.80)],.0205,'steel',14); lo.tube([at(x,0,-.03),at(x,0,.30)],.028,'plastic',14); lo.box(at(x,.022,0),(.040,.075,.075),'plastic',Matrix.Rotation(-math.radians(27)*-1,3,'X'),.010)
    n=15; pts=[at(x,0,.27+i*.235/(2*n)) for i in range(2*n+1)]; rings=[]
    for i,c in enumerate(pts): r=.036 if i%2 else .028; rings.append([c+(V((1,0,0))*math.cos(a)+FW*math.sin(a))*r for a in np.linspace(0,2*math.pi,14,endpoint=False)])
    lo.grid(rings,'rubber')
p.both(leg)
for s,w in ((.62,.030),(.765,.026)): p.box(at(0,.012,s),(.270,.075,w),'plastic',Matrix.Rotation(math.radians(27),3,'X'),.010)
lo.tube([FH+V((-.135,0,0)),FH+V((.135,0,0))],.011,'steel',12); lo.box(at(-.100,-.055,.085),(.045,.055,.095),'alu',Matrix.Rotation(math.radians(27),3,'X'),.010)
p.tube([at(-.11,-.03,.12),at(-.13,-.03,.3),at(-.11,-.04,.6),at(-.05,-.06,.80)],.0045,'rubber',6,4)
BZ=at(0,-.02,.83); g=[(.375,-.075,.085),(.24,-.045,.080),(.13,.0,.050),(.06,.01,.012),(0,.01,.010)]
bar=[BZ+V((x,y,z)) for x,y,z in g]+[BZ+V((-x,y,z)) for x,y,z in g[-2::-1]]; p.tube(bar,.0115,'plastic',12,4)
p.both(lambda k:p.tube([BZ+V((k*.045,.01,-.045)),BZ+V((k*.045,.01,.020))],.017,'plastic',10))
def ctl(k):
    d=(V((.135*k,-.030,.005))).normalized(); e=BZ+V((.375*k,-.075,.085)); n=24; rings=[]
    for i in range(n+1): r=.0175 if i%3 else .0155; c=e-d*(.125*i/n); u=d.orthogonal().normalized(); w=d.cross(u); rings.append([c+(u*math.cos(a)+w*math.sin(a))*r for a in np.linspace(0,2*math.pi,12,endpoint=False)])
    p.grid(rings,'rubber'); p.tube([e,e+d*.012],.020,'plastic',12); q=e-d*.15
    p.box(q,(.045,.040,.045),'plastic',bev=.008); p.tube([q+V((0,.02,.005)),q+V((.03*k,.055,.0)),e+V((-.02*k,.060,-.012))],.0052,'plastic',6,4)
    if k<0: p.box(q+V((.055,.01,.035)),(.065,.045,.040),'alu',bev=.008)
    m=q+V((-.02*k,0,.02)); t=m+V((.10*k,-.04,.235)); p.tube([m,m+V((.02*k,-.01,.08)),t],.0048,'plastic',8,4)
    ax=V((.10*k,-1,.05)).normalized(); p.lathe(t+V((.02*k,0,.02)),ax,[(-.030,.004),(-.026,.032),(-.012,.054),(.0,.060),(.004,.058)],'gloss',24); p.lathe(t+V((.02*k,0,.02)),ax,[(.0041,.054),(.0045,.001)],'mirror',24)
    c=at(.145*k,.05,.60); p.tube([at(.10*k,.02,.60),c],.006,'plastic',8); p.lathe(c,V((.25*k,1,0)),[(-.03,.008),(-.02,.026),(.0,.030)],'plastic',16); p.lathe(c,V((.25*k,1,0)),[(.0005,.028),(.012,.022),(.018,.001)],'orange',16)
p.both(ctl)
HL=at(0,.125,.655); F=V((0,1,-.05)).normalized()
p.lathe(HL,F,[(-.085,.02),(-.075,.055),(-.04,.084),(.0,.093),(.016,.093),(.018,.084)],'gloss',36); p.lathe(HL,F,[(.0165,.084),(.020,.081),(.020,.067),(.015,.065)],'lens',36,closed=True)
p.lathe(HL,F,[(.010,.066),(.013,.04),(.014,.001)],'darklens',36); p.lathe(HL+V((0,0,.022)),F,[(.013,.030),(.024,.022),(.028,.001)],'lens',20); p.lathe(HL+V((0,0,-.030)),F,[(.013,.024),(.020,.018),(.023,.001)],'mirror',20)
p.both(lambda k:p.tube([at(.10*k,.0,.66),HL+V((.088*k,-.03,0))],.007,'plastic',8))
p.box(at(0,.045,.80),(.10,.05,.075),'plastic',Matrix.Rotation(math.radians(-35),3,'X'),.014); p.lathe(at(0,.03,.845),V((0,-.6,.8)),[(0,.042),(.010,.040),(.011,.001)],'darklens',20)
rings=[]
for i,t in enumerate(np.linspace(0,1,15)):                                    # high front fender, pointed beak
    y=.46+t*.68; z=.800+.060*math.sin(t*2.35)-.155*t*t+.02; hw=.088*(1-.82*max(0,(t-.35)/.65)**1.7) if t>.35 else .075+.013*t/.35; dr=.040*(1-.5*t)
    top=[V((hw*u,y,z-dr*abs(u)**2.6+.008*(1-abs(u)**.8))) for u in np.linspace(-1,1,11)]; rings.append(top+[q-V((0,0,.006)) for q in top[::-1]])
p.grid(rings,'gloss'); p.box(V((0,.60,.815)),(.10,.14,.022),'plastic',bev=.006)
parts+=[p,lo]
# ------------------------------------------------ swingarm
PV=V((0,-.135,.425)); p=Part('Bike_Swingarm',PV)
def sw(k):
    p.tube([PV+V((.075*k,0,0)),PV+V((.105*k,-.10,-.015)),RH+V((.118*k,.05,.0)),RH+V((.118*k,-.04,0))],[.026,.024,.021,.019],'plastic',10,4); p.box(RH+V((.118*k,-.01,0)),(.022,.10,.045),'alu',bev=.006)
p.both(sw); p.tube([PV+V((-.09,0,0)),PV+V((.09,0,0))],.024,'engine',12); p.box(PV+V((0,-.115,0)),(.20,.035,.05),'plastic',bev=.01); p.tube([RH+V((-.14,0,0)),RH+V((.14,0,0))],.010,'steel',12)
fr=PV+V((.078,.055,.005)); r1,r0=.104,.040                                     # chain
for sgn,ra,rb in ((1,r0,r1),(-1,r0,r1)):
    a=fr+V((0,0,sgn*ra)); b=V((.078,RH.y,RH.z+sgn*rb)); n=38
    for i in range(n): c=a.lerp(b,(i+.5)/n); d=(b-a); p.box(c,(.011 if i%2 else .007,.0105,.009),'steel',Matrix.Rotation(math.atan2(d.z,d.y),3,'X'),bev=0)
p.box(PV+V((.088,-.26,.075)),(.012,.36,.038),'plastic',Matrix.Rotation(.10,3,'X'),.005)
p.box(RH+V((-.095,.085,.055)),(.035,.07,.05),'alu',bev=.008); parts.append(p)
# ------------------------------------------------ frame, engine, tank, seat
p=Part('Bike_Body',(0,0,0)); H=STEER; T=lambda pts,r=.0155,k='red',n=10,s=5:p.tube(pts,r,k,n,s)
p.tube([H-ST*.085,H+ST*.085],.031,'red',16)
def fr_(k):
    T([H+ST*.04+V((.02*k,-.02,0)),(.075*k,.18,.845),(.105*k,-.03,.74),(.105*k,-.16,.56),PV+V((.085*k,.01,.02)),(.085*k,-.10,.33)],.0165)
    T([H-ST*.06+V((.02*k,-.01,0)),(.055*k,.27,.62),(.105*k,.215,.36),(.105*k,.12,.262),(.100*k,-.06,.262),(.085*k,-.10,.33)],.014)
    T([(.105*k,-.06,.71),(.105*k,-.26,.775),(.098*k,-.52,.845),(.085*k,-.70,.865)],.0115,'plastic'); T([(.105*k,-.15,.54),(.108*k,-.34,.70),(.098*k,-.52,.83)],.0115,'plastic')
    T([(.070*k,.20,.80),(.100*k,.16,.60),(.105*k,.215,.40)],.010)
    T([(.095*k,-.50,.875),(.12*k,-.62,.930),(.115*k,-.86,.945),(.05*k,-.90,.945),(0,-.90,.945)],.0085,'plastic',8); T([(.06*k,-.55,.925),(.06*k,-.89,.945)],.0065,'plastic',6,0)
    p.box(V((.200*k,-.095,.362)),(.115,.050,.016),'steel',bev=.003); [p.box(V((.150*k+.02*k*i,-.095+j*.020,.374)),(.004,.004,.010),'steel',bev=0) for i in range(6) for j in (-1,1)]
    T([(.10*k,-.10,.34),(.15*k,-.095,.352)],.010,'plastic',8,0)
    p.lathe((.155*k,-.80,.855),V((.2*k,-1,0)),[(-.03,.008),(-.02,.024),(.0,.028)],'plastic',14); p.lathe((.155*k,-.80,.855),V((.2*k,-1,0)),[(.0005,.026),(.012,.020),(.018,.001)],'orange',14); T([(.0*k,-.78,.862),(.15*k,-.79,.855)],.006,'plastic',8,0)
p.both(fr_)
for y in (-.66,-.76,-.86): T([(-.115,y,.945),(.115,y,.945)],.0065,'plastic',6,0)
# engine: cases, finned cylinder, covers, carburettor
p.box(V((0,.02,.385)),(.175,.30,.17),'engine',bev=.030); p.box(V((0,-.08,.43)),(.150,.14,.14),'engine',bev=.025)
for k,r in ((1,.082),(-1,.088)):
    p.lathe((.0875*k,.085,.385),(k,0,0),[(0,r+.010),(.030,r+.006),(.044,r-.012),(.046,.052),(.040,.048),(.042,.001)],'engine',32)
    for i in range(6): a=i*math.pi/3+.3; p.lathe((.117*k,.085+math.cos(a)*r,.385+math.sin(a)*r),(k,0,0),[(0,.009),(.012,.008),(.014,.001)],'steel',8)
    p.lathe((.126*k,.085,.385),(k,0,0),[(0,.040),(.006,.036),(.007,.001)],'red' if k<0 else 'fin',24)
tilt=Matrix.Rotation(math.radians(-13),3,'X'); cy=V((0,.085,.46)); up=tilt@V((0,0,1))
p.tube([cy-up*.02,cy+up*.20],.052,'engine',20)
for i in range(11): p.box(cy+up*(.012+i*.0175),(.158-.0015*abs(i-5),.150,.0052),'fin',tilt,.0015)
p.box(cy+up*.225,(.118,.135,.055),'engine',tilt,.016); p.box(cy+up*.262,(.085,.095,.026),'engine',tilt,.010); [p.lathe(cy+up*.258+tilt@V((x,y,0)),up,[(0,.008),(.018,.007),(.019,.001)],'steel',8) for x in(-.045,.045) for y in(-.052,.052)]
p.tube([cy+up*.20+V((0,-.07,0)),cy+up*.20+V((0,-.16,.0))],.023,'rubber',14); p.box(cy+V((0,-.20,.205)),(.065,.065,.085),'alu',bev=.012); p.tube([cy+V((0,-.23,.205)),cy+V((0,-.33,.215))],.030,'rubber',14)
p.tube([(.06,.12,.53),(.115,.06,.50),(.12,.0,.44)],.006,'steel',6,4)
# exhaust: header on the right side, silencer up high
T([cy+up*.205+V((.02,.07,0)),(.045,.245,.60),(.095,.275,.48),(.128,.17,.335),(.130,-.02,.315),(.128,-.16,.43),(.132,-.27,.56)],.0185,'pipe',14,6)
a,b=V((.145,-.25,.545)),V((.165,-.68,.775)); d=(b-a).normalized(); L=(b-a).length; p.lathe(a,d,[(0,.022),(.03,.046),(.07,.050),(L-.05,.050),(L-.01,.042),(L,.030),(L-.005,.018),(L-.04,.016)],'plastic',24); p.lathe(a,d,[(.10,.0515),(.10,.054),(L-.10,.054),(L-.10,.0515)],'alu',24,closed=True)
# skid plate
rings=[]
for y,z,w in ((.295,.50,.085),(.275,.40,.115),(.225,.285,.135),(.15,.238,.135),(0,.236,.130),(-.09,.250,.115)):
    top=[V((w*u,y,z+.045*max(0,abs(u)-.72)/.28)) for u in (-1,-.86,-.72,0,.72,.86,1)]; rings.append(top+[q+V((0,-.004 if z>.35 else 0,.004)) for q in top[::-1]])
p.grid(rings,'alu')
# tank and seat as lofted shapes
def loft(secs,k,n=28,e=2.6):
    rings=[]
    for y,w,z0,z1,tw in secs:
        r=[]
        for a in np.linspace(0,2*math.pi,n,endpoint=False):
            c,s=math.cos(a),math.sin(a); x=math.copysign(abs(c)**(2/e),c); z=math.copysign(abs(s)**(2/e),s); h=(z+1)/2; r.append(V((x*w*(1-(1-tw)*h),y,z0+(z1-z0)*h)))
        rings.append(r)
    return p.grid(rings,k)
def art(fs,y0,y1,z0,z1):
    for f in fs:
        if abs(f.normal.x)<.45: continue
        for l in f.loops:
            q=l.vert.co; u=min(max((q.y-y0)/(y1-y0),.01),.99); v=min(max((q.z-z0)/(z1-z0),.01),.99); right=f.calc_center_median().x>0
            l[p.uv].uv=((u*.5 if right else 1-u*.5), .5+v*.5)
tank=loft([(.385,.050,.895,.965,.8),(.35,.085,.83,.995,.75),(.28,.118,.765,1.015,.72),(.18,.132,.735,1.018,.70),(.08,.126,.745,.995,.68),(-.02,.108,.775,.955,.68),(-.09,.090,.80,.915,.7)],'gloss')
p.lathe((0,.19,1.012),(0,-.06,1),[(0,.040),(.010,.040),(.016,.034),(.017,.001)],'engine',24)
def shroud(k):
    o=[(.36,.955),(.30,.985),(.12,.93),(.02,.80),(.13,.665),(.24,.60),(.31,.70)]; ce=V((.150*k,.19,.82)); rim_=[V((.128*k if y>.05 else .118*k,y,z)) for y,z in o]; N=len(rim_)
    out=[p.bm.verts.new(v+V((.010*k,0,0))) for v in rim_]; mid=[p.bm.verts.new(v.lerp(ce,.42)+V((.012*k,0,0))) for v in rim_]; c=p.bm.verts.new(ce+V((.008*k,0,0))); ins=[p.bm.verts.new(v-V((.020*k,0,0))) for v in rim_]; fs=[]
    for i in range(N): j=(i+1)%N; fs+=[p.bm.faces.new((out[i],out[j],mid[j],mid[i])),p.bm.faces.new((mid[i],mid[j],c)),p.bm.faces.new((ins[i],ins[j],out[j],out[i]))]
    p.paint(fs,'gloss'); p.bm.normal_update(); art(fs,.0,.37,.59,.99)
p.both(shroud)
seat=[(-.0,.070,.865,.945,.8),(-.07,.092,.82,.925,.82),(-.18,.112,.805,.900,.84),(-.32,.126,.815,.897,.86),(-.46,.122,.840,.915,.86),(-.58,.108,.865,.930,.86),(-.66,.080,.885,.925,.85)]
loft(seat,'seat',32,3.0); p.both(lambda k:T([(w*.97*k,y,z0+(z1-z0)*.62) for y,w,z0,z1,t in seat],.0042,'red',6,4))
def side(k): loft_=[(-.03,.70,.80),(-.16,.60,.80),(-.30,.66,.82),(-.42,.76,.84)]; r=[[V((.118*k,y,z0)),V((.132*k,y,(z0*2+z1)/3)),V((.128*k,y,z1)),V((.095*k,y,z1)),V((.095*k,y,z0))] for y,z0,z1 in loft_]; p.grid(r,'plastic')
p.both(side)
rings=[]
for t in np.linspace(0,1,10):                                                  # rear fender
    y=-.42-t*.52; z=.80+.075*math.sin(t*2.2); hw=.085-.025*t; top=[V((hw*u,y,z-.030*abs(u)**2.5)) for u in np.linspace(-1,1,9)]; rings.append(top+[q-V((0,0,.005)) for q in top[::-1]])
p.grid(rings,'gloss'); p.box(V((0,-.925,.862)),(.10,.030,.042),'tail',bev=.008); p.box(V((0,-.955,.755)),(.17,.006,.11),'plastic',Matrix.Rotation(-.35,3,'X'),.002); p.box(V((0,-.925,.82)),(.03,.02,.06),'plastic')
p.tube([(0,-.19,.45),(0,-.225,.60)],.024,'steel',14); n=9                       # rear shock with red spring
p.tube([V((math.cos(a)*.036,math.sin(a)*.036-.185-.05*i/(n*10),.455+.21*i/(n*10))) for i in range(n*10+1) for a in [i*2*math.pi/10]],.0058,'red',6)
p.tube([(0,-.235,.64),(0,-.25,.72)],.020,'plastic',12)
p.both(lambda k:T([(.125*k,.10,.30),(.145*k,.23,.315),(.175*k,.245,.315)],.006,'steel',8,4))   # gear and brake pedals
T([(-.10,-.06,.28),(-.14,-.16,.16),(-.16,-.26,.075)],.010,'plastic',8,0) if False else T([(-.10,-.06,.30),(-.15,-.22,.31),(-.16,-.36,.33)],.010,'plastic',8,0)
parts.append(p)
obs=[q.done() for q in parts]; tot=0
for o in obs: t=sum(len(f.vertices)-2 for f in o.data.polygons); tot+=t; print(o.name,t,[round(x,3) for x in o.location])
print('LOD0 triangles',tot)
for o in list(obs):
    q=o.copy(); q.data=o.data.copy(); q.name=o.name+'_LOD1'; q.data.name=q.name; bpy.context.collection.objects.link(q); m=q.modifiers.new('d','DECIMATE'); m.ratio=.22; o.name+='_LOD0'; o.data.name=o.name
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=f'{OUT}/Models/SK_Bike.fbx',use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL',use_mesh_modifiers=True,bake_anim=False,mesh_smooth_type='OFF')
if PREV!='-':
    for o in bpy.data.objects: o.hide_render='LOD1' in o.name
    mat.use_nodes=True; nt=mat.node_tree; bs=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
    def im(n,ns): t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(f'{OUT}/Textures/{n}.png'); t.image.colorspace_settings.name='Non-Color' if ns else t.image.colorspace_settings.name; return t
    nt.links.new(im('T_Bike_D',0).outputs[0],bs.inputs['Base Color']); k=im('T_Bike_Mask',1); sp=nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(k.outputs[0],sp.inputs[0]); nt.links.new(sp.outputs[0],bs.inputs['Metallic']); iv=nt.nodes.new('ShaderNodeInvert'); nt.links.new(k.outputs[1],iv.inputs['Color']); nt.links.new(iv.outputs[0],bs.inputs['Roughness'])
    nt.links.new(im('T_Bike_E',0).outputs[0],bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value=1.5
    sc=bpy.context.scene; 
    for e in ('CYCLES',): sc.render.engine=e
    sc.cycles.samples=48; sc.cycles.use_denoising=True; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; n=w.node_tree.nodes.new('ShaderNodeTexEnvironment'); n.image=bpy.data.images.load(f'{OUT}/Textures/Sky.hdr'); w.node_tree.links.new(n.outputs[0],w.node_tree.nodes['Background'].inputs[0])
    bpy.ops.mesh.primitive_plane_add(size=30); gm=bpy.data.materials.new('g'); gm.use_nodes=True; next(n for n in gm.node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].default_value=(.22,.19,.15,1); bpy.context.object.data.materials.append(gm)
    cd=bpy.data.cameras.new('c'); cd.lens=60; c=bpy.data.objects.new('c',cd); sc.collection.objects.link(c); sc.camera=c; sc.render.resolution_x=1200; sc.render.resolution_y=800
    for i,l in enumerate(((2.9,2.7,1.35),(-4.0,.1,.9),(2.4,-3.3,1.5))):
        c.location=l; c.rotation_euler=(V((0,0,.58))-V(l)).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f'{PREV}{i}.png'; bpy.ops.render.render(write_still=True)
print('DONE')
