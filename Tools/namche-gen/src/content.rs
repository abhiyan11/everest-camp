// Things made from simple shapes: clothes, modern guns, buildings, the plane and new room layouts.
// Spaces: people face +Z with feet at 0; guns point along +Z from the grip; buildings face +Z; rooms open at +X like rooms.json.
use crate::mesh::*;
use serde_json::Value;

const ROOF_COLOURS: [&str; 4] = ["M_X_RoofBlue", "M_X_RoofGreen", "M_X_RoofRed", "M_MetalBlue"];

// ------------------------------------------------------------------ clothes

pub fn clothes(out: &mut Out) {
    for (c, m) in [("Black", "M_X_Cloth_Black"), ("Red", "M_X_Cloth_Red"), ("Olive", "M_X_Cloth_Olive"), ("Purple", "M_X_Cloth_Purple")] {
        let mut it = Item::new(&format!("Wear_Hoodie{c}"));          // oversized street hoodie, rides on the chest bone
        it.tube(m, [0.0, 0.86, 0.0], [0.0, 1.22, 0.0], 0.255, 0.27, 16);
        it.tube(m, [0.0, 1.22, 0.0], [0.0, 1.47, -0.01], 0.27, 0.16, 16);
        it.tube(m, [0.0, 0.84, 0.0], [0.0, 0.9, 0.0], 0.26, 0.26, 16);  // ribbed hem
        it.blob(m, [0.0, 1.47, -0.11], [0.15, 0.09, 0.1], -0.2, 1.0, 12); // the hood lying on the back
        it.bx(m, [0.0, 1.0, 0.25], [0.26, 0.15, 0.04], 0.0);               // kangaroo pocket
        for x in [-0.05f32, 0.05] { it.tube("M_White", [x, 1.42, 0.17], [x, 1.25, 0.22], 0.006, 0.006, 5); }
        out.push(it);
    }
    let mut it = Item::new("Wear_Chain");                               // gold chain with a pendant
    let n = 18;
    for k in 0..n {
        let a = |k: usize| { let t = k as f32 / n as f32 * std::f32::consts::TAU; [t.sin() * 0.13, 1.48 - t.cos().max(0.0) * 0.16, t.cos() * 0.13 + 0.03] };
        it.tube("M_Gold", a(k), a(k + 1), 0.009, 0.009, 5);
    }
    it.bx("M_Gold", [0.0, 1.29, 0.2], [0.06, 0.07, 0.015], 0.0);
    out.push(it);
    for (c, m) in [("Red", "M_X_Cloth_Red"), ("Black", "M_X_Cloth_Black"), ("White", "M_X_Cloth_White")] {
        let mut it = Item::new(&format!("Hat_Cap{c}"));                  // flat-brim snapback
        it.blob(m, [0.0, 1.775, 0.015], [0.112, 0.105, 0.122], 0.0, 1.0, 14);
        it.bx(m, [0.0, 1.78, 0.175], [0.2, 0.012, 0.13], 0.0);
        it.tube(m, [0.0, 1.775, 0.015], [0.0, 1.79, 0.015], 0.113, 0.113, 14);
        out.push(it);
    }
    for (c, m) in [("Olive", "M_X_Cloth_Olive"), ("Saffron", "M_X_Cloth_Saffron")] {
        let mut it = Item::new(&format!("Hat_Beanie{c}"));
        it.blob(m, [0.0, 1.765, 0.015], [0.115, 0.135, 0.125], 0.0, 1.0, 14);
        it.tube(m, [0.0, 1.73, 0.015], [0.0, 1.79, 0.015], 0.12, 0.122, 14);  // folded cuff
        out.push(it);
    }
    // Nepali dress
    let mut it = Item::new("Hat_Dhaka");                                  // dhaka topi woven in bands of colour
    let bands = ["M_X_Cloth_Red", "M_X_Cloth_Indigo", "M_X_Cloth_Saffron", "M_X_Cloth_Green", "M_X_Cloth_Black"];
    for (i, m) in bands.iter().enumerate() {
        let (y0, y1) = (1.70 + i as f32 * 0.028, 1.70 + (i + 1) as f32 * 0.028);
        it.tube(m, [0.0, y0, 0.02 - i as f32 * 0.004], [0.0, y1, 0.016 - i as f32 * 0.004], 0.108 - i as f32 * 0.002, 0.106 - i as f32 * 0.002, 14);
    }
    out.push(it);
    let mut it = Item::new("Wear_Daura");                                 // knee-long daura with a patuka sash and a khukuri in it
    it.tube("M_X_Cloth_White", [0.0, 0.48, 0.0], [0.0, 1.12, 0.0], 0.29, 0.245, 16);
    it.tube("M_X_Cloth_Maroon", [0.0, 0.92, 0.0], [0.0, 1.0, 0.0], 0.255, 0.252, 16);
    it.bx("M_DarkWood", [0.12, 0.96, 0.21], [0.03, 0.05, 0.16], 30.0);
    out.push(it);
    for (c, m, b) in [("Red", "M_X_Cloth_Red", "M_Gold"), ("Pink", "M_X_Cloth_Pink", "M_X_Cloth_Green"), ("Green", "M_X_Cloth_Green", "M_X_Cloth_Saffron")] {
        let mut it = Item::new(&format!("Wear_Gunyu{c}"));               // gunyu cholo: a long fariya with a woven border and a patuki at the waist
        it.tube(m, [0.0, 0.08, 0.0], [0.0, 1.02, 0.0], 0.33, 0.24, 18);
        it.tube(b, [0.0, 0.06, 0.0], [0.0, 0.16, 0.0], 0.335, 0.325, 18);
        it.tube("M_X_Cloth_White", [0.0, 0.94, 0.0], [0.0, 1.04, 0.0], 0.255, 0.25, 18);
        out.push(it);
    }
    let mut it = Item::new("Wear_Bakhu");                                 // Sherpa bakhu with a striped pangden apron
    it.tube("M_X_Cloth_Indigo", [0.0, 0.08, 0.0], [0.0, 1.12, 0.0], 0.32, 0.25, 18);
    let stripes = ["M_X_Cloth_Red", "M_X_Cloth_Green", "M_X_Cloth_Saffron", "M_X_Cloth_Indigo", "M_X_Cloth_White", "M_X_Cloth_Red", "M_X_Cloth_Green"];
    // the stripes run across the apron: one thin band of each colour, repeated down to the hem
    let mut y = 1.0;
    while y > 0.12 {
        for m in stripes.iter() { if y < 0.12 { break; } let z = 0.25 + (1.0 - y) * 0.09; it.bx(m, [0.0, y, z], [0.4, 0.034, 0.012], 0.0); y -= 0.034; }
    }
    out.push(it);
}

// ------------------------------------------------------------------ guns

pub fn guns(out: &mut Out) {
    let mut g = Item::new("Gun_ar");                                     // a modern carbine: rail, handguard, curved magazine, adjustable stock
    g.bx("M_X_Polymer", [0.0, 0.035, 0.14], [0.05, 0.08, 0.36], 0.0);
    g.bx("M_GunMetal", [0.0, 0.085, 0.16], [0.026, 0.018, 0.42], 0.0);                 // top rail
    g.tube("M_X_Polymer", [0.0, 0.05, 0.32], [0.0, 0.05, 0.62], 0.026, 0.026, 8);       // handguard
    g.tube("M_GunMetal", [0.0, 0.05, 0.62], [0.0, 0.05, 0.8], 0.011, 0.011, 8);
    g.tube("M_GunMetal", [0.0, 0.05, 0.78], [0.0, 0.05, 0.84], 0.017, 0.016, 8);       // muzzle brake
    g.bx("M_X_Polymer", [0.0, -0.05, 0.2], [0.03, 0.1, 0.06], -10.0);
    g.bx("M_X_Polymer", [0.0, -0.13, 0.225], [0.03, 0.09, 0.055], -25.0);              // the magazine curves forward
    g.bx("M_X_Polymer", [0.0, -0.045, 0.0], [0.03, 0.1, 0.04], 0.0);                   // grip
    g.bx("M_X_Polymer", [0.0, 0.04, -0.18], [0.04, 0.06, 0.26], 0.0);
    g.bx("M_X_Polymer", [0.0, 0.01, -0.3], [0.042, 0.11, 0.03], 0.0);                  // butt pad
    g.bx("M_GunMetal", [0.0, 0.11, 0.08], [0.03, 0.035, 0.06], 0.0);                   // red-dot
    g.tube("M_Glass", [0.0, 0.112, 0.05], [0.0, 0.112, 0.11], 0.012, 0.012, 8);
    out.push(g);
    let mut g = Item::new("Gun_smg");                                    // compact submachine gun with a folding wire stock
    g.bx("M_X_Polymer", [0.0, 0.03, 0.1], [0.045, 0.07, 0.28], 0.0);
    g.tube("M_GunMetal", [0.0, 0.045, 0.24], [0.0, 0.045, 0.4], 0.012, 0.012, 8);
    g.tube("M_GunMetal", [0.0, 0.045, 0.36], [0.0, 0.045, 0.44], 0.02, 0.02, 8);       // suppressor
    g.bx("M_X_Polymer", [0.0, -0.1, 0.12], [0.025, 0.16, 0.04], 0.0);                  // straight magazine
    g.bx("M_X_Polymer", [0.0, -0.045, 0.0], [0.03, 0.09, 0.035], 0.0);
    g.bx("M_X_Polymer", [0.0, -0.03, 0.25], [0.03, 0.07, 0.03], 0.0);                  // front grip
    for x in [-0.02f32, 0.02] { g.tube("M_Steel", [x, 0.03, -0.04], [x, 0.03, -0.26], 0.005, 0.005, 5); }
    g.bx("M_Steel", [0.0, 0.03, -0.26], [0.045, 0.06, 0.01], 0.0);
    out.push(g);
    let mut g = Item::new("Gun_sniper");                                 // bolt-action long rifle with a big scope and a bipod
    g.bx("M_X_Tan", [0.0, 0.02, 0.12], [0.05, 0.08, 0.5], 0.0);
    g.tube("M_GunMetal", [0.0, 0.05, 0.36], [0.0, 0.05, 1.12], 0.013, 0.011, 8);
    g.tube("M_GunMetal", [0.0, 0.05, 1.1], [0.0, 0.05, 1.17], 0.019, 0.019, 8);
    g.tube("M_X_Polymer", [0.0, 0.125, 0.0], [0.0, 0.125, 0.34], 0.019, 0.019, 10);   // scope
    g.tube("M_X_Polymer", [0.0, 0.125, 0.34], [0.0, 0.125, 0.42], 0.019, 0.028, 10);
    g.tube("M_X_Polymer", [0.0, 0.125, -0.06], [0.0, 0.125, 0.0], 0.024, 0.019, 10);
    g.tube("M_Glass", [0.0, 0.125, 0.42], [0.0, 0.125, 0.425], 0.026, 0.026, 10);
    g.bx("M_GunMetal", [0.0, 0.09, 0.17], [0.02, 0.04, 0.03], 0.0);
    g.tube("M_Steel", [0.03, 0.06, 0.1], [0.06, 0.06, 0.1], 0.006, 0.01, 5);           // bolt handle
    g.bx("M_X_Tan", [0.0, -0.05, 0.0], [0.03, 0.1, 0.04], -12.0);
    g.bx("M_X_Tan", [0.0, 0.0, -0.25], [0.045, 0.12, 0.34], 0.0);
    g.bx("M_X_Tan", [0.0, 0.07, -0.2], [0.04, 0.03, 0.2], 0.0);                        // cheek rest
    for x in [-0.03f32, 0.03] { g.tube("M_Steel", [x, 0.0, 0.5], [x * 2.5, -0.2, 0.56], 0.006, 0.006, 5); }
    out.push(g);
}

// ------------------------------------------------------------------ buildings for the open map

/// A window: dark glass with a painted frame, on the wall facing `side` (+1 front, -1 back) at local x.
fn window(it: &mut Item, x: f32, y: f32, z: f32, frame: &str) {
    it.bx("M_Glass", [x, y, z], [0.8, 0.9, 0.06], 0.0);
    it.bx(frame, [x, y + 0.48, z], [0.96, 0.08, 0.1], 0.0);
    it.bx(frame, [x, y - 0.48, z], [0.96, 0.08, 0.12], 0.0);
    for s in [-1.0f32, 1.0] { it.bx(frame, [x + s * 0.44, y, z], [0.08, 1.0, 0.1], 0.0); }
    it.bx(frame, [x, y, z], [0.05, 0.9, 0.08], 0.0);
}

/// A Khumbu house of stone with whitewashed upper walls, painted window frames and a coloured tin roof.
fn house(name: &str, w: f32, d: f32, floors: usize, roof: &str, frame: &str, balcony: bool) -> Item {
    let mut it = Item::new(name);
    let fh = 2.7;
    let h = fh * floors as f32;
    it.wall("M_StoneBlock", [0.0, -0.9, 0.0], [w + 0.3, 2.0, d + 0.3], 0.0);           // a plinth going down into the slope
    it.wall("M_StoneBlock", [0.0, fh / 2.0, 0.0], [w, fh, d], 0.0);
    if floors > 1 { it.wall("M_Plaster", [0.0, fh + (h - fh) / 2.0, 0.0], [w, h - fh, d], 0.0); }
    for f in 0..floors {
        let y = f as f32 * fh + 1.45;
        let n = ((w - 1.0) / 2.0).floor().max(1.0) as i32;
        for i in 0..n {
            let x = -w / 2.0 + w / (n as f32 + 1.0) * (i as f32 + 1.0);
            if f == 0 && i == n / 2 { continue; }
            window(&mut it, x, y, d / 2.0 + 0.02, frame);
            window(&mut it, x, y, -d / 2.0 - 0.02, frame);
        }
        it.bx("M_DarkWood", [0.0, f as f32 * fh + fh - 0.05, 0.0], [w + 0.12, 0.14, d + 0.12], 0.0);   // the floor beams show outside
    }
    // the door, with a painted lintel and two stone steps
    let dx = 0.0;
    it.bx("M_DarkWood", [dx, 1.05, d / 2.0 + 0.03], [1.0, 2.1, 0.08], 0.0);
    it.bx(frame, [dx, 2.2, d / 2.0 + 0.06], [1.4, 0.18, 0.14], 0.0);
    it.wall("M_StoneBlock", [dx, -0.1, d / 2.0 + 0.5], [1.8, 0.3, 1.0], 0.0);
    it.wall("M_StoneBlock", [dx, -0.3, d / 2.0 + 1.1], [1.8, 0.3, 0.6], 0.0);
    if balcony && floors > 1 {
        it.wall("M_DarkWood", [0.0, fh + 0.05, d / 2.0 + 0.6], [w * 0.8, 0.12, 1.2], 0.0);
        for i in 0..9 { let x = -w * 0.4 + w * 0.8 * i as f32 / 8.0; it.bx("M_DarkWood", [x, fh + 0.55, d / 2.0 + 1.15], [0.06, 1.0, 0.06], 0.0); }
        it.bx("M_DarkWood", [0.0, fh + 1.05, d / 2.0 + 1.15], [w * 0.8, 0.08, 0.1], 0.0);
    }
    it.gable(roof, [0.0, h, 0.0], w, d, 1.3, 0.45);
    it.gable_ends("M_DarkWood", [0.0, h, 0.0], w, d, 1.3);
    it.lamp([0.0, 2.6, d / 2.0 + 0.4], 0.8, false);
    it
}

fn chorten(it: &mut Item, s: f32) {
    it.wall("M_White", [0.0, 0.3 * s, 0.0], [3.0 * s, 0.6 * s, 3.0 * s], 0.0);
    it.wall("M_White", [0.0, 0.85 * s, 0.0], [2.4 * s, 0.5 * s, 2.4 * s], 0.0);
    it.wall("M_White", [0.0, 1.25 * s, 0.0], [1.9 * s, 0.3 * s, 1.9 * s], 0.0);
    it.blob("M_White", [0.0, 1.4 * s, 0.0], [0.95 * s, 1.0 * s, 0.95 * s], 0.0, 1.0, 16);
    it.bx("M_White", [0.0, 2.55 * s, 0.0], [0.7 * s, 0.35 * s, 0.7 * s], 0.0);
    for k in 0..9 { let y = 2.75 * s + k as f32 * 0.17 * s; it.tube("M_Gold", [0.0, y, 0.0], [0.0, y + 0.15 * s, 0.0], (0.3 - k as f32 * 0.025) * s, (0.28 - k as f32 * 0.025) * s, 10); }
    it.blob("M_Gold", [0.0, 4.35 * s, 0.0], [0.12 * s, 0.18 * s, 0.12 * s], -1.0, 1.0, 8);
    it.bx("M_RedWood", [0.0, 2.55 * s, 0.36 * s], [0.4 * s, 0.25 * s, 0.02], 0.0);    // the eyes' panel
}

fn flags(it: &mut Item, a: V3, b: V3) {
    let cols = ["M_X_Flag_Blue", "M_X_Flag_White", "M_X_Flag_Red", "M_X_Flag_Green", "M_X_Flag_Yellow"];
    let l = len(sub(b, a));
    let n = (l / 0.42) as usize;
    let dir = norm(sub(b, a));
    let yaw = dir[0].atan2(dir[2]).to_degrees() + 90.0;
    for k in 1..n {
        let t = k as f32 / n as f32;
        let mut p = add(a, mul(sub(b, a), t));
        p[1] -= (t * (1.0 - t)) * l * 0.12 + 0.13;                                  // the string sags
        it.bx(cols[k % 5], p, [0.3, 0.26, 0.005], yaw);
    }
    it.tube("M_White", a, b, 0.004, 0.004, 3);
}

pub fn buildings(out: &mut Out) {
    let frames = ["M_BlueWood", "M_RedWood", "M_X_Paint_Green", "M_BlueWood"];
    for (i, roof) in ROOF_COLOURS.iter().enumerate() {
        out.push(house(&format!("Bld_Teahouse{i}"), 8.0, 6.0, 2, roof, frames[i], i % 2 == 0));
        out.push(house(&format!("Bld_Lodge{i}"), 12.0, 8.0, 3, roof, frames[(i + 1) % 4], true));
    }
    let mut it = Item::new("Bld_Shed");                                   // a herder's hut of dry stone with a slate roof
    it.wall("M_StoneBlock", [0.0, 0.0, 0.0], [5.0, 3.6, 4.0], 0.0);
    it.gable("M_DarkWood", [0.0, 1.8, 0.0], 4.0, 5.0, 0.9, 0.3);
    it.gable_ends("M_StoneBlock", [0.0, 1.8, 0.0], 4.0, 5.0, 0.9);
    it.bx("M_DarkWood", [0.0, 0.9, 2.02], [0.9, 1.8, 0.06], 0.0);
    out.push(it);
    let mut it = Item::new("Bld_Chorten"); chorten(&mut it, 1.0); out.push(it);
    let mut it = Item::new("Bld_ChortenBig"); chorten(&mut it, 1.8); flags(&mut it, [0.0, 7.9, 0.0], [12.0, 0.8, 0.0]); flags(&mut it, [0.0, 7.9, 0.0], [-11.0, 0.8, 4.0]); out.push(it);
    let mut it = Item::new("Bld_ManiWall");                               // a long wall of carved prayer stones; walk past it on the left
    it.wall("M_StoneBlock", [0.0, 0.2, 0.0], [9.0, 1.6, 1.3], 0.0);
    for k in 0..12 { let x = -4.1 + k as f32 * 0.75; let s = if k % 3 == 0 { "M_White" } else { "M_PlasterBlack" }; for z in [-0.66f32, 0.66] { it.bx(s, [x, 0.7, z], [0.55, 0.42, 0.03], 0.0); } }
    it.bx("M_StoneBlock", [0.0, 1.06, 0.0], [9.2, 0.14, 1.45], 0.0);
    out.push(it);
    let mut it = Item::new("Bld_Kani");                                   // the gate chorten a path walks through
    for x in [-1.8f32, 1.8] { it.wall("M_White", [x, 1.2, 0.0], [1.2, 2.4 + 2.0, 2.4], 0.0); }
    it.wall("M_White", [0.0, 3.0, 0.0], [4.8, 1.0, 2.6], 0.0);
    it.gable("M_DarkWood", [0.0, 3.5, 0.0], 2.8, 5.2, 0.7, 0.2);
    for x in [-1.6f32, 0.0, 1.6] { it.bx("M_X_Paint_Green", [x, 2.6, 1.22], [1.4, 0.4, 0.04], 0.0); it.bx("M_RedWood", [x, 2.6, -1.22], [1.4, 0.4, 0.04], 0.0); }
    out.push(it);
    let mut it = Item::new("Bld_FlagPole");
    it.tube("M_DarkWood", [0.0, -0.5, 0.0], [0.0, 8.0, 0.0], 0.08, 0.05, 8);
    it.wall("M_StoneBlock", [0.0, 0.2, 0.0], [1.2, 0.8, 1.2], 0.0);
    for a in 0..5 { let t = a as f32 / 5.0 * std::f32::consts::TAU; flags(&mut it, [0.0, 7.8, 0.0], [t.cos() * 9.0, 0.4, t.sin() * 9.0]); }
    out.push(it);
    let mut it = Item::new("Bld_WheelHouse");                             // a little house around a big prayer wheel, turned by water or by hand
    for x in [-1.3f32, 1.3] { for z in [-1.3f32, 1.3] { it.wall("M_RedWood", [x, 1.3, z], [0.2, 2.6, 0.2], 0.0); } }
    it.wall("M_StoneBlock", [0.0, -0.3, 0.0], [3.2, 0.8, 3.2], 0.0);
    it.tube("M_Copper", [0.0, 0.3, 0.0], [0.0, 2.3, 0.0], 0.7, 0.7, 20);
    it.tube("M_Gold", [0.0, 2.3, 0.0], [0.0, 2.4, 0.0], 0.72, 0.6, 20);
    it.tube("M_Gold", [0.0, 0.25, 0.0], [0.0, 0.35, 0.0], 0.73, 0.73, 20);
    it.gable("M_X_RoofGreen", [0.0, 2.6, 0.0], 3.0, 3.0, 0.9, 0.35);
    it.gable_ends("M_RedWood", [0.0, 2.6, 0.0], 3.0, 3.0, 0.9);
    out.push(it);
    let mut it = Item::new("Bld_Stall");                                  // a market stall with an awning, goods and baskets
    it.wall("M_Wood", [0.0, 0.45, 0.0], [3.0, 0.9, 1.2], 0.0);
    for x in [-1.45f32, 1.45] { for z in [-0.55f32, 0.55] { it.bx("M_DarkWood", [x, 1.25, z], [0.08, 2.5, 0.08], 0.0); } }
    it.quad("M_X_Cloth_Red", [-1.7, 2.5, -0.7], [1.7, 2.5, -0.7], [1.7, 2.2, 1.3], [-1.7, 2.2, 1.3], 1.0);
    it.quad("M_X_Cloth_Red", [-1.7, 2.2, 1.3], [1.7, 2.2, 1.3], [1.7, 2.5, -0.7], [-1.7, 2.5, -0.7], 1.0);
    let goods = ["M_X_Cloth_Saffron", "M_X_Cloth_Green", "M_X_Cloth_Indigo", "M_Copper", "M_X_Cloth_Pink"];
    for k in 0..10 { let x = -1.3 + k as f32 * 0.29; it.bx(goods[k % 5], [x, 0.98, (k % 2) as f32 * 0.3 - 0.15], [0.22, 0.14 + (k % 3) as f32 * 0.05, 0.22], k as f32 * 13.0); }
    for x in [-0.8f32, 0.6] { it.tube("M_Wood", [x, 0.0, 0.95], [x, 0.45, 0.95], 0.18, 0.24, 10); }
    out.push(it);
    let mut it = Item::new("Bld_Tap");                                    // a stone water spout where people fill jugs
    it.wall("M_StoneBlock", [0.0, 0.6, 0.0], [1.6, 1.2, 0.5], 0.0);
    it.tube("M_Copper", [0.0, 0.75, 0.25], [0.0, 0.7, 0.55], 0.03, 0.025, 8);
    it.wall("M_StoneBlock", [0.0, 0.08, 0.7], [1.4, 0.16, 1.0], 0.0);
    it.tube("M_Copper", [0.35, 0.16, 0.7], [0.35, 0.5, 0.7], 0.13, 0.09, 10);
    out.push(it);
    let mut it = Item::new("Bld_Bench");                                  // a porters' rest: a stone ledge at carrying height and a bench
    it.wall("M_StoneBlock", [0.0, 0.45, 0.0], [3.0, 0.9, 0.7], 0.0);
    it.wall("M_StoneBlock", [0.0, 0.22, 0.9], [2.4, 0.44, 0.45], 0.0);
    out.push(it);
    let mut it = Item::new("Bld_Lamp");                                   // a solar street lamp
    it.tube("M_Steel", [0.0, 0.0, 0.0], [0.0, 4.2, 0.0], 0.05, 0.04, 8);
    it.bx("M_Glass", [0.0, 4.4, 0.0], [0.6, 0.03, 0.4], 0.0);
    it.bx("M_Glow", [0.0, 4.1, 0.35], [0.25, 0.06, 0.12], 0.0);
    it.tube("M_Steel", [0.0, 4.15, 0.0], [0.0, 4.15, 0.35], 0.02, 0.02, 6);
    it.lamp([0.0, 3.9, 0.35], 1.6, false);
    out.push(it);
}

// ------------------------------------------------------------------ the airstrip's buildings and plane

pub fn airport(out: &mut Out) {
    let mut it = Item::new("Air_Terminal");                               // a low stone terminal with a blue roof and a glass front
    it.wall("M_StoneBlock", [0.0, -0.8, 0.0], [24.4, 2.0, 10.4], 0.0);
    it.wall("M_Plaster", [0.0, 1.6, -1.0], [24.0, 3.2, 8.0], 0.0);
    it.bx("M_Glass", [0.0, 1.5, 3.05], [20.0, 2.6, 0.1], 0.0);
    for k in 0..11 { it.bx("M_BlueWood", [-10.0 + k as f32 * 2.0, 1.5, 3.1], [0.14, 2.8, 0.14], 0.0); }
    it.wall("M_DarkWood", [0.0, 3.1, 2.0], [24.0, 0.2, 2.0], 0.0);     // the verandah roof on the airside
    it.gable("M_X_RoofBlue", [0.0, 3.2, -1.0], 8.0, 24.0, 1.4, 0.5);
    it.gable_ends("M_Plaster", [0.0, 3.2, -1.0], 8.0, 24.0, 1.4);
    for x in [-8.0f32, 0.0, 8.0] { it.lamp([x, 2.8, 2.0], 1.2, false); }
    it.bx("M_X_Paint_Yellow", [0.0, 3.6, 3.15], [7.0, 0.8, 0.06], 0.0);  // the name board
    out.push(it);
    let mut it = Item::new("Air_Tower");
    it.wall("M_StoneBlock", [0.0, -0.8, 0.0], [4.4, 2.0, 4.4], 0.0);
    it.wall("M_Plaster", [0.0, 4.5, 0.0], [3.6, 9.0, 3.6], 0.0);
    it.wall("M_DarkWood", [0.0, 9.1, 0.0], [5.0, 0.2, 5.0], 0.0);
    it.bx("M_Glass", [0.0, 10.3, 0.0], [4.4, 2.2, 4.4], 0.0);
    for x in [-2.2f32, 2.2] { for z in [-2.2f32, 2.2] { it.bx("M_Steel", [x, 10.3, z], [0.1, 2.2, 0.1], 0.0); } }
    it.wall("M_X_RoofRed", [0.0, 11.5, 0.0], [5.4, 0.25, 5.4], 0.0);
    it.tube("M_Steel", [1.5, 11.6, 1.5], [1.5, 14.0, 1.5], 0.03, 0.02, 6);
    it.lamp([0.0, 10.0, 0.0], 1.0, false);
    out.push(it);
    let mut it = Item::new("Air_Hangar");
    it.wall("M_StoneBlock", [0.0, -0.8, 0.0], [20.4, 2.0, 16.4], 0.0);
    for x in [-10.0f32, 10.0] { it.wall("M_MetalBlue", [x, 2.6, 0.0], [0.2, 5.2, 16.0], 0.0); }
    it.wall("M_MetalBlue", [0.0, 2.6, -8.0], [20.0, 5.2, 0.2], 0.0);
    it.gable("M_Steel", [0.0, 5.2, 0.0], 20.0, 16.0, 2.2, 0.4);
    it.gable_ends("M_MetalBlue", [0.0, 5.2, 0.0], 20.0, 16.0, 2.2);
    out.push(it);
    let mut it = Item::new("Air_Windsock");
    it.tube("M_Steel", [0.0, 0.0, 0.0], [0.0, 6.0, 0.0], 0.05, 0.04, 8);
    for k in 0..5 { let z = 0.2 + k as f32 * 0.5; it.tube(if k % 2 == 0 { "M_X_Paint_Orange" } else { "M_White" }, [0.0, 5.9 - k as f32 * 0.08, z], [0.0, 5.9 - (k + 1) as f32 * 0.08, z + 0.5], 0.32 - k as f32 * 0.04, 0.28 - k as f32 * 0.04, 12); }
    out.push(it);
    let mut it = Item::new("Air_Light");                                  // runway edge light
    it.tube("M_Steel", [0.0, 0.0, 0.0], [0.0, 0.35, 0.0], 0.03, 0.03, 6);
    it.blob("M_Glow", [0.0, 0.4, 0.0], [0.06, 0.06, 0.06], -1.0, 1.0, 6);
    out.push(it);
    let mut it = Item::new("Air_Fence");                                  // 10 m of airport fence
    for k in 0..6 { it.bx("M_Steel", [-5.0 + k as f32 * 2.0, 0.9, 0.0], [0.06, 1.8, 0.06], 0.0); }
    for y in [0.4f32, 1.0, 1.6] { it.bx("M_Steel", [0.0, y, 0.0], [10.0, 0.03, 0.03], 0.0); }
    out.push(it);
    // a twin turboprop with a high wing and fixed gear, the kind that flies the mountain strips
    let mut it = Item::new("Air_Plane");
    it.tube("M_White", [0.0, 1.9, -6.5], [0.0, 1.9, 4.6], 0.85, 0.85, 16);
    it.tube("M_White", [0.0, 1.9, 4.6], [0.0, 1.8, 6.4], 0.85, 0.3, 16);           // nose
    it.tube("M_White", [0.0, 1.9, -6.5], [0.0, 2.5, -9.0], 0.85, 0.2, 16);         // tail cone
    it.tube("M_X_Paint_Red", [0.0, 1.55, -6.4], [0.0, 1.55, 4.8], 0.87, 0.87, 16); // cheat line, mostly hidden by the white tube
    it.bx("M_White", [0.0, 2.85, 0.6], [19.8, 0.22, 2.0], 0.0);                     // high wing
    it.bx("M_X_Paint_Red", [0.0, 4.1, -8.2], [0.15, 2.6, 1.8], 0.0);                // fin
    it.bx("M_White", [0.0, 2.7, -8.5], [6.2, 0.14, 1.3], 0.0);
    for s in [-1.0f32, 1.0] {
        it.tube("M_White", [s * 3.2, 2.6, 2.6], [s * 3.2, 2.6, -1.4], 0.42, 0.3, 12);   // engines
        it.bx("M_X_Polymer", [s * 3.2, 2.6, 2.7], [0.14, 2.5, 0.06], 25.0);
        it.bx("M_X_Polymer", [s * 3.2, 2.6, 2.7], [2.5, 0.14, 0.06], 25.0);
        it.tube("M_Steel", [s * 1.0, 1.3, -0.2], [s * 1.6, 0.45, -0.2], 0.05, 0.05, 6);  // main gear
        it.tube("M_X_Polymer", [s * 1.75, 0.42, -0.2], [s * 1.5, 0.42, -0.2], 0.42, 0.42, 14);
        it.tube("M_Steel", [s * 1.4, 2.7, 0.6], [s * 0.85, 1.5, 0.4], 0.04, 0.04, 6);  // wing strut
    }
    it.tube("M_Steel", [0.0, 1.2, 5.0], [0.0, 0.32, 5.0], 0.04, 0.04, 6);
    it.tube("M_X_Polymer", [0.15, 0.3, 5.0], [-0.15, 0.3, 5.0], 0.3, 0.3, 12);
    for k in 0..6 { for s in [-1.0f32, 1.0] { it.bx("M_Glass", [s * 0.84, 2.15, 3.0 - k as f32 * 1.4], [0.05, 0.4, 0.5], 0.0); } }
    it.bx("M_Glass", [0.0, 2.3, 5.4], [1.1, 0.45, 0.6], 0.0);
    it.solid.push(serde_json::json!({"at": [0.0, 1.9, -1.0], "size": [1.7, 1.7, 13.0], "turn": 0.0}));
    out.push(it);
}

// ------------------------------------------------------------------ new layouts for the rooms

/// The room shell: floor, walls with the door gap on +X, and the ceiling, sized like the original room of that type.
struct Room { x0: f32, x1: f32, z: f32, floor: f32, top: f32, dz: f32, dtop: f32 }

fn shell(it: &mut Item, r: &Room, wall: &str, floor: &str) {
    let h = r.top - r.floor;
    let my = r.floor + h / 2.0;
    it.bx(floor, [(r.x0 + r.x1) / 2.0, r.floor - 0.1, 0.0], [r.x1 - r.x0, 0.2, r.z * 2.0], 0.0);
    it.solid.push(serde_json::json!({"at": [(r.x0 + r.x1) / 2.0, r.floor - 0.1, 0.0], "size": [r.x1 - r.x0, 0.2, r.z * 2.0], "turn": 0.0}));
    it.bx("M_DarkWood", [(r.x0 + r.x1) / 2.0, r.top + 0.1, 0.0], [r.x1 - r.x0, 0.2, r.z * 2.0], 0.0);
    it.wall(wall, [r.x0 - 0.1, my, 0.0], [0.2, h, r.z * 2.0], 0.0);
    for s in [-1.0f32, 1.0] { it.wall(wall, [(r.x0 + r.x1) / 2.0, my, s * (r.z + 0.1)], [r.x1 - r.x0 + 0.4, h, 0.2], 0.0); }
    // the door wall: around a gap from dz to dz + 1 and up to dtop
    let (a, b) = (r.dz, r.dz + 1.0);
    it.wall(wall, [r.x1 + 0.1, my, (-r.z + a) / 2.0], [0.2, h, a + r.z], 0.0);
    it.wall(wall, [r.x1 + 0.1, my, (b + r.z) / 2.0], [0.2, h, r.z - b], 0.0);
    it.wall(wall, [r.x1 + 0.1, (r.dtop + r.top) / 2.0, (a + b) / 2.0], [0.2, r.top - r.dtop, 1.0], 0.0);
    for k in 0..((r.z * 2.0 / 1.2) as i32) { let z = -r.z + 0.6 + k as f32 * 1.2; it.bx("M_DarkWood", [(r.x0 + r.x1) / 2.0, r.top - 0.05, z], [r.x1 - r.x0, 0.16, 0.14], 0.0); }
}

fn table(it: &mut Item, c: V3, w: f32, d: f32, h: f32, m: &str) {
    it.wall(m, [c[0], c[1] + h - 0.03, c[2]], [w, 0.06, d], 0.0);
    for sx in [-1.0f32, 1.0] { for sz in [-1.0f32, 1.0] { it.bx(m, [c[0] + sx * (w / 2.0 - 0.05), c[1] + (h - 0.06) / 2.0, c[2] + sz * (d / 2.0 - 0.05)], [0.06, h - 0.06, 0.06], 0.0); } }
}

fn bench(it: &mut Item, c: V3, w: f32, d: f32, yaw: f32, rug: &str) {
    it.wall("M_Wood", [c[0], c[1] + 0.2, c[2]], if yaw == 0.0 { [w, 0.4, d] } else { [d, 0.4, w] }, 0.0);
    it.bx(rug, [c[0], c[1] + 0.42, c[2]], if yaw == 0.0 { [w - 0.04, 0.05, d - 0.04] } else { [d - 0.04, 0.05, w - 0.04] }, 0.0);
}

fn shelf(it: &mut Item, x: f32, y: f32, z: f32, w: f32, pots: bool) {
    for k in 0..3 { it.bx("M_DarkWood", [x, y + 0.5 + k as f32 * 0.45, z], [0.32, 0.04, w], 0.0); }
    if pots { for k in 0..(w / 0.3) as i32 { let zz = z - w / 2.0 + 0.15 + k as f32 * 0.3; let row = (k % 3) as f32; it.tube("M_Copper", [x, y + 0.52 + row * 0.45, zz], [x, y + 0.72 + row * 0.45, zz], 0.1, 0.08, 10); } }
}

fn stove(it: &mut Item, c: V3) {
    it.wall("M_StoneBlock", [c[0], c[1] + 0.35, c[2]], [0.9, 0.7, 0.7], 0.0);
    it.tube("M_Steel", [c[0], c[1] + 0.7, c[2]], [c[0], c[1] + 2.6, c[2]], 0.07, 0.07, 8);
    it.tube("M_Copper", [c[0] + 0.15, c[1] + 0.7, c[2]], [c[0] + 0.15, c[1] + 0.9, c[2]], 0.12, 0.1, 10);
    it.lamp([c[0], c[1] + 0.5, c[2] + 0.4], 2.0, true);
}

fn altar(it: &mut Item, x: f32, y: f32, z: f32, along_x: bool) {
    let s = if along_x { [1.6, 1.0, 0.45] } else { [0.45, 1.0, 1.6] };
    it.wall("M_RedWood", [x, y + 0.5, z], s, 0.0);
    for k in 0..5 { let o = -0.6 + k as f32 * 0.3; let p = if along_x { [x + o, y + 1.07, z] } else { [x, y + 1.07, z + o] }; it.tube("M_Gold", p, add(p, [0.0, 0.06, 0.0]), 0.05, 0.05, 8); }
    it.lamp([x, y + 1.3, z], 1.0, false);
    let t = if along_x { [x, y + 1.7, z + if z > 0.0 { 0.2 } else { -0.2 }] } else { [x + if x > 0.0 { 0.2 } else { -0.2 }, y + 1.7, z] };
    it.bx("M_X_Cloth_Saffron", t, if along_x { [0.9, 0.9, 0.02] } else { [0.02, 0.9, 0.9] }, 0.0);   // a thangka over it
}

fn bed(it: &mut Item, c: V3, w: f32, l: f32, cover: &str) {
    it.wall("M_Wood", [c[0], c[1] + 0.2, c[2]], [w, 0.4, l], 0.0);
    it.bx(cover, [c[0], c[1] + 0.47, c[2]], [w - 0.06, 0.14, l - 0.06], 0.0);
    it.bx("M_White", [c[0], c[1] + 0.57, c[2] - l / 2.0 + 0.25], [w - 0.2, 0.1, 0.32], 0.0);
}

fn chest(it: &mut Item, c: V3) {
    it.wall("M_BlueWood", [c[0], c[1] + 0.3, c[2]], [0.6, 0.6, 1.0], 0.0);
    it.bx("M_Gold", [c[0] + 0.31, c[1] + 0.4, c[2]], [0.02, 0.12, 0.2], 0.0);
}

fn rug(it: &mut Item, c: V3, w: f32, d: f32, m: &str) { it.bx(m, [c[0], c[1] + 0.01, c[2]], [w, 0.02, d], 0.0); it.bx("M_X_Cloth_Black", [c[0], c[1] + 0.005, c[2]], [w + 0.12, 0.01, d + 0.12], 0.0); }

/// Uses of the original room, kept in place so tea, the altar, the chest and the wheel still work.
fn uses_of(orig: &Value) -> Vec<(String, V3, f32)> {
    orig["uses"].as_array().unwrap().iter().map(|u| (u["kind"].as_str().unwrap().to_string(), [u["at"][0].as_f64().unwrap() as f32, u["at"][1].as_f64().unwrap() as f32, u["at"][2].as_f64().unwrap() as f32], u["r"].as_f64().unwrap() as f32)).collect()
}

/// What makes a Sherpa room lived in: the kitchen rack of copper and brass, the water urn, the tea churn,
/// a cloth hanging, firewood and drying herbs. Placement shifts with the room so no two variants match.
fn dress(it: &mut Item, r: &Room, v: usize, t: &str) {
    let f = r.floor;
    let seed = v * 7 + t.as_bytes()[0] as usize;
    let back = -r.z + 0.12;
    // the pot rack: three shelves along the back wall, each with bowls and plates leaning on it
    let x0 = r.x0 + 0.4 + (seed % 3) as f32 * 0.3;
    let w = (r.x1 - r.x0 - 1.6).min(2.6);
    for k in 0..3 {
        let y = f + 1.0 + k as f32 * 0.42;
        it.bx("M_DarkWood", [x0 + w / 2.0, y, back + 0.14], [w, 0.04, 0.28], 0.0);
        let n = (w / 0.3) as usize;
        for i in 0..n {
            let x = x0 + 0.15 + i as f32 * 0.3;
            let m = if (i + k + seed) % 3 == 0 { "M_Gold" } else { "M_Copper" };
            if (i + k) % 2 == 0 { it.tube(m, [x, y + 0.02, back + 0.14], [x, y + 0.14, back + 0.14], 0.07, 0.12, 12); }     // a bowl
            else { it.tube(m, [x, y + 0.02, back + 0.05], [x, y + 0.3, back + 0.07], 0.13, 0.13, 14); }                      // a plate standing up
        }
    }
    // a big copper water urn with a brass band, a long butter-tea churn and a kettle by the stove side
    let ux = r.x0 + 0.35;
    let uz = if seed % 2 == 0 { 1.6 } else { -1.2 };
    it.tube("M_Copper", [ux, f, uz], [ux, f + 0.55, uz], 0.24, 0.27, 16);
    it.tube("M_Copper", [ux, f + 0.55, uz], [ux, f + 0.7, uz], 0.27, 0.16, 16);
    it.tube("M_Gold", [ux, f + 0.3, uz], [ux, f + 0.36, uz], 0.262, 0.265, 16);
    let cz = uz + if uz > 0.0 { -0.7 } else { 0.7 };
    it.tube("M_Wood", [ux, f, cz], [ux, f + 0.95, cz], 0.09, 0.09, 12);                                 // dongmo
    for y in [0.15f32, 0.5, 0.85] { it.tube("M_Gold", [ux, f + y, cz], [ux, f + y + 0.04, cz], 0.096, 0.096, 12); }
    it.tube("M_DarkWood", [ux, f + 0.95, cz], [ux, f + 1.25, cz], 0.012, 0.012, 5);
    it.tube("M_Steel", [ux + 0.5, f + 0.48, cz], [ux + 0.5, f + 0.68, cz], 0.11, 0.08, 12);              // kettle on a stool
    it.tube("M_Steel", [ux + 0.58, f + 0.6, cz], [ux + 0.72, f + 0.68, cz], 0.015, 0.01, 5);
    it.bx("M_Wood", [ux + 0.5, f + 0.23, cz], [0.32, 0.46, 0.32], 0.0);
    // a cloth wall hanging: brocade border, painted centre, a dowel and cords
    let hz = r.z - 0.08;
    let hx = r.x0 + 0.9 + (seed % 4) as f32 * 0.35;
    let colours = ["M_X_Cloth_Saffron", "M_X_Cloth_Green", "M_X_Cloth_Indigo", "M_X_Cloth_Red"];
    it.bx(colours[seed % 4], [hx, f + 1.75, hz], [0.75, 1.0, 0.02], 0.0);
    it.bx(colours[(seed + 2) % 4], [hx, f + 1.8, hz - 0.012], [0.55, 0.7, 0.01], 0.0);
    it.bx("M_Gold", [hx, f + 1.8, hz - 0.018], [0.18, 0.18, 0.01], 0.0);
    it.tube("M_DarkWood", [hx - 0.45, f + 2.28, hz - 0.02], [hx + 0.45, f + 2.28, hz - 0.02], 0.015, 0.015, 6);
    // a basket of firewood and herbs drying on a cord under the ceiling
    let bx = r.x0 + 0.4;
    let bz = -uz * 0.6;
    it.tube("M_X_Bamboo", [bx, f, bz], [bx, f + 0.45, bz], 0.2, 0.25, 12);
    for i in 0..5 { let a = i as f32 * 1.25; it.tube("M_Wood", [bx + 0.1 * a.cos(), f + 0.2, bz + 0.1 * a.sin()], [bx + 0.14 * a.cos(), f + 0.75, bz + 0.14 * a.sin()], 0.035, 0.03, 6); }
    for i in 0..6 { let x = r.x0 + 0.8 + i as f32 * 0.35; it.tube("M_X_Cloth_Olive", [x, r.top - 0.25, 0.9], [x, r.top - 0.5, 0.9], 0.05, 0.02, 6); }
}

pub fn rooms(out: &mut Out, root: &std::path::Path) {
    let j: Value = serde_json::from_str(&std::fs::read_to_string(root.join("rooms.json")).unwrap()).unwrap();
    let rugs = ["M_X_Cloth_Red", "M_X_Cloth_Indigo", "M_X_Cloth_Maroon", "M_X_Cloth_Green"];
    let walls = ["M_Wood", "M_Plaster", "M_BlueWood"];
    for t in ["A", "B", "C", "L"] {
        let door = j["doors"].as_array().unwrap().iter().find(|d| d["type"] == t).unwrap();
        let g = |k: &str| door[k].as_f64().unwrap() as f32;
        let name = if t == "L" { "Home_L0".to_string() } else { format!("Home_{t}0") };
        let (lo, hi) = crate::data::item_bounds(root, "rooms", &name).unwrap();
        let orig = j["items"].as_array().unwrap().iter().find(|i| i["name"] == name.as_str()).unwrap();
        let r = Room { x0: lo[0] + 0.2, x1: g("x"), z: hi[2] - 0.2, floor: g("y"), top: hi[1] - 0.2, dz: g("z"), dtop: g("top") };
        let seat_x = r.x1 - 0.42;                                         // where the people at home sit (NamcheVillage.People)
        for v in 0..3usize {
            let mut it = Item::new(&format!("Home_{t}_V{v}"));
            let f = r.floor;
            shell(&mut it, &r, walls[v], if v == 1 { "M_Wood" } else { "M_DarkWood" });
            let rugm = rugs[(v + t.len()) % 4];
            // keep a clear walk from the door into the middle of the room
            for (kind, at, rad) in uses_of(orig) {
                it.use_(&kind, at, rad);
                match kind.as_str() {
                    "Tea" => { stove(&mut it, [at[0] - 0.1, f, at[2] + 0.6]); }
                    "Altar" => { altar(&mut it, at[0], f, at[2] + if at[2] > 0.0 { 0.15 } else { -0.15 }, at[2].abs() > r.z - 0.8); }
                    "Chest" => { chest(&mut it, [at[0], f, at[2]]); }
                    "TeaShop" => { it.wall("M_Wood", [at[0], f + 0.5, at[2]], [0.6, 1.0, 2.4], 0.0); it.bx("M_DarkWood", [at[0], f + 1.03, at[2]], [0.7, 0.06, 2.5], 0.0); }
                    _ => {}
                }
            }
            match v {
                0 => {                                                    // the family room: benches along the walls round a low table
                    bench(&mut it, [seat_x, f, 1.1], 0.7, 1.6, 0.0, rugm);
                    bench(&mut it, [(r.x0 + r.x1) / 2.0, f, r.z - 0.4], r.x1 - r.x0 - 2.2, 0.65, 0.0, rugm);
                    table(&mut it, [(r.x0 + r.x1) / 2.0 + 0.3, f, r.z - 1.3], 1.4, 0.6, 0.45, "M_RedWood");
                    shelf(&mut it, r.x0 + 0.2, f, -r.z + 1.2, 1.8, true);
                    rug(&mut it, [(r.x0 + r.x1) / 2.0, f, 0.2], 2.0, 1.6, rugm);
                }
                1 => {                                                    // sleeping room: beds against the back wall, chests, a loom
                    bench(&mut it, [seat_x, f, 1.1], 0.7, 1.6, 0.0, rugm);
                    bed(&mut it, [r.x0 + 0.5, f, -r.z + 1.2], 0.9, 2.0, rugm);
                    bed(&mut it, [r.x0 + 1.5, f, -r.z + 1.2], 0.9, 2.0, rugs[(v + 2) % 4]);
                    it.wall("M_Wood", [r.x0 + 0.6, f + 0.7, 0.8], [0.6, 1.4, 1.4], 0.0);      // a loom with half a carpet on it
                    it.bx(rugs[(v + 1) % 4], [r.x0 + 0.9, f + 0.9, 0.8], [0.02, 0.8, 1.2], 0.0);
                    shelf(&mut it, r.x0 + 0.2, f, r.z - 1.2, 1.2, false);
                }
                _ => {                                                    // the store room: sacks, baskets, potatoes and drying meat
                    bench(&mut it, [seat_x, f, 1.1], 0.7, 1.6, 0.0, rugm);
                    for k in 0..6 { let x = r.x0 + 0.45 + (k % 3) as f32 * 0.55; let z = -r.z + 0.5 + (k / 3) as f32 * 0.6; it.tube("M_Room", [x, f, z], [x, f + 0.6, z], 0.24, 0.2, 10); }
                    for k in 0..4 { let z = -1.5 + k as f32 * 1.0; it.tube("M_Wood", [r.x0 + 0.35, f, z], [r.x0 + 0.35, f + 0.55, z], 0.2, 0.28, 10); }
                    for k in 0..7 { let x = r.x0 + 0.6 + k as f32 * 0.45; it.bx("M_RedWood", [x, r.top - 0.4, 0.0], [0.08, 0.35, 0.05], 0.0); }
                    it.tube("M_DarkWood", [r.x0 + 0.4, r.top - 0.2, 0.0], [r.x1 - 1.0, r.top - 0.2, 0.0], 0.02, 0.02, 5);
                    shelf(&mut it, r.x0 + 0.2, f, r.z - 1.2, 1.6, true);
                    rug(&mut it, [(r.x0 + r.x1) / 2.0, f, 0.0], 1.6, 1.4, rugm);
                }
            }
            dress(&mut it, &r, v, t);
            it.lamp([(r.x0 + r.x1) / 2.0, r.top - 0.4, 0.0], 1.0, false);
            out.push(it);
        }
    }
}
