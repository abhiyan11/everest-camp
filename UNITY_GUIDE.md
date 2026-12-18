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

The finished scene is saved as `Assets/Namche/Namche.unity`. Use **Namche > Go to** to jump to the village, monastery, shrine, river, meadow or lake.

The light version has 15% of the trees, rocks and plants. The village and terrain are complete in both.

## Play

Open `Assets/Namche/Loading.unity` and press **Play** to start with the loading screen and the menu. To skip them, open `Assets/Namche/Namche.unity` instead.

| | On foot | In a vehicle |
|---|---|---|
| W A S D or arrows | Walk | Gas, brake and steer. Once stopped, press S again to go backwards |
| Mouse | Look around | Look around |
| Shift | Run (uses stamina) | |
| Space | Jump | Handbrake, for sliding |
| E | Get on or in when close | Slow: get out. Fast: jump out while it rolls on, which costs health |
| F | | Headlights |
| B | | Horn (cars) |
| R | | Repair and put upright |
| M | Big map | Big map |
| 1 to 6 | Travel to a place | Travel with your vehicle |
| G | Change quality | Change quality |
| H | Show or hide the keys | Show or hide the keys |
| Esc | Pause menu | Pause menu |

A gamepad also works: left stick to move, right stick to look, triggers for gas and brake, Y to get on or off.

**Change the game's name:** it is called **Everest Camp**. To change it, edit `GameName` at the top of `Assets/Namche/Editor/NamchePlayable.cs`, then build the map and the game again.

**Make a game you can share:** choose **Namche > Make a Windows game (.exe)**. The first time takes a while.

## Speed and quality

The game picks a quality level for your graphics card, then keeps adjusting the detail and sharpness to stay near your FPS limit (30, 60, 90 or 120, in **Settings**). To choose a level yourself, open **Settings** in the menu or press **G** while playing. To change the goal, set **Target Fps** on the **Game** object in the scene.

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
- Cloud shadows, birds, wind in leaves and flags, and clear water with foam at the shore

## Change the feel

- **Vehicles:** select **Crossfire bike**, **VR trail bike**, **Hill 4x4** or **Hill pickup** and change Power, Max Pull, Brake Force, Grip or Corner.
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
