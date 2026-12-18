"""Composite sky, ray-marched valley mist, haze, bloom and filmic grade onto a rendered EXR. usage: -- shot W out.png"""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from shots import SHOTS
SHOT, W, OUT = sys.argv[-3:]
J = json.load(open(f'{W}/w/r_{SHOT}.json'))
J.update({k: v for k, v in SHOTS[SHOT].items() if k in ('fog', 'sky_rot', 'sky_e', 'expo', 'mist_top', 'glow')})
b = oiio.ImageInput.open(f'{W}/w/r_{SHOT}.exr')
img = {}
sub = 0
while b.seek_subimage(sub, 0):
    sp = b.spec()
    a = b.read_image(sub, 0, 0, sp.nchannels, 'float')
    for i, n in enumerate(sp.channelnames):
        img[(sp.getattribute('name') or '') + '/' + n if '.' not in n else n] = a[..., i]
    sub += 1


def pick(*keys):
    for k in img:
        if all(s.lower() in k.lower() for s in keys):
            return img[k]
    raise KeyError((keys, list(img)))


rgb = np.stack([pick('combined', '.' + c) if any('combined.' + c.lower() in k.lower() for k in img) else pick('combined', '/' + c) for c in 'RGB'], -1)
al = np.clip(pick('combined', 'A') if not any('combined.a' in k.lower() for k in img) else pick('combined.a'), 0, 1)
pos = np.stack([pick('position', c) if not any(f'position.{c.lower()}' in k.lower() for k in img) else pick(f'position.{c}') for c in 'XYZ'], -1)
hh, ww = al.shape
eye = np.array(J['eye'], 'f8')
fw = np.array(J['target']) - eye
fw /= np.linalg.norm(fw)
rt = np.cross(fw, [0, 0, 1.])
rt /= np.linalg.norm(rt)
R = np.column_stack([rt, np.cross(rt, fw), -fw]).astype('f4')          # camera axes in the world
sun = np.array(J['sun'], 'f4')
px = (np.arange(ww) + .5 - ww / 2) / ww * 36 / J['lens']
py = -(np.arange(hh) + .5 - hh / 2) / ww * 36 / J['lens']
X, Y = np.meshgrid(px, py)
d = np.stack([X, Y, -np.ones_like(X)], -1) @ R.T
d = (d / np.linalg.norm(d, axis=-1, keepdims=True)).astype('f4')
# sky, sampled the same way Cycles does
k = oiio.ImageBuf(f'{W}/tex/sky_nosun.exr').get_pixels(oiio.FLOAT)
a = math.radians(J.get('sky_rot', 0))
dx, dy = d[..., 0] * math.cos(a) - d[..., 1] * math.sin(a), d[..., 0] * math.sin(a) + d[..., 1] * math.cos(a)
u = (-np.arctan2(dy, -dx) / (2 * np.pi) + .5) % 1
v = np.arccos(np.clip(np.maximum(d[..., 2], .004), -1, 1)) / np.pi
sky = bil(np.concatenate([k, k[:, :2]], 1), v * k.shape[0] - .5, u * k.shape[1]) * J.get('sky_e', 1.)
cs = d @ sun
sky = sky + np.array([1, .86, .66]) * (np.clip(cs, 0, 1)[..., None] ** 24000 * 45 + np.clip(cs, 0, 1)[..., None] ** 1500 * .9 + np.clip(cs, 0, 1)[..., None] ** 60 * .28)
# distance to the surface
p = pos / np.maximum(al, .02)[..., None]
dist = np.linalg.norm(p - eye, axis=-1).astype('f4')
dist = np.where(al < .02, 30000., np.minimum(dist, 30000.))
# valley-floor height field drives the mist
h = np.load(f'{W}/w/h3.npy', mmap_mode='r')[::32, ::32]
m = np.array(h)
for _ in range(9):
    q = np.pad(m, 1, 'edge')
    m = np.minimum.reduce([q[1:-1, 1:-1], q[:-2, 1:-1], q[2:, 1:-1], q[1:-1, :-2], q[1:-1, 2:]])
m = blur(m, 4, 3)
base, mist = J['fog']
top = J.get('mist_top', 130.)
ST = 56
t = (np.linspace(0, 1, ST + 1) ** 2.2).astype('f4')
g = .72
ph = ((1 - g * g) / (1 + g * g - 2 * g * cs) ** 1.5) / ((1 - g * g) / (1 + g * g) ** 1.5)
rng = np.random.default_rng(1)
jitr = rng.random((hh, ww)).astype('f4')


def march(dist, T, acc, kb, bn):
    i, j = bn
    TT = np.ones((j - i, ww), 'f4')
    ac = np.zeros_like(TT)
    D = np.minimum(dist[i:j], 16000)
    for s in range(ST):
        t0, t1 = t[s] * D, t[s + 1] * D
        tm = t0 + (t1 - t0) * jitr[i:j]
        q = eye + d[i:j] * tm[..., None]
        z = q[..., 2]
        vf = at(m, np.clip(q[..., 0], -H + 1, H - 1), np.clip(q[..., 1], -H + 1, H - 1))
        n = fbm(q[..., 0] / 620 + z / 900, q[..., 1] / 620, 4, 5) + .35 * fbm(q[..., 0] / 150, q[..., 1] / 150 + z / 120, 3, 6)
        up = z - vf
        dn = kb * base * np.exp(-np.maximum(z - 3000, 0) / 2600) + mist * np.clip(n * 2.2 + .28, 0, 1.4) * np.exp(-np.maximum(up - top, 0) / 110) * ss(-250, 0, up) * ss(20, 400, tm)
        a_ = np.exp(-dn * (t1 - t0))
        ac += TT * (1 - a_)
        TT *= a_
    T[i:j], acc[i:j] = TT, ac


# surfaces and open sky are marched separately and blended by coverage, so ridgelines stay clean
so = np.where(al > .98, dist, np.inf)
for _ in range(2):
    q = np.pad(so, 1, 'edge')
    so = np.where(np.isfinite(so), so, np.minimum.reduce([q[:-2, 1:-1], q[2:, 1:-1], q[1:-1, :-2], q[1:-1, 2:]]))
so = np.where(np.isfinite(so), so, dist).astype('f4')
far_ = np.full((hh, ww), 14000., 'f4')
Ts, As, Tk, Ak = (np.zeros((hh, ww), 'f4') for _ in range(4))
par(lambda bn: march(so, Ts, As, 1., bn), bands(hh, 24))
par(lambda bn: march(far_, Tk, Ak, .16, bn), bands(hh, 24))
acc = As * al + Ak * (1 - al)
hz = sky_h = np.median(sky[(d[..., 2] > .02) & (d[..., 2] < .25)], 0) if ((d[..., 2] > .02) & (d[..., 2] < .25)).any() else np.array([.6, .7, .85])
fogc = np.array(hz) * .55 + np.array([.10, .125, .165])
fog = fogc + np.array([1., .80, .55]) * np.clip(ph - .25, 0, 14)[..., None] * J.get('glow', .055)
out = rgb * Ts[..., None] + sky * ((1 - al) * Tk)[..., None] + fog * acc[..., None]
# bloom
def down(a, n):
    H_, W_ = a.shape[0] // n * n, a.shape[1] // n * n
    return a[:H_, :W_].reshape(H_ // n, n, W_ // n, n, 3).mean((1, 3))


n_ = max(2, ww // 400)
br = down(np.clip(out - 1.1, 0, 6), n_)
for rr, w_ in ((3, .30), (14, .22), (36, .14)):
    bb = np.stack([blur(br[..., c], rr, 2) for c in range(3)], -1)
    yy, xx = np.meshgrid(np.arange(hh) / n_ - .5, np.arange(ww) / n_ - .5, indexing='ij')
    out += bil(bb, yy, xx) * w_
# exposure + filmic curve (ACES fit) + gentle grade
lum = out @ np.array([.2126, .7152, .0722])
ex = J.get('expo', 1.) * .46 / np.exp(np.log(np.clip(lum, 1e-3, 4)).mean()) ** .55
o = out * ex * .62
o = np.clip(o * (2.51 * o + .03) / (o * (2.43 * o + .59) + .14), 0, 1)
l = (o @ np.array([.2126, .7152, .0722]))[..., None]
o = l + (o - l) * 1.22
o = lerp(o, o * o * (3 - 2 * o), .35)
o = o * (1 + (np.array([1.02, 1., .965]) - 1) * l + (np.array([.96, 1., 1.06]) - 1) * (1 - l))
o = np.where(o < .0031308, o * 12.92, 1.055 * np.clip(o, 1e-6, None) ** (1 / 2.4) - .055)
r2 = (X / X.max()) ** 2 * .6 + (Y / Y.max()) ** 2 * .4
o = o * (1 - .16 * r2[..., None] ** 1.5) + rng.normal(0, .006, o.shape[:2])[..., None]
wimg(OUT, np.clip(o, 0, 1).astype('f4'))
print('graded', SHOT, 'mean', o.mean().round(3), 'fog', acc.mean().round(3))
