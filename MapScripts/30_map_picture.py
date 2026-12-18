# The new map: seen from above like a satellite picture. Exact buildings, walls, bridges, single trees, pale roads, teal water.
import os,sys,gzip,json,csv,math,time
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
Image.MAX_IMAGE_PIXELS=None
SP=sys.argv[1]; PKG='NamcheUnity/Namche/'; man=json.load(open(PKG+'Data~/manifest.json')); hr=man['heightRes']; ar=man['alphaRes']; n=man['tileCount']; TS=man['tileSize']; HALF=man['mapHalf']; t0=time.time()
W=hr-1; H=np.zeros((n*W,n*W),np.float32); names=['snow','rock','scree','grass','drygrass','forest','autumn','riverbed','path']; L=np.zeros((9,n*ar,n*ar),np.uint8); T=[]
for d in man['tiles']:
    b=gzip.open(f"{PKG}Data~/tile_{d['x']}_{d['z']}.gz").read()
    H[d['z']*W:(d['z']+1)*W,d['x']*W:(d['x']+1)*W]=np.frombuffer(b[:hr*hr*2],'<u2').reshape(hr,hr)[:-1,:-1].astype(np.float32)/65535*man['heightRange']+man['heightMin']
    a=np.frombuffer(b[hr*hr*2:],np.uint8).reshape(ar,ar,len(d['layers']))
    for i,l in enumerate(d['layers']): L[names.index(l),d['z']*ar:(d['z']+1)*ar,d['x']*ar:(d['x']+1)*ar]=a[...,i]
    t=np.fromfile(f"{PKG}Data~/trees_{d['x']}_{d['z']}.bytes",'<f4').reshape(-1,6)
    if len(t): T.append(np.stack([t[:,0],t[:,1]*TS-HALF+d['x']*TS,t[:,3]*TS-HALF+d['z']*TS,t[:,5]],1))
T=np.concatenate(T); H=H[::-1]; L=L[:,::-1]
old=np.asarray(Image.open(SP+'/Map_generated_old.png').convert('RGB')).astype(np.int16); base=np.asarray(Image.open(SP+'/Map_loading_old.png').convert('RGB')).astype(np.int16)
diff=np.abs(old-base).max(2)>8; blue=(old[...,2]-old[...,0]>35); water=np.asarray(Image.fromarray(((diff&blue)*255).astype(np.uint8)).filter(ImageFilter.MedianFilter(3)).filter(ImageFilter.GaussianBlur(.8)))
P=24
pad=lambda a:Image.fromarray(np.pad(a,P,mode='edge'))
Hi=pad(H); Li=[pad(l) for l in L]; Wi=pad(water)
rng=np.random.default_rng(4); N=[Image.fromarray(np.pad(rng.random((s,s)).astype(np.float32),P,mode='wrap')) for s in (48,400,2600)]
print('read',round(time.time()-t0,1),len(T),'trees',flush=True)
C=dict(snow=(222,228,234),rock=(101,95,86),scree=(122,114,101),grass=(78,88,50),drygrass=(121,109,66),forest=(50,60,38),autumn=(112,80,42),riverbed=(134,127,113),path=(124,110,84))
B=[(r[0][3:],)+tuple(map(float,r[1:])) for r in csv.reader(open(PKG+'Data~/village.csv'))]; M={m['name'][3:]:m for m in man['models']}
ROOF=dict(House=(206,196,170),Hall=(170,84,64),Lodge=(112,146,112),Shed=(168,150,120),Monastery=(176,66,52),MarketStall=(214,170,88),Stupa=(244,240,228),Chorten=(238,232,216),ShrineCairn=(220,214,200),ManiWall=(176,170,158),StoneStairs=(176,170,156),Bridge=(196,172,130),Table=(140,112,78),StoneWall=(150,143,130),Fence=(120,98,70))
slate,rust,green,blue=(138,140,144),(178,104,70),(98,146,112),(92,132,162); REAL=dict(House_A1=slate,House_A2=rust,House_B1=rust,House_B2=green,House_C1=rust,House_C2=blue,House_C3=slate,Hall_1=blue,Hall_2=rust,Lodge=blue,Shed=(150,96,72),Monastery=(150,52,48))   # the roofs the models really have
HOUSE=[(204,196,178),(96,128,150),(150,78,58),(104,140,106),(186,178,160),(140,120,96)]
def window(x0,z1,size,px):
    m=size/px; e=8; s=px+2*e
    def get(im,how=Image.BICUBIC):
        k=(im.size[0]-2*P)/(2*HALF); a=(x0-e*m+HALF)*k+P; b=(HALF-z1-e*m)*k+P
        return np.asarray(im.resize((s,s),how,box=(a,b,a+s*m*k,b+s*m*k))).astype(np.float32)
    h=get(Hi); gy,gx=np.gradient(h,m); k=1/np.sqrt(1+gx*gx+gy*gy); light=(gx*.62+gy*.62+.50)*k
    w=np.stack([get(l) for l in Li]).clip(0); road=w[8]/255; w[8]*=.5; w/=w.sum(0)+1e-3
    a=np.tensordot(np.array([C[x] for x in names],np.float32),w,(0,0)).transpose(1,2,0)
    no=(get(N[0])-.5)*.22+(get(N[1])-.5)*.16+(get(N[2])-.5)*.14
    a*=(1+no)[...,None]; a*=(np.clip(.60+.80*light,.42,1.5) if m>1 else np.clip(.50+1.0*light,.34,1.6))[...,None]
    # trees: shadow first, then crowns with a light side
    I=(T[:,1]>x0-12)&(T[:,1]<x0+size+12)&(T[:,2]<z1+12)&(T[:,2]>z1-size-12); t=T[I]; px_=(t[:,1]-x0)/m+e; pz=(z1-t[:,2])/m+e; kind=t[:,0].astype(int); r=np.where(kind<6,2.7,.7)*t[:,3]/m
    if m>1:
        def dots(sel,dx):
            q=np.zeros((s,s),np.uint8); u=(px_[sel]+dx).astype(int); v=(pz[sel]+dx).astype(int); ok=(u>=0)&(v>=0)&(u<s)&(v<s); q[v[ok],u[ok]]=255
            return q
        f=lambda q,b:np.asarray(Image.fromarray(q).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(b))).astype(np.float32)[...,None]/255
        big=kind<6
        a*=1-.55*f(dots(big,1.6),.8)
        for sel,c,dx in((kind<3,(40,56,32),0),(((kind>=3)&big),(150,104,38),0)): q=f(dots(sel,dx),.6); a=a*(1-.85*q)+np.array(c)*(.75+.5*no[...,None]*3)*.85*q
        for sel,c in((kind<3,(74,94,52)),(((kind>=3)&big),(206,152,62))): q=np.asarray(Image.fromarray(dots(sel,-.5)).filter(ImageFilter.GaussianBlur(.45))).astype(np.float32)[...,None]/255; a=a*(1-.6*q)+np.array(c)*.6*q
    # roads: pale with a dark edge
    def edge(v,c,wd): return np.clip((v-c)/wd+.5,0,1)[...,None]
    a=a*(1-.42*edge(road,.10,.14)); q=edge(road,.30,.20); a=a*(1-.88*q)+np.array((205,196,172))*(1+no[...,None]*.4)*.88*q
    wa=get(Wi)/255; wide=np.asarray(Image.fromarray((wa.clip(0,1)*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(min(30,14/m)))).astype(np.float32)/255
    q=edge(wa,.45,.22); a=a*(1-.30*edge(wide,.12,.25)*(1-q)); deep=np.clip((wide-.55)/.45,0,1)[...,None]
    col=np.array((58,148,150))*(1-deep)+np.array((16,62,84))*deep; a=a*(1-q)+col*(1+no[...,None]*.35)*q
    im=Image.fromarray(a.clip(0,255).astype(np.uint8)); dr=ImageDraw.Draw(im,'RGBA')
    if m<=1:
        o=np.argsort(t[:,2])[::-1]
        for i in o: dr.ellipse((px_[i]-r[i]+3/m*.5,pz[i]-r[i]+3/m*.5,px_[i]+r[i]+3/m*.8,pz[i]+r[i]+3/m*.8),fill=(8,12,8,95))
        for i in o:
            g=.82+.36*((i*7919)%97)/97; c=(46,64,36) if kind[i]<3 else (164,114,44) if kind[i]<6 else (84,98,52); c2=tuple(int(min(255,v*1.5*g)) for v in c); c=tuple(int(v*g) for v in c); x,y,R=px_[i],pz[i],r[i]
            dr.ellipse((x-R,y-R,x+R,y+R),fill=c+(255,)); dr.ellipse((x-R*.75,y-R*.75,x+R*.25,y+R*.25),fill=c2+(190,))
    # buildings exactly where they stand
    def order(b): return 0 if 'Wall' in b[0] or 'Fence' in b[0] or 'Stairs' in b[0] or 'Table' in b[0] else 1
    for j,b in sorted(enumerate(B),key=lambda q:order(q[1])):
        nm=b[0]
        if 'Flag' in nm or b[1]<x0-60 or b[1]>x0+size+60 or b[3]>z1+60 or b[3]<z1-size-60: continue
        key=next((q for q in ROOF if nm.startswith(q)),None)
        if key is None: continue
        small=order(b)==0
        if m>1 and key in('Table','StoneStairs','Fence'): continue
        c=ROOF[key]
        c=REAL.get(nm,c)
        lo,hi=M[nm]['min'],M[nm]['max']; q=b[4:8]; yaw=math.atan2(2*(q[3]*q[1]+q[0]*q[2]),1-2*(q[1]**2+q[0]**2)); S=b[8]; co,si=math.cos(yaw),math.sin(yaw)
        def at(x,z,off=0): x*=S; z*=S; return ((b[1]+x*co+z*si-x0)/m+e+off/m,(z1-(b[3]-x*si+z*co))/m+e+off/m)
        ax,bx,az,bz=lo[0],hi[0],lo[2],hi[2]
        if key in('House','Hall','Lodge','Monastery','Shed'): ax+=.5;bx-=.5;az+=.5;bz-=.5
        tall=min(hi[1],9)*.55
        box=[(ax,az),(bx,az),(bx,bz),(ax,bz)]
        if key=='Stupa' or key=='Chorten' or key=='ShrineCairn':
            R=(bx-ax)/2*S/m; x,y=at((ax+bx)/2,(az+bz)/2); R=max(R,1.6); sh=1.5/m
            dr.ellipse((x-R+sh,y-R+sh,x+R+sh*2,y+R+sh*2),fill=(0,0,0,110)); dr.ellipse((x-R,y-R,x+R,y+R),fill=c+(255,),outline=(40,36,30,255) if m<1 else None); R*=.45; dr.ellipse((x-R,y-R,x+R,y+R),fill=(224,176,72,255)); continue
        if not small: dr.polygon([at(*p,tall) for p in box],fill=(0,0,0,120)); dr.polygon([at(*p,tall*.5) for p in box],fill=(0,0,0,120))
        if small and m>1:
            dr.line([at(ax,0),at(bx,0)],fill=c+(105,),width=1); continue
        dr.polygon([at(*p) for p in box],fill=c+(255,))
        if not small:
            longz=(bz-az)>(bx-ax); mid=(ax+bx)/2 if longz else (az+bz)/2                       # ridge and the darker half of the roof
            halves=[[(ax,az),(mid,az),(mid,bz),(ax,bz)],[(mid,az),(bx,az),(bx,bz),(mid,bz)]] if longz else [[(ax,az),(bx,az),(bx,mid),(ax,mid)],[(ax,mid),(bx,mid),(bx,bz),(ax,bz)]]
            if key!='MarketStall':
                def bright(hf): x,y=np.mean([at(*p) for p in hf],0); return x+y
                d=max(halves,key=bright); dr.polygon([at(*p) for p in d],fill=tuple(int(v*.70) for v in c)+(255,))
                if key=='Monastery':
                    ins=[(ax+5,az+9),(bx-5,az+9),(bx-5,bz-9),(ax+5,bz-9)]; dr.polygon([at(*p) for p in ins],fill=(222,206,176,255),outline=(70,30,24,255)); dr.polygon([at(*p) for p in [(ax+8,az+17),(bx-8,az+17),(bx-8,bz-17),(ax+8,bz-17)]],fill=(224,170,60,255))
                if m<1: dr.line([at(mid,az),at(mid,bz)] if longz else [at(ax,mid),at(bx,mid)],fill=tuple(min(255,int(v*1.25)) for v in c)+(255,),width=1)
            if m<1: dr.line([at(*p) for p in box]+[at(*box[0])],fill=(30,26,22,255),width=1)
    return im.crop((e,e,e+px,e+px))
g=4096; D=8192; full=Image.new('RGB',(D,D)); parts=8; s=D//parts
v=[b for b in B if any(k in b[0] for k in('House','Hall','Lodge','Shed','Monas','Stall')) ]; cx=(min(b[1] for b in v)+max(b[1] for b in v))/2; cz=(min(b[3] for b in v)+max(b[3] for b in v))/2; print('village',round(cx),round(cz),round(max(b[1] for b in v)-min(b[1] for b in v)),round(max(b[3] for b in v)-min(b[3] for b in v)))
DS=2048; x0=round(cx-DS/2); z1=round(cz+DS/2); near=window(x0,z1,DS,4096).filter(ImageFilter.UnsharpMask(1.2,60,0)); near.save(PKG+'Loading/MapVillage.jpg',quality=92,subsampling=0); json.dump(dict(x=x0,z=z1-DS,size=DS),open(SP+'/mapvillage.json','w')); print('near',x0,z1-DS,DS,round(time.time()-t0,1),flush=True)
for i in range(parts):
    for j in range(parts): full.paste(window(-HALF+i*2*HALF/parts,HALF-j*2*HALF/parts,2*HALF/parts,s),(i*s,j*s))
full=full.filter(ImageFilter.UnsharpMask(1.2,70,0)); full.save(PKG+'Loading/Map.jpg',quality=92,subsampling=0); print('full',round(time.time()-t0,1))
o=Image.new('RGB',(1500,1000)); o.paste(full.resize((1000,1000),Image.LANCZOS),(0,0)); u=((-300+HALF-x0-HALF)*2); c=((cx-x0)*2,(z1-cz)*2); o.paste(near.crop((int(c[0]-250),int(c[1]-250),int(c[0]+250),int(c[1]+250))),(1000,0)); o.paste(near.resize((500,500),Image.LANCZOS),(1000,500)); o.save(SP+'/look.jpg',quality=90)
