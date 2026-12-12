# Garage Doorway

Garage Doorway 1.4.0 by **susy_baka** adds a working door between the parents’ garage and Pantry in **My Summer Car** and **My Winter Car**. It uses the game’s normal door interaction, swing and sounds. The door blocks the passage when shut, and its wooden frame and flush sill match the house.

## Install

Install MSCLoader for your game and use the `Mods` folder you selected during setup. [MSCLoader 1.4.2](https://github.com/piotrulos/MSCModLoader/releases/tag/v1.4.2)

Extract `GarageDoorway-1.4.0.zip` **directly into the game’s `Mods` folder**. The DLL loads the right mesh pack for the game you’re playing. Keep both packs in the folder and use one garage-door mod at a time.

```text
Mods/GarageDoorway.dll
Mods/Assets/GarageDoorway/GarageDoorwayMSC.bin
Mods/Assets/GarageDoorway/GarageDoorwayMWC.bin
Mods/Assets/GarageDoorway/LICENSE
```

Under Proton, add `WINEDLLOVERRIDES="winhttp=n,b" %command%` to the game’s Steam launch options. [MSCLoader Proton setup](https://github.com/piotrulos/MSCModLoader/discussions/225)

If you tested an earlier 1.4.0 package, replace the DLL and both packs together before launching. Remove the preview files `GarageDoorway-MSC.bin` and `GarageDoorway.bin` from `Mods/Assets/GarageDoorway`.

Tested with MSCLoader 1.4.2 build 410 on My Summer Car Steam build `20171487` and My Winter Car Steam build `27330002`.

## Settings

- **Door opens into** defaults to **Garage**. Pick **Pantry** to reverse the swing, then return to the main menu and reload your save.
- **Add pantry light and switch** is off by default. The switch is beside the kitchen-to-Pantry door, and the light uses the kitchen fuse.
- **Add entryway light and switch** is off by default. The switch is inside the front door and lights the existing ceiling fixture by the fuse box. The light shares the hallway fuse.

Both lights use house power. You can enable either one on its own.

## House fires

Permanent kitchen fire damage removes the door, Pantry light and Pantry switch. The passage stays walkable with a charred frame and sill, including when you load a save with kitchen fire damage. Fires elsewhere leave the door in place while the kitchen is intact. Permanent living-room damage removes the entryway light and switch.

To try a stock house fire, expand **Debug**, choose a room and press **Start test fire** within 75 m of the intact parents’ house. Use a disposable save to test it.

## Temperature in My Winter Car

- **Enable doorway heat exchange** is off by default. With the new door open, a garage more than 5 °C colder than the Pantry can slowly cool it. Opening the kitchen-to-Pantry door lets the kitchen cool too, at a gentler rate.
- **Let the house warm the garage** is off by default and requires heat exchange. The Pantry can warm the garage with the new door open. Open both doors for the full warming effect. The fireplace and overhead garage doors still affect temperatures on their respective sides.
- **Heat exchange speed** runs from **0.1× to 100×** and defaults to **1×**. Heat settings take effect during play.

Expand **Debug** for live Pantry, Kitchen and Garage temperatures and their recent changes in °C per minute. The readouts also work with heat exchange off.

## Build from your game install

Use the .NET SDK 8 or later and run these commands in a Python 3.13 environment. The baker recognizes My Winter Car Steam builds `27264526`, `27296490`, `27311178` and `27330002` and My Summer Car build `20171487`. Install MSCLoader in the game you pass to `--game` so the compiler can reference it.

```sh
python -m pip install -r tools/requirements.txt
python tools/build.py --game "/path/to/My Winter Car" --summer-game "/path/to/My Summer Car"
```

The build produces a ZIP that extracts into `Mods` and a loose `Mods` folder that merges into the game directory. Both are under `dist/` by default. Use `--output` to choose another staging folder. For a single-game build, pass either installation to `--game` and omit `--summer-game`.

To compile only the DLL, set `MWC_GAME_DIR` or `MSC_GAME_DIR` to the respective game folder, then open `GarageDoorway.sln` or build the solution with `dotnet build`. To generate only the mesh data, pass either game to `bake_assets.py` and choose its filename from the layout above.

```sh
python tools/bake_assets.py --game "/path/to/My Summer Car" --output dist/Mods/Assets/GarageDoorway/GarageDoorwayMSC.bin
```

At game load, the mod verifies the actual wall triangles and can reuse the opening when a game update only moves them to a different static batch. It logs the rebatch when it detects one. The local baker uses measured scene files to generate a new asset pack. See [the implementation notes](docs/implementation.md) for how to check a new build.

## License and release notes

The source code is licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. The mesh packs are generated from each local game installation. [License](LICENSE)

The [1.4.0 release brief](docs/release-1.4.0.md) covers features, tested builds, and installation details for both games.
