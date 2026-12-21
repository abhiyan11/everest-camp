//! namche-gen: makes the new content for Everest Camp from the map data in Namche/Data~.
//!   cargo run --release              everything: extra.json/.bin, places.json and the new sounds
//!   cargo run --release -- probe     sizes of existing items and terrain heights at known places
//! An optional second argument is the Data~ folder (default ../../Namche/Data~).
mod audio;
mod content;
mod data;
mod mesh;
mod more;
mod sculpt;
mod probe;
mod scenic;
mod world;

fn main() {
    let root = std::path::PathBuf::from(std::env::args().nth(2).unwrap_or("../../Namche/Data~".into()));
    let t = std::time::Instant::now();
    let d = data::Data::load(&root);
    if std::env::args().nth(1).as_deref() == Some("probe") { probe::run(&d); return; }
    let mut out = mesh::Out::default();
    content::clothes(&mut out);
    content::guns(&mut out);
    println!("{} buildings modelled in Sculta", sculpt::load(&mut out, std::path::Path::new("models/obj")));
    content::buildings(&mut out);
    content::airport(&mut out);
    content::rooms(&mut out, &root);
    more::weapons(&mut out);
    more::clothes(&mut out);
    more::animals(&mut out);
    more::heli(&mut out);
    let mut w = world::World::new(&d);
    let air = w.airstrip(&mut out);
    w.roads(&mut out, air);
    w.alleys(&mut out);
    w.buildings();
    w.helipad();
    w.scenery(&mut out);
    w.flush(&mut out);
    w.save();
    out.save(&root, "extra");
    audio::make(&root.join("../Audio"));
    println!("done in {:.1} s", t.elapsed().as_secs_f32());
}
