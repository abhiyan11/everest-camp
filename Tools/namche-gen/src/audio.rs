// New sounds made from nothing, 44.1 kHz 16-bit mono like the rest of Namche/Audio:
// modern gunshots, dogs, yak bells, the mountain plane, monks chanting and a market crowd.
use std::f32::consts::TAU;

const SR: f32 = 44100.0;

struct Rng(u64);
impl Rng { fn n(&mut self) -> f32 { self.0 ^= self.0 << 13; self.0 ^= self.0 >> 7; self.0 ^= self.0 << 17; (self.0 % 2_000_001) as f32 / 1_000_000.0 - 1.0 } }

/// A biquad filter (RBJ cookbook).
#[derive(Clone, Copy)]
struct Bq { b0: f32, b1: f32, b2: f32, a1: f32, a2: f32, x1: f32, x2: f32, y1: f32, y2: f32 }
impl Bq {
    fn new(kind: char, f: f32, q: f32) -> Bq {
        let w = TAU * f / SR;
        let (s, c) = w.sin_cos();
        let a = s / (2.0 * q);
        let (b0, b1, b2) = match kind { 'l' => ((1.0 - c) / 2.0, 1.0 - c, (1.0 - c) / 2.0), 'h' => ((1.0 + c) / 2.0, -(1.0 + c), (1.0 + c) / 2.0), _ => (a, 0.0, -a) };
        let a0 = 1.0 + a;
        Bq { b0: b0 / a0, b1: b1 / a0, b2: b2 / a0, a1: -2.0 * c / a0, a2: (1.0 - a) / a0, x1: 0.0, x2: 0.0, y1: 0.0, y2: 0.0 }
    }
    fn f(&mut self, x: f32) -> f32 { let y = self.b0 * x + self.b1 * self.x1 + self.b2 * self.x2 - self.a1 * self.y1 - self.a2 * self.y2; self.x2 = self.x1; self.x1 = x; self.y2 = self.y1; self.y1 = y; y }
}

fn save(dir: &std::path::Path, name: &str, mut d: Vec<f32>) {
    let peak = d.iter().fold(0.0f32, |m, v| m.max(v.abs())).max(1e-6);
    for v in d.iter_mut() { *v = *v / peak * 0.89; }
    let mut b = Vec::with_capacity(44 + d.len() * 2);
    let data = (d.len() * 2) as u32;
    b.extend(b"RIFF"); b.extend((36 + data).to_le_bytes()); b.extend(b"WAVEfmt ");
    b.extend(16u32.to_le_bytes()); b.extend(1u16.to_le_bytes()); b.extend(1u16.to_le_bytes());
    b.extend((SR as u32).to_le_bytes()); b.extend((SR as u32 * 2).to_le_bytes()); b.extend(2u16.to_le_bytes()); b.extend(16u16.to_le_bytes());
    b.extend(b"data"); b.extend(data.to_le_bytes());
    for v in d { b.extend(((v.clamp(-1.0, 1.0) * 32767.0) as i16).to_le_bytes()); }
    std::fs::write(dir.join(format!("{name}.wav")), b).unwrap();
}

/// A gunshot: the supersonic crack, the muzzle blast's body, a low thump, the action cycling and the valley answering.
fn shot(seed: u64, len: f32, crack: f32, body_hz: f32, thump: f32, tail: f32, click: bool) -> Vec<f32> {
    let n = (len * SR) as usize;
    let mut r = Rng(seed);
    let (mut hp, mut lp, mut tl, mut tb) = (Bq::new('h', 2500.0, 0.7), Bq::new('l', body_hz, 0.8), Bq::new('l', 900.0, 0.6), Bq::new('b', 340.0, 1.2));
    (0..n).map(|i| {
        let t = i as f32 / SR;
        let w = r.n();
        let c = hp.f(w) * crack * (-t / 0.0025).exp();
        let b = lp.f(w) * (-t / 0.045).exp() * 1.6;
        let th = (TAU * 58.0 * t * (1.0 - t * 2.0).max(0.4)).sin() * thump * (-t / 0.09).exp();
        let tail_env = ((t - 0.03).max(0.0) / 0.02).min(1.0) * (-(t - 0.03).max(0.0) / tail).exp();
        let tl_ = (tl.f(w) + tb.f(w) * 0.6) * tail_env * 0.55;
        let ck = if click && (0.07..0.085).contains(&t) { w * 0.25 * (1.0 - (t - 0.07) / 0.015) } else { 0.0 };
        ((c + b + th + tl_ + ck) * 1.4).tanh()
    }).collect()
}

fn bark(seed: u64, f0: f32) -> Vec<f32> {
    let mut r = Rng(seed);
    let n = (1.1 * SR) as usize;
    let mut out = vec![0.0; n];
    for (k, start) in [0.0f32, 0.34, 0.58].iter().enumerate() {
        if k == 2 && seed % 2 == 0 { continue; }
        let (mut f1, mut f2) = (Bq::new('b', 700.0, 3.0), Bq::new('b', 1500.0, 3.0));
        let mut ph = 0.0;
        for i in 0..(0.2 * SR) as usize {
            let t = i as f32 / SR;
            let f = f0 * (1.25 - t * 2.4);
            ph += TAU * f / SR;
            let saw = (ph / TAU).fract() * 2.0 - 1.0;
            let env = (t / 0.008).min(1.0) * (-t / 0.06).exp();
            let s = (f1.f(saw + r.n() * 0.4) * 2.2 + f2.f(saw) * 1.3) * env;
            let j = (start * SR) as usize + i;
            if j < n { out[j] += s; }
        }
    }
    out
}

fn bell(seed: u64, f: f32) -> Vec<f32> {
    let mut r = Rng(seed);
    let n = (2.4 * SR) as usize;
    let parts = [(1.0, 1.0, 0.9), (2.76, 0.6, 0.45), (5.4, 0.35, 0.25), (8.9, 0.2, 0.12), (1.5, 0.3, 0.6)];
    (0..n).map(|i| {
        let t = i as f32 / SR;
        let mut s: f32 = parts.iter().map(|(m, a, d)| (TAU * f * m * t).sin() * a * (-t / d).exp()).sum();
        s += r.n() * 0.3 * (-t / 0.004).exp();                                  // the clapper's knock
        s * (1.0 + 0.1 * (TAU * 5.0 * t).sin())
    }).collect()
}

/// A seamless loop: the last `fade` seconds are faded into the first.
fn loopable(mut d: Vec<f32>, fade: f32) -> Vec<f32> {
    let f = (fade * SR) as usize;
    let n = d.len() - f;
    for i in 0..f { let a = i as f32 / f as f32; d[i] = d[i] * a + d[n + i] * (1.0 - a); }
    d.truncate(n);
    d
}

fn plane(seed: u64) -> Vec<f32> {
    let mut r = Rng(seed);
    let n = (6.5 * SR) as usize;
    let (mut lo, mut whine) = (Bq::new('l', 400.0, 0.7), Bq::new('b', 2600.0, 8.0));
    (0..n).map(|i| {
        let t = i as f32 / SR;
        let bp = 94.0 * (1.0 + 0.004 * (TAU * 0.3 * t).sin());
        let mut s = 0.0;
        for h in 1..9 { s += (TAU * bp * h as f32 * t).sin() / h as f32 * if h % 2 == 0 { 0.6 } else { 1.0 }; }
        let w = r.n();
        s * 0.5 + lo.f(w) * 1.2 + whine.f(w) * 0.5 + (TAU * 2610.0 * t).sin() * 0.04
    }).collect()
}

fn chant(seed: u64) -> Vec<f32> {
    let mut r = Rng(seed);
    let n = (10.5 * SR) as usize;
    let voices = [(82.0f32, 0.0f32), (82.6, 1.3), (81.3, 2.1), (123.0, 0.7)];   // a low drone and the fifth above, several monks slightly apart
    let mut f = [Bq::new('b', 500.0, 4.0), Bq::new('b', 850.0, 5.0), Bq::new('b', 2400.0, 6.0)];
    let mut ph = [0.0f32; 4];
    (0..n).map(|i| {
        let t = i as f32 / SR;
        let mut src = 0.0;
        for (k, (f0, p)) in voices.iter().enumerate() {
            ph[k] += TAU * f0 * (1.0 + 0.003 * (TAU * 0.2 * t + p).sin()) / SR;
            src += ((ph[k] / TAU).fract() * 2.0 - 1.0) * if k == 3 { 0.4 } else { 1.0 };
        }
        src += r.n() * 0.05;
        let swell = 0.75 + 0.25 * (TAU * t / 3.5).sin();                        // breaths in the chant
        (f[0].f(src) * 1.0 + f[1].f(src) * 0.6 + f[2].f(src) * 0.15) * swell
    }).collect()
}

fn crowd(seed: u64) -> Vec<f32> {
    let mut r = Rng(seed);
    let n = (10.5 * SR) as usize;
    let mut out = vec![0.0f32; n];
    for _ in 0..140 {                                                           // many voices, each a short run of syllables
        let start = ((r.n() * 0.5 + 0.5) * (n as f32 - SR)) as usize;
        let f0 = 110.0 + (r.n() * 0.5 + 0.5) * 140.0;
        let syl = 3 + ((r.n() * 0.5 + 0.5) * 8.0) as usize;
        let mut fa = Bq::new('b', 500.0 + r.n().abs() * 400.0, 3.0);
        let mut fb = Bq::new('b', 1400.0 + r.n().abs() * 900.0, 4.0);
        let amp = 0.2 + r.n().abs() * 0.6;
        let mut ph = 0.0f32;
        let len = syl as f32 * 0.17;
        for i in 0..(len * SR) as usize {
            let t = i as f32 / SR;
            ph += TAU * f0 * (1.0 + 0.08 * (TAU * 1.7 * t).sin()) / SR;
            let env = ((t * TAU / 0.17).sin() * 0.5 + 0.5).powf(1.5) * (1.0 - t / len).max(0.0).sqrt();
            let s = (ph / TAU).fract() * 2.0 - 1.0;
            let j = start + i;
            if j < n { out[j] += (fa.f(s) + fb.f(s) * 0.5) * env * amp; }
        }
    }
    out
}

fn heli(seed: u64) -> Vec<f32> {                       // blade slap at about 21 Hz over turbine whine
    let mut r = Rng(seed);
    let n = (6.0 * SR) as usize;
    let (mut lo, mut whine) = (Bq::new('l', 260.0, 0.8), Bq::new('b', 3400.0, 10.0));
    (0..n).map(|i| {
        let t = i as f32 / SR;
        let ph = (t * 21.0).fract();
        let slap = (-ph * 18.0).exp();
        let w = r.n();
        lo.f(w) * (0.5 + 2.2 * slap) + whine.f(w) * 0.35 + (TAU * 3410.0 * t).sin() * 0.03
    }).collect()
}

fn hoof(seed: u64) -> Vec<f32> {                       // one hoof on stone: a dull knock with a short click
    let mut r = Rng(seed);
    let n = (0.18 * SR) as usize;
    let (mut lo, mut hi) = (Bq::new('l', 500.0, 0.9), Bq::new('b', 2400.0, 3.0));
    (0..n).map(|i| { let t = i as f32 / SR; let w = r.n(); lo.f(w) * 3.0 * (-t * 40.0).exp() + hi.f(w) * (-t * 120.0).exp() }).collect()
}

pub fn make(dir: &std::path::Path) {
    save(dir, "Gun_AR", shot(11, 1.6, 1.0, 1200.0, 0.8, 0.42, true));
    save(dir, "Gun_SMG", shot(12, 0.9, 0.5, 1800.0, 0.4, 0.22, true));
    save(dir, "Gun_Sniper", shot(13, 3.2, 1.3, 800.0, 1.3, 0.9, false));
    for (k, f) in [460.0f32, 380.0, 560.0].iter().enumerate() { save(dir, &format!("Dog_{k}"), bark(20 + k as u64, *f)); }
    for (k, f) in [620.0f32, 760.0, 910.0].iter().enumerate() { save(dir, &format!("YakBell_{k}"), bell(30 + k as u64, *f)); }
    save(dir, "Plane", loopable(plane(40), 0.5));
    save(dir, "Chant", loopable(chant(41), 0.5));
    save(dir, "Crowd", loopable(crowd(42), 0.5));
    save(dir, "Gun_AK", shot(14, 1.8, 1.1, 950.0, 1.0, 0.5, true));
    save(dir, "Gun_Rev", shot(15, 1.4, 0.9, 1100.0, 0.9, 0.4, false));
    save(dir, "Heli", loopable(heli(43), 0.5));
    for k in 0..3u64 { save(dir, &format!("Hoof_{k}"), hoof(50 + k)); }
    println!("19 sounds in {}", dir.display());
}
