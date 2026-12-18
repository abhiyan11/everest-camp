"""Trails (A*), bridges, village terraces and building pads, ground-type masks, vegetation density. Writes h3.npy, masks, layout.json"""
import sys,os,json,heapq,pickle,time,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from common import *
W=sys.argv[-1]; T0=time.time(); log=lambda *a:print('%4ds'%(time.time()-T0),*a,flush=True)
h=np.load(f'{W}/w/h2.npy'); f=np.load(f'{W}/w/river_fields.npz'); D4,HW4,LK4=f['D'],f['HW'],f['LK']; LAKE=3036.; N=8129; rng=np.random.default_rng(7)
# ---------- trails on a 16 m grid
g=h[::8,::8]; n=g.shape[0]; wat=((D4[::4,::4]<HW4[::4,::4]+8)&(LK4[::4,::4]<.5)); lak=(g<LAKE+1)&(D4[::4,::4]<420)&(LK4[::4,::4]>.5)
def ij(p): return int(round((H-p[1])/16)),int(round((p[0]+H)/16))
def route(a,b,reuse):
    a,b=ij(a),ij(b); best={a:0.}; par_={}; q=[(0,a)]; gl=g.tolist() if not hasattr(route,'g') else route.g; route.g=gl
    while q:
        _,u=heapq.heappop(q)
        if u==b: break
        bu=best[u]
        for di,dj in((1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1),(1,2),(2,1),(-1,2),(-2,1),(1,-2),(2,-1),(-1,-2),(-2,-1)):
            v=(u[0]+di,u[1]+dj)
            if not(2<v[0]<n-3 and 2<v[1]<n-3): continue
            L=16*(di*di+dj*dj)**.5; s=abs(gl[v[0]][v[1]]-gl[u[0]][u[1]])/L
            c=L*(1+(s/.22)**2*1.2+(60 if s>.7 else 0))
            if v in reuse: c*=.45
            if lak[v]: c+=4000
            elif wat[v]: c+=500
            nb=bu+c
            if nb<best.get(v,1e18): best[v]=nb; par_[v]=u; heapq.heappush(q,(nb+16*((v[0]-b[0])**2+(v[1]-b[1])**2)**.5*.45,v))
    p=[b]
    while p[-1]!=a: p.append(par_[p[-1]])
    reuse.update(p); return [(j*16-H,H-i*16) for i,j in p[::-1]]
POI={'village':(-190,-185),'village_gate':(-345,-250),'village_top':(-60,40),'monastery':(45,-395),'lake_shore':(1865,92),'meadow':(-420,980),'shrine_ridge':(4923,3246),'pine_valley':(4700,3780),'river_camp':(-2350,300),'south_gate':(150,-5200)}
ru=set(); tr={}; CA=f'{W}/w/routes.pkl'; cached=os.path.exists(CA); tr=pickle.load(open(CA,'rb')) if cached else {}
for v in tr.values(): ru.update(ij(q) for q in v)
for nm,a,b in(('gate_to_top','village_gate','village_top'),('top_to_monastery','village_top','monastery'),('top_to_meadow','village_top','meadow'),('village_to_river','village_gate','river_camp'),('south_approach','south_gate','village_gate'),('lake_trail','monastery','lake_shore'),('meadow_to_ridge','meadow','shrine_ridge'),('ridge_to_pines','shrine_ridge','pine_valley')):
    if nm in tr: continue
    tr[nm]=route(POI[a],POI[b],ru); log('trail',nm,len(tr[nm]))
pickle.dump(tr,open(CA,'wb'))
def smooth(p,it=3):
    p=np.array(p,'f8')
    for _ in range(it): q=np.empty((2*len(p)-2,2)); q[0::2]=.75*p[:-1]+.25*p[1:]; q[1::2]=.25*p[:-1]+.75*p[1:]; p=np.vstack([p[:1],q,p[-1:]])
    L=np.r_[0,np.cumsum(np.hypot(*np.diff(p,axis=0).T))]; t=np.arange(0,L[-1],2.); return np.stack([np.interp(t,L,p[:,k]) for k in(0,1)],1)
TD=np.full((N,N),99,'f4'); TZ=np.zeros((N,N),'f4'); trails={}; bridges=[]
def mav(z,k): 
    p=np.pad(z,k,'edge'); c=np.cumsum(np.r_[0,p]); return (c[2*k+1:]-c[:-2*k-1])/(2*k+1)
for nm,p in tr.items():
    p=smooth(p); z=mav(mav(at(h,p[:,0],p[:,1]),8),8); d_=at(D4,p[:,0],p[:,1]); w_=at(HW4,p[:,0],p[:,1]); wet=(d_<w_+3)&(at(LK4,p[:,0],p[:,1])<.5)
    i=0
    while i<len(p):
        if wet[i]:
            j=i
            while j+1<len(p) and wet[j+1]: j+=1
            a,b=max(0,i-7),min(len(p)-1,j+7); za=max(at(h,*p[a]),at(h,*p[b]))+1.5
            if not any(np.hypot(p[a][0]-q['a'][0],p[a][1]-q['a'][1])<60 for q in bridges): bridges.append({'a':[*p[a],float(za)],'b':[*p[b],float(za)],'len':float(np.hypot(*(p[b]-p[a])))})
            z[a:b+1]=-1; i=j+1
        else: i+=1
    trails[nm]=np.column_stack([p,z]); 
    for x,y,zz in trails[nm]:
        if zz<0: continue
        c=(x+H)/2; r=(H-y)/2; c0,r0=int(c)-4,int(r)-4; cc=np.arange(c0,c0+10); rr=np.arange(r0,r0+10); dd=np.hypot(*(np.meshgrid((cc-c)*2,(rr-r)*2))); s=np.s_[r0:r0+10,c0:c0+10]; u=dd<TD[s]; TD[s][u]=dd[u]; TZ[s][u]=zz
t=ss(5.5,1.6,TD); h=lerp(h,TZ-.12,t).astype('f4'); log('bridges',[(round(b['len']),[round(v) for v in b['a']]) for b in bridges])
# ---------- village: terraces, then pads
x0,y1,w=-640,420,1100; R0,C0=int((H-y1)/2),int((x0+H)/2); k=w//2; s=np.s_[R0:R0+k,C0:C0+k]; hv=h[s]; hb=blur(hv,3,2); X=x0+np.arange(k)[None,:]*2.; Y=y1-np.arange(k)[:,None]*2.
bowl=np.clip(1.25-np.hypot((X+215)/215,(Y+165)/190)+.18*fbm(X/60,Y/60,3,3),0,1); fields=np.clip(1.2-np.hypot((X+430)/170,(Y+190)/170)+.2*fbm(X/70,Y/70,3,4),0,1); vm=np.maximum(ss(0,.22,bowl),ss(0,.22,fields)); gx,gy=grad(hb,2.); sl=np.hypot(gx,gy)
st=3.2; q=hb/st+.35*fbm(X/90,Y/90,2,8); fr=q-np.floor(q); terr=hb+(ss(.62,1.,fr)-fr)*st; tm=vm*ss(.95,.7,sl)*ss(2,7,TD[s]); hv=lerp(hv,terr,tm).astype('f4')
types={'A':(8,6.2),'B':(11.5,7.5),'C':(12.5,8),'D':(12,10),'E':(18,8),'S':(5,4)}; hs=[]; keep=[(40,-392,44),(-196,-190,15)]
def free(x,y,r): return all((x-a)**2+(y-b)**2>(r+c)**2 for a,b,c in keep) and all((x-o['x'])**2+(y-o['y'])**2>(r+o['r'])**2 for o in hs)
def samp(a,x,y): return float(bil(a,np.array((y1-y)/2),np.array((x-x0)/2)))
for e in np.arange(3431,3585,11.):
    I,J=np.where((np.abs(hb-e)<.7)&(bowl>.12)); o=rng.permutation(len(I))
    for m in o:
        x,y=x0+J[m]*2.+rng.uniform(-1,1),y1-I[m]*2.+rng.uniform(-1,1); sg=samp(sl,x,y)
        if sg>.85: continue
        T=rng.choice(list('ABCDES'),p=[.26,.22,.22,.09,.1,.11]); L,Wd=types[T]; rd=.5*L+2.6+3.5*ss(90,210,np.hypot(x+200,y+175))+rng.uniform(0,1.5); a,b=samp(gx,x,y),samp(gy,x,y); yaw=np.arctan2(-b,-a)+rng.normal(0,.07)
        if float(at(TD,x,y))<Wd/2+3.2 or not free(x,y,rd*(.92 if T!='E' else .8)): continue
        hs.append(dict(type=T,x=x,y=y,r=rd*.9,yaw=float(yaw),L=L,W=Wd))
for o in hs:
    c,s_=np.cos(o['yaw']),np.sin(o['yaw']); dx,dy=X-o['x'],Y-o['y']; u=np.abs(dx*c+dy*s_)-o['W']/2-1.6; v=np.abs(-dx*s_+dy*c)-o['L']/2-1.2; dd=np.hypot(np.maximum(u,0),np.maximum(v,0)); core=dd<.5; o['z']=float(np.median(hv[core])-.15); hv=lerp(hv,o['z'],ss(3.6,.4,dd)).astype('f4')
# monastery platform on the knoll and shrine pad on the far ridge
pads=[]
def pad(arr,ox,oy,st_,x,y,r,b,dz=0):
    xx=ox+np.arange(arr.shape[1])[None,:]*st_; yy=oy-np.arange(arr.shape[0])[:,None]*st_; dd=np.hypot(xx-x,yy-y); z=float(np.median(arr[dd<r]))+dz; arr[:]=lerp(arr,z,ss(r+b,r,dd)); return z
zm=pad(hv,x0,y1,2.,40,-395,27,16,-.5); pads.append(dict(name='monastery',x=40,y=-395,z=zm)); zp=pad(hv,x0,y1,2.,-196,-190,12,7); pads.append(dict(name='plaza_stupa',x=-196,y=-190,z=zp)); h[s]=hv
def lpad(nm,x,y,r,b):
    i,j=int((H-y)/2),int((x+H)/2); a=h[i-60:i+60,j-60:j+60]; z=pad(a,j*2-H-120,H-(i-60)*2,2.,x,y,r,b); pads.append(dict(name=nm,x=x,y=y,z=z))
# shrine: highest point within 150 m of the ridge POI
i,j=int((H-3246)/2),int((4923+H)/2); a=h[i-75:i+75,j-75:j+75]; m=np.unravel_index(a.argmax(),a.shape); sx,sy=(j-75+m[1])*2-H,H-(i-75+m[0])*2; lpad('ridge_shrine',sx,sy,6,9)
log('houses',len(hs),{t:sum(o['type']==t for o in hs) for t in types},pads); np.save(f'{W}/w/h3.npy',h)
# ---------- masks at full resolution, in bands
u=np.arange(N)/2; Df=lambda a,b,A:bil(A,np.arange(a,b)[:,None]/2.,u[None,:]); hb3=blur(h,2,2); hL=blur(h[::4,::4],12,2); names=['snow','rock','scree','grass','drygrass','forest','autumn','riverbed','path']
M=np.zeros((N,N,9),'u1'); TREE=np.zeros((N,N),'u1'); AUT=np.zeros((N,N),'u1'); gx,gy=grad(hb3,2.)
def job(b):
    i,j=b; x=np.arange(N)[None,:]*2.-H; y=H-np.arange(i,j)[:,None]*2.; z=h[i:j]; a,c=gx[i:j],gy[i:j]; sl=np.hypot(a,c); no=c/(sl+.05)*np.minimum(1,sl*2)   # +c = rises to the north = south-facing
    lo=bil(hL,np.arange(i,j)[:,None]/4.,np.arange(N)[None,:]/4.); cur=z-lo; n1=fbm(x/420,y/420,5,51); n2=fbm(x/60,y/60,4,52); n3=fbm(x/14,y/14,3,53); D=Df(i,j,D4); Hw=Df(i,j,HW4); L=Df(i,j,LK4); T=TD[i:j]
    snow=ss(4560,5050,z+260*n1+150*n2+110*-no-cur*3.+70*n3)*ss(1.55,.95,sl+.22*n2+.15*n3-ss(5300,6300,z)*.55)
    rock=ss(.86,1.16,sl+.22*n2+.1*n3); scree=np.maximum(ss(4300,4750,z+200*n1+90*n2)*.95,ss(.6,.8,sl)*ss(.3,.6,n1+n2*.5+ss(3900,4400,z)*.4)*.8)
    sh_=D-Hw; river=ss(16,3,sh_+9*n2+4*n3)*(L<.5); shore=(L>.3)*ss(LAKE+3.2,LAKE+1.2,z+1.2*n3)*(D<420); river=np.maximum(river,shore); path=ss(2.9,1.3,T+.5*n3)
    vx=np.hypot(x+215,y+165); vill=ss(260,170,vx+30*n2); path=np.maximum(path,vill*ss(-.1,.35,n2+.3*n3)*ss(.6,.35,sl)*.85)
    mead=np.maximum(ss(520,330,np.hypot((x+420),(y-980)*.9)+120*n2),0); au=ss(.06,.34,fbm(x/800,y/800,3,61)+.2*n2+.75*ss(2300,900,np.hypot(x-4700,y-3000))-.1); au=au*ss(4150,3850,z)
    tl=ss(4120,3900,z+90*n1+60*n2-70*-no); tree=tl*ss(1.3,.92,sl)*ss(-.36,.06,n1*1.1+n2*.75-no*.18+.02)*ss(5,16,sh_)*ss(3.0,6.5,T)*(1-mead)*ss(300,430,vx+50*n2)*(1-(L>.3)*(z<LAKE+2.5))
    tree=tree*ss(44,60,np.hypot(x-40,y+395))*ss(10,24,np.hypot(x-sx,y-sy))*(1-ss(150,60,np.hypot(x-sx-40,y-sy+60))*.75)
    dry=ss(-.1,.35,n1*.5+n2*.8+.35*no+ss(3900,4500,z)*.5-mead*.6); w=np.zeros(z.shape+(9,),'f4'); rem=np.ones(z.shape,'f4')
    for k,v in((8,path),(7,river),(0,snow),(1,rock),(2,scree),(6,tree**.7*au),(5,tree**.7),(4,dry)): v=np.clip(v,0,1)*rem; w[...,k]=v; rem=rem-v
    w[...,3]=rem; q=np.round(w*255).astype('i2'); e=255-q.sum(-1); m=q.argmax(-1); np.put_along_axis(q,m[...,None],(np.take_along_axis(q,m[...,None],-1)[...,0]+e)[...,None],-1); M[i:j]=q
    TREE[i:j]=tree*(1-rock*.8)*(1-np.clip(snow,0,1))*255; AUT[i:j]=au*255
par(job,bands(N,96)); log('masks',{n:round(float(M[::8,::8,k].mean()/255),3) for k,n in enumerate(names)}); np.save(f'{W}/w/masks.npy',M); np.save(f'{W}/w/tree.npy',TREE); np.save(f'{W}/w/aut.npy',AUT); np.save(f'{W}/w/td.npy',TD)
json.dump(dict(houses=hs,pads=pads,bridges=bridges,trails={k:v[::2].round(2).tolist() for k,v in trails.items()},poi=POI,lake_level=LAKE,masks=names),open(f'{W}/w/layout.json','w'))
col=np.array([[.95,.97,1],[.42,.4,.39],[.55,.52,.48],[.36,.45,.2],[.6,.53,.3],[.17,.27,.12],[.75,.45,.12],[.6,.62,.62],[.75,.65,.5]],'f4')
def pic(sl_,st,nm):
    c=(M[sl_].astype('f4')/255)@col; a=h[sl_]; c=shade(a,st,c); L=(LK4[sl_[0].start//2:(sl_[0].stop+1)//2+1:1,sl_[1].start//2:(sl_[1].stop+1)//2+1:1]) if 0 else None
    R,C=np.meshgrid(np.arange(sl_[0].start,sl_[0].stop,sl_[0].step or 1)/2.,np.arange(sl_[1].start,sl_[1].stop,sl_[1].step or 1)/2.,indexing='ij'); d_=bil(D4,R,C); l_=bil(LK4,R,C); c[(l_>.3)&(a<LAKE)&(d_<500)]=[.15,.6,.6]; c[(l_<.5)&(d_<bil(HW4,R,C))]=[.25,.5,.65]; wimg(f'{W}/w/{nm}.png',np.clip(c,0,1)**.6)
pic(np.s_[0:8129:8,0:8129:8],16,'m_all'); pic(np.s_[R0:R0+k:1,C0:C0+k:1],2,'m_vil'); log('done')
