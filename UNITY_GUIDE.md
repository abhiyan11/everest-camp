# Namche map: Unity guide

The map is 16.26 x 16.26 km, centred on Namche Bazaar. One menu item builds the whole scene.

> Built and checked in Unity 6000.7 (URP). If something goes wrong, copy the lines starting with `[Namche]` from the Console and send them to Claude.

## What you need

- Unity 6 or Unity 2022.3 LTS
- A project made from the **Universal 3D** template (URP). The Built-in and HDRP pipelines will not work with this script.
- For the full map: a graphics card with 8 GB of memory and 32 GB of RAM. For smaller PCs, use the light version.
- About 10 GB of free disk space for Unity's own import files

## Build the map

1. Make a new **Universal 3D** project with a short path, such as `C:\NamcheGame`. Then close Unity.
2. In **Windows Explorer**, copy the `Namche` folder into the project's `Assets` folder, so you have `Assets\Namche`.
   Do not drag it into the Unity window: Unity skips the hidden `Data~` folder that holds the terrain.
3. Open the project and wait for the import to finish. The first import takes a while.
   If Unity offers to fix normal maps, accept.
4. In the top menu, choose **Namche > Build the map (light, for small PCs)** to test first.
5. If that runs well, choose **Namche > Build the map (full)**. It replaces the light version.

The finished scene is saved as `Assets/Namche/Namche.unity`. Use **Namche > Go to** to jump to the village, monastery, shrine, river, meadow, lake or airstrip.

The airstrip, roads, alleys, new buildings, room layouts, clothes and guns come from `Tools/namche-gen` (Rust). Their files are already in `Data~`; to make them again after changing the tool, run `cargo run --release` in `Tools/namche-gen`, copy the new `Data~` and `Audio` files into the project, and build the map again. Without them the map still builds, with a warning in the Console.

The light version has 15% of the trees, rocks and plants. The village and terrain are complete in both.

### Add the Sherpa house from Sketchfab (optional)

The hamlets can hold a detailed traditional house: ["Traditional House."](https://sketchfab.com/3d-models/traditional-house-f931772d7d924faaa7ac41e7c95539c8) by Bhuwan Khadka, licensed CC BY 4.0. It is not in this repository: Sketchfab asks you to sign in to download it.

1. Sign in on Sketchfab and download the model. The download includes the original Blender file.
2. Open it in Blender and choose **File > Export > FBX**. Set **Path Mode** to **Copy** and turn on the box next to it (**Embed Textures**).
3. Save the FBX into `Assets/Namche/Models/Heritage/` (make the folder). If you have the **glTFast** package installed, the `.glb` download works too.
4. Build the map again. Up to six houses are placed in the hamlets, each about 11 m across on a stone plinth, facing down the slope, with prayer flags from the roof. Unity 6.2 and later also makes lighter copies of the mesh for the distance.

The credit appears in the menu under **Instagram** whenever the houses are in the map. Keep it there if you share the game: the licence requires it.

The plane on Sketchfab named "NEPAL AIRPLANE" has no licence and cannot be downloaded, so the game cannot use it. The airstrip has its own plane instead, described below.

## Play

Open `Assets/Namche/Loading.unity` and press **Play** to start with the loading screen and the menu. To skip them, open `Assets/Namche/Namche.unity` instead.

| | On foot | In a vehicle |
|---|---|---|
| W A S D or arrows | Walk | Gas, brake and steer. Once stopped, press S again to go backwards |
| Mouse | Look around | Look around |
| Shift | Run (uses stamina) | Bike: lean back (full throttle in first gear lifts the front wheel) |
| Ctrl | | Bike: lean forward (with a hard front brake: stoppie) |
| Space | Jump | Handbrake, for sliding |
| E | Get on or in when close | Slow: get out. Fast: jump out while it rolls on, which costs health |
| F | | Headlights |
| B | | Horn (cars) |
| R | | Repair and put upright |
| M | Big map | Big map |
| 1 to 6 | Travel to a place | Travel with your vehicle |
| T (hold) | Time runs 40 times faster | Time runs 40 times faster |
| Y | Next weather | Next weather |
| G | Change quality | Change quality |
| H | Show or hide the keys | Show or hide the keys |
| Esc | Pause menu | Pause menu |
| X | Next weapon | |
| Left mouse (hold) | Shoot; the carbine and the submachine gun keep firing while held | |
| Right mouse | Aim; the rifles look through the scope | |

A gamepad also works: left stick to move, right stick to look, triggers for gas and brake, Y to get on or off.

**Change the game's name:** it is called **Everest Camp**. To change it, edit `GameName` at the top of `Assets/Namche/Editor/NamchePlayable.cs`, then build the map and the game again.

**Make a game you can share:** choose **Namche > Make a Windows game (.exe)**. The first time takes a while.

## Speed and quality

The game picks a quality level for your graphics card, then keeps adjusting the detail and sharpness to stay near your FPS limit (30, 60, 90 or 120, in **Settings**). To choose a level yourself, open **Settings** in the menu or press **G** while playing. To change the goal, set **Target Fps** on the **Game** object in the scene.

## Time, weather and light

- **Day and night:** one full day takes 12 real minutes; change it in **Settings > Day length** (6 to 96 minutes). The sun and moon follow Namche's real latitude in mid October. The clock and the weather show next to the altitude.
- **Weather:** clear, cloudy, overcast, mist, rain, storms and snow follow each other every few minutes. Rain turns to snow above 4,000 m, the ground gets wet and dark with puddles on the paths, snowfall brings the snowline down the valley, and storms bring lightning and thunder. **Settings > Weather > Always clear** stops it.
- **Light:** the sky, haze, light from the sky, reflections and camera exposure change with the hour and the weather. Windows glow after dark; turn on your headlight with F.
- To tune: select **Sky and time** (hour, day length, latitude, sky light brightness) or **Weather** (how long each weather lasts, snowline).

## Villagers

About 40 people live in and around Namche and up to 30 more at the far huts, gompas and hamlets. Each has a name, a role (farmer, porter, monk, elder, child, guide, shepherd...), a character and a voice of their own. They follow a day: prayers around the stupa or the monastery at dawn, fields and loads by day, meeting friends on the square in the evening, home at night and when it rains. Walk up and press E to talk: what they say depends on the hour, the weather, what they are doing and how often you came by. They greet you in passing, chat with each other, and jump aside from a fast bike. Their lines are in `Assets/Namche/Lines.json`; add your own there.

## Where things are

Units are metres. X is east, Z is north, and Y is real altitude minus 3000 m.

| Place | X | Y | Z |
|---|---|---|---|
| Village square and stupa | -196 | 467 | -190 |
| Monastery | 40 | 552 | -395 |
| Lake camp | 1865 | 44 | 92 |
| Flower meadow | -285 | 817 | 818 |
| Autumn river | 2936 | 235 | 2306 |
| Ridge shrine | 5070 | 873 | 3100 |

## What works already

- Start screen, picture menu over live views of the map, pause menu, settings, controls and your Instagram page
- Health: falls, crashes and jumping out of a moving vehicle hurt; it comes back slowly. At zero you wake up at the nearest place
- Grass bends away from people and wheels and rises again; young trees lean over instead of stopping a car
- Music and sounds: menu, footsteps for each kind of ground, breathing, wind, river, birds, bells, engines, tyres, doors and crashes
- Mini map with places and vehicles, big map, stamina, altitude and a speed dial
- Climber: walking, running, jumping, swimming and falling, with feet that follow the ground
- Bikes: suspension, tyre grip, leaning, a foot down when stopped, jumps and crashes that throw the rider
- 4x4 and pickup: four-wheel drive, suspension, body roll, opening door, lights, horn and damage
- Crates, barrels and ramps at the Flower meadow
- Out in the valleys: 11 hamlets with fields, 40 herders' huts (kharkas) with pens and yak-hair tents, 7 small gompas, 12 ruin sites (houses, a gompa, a watchtower, chortens), kani gates, mani stones, cairns, porters' rest stops and water mills, all marked on the big map
- Cloud shadows, birds, wind in leaves and flags, and clear water with foam at the shore
- A film-style loading screen: the valley's paintings drift between black bars with film grain. The name, with सगरमाथा above it, rises out of the dark and settles at the top. Each picture gets a caption about the place, and the special thanks sit in the lower bar.
- A slower start screen: the name fades in over the flight in an engraved serif, with gold rules and a low note. The film behind the menu cards is softly blurred.
- Traditional trails: the roads are laid flagstone with real relief, not a flat colour. Prayer flags (blue, white, red, green, yellow) are strung across them between wooden poles, and mani stone piles and mani walls stand beside them, so you keep the stones on your right as you climb.
- The mountain airstrip: a detailed high-wing twin turboprop in red, white and blue, with a white peak on its tail. Its propellers spin up and blur when the engines start, and the beacon and wingtip strobes flash while it moves. Prayer flags run from the tower to the terminal and the hangar, porters' bags and doko baskets wait at the gate, and fuel drums stand by the hangar.
- A soft glare and faint ghosts round the sun, hidden by mountains and cloud

## Change the feel

- **Vehicles:** select **Crossfire bike**, **VR trail bike**, **Hill 4x4** or **Hill pickup** and change Power, Max Pull, Brake Force, Grip or Corner.
- **Bikes** now lean into turns and steer from the lean, with tyres that slide progressively, grip that depends on the ground (rock and paths grip best, then grass, forest, scree, and snow least, all less when wet), five gears and engine braking. On the bike, **Corner** is the sideways pull at full lean (9.8 = 45 degrees), **Max Pull** is the pull in first gear and **Brake Force** is the front brake; the back brake gets 45% of it. Finer settings (lean rates, tyre curves, landing hardness) are on the bike under Handling, Tyres, Engine and Air.
- **Names of the vehicles:** edit `NameCar`, `NamePickup`, `NameBike` and `NameBike2` at the top of `Assets/Namche/Editor/NamchePremium.cs`, then build the map again.
- **Climber:** select **Player** and change Walk Speed, Run Speed or Jump Height.
- Building the map again resets these, so write down values you like.

## Finish by hand

- **Climbing animations:** the ice axe is only carried. There is no wall climbing or rope yet.
- **More grass:** grass and flowers are only placed around the key places.
- **Far from the centre:** small shaking can appear several kilometres out.

## Credits and licences

- Elevation: SRTM data (NASA/USGS, public domain) from the AWS Terrain Tiles open data set. Credit for these tiles: <https://github.com/tilezen/joerd/blob/master/docs/attribution.md>
- Plants, rocks, textures and sky: [Poly Haven](https://polyhaven.com), CC0 (free for commercial use, credit not required)
- Climber: made in your own "Everest mountaineer" project. The body is based on Blender Studio's Human Base Meshes bundle v1.4.1.
- Vehicles: modelled for this project. The Crossfire, Scorpio and VR names belong to their owners, so get permission or change the names and the bikes' lettering before you sell the game.
- Music and sounds: made for this project by code, with no recordings from anyone else
- Village, monastery, shrine, bridges, terrain detail and layout: made for this project
- Sherpa house, when you add it: ["Traditional House."](https://sketchfab.com/3d-models/traditional-house-f931772d7d924faaa7ac41e7c95539c8) by [Bhuwan Khadka](https://sketchfab.com/bkhadka2011), [CC BY 4.0](http://creativecommons.org/licenses/by/4.0/). Scaled, placed on a stone plinth and given prayer flags for this map.
- The plane, prayer flags, mani stones and airstrip props: made for this project by code. The airline colours are not any real airline's.
- Special thanks: @a_bn56, @sugg.aam and @avinesh_7371 on Instagram
