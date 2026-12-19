// Buildings modelled in Sculta (models/make_buildings.py): OBJ, Z-up, parts named <material>__<n>.
// Converted to Unity's Y-up, triangulated with ear clipping, UVs box-projected; ...__body parts become colliders.
use crate::mesh::{add, cross, mul, sub, Item, Out, V3};
use serde_json::json;
use std::path::Path;

fn triangulate(poly: &[V3]) -> Vec<[usize; 3]> {
    let n = poly.len();
    if n == 3 { return vec![[0, 1, 2]]; }
    let mut nn = [0.0f32; 3];
    for i in 0..n { let (a, b) = (poly[i], poly[(i + 1) % n]); nn = add(nn, [(a[1] - b[1]) * (a[2] + b[2]), (a[2] - b[2]) * (a[0] + b[0]), (a[0] - b[0]) * (a[1] + b[1])]); }
    let (i0, i1) = if nn[0].abs() > nn[1].abs() && nn[0].abs() > nn[2].abs() { (1, 2) } else if nn[1].abs() > nn[2].abs() { (2, 0) } else { (0, 1) };
    let ax = if nn[0].abs() > nn[1].abs() && nn[0].abs() > nn[2].abs() { nn[0] } else if nn[1].abs() > nn[2].abs() { nn[1] } else { nn[2] };
    let p2: Vec<(f32, f32)> = poly.iter().map(|p| if ax >= 0.0 { (p[i0], p[i1]) } else { (p[i1], p[i0]) }).collect();
    let area = |a: (f32, f32), b: (f32, f32), c: (f32, f32)| (b.0 - a.0) * (c.1 - a.1) - (b.1 - a.1) * (c.0 - a.0);
    let mut idx: Vec<usize> = (0..n).collect();
    let mut out = vec![];
    let mut guard = 0;
    while idx.len() > 3 && guard < n * n {
        guard += 1;
        let m = idx.len();
        let mut cut = None;
        for k in 0..m {
            let (a, b, c) = (idx[(k + m - 1) % m], idx[k], idx[(k + 1) % m]);
            if area(p2[a], p2[b], p2[c]) <= 1e-9 { continue; }
            let inside = idx.iter().any(|&j| j != a && j != b && j != c && area(p2[a], p2[b], p2[j]) > 0.0 && area(p2[b], p2[c], p2[j]) > 0.0 && area(p2[c], p2[a], p2[j]) > 0.0);
            if !inside { cut = Some(k); out.push([a, b, c]); break; }
        }
        match cut { Some(k) => { idx.remove(k); } None => break }
    }
    if idx.len() >= 3 { for k in 1..idx.len() - 1 { out.push([idx[0], idx[k], idx[k + 1]]); } }
    out
}

pub fn load(out: &mut Out, dir: &Path) -> usize {
    let mut made = 0;
    let Ok(rd) = std::fs::read_dir(dir) else { return 0 };
    let mut files: Vec<_> = rd.flatten().map(|e| e.path()).filter(|p| p.extension().map_or(false, |e| e == "obj")).collect();
    files.sort();
    for f in files {
        let name = f.file_stem().unwrap().to_string_lossy().to_string();
        let text = std::fs::read_to_string(&f).unwrap();
        let mut it = Item::new(&name);
        let mut v: Vec<V3> = vec![];
        let (mut mat, mut body) = (String::from("M_StoneBlock"), false);
        let (mut lo, mut hi) = ([f32::MAX; 3], [f32::MIN; 3]);
        let mut flush = |it: &mut Item, body: bool, lo: &mut V3, hi: &mut V3| {
            if body && lo[0] < hi[0] {
                let c = mul(add(*lo, *hi), 0.5);
                it.solid.push(json!({"at": c, "size": sub(*hi, *lo), "turn": 0.0}));
            }
            *lo = [f32::MAX; 3]; *hi = [f32::MIN; 3];
        };
        for line in text.lines() {
            let mut w = line.split_whitespace();
            match w.next() {
                Some("o") => {
                    flush(&mut it, body, &mut lo, &mut hi);
                    let o = w.next().unwrap_or("");
                    let (m, tag) = o.split_once("__").unwrap_or((o, ""));
                    mat = m.to_string();
                    body = tag.starts_with("body");
                }
                Some("v") => { let p: Vec<f32> = w.take(3).map(|x| x.parse().unwrap()).collect(); v.push([p[0], p[2], p[1]]); }   // Z-up to Y-up
                Some("f") => {
                    let poly: Vec<V3> = w.map(|t| v[t.split('/').next().unwrap().parse::<usize>().unwrap() - 1]).collect();
                    for p in &poly { for k in 0..3 { lo[k] = lo[k].min(p[k]); hi[k] = hi[k].max(p[k]); } }
                    for t in triangulate(&poly) {
                        let (a, b, c) = (poly[t[0]], poly[t[1]], poly[t[2]]);
                        if crate::mesh::len(cross(sub(b, a), sub(c, a))) < 1e-10 { continue; }
                        it.tri_box(&mat, a, c, b, 2.0);                // swapping Y and Z mirrors, so the winding turns round
                    }
                }
                _ => {}
            }
        }
        flush(&mut it, body, &mut lo, &mut hi);
        it.lamp([0.0, 2.6, 3.4], 0.8, false);
        out.push(it);
        out.skip.insert(name);
        made += 1;
    }
    made
}
