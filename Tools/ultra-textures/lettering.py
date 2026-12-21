"""Prayer flags, carved mani stones, signboards and the plane's markings, as textures.   python lettering.py <Namche folder>
Windows only: lettering.ps1 draws the letters. Om Mani Padme Hum is written as it is on real flags and stones."""
import json, os, subprocess, sys, tempfile
import numpy as np
from PIL import Image, ImageFilter
here, out = os.path.dirname(os.path.abspath(__file__)), os.path.join(sys.argv[1], 'Textures')
OM, SYL, LUNG = 'ཨོཾ་མ་ཎི་པདྨེ་ཧཱུྃ', ['ཨོཾ', 'མ', 'ཎི', 'པད', 'མེ', 'ཧཱུྃ'], 'རླུང་རྟ'
HIM, DEV, LAT = 'Microsoft Himalaya', 'Nirmala UI', 'Bahnschrift'
jobs = []
for k in range(5):                                                      # one print for each colour, so no two neighbours are alike
    T = [dict(s=(OM + '།  ') * 3, font=HIM, size=118 + k % 2 * 8, x=512, y=150 + i * 118, fit=840) for i in range(4)]
    T += [dict(s=LUNG if k % 2 else SYL[k], font=HIM, size=400, x=512, y=985, bold=True)]
    T += [dict(s=SYL[(k + i) % 6], font=HIM, size=170, x=[190, 834, 190, 834][i], y=[790, 790, 1190, 1190][i], bold=True) for i in range(4)]
    T += [dict(s=(OM + '།  ') * 3, font=HIM, size=118, x=512, y=1400 + i * 118, fit=840) for i in range(5)]
    jobs.append(dict(name=f'flag{k}', w=1024, h=2048, frames=[[60, 60, 904, 1928, 10], [82, 82, 860, 1884, 4]], rings=[[512, 990, 215, 9], [512, 990, 238, 4]], text=T))
jobs.append(dict(name='mani', w=2048, h=2048, frames=[], rings=[], text=[dict(s=OM, font=HIM, size=520, x=1024, y=256 + i * 512, fit=1840, bold=True) for i in range(4)]))
jobs.append(dict(name='board', w=4096, h=512, frames=[[24, 24, 4048, 464, 8]], rings=[], text=[
    dict(s='नाम्चे विमानस्थल', font=DEV, size=210, x=2048, y=165, bold=True), dict(s='NAMCHE AIRSTRIP   ·   SOLUKHUMBU, NEPAL   ·   ELEV 3,390 M', font=LAT, size=112, x=2048, y=385)]))
jobs.append(dict(name='gate', w=2048, h=512, frames=[[14, 14, 2020, 484, 6]], rings=[], text=[dict(s='यात्रु प्रवेशद्वार', font=DEV, size=190, x=1024, y=175, bold=True), dict(s='PASSENGER GATE', font=LAT, size=120, x=1024, y=385)]))
jobs.append(dict(name='livery', w=4096, h=512, frames=[], rings=[], text=[dict(s='KHUMBU AIR', font=LAT, size=330, x=1180, y=256, bold=True), dict(s='खुम्बु एयर', font=DEV, size=270, x=3060, y=250, bold=True)]))
jobs.append(dict(name='reg', w=1024, h=256, frames=[], rings=[], text=[dict(s='9N-KMB', font=LAT, size=230, x=512, y=128, bold=True)]))
jobs.append(dict(name='num32', w=1024, h=1024, text=[dict(s='32', font=LAT, size=900, x=512, y=500, fit=900, bold=True)], rings=[]))
for j in jobs:
    j.setdefault('frames', [])
json.dump(jobs, open(os.path.join(here, 'lettering.json'), 'w', encoding='utf8'), ensure_ascii=False)
tmp = tempfile.mkdtemp()
print(subprocess.run(['powershell', '-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-File', os.path.join(here, 'lettering.ps1'), '-Out', tmp], capture_output=True, text=True, encoding='utf8', errors='replace'))
os.remove(os.path.join(here, 'lettering.json'))
L = lambda n: Image.open(os.path.join(tmp, n + '.png')).convert('L')
rng = np.random.default_rng(4)


def cloud(w, h, cells, seed):
    r = np.random.default_rng(seed)
    a = np.zeros((h, w), 'f4')
    for k, c in enumerate(cells):
        a += np.asarray(Image.fromarray((r.random((max(2, c * h // w), c)) * 255).astype('u1')).resize((w, h), Image.BICUBIC), 'f4') / 255 / 2 ** k
    return a / sum(1 / 2 ** k for k in range(len(cells)))


def normal(h, strength):
    gy, gx = np.gradient(h)
    n = np.dstack([-gx * strength, gy * strength, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * 0.5 + 0.5) * 255).astype('u1'))


cols = [(26, 74, 158), (226, 222, 208), (178, 32, 30), (28, 116, 62), (222, 168, 34)]
sheet = np.zeros((2048, 5120, 3), 'f4')
hgt = np.zeros((2048, 5120), 'f4')
yy, xx = np.mgrid[0:2048, 0:1024].astype('f4')
weave = 0.5 + 0.25 * np.sin(xx * 1.57) * np.sign(np.sin(yy * 0.785)) + 0.25 * np.sin(yy * 1.57)
for k, c in enumerate(cols):
    ink = np.asarray(L(f'flag{k}').filter(ImageFilter.GaussianBlur(0.8)), 'f4') / 255
    worn = np.clip(cloud(1024, 2048, [5, 13, 40, 130], 20 + k) * 2.6 - 0.62, 0.15, 1)                 # woodblock ink never takes evenly
    fade = cloud(1024, 2048, [3, 7, 19], 40 + k)[..., None]
    base = np.array(c, 'f4') * (0.80 + 0.36 * fade) + (np.array([235, 228, 212], 'f4') - np.array(c, 'f4')) * np.clip(fade - 0.52, 0, 1) * 0.5
    base *= (0.93 + 0.12 * weave[..., None])
    dark = np.array([28, 24, 26], 'f4') if k != 1 else np.array([44, 34, 52], 'f4')
    o = base + (dark - base) * (ink * worn * 0.82)[..., None]
    fray = np.clip(1 - (2047 - yy) / 90, 0, 1)[..., None]                                                # the lower hem is frayed and bleached
    o += (np.array([205, 198, 184], 'f4') - o) * fray * 0.35 * cloud(1024, 2048, [60, 200], 60 + k)[..., None]
    o[:46] *= 0.86                                                                                        # the hem the rope runs through
    sheet[:, k * 1024:k * 1024 + 1024] = o
    hgt[:, k * 1024:k * 1024 + 1024] = weave * 0.6 + cloud(1024, 2048, [9, 27], 80 + k) * 9
Image.fromarray(np.clip(sheet, 0, 255).astype('u1')).save(os.path.join(out, 'T_Flags_D.jpg'), quality=93, subsampling=0)
normal(hgt, 0.9).save(os.path.join(out, 'T_Flags_N.jpg'), quality=93, subsampling=0)
# carved stone: the letters stand proud, painted white and rubbed off on the high edges
m = L('mani')
raised = np.asarray(m.filter(ImageFilter.GaussianBlur(3)), 'f4') / 255
rock = cloud(2048, 2048, [11, 33, 100, 300], 9)
stone = np.array([96, 95, 97], 'f4') * (0.62 + 0.72 * rock)[..., None]
paint = np.clip(cloud(2048, 2048, [7, 21, 90, 260], 10) * 3 - 0.8, 0, 1)
col = stone + (np.array([214, 208, 196], 'f4') - stone) * (raised * paint * 0.85)[..., None]
col *= 1 - 0.45 * np.clip(np.asarray(m.filter(ImageFilter.GaussianBlur(14)), 'f4') / 255 - raised, 0, 1)[..., None]
Image.fromarray(np.clip(col, 0, 255).astype('u1')).save(os.path.join(out, 'T_ManiCarved_D.jpg'), quality=93, subsampling=0)
normal(raised * 16 + rock * 11, 0.75).save(os.path.join(out, 'T_ManiCarved_N.jpg'), quality=93, subsampling=0)
# painted boards
for n, bg, fg in (('board', (18, 58, 122), (244, 242, 234)), ('gate', (232, 178, 32), (24, 22, 22))):
    a = np.asarray(L(n), 'f4')[..., None] / 255
    h, w = a.shape[:2]
    d = 0.86 + 0.24 * cloud(w, h, [6, 40, 300], 90)[..., None]
    o = (np.array(bg, 'f4') + (np.array(fg, 'f4') - np.array(bg, 'f4')) * a) * d
    Image.fromarray(np.clip(o, 0, 255).astype('u1')).save(os.path.join(out, f'T_Sign_{n.capitalize()}_D.jpg'), quality=93)
for n, c in (('livery', (18, 40, 104)), ('reg', (18, 40, 104)), ('num32', (232, 232, 230))):          # decals: colour everywhere, the letters in the alpha
    a = L(n)
    Image.merge('RGBA', [Image.new('L', a.size, v) for v in c] + [a]).save(os.path.join(out, f'T_Decal_{n.capitalize()}_D.png'))
print({f: os.path.getsize(os.path.join(out, f)) // 1024 for f in os.listdir(out) if f.startswith(('T_Flags', 'T_Mani', 'T_Sign', 'T_Decal'))})
# the plane's skin: riveted panels, one texture for all its paints (the paint colour is set on the material). U goes half way round, V runs 3 m along
W = 2048
panel = np.zeros((W, W), 'f4')
yy, xx = np.mgrid[0:W, 0:W].astype('f4')
line = lambda d, w: np.clip(1 - np.abs(d) / w, 0, 1)
rows, cols_ = [0, 410, 820, 1330, 1740], [0, 300, 640, 1024, 1390, 1720]
for r in rows:
    panel += line((yy - r + W / 2) % W - W / 2, 2.6)
for i, c in enumerate(cols_):
    panel += line((xx - c + W / 2) % W - W / 2, 2.6)
panel = np.clip(panel, 0, 1)
riv = np.zeros((W, W), 'f4')
dot = lambda dx, dy, r: np.clip(1 - (dx * dx + dy * dy) / (r * r), 0, 1)
for r in rows:
    for o in (-13, 13):
        riv += dot((xx + 11) % 22 - 11, (yy - r - o + W / 2) % W - W / 2, 3.4)
for c in cols_:
    for o in (-13, 13):
        riv += dot((xx - c - o + W / 2) % W - W / 2, (yy + 11) % 22 - 11, 3.4)
riv = np.clip(riv, 0, 1)
dent = cloud(W, W, [4, 9, 23], 70)
grime = cloud(W, W, [5, 17, 60, 200], 71)
streak = np.asarray(Image.fromarray((np.random.default_rng(72).random((10, 300)) * 255).astype('u1')).resize((W, W), Image.BICUBIC), 'f4') / 255
d = 0.985 - 0.30 * panel - 0.10 * riv - 0.10 * np.clip(grime * 2.2 - 0.95, 0, 1) - 0.09 * np.clip(streak * 1.8 - 0.9, 0, 1)
soft = np.asarray(Image.fromarray((panel * 255).astype('u1')).filter(ImageFilter.GaussianBlur(9)), 'f4') / 255
d -= 0.16 * soft                                                       # dirt settles along the seams
Image.fromarray((np.clip(np.dstack([d, d * 0.995, d * 0.98]), 0, 1) * 255).astype('u1')).save(os.path.join(out, 'T_AirSkin_D.jpg'), quality=94, subsampling=0)
normal(-panel * 2.2 + riv * 1.5 + dent * 14, 0.8).save(os.path.join(out, 'T_AirSkin_N.jpg'), quality=95, subsampling=0)
sm = np.clip(0.80 - 0.35 * panel - 0.45 * np.clip(grime * 2.2 - 0.95, 0, 1) - 0.2 * np.clip(streak * 1.8 - 0.9, 0, 1), 0, 1)
one = Image.new('L', (W, W), 40)
Image.merge('RGBA', [one, Image.fromarray((np.clip(1 - 0.5 * panel - 0.2 * soft, 0, 1) * 255).astype('u1')), Image.new('L', (W, W), 128), Image.fromarray((sm * 255).astype('u1'))]).save(os.path.join(out, 'T_AirSkin_Mask.png'))
# painted road markings: alpha is where the paint still sticks
p = np.clip(cloud(1024, 1024, [9, 40, 160, 420], 77) * 4.2 - 1.05, 0, 1)
Image.merge('RGBA', [Image.new('L', (1024, 1024), 232)] * 3 + [Image.fromarray((p * 255).astype('u1'))]).save(os.path.join(out, 'T_RoadPaint_D.png'))
# rubber on the touchdown zone
yy, xx = np.mgrid[0:1024, 0:512].astype('f4')
s = np.zeros((1024, 512), 'f4')
r = np.random.default_rng(78)
for _ in range(46):
    c, w, a, b = r.normal(256, 80), r.uniform(5, 13), r.uniform(0, 700), r.uniform(180, 600)
    s += np.clip(1 - np.abs(xx - c - (yy - a) * r.normal(0, 0.02)) / w, 0, 1) * np.clip((yy - a) / 60, 0, 1) * np.clip((a + b - yy) / 200, 0, 1) * r.uniform(0.2, 0.6)
Image.merge('RGBA', [Image.new('L', (512, 1024), 14)] * 3 + [Image.fromarray((np.clip(s, 0, 0.85) * 255).astype('u1'))]).save(os.path.join(out, 'T_TyreMarks_D.png'))
