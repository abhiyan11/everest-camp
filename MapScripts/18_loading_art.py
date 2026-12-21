"""Poster-style slides for the loading screen. args: <figures folder> <pictures folder> <out folder> <preview.jpg>"""
import sys
from PIL import Image, ImageFilter, ImageChops, ImageEnhance, ImageDraw, ImageFont, ImageOps
F, P, O, PREV = sys.argv[1:5]
def paint(im, steps, ink, med):
    im=im.convert('RGB')
    for _ in range(2): im=im.filter(ImageFilter.MedianFilter(med))
    h,s,v=im.convert('HSV').split()
    n=255/steps; v=v.point([min(255,int(round((x/255)**.85*steps)*n)) for x in range(256)]).filter(ImageFilter.ModeFilter(5)); s=s.point([min(255,int(x*1.25)) for x in range(256)])
    flat=Image.blend(Image.merge('HSV',(h,s,v)).convert('RGB'),ImageEnhance.Color(im).enhance(1.3),.35)
    g=im.convert('L').filter(ImageFilter.GaussianBlur(1.2)); e=ImageChops.difference(g.filter(ImageFilter.GaussianBlur(1)),g.filter(ImageFilter.GaussianBlur(4))).point([0 if x<ink else min(255,(x-ink)*28) for x in range(256)]).filter(ImageFilter.GaussianBlur(.7))
    return Image.composite(Image.new('RGB',im.size,(16,14,24)),flat,e)
def back(n,size=(2048,1152)):
    im=ImageOps.fit(Image.open(f'{P}/{n}.jpg').convert('RGB'),size,Image.LANCZOS); a=paint(im,7,13,5)
    tint=Image.new('RGB',size,(255,196,140)); a=Image.blend(a,ImageChops.multiply(a,tint),.45)
    sh=Image.linear_gradient('L').resize(size).point([0 if x<130 else int((x-130)*1.1) for x in range(256)]); return Image.composite(Image.new('RGB',size,(10,10,20)),a,sh)
def fig(n):
    im=Image.open(f'{F}/{n}.png').convert('RGBA'); im=im.crop(im.getchannel('A').getbbox()); pad=24; q=Image.new('RGBA',(im.width+2*pad,im.height+pad),(0,0,0,0)); q.paste(im,(pad,pad)); a=q.getchannel('A')
    base=Image.new('RGB',q.size,(60,50,50)); base.paste(q,(0,0),q); c=paint(base,6,12,3); out=a.filter(ImageFilter.MaxFilter(13)).filter(ImageFilter.GaussianBlur(1))
    r=Image.new('RGB',q.size,(14,12,20)); r.paste(c,(0,0),a); r.putalpha(out); return r
bg={n:back(n) for n in ('village','meadow','aerial','river','shrine','monastery','lake')}; fg={n:fig(n) for n in ('hero','portrait','rider','rider_side')}
for n,i in bg.items(): i.save(f'{O}/L_{n}.jpg',quality=90)
for n,i in fg.items(): i.thumbnail((1400,1400),Image.LANCZOS); i.save(f'{O}/F_{n}.png')
S=[('village','hero',.70,1.35,-.30),('meadow','rider',.66,1.0,0),('aerial','portrait',.72,1.0,0),('river','rider_side',.64,.8,-.02)]
sheet=Image.new('RGB',(1920,1080)); imp=lambda s:ImageFont.truetype('C:/Windows/Fonts/impact.ttf',s)
for k,(b,f,x,h,y) in enumerate(S):
    a=bg[b].resize((1920,1080)); g=fg[f]; H=int(1080*h); g=g.resize((g.width*H//g.height,H),Image.LANCZOS); a.paste(g,(int(1920*x-g.width/2),int(1080-H-1080*y)),g); d=ImageDraw.Draw(a)
    d.text((90,70),'EVEREST CAMP',font=imp(120),fill='white',stroke_width=4,stroke_fill=(16,14,24)); d.text((96,760),'SPECIAL THANKS',font=imp(44),fill=(255,196,70),stroke_width=3,stroke_fill=(16,14,24)); d.text((96,820),'@a_bn56',font=imp(76),fill='white',stroke_width=3,stroke_fill=(16,14,24)); d.text((96,910),'@sugg.aam',font=imp(76),fill='white',stroke_width=3,stroke_fill=(16,14,24)); d.text((96,1000),'@avinesh_7371',font=imp(60),fill='white',stroke_width=3,stroke_fill=(16,14,24))
    sheet.paste(a.resize((960,540),Image.LANCZOS),((k%2)*960,(k//2)*540))
sheet.save(PREV,quality=92)
