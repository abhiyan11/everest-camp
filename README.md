# Everest Camp

A Himalayan open-world game for Unity 6 (URP), set on a 16 km map of the Khumbu valley around Namche Bazaar. You can explore on foot, by bike or by 4x4, go into houses and shops, and talk to villagers who speak Nepali. There is a satellite-style map.

## What is in the game

- **Namche village** with houses you can enter, shops, a monastery, a stupa and bridges
- **The wider valley:** 11 hamlets, 40 herders' huts with pens and yak tents, 7 small gompas, 12 ruin sites, kani gates, mani stones, cairns, rest stops and water mills
- **Villagers:** up to 70 people, each with a name, a role, a character and a voice. They follow a daily routine and react to the time, the weather and you. Their lines are in `Namche/Lines.json`.
- **Sky and time:** the sun and moon move as they do over Namche in October. The sky, haze and exposure change with the hour. Hold T to speed up time.
- **Weather:** clear, cloud, mist, rain, storms and snow, with wet ground, puddles and a snowline that moves. Press Y for the next weather.
- **Vehicles:** two bikes, a 4x4 and a pickup, with suspension, gears, grip that depends on the ground, and crashes
- **Sound:** music, voices and sounds are all made by code. The game uses no recordings. Gunshots echo off the valley sides; monks chant at dawn and dusk, the market hums by day, dogs bark at night and yak bells ring on the pastures.
- **Airstrip:** a steep mountain airstrip in the style of Solukhumbu's, with a terminal, tower, hangar and planes that land uphill and take off downhill
- **Roads and alleys:** dirt roads from Namche to the monastery, the airstrip and eight hamlets, and stone alleys between the houses
- **More buildings:** lodges and tea houses with coloured tin roofs, chortens, mani walls, kani gates, prayer-wheel houses, flag poles, market stalls, water taps and porters' rests
- **More people:** young people in street clothes who dance on the square in the evening, trekkers who walk the roads, traders who call out from their stalls, pilots, and more Nepali dress (daura suruwal with the dhaka topi, gunyu cholo, the Sherpa bakhu). Children play tag, and everyone runs for cover at gunfire.
- **Weapons:** a carbine and a submachine gun that fire while you hold the trigger, and a long rifle with a big scope
- **Domestic flights you can ride:** stand at the passenger gate at the airstrip and press E while boarding; the plane taxis, takes off downhill, flies the route and lands uphill. Weather can delay it.
- **Local transport:** yak, dzo and mule trains walk the roads with bells, and a rescue helicopter flies from the Namche helipad to the airstrip and up the valley
- **More weapons:** an AK-pattern rifle, a revolver, and melee weapons: ice axe, hasiya sickle, lathi staff
- **More clothes:** down jackets, Newar haku patasi and the bhadgaule topi
- **Moods and anger:** run into people, hit them or shoot near them and they get angry; most scold you, the tough ones come up and shout
- **A premium opening:** a film-style loading screen with captions about each place and an engraved serif title under सगरमाथा. The start screen fades in slowly, and the menu cards sit over a soft blur.
- **Traditional trails:** flagstone roads with relief, prayer flags strung across them, and mani stones and mani walls beside them
- **A detailed mountain plane:** a high-wing twin turboprop with spinning propellers, a flashing beacon and strobes. The airstrip has prayer flags, porters' loads and fuel drums.
- **Sherpa houses:** add "Traditional House." by Bhuwan Khadka (Sketchfab, CC BY 4.0) to `Namche/Models/Heritage` and it is placed in the hamlets; see `UNITY_GUIDE.md`
- **Special thanks:** @a_bn56, @sugg.aam and @avinesh_7371

## Folders

- `Namche/`: copy it into a Unity project's `Assets` folder, then follow `UNITY_GUIDE.md`. The guide covers building the map, the controls, the settings and the credits.
- `Tools/namche-gen/`: a Rust tool that makes the airstrip, roads, alleys, new buildings, room layouts, clothes, guns and their sounds from the map data. Run `cargo run --release` in that folder; it writes `Namche/Data~/extra.json`, `extra.bin`, `places.json` and new sounds in `Namche/Audio`. Then build the map again in Unity.
- `MapScripts/`: the Python and Blender scripts that made the terrain, models, landmarks and map. `run_pipeline.sh` rebuilds the map in a work folder. `25_merge_check.py` then merges the result into `Namche/`. See the top of each script for what it needs.

## Download

The Windows game is attached to the [Releases](https://github.com/abhiyan11/everest-camp/releases).
