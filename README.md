# Everest Camp

A Himalayan open-world game for Unity 6 (URP), set on a 16 km map of the Khumbu valley around Namche Bazaar. You can explore on foot, by bike or by 4x4, go into houses and shops, and talk to villagers who speak Nepali. There is a satellite-style map.

## What is in the game

- **Namche village** with houses you can enter, shops, a monastery, a stupa and bridges
- **The wider valley:** 11 hamlets, 40 herders' huts with pens and yak tents, 7 small gompas, 12 ruin sites, kani gates, mani stones, cairns, rest stops and water mills
- **Villagers:** up to 70 people, each with a name, a role, a character and a voice. They follow a daily routine and react to the time, the weather and you. Their lines are in `Namche/Lines.json`.
- **Sky and time:** the sun and moon move as they do over Namche in October. The sky, haze and exposure change with the hour. Hold T to speed up time.
- **Weather:** clear, cloud, mist, rain, storms and snow, with wet ground, puddles and a snowline that moves. Press Y for the next weather.
- **Vehicles:** two bikes, a 4x4 and a pickup, with suspension, gears, grip that depends on the ground, and crashes
- **Sound:** music, voices and sounds are all made by code. The game uses no recordings.

## Folders

- `Namche/`: copy it into a Unity project's `Assets` folder, then follow `UNITY_GUIDE.md`. The guide covers building the map, the controls, the settings and the credits.
- `MapScripts/`: the Python and Blender scripts that made the terrain, models, landmarks and map. `run_pipeline.sh` rebuilds the map in a work folder. `25_merge_check.py` then merges the result into `Namche/`. See the top of each script for what it needs.

## Download

The Windows game is attached to the [Releases](https://github.com/abhiyan11/everest-camp/releases).
