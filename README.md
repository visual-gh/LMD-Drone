# LMD Drone

Fly an FPV drone in Lonely Mountains: Downhill. A [MelonLoader](https://github.com/LavaGang/MelonLoader) mod.

Stop anywhere on the trail and launch your drone in the sky, then see the world live from its camera.

**Simple** holds its height and stops when you let go.  
**Advanced** is a simulated FPV quad in rate mode.

[Controls](#controls) · [Flying](#flying) · [Install](#install) · [Settings](#settings) · [Notes](#notes)

<br>

Watch the demo on [YouTube](https://youtu.be/VEN03Tf54Uk)

[![Watch the demo on YouTube](docs/island.png)](https://youtu.be/VEN03Tf54Uk)

<table>
<tr>
<td width="50%"><img src="docs/alps.png" alt="Above a river in the canyon"></td>
<td width="50%"><img src="docs/canyon.png" alt="Above the island, with the sea beyond"></td>
</tr>
</table>

Drone is one of the LMD mods: [LMD Reloaded](https://github.com/visual-gh/LMD-Reloaded) installs them all and keeps them up to date.

<br>

## Controls

The drone is only available when the bike is stopped on the ground, and during a break at a resting place.

| Gamepad | Keyboard | |
|:---|:---|:---|
| Y (X in a break) | X | Launch |
| B | Backspace | Back to the bike |
| X | Tab | Switch between Simple and Advanced |
| D-pad ↑ ↓ | R / F | Camera tilt: tap for a 5° step, hold to keep stepping. It's the mode's setting, saved: the next flight starts there |
| Select | Delete | Camera tilt to its default, and again to get yours back |

| Simple | Normal | Alternate | Keyboard |
|:---|:---|:---|:---|
| Climb, descend | Left stick ↑ ↓ | Right stick ↑ ↓ | Space / Left Shift |
| Turn | Left stick ← → | Right stick ← → | Q / E |
| Fly | Right stick | Left stick | W A S D |
| Faster | RT | RT | C |
| Slow, soft turns | LT | LT | V |

| Advanced | Normal | Alternate | Keyboard |
|:---|:---|:---|:---|
| Throttle | Left stick ↑ ↓ | Right stick ↑ ↓ | Space / Left Shift |
| Yaw | Left stick ← → | Right stick ← → | Q / E |
| Pitch | Right stick ↑ ↓ | Left stick ↑ ↓ | W / S |
| Roll | Right stick ← → | Left stick ← → | A / D |

L2 and R2 do nothing in Advanced, as on a real quad. To land, hold the throttle all the way down on the ground: the motors stop, and push it above centre to take off again. A quad left on its back on the ground rights itself after a moment.

Gamepads are read through XInput: Xbox pads, or others through Steam Input.

<br>

## Flying

**Simple** can't crash: it slides along what it touches.

**Advanced** tops out around 125 km/h. A hit at over 8 m/s ends the flight and puts you back at the bike, and softer hits bounce it off. Switching to Simple levels it.

The whole mountain is open. Near the edge of the map the picture breaks up with static and the drone is pushed back.

The bike can't be touched while you fly, and flying doesn't start the clock. If the clock is already running, it keeps running.

<br>

## Install

**The easy way:** [LMD Reloaded](https://github.com/visual-gh/LMD-Reloaded/releases/latest) sets up MelonLoader and every LMD mod in one go, on Windows, Linux and Steam Deck. Run it again to update.

**By hand,** on Windows:

1. Open the game folder: in Steam, right-click the game → Manage → Browse local files.
2. Download `MelonLoader.x64.zip` (0.7) from [MelonLoader's releases](https://github.com/LavaGang/MelonLoader/releases) and extract it there. Take the zip, not the installer: the installer can pick the wrong build for this game.
3. Download `LMD-Drone.dll` from this mod's [releases page](https://github.com/visual-gh/LMD-Drone/releases/latest) and put it in the `Mods` folder there (make the folder if there isn't one yet). If an older `LMDDrone.dll` is there, delete it.
4. Start the game. The first start takes a few minutes while MelonLoader sets itself up.

MelonLoader runs on .NET 6. If the mods don't load, install the [.NET 6 Runtime](https://dotnet.microsoft.com/download/dotnet/6.0) (x64). To remove the mod, delete `Mods\LMD-Drone.dll`: your settings stay in `UserData`.

Then stop on a trail and press Y.

<br>

## Settings

Settings are in `UserData\LMDDrone.cfg`, where each one is explained. F11 reloads the file while playing.

| Setting | Default | |
|:---|:---|:---|
| `StickLayout` | Normal | Normal: left stick climbs and turns, right stick flies. Alternate: the other way round |
| `AltitudeFrom` | Camp | What the readout's height is measured from: the mountain's finish camp, or the bike |
| `FlightMode` | Simple | Simple or Advanced |
| `Volume` | 0.5 | Of the motors, 0 to 1 |
| `SimpleTilt` | -35 | Simple's camera tilt, like a gimbal: -90 (straight down) to 30 |
| `AdvancedUptilt` | 35 | Advanced's camera uptilt above the nose, 0 to 60 (FPV freestyle 30-45, racing 45-60) |
| `Osd` | on | The readout and hints (settings only) |

<br>

## Notes

- Grass, flowers and bushes don't stop it. Trees and rocks do.
- It casts a shadow if the game's shadows are on.
- With LMD VR, you fly it in the headset.
- The model and the motor sound are made by the mod: the game has none.

<br>

## If something's wrong

- The log is `MelonLoader\Latest.log`, and this mod's lines start with `[LMD_Drone]`. Attach them to an [issue](https://github.com/visual-gh/LMD-Drone/issues).
- If the game hangs when you quit, add `--quitfix` to its launch options in Steam.

<br>

## For mod authors

`LMDDrone.Mod` has three static properties other mods can read, by reference or reflection:

- `Flying`: the drone is out, from launch until it's back on the bike.
- `Position` and `Rotation`: where the drone is in the world while it's out.

<br>

## Building

You need the game with MelonLoader (started once) and a .NET SDK 6 or newer. `.\build.ps1` builds the mod and puts `LMD-Drone.dll` in `dist\`. Add `-Install` to copy it into the game's `Mods` folder too.

<br>

## Credits

- **Megagon Industries** for Lonely Mountains: Downhill.
- **LavaGang** for [MelonLoader](https://github.com/LavaGang/MelonLoader).

<br>

## License

MIT, see [LICENSE](LICENSE). Not affiliated with Megagon Industries.
