// Second content pass: more weapons, everyday and cultural clothes, pack animals and a rescue helicopter.
use crate::mesh::{Item, Out};

pub fn weapons(out: &mut Out) {
    let mut g = Item::new("Gun_ak");                                     // AK-pattern rifle: wooden furniture, gas tube, deep curved magazine
    g.bx("M_GunMetal", [0.0, 0.04, 0.12], [0.045, 0.07, 0.34], 0.0);
    g.tube("M_DarkWood", [0.0, 0.045, 0.3], [0.0, 0.045, 0.52], 0.024, 0.024, 8); // handguard
    g.tube("M_GunMetal", [0.0, 0.075, 0.3], [0.0, 0.075, 0.55], 0.009, 0.009, 6);  // gas tube
    g.tube("M_GunMetal", [0.0, 0.045, 0.52], [0.0, 0.045, 0.8], 0.01, 0.01, 8);
    g.tube("M_GunMetal", [0.0, 0.045, 0.78], [0.0, 0.045, 0.83], 0.014, 0.013, 8);
    g.bx("M_GunMetal", [0.0, 0.09, 0.74], [0.008, 0.04, 0.01], 0.0);                 // front sight
    for (i, z) in [0.2f32, 0.25, 0.3].iter().enumerate() {                              // the magazine sweeps forward in three steps
        g.bx("M_GunMetal", [0.0, -0.04 - i as f32 * 0.07, *z], [0.028, 0.08, 0.055], 0.0);
    }
    g.bx("M_DarkWood", [0.0, -0.05, 0.0], [0.03, 0.1, 0.04], 0.0);
    g.bx("M_DarkWood", [0.0, 0.02, -0.2], [0.04, 0.07, 0.3], 0.0);
    g.bx("M_DarkWood", [0.0, -0.01, -0.34], [0.042, 0.12, 0.03], 0.0);
    out.push(g);
    let mut g = Item::new("Gun_rev");                                    // six-shot revolver
    g.tube("M_Steel", [0.0, 0.06, 0.04], [0.0, 0.06, 0.2], 0.009, 0.009, 8);
    g.tube("M_Steel", [0.0, 0.05, 0.0], [0.0, 0.05, 0.05], 0.022, 0.022, 10);       // cylinder
    g.bx("M_Steel", [0.0, 0.045, -0.01], [0.02, 0.04, 0.06], 0.0);
    g.bx("M_DarkWood", [0.0, -0.03, -0.03], [0.026, 0.09, 0.035], 15.0);
    g.bx("M_Steel", [0.0, 0.08, -0.03], [0.006, 0.02, 0.012], 0.0);                  // hammer
    out.push(g);
    let mut g = Item::new("Gun_axe");                                    // climber's ice axe: shaft, pick and adze
    g.tube("M_X_Cloth_Indigo", [0.0, 0.0, -0.08], [0.0, 0.0, 0.52], 0.014, 0.012, 8);
    g.bx("M_Steel", [0.0, 0.07, 0.52], [0.012, 0.16, 0.03], 0.0);
    g.bx("M_Steel", [0.0, -0.06, 0.54], [0.04, 0.12, 0.012], 0.0);
    g.tube("M_Steel", [0.0, 0.0, -0.08], [0.0, 0.0, -0.13], 0.012, 0.002, 6);       // spike
    out.push(g);
    let mut g = Item::new("Gun_hasiya");                                 // hasiya: the curved sickle used for grass and fodder
    g.tube("M_Wood", [0.0, 0.0, -0.05], [0.0, 0.0, 0.1], 0.014, 0.013, 8);
    let mut prev = [0.0f32, 0.0, 0.1];
    for i in 1..=8 {
        let a = i as f32 / 8.0 * 2.6;
        let p = [0.0, 0.11 * a.sin(), 0.1 + 0.11 * (1.0 - a.cos()) + 0.05 * a];
        g.tube("M_Steel", prev, p, 0.004, 0.004, 4);
        g.bx("M_Steel", [0.0, (prev[1] + p[1]) / 2.0, (prev[2] + p[2]) / 2.0], [0.003, 0.02, 0.03], 0.0);
        prev = p;
    }
    out.push(g);
    let mut g = Item::new("Gun_lathi");                                  // lathi: a long bamboo staff with knuckles
    g.tube("M_X_Bamboo", [0.0, 0.0, -0.4], [0.0, 0.0, 1.0], 0.016, 0.015, 8);
    for z in [-0.2f32, 0.1, 0.4, 0.7] { g.tube("M_X_Bamboo", [0.0, 0.0, z], [0.0, 0.0, z + 0.02], 0.019, 0.019, 8); }
    out.push(g);
}

pub fn clothes(out: &mut Out) {
    for (c, m) in [("Red", "M_X_Cloth_Red"), ("Blue", "M_X_Cloth_Blue"), ("Yellow", "M_X_Cloth_Yellow"), ("Black", "M_X_Cloth_Black")] {
        let mut it = Item::new(&format!("Wear_Down{c}"));               // quilted down jacket, the everyday coat of the Khumbu
        for i in 0..6 {
            let y = 0.86 + i as f32 * 0.1;
            it.tube(m, [0.0, y, 0.0], [0.0, y + 0.1, 0.0], 0.285 - i as f32 * 0.008, 0.29 - i as f32 * 0.008, 16);
        }
        it.tube(m, [0.0, 1.46, 0.0], [0.0, 1.56, 0.0], 0.13, 0.12, 12);               // high collar
        it.tube("M_X_Polymer", [0.0, 0.88, 0.29], [0.0, 1.5, 0.21], 0.006, 0.006, 4);   // zip
        out.push(it);
    }
    let mut it = Item::new("Wear_Haku");                                  // Newar haku patasi: black sari with a red border
    it.tube("M_X_Cloth_Black", [0.0, 0.08, 0.0], [0.0, 1.0, 0.0], 0.32, 0.24, 18);
    it.tube("M_X_Cloth_Red", [0.0, 0.06, 0.0], [0.0, 0.14, 0.0], 0.325, 0.315, 18);
    it.tube("M_X_Cloth_Red", [0.0, 0.92, 0.0], [0.0, 1.02, 0.0], 0.25, 0.245, 18);
    it.tube("M_X_Cloth_White", [0.0, 1.02, 0.0], [0.0, 1.38, 0.0], 0.24, 0.2, 18);  // blouse
    out.push(it);
    let mut it = Item::new("Hat_Bhadgaule");                              // plain black bhadgaule topi
    it.tube("M_X_Cloth_Black", [0.0, 1.8, 0.0], [0.0, 1.91, -0.01], 0.1, 0.085, 14);
    out.push(it);
}

// Pack animals: +Z forward, hooves at y = 0. Legs are separate tubes so the walker can swing the whole body.
fn animal(name: &str, hide: &str, belly: &str, len: f32, h: f32, horns: bool, load: &str) -> Item {
    let mut a = Item::new(name);
    let hl = len / 2.0;
    a.blob(hide, [0.0, h, 0.0], [0.28 * h, 0.3 * h, hl], -1.0, 1.0, 14);
    a.blob(hide, [0.0, h * 1.05, hl + 0.18], [0.16 * h, 0.18 * h, 0.24], -1.0, 1.0, 10);  // head
    a.blob(belly, [0.0, h * 0.72, 0.0], [0.25 * h, 0.12 * h, hl * 0.8], -1.0, 1.0, 10);   // long belly fringe
    for (x, z) in [(-0.16f32, hl * 0.7), (0.16, hl * 0.7), (-0.16, -hl * 0.7), (0.16, -hl * 0.7)] {
        a.tube(hide, [x * h, h * 0.75, z], [x * h, 0.0, z], 0.06, 0.045, 6);
    }
    a.tube(hide, [0.0, h, -hl], [0.0, h * 0.55, -hl - 0.15], 0.04, 0.06, 6);            // tail
    if horns {
        for s in [-1.0f32, 1.0] { a.tube("M_White", [0.08 * s, h * 1.2, hl + 0.1], [0.22 * s, h * 1.38, hl + 0.16], 0.03, 0.008, 6); }
    }
    a.bx("M_X_Cloth_Red", [0.0, h * 1.28, 0.0], [0.55 * h, 0.06, 0.5], 0.0);           // saddle blanket
    for s in [-1.0f32, 1.0] { a.bx(load, [0.32 * h * s, h * 1.05, 0.0], [0.22, 0.4, 0.55], 0.0); }
    a.tube("M_Gold", [0.0, h * 0.95, hl + 0.05], [0.0, h * 0.82, hl + 0.07], 0.035, 0.05, 8); // bell
    a
}

pub fn animals(out: &mut Out) {
    out.push(animal("Ani_Yak", "M_X_Cloth_YakBlack", "M_X_Cloth_YakBlack", 1.9, 1.05, true, "M_X_Cloth_Saffron"));
    out.push(animal("Ani_Dzo", "M_X_Cloth_Brown", "M_X_Cloth_White", 1.8, 1.0, true, "M_X_Cloth_Indigo"));
    out.push(animal("Ani_Mule", "M_X_Cloth_Brown", "M_X_Cloth_Brown", 1.6, 1.05, false, "M_X_Cloth_Olive"));
}

pub fn heli(out: &mut Out) {
    let mut h = Item::new("Veh_Heli");                                    // a light rescue and supply helicopter, nose to +Z
    h.blob("M_X_Paint_Red", [0.0, 1.25, 0.3], [0.85, 0.85, 1.6], -1.0, 1.0, 16);
    h.blob("M_Glass", [0.0, 1.4, 1.35], [0.7, 0.6, 0.6], -0.2, 1.0, 12);
    h.tube("M_X_Paint_Red", [0.0, 1.45, -1.1], [0.0, 1.6, -4.6], 0.32, 0.12, 10);   // tail boom
    h.bx("M_White", [0.0, 1.25, 0.3], [1.72, 0.18, 2.6], 0.0);                        // white band
    h.bx("M_X_Paint_Red", [0.0, 2.0, -4.6], [0.08, 0.9, 0.5], 0.0);                   // fin
    for s in [-1.0f32, 1.0] { h.tube("M_Steel", [0.75 * s, 0.1, -1.0], [0.75 * s, 0.1, 1.6], 0.04, 0.04, 6); } // skids
    for s in [-1.0f32, 1.0] { for z in [-0.6f32, 1.0] { h.tube("M_Steel", [0.75 * s, 0.1, z], [0.45 * s, 0.6, z], 0.03, 0.03, 6); } }
    h.tube("M_GunMetal", [0.0, 2.05, 0.2], [0.0, 2.3, 0.2], 0.08, 0.08, 8);          // mast
    out.push(h);
    let mut r = Item::new("Veh_HeliRotor");                               // main rotor, spun around its own Y by the flyer
    for yaw in [0.0f32, 90.0] { r.bx("M_X_Polymer", [0.0, 0.0, 0.0], [10.0, 0.03, 0.28], yaw); }
    out.push(r);
    let mut t = Item::new("Veh_HeliTail");                                // tail rotor, spun around its own X
    t.bx("M_X_Polymer", [0.0, 0.0, 0.0], [0.03, 1.4, 0.15], 0.0);
    t.bx("M_X_Polymer", [0.0, 0.0, 0.0], [0.03, 0.15, 1.4], 0.0);
    out.push(t);
    let mut p = Item::new("Air_Helipad");                                 // concrete pad with a painted H
    p.bx("M_X_Paving", [0.0, 0.05, 0.0], [14.0, 0.1, 14.0], 0.0);
    p.bx("M_White", [-1.6, 0.105, 0.0], [0.6, 0.01, 4.0], 0.0);
    p.bx("M_White", [1.6, 0.105, 0.0], [0.6, 0.01, 4.0], 0.0);
    p.bx("M_White", [0.0, 0.105, 0.0], [3.2, 0.01, 0.6], 0.0);
    out.push(p);
}
