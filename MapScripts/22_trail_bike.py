# A second paint job for the trail bike: white and blue. python 22_trail_bike.py <folder of the Unity package>
import sys; from PIL import Image,ImageDraw,ImageFont
T=sys.argv[1]+'/Textures/'; im=Image.open(T+'T_Bike_D.png').convert('RGB'); d=ImageDraw.Draw(im); S=im.size[0]; C=S//8
for i,c in ((2,(22,70,168)),(3,(238,240,242))): d.rectangle((i*C,S//2,i*C+C-1,S//2+C-1),fill=c)
for s in (0,1):
    p=Image.new('RGB',(2048,2048),(236,238,240)); q=ImageDraw.Draw(p); L=lambda a,b,c:q.polygon([(0,a*2048),(2048,(a-.55)*2048),(2048,(b-.55)*2048),(0,b*2048)],fill=c)
    L(.84,1.18,(18,62,160)); L(1.195,1.235,(200,28,30)); L(1.26,1.30,(18,62,160)); L(1.325,1.345,(18,62,160))
    if s: p=p.transpose(Image.FLIP_LEFT_RIGHT); q=ImageDraw.Draw(p)
    f=lambda z:ImageFont.truetype('C:/Windows/Fonts/ariblk.ttf',z); x=1130 if s==0 else 900
    q.text((x,600),'VR',font=f(330),fill=(16,20,30),anchor='mm'); q.text((x,830),'TRAIL 220',font=f(130),fill=(200,28,30),anchor='mm')
    im.paste(p.resize((S//2,S//2),Image.LANCZOS),(s*S//2,0))
im.save(T+'T_Bike2_D.png'); print('ok')
