// Reads the map the Python pipeline made: terrain heights, landmarks, village houses and existing items.
use flate2::read::GzDecoder;
use serde_json::Value;
use std::io::Read;
use std::path::{Path, PathBuf};

pub struct Data {
    pub root: PathBuf,
    half: f32,
    size: f32,
    res: usize,
    hmin: f32,
    hrange: f32,
    count: usize,
    tiles: Vec<Vec<u16>>, // [x * count + z]
    pub sites: Vec<Site>,
    pub houses: Vec<House>,
}

#[derive(Clone)]
pub struct Site { pub kind: String, pub name: String, pub x: f32, pub z: f32, pub r: f32 }
#[derive(Clone)]
pub struct House { pub kind: String, pub x: f32, pub z: f32, pub turn: f32 }

impl Data {
    pub fn load(root: &Path) -> Data {
        let man: Value = serde_json::from_str(&std::fs::read_to_string(root.join("manifest.json")).expect("manifest.json")).unwrap();
        let f = |k: &str| man[k].as_f64().unwrap() as f32;
        let count = man["tileCount"].as_u64().unwrap() as usize;
        let res = man["heightRes"].as_u64().unwrap() as usize;
        let mut tiles = vec![Vec::new(); count * count];
        for t in man["tiles"].as_array().unwrap() {
            let (x, z) = (t["x"].as_u64().unwrap() as usize, t["z"].as_u64().unwrap() as usize);
            let mut g = GzDecoder::new(std::fs::File::open(root.join(format!("tile_{x}_{z}.gz"))).unwrap());
            let mut b = vec![0u8; res * res * 2];
            g.read_exact(&mut b).unwrap();
            tiles[x * count + z] = b.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).collect();
        }
        let lm: Value = serde_json::from_str(&std::fs::read_to_string(root.join("landmarks.json")).unwrap()).unwrap();
        let sites = lm["sites"].as_array().unwrap().iter().map(|s| Site {
            kind: s["type"].as_str().unwrap_or("").into(), name: s["name"].as_str().unwrap_or("").into(),
            x: s["x"].as_f64().unwrap() as f32, z: s["z"].as_f64().unwrap() as f32, r: s["r"].as_f64().unwrap_or(10.0) as f32,
        }).collect();
        let houses = std::fs::read_to_string(root.join("village.csv")).unwrap().lines().filter_map(|l| {
            let c: Vec<&str> = l.split(',').collect();
            if c.len() < 8 { return None; }
            let p = |i: usize| c[i].parse::<f32>().unwrap_or(0.0);
            let (qy, qw) = (p(5), p(7));
            Some(House { kind: c[0].into(), x: p(1), z: p(3), turn: 2.0 * qy.atan2(qw).to_degrees() })
        }).collect();
        Data { root: root.into(), half: f("mapHalf"), size: f("tileSize"), res, hmin: f("heightMin"), hrange: f("heightRange"), count, tiles, sites, houses }
    }

    fn sample(&self, tx: usize, tz: usize, c: usize, r: usize) -> f32 {
        let t = &self.tiles[tx * self.count + tz];
        self.hmin + t[r.min(self.res - 1) * self.res + c.min(self.res - 1)] as f32 / 65535.0 * self.hrange
    }

    /// Terrain height in world metres, bilinear like Unity's Terrain.SampleHeight.
    pub fn height(&self, x: f32, z: f32) -> f32 {
        let lim = self.half - 0.01;
        let (x, z) = (x.clamp(-lim, lim), z.clamp(-lim, lim));
        let (gx, gz) = ((x + self.half) / self.size, (z + self.half) / self.size);
        let (tx, tz) = ((gx as usize).min(self.count - 1), (gz as usize).min(self.count - 1));
        let cell = (self.res - 1) as f32;
        let (fx, fz) = ((gx - tx as f32) * cell, (gz - tz as f32) * cell);
        let (c, r) = (fx.floor() as usize, fz.floor() as usize);
        let (u, v) = (fx - c as f32, fz - r as f32);
        let a = self.sample(tx, tz, c, r) * (1.0 - u) + self.sample(tx, tz, c + 1, r) * u;
        let b = self.sample(tx, tz, c, r + 1) * (1.0 - u) + self.sample(tx, tz, c + 1, r + 1) * u;
        a * (1.0 - v) + b * v
    }

    pub fn half(&self) -> f32 { self.half }

    /// Ground slope (rise over run) at a point.
    pub fn slope(&self, x: f32, z: f32) -> f32 {
        let e = 2.0;
        let dx = (self.height(x + e, z) - self.height(x - e, z)) / (2.0 * e);
        let dz = (self.height(x, z + e) - self.height(x, z - e)) / (2.0 * e);
        (dx * dx + dz * dz).sqrt()
    }

    /// Distance to the nearest village house, landmark or already placed thing.
    pub fn clear(&self, x: f32, z: f32, extra: &[(f32, f32, f32)]) -> f32 {
        let mut best = f32::MAX;
        for h in &self.houses {
            let r = if h.kind.contains("StoneWall") { 2.5 } else if h.kind.contains("FlagLine") { 0.0 } else { 7.0 };
            if r > 0.0 { best = best.min(((h.x - x).powi(2) + (h.z - z).powi(2)).sqrt() - r); }
        }
        for s in &self.sites { best = best.min(((s.x - x).powi(2) + (s.z - z).powi(2)).sqrt() - s.r.min(40.0)); }
        for e in extra { best = best.min(((e.0 - x).powi(2) + (e.1 - z).powi(2)).sqrt() - e.2); }
        best
    }
}

/// Bounds of an item already in rooms or village, to size new things to match.
pub fn item_bounds(root: &Path, file: &str, name: &str) -> Option<([f32; 3], [f32; 3])> {
    let j: Value = serde_json::from_str(&std::fs::read_to_string(root.join(format!("{file}.json"))).ok()?).ok()?;
    let raw = std::fs::read(root.join(format!("{file}.bin"))).ok()?;
    let it = j["items"].as_array()?.iter().find(|i| i["name"] == name)?;
    let mut o = it["offset"].as_u64()? as usize;
    let (mut lo, mut hi) = ([f32::MAX; 3], [f32::MIN; 3]);
    for p in it["parts"].as_array()? {
        let (v, t) = (p["verts"].as_u64()? as usize, p["tris"].as_u64()? as usize);
        for i in 0..v {
            for k in 0..3 {
                let b = o + (i * 3 + k) * 4;
                let f = f32::from_le_bytes(raw[b..b + 4].try_into().ok()?);
                lo[k] = lo[k].min(f);
                hi[k] = hi[k].max(f);
            }
        }
        o += v * 8 * 4 + t * 4;
    }
    Some((lo, hi))
}
