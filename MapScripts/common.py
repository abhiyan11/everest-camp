import numpy as np, OpenImageIO as oiio
from concurrent.futures import ThreadPoolExecutor
H=8128.0   # half size of the map in metres; x=east, y=north, array row 0 = north edge
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def lerp(a,b,t): return a+(b-a)*t
def bands(n,k=128): return [(i,min(n,i+k)) for i in range(0,n,k)]
def par(f,items,w=6):
    with ThreadPoolExecutor(w) as e: return list(e.map(f,items))
def bil(a,r,c):
    n,m=a.shape[:2]; r=np.clip(r,0,n-1.001); c=np.clip(c,0,m-1.001); i=r.astype('i4'); j=c.astype('i4'); f=(r-i).astype('f4'); g=(c-j).astype('f4')
    if a.ndim==3: f=f[...,None]; g=g[...,None]
    return (a[i,j]*(1-f)+a[i+1,j]*f)*(1-g)+(a[i,j+1]*(1-f)+a[i+1,j+1]*f)*g
def at(a,x,y):
    s=2*H/(a.shape[0]-1); return bil(a,(H-np.asarray(y,'f8'))/s,(np.asarray(x,'f8')+H)/s)
def spline1(a,u,axis):   # cubic B-spline along one axis at fractional indices u
    i=np.floor(u).astype(int); t=(u-i).astype('f4'); n=a.shape[axis]
    w=[(1-t)**3/6,(3*t**3-6*t**2+4)/6,(-3*t**3+3*t**2+3*t+1)/6,t**3/6]; o=0
    for k in range(4):
        v=np.take(a,np.clip(i+k-1,0,n-1),axis=axis); o=o+v*(w[k][:,None] if axis==0 else w[k][None,:])
    return o.astype('f4')
def blur(a,r,n=3):
    a=a.astype('f4')
    for _ in range(n):
        for ax in(0,1):
            p=np.pad(a,[(r+1,r) if k==ax else (0,0) for k in(0,1)],'edge'); c=np.cumsum(p,axis=ax,dtype='f8')
            L=a.shape[ax]; a=((np.take(c,range(2*r+1,2*r+1+L),ax)-np.take(c,range(0,L),ax))/(2*r+1)).astype('f4')
    return a
def hsh(ix,iy,s):
    a=(ix.astype('u4')*np.uint32(374761393)+iy.astype('u4')*np.uint32(668265263)+np.uint32(s*69069+1)); a=(a^(a>>np.uint32(13)))*np.uint32(1274126177); a^=a>>np.uint32(16)
    return (a&np.uint32(0xffff)).astype('f4')/65535, (a>>np.uint32(16)).astype('f4')/65535
def vnoise(x,y,s=0):
    ix=np.floor(x); iy=np.floor(y); fx=(x-ix).astype('f4'); fy=(y-iy).astype('f4'); fx=fx*fx*fx*(fx*(fx*6-15)+10); fy=fy*fy*fy*(fy*(fy*6-15)+10)
    ix=ix.astype('i8'); iy=iy.astype('i8'); h=lambda a,b:hsh(ix+a,iy+b,s)[0]
    return ((h(0,0)*(1-fx)+h(1,0)*fx)*(1-fy)+(h(0,1)*(1-fx)+h(1,1)*fx)*fy)*2-1
def fbm(x,y,o=4,s=0,g=.5):
    v=0;a=1;t=0
    for k in range(o): v=v+a*vnoise(x*1.0,y*1.0,s+k); t+=a; a*=g; x,y=(x*.8-y*.6)*2.03+17.1,(x*.6+y*.8)*2.03-9.7
    return v/t
def grad(h,s): gy,gx=np.gradient(h,s); return gx.astype('f4'),-gy.astype('f4')
def wimg(p,a,bits='uint8'):
    a=np.ascontiguousarray(a); ch=1 if a.ndim==2 else a.shape[2]; o=oiio.ImageOutput.create(p); sp=oiio.ImageSpec(a.shape[1],a.shape[0],ch,bits); sp.attribute('png:compressionLevel',6); sp.attribute('oiio:UnassociatedAlpha',1)
    assert o.open(p,sp),oiio.geterror(); assert o.write_image(a.reshape(a.shape[0],a.shape[1],ch)),o.geterror(); o.close()
def shade(h,s,col=None):
    gx,gy=grad(h,s); l=np.clip((1.25+gx*.55-gy*.55)/np.sqrt(1+gx*gx+gy*gy)/1.55,0,1); return (l[...,None]*(col if col is not None else np.ones(3,'f4'))).astype('f4')
