// Prints bounds of existing items and checks terrain height mapping. Run: cargo run --release -- probe
use crate::data::*;
pub fn run(d: &Data) {
    for (file, names) in [("village", vec!["Wear_Tunic", "Wear_Chuba", "Hat_Topi", "Wear_Shawl", "Wear_Doko"]),
                          ("rooms", vec!["Gun_rifle", "Gun_pistol", "Gun_shotgun", "Home_A0", "Home_B0", "Home_C0", "Home_L0", "Shop_Cloth"])] {
        for n in names { if let Some(b) = item_bounds(&d.root, file, n) { println!("{file}/{n}: min {:?} max {:?}", b.0, b.1); } }
    }
    for (x, z) in [(-196.0, -190.0), (40.0, -395.0), (1865.0, 92.0)] { println!("h({x},{z}) = {:.1}", d.height(x, z)); }
}
