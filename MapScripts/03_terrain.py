"""Real elevation -> widened valleys, rivers, lake, erosion detail. Writes w/h2.npy (8129x8129, 2 m)."""
import sys,os,gzip,time,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from common import *
W=sys.argv[-1]; T0=time.time(); log=lambda *a:print('%4ds'%(time.time()-T0),*a,flush=True)
d=np.frombuffer(gzip.open(f'{W}/dem/N27E086.hgt.gz').read(),'>i2').reshape(3601,3601).astype('f4')
LA,LO=27.8069,86.7140; MY=110780.; MX=111320*np.cos(np.radians(LA)); N=4065; S=4.0

# repair void-fill pits near summits: pixels far below their 7x7 median are replaced by it
p_=np.pad(d[300:1250,2000:3400],3,'edge'); med=np.median(np.lib.stride_tricks.sliding_window_view(p_,(7,7)).reshape(950,1400,49),-1)
t_=d[300:1250,2000:3400].copy(); bad=np.abs(t_-med)>np.maximum(70,0); t_[bad]=med[bad]; d=d.copy(); d[300:1250,2000:3400]=t_; log('void pixels repaired',int(bad.sum()))
ax=np.linspace(-H,H,N); R=(28-(LA-ax/MY))*3600; C=((LO+ax/MX)-86)*3600
h=spline1(spline1(d,R,0),C,1); log('base',h.min(),h.max())
X=ax.astype('f4')[None,:]; Y=-ax.astype('f4')[:,None]
# ---- rivers
LAKE=3036.0; DAM=np.array([520.,-1500.]); riv=np.load(f'{W}/w/rivers.npz'); segs=[]; lines=[]
def gs(v,s):
    k=np.exp(-.5*(np.arange(-3*s,3*s+1)/s)**2); k/=k.sum(); return np.convolve(np.pad(v,3*s,'reflect',reflect_type='odd'),k,'valid')
for q in range(len(riv.files)):
    s=riv[f's{q}']
    if (s[-1,3]<20 and len(s)<40) or (len(s)<62 and s[:-1,3].max()<60): continue
    x,y=gs(s[:,0],2),gs(s[:,1],2); x[-1],y[-1]=s[-1,:2]
    z=np.minimum.accumulate(gs(s[:,2],2)); z=gs(z,4); z=np.minimum.accumulate(z); a=s[:,3]
    L=np.r_[0,np.cumsum(np.hypot(np.diff(x),np.diff(y)))]; t=np.arange(0,L[-1],12.); P=np.stack([np.interp(t,L,v) for v in(x,y,z,a)],1)
    P[:,0]+=8*fbm(t/90,0*t+q*7.3,2,5)*np.minimum(1,t/100); lines.append(P)
# lake: flatten the surface upstream of the dam, cascade downstream of it
m=lines[0]; k=int(np.argmin(np.hypot(m[:,0]-DAM[0],m[:,1]-DAM[1]))); log('dam at',m[k])
for q,P in enumerate(lines):
    bed=P[:,2].copy(); surf=bed.copy(); lake=np.zeros(len(P))
    if q==0:
        up=(np.arange(len(P))<=k)&(bed<LAKE); surf[up]=LAKE; lake[up]=1; i0=np.argmax(up)
        e=np.clip((np.arange(len(P))-k)*12/520,0,1); dn=np.arange(len(P))>k; surf[dn]=np.maximum(bed,LAKE*(1-ss(0,1,e))+bed*ss(0,1,e))[dn]
        lake[max(0,k-9):k+1]=0
    lines[q]=np.column_stack([P,surf,lake])
z0=lines[0]
for q in range(1,len(lines)):   # make tributaries meet the main stem at its level
    P=lines[q]; best=None
    for o in range(len(lines)):
        if o==q: continue
        dd=np.hypot(lines[o][:,0]-P[-1,0],lines[o][:,1]-P[-1,1]); j=dd.argmin()
        if dd[j]<60 and (best is None or lines[o][j,3]>best[1]): best=(lines[o][j,4],lines[o][j,3])
    if best:
        t=ss(45,0,np.arange(len(P))[::-1].astype(float)); P[:,4]=np.maximum(P[:,4],best[0]); P[:,4]=lerp(P[:,4],best[0],t); P[:,4]=np.minimum.accumulate(P[:,4])
D=np.full((N,N),9999,'f4'); RZ=np.zeros((N,N),'f4'); BZ=np.zeros((N,N),'f4'); HW=np.ones((N,N),'f4')*5; LK=np.zeros((N,N),'f4'); DX=np.zeros((N,N),'f4'); DY=np.zeros((N,N),'f4')
rad=620
for P in lines:
    tt=np.arange(len(P))*12.; wv=np.clip(.62+1.5*fbm(tt/330,tt*0+P[0,0]*.01,3,77),.12,1.5); wv=np.where(P[:,5]>.5,np.clip(wv,.4,1.2),wv)
    for i in range(len(P)-1):
        a,b=P[i],P[i+1]; hw=3+.36*np.sqrt(a[3]); wd=wv[i]*(22+3.2*np.sqrt(a[3]))*(1+.35*a[5])+90*a[5]; rr=rad if a[3]>100 else 300
        c0=int((min(a[0],b[0])-rr+H)/S);c1=int((max(a[0],b[0])+rr+H)/S);r0=int((H-max(a[1],b[1])-rr)/S);r1=int((H-min(a[1],b[1])+rr)/S)
        c0,r0=max(c0,0),max(r0,0); c1,r1=min(c1,N),min(r1,N)
        if c0>=c1 or r0>=r1: continue
        x=X[0,c0:c1][None,:]-a[0]; y=Y[r0:r1]-a[1]; vx,vy=b[0]-a[0],b[1]-a[1]; t=np.clip((x*vx+y*vy)/(vx*vx+vy*vy+1e-9),0,1); ex=x-vx*t; ey=y-vy*t; dd=np.sqrt(ex*ex+ey*ey)
        w=D[r0:r1,c0:c1]; u=dd<w
        w[u]=dd[u]; RZ[r0:r1,c0:c1][u]=(a[4]+(b[4]-a[4])*t)[u]; BZ[r0:r1,c0:c1][u]=(a[2]+(b[2]-a[2])*t)[u]; HW[r0:r1,c0:c1][u]=hw; LK[r0:r1,c0:c1][u]=a[5]
        s=np.where(dd<wd,0,(dd-wd)*(1-ss(0,1,(dd-wd)/(rr-wd)))+dd*ss(0,1,(dd-wd)/(rr-wd)))/np.maximum(dd,1e-3)
        DX[r0:r1,c0:c1][u]=(ex*(s-1))[u]; DY[r0:r1,c0:c1][u]=(ey*(s-1))[u]
log('river fields'); DX=blur(DX,11,2); DY=blur(DY,11,2); Dn=np.maximum(0,D+np.minimum(D,120)*.9*fbm(X/110,Y/110,4,15)).astype('f4')
jx=(38*fbm(X/340,Y/340,3,41)*ss(90,420,D)).astype('f4'); jy=(38*fbm(X/340+31,Y/340,3,42)*ss(90,420,D)).astype('f4'); DX+=jx; DY+=jy; del jx,jy
def warp(b): i,j=b; return bil(h,np.arange(i,j)[:,None]-DY[i:j]/S,np.arange(N)[None,:]+DX[i:j]/S)
h=np.vstack(par(warp,bands(N))); del DX,DY
# ---- flat valley floors, channels, lake bed
LB=blur(LK,9,2); fill=lerp(RZ+1.6,np.minimum(BZ+2,LAKE-8),LB)+.05*np.minimum(Dn,200)-np.maximum(Dn-200,0)*.75+1.6*fbm(X/70,Y/70,3,11)*ss(0,60,D-HW); fill=fill.astype('f4')
k_=7.; mx=np.where(h>fill,h,fill)+np.maximum(k_-np.abs(h-fill),0)**2/(4*k_); h=np.where(D<600,mx,h).astype('f4')
bed=RZ-(.7+.13*HW)*(1-np.clip(D/HW,0,1)**2)-.2; near=(LK<.5)*ss(2.3,1.0,D/HW); h=lerp(h,np.minimum(h,np.where(D<HW,bed,RZ+(D-HW)*.16)),near).astype('f4')
lakebed=ss(230,0,Dn)*LB*20; h-=(lakebed*ss(LAKE+30,LAKE-10,h)).astype('f4'); cap=LAKE-9+(Dn/130)**2*11; h=lerp(h,np.minimum(h,cap),LB*(Dn<190)).astype('f4'); log('valley floors',h.min(),h.max())
# ---- erosion gullies: noise stripes that follow the slope, coarse to fine
def erode(h,S,lam,amp,seed,keep):
    n=h.shape[0]; gx,gy=grad(blur(h,max(1,int(lam/S/5)),2),S); out=np.empty_like(h); cs=1.35*lam
    def f(b):
        i,j=b; i0=np.arange(i,j,dtype='f4')[:,None]; x=(np.arange(n,dtype='f4')[None,:]*S-H)/cs+500; y=(H-i0*S)/cs+500
        g1,g2=gx[i:j],gy[i:j]; sl=np.sqrt(g1*g1+g2*g2)+1e-6; sx,sy=-g2/sl,g1/sl; ix=np.floor(x); iy=np.floor(y); fx=x-ix; fy=y-iy; ix=ix.astype('i4'); iy=iy.astype('i4'); cc=0; sn=0; fq=2*np.pi*1.35
        for a in(-1,0,1,2):
            for c in(-1,0,1,2):
                u,v=hsh(ix+a,iy+c,seed); dx=fx-a-u*.9+.45-.0; dy=fy-c-v*.9+.45; w=np.exp(-2.*(dx*dx+dy*dy)); p=(dx*sx+dy*sy)*fq+(u*7.1+v*3.3); cc=cc+w*np.cos(p); sn=sn+w*np.sin(p)
        m=np.sqrt(cc*cc+sn*sn); ph=np.arctan2(sn,cc); rid=1-np.abs(ph)/np.pi      # 1 on crests, 0 in gully floors
        prof=rid**.8*2-1; out[i:j]=prof*np.minimum(1,m*2.2)*amp*ss(.18,.85,sl)
    par(f,bands(n,96)); return h+out*keep
keep=ss(1.4,1.0,1-ss(0,1,(D-HW-12)/130)).astype('f4')*ss(10,150,D-HW)
vil=np.hypot(X-20,Y+250); keep=(keep*lerp(.12,1,ss(260,520,vil))).astype('f4')
for lam,amp,sd in((300,15,1),(150,8.5,2),(75,4.6,3),(38,2.3,4)): h=erode(h,S,lam,amp,sd,keep).astype('f4'); log('erode',lam)
np.savez(f'{W}/w/river_fields.npz',D=D,HW=HW,RZ=RZ,LK=LK); np.save(f'{W}/w/h4.npy',h)
import pickle; pickle.dump(lines,open(f'{W}/w/lines.pkl','wb'))
# ---- 2 m grid
u=np.arange(8129)/2; h2=spline1(spline1(h,u,0),u,1); k2=spline1(spline1(keep,u,0),u,1); del h
for lam,amp,sd in((20,1.25,5),(10,.6,6)): h2=erode(h2,2.0,lam,amp,sd,k2).astype('f4'); log('erode',lam)
gx,gy=grad(blur(h2,3,1),2.0); sl=np.sqrt(gx*gx+gy*gy); del gx,gy
def strata(b):
    i,j=b; x=np.arange(8129)[None,:]*2-H; y=H-np.arange(i,j)[:,None]*2.; z=h2[i:j]; m=ss(.9,1.6,sl[i:j])*k2[i:j]
    t=(z+.18*x+.11*y+14*fbm(x/160,y/160,3,21))/11; f=t-np.floor(t); st=(ss(0,.75,f)-f)*5.5; return (z+m*st+(.25+m*.9)*fbm(x/9,y/9,3,31)*k2[i:j]).astype('f4')
h2=np.vstack(par(strata,bands(8129))); log('strata',h2.min(),h2.max()); np.save(f'{W}/w/h2.npy',h2)
wimg(f'{W}/w/relief.png',shade(h2[::8,::8],16)); log('done')
