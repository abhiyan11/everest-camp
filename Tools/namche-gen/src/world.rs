// Where new things go on the map: a mountain airstrip, roads between the village and the hamlets,
// stone alleys between the houses, and buildings and shrines along the way. Writes places.json.
use crate::data::Data;
use crate::mesh::*;
use serde_json::{json, Value};
use std::cmp::Ordering;
use std::collections::{BinaryHeap, HashSet};

const SQUARE: (f32, f32) = (-196.0, -190.0);
const MONASTERY: (f32, f32) = (40.0, -395.0);

pub struct World<'a> { d: &'a Data, ribbons: std::collections::BTreeMap<(i32, i32, String), Item>, places: Vec<Value>, taken: Vec<(f32, f32, f32)>, flat: Vec<Value>, spots: Vec<Value>, routes: Vec<Value>, road_cells: HashSet<(i32, i32)>, tracks: Vec<(Vec<(f32, f32)>, f32)>, rng: u64 }

impl<'a> World<'a> {
    pub fn new(d: &'a Data) -> Self { World { d, ribbons: Default::default(), places: vec![], taken: vec![], flat: vec![], spots: vec![], routes: vec![], road_cells: HashSet::new(), tracks: vec![], rng: 0x9E3779B97F4A7C15 } }

    fn rand(&mut self) -> f32 { self.rng ^= self.rng << 13; self.rng ^= self.rng >> 7; self.rng ^= self.rng << 17; (self.rng % 1_000_000) as f32 / 1_000_000.0 }

    fn place(&mut self, item: &str, x: f32, z: f32, turn: f32, y: Option<f32>, keep: f32) {
        let y = y.unwrap_or_else(|| self.d.height(x, z));
        self.places.push(json!({"item": item, "x": x, "y": y, "z": z, "turn": turn}));
        if keep > 0.0 { self.taken.push((x, z, keep)); }
    }

    /// A footprint that is free of houses and walls and not too steep; returns the lowest ground under it.
    fn fits(&self, x: f32, z: f32, r: f32, steep: f32) -> Option<f32> {
        if x.abs() > self.d.half() - 200.0 || z.abs() > self.d.half() - 200.0 { return None; }
        if self.d.clear(x, z, &self.taken) < r { return None; }
        if self.road_near(x, z, r) { return None; }
        let mut lo = f32::MAX;
        let mut hi = f32::MIN;
        for (dx, dz) in [(0.0, 0.0), (r, 0.0), (-r, 0.0), (0.0, r), (0.0, -r)] { let h = self.d.height(x + dx, z + dz); lo = lo.min(h); hi = hi.max(h); }
        if (hi - lo) / (2.0 * r) > steep { return None; }
        Some(lo + (hi - lo) * 0.35)                                   // sunk a little into the uphill side; plinths reach down 2 m
    }

    fn road_near(&self, x: f32, z: f32, r: f32) -> bool {
        let (cx, cz) = ((x / CELL).round() as i32, (z / CELL).round() as i32);
        let k = (r / CELL).ceil() as i32 + 1;
        for i in -k..=k { for j in -k..=k { if self.road_cells.contains(&(cx + i, cz + j)) && (((cx + i) as f32 * CELL - x).hypot((cz + j) as f32 * CELL - z)) < r + 3.0 { return true; } } }
        false
    }

    // ------------------------------------------------------------------ airstrip

    /// Looks for a strip like the mountain airstrips of Solukhumbu: about 500 m long, climbing 6 to 13 % towards a hillside,
    /// even across, clear of houses, a few kilometres from the village.
    pub fn airstrip(&mut self, out: &mut Out) -> (f32, f32, f32) {
        const L: f32 = 500.0;
        let d = self.d;
        let mut best = (f32::MAX, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
        let mut z = -5200.0;
        while z <= 5200.0 {
            let mut x = -5200.0;
            while x <= 5200.0 {
                let dist = (x - SQUARE.0).hypot(z - SQUARE.1);
                if !(1200.0..5000.0).contains(&dist) || d.clear(x, z, &[]) < 300.0 { x += 50.0; continue; }
                for h in 0..18 {
                    let a = h as f32 * 20f32.to_radians();
                    let (dx, dz) = (a.sin(), a.cos());
                    // least squares plane h = c0 + g s + k t over the strip
                    let (mut n, mut ss, mut tt, mut sh, mut th, mut hs, mut s1) = (0.0f32, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0);
                    let mut hv = vec![];
                    let mut ok = true;
                    for i in 0..=25 {
                        let s = -L / 2.0 + L * i as f32 / 25.0;
                        for t in [-20.0f32, -10.0, 0.0, 10.0, 20.0] {
                            let (px, pz) = (x + dx * s + dz * t, z + dz * s - dx * t);
                            if px.abs() > d.half() - 300.0 || pz.abs() > d.half() - 300.0 { ok = false; break; }
                            let y = d.height(px, pz);
                            hv.push((s, t, y));
                            n += 1.0; ss += s * s; tt += t * t; sh += s * y; th += t * y; hs += y; s1 += s;
                        }
                        if !ok { break; }
                    }
                    if !ok { continue; }
                    let (c0, g, k) = (hs / n, sh / ss, th / tt);
                    let _ = s1;
                    if !(0.06..0.13).contains(&g) { continue; }                 // climbing along +s
                    let res: f32 = hv.iter().map(|(s, t, y)| (y - (c0 + g * s + k * t)).powi(2)).sum::<f32>() / n;
                    let low = c0 + 3000.0;
                    let cost = res + 400.0 * k * k + ((g - 0.11) * 40.0).powi(2) + if low > 3500.0 { (low - 3500.0) * 0.02 } else { 0.0 } + dist * 0.0004;
                    if cost < best.0 { best = (cost, x, z, a, c0, g, k); }
                }
                x += 50.0;
            }
            z += 50.0;
        }
        let (cost, cx, cz, a, c0, g, k) = best;
        println!("airstrip at ({cx:.0}, {cz:.0}), heading {:.0}°, grade {:.1} %, fit error {:.2}", a.to_degrees(), g * 100.0, cost);
        let (dx, dz) = (a.sin(), a.cos());
        let at = |s: f32, t: f32| (cx + dx * s + dz * t, cz + dz * s - dx * t);
        let plane = |s: f32, t: f32| c0 + g * s + k * t;
        // the ground the game will flatten: the strip, its shoulders and the apron
        self.flat.push(json!({"x": cx, "z": cz, "heading": a.to_degrees(), "length": L + 40.0, "width": 96.0, "c0": c0, "grade": g, "cross": k, "edge": 30.0, "offsetT": 20.0}));
        // the runway: asphalt with painted edges, centre line and threshold marks
        let mut it = Item::new("Air_Runway");
        let w = 15.0;
        let quad_st = |it: &mut Item, m: &str, s0: f32, s1: f32, t0: f32, t1: f32, lift: f32| {
            let p = |s: f32, t: f32| { let (x, z) = at(s, t); [x, plane(s, t) + lift, z] };
            it.face(m, &[p(s0, t0), p(s1, t0), p(s1, t1), p(s0, t1)], 6.0, [0.0, 1.0, 0.0]);
        };
        let mut s = -L / 2.0;
        while s < L / 2.0 { let e = (s + 25.0).min(L / 2.0); quad_st(&mut it, "M_X_Asphalt", s, e, -w, w, 0.12); s = e; }
        for t in [-w + 0.6, w - 0.6] { quad_st(&mut it, "M_White", -L / 2.0 + 5.0, L / 2.0 - 5.0, t - 0.25, t + 0.25, 0.14); }
        let mut s = -L / 2.0 + 40.0;
        while s < L / 2.0 - 40.0 { quad_st(&mut it, "M_White", s, s + 12.0, -0.3, 0.3, 0.14); s += 24.0; }
        for e in [-1.0f32, 1.0] { for i in 0..6 { let t = -w + 2.5 + i as f32 * 2.0 + if i >= 3 { 6.0 } else { 0.0 }; let s0 = e * (L / 2.0 - 8.0); quad_st(&mut it, "M_White", s0.min(s0 - e * 25.0), s0.max(s0 - e * 25.0), t, t + 1.0, 0.14); } }
        // the low end stands on a stone wall, and the high end runs into one, like the real ones
        let (lx, lz) = at(-L / 2.0 - 1.0, 0.0);
        it.at([lx, plane(-L / 2.0, 0.0) - 3.0, lz], a.to_degrees() + 90.0);
        it.wall("M_StoneBlock", [0.0, 0.0, 0.0], [2.0, 6.4, 2.0 * w + 4.0], 0.0);
        let (hx, hz) = at(L / 2.0 + 3.0, 0.0);
        it.at([hx, plane(L / 2.0, 0.0) + 1.0, hz], a.to_degrees() + 90.0);
        it.wall("M_StoneBlock", [0.0, 0.0, 0.0], [2.0, 2.4, 2.0 * w + 30.0], 0.0);
        it.reset();
        // the apron beside the top end
        let mut ap = Item::new("Air_Apron");
        let p = |s: f32, t: f32| { let (x, z) = at(s, t); [x, plane(s, t) + 0.1, z] };
        ap.face("M_X_Asphalt", &[p(L / 2.0 - 150.0, w), p(L / 2.0, w), p(L / 2.0, w + 30.0), p(L / 2.0 - 150.0, w + 30.0)], 6.0, [0.0, 1.0, 0.0]);
        out.push(it);
        out.push(ap);
        self.place("Air_Runway", 0.0, 0.0, 0.0, Some(0.0), 0.0);
        self.place("Air_Apron", 0.0, 0.0, 0.0, Some(0.0), 0.0);
        let yaw = a.to_degrees();
        let put = |w: &mut World, item: &str, s: f32, t: f32, turn: f32, keep: f32| { let (x, z) = at(s, t); let y = plane(s, t); w.place(item, x, z, yaw + turn, Some(y), keep); };
        put(self, "Air_Terminal", L / 2.0 - 75.0, w + 44.0, 0.0, 0.0);      // facing the runway (-t) is the building's +Z turned by heading - 0
        put(self, "Air_Tower", L / 2.0 - 140.0, w + 40.0, 0.0, 0.0);
        put(self, "Air_Hangar", L / 2.0 - 15.0, w + 45.0, 0.0, 0.0);
        put(self, "Air_Plane", L / 2.0 - 60.0, w + 15.0, 90.0, 0.0);
        put(self, "Air_Plane", L / 2.0 - 110.0, w + 15.0, 70.0, 0.0);
        put(self, "Air_Windsock", 0.0, -w - 14.0, 0.0, 0.0);
        let mut s = -L / 2.0;
        while s <= L / 2.0 { for t in [-w - 1.0, w + 1.0] { put(self, "Air_Light", s, t, 0.0, 0.0); } s += 50.0; }
        let mut s = -L / 2.0 + 5.0;
        while s < L / 2.0 - 160.0 { put(self, "Air_Fence", s, -w - 22.0, 90.0, 0.0); put(self, "Air_Fence", s, w + 22.0, 90.0, 0.0); s += 10.0; }
        self.taken.push((cx, cz, L / 2.0 + 30.0));
        let (tx, tz) = at(L / 2.0 - 75.0, w + 70.0);
        let (px, pz) = at(L / 2.0 - 60.0, w + 25.0);
        self.spots.push(json!({"kind": "airstrip", "x": px, "y": plane(L / 2.0 - 60.0, w + 25.0), "z": pz}));
        self.spots.push(json!({"kind": "airstrip_low", "x": at(-L / 2.0, 0.0).0, "y": plane(-L / 2.0, 0.0), "z": at(-L / 2.0, 0.0).1}));
        (tx, tz, yaw)
    }

    // ------------------------------------------------------------------ roads and alleys

    /// A path over the land that avoids steep ground, houses and walls, and joins roads already made.
    fn route(&self, from: (f32, f32), to: (f32, f32), cell: f32, alley: bool) -> Vec<(f32, f32)> {
        let d = self.d;
        let (x0, z0) = (from.0.min(to.0) - 400.0, from.1.min(to.1) - 400.0);
        let (nx, nz) = (((from.0.max(to.0) + 400.0 - x0) / cell) as i32 + 1, ((from.1.max(to.1) + 400.0 - z0) / cell) as i32 + 1);
        let idx = |x: i32, z: i32| (z * nx + x) as usize;
        let cell_of = |p: (f32, f32)| (((p.0 - x0) / cell).round() as i32, ((p.1 - z0) / cell).round() as i32);
        let pos = |x: i32, z: i32| (x0 + x as f32 * cell, z0 + z as f32 * cell);
        let mut block = vec![1.0f32; (nx * nz) as usize];
        for o in &d.houses {
            let r = if o.kind.contains("StoneWall") { 1.6 } else if o.kind.contains("Flag") || o.kind.contains("Stairs") { 0.0 } else if o.kind.contains("House") || o.kind.contains("Lodge") || o.kind.contains("Hall") || o.kind.contains("Gompa") { 7.5 } else { 3.0 };
            if r == 0.0 { continue; }
            let (cx, cz) = cell_of((o.x, o.z));
            let k = (r / cell).ceil() as i32 + 1;
            for i in -k..=k { for j in -k..=k {
                let (x, z) = (cx + i, cz + j);
                if x < 0 || z < 0 || x >= nx || z >= nz { continue; }
                let (px, pz) = pos(x, z);
                if (px - o.x).hypot(pz - o.z) < r { block[idx(x, z)] = block[idx(x, z)].max(if o.kind.contains("StoneWall") { 6.0 } else { 60.0 }); }
            } }
        }
        let (sx, sz) = cell_of(from);
        let (ex, ez) = cell_of(to);
        #[derive(PartialEq)] struct N(f32, i32, i32);
        impl Eq for N {}
        impl PartialOrd for N { fn partial_cmp(&self, o: &Self) -> Option<Ordering> { Some(self.cmp(o)) } }
        impl Ord for N { fn cmp(&self, o: &Self) -> Ordering { o.0.partial_cmp(&self.0).unwrap_or(Ordering::Equal) } }
        let mut cost = vec![f32::MAX; (nx * nz) as usize];
        let mut back = vec![-1i64; (nx * nz) as usize];
        let mut open = BinaryHeap::new();
        cost[idx(sx, sz)] = 0.0;
        open.push(N(0.0, sx, sz));
        let hgt: Vec<f32> = (0..nx * nz).map(|i| { let (px, pz) = pos(i % nx, i / nx); d.height(px, pz) }).collect();
        while let Some(N(_, x, z)) = open.pop() {
            if (x, z) == (ex, ez) { break; }
            let c = cost[idx(x, z)];
            for (i, j) in [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1), (2, 1), (1, 2), (-2, 1), (-1, 2), (2, -1), (1, -2), (-2, -1), (-1, -2)] {
                let (a, b) = (x + i, z + j);
                if a < 0 || b < 0 || a >= nx || b >= nz { continue; }
                let run = ((i * i + j * j) as f32).sqrt() * cell;
                let grade = (hgt[idx(a, b)] - hgt[idx(x, z)]).abs() / run;
                let limit = if alley { 0.6 } else { 0.22 };                         // roads switch back on steep slopes; alleys may climb with steps
                let mut step = run * (1.0 + 30.0 * grade * grade) * block[idx(a, b)];
                if grade > limit { step *= 25.0; }
                let (px, pz) = pos(a, b);
                if self.road_cells.contains(&((px / CELL).round() as i32, (pz / CELL).round() as i32)) { step *= 0.35; }   // share the roads already there
                let nc = c + step;
                if nc < cost[idx(a, b)] {
                    cost[idx(a, b)] = nc;
                    back[idx(a, b)] = idx(x, z) as i64;
                    let (qx, qz) = pos(ex, ez);
                    open.push(N(nc + (px - qx).hypot(pz - qz), a, b));
                }
            }
        }
        let mut path = vec![];
        let mut i = idx(ex, ez) as i64;
        while i >= 0 { let (x, z) = (i as i32 % nx, i as i32 / nx); path.push(pos(x, z)); i = back[i as usize]; }
        path.reverse();
        path
    }

    /// Smooths a path, cuts away what is already road, and lays the rest as ribbons that follow the ground.
    fn lay(&mut self, out: &mut Out, path: Vec<(f32, f32)>, width: f32, mat: &str, prefix: &str) -> usize {
        if path.len() < 2 { return 0; }
        let mut p = path;
        for _ in 0..3 {                                                         // Chaikin corner cutting
            let mut q = vec![p[0]];
            for w in p.windows(2) { q.push((0.75 * w[0].0 + 0.25 * w[1].0, 0.75 * w[0].1 + 0.25 * w[1].1)); q.push((0.25 * w[0].0 + 0.75 * w[1].0, 0.25 * w[0].1 + 0.75 * w[1].1)); }
            q.push(*p.last().unwrap());
            p = q;
        }
        let mut even = vec![p[0]];                                              // a point every 2.5 m
        let mut carry = 0.0;
        for w in p.windows(2) {
            let l = (w[1].0 - w[0].0).hypot(w[1].1 - w[0].1);
            let mut s = 2.5 - carry;
            while s < l { let t = s / l; even.push((w[0].0 + (w[1].0 - w[0].0) * t, w[0].1 + (w[1].1 - w[0].1) * t)); s += 2.5; }
            carry = l - (s - 2.5);
        }
        even.push(*p.last().unwrap());
        self.tracks.push((even.clone(), width));
        // split into runs that are not on a road yet
        let mut runs: Vec<Vec<(f32, f32)>> = vec![];
        let mut cur = vec![];
        for q in &even {
            let c = ((q.0 / CELL).round() as i32, (q.1 / CELL).round() as i32);
            if self.road_cells.contains(&c) { if cur.len() > 1 { runs.push(std::mem::take(&mut cur)); } cur.clear(); cur.push(*q); } else { cur.push(*q); }
        }
        if cur.len() > 1 { runs.push(cur); }
        for q in &even { let (cx, cz) = ((q.0 / CELL).round() as i32, (q.1 / CELL).round() as i32); for i in -2..=2 { for j in -2..=2 { self.road_cells.insert((cx + i, cz + j)); } } }   // 8 m either side counts as road, so others join it
        let mut made = 0;
        for run in runs {
            for chunk in run.chunks(40).enumerate().map(|(i, c)| { let s = i * 40; run[s.saturating_sub(if s > 0 { 1 } else { 0 })..(s + c.len()).min(run.len())].to_vec() }) {
                if chunk.len() < 2 { continue; }
                let key = ((chunk[0].0 / 256.0).floor() as i32, (chunk[0].1 / 256.0).floor() as i32, prefix.to_string());
                let d = self.d;
                let it = self.ribbons.entry(key.clone()).or_insert_with(|| Item::new(&format!("{}{}_{}", prefix, key.0, key.1)));
                let h = |x: f32, z: f32| d.height(x, z);
                let edge = |i: usize, side: f32, extra: f32, drop: f32| {
                    let (a, b) = (chunk[i.saturating_sub(1)], chunk[(i + 1).min(chunk.len() - 1)]);
                    let (tx, tz) = (b.0 - a.0, b.1 - a.1);
                    let l = tx.hypot(tz).max(1e-3);
                    let (sx, sz) = (-tz / l, tx / l);
                    let (x, z) = (chunk[i].0 + sx * side * (width / 2.0 + extra), chunk[i].1 + sz * side * (width / 2.0 + extra));
                    // never below the ground at the centre or the edge, so the land does not poke through
                    let y = h(x, z).max(h(chunk[i].0, chunk[i].1) - 0.4) + 0.1 - drop;
                    [x, y, z]
                };
                for i in 0..chunk.len() - 1 {
                    let (l0, r0, l1, r1) = (edge(i, -1.0, 0.0, 0.0), edge(i, 1.0, 0.0, 0.0), edge(i + 1, -1.0, 0.0, 0.0), edge(i + 1, 1.0, 0.0, 0.0));
                    it.face(mat, &[l0, r0, r1, l1], width, [0.0, 1.0, 0.0]);
                    for (side, a0, a1) in [(-1.0f32, l0, l1), (1.0, r0, r1)] {               // a soft verge that sinks into the ground
                        let (b0, b1) = (edge(i, side, 0.8, 0.35), edge(i + 1, side, 0.8, 0.35));
                        it.face("M_X_Verge", &[a0, a1, b1, b0], 2.0, [0.0, 1.0, 0.0]);
                    }
                }
                made += 1;
            }
        }
        made
    }

    pub fn roads(&mut self, out: &mut Out, airport: (f32, f32, f32)) {
        let mut targets: Vec<(String, f32, f32)> = vec![("airstrip".into(), airport.0, airport.1), ("monastery".into(), MONASTERY.0, MONASTERY.1)];
        let mut hamlets: Vec<_> = self.d.sites.iter().filter(|s| s.kind == "hamlet" || s.kind == "gompa").cloned().collect();
        hamlets.sort_by(|a, b| (a.x - SQUARE.0).hypot(a.z - SQUARE.1).partial_cmp(&(b.x - SQUARE.0).hypot(b.z - SQUARE.1)).unwrap());
        for s in hamlets.iter().take(8) { targets.push((s.name.clone(), s.x, s.z)); }
        let mut n = 0;
        for (name, x, z) in targets {
            let path = self.route(SQUARE, (x, z), 8.0, false);
            let k = self.lay(out, path.clone(), 3.4, "M_X_Road", "Road_");
            let pts: Vec<f32> = path.iter().step_by(4).chain(path.last()).flat_map(|q| [q.0, self.d.height(q.0, q.1), q.1]).collect();
            self.routes.push(json!({"name": name, "pts": pts}));
            n += k;
            println!("road to {name}: {} points, {k} pieces", path.len());
            // things along the way: a chorten, mani walls, a rest stop, a lamp at the village end
            for (i, q) in path.iter().enumerate().skip(25).step_by(45) {
                let (a, b) = (path[i - 1], path[(i + 1).min(path.len() - 1)]);
                let yaw = (b.0 - a.0).atan2(b.1 - a.1).to_degrees();
                let side = if self.rand() < 0.5 { -1.0 } else { 1.0 };
                let (sx, sz) = ((b.1 - a.1), -(b.0 - a.0));
                let l = sx.hypot(sz).max(1e-3);
                let (x, z) = (q.0 + sx / l * side * 7.0, q.1 + sz / l * side * 7.0);
                let pick = ["Bld_ManiWall", "Bld_Chorten", "Bld_Bench", "Bld_FlagPole", "Bld_ManiWall", "Bld_WheelHouse"][(self.rand() * 6.0) as usize % 6];
                if let Some(y) = self.fits(x, z, 5.0, 0.35) { self.place(pick, x, z, yaw, Some(y), 6.0); if pick == "Bld_Bench" { self.spots.push(json!({"kind": "rest", "x": x, "y": y, "z": z})); } }
            }
            if let Some(mid) = path.get(path.len() / 2) { self.spots.push(json!({"kind": "road", "x": mid.0, "y": self.d.height(mid.0, mid.1), "z": mid.1})); }
            if let Some(end) = path.last() { self.spots.push(json!({"kind": "road_end", "x": end.0, "y": self.d.height(end.0, end.1), "z": end.1})); }
        }
        println!("{n} road pieces");
    }

    /// Stone-paved alleys from house fronts to their neighbours and down to the square.
    pub fn alleys(&mut self, out: &mut Out) {
        let fronts: Vec<(f32, f32)> = self.d.houses.iter().filter(|h| (h.kind.contains("House") || h.kind.contains("Lodge")) && (h.x - SQUARE.0).hypot(h.z - SQUARE.1) < 650.0).map(|h| {
            let (s, c) = h.turn.to_radians().sin_cos();
            let reach = if h.kind.contains("Lodge") { 7.5 } else if h.kind.contains("_C") { 6.5 } else { 5.5 };
            (h.x + c * reach, h.z - s * reach)                                 // the door side is the house's +X
        }).collect();
        // a tree joining every front to the nearest one already joined, starting at the square
        let mut joined = vec![SQUARE];
        let mut left: Vec<(f32, f32)> = fronts.clone();
        let mut pairs = vec![];
        while !left.is_empty() {
            let (mut bi, mut bj, mut bd) = (0, 0, f32::MAX);
            for (i, a) in left.iter().enumerate() { for (j, b) in joined.iter().enumerate() { let dd = (a.0 - b.0).hypot(a.1 - b.1); if dd < bd { bd = dd; bi = i; bj = j; } } }
            let a = left.swap_remove(bi);
            if bd < 90.0 { pairs.push((a, joined[bj])); }
            joined.push(a);
        }
        let mut n = 0;
        for (a, b) in pairs { let p = self.route(a, b, 2.0, true); n += self.lay(out, p, 1.8, "M_X_Paving", "Alley_"); }
        println!("{n} alley pieces between {} houses", fronts.len());
    }

    // ------------------------------------------------------------------ buildings

    pub fn buildings(&mut self) {
        let sites = self.d.sites.clone();
        for s in &sites {
            let (count, kinds): (usize, &[&str]) = match s.kind.as_str() {
                "hamlet" => (4, &["Bld_Teahouse0", "Bld_Teahouse1", "Bld_Teahouse2", "Bld_Teahouse3", "Bld_Shed", "Bld_Tap", "Bld_Chorten", "Bld_Stall"]),
                "kharka" => (1, &["Bld_Shed", "Bld_Shed", "Bld_FlagPole"]),
                "gompa" => (2, &["Bld_Chorten", "Bld_ManiWall", "Bld_WheelHouse", "Bld_FlagPole"]),
                "chautara" | "lhatse" => (1, &["Bld_FlagPole", "Bld_Chorten"]),
                _ => (0, &[]),
            };
            let mut made = 0;
            for _ in 0..40 {
                if made >= count { break; }
                let a = self.rand() * std::f32::consts::TAU;
                let r = s.r + 12.0 + self.rand() * 40.0;
                let (x, z) = (s.x + a.cos() * r, s.z + a.sin() * r);
                let k = kinds[(self.rand() * kinds.len() as f32) as usize % kinds.len()];
                let size = if k.starts_with("Bld_Lodge") { 9.0 } else if k.starts_with("Bld_Teahouse") { 6.5 } else { 4.5 };
                if let Some(y) = self.fits(x, z, size, 0.3) {
                    let yaw = (s.x - x).atan2(s.z - z).to_degrees();                 // facing the middle of the hamlet
                    self.place(k, x, z, yaw, Some(y), size + 2.0);
                    if k == "Bld_Stall" || k == "Bld_Tap" { self.spots.push(json!({"kind": if k == "Bld_Stall" { "stall" } else { "tap" }, "x": x, "y": y, "z": z})); }
                    made += 1;
                }
            }
        }
        // round the edge of Namche: lodges and tea houses for the trekkers, stalls and lamps near the square
        let mut made = 0;
        for _ in 0..600 {
            if made >= 22 { break; }
            let a = self.rand() * std::f32::consts::TAU;
            let r = 180.0 + self.rand() * 420.0;
            let (x, z) = (SQUARE.0 + a.cos() * r, SQUARE.1 + a.sin() * r);
            let i = (self.rand() * 4.0) as usize % 4;
            let (k, size) = if made % 3 == 0 { (format!("Bld_Lodge{i}"), 9.0) } else { (format!("Bld_Teahouse{i}"), 6.5) };
            if let Some(y) = self.fits(x, z, size, 0.28) { let yaw = (SQUARE.0 - x).atan2(SQUARE.1 - z).to_degrees(); self.place(&k, x, z, yaw, Some(y), size + 3.0); made += 1; }
        }
        let mut stalls = 0;
        for _ in 0..400 {
            if stalls >= 8 { break; }
            let a = self.rand() * std::f32::consts::TAU;
            let r = 15.0 + self.rand() * 60.0;
            let (x, z) = (SQUARE.0 + a.cos() * r, SQUARE.1 + a.sin() * r);
            let k = if stalls % 2 == 0 { "Bld_Stall" } else { "Bld_Lamp" };
            if let Some(y) = self.fits(x, z, 2.2, 0.35) { let yaw = (SQUARE.0 - x).atan2(SQUARE.1 - z).to_degrees(); self.place(k, x, z, yaw, Some(y), 3.0); if k == "Bld_Stall" { self.spots.push(json!({"kind": "stall", "x": x, "y": y, "z": z})); } stalls += 1; }
        }
        println!("{} things placed", self.places.len());
    }

    /// The roads and alleys, one mesh for every 256 m square of the map.
    /// A helipad on the flattest free shelf 180-600 m from the square: rescue and supply flights land here.
    pub fn helipad(&mut self) {
        let mut best: Option<(f32, f32, f32, f32)> = None;
        for ring in 0..40 { for k in 0..48 {
            let r = 180.0 + ring as f32 * 25.0; let a = k as f32 / 48.0 * std::f32::consts::TAU;
            let (x, z) = (SQUARE.0 + r * a.cos(), SQUARE.1 + r * a.sin());
            if let Some(y) = self.fits(x, z, 9.0, 0.45) {
                let s = self.d.slope(x, z) + r / 6000.0;
                if best.map_or(true, |b| s < b.3) { best = Some((x, y, z, s)); }
            }
        } }
        if let Some((x, y, z, _)) = best {
            self.flat.push(json!({"x": x, "z": z, "heading": 0.0, "length": 18.0, "width": 18.0, "c0": y, "grade": 0.0, "cross": 0.0, "edge": 10.0, "offsetT": 0.0}));
            self.place("Air_Helipad", x, z, 0.0, Some(y), 14.0);
            self.spots.push(json!({"kind": "helipad", "x": x, "y": y, "z": z}));
            println!("helipad at ({x:.0}, {z:.0}), {y:.0} m");
        }
    }

    /// Boulder walls along the lanes, gates and fields by the lodges, masts and boulders on the trails, and the landslide.
    pub fn scenery(&mut self, out: &mut Out) {
        crate::scenic::items(out);
        let mut g = crate::scenic::Rng(0x51CE_0F_BEEF_77);
        let d = self.d;
        let tracks = std::mem::take(&mut self.tracks);
        let mut near: std::collections::HashMap<(i32, i32), Vec<(f32, f32, f32)>> = Default::default();
        for (t, w) in &tracks { for p in t { near.entry(((p.0 / 8.0).floor() as i32, (p.1 / 8.0).floor() as i32)).or_default().push((p.0, p.1, w / 2.0)); } }
        let off_road = |x: f32, z: f32, r: f32| { let (cx, cz) = ((x / 8.0).floor() as i32, (z / 8.0).floor() as i32); (-1..=1).all(|i| (-1..=1).all(|j| near.get(&(cx + i, cz + j)).map_or(true, |v| v.iter().all(|p| (p.0 - x).hypot(p.1 - z) > p.2 + r)))) };
        let yaw_of = |dx: f32, dz: f32| (-dz).atan2(dx).to_degrees();
        let yards: Vec<(f32, f32, f32, f32)> = self.places.iter().filter_map(|p| { let n = p["item"].as_str()?; let big = n.starts_with("Bld_Lodge"); if !big && !n.starts_with("Bld_Teahouse") { return None; } Some((p["x"].as_f64()? as f32, p["z"].as_f64()? as f32, p["turn"].as_f64()? as f32, if big { 10.5 } else { 8.5 })) }).collect();
        let (mut walls, mut masts, mut gates, mut fields) = (0, 0, 0, 0);
        let mut taken: Vec<(f32, f32, f32)> = vec![];
        // yards: a gate in front, walls to both sides and back along the house
        for (x, z, turn, r) in &yards {
            let (s, c) = turn.to_radians().sin_cos();
            let at = |u: f32, v: f32| (x + u * c + v * s, z - u * s + v * c);
            let (gx, gz) = at(0.0, *r);
            if (d.height(gx, gz) - d.height(*x, *z)).abs() > 2.6 || d.clear(gx, gz, &taken) < 3.0 { continue; }
            self.place("Bld_Gate", gx, gz, *turn, None, 0.0);
            gates += 1;
            for side in [-1.0f32, 1.0] {
                for (u, v, a) in [(side * 4.8, *r, 0.0), (side * 8.6, *r, 0.0), (side * 10.4, r - 2.1, 90.0), (side * 10.4, r - 6.0, 90.0)] {
                    let (wx, wz) = at(u, v);
                    if !off_road(wx, wz, 1.2) || d.clear(wx, wz, &taken) < 0.5 { continue; }
                    let k = (g.f() * 4.0) as usize % 4;
                    self.place(&format!("Bld_Boulders{k}"), wx, wz, turn + a, None, 0.0);
                    walls += 1;
                }
            }
            // a potato field beside or behind the house where the land allows it
            if fields < 14 {
                for (u, v) in [(21.0f32, -2.0f32), (-21.0, -2.0), (0.0, -19.0), (24.0, 14.0), (-24.0, 14.0)] {
                    let (fx, fz) = at(u, v);
                    if d.slope(fx, fz) > 0.34 || d.clear(fx, fz, &taken) < 9.0 || !off_road(fx, fz, 7.5) { continue; }
                    if yards.iter().any(|y| (y.0 - fx).hypot(y.1 - fz) < 15.0) { continue; }
                    let e = 2.0;                                                                  // rows run along the contour
                    let (hx, hz) = (d.height(fx + e, fz) - d.height(fx - e, fz), d.height(fx, fz + e) - d.height(fx, fz - e));
                    let yaw = yaw_of(-hz, hx);
                    let mut it = Item::new(&format!("Field_{fields}"));
                    crate::scenic::field(&mut it, &mut g, &|x, z| d.height(x, z), fx, fz, yaw, 18.0, 14.0);
                    out.push(it);
                    self.place(&format!("Field_{fields}"), 0.0, 0.0, 0.0, Some(0.0), 0.0);
                    self.spots.push(json!({"kind": "field", "x": fx, "y": d.height(fx, fz), "z": fz}));
                    let (s2, c2) = yaw.to_radians().sin_cos();
                    for (u, v, a) in [(-8.0f32, 8.2f32, 0.0), (-4.0, 8.2, 0.0), (0.0, 8.2, 0.0), (4.0, 8.2, 0.0), (8.0, 8.2, 0.0), (-8.0, -8.2, 0.0), (-4.0, -8.2, 0.0), (4.0, -8.2, 0.0), (8.0, -8.2, 0.0), (-10.2, -6.0, 90.0), (-10.2, -2.0, 90.0), (-10.2, 2.0, 90.0), (-10.2, 6.0, 90.0), (10.2, -6.0, 90.0), (10.2, 2.0, 90.0), (10.2, 6.0, 90.0)] {
                        let (wx, wz) = (fx + u * c2 + v * s2, fz - u * s2 + v * c2);
                        if !off_road(wx, wz, 1.0) { continue; }
                        let k = (g.f() * 4.0) as usize % 4;
                        self.place(&format!("Bld_Boulders{k}"), wx, wz, yaw + a, None, 0.0);
                        walls += 1;
                    }
                    taken.push((fx, fz, 13.0));
                    fields += 1;
                    break;
                }
            }
        }
        // lanes between boulder walls in the village
        let mut used: HashSet<(i32, i32)> = HashSet::new();
        for (t, w) in &tracks {
            if *w > 2.5 { continue; }
            let mut i = 1;
            while i + 1 < t.len() && walls < 1100 {
                let (a, b) = (t[i - 1], t[i + 1]);
                let (dx, dz) = (b.0 - a.0, b.1 - a.1);
                let l = dx.hypot(dz).max(1e-3);
                for side in [-1.0f32, 1.0] {
                    let (x, z) = (t[i].0 - dz / l * side * (w / 2.0 + 0.85), t[i].1 + dx / l * side * (w / 2.0 + 0.85));
                    let (e0, e1) = (d.height(x - dx / l * 1.8, z - dz / l * 1.8), d.height(x + dx / l * 1.8, z + dz / l * 1.8));
                    let key = ((x / 2.6).round() as i32, (z / 2.6).round() as i32);
                    if (e0 - e1).abs() > 1.5 || d.clear(x, z, &taken) < 1.2 || !off_road(x, z, 0.5) || !off_road(x - dx / l * 1.9, z - dz / l * 1.9, 0.3) || !off_road(x + dx / l * 1.9, z + dz / l * 1.9, 0.3) || !used.insert(key) { continue; }
                    let k = (g.f() * 4.0) as usize % 4;
                    self.place(&format!("Bld_Boulders{k}"), x, z, yaw_of(dx, dz), None, 0.0);
                    walls += 1;
                }
                i += 2;
            }
        }
        // the trails: a mast or a cluster of boulders every so often
        let mut slide = false;
        for (t, w) in &tracks {
            if *w < 2.5 { continue; }
            let mut i = 14;
            while i + 1 < t.len() {
                let (dx, dz) = (t[i + 1].0 - t[i - 1].0, t[i + 1].1 - t[i - 1].1);
                let l = dx.hypot(dz).max(1e-3);
                let side = if g.f() < 0.5 { -1.0 } else { 1.0 };
                let r = w / 2.0 + g.r(1.6, 2.6);
                let (x, z) = (t[i].0 - dz / l * side * r, t[i].1 + dx / l * side * r);
                if d.clear(x, z, &taken) > 1.5 && off_road(x, z, 1.3) {
                    let q = g.f();
                    let (n, turn) = if q < 0.3 { (format!("Bld_Darchor{}", (g.f() * 2.0) as usize % 2), g.r(0.0, 360.0)) } else if q < 0.75 { (format!("Bld_Rocks{}", (g.f() * 3.0) as usize % 3), g.r(0.0, 360.0)) } else { (format!("Bld_Boulders{}", (g.f() * 4.0) as usize % 4), yaw_of(dx, dz)) };
                    self.place(&n, x, z, turn, None, 0.0);
                    masts += 1;
                }
                let (hu, hd) = (d.height(t[i].0 - dz / l * 8.0, t[i].1 + dx / l * 8.0), d.height(t[i].0 + dz / l * 8.0, t[i].1 - dx / l * 8.0));
                let along = (d.height(t[i].0 + dx / l * 10.0, t[i].1 + dz / l * 10.0) - d.height(t[i].0 - dx / l * 10.0, t[i].1 - dz / l * 10.0)).abs() / 20.0;
                if !slide && i > 100 && along < 0.12 && (0.22..0.6).contains(&((hu - hd).abs() / 16.0)) && d.clear(t[i].0, t[i].1, &taken) > 12.0 {
                    let up = if hu > hd { 1.0 } else { -1.0 };
                    let mut it = Item::new("Field_Landslide");
                    crate::scenic::landslide(&mut it, &mut g, &|x, z| d.height(x, z), t[i].0, t[i].1, (dx / l, dz / l), (-dz / l * up, dx / l * up));
                    out.push(it);
                    self.place("Field_Landslide", 0.0, 0.0, 0.0, Some(0.0), 0.0);
                    self.spots.push(json!({"kind": "landslide", "x": t[i].0, "y": d.height(t[i].0, t[i].1), "z": t[i].1}));
                    println!("landslide at ({:.0}, {:.0})", t[i].0, t[i].1);
                    slide = true;
                }
                i += 9 + (g.f() * 12.0) as usize;
            }
        }
        println!("scenery: {walls} boulder walls, {gates} gates, {fields} fields, {masts} things on the trails");
    }

    pub fn flush(&mut self, out: &mut Out) {
        let all = std::mem::take(&mut self.ribbons);
        for (_, it) in all { let name = it.name.clone(); out.push(it); self.place(&name, 0.0, 0.0, 0.0, Some(0.0), 0.0); }
    }

    pub fn save(&self) {
        let v = json!({"places": self.places, "flatten": self.flat, "spots": self.spots, "routes": self.routes});
        std::fs::write(self.d.root.join("places.json"), serde_json::to_string(&v).unwrap()).unwrap();
        println!("places.json: {} places, {} spots", self.places.len(), self.spots.len());
    }
}

const CELL: f32 = 4.0;
