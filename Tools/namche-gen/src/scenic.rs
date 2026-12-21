// The Khumbu scenery of the reference panels: dry-stone boulder walls, gates with prayer flags, darchor masts,
// potato fields beside the farmhouses, boulders along the trails and a landslide on the road.
use crate::mesh::*;
use std::f32::consts::{PI, TAU};

pub const WALLS: usize = 4;
const STONE: &str = "M_X_Boulder";

pub struct Rng(pub u64);
impl Rng {
    pub fn f(&mut self) -> f32 { self.0 ^= self.0 << 13; self.0 ^= self.0 >> 7; self.0 ^= self.0 << 17; (self.0 % 1_000_000) as f32 / 1e6 }
    pub fn r(&mut self, a: f32, b: f32) -> f32 { a + (b - a) * self.f() }
}

/// A rounded, uneven stone: a boxy ball whose corners are pushed about.
pub fn stone(it: &mut Item, g: &mut Rng, c: V3, s: V3, yaw: f32, seg: usize, rows: usize) {
    let sq = |v: f32| v.signum() * v.abs().powf(0.55);
    let (sn, cs) = yaw.to_radians().sin_cos();
    let tilt = g.r(-0.09, 0.09);
    let mut p = vec![vec![[0.0f32; 3]; seg]; rows + 1];
    for j in 0..=rows {
        let lat = -PI / 2.0 + PI * j as f32 / rows as f32;
        let cap = [g.r(0.88, 1.06), 0.0];
        for k in 0..seg {
            let lon = (k as f32 + 0.5) / seg as f32 * TAU;
            let w = if j == 0 || j == rows { cap[0] } else { g.r(0.84, 1.1) };
            let (x, y, z) = (sq(lat.cos()) * sq(lon.cos()) * s[0] * 0.5 * w, sq(lat.sin()) * s[1] * 0.5 * w, sq(lat.cos()) * sq(lon.sin()) * s[2] * 0.5 * w);
            let y = y + x * tilt;
            p[j][k] = add(c, [x * cs + z * sn, y, -x * sn + z * cs]);
        }
    }
    for j in 0..rows { for k in 0..seg {
        let k1 = (k + 1) % seg;
        let (a, b, d, e) = (p[j][k], p[j][k1], p[j + 1][k], p[j + 1][k1]);
        let o = |q: V3| { let v = sub(q, c); [v[0] / s[0], v[1] / s[1], v[2] / s[2]] };
        if j > 0 { it.tri_box(STONE, a, d, b, 1.3); it.soften(STONE, [o(a), o(d), o(b)], 0.6); }
        if j < rows - 1 { it.tri_box(STONE, b, d, e, 1.3); it.soften(STONE, [o(b), o(d), o(e)], 0.6); }
    } }
}

fn courses(it: &mut Item, g: &mut Rng, x0: f32, x1: f32, base: f32, top: f32, deep: f32, big: f32) {
    let mut y = base;
    while y < top {
        let h = g.r(0.24, 0.36) * big;
        let mut x = x0 + g.r(-0.12, 0.05);
        while x < x1 - 0.1 {
            let w = (g.r(0.34, 0.72) * big).min(x1 - x + 0.12);
            let thin = 1.0 - (y - base) / (top - base).max(0.1) * 0.18;                 // the wall leans in towards its top
            let hh = h * g.r(0.92, 1.22);
            let (off, thick, turn) = (g.r(-0.04, 0.04), g.r(0.9, 1.12), g.r(-7.0, 7.0));
            stone(it, g, [x + w / 2.0, y + hh / 2.0, off], [w * 1.08, hh * 1.1, deep * thin * thick], turn, 8, 3);
            x += w;
        }
        y += h * 0.95;
    }
}

fn flag(it: &mut Item, mat: &str, a: V3, b: V3, c: V3, d: V3) { it.poly(mat, &[a, b, c, d], 1.0); }
const FIVE: [&str; 5] = ["M_X_Flag_Blue", "M_X_Flag_White", "M_X_Flag_Red", "M_X_Flag_Green", "M_X_Flag_Yellow"];

/// A darchor: a tall pole with one long cloth down its side.
fn darchor(it: &mut Item, g: &mut Rng, o: V3, h: f32, many: bool) {
    it.tube("M_Wood", add(o, [0.0, -1.2, 0.0]), add(o, [0.0, h, 0.0]), 0.075, 0.045, 7);
    it.blob("M_Gold", add(o, [0.0, h + 0.12, 0.0]), [0.12, 0.17, 0.12], -1.0, 1.0, 8);
    let n = 14;
    let (y0, y1) = (h * 0.24, h - 0.25);
    let ph = g.r(0.0, 6.0);
    let edge = |i: usize, w: f32| { let t = i as f32 / n as f32; let y = y1 + (y0 - y1) * t; [o[0] + 0.06 + w, o[1] + y - w * 0.06, o[2] + (t * 9.0 + ph + w * 2.0).sin() * 0.11 * w / 0.6] };
    for i in 0..n {
        let m = if many { FIVE[i * 5 / n] } else { "M_X_Flag_White" };
        flag(it, m, edge(i, 0.0), edge(i, 0.34), edge(i + 1, 0.34), edge(i + 1, 0.0));
        flag(it, m, edge(i, 0.34), edge(i, 0.68), edge(i + 1, 0.68), edge(i + 1, 0.34));
    }
    if !many { let y = h * 0.52; it.tube("M_X_Flag_Red", add(o, [0.0, y, 0.0]), add(o, [0.0, y + 0.14, 0.0]), 0.11, 0.11, 7); }
}

/// Prayer flags on a sagging line between two points.
fn string(it: &mut Item, a: V3, b: V3, sag: f32) {
    let l = len(sub(b, a));
    let n = (l / 0.36) as usize;
    let at = |t: f32| { let p = add(a, mul(sub(b, a), t)); [p[0], p[1] - sag * 4.0 * t * (1.0 - t), p[2]] };
    for i in 0..n {
        let (p, q) = (at(i as f32 / n as f32), at((i as f32 + 0.8) / n as f32));
        let s = ((i * 7) as f32).sin() * 0.07;
        flag(it, FIVE[i % 5], [p[0], p[1] - 0.3, p[2] + s], [q[0], q[1] - 0.3, q[2] + s], q, p);
    }
    for i in 0..8 { it.tube("M_Rope", at(i as f32 / 8.0), at((i + 1) as f32 / 8.0), 0.012, 0.012, 4); }
}

pub fn items(out: &mut Out) {
    let mut g = Rng(0xA5A5_1234_9876_F00D);
    for v in 0..WALLS {
        let mut it = Item::new(&format!("Bld_Boulders{v}"));
        let top = [0.85, 1.0, 1.12, 0.95][v];
        courses(&mut it, &mut g, -2.0, 2.0, -0.85, top, 0.62, 1.0);
        it.solid.push(serde_json::json!({"at": [0.0, 0.05, 0.0], "size": [4.0, 2.0, 0.6], "turn": 0.0}));
        out.push(it);
    }
    // a gate into a lodge yard: two square pillars, two masts and flags between them
    let mut it = Item::new("Bld_Gate");
    for s in [-1.0f32, 1.0] {
        it.at([s * 2.3, 0.0, 0.0], 0.0);
        for z in [-0.24f32, 0.24] { it.at([s * 2.3, 0.0, z], 0.0); courses(&mut it, &mut g, -0.5, 0.5, -0.8, 1.45, 0.52, 0.8); }
        it.solid.push(serde_json::json!({"at": [s * 2.3, 0.3, 0.0], "size": [1.0, 2.4, 0.95], "turn": 0.0}));
        it.reset();
        darchor(&mut it, &mut g, [s * 3.1, 0.0, -0.5], if s < 0.0 { 7.4 } else { 6.6 }, s > 0.0);
    }
    string(&mut it, [-3.1, 7.2, -0.5], [3.1, 6.4, -0.5], 1.0);
    string(&mut it, [-3.1, 7.2, -0.5], [-9.5, 2.2, -5.0], 0.5);
    string(&mut it, [3.1, 6.4, -0.5], [9.5, 2.2, -5.0], 0.5);
    for s in [-1.0f32, 1.0] { it.tube("M_Wood", [s * 9.5, -1.0, -5.0], [s * 9.5, 2.4, -5.0], 0.06, 0.05, 6); }
    out.push(it);
    for (n, h, many) in [("Bld_Darchor0", 6.4, false), ("Bld_Darchor1", 5.6, true)] {
        let mut it = Item::new(n);
        darchor(&mut it, &mut g, [0.0; 3], h, many);
        for k in 0..7 { let a = k as f32 / 7.0 * TAU; let s = g.r(0.3, 0.55); stone(&mut it, &mut g, [a.cos() * 0.42, 0.06, a.sin() * 0.42], [s, s * 0.7, s], a.to_degrees(), 6, 3); }
        out.push(it);
    }
    for v in 0..3 {
        let mut it = Item::new(&format!("Bld_Rocks{v}"));
        for k in 0..6 + v { let s = if k == 0 { g.r(0.9, 1.5) } else { g.r(0.25, 0.75) }; let a = g.r(0.0, TAU); let r = if k == 0 { 0.0 } else { g.r(0.6, 1.9) };
            let turn = g.r(0.0, 180.0);
            stone(&mut it, &mut g, [a.cos() * r, s * 0.18, a.sin() * r], [s * 1.25, s * 0.8, s], turn, 8, 5); }
        out.push(it);
    }
}

/// The road after the rains, laid on the land in world coordinates: rubble down the uphill side, broken asphalt and barriers.
/// `f` is the way along the road and `u` the way uphill.
pub fn landslide(it: &mut Item, g: &mut Rng, h: &dyn Fn(f32, f32) -> f32, x: f32, z: f32, f: (f32, f32), u: (f32, f32)) {
    let at = |a: f32, b: f32, up: f32| { let (px, pz) = (x + f.0 * a + u.0 * b, z + f.1 * a + u.1 * b); [px, h(px, pz) + up, pz] };
    for k in 0..190 {
        let t = g.f();
        let (b, a) = (0.6 + t * 12.0, g.r(-1.0, 1.0) * (9.0 - t * 5.5));
        let s = g.r(0.3, 0.95) * if k < 14 { 2.1 } else { 1.0 };
        let (turn, up) = (g.r(0.0, 180.0), g.r(0.05, 0.35));
        stone(it, g, at(a, b, up), [s * 1.4, s * 0.6, s], turn, 8, 3);
    }
    let yaw = f.0.atan2(f.1).to_degrees();
    for k in 0..16 { let (a, b, q, up, w) = (-7.0 + k as f32 * 0.95, g.r(0.1, 1.9), g.r(0.6, 1.4), g.r(0.12, 0.3), g.r(0.0, 90.0)); it.bx("M_X_Asphalt", at(a, b, up), [q, 0.13, q * 0.8], yaw + w); }
    for a in [-10.0f32, -5.0, 0.0, 5.0, 10.0] {
        let w = g.r(-14.0, 14.0);
        it.at(at(a, -0.35, 0.12), yaw + w);
        for e in [-0.7f32, 0.7] { for s in [-1.0f32, 1.0] { it.tube("M_X_Paint_Orange", [s * 0.32, -0.1, e], [0.0, 1.05, e], 0.035, 0.035, 5); } }
        for y in [0.55f32, 0.92] { for i in 0..6 { it.bx(if i % 2 == 0 { "M_X_Paint_Orange" } else { "M_White" }, [0.0, y, -0.875 + i as f32 * 0.35], [0.05, 0.17, 0.35], 0.0); } }
        it.reset();
    }
}

/// Rows of potato plants on earth ridges that follow the land; world coordinates.
pub fn field(it: &mut Item, g: &mut Rng, h: &dyn Fn(f32, f32) -> f32, x: f32, z: f32, yaw: f32, w: f32, d: f32) {
    let (s, c) = yaw.to_radians().sin_cos();
    let at = |u: f32, v: f32, up: f32| { let (px, pz) = (x + u * c + v * s, z - u * s + v * c); [px, h(px, pz) + up, pz] };
    let rows = (d / 1.1) as i32;
    let n = (w / 2.0) as i32;
    for r in 0..rows {
        let v = -d / 2.0 + r as f32 * 1.1;
        for i in 0..n {
            let (a, b) = (-w / 2.0 + i as f32 * 2.0, -w / 2.0 + (i + 1) as f32 * 2.0);
            for (v0, u0, v1, u1) in [(0.0, 0.07, 0.4, 0.3), (0.4, 0.3, 0.7, 0.3), (0.7, 0.3, 1.1, 0.07)] {
                it.face("M_X_Soil", &[at(a, v + v0, u0), at(b, v + v0, u0), at(b, v + v1, u1), at(a, v + v1, u1)], 2.0, [0.0, 1.0, 0.0]);
            }
        }
        let mut u = -w / 2.0 + 0.4;
        while u < w / 2.0 - 0.3 {
            if g.f() > 0.06 {
                let k = g.r(0.2, 0.34);
                let p = at(u + g.r(-0.1, 0.1), v + 0.55, 0.3);
                for q in 0..5 {                                                                          // five leaves round a stalk
                    let a = (q as f32 + g.f() * 0.6) / 5.0 * TAU;
                    let (dx, dz) = (a.cos(), a.sin());
                    let tip = [p[0] + dx * k * 1.3, p[1] + k * 0.75, p[2] + dz * k * 1.3];
                    let l = [p[0] + dx * k * 0.6 - dz * k * 0.45, p[1] + k * 0.95, p[2] + dz * k * 0.6 + dx * k * 0.45];
                    let m = [p[0] + dx * k * 0.6 + dz * k * 0.45, p[1] + k * 0.95, p[2] + dz * k * 0.6 - dx * k * 0.45];
                    it.face(if q % 2 == 0 { "M_X_Crop" } else { "M_X_CropDark" }, &[p, l, tip, m], 1.0, [0.0, 1.0, 0.0]);
                }
            }
            u += g.r(0.75, 0.95);
        }
    }
}
