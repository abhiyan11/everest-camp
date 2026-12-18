"""Trace real rivers from the elevation tile (priority-flood + D8 flow accumulation) and score lake sites."""
import gzip,sys,os,heapq,numpy as np
W=sys.argv[-1]; d=np.frombuffer(gzip.open(f'{W}/dem/N27E086.hgt.gz').read(),'>i2').reshape(3601,3601).astype('f8')
LA,LO=27.8069,86.7140; MY=110780.; MX=111320*np.cos(np.radians(LA))
R0=(28-LA)*3600; C0=(LO-86)*3600
r1,r2=0,int(R0+420); c1,c2=int(C0-1150),int(C0+1010); z=d[r1:r2,c1:c2]; nr,nc=z.shape; print('catchment grid',z.shape)
zz=z.ravel().tolist(); n=nr*nc; parent=[-1]*n; done=bytearray(n); heap=[]; order=[]
for r in range(nr):
    for c in((0,nc-1) if 0<r<nr-1 else range(nc)): i=r*nc+c; done[i]=1; heap.append((zz[i],i))
heapq.heapify(heap); D=[-nc-1,-nc,-nc+1,-1,1,nc-1,nc,nc+1]
while heap:
    h,i=heapq.heappop(heap); order.append(i); r,c=divmod(i,nc)
    if r in(0,nr-1) or c in(0,nc-1): cand=[i+k for k in D if 0<=i+k<n and abs((i+k)%nc-c)<=1]
    else: cand=[i+k for k in D]
    for j in cand:
        if not done[j]: done[j]=1; parent[j]=i; heapq.heappush(heap,(max(h,zz[j]),j))
acc=[1.0]*n
for i in reversed(order):
    if parent[i]>=0: acc[parent[i]]+=acc[i]
cell=(MY/3600)*(MX/3600)/1e6; acc=np.array(acc)*cell; print('max catchment km2',acc.max())
T=6.0; ch=np.where(acc>T)[0]; kids={}
for i in ch:
    p=parent[i]
    if p>=0: kids.setdefault(p,[]).append(i)
# main stem = biggest child; each stream runs from its head until it joins a bigger one
main={p:max(k,key=lambda i:acc[i]) for p,k in kids.items()}; used=set(); streams=[]
for i in sorted(ch,key=lambda i:acc[i]):
    if i in kids: continue
    s=[i]
    while parent[s[-1]]>=0:
        p=parent[s[-1]]; s.append(p)
        if main.get(p)!=s[-2]: break
    streams.append(s)
out=[]; H=8128
for s in streams:
    a=np.array(s); r,c=np.divmod(a,nc); x=((c+c1)-C0)/3600*MX; y=(R0-(r+r1))/3600*MY
    k=(abs(x)<H+200)&(abs(y)<H+200)
    if k.sum()<12: continue
    out.append(np.stack([x,y,z[r,c],acc[a]],1)[k])
out.sort(key=lambda s:-s[:,3].max())
np.savez(f'{W}/w/rivers.npz',**{f's{i}':s for i,s in enumerate(out)})
for i,s in enumerate(out): print(i,len(s),'acc %.0f-%.0f'%(s[0,3],s[-1,3]),'from',s[0,:3].round(),'to',s[-1,:3].round())
# lake scoring
zc=d; 
def area(x,y,L):
    r=int(round(R0-y/MY*3600)); c=int(round(C0+x/MX*3600)); seen={(r,c)}; q=[(r,c)]
    while q:
        a,b=q.pop()
        for da,db in((1,0),(-1,0),(0,1),(0,-1)):
            t=(a+da,b+db)
            if t not in seen and 0<=t[0]<3601 and 0<=t[1]<3601 and d[t]<L:
                seen.add(t); q.append(t)
                if len(seen)>9000: return None
    return len(seen)*cell
print('lake sites')
for i in range(min(3,len(out))):
    s=out[i]
    for k in range(40,len(s)-5,20):
        x,y,h=s[k,:3]
        print(i,k,(round(x),round(y),round(h)),'local slope %.3f'%((s[max(0,k-25),2]-h)/(25*33)))
