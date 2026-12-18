# Every sound of the game, made from numbers: an original theme, menu clicks, steps, breathing, wind, birds, river, engines and crashes.
# blender -b --factory-startup --python 20_audio.py -- <folder of the Unity package>
import numpy as np,wave,os,sys
OUT=sys.argv[sys.argv.index('--')+1]+'/Audio'; os.makedirs(OUT,exist_ok=True)
R=44100; rng=np.random.default_rng(7); TAU=2*np.pi
T=lambda s:np.arange(int(R*s))/R
noise=lambda n:rng.standard_normal(n)
def band(x,lo,hi,soft=.25):                                                      # smooth band filter, loops without a click
    f=np.fft.rfftfreq(len(x),1/R); X=np.fft.rfft(x); lf=np.log2(np.maximum(f,1)); g=1/(1+np.exp(-(lf-np.log2(max(lo,1)))/soft*2))*1/(1+np.exp((lf-np.log2(hi))/soft*2)); return np.fft.irfft(X*g,len(x))
def env(t,a,d): return np.minimum(1,t/a)*np.exp(-np.maximum(0,t-a)/d)
def save(n,x,peak=.9,loop=False):
    x=np.atleast_2d(np.asarray(x,float)); x=x if x.shape[0]<=2 else x.T; x=x-x.mean(1,keepdims=True)
    if not loop: k=min(400,x.shape[1]//4); x[:,-k:]*=np.linspace(1,0,k); x[:,:32]*=np.linspace(0,1,32)
    x=x/np.abs(x).max()*peak; d=(x.T*32767).astype('<i2')
    with wave.open(f'{OUT}/{n}.wav','wb') as w: w.setnchannels(x.shape[0]); w.setsampwidth(2); w.setframerate(R); w.writeframes(d.tobytes())
    print(n,x.shape[0],round(x.shape[1]/R,2),'s rms',round(float(np.sqrt((x**2).mean())),3))
def room(x,sec=2.2,wet=.35,lo=180,hi=6000,wrap=False):                           # stereo hall
    n=x.shape[-1]; L=int(R*sec); t=np.arange(L)/R; o=[]
    for c in range(2):
        ir=band(noise(L),lo,hi)*np.exp(-t*6.9/sec)*np.minimum(1,t/.012); ir/=np.sqrt((ir**2).sum()); s=x if x.ndim==1 else x[c]
        N=n if wrap else n+L; y=np.fft.irfft(np.fft.rfft(s,N)*np.fft.rfft(ir,N),N)[:n]; o.append(s*(1-wet*.4)+y*wet)
    return np.array(o)

# ---------------------------------------------------------------- the theme: 24 bars of 4 beats, 84 beats a minute, D minor pentatonic
BPM=84; B=60/BPM; BARS=24; N=int(R*B*4*BARS); hz=lambda m:440*2**((m-69)/12)
dry=np.zeros((2,N)); hall=np.zeros((2,N))
def put(buf,x,at,pan=0.,g=1.):
    i=int(at*R)%N; idx=(i+np.arange(len(x)))%N; np.add.at(buf[0],idx,x*g*np.sqrt((1-pan)/2)); np.add.at(buf[1],idx,x*g*np.sqrt((1+pan)/2))
def pluck(m,s=2.6,bright=.5):                                                    # tungna / sarangi-like plucked string
    f=hz(m); t=T(s); x=np.zeros(len(t))
    for k in range(1,16): x+=np.sin(TAU*f*k*np.sqrt(1+.00012*k*k)*t+k)*np.exp(-t*(1.3+.75*k))*(bright**(k*.32))/k*abs(np.sin(np.pi*k*.21))
    return x*np.minimum(1,t/.002)+band(noise(len(t)),1500,6000)*np.exp(-t*160)*.05
def flute(m,s,frm=None,vib=.5):                                                  # bansuri: breath, slow vibrato, little slides
    t=T(s); f=hz(m)*np.ones(len(t))
    if frm: f=hz(frm)+(hz(m)-hz(frm))*(1-np.exp(-t/.045))
    v=np.clip((t-.25)/.5,0,1)*vib; f=f*(1+.0065*v*np.sin(TAU*5.1*t+1)); ph=np.cumsum(f)/R*TAU; e=np.minimum(1,t/.07)*np.minimum(1,(s-t)/.14)*(1+.12*v*np.sin(TAU*5.1*t))
    br=band(noise(len(t)),hz(m)*.9,hz(m)*3.2,.4); br/=np.abs(br).max()+1e-9
    return e*(np.sin(ph)+.34*np.sin(2*ph+.4)+.13*np.sin(3*ph)+.05*np.sin(4*ph)+br*.10*(1+1.5*np.exp(-t*18)))
def pad(ms,s):
    t=T(s); o=np.zeros((2,len(t))); e=np.minimum(1,t/1.1)*np.minimum(1,(s-t)/1.3)
    for m in ms:
        for c in range(2):
            for d in (-.06,.0,.07):
                f=hz(m+d*(1 if c else -1.2)); ph=rng.uniform(0,TAU)
                for k,a in ((1,1),(2,.42),(3,.22),(4,.10),(5,.06)): o[c]+=np.sin(TAU*f*k*t+ph*k)*a*(1+.25*np.sin(TAU*.13*t+k+c))
    return o*e/len(ms)
def madal(kind):                                                                # the Nepali hand drum: deep and high side
    t=T(.7)
    if kind=='D': return np.sin(TAU*(74*t+9*(1-np.exp(-t*22))))*np.exp(-t*7)*1.1+band(noise(len(t)),200,1800)*np.exp(-t*70)*.12
    if kind=='t': return (np.sin(TAU*318*t)+.6*np.sin(TAU*492*t)+.3*np.sin(TAU*655*t))*np.exp(-t*24)*.5+band(noise(len(t)),900,5000)*np.exp(-t*110)*.12
    return np.sin(TAU*210*t)*np.exp(-t*34)*.45+band(noise(len(t)),600,3500)*np.exp(-t*130)*.14
def boom(): t=T(2.4); return np.sin(TAU*(44*t+3.2*(1-np.exp(-t*9))))*np.exp(-t*2.1)+band(noise(len(t)),40,260)*np.exp(-t*7)*.5
def bell(f=523.25): t=T(5.5); return sum(np.sin(TAU*f*r*t+r)*np.exp(-t*d)*a for r,d,a in ((.5,.5,.5),(1,.7,1),(1.19,1.0,.5),(1.5,1.3,.35),(2,1.7,.5),(2.74,2.6,.25),(3.76,3.8,.15)))*np.minimum(1,t/.003)
CH=[[38,50,57,62,65],[34,46,58,62,65],[41,53,57,60,65],[36,48,55,60,64]]*4+[[43,50,58,62,67],[38,50,57,62,65],[34,46,58,62,65],[36,48,55,60,67]]*2
for b,c in enumerate(CH):
    g=.5 if b<4 else .62 if b<16 else .75; x=pad(c[1:],B*4+1.2); i=(int(b*4*B*R)+np.arange(x.shape[1]))%N; np.add.at(hall[0],i,x[0]*g*.16); np.add.at(hall[1],i,x[1]*g*.16)
    t=T(B*4); put(dry,(np.sin(TAU*hz(c[0])*t)+.35*np.sin(TAU*hz(c[0])*2*t))*np.minimum(1,t/.05)*np.minimum(1,(B*4-t)/.2),b*4*B,0,.20)
    ar=[c[1]+12,c[2]+12,c[3]+12,c[4]+12,c[3]+12,c[2]+12,c[4]+12,c[3]+12]
    if b>=2:
        for k,m in enumerate(ar): put(hall,pluck(m,2.4,.42 if b<8 else .55),(b*4+k*.5)*B+rng.uniform(0,.008),(-.35 if k%2 else .35),.17*(1 if k%4==0 else .72))
    if b>=8:
        for p,k in ((0,'D'),(.75,'k'),(1,'t'),(1.5,'t'),(2,'D'),(2.5,'D'),(3,'t'),(3.5,'k'),(3.75,'k')): put(hall,madal(k),(b*4+p)*B+rng.uniform(0,.006),.15 if k=='D' else -.2,(.34 if k=='D' else .26)*(1 if b>=12 else .7))
    if b%4==0: put(hall,boom(),b*4*B,0,.5 if b>=8 else .32)
    if b in (0,8,16): put(hall,bell(293.66),b*4*B,.1,.10)
MEL=[(16,2,74),(18,1,77),(19,1,79),(20,3,81),(23,1,79),(24,1.5,77),(25.5,.5,79),(26,2,77),(28,3.5,72),(32,1.5,74),(33.5,.5,77),(34,1,79),(35,1,81),(36,2,84),(38,1,81),(39,1,79),(40,1.5,81),(41.5,.5,79),(42,1,77),(43,1,74),(44,3.5,76),
     (48,1,81),(49,1,84),(50,2,86),(52,1.5,84),(53.5,.5,81),(54,2,82),(56,1,81),(57,1,79),(58,1,77),(59,1,79),(60,3.6,79),(64,1.5,82),(65.5,.5,81),(66,2,79),(68,1,77),(69,1,79),(70,2,81),(72,1.5,86),(73.5,.5,84),(74,1,82),(75,1,81),(76,3,79),(79,1,76),(80,2,79),(82,1,82),(83,1,86),(84,3,81),(87,1,79),(88,2,77),(90,1,74),(91,1,72),(92,3.6,74)]
prev=None
for at,l,m in MEL: put(hall,flute(m,l*B*1.02,prev if prev and abs(prev-m)<6 else None),at*B,-.08,.155); prev=m
w=band(noise(N),180,1100,.6)*(1+.6*np.sin(TAU*np.arange(N)/N*5)); theme=dry+room(hall,3.2,.55,wrap=True)+w/np.abs(w).max()*.03
theme=np.tanh(theme*1.5)/1.5; save('Theme',theme,.86,True)

# ---------------------------------------------------------------- menu
def tone(fs,s,d,g=1): t=T(s); return sum(np.sin(TAU*f*t)*a for f,a in fs)*env(t,.002,d)*g
save('UI_Move',room(tone(((1174.7,1),(2349.3,.25)),.35,.030)+band(noise(int(R*.35)),2500,9000)*np.exp(-T(.35)*220)*.25,.5,.25),.35)
x=np.zeros(int(R*1.1));
for k,(f,a) in enumerate(((587.33,0),(880,.055),(1174.7,.11))): y=tone(((f,1),(f*2,.35),(f*3,.12)),.8,.16); i=int(a*R); x[i:i+len(y)]+=y
save('UI_Select',room(x,1.2,.4),.55)
x=np.zeros(int(R*.7))
for k,(f,a) in enumerate(((880,0),(587.33,.06))): y=tone(((f,1),(f*2,.25)),.5,.08); i=int(a*R); x[i:i+len(y)]+=y
save('UI_Back',room(x,.8,.35),.45)
t=T(3.4); sw=band(noise(len(t)),90,2600,.5)*np.clip(t/1.1,0,1)**2*np.where(t<1.1,1,np.exp(-(t-1.1)*3)); y=np.zeros(len(t)); bm=boom(); i=int(1.1*R); y[i:i+len(bm)]=bm[:len(y)-i]; bl=bell(587.33); y[i:]+=bl[:len(y)-i]*.22; save('UI_Start',room(sw/np.abs(sw).max()*.5+y,2.4,.4),.8)

# ---------------------------------------------------------------- steps: heel, roll, toe
def step(kind,k):
    s=.42; t=T(s); n=len(t); o=np.zeros(n)
    def hit(at,lo,hi,d,g): e=np.where(t>at,np.minimum(1,(t-at)/.004)*np.exp(-(t-at)/d),0); x=band(noise(n),lo,hi); return x/np.abs(x).max()*e*g
    def grains(cnt,lo,hi,a,b,g):
        x=np.zeros(n)
        for _ in range(cnt): i=int(rng.uniform(a,b)*R); m=int(R*rng.uniform(.002,.009)); m=min(m,n-i); x[i:i+m]+=noise(m)*np.exp(-np.arange(m)/m*4)*rng.uniform(.2,1)
        x=band(x,lo,hi); return x/(np.abs(x).max()+1e-9)*g
    d=rng.uniform(.085,.12)
    if kind=='Grass': o=hit(0,60,260,.03,.75)+hit(.01,900,5200,.045,.34)+grains(34,1500,7500,.0,.2,.34)+hit(d,700,4200,.05,.22)
    if kind=='Gravel': o=hit(0,90,420,.022,.7)+grains(70,1100,6500,.0,.22,.85)+grains(30,500,2500,d,.3,.4)
    if kind=='Stone': o=hit(0,130,700,.016,1)+hit(.002,1800,6500,.010,.35)+hit(d,300,1800,.016,.38)+grains(12,2500,8000,.02,.2,.12)
    if kind=='Wood': o=(np.sin(TAU*rng.uniform(118,140)*t)*np.exp(-t*30)+.5*np.sin(TAU*rng.uniform(235,270)*t)*np.exp(-t*42))*.9+hit(0,300,2400,.014,.5)+hit(d,200,1500,.02,.3)
    if kind=='Snow': o=hit(0,70,300,.035,.5)+grains(150,1300,5200,.0,.26,.8)
    return o
for k in ('Grass','Gravel','Stone','Wood','Snow'):
    for i in range(4): save(f'Step_{k}_{i}',step(k,i),.8)
for i in range(3):
    t=T(.8); n=len(t); x=band(noise(n),300,5200,.5)*env(t,.02,.11); b=np.zeros(n)
    for _ in range(22): a=rng.uniform(.03,.6); f=rng.uniform(380,1500); m=int(R*.05); j=int(a*R); m=min(m,n-j); u=np.arange(m)/R; b[j:j+m]+=np.sin(TAU*(f*u+f*5*u*u))*np.exp(-u*70)*rng.uniform(.1,.5)
    save(f'Water_{i}',x/np.abs(x).max()*.8+b*.5,.8)
t=T(.7); save('Land',np.sin(TAU*(62*t+2*(1-np.exp(-t*30))))*np.exp(-t*13)+step('Grass',0)[:1].sum()*0+np.pad(step('Gravel',1),(0,len(t)-int(R*.42)))*.5,.85)
for i in range(2): t=T(.5); x=band(noise(len(t)),700,5200,.5)*np.sin(np.pi*np.clip(t/.34,0,1))**2*(1+.5*np.sin(TAU*23*t)); save(f'Cloth_{i}',x,.45)

# ---------------------------------------------------------------- voice without words: breathing shaped by the mouth and nose
def breath(s,inn,g=1,voice=0.,f0=120):
    t=T(s); n=len(t); e=np.sin(np.pi*np.clip(t/s,0,1)**(.75 if inn else .5))**1.4; x=noise(n)
    F=((480,180,1.),(1350,320,.75),(2600,500,.55),(3900,900,.35)) if inn else ((620,200,1.),(1150,280,.7),(2400,450,.35),(3400,800,.18))
    f=np.fft.rfftfreq(n,1/R); sh=sum(a/(1+((f-c)/w)**2) for c,w,a in F)
    if voice: ph=np.cumsum(f0*(1.12-.35*t/s))/R*TAU; x=x*(1-voice*.6)+voice*9*sum(np.sin(k*ph)/k for k in range(1,22))*np.exp(-((t-s*.22)/(s*.28))**2)
    y=np.fft.irfft(np.fft.rfft(x)*sh,n)*e; return y/np.abs(y).max()*g
gap=lambda s:np.zeros(int(R*s))
save('Breath_Hard',np.concatenate([breath(.42,True,.75),gap(.04),breath(.50,False,1),gap(.06),breath(.40,True,.7),gap(.05),breath(.52,False,.95),gap(.07)]),.6,True)
save('Breath_Calm',np.concatenate([breath(1.0,True,.5),gap(.25),breath(1.3,False,.6),gap(1.1)]),.35,True)
save('Effort_0',breath(.26,False,1,.55,135),.6); save('Effort_1',breath(.34,False,1,.5,120),.6); save('Hurt_0',breath(.48,False,1,.8,150),.75); save('Hurt_1',breath(.62,False,1,.75,128),.75)

# ---------------------------------------------------------------- nature
n=int(R*14); cyc=np.arange(n)/n*TAU; g=1+.45*np.sin(cyc*2+1)+.3*np.sin(cyc*5); w=[(band(noise(n),110,620,.5)*g+.35*band(noise(n),700,1900,.35)*g**2) for _ in range(2)]; save('Wind',w,.6,True)
n=int(R*9); r=[band(noise(n),250,1600,.6)+.6*band(noise(n),1500,6000,.6)*(1+.3*np.sin(np.arange(n)/n*TAU*7)) for _ in range(2)]; save('River',r,.6,True)
def chirp(seq):
    o=[]
    for f0,f1,s,gp in seq: t=T(s); f=f0+(f1-f0)*(t/s)+rng.uniform(40,120)*np.sin(TAU*rng.uniform(25,45)*t); o+=[np.sin(np.cumsum(f)/R*TAU)*np.sin(np.pi*t/s)**.8,gap(gp)]
    return np.concatenate(o+[gap(.2)])
for i,q in enumerate(([(3900,4700,.09,.05),(4700,3600,.12,.07),(3900,4700,.09,.05),(4700,3500,.14,.1)],[(2900,3300,.22,.12),(3300,2500,.30,.1)],[(5200,4400,.05,.04)]*7,[(2200,2900,.14,.08),(2900,2900,.16,.06),(2900,2100,.26,.1)])): save(f'Bird_{i}',room(chirp(q),1.6,.4,900,7000),.5)
save('Bell',room(bell(415.3),4,.4),.6)

# ---------------------------------------------------------------- engines: one loop at a steady speed each, the game changes the pitch
def engine(cyl,fire,s,rough,muf,seed):
    r=np.random.default_rng(seed); beats=int(round(fire*s)); n=int(R*beats/fire); o=np.zeros(n); per=R/fire
    amp=1+rough*r.standard_normal(cyl); L=int(R*.16); t=np.arange(L)/R
    for b in range(beats):
        i=int(b*per+r.normal(0,per*.012)); k=b%cyl; p=amp[k]*(1+r.normal(0,.06)); u=p*(np.exp(-t*58)*np.sin(TAU*(64+5*k)*t)+.6*np.exp(-t*95)*np.sin(TAU*(142+9*k)*t+.6)+.32*np.exp(-t*170)*np.sin(TAU*(395+20*k)*t)); u[:int(R*.02)]+=r.standard_normal(int(R*.02))*np.exp(-t[:int(R*.02)]*260)*.20*p
        np.add.at(o,(i+np.arange(L))%n,u)
    x=band(o,38,muf,.5); mech=band(r.standard_normal(n),1400,5200,.4)*(1+.6*np.sin(np.arange(n)/n*TAU*beats)); return np.tanh(x/np.abs(x).max()*1.7)+mech/np.abs(mech).max()*.07
save('Engine_Bike',engine(1,22,2.5,.05,3600,3),.8,True); save('Engine_Diesel',engine(4,44,2.5,.10,1900,5),.8,True)
t=T(1.5); x=band(noise(len(t)),250,1800)*(.5+.5*np.sign(np.sin(TAU*9.5*t)))*np.where(t<.85,1,0); y=np.sin(np.cumsum(170+60*np.abs(np.sin(TAU*4.7*t)))/R*TAU)*np.where(t<.85,.7,0); e=np.tile(engine(4,44,1.5,.1,1900,6),2)[:len(t)]; save('Starter',x/np.abs(x).max()*.5+y*.4+e*np.clip((t-.8)/.1,0,1)*np.exp(-np.maximum(0,t-1.0)*1.5),.7)
t=T(.6); save('Door_Open',np.sin(TAU*210*t)*np.exp(-t*50)*.5+band(noise(len(t)),700,4200)*(np.exp(-t*90)+.5*np.where(t>.07,np.exp(-(t-.07)*70),0))*2,.6)
save('Door_Shut',(np.sin(TAU*(78*t+1.5*(1-np.exp(-t*40))))*np.exp(-t*17)*1.2+band(noise(len(t)),150,2400)*np.exp(-t*40)*1.6),.8)
t=T(1.0); save('Horn',sum(np.tanh(2*np.sin(TAU*f*t)) for f in (392,494))*np.minimum(1,t/.02)*np.minimum(1,(1-t)/.05),.6,True)
n=int(R*3); x=np.zeros(n)
for _ in range(2600): i=rng.integers(0,n); m=int(R*rng.uniform(.002,.008)); np.add.at(x,(i+np.arange(m))%n,noise(m)*np.exp(-np.arange(m)/m*4)*rng.uniform(.1,1)**2)
save('Roll',band(x,180,4200,.5)+.8*band(noise(n),60,400)*1.2,.6,True)
n=int(R*2); save('Skid',band(x[:n]*0+noise(n),700,3000,.4)*(1+.25*np.sin(np.arange(n)/n*TAU*37))+band(x[:n],300,2500),.6,True)
t=T(1.6); n=len(t); x=np.sin(TAU*(52*t+3*(1-np.exp(-t*25))))*np.exp(-t*8)*1.3+band(noise(n),150,5200)*np.exp(-t*13)*1.5
for _ in range(16): a=rng.uniform(0,.8)**1.6; i=int(a*R); m=n-i; u=np.arange(m)/R; f=rng.uniform(500,3600); x[i:]+=(np.sin(TAU*f*u)+.6*np.sin(TAU*f*1.51*u))*np.exp(-u*rng.uniform(14,40))*rng.uniform(.05,.28)
save('Crash',room(x,.9,.2),.9)
t=T(.4); save('Knock',(np.sin(TAU*112*t)*np.exp(-t*26)+.7*np.sin(TAU*243*t)*np.exp(-t*38))+band(noise(len(t)),250,2800)*np.exp(-t*48)*1.2,.8)
t=T(.8); x=np.zeros(len(t))
for _ in range(14): i=int(rng.uniform(0,.3)**1.4*R); m=len(t)-i; u=np.arange(m)/R; x[i:]+=(np.sin(TAU*rng.uniform(150,900)*u)*np.exp(-u*45)+band(noise(m),600,6000)*np.exp(-u*80)*1.4)*rng.uniform(.3,1)
save('Wood_Break',x,.85)
print('DONE',len(os.listdir(OUT)))
