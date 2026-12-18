import gzip,sys,numpy as np
for m in('scipy','PIL','OpenImageIO','numba','openvdb'):
    try: x=__import__(m); print(m,'ok',getattr(x,'__version__',''))
    except Exception as e: print(m,'no')
d=np.frombuffer(gzip.open(sys.argv[-1]).read(),'>i2').reshape(3601,3601).astype('f4')
print('DEM',d.min(),d.max(),'voids',(d<-1000).sum())
def h(lat,lon): return d[round((28-lat)*3600),round((lon-86)*3600)]
for n,a,o in(('Namche',27.8069,86.7140),('Thamserku',27.7903,86.7867),('Khumbila',27.8480,86.7060),('Everest',27.9881,86.9250),('AmaDablam',27.8614,86.8611),('Kongde',27.7930,86.6450)):
    r,c=round((28-a)*3600),round((o-86)*3600); print(n,h(a,o),'max nearby',d[max(0,r-25):r+25,c-25:c+25].max())
