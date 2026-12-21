// Mesh building in the format NamcheRooms.Furnish reads: per part all positions, then normals, then UVs (f32), then triangles (i32).
use serde_json::{json, Value};
use std::collections::BTreeMap;
use std::f32::consts::TAU;

pub type V3 = [f32; 3];
pub fn add(a: V3, b: V3) -> V3 { [a[0] + b[0], a[1] + b[1], a[2] + b[2]] }
pub fn sub(a: V3, b: V3) -> V3 { [a[0] - b[0], a[1] - b[1], a[2] - b[2]] }
pub fn mul(a: V3, s: f32) -> V3 { [a[0] * s, a[1] * s, a[2] * s] }
pub fn cross(a: V3, b: V3) -> V3 { [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]] }
pub fn len(a: V3) -> f32 { (a[0] * a[0] + a[1] * a[1] + a[2] * a[2]).sqrt() }
pub fn norm(a: V3) -> V3 { let l = len(a).max(1e-9); mul(a, 1.0 / l) }

#[derive(Default)]
pub struct Part { pos: Vec<V3>, nrm: Vec<V3>, uv: Vec<[f32; 2]>, tri: Vec<i32> }

pub struct Item {
    pub name: String,
    parts: BTreeMap<String, Part>,
    pub uses: Vec<Value>,
    pub lamps: Vec<Value>,
    pub solid: Vec<Value>,
    origin: V3,
    yaw: f32, // degrees, Unity's: clockwise seen from above
}

impl Item {
    pub fn new(name: &str) -> Item { Item { name: name.into(), parts: BTreeMap::new(), uses: vec![], lamps: vec![], solid: vec![], origin: [0.0; 3], yaw: 0.0 } }

    /// Following shapes are moved by `o` and turned by `yaw` degrees (Unity Y rotation).
    pub fn at(&mut self, o: V3, yaw: f32) -> &mut Self { self.origin = o; self.yaw = yaw; self }
    pub fn reset(&mut self) -> &mut Self { self.at([0.0; 3], 0.0) }
    fn rot(&self, v: V3) -> V3 { let (s, c) = self.yaw.to_radians().sin_cos(); [v[0] * c + v[2] * s, v[1], -v[0] * s + v[2] * c] }
    fn place(&self, p: V3) -> V3 { add(self.rot(p), self.origin) }

    /// A flat polygon (convex, counter-clockwise seen from its front), UVs from its own size.
    pub fn poly(&mut self, mat: &str, pts: &[V3], tile: f32) {
        let w: Vec<V3> = pts.iter().map(|p| self.place(*p)).collect();
        let n = norm(cross(sub(w[1], w[0]), sub(w[2], w[0])));
        let u = norm(sub(w[1], w[0]));
        let v = cross(n, u);
        let part = self.parts.entry(mat.into()).or_default();
        let base = part.pos.len() as i32;
        for p in &w {
            let d = sub(*p, w[0]);
            part.pos.push(*p);
            part.nrm.push(n);
            part.uv.push([(d[0] * u[0] + d[1] * u[1] + d[2] * u[2]) / tile, (d[0] * v[0] + d[1] * v[1] + d[2] * v[2]) / tile]);
        }
        for i in 1..w.len() as i32 - 1 { part.tri.extend([base, base + i, base + i + 1]); }   // front = cross(p1 - p0, p2 - p0), as Unity's RecalculateNormals
    }

    /// One triangle with UVs projected from the box side its normal points to, so stone and plaster run on across faces.
    pub fn tri_box(&mut self, mat: &str, a: V3, b: V3, c: V3, tile: f32) {
        let n = norm(cross(sub(b, a), sub(c, a)));
        let w: Vec<V3> = [a, b, c].iter().map(|p| self.place(*p)).collect();
        let wn = norm(cross(sub(w[1], w[0]), sub(w[2], w[0])));
        let part = self.parts.entry(mat.into()).or_default();
        let base = part.pos.len() as i32;
        for (p, l) in w.iter().zip([a, b, c]) {
            part.pos.push(*p);
            part.nrm.push(wn);
            let uv = if n[1].abs() >= n[0].abs() && n[1].abs() >= n[2].abs() { [l[0], l[2]] } else if n[0].abs() >= n[2].abs() { [l[2], l[1]] } else { [l[0], l[1]] };
            part.uv.push([uv[0] / tile, uv[1] / tile]);
        }
        part.tri.extend([base, base + 1, base + 2]);
    }

    /// Rounds the shading of the last triangle: its corners lean towards the directions `d` (item space).
    pub fn soften(&mut self, mat: &str, d: [V3; 3], k: f32) {
        let r = d.map(|v| norm(self.rot(v)));
        if let Some(p) = self.parts.get_mut(mat) { let n = p.nrm.len(); for i in 0..3 { p.nrm[n - 3 + i] = norm(add(mul(p.nrm[n - 3 + i], 1.0 - k), mul(r[i], k))); } }
    }

    /// A flat polygon turned so its front faces `toward` (local space).
    pub fn face(&mut self, mat: &str, pts: &[V3], tile: f32, toward: V3) {
        let n = cross(sub(pts[1], pts[0]), sub(pts[2], pts[0]));
        if n[0] * toward[0] + n[1] * toward[1] + n[2] * toward[2] < 0.0 { let r: Vec<V3> = pts.iter().rev().cloned().collect(); self.poly(mat, &r, tile); } else { self.poly(mat, pts, tile); }
    }

    pub fn quad(&mut self, mat: &str, a: V3, b: V3, c: V3, d: V3, tile: f32) { self.poly(mat, &[a, b, c, d], tile); }

    /// A box centred at `c` with full size `s`, turned `yaw` degrees on top of the item's own turn.
    pub fn bx(&mut self, mat: &str, c: V3, s: V3, yaw: f32) {
        let (sn, cs) = yaw.to_radians().sin_cos();
        let r = |x: f32, y: f32, z: f32| add(c, [x * cs + z * sn, y, -x * sn + z * cs]);
        let (x, y, z) = (s[0] / 2.0, s[1] / 2.0, s[2] / 2.0);
        let p = [r(-x, -y, -z), r(x, -y, -z), r(x, -y, z), r(-x, -y, z), r(-x, y, -z), r(x, y, -z), r(x, y, z), r(-x, y, z)];
        let t = 1.0;
        for f in [[4, 5, 6, 7], [3, 2, 1, 0], [0, 1, 5, 4], [2, 3, 7, 6], [1, 2, 6, 5], [3, 0, 4, 7]] {
            let q = [p[f[0]], p[f[1]], p[f[2]], p[f[3]]];
            let m = mul(add(add(q[0], q[1]), add(q[2], q[3])), 0.25);
            self.face(mat, &q, t, sub(m, c));
        }
    }

    /// A box with a matching solid collider.
    pub fn wall(&mut self, mat: &str, c: V3, s: V3, yaw: f32) {
        self.bx(mat, c, s, yaw);
        let at = self.place(c);
        self.solid.push(json!({"at": at, "size": s, "turn": self.yaw + yaw}));
    }

    /// A tube or cone from `a` to `b` with radii r0 and r1, smooth sides and flat caps.
    pub fn tube(&mut self, mat: &str, a: V3, b: V3, r0: f32, r1: f32, seg: usize) {
        let (wa, wb) = (self.place(a), self.place(b));
        let ax = norm(sub(wb, wa));
        let side = norm(cross(ax, if ax[1].abs() < 0.9 { [0.0, 1.0, 0.0] } else { [1.0, 0.0, 0.0] }));
        let up = cross(side, ax);
        let ring = |r: f32, k: usize| { let t = k as f32 / seg as f32 * TAU; add(mul(side, t.cos() * r), mul(up, t.sin() * r)) };
        let part = self.parts.entry(mat.into()).or_default();
        let base = part.pos.len() as i32;
        let l = len(sub(wb, wa));
        for k in 0..=seg {
            let (o0, o1) = (ring(r0, k), ring(r1, k));
            let n = norm(add(norm(ring(1.0, k)), mul(ax, (r0 - r1) / l.max(1e-4))));
            part.pos.extend([add(wa, o0), add(wb, o1)]);
            part.nrm.extend([n, n]);
            let u = k as f32 / seg as f32;
            part.uv.extend([[u, 0.0], [u, l]]);
        }
        for k in 0..seg as i32 { let i = base + k * 2; part.tri.extend([i, i + 1, i + 2, i + 1, i + 3, i + 2]); }
        for (c, r, n) in [(wa, r0, mul(ax, -1.0)), (wb, r1, ax)] {
            if r <= 0.0 { continue; }
            let base = part.pos.len() as i32;
            for k in 0..seg { let o = ring(r, k); part.pos.push(add(c, o)); part.nrm.push(n); part.uv.push([o[0], o[2]]); }
            for k in 1..seg as i32 - 1 { if n == ax { part.tri.extend([base, base + k + 1, base + k]) } else { part.tri.extend([base, base + k, base + k + 1]) } }
        }
    }

    /// An ellipsoid (or part of one, from latitude `from` to `to` in -1..1), for hats, domes and heads of things.
    pub fn blob(&mut self, mat: &str, c: V3, r: V3, from: f32, to: f32, seg: usize) {
        let rows = seg / 2;
        let wc = self.place(c);
        let yaw = self.yaw;
        let part_base = self.parts.entry(mat.into()).or_default().pos.len() as i32;
        let mut pts = vec![];
        for j in 0..=rows {
            let lat = (from + (to - from) * j as f32 / rows as f32).clamp(-1.0, 1.0).asin();
            for k in 0..=seg {
                let lon = k as f32 / seg as f32 * TAU;
                let u = [lat.cos() * lon.cos(), lat.sin(), lat.cos() * lon.sin()];
                let p = [u[0] * r[0], u[1] * r[1], u[2] * r[2]];
                let n = norm([u[0] / r[0], u[1] / r[1], u[2] / r[2]]);
                let (s, co) = yaw.to_radians().sin_cos();
                let rot = |v: V3| [v[0] * co + v[2] * s, v[1], -v[0] * s + v[2] * co];
                pts.push((add(wc, rot(p)), rot(n), [k as f32 / seg as f32, j as f32 / rows as f32]));
            }
        }
        let part = self.parts.get_mut(mat).unwrap();
        for (p, n, uv) in pts { part.pos.push(p); part.nrm.push(n); part.uv.push(uv); }
        let w = seg as i32 + 1;
        for j in 0..rows as i32 { for k in 0..seg as i32 { let i = part_base + j * w + k; part.tri.extend([i, i + w, i + 1, i + 1, i + w, i + w + 1]); } }
    }

    /// A gable roof over a w x d footprint at height c.y, ridge along Z, with overhang and thickness.
    pub fn gable(&mut self, mat: &str, c: V3, w: f32, d: f32, rise: f32, over: f32) {
        let (x, z, y) = (w / 2.0 + over, d / 2.0 + over, c[1]);
        let drop = over * rise / (w / 2.0);
        let p = |dx: f32, dy: f32, dz: f32| [c[0] + dx, y + dy, c[2] + dz];
        let t = 0.07;
        for s in [-1.0f32, 1.0] {
            let out = [s * rise, w / 2.0, 0.0];
            self.face(mat, &[p(s * x, -drop, -z), p(0.0, rise, -z), p(0.0, rise, z), p(s * x, -drop, z)], 1.0, out);
            self.face(mat, &[p(s * x, -drop - t, -z), p(0.0, rise - t, -z), p(0.0, rise - t, z), p(s * x, -drop - t, z)], 1.0, mul(out, -1.0));
            self.face(mat, &[p(s * x, -drop, -z), p(s * x, -drop, z), p(s * x, -drop - t, z), p(s * x, -drop - t, -z)], 1.0, [s, 0.0, 0.0]);
        }
    }

    /// The gable ends: two triangles closing the roof.
    pub fn gable_ends(&mut self, mat: &str, c: V3, w: f32, d: f32, rise: f32) {
        let (x, z, y) = (w / 2.0, d / 2.0, c[1]);
        self.face(mat, &[[c[0] - x, y, c[2] + z], [c[0] + x, y, c[2] + z], [c[0], y + rise, c[2] + z]], 1.0, [0.0, 0.0, 1.0]);
        self.face(mat, &[[c[0] + x, y, c[2] - z], [c[0] - x, y, c[2] - z], [c[0], y + rise, c[2] - z]], 1.0, [0.0, 0.0, -1.0]);
    }

    pub fn lamp(&mut self, at: V3, power: f32, fire: bool) { let p = self.place(at); self.lamps.push(json!({"at": p, "power": power, "fire": fire as i32})); }
    pub fn use_(&mut self, kind: &str, at: V3, r: f32) { let p = self.place(at); self.uses.push(json!({"kind": kind, "at": p, "r": r})); }
    pub fn verts(&self) -> usize { self.parts.values().map(|p| p.pos.len()).sum() }
}

/// An RFile: items in JSON, their meshes in one binary file.
#[derive(Default)]
pub struct Out { items: Vec<Value>, bin: Vec<u8>, pub skip: std::collections::HashSet<String> }

impl Out {
    pub fn push(&mut self, it: Item) {
        if self.skip.contains(&it.name) { return; }                   // a hand-modelled version already took this name
        let offset = self.bin.len();
        let mut parts = vec![];
        for (mat, p) in &it.parts {
            if p.pos.is_empty() { continue; }
            for v in &p.pos { for f in v { self.bin.extend(f.to_le_bytes()); } }
            for v in &p.nrm { for f in v { self.bin.extend(f.to_le_bytes()); } }
            for v in &p.uv { for f in v { self.bin.extend(f.to_le_bytes()); } }
            for t in &p.tri { self.bin.extend(t.to_le_bytes()); }
            parts.push(json!({"mat": mat, "verts": p.pos.len(), "tris": p.tri.len()}));
        }
        self.items.push(json!({"name": it.name, "offset": offset, "parts": parts, "uses": it.uses, "lamps": it.lamps, "solid": it.solid}));
    }

    pub fn save(&self, root: &std::path::Path, name: &str) {
        std::fs::write(root.join(format!("{name}.json")), serde_json::to_string(&json!({"items": self.items, "doors": []})).unwrap()).unwrap();
        std::fs::write(root.join(format!("{name}.bin")), &self.bin).unwrap();
        println!("{name}: {} items, {:.1} MB", self.items.len(), self.bin.len() as f32 / 1e6);
    }
}
