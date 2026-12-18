# The map on paper: shaded relief, forest, snow, contour lines, paths and houses. Unity adds the water.
# blender -b --factory-startup --python 21_map_picture.py -- <folder of the Unity package>
import numpy as np,gzip,json,os,sys
import OpenImageIO as oiio
OUT=sys.argv[sys.argv.index('--')+1]; D=OUT+'/Data~/'; m=json.load(open(D+'manifest.json')); n,hr,ar=m['tileCount'],m['heightRes'],m['alphaRes']; S=1024*n; px=m['tileSize']*n/S
C={'snow':(.93,.95,.98),'rock':(.46,.44,.43),'scree':(.60,.56,.51),'grass':(.45,.56,.28),'drygrass':(.66,.60,.36),'forest':(.22,.36,.20),'autumn':(.72,.50,.20),'riverbed':(.66,.63,.57),'path':(.86,.76,.56)}
H=np.zeros((S,S),'f4'); A=np.zeros((S,S,3),'f4')
for t in m['tiles']:
    b=gzip.open(f"{D}tile_{t['x']}_{t['z']}.gz").read(); h=np.frombuffer(b[:hr*hr*2],'<u2').reshape(hr,hr).astype('f4')/65535*m['heightRange']+m['heightMin']
    L=len(t['layers']); s=np.frombuffer(b[hr*hr*2:hr*hr*2+ar*ar*L],'u1').reshape(ar,ar,L).astype('f4')/255
    r,c=t['z']*1024,t['x']*1024; H[r:r+1024,c:c+1024]=(h[:-1:2,:-1:2]+h[1::2,1::2])/2
    k=s.sum(-1,keepdims=True); A[r:r+1024,c:c+1024]=(s@np.array([C[x] for x in t['layers']],'f4'))/np.maximum(k,.01)
def blur(a,r):
    for ax in (0,1):
        p=np.pad(a,[(r+1,r) if i==ax else (0,0) for i in range(a.ndim)],mode='edge'); q=np.cumsum(p,ax,dtype='f8'); a=((np.take(q,range(2*r+1,q.shape[ax]),ax)-np.take(q,range(0,q.shape[ax]-2*r-1),ax))/(2*r+1)).astype('f4')
    return a
def shade(h,k): gz,gx=np.gradient(h,px); N=np.sqrt(gx*gx*k*k+gz*gz*k*k+1); return (gx*k*.55-gz*k*.55+.63)/N            # light from the north-west, like a real map
sh=.60*shade(H,1.)+.40*shade(blur(H,10),1.5); g=np.clip(.50+.80*sh,.28,1.35)[...,None]
T=np.zeros((S,S),'f4'); half=m['mapHalf']
for t in m['tiles']:
    f=np.frombuffer(open(f"{D}trees_{t['x']}_{t['z']}.bytes",'rb').read(),'<f4').reshape(-1,6); c=((f[:,1]+t['x'])*1024).astype(int).clip(1,S-2); r=((f[:,3]+t['z'])*1024).astype(int).clip(1,S-2)
    for dr,dc,v in ((0,0,1),(0,1,.6),(1,0,.6),(-1,0,.4),(0,-1,.4)): T[r+dr,c+dc]=np.maximum(T[r+dr,c+dc],v)
col=A*(1-.30*T[...,None])*g; tint=np.array((.96,1.,1.04))*(1-np.clip(g,0,1))+np.array((1.03,1.,.95))*np.clip(g,0,1); col*=tint
def line(step,w): q=H/step; gr=np.hypot(*np.gradient(q))+1e-6; return np.clip(w-np.abs(q-np.round(q))/gr,0,1)[...,None]
col*=1-.16*line(50,.75); col*=1-.30*line(250,.95)
for l in open(D+'village.csv'):                                                  # houses as small light blocks with a dark edge
    q=l.split(','); w={'House':2,'Lodge':3,'Hotel':3,'Monastery':6,'Shrine':3,'Stupa':3,'Hall':4,'Building':3}; k=next((v for a,v in w.items() if a.lower() in q[0].lower()),0)
    if not k: continue
    c=int((float(q[1])+half)/px); r=int((float(q[3])+half)/px)
    if 9<c<S-9 and 9<r<S-9: col[r-k-1:r+k+2,c-k-1:c+k+2]=(.22,.14,.10); col[r-k:r+k+1,c-k:c+k+1]=(.95,.86,.72) if k<6 else (.80,.30,.16)
o=np.ascontiguousarray(np.clip(col,0,1)[::-1].astype('f4')); b=oiio.ImageBuf(oiio.ImageSpec(S,S,3,oiio.FLOAT)); b.set_pixels(b.roi,o); b.set_write_format(oiio.UINT8); assert b.write(OUT+'/Loading/Map.png'); print('DONE',S,H.min(),H.max())
