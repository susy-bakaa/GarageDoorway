# Garage Doorway

Garage Doorway adds a working door between the parents' garage and pantry in **My Summer Car** and **My Winter Car**. It uses the game's normal door interaction, animations and sounds. The door blocks the passage when shut, and it matches the vanilla house's visuals.

## Install

Install MSCLoader for your game and use the `Mods` folder you selected during setup. [MSCLoader 1.4.2](https://github.com/piotrulos/MSCModLoader/releases/tag/v1.4.2)

Extract `GarageDoorway-<version>.zip` **directly into the game's `Mods` folder**. The DLL loads the right mesh pack for the game you're playing. Keep both packs in the folder and use one garage-door mod at a time.

```text
Mods/GarageDoorway.dll
Mods/Assets/GarageDoorway/GarageDoorwayMSC.bin
Mods/Assets/GarageDoorway/GarageDoorwayMWC.bin
Mods/Assets/GarageDoorway/LICENSE
```

Under Proton, add `WINEDLLOVERRIDES="winhttp=n,b" %command%` to the game’s Steam launch options. [MSCLoader Proton setup](https://github.com/piotrulos/MSCModLoader/discussions/225)

Tested with MSCLoader 1.4.2 build 410 on My Summer Car Steam build `20171487` and My Winter Car Steam builds `27382459` and `27412539`. Update the DLL and mesh packs together.

See [mod compatibility](docs/compatibility.md) for tested combinations and known conflicts.

### Updating through MSCLoader

At the main menu, open MSCLoader’s **Main Settings** and select **Check For Mods Updates** to refresh the list immediately. Accept the update or select Garage Doorway in **Updates** to download it separately. Restart the game after the download finishes.

### If the doorway is missing

If installation fails, choose **Copy details** and paste the text into your report. It includes a diagnostic code, the versions and the reason. Include where your save loads and whether the door ever appeared. If the warning mentions the mesh pack, reinstall the DLL and both packs from the same ZIP.

**Copy details** and **OK** both close the warning. Neither uploads anything. Select **Don't show again** before closing to hide future warnings until the mod, loader or game version changes. The mod still tries to install the doorway and logs any failure. When available, **Bug Report** in MSCLoader’s mod menu is a separate submission step.

## Settings

- **Door opens into** defaults to **Garage**. Pick **Pantry** to reverse the swing, then return to the main menu and reload your save.
- **Add pantry light and switch** is off by default. The switch is beside the kitchen-to-Pantry door, and the light uses the kitchen fuse.
- **Add entryway light and switch** is off by default. The switch is inside the front door and lights the existing ceiling fixture by the fuse box. The light shares the hallway fuse.

Both lights use house power. You can enable either one on its own.
Saving the game remembers both switch positions in MSCLoader’s `Mods.txt` beside the game save. Both switches start off when loading a save without switch data.

## House fires

Permanent kitchen fire damage removes the door, pantry light and pantry switch. The passage stays walkable with a charred frame, including when you load a save with kitchen fire damage. Fires elsewhere leave the door in place while the kitchen is intact. Permanent living-room damage removes the entryway light and switch.

To try a stock house fire, expand **Debug**, choose a room and press **Start test fire** within 75 m of the intact parents' house. Use a disposable save to test it.

## Police visits in both games

When police come to the parents' house, an extra officer waits outside the garage. You can still enter the garage and open either door. Crossing the outside threshold starts the same arrest sequence as the back door, even if the garage was already open.

**Use a disposable save.** Within 75 m of the parents' house, choose **Debug → Start police visit now** to skip the wait for sleep. If you aren't wanted, the test adds one police evasion charge worth three days in jail. The game can save the charge and sentence. Quit without saving after testing.

## Temperature in My Winter Car

- **Enable doorway heat exchange** is off by default. With the new door open, a garage more than 5°C colder than the pantry can slowly cool it. Opening the kitchen-to-pantry door lets the kitchen cool too, at a gentler rate.
- **Let the house warm the garage** is off by default and requires heat exchange. The pantry can warm the garage with the new door open. Open both doors for the full warming effect. The fireplace and overhead garage doors still affect temperatures on their respective sides.
- **Heat exchange speed** runs from **0.1x to 100x** and defaults to **1x**. Heat settings take effect during play.

Expand **Debug** for live Pantry, Kitchen and Garage temperatures and their recent changes in celsius per minute. The readouts also work with heat exchange off.

## Build from your game install

Use the .NET SDK 8 or later and run these commands in a Python 3.13 environment. The baker recognizes My Winter Car Steam builds `27264526`, `27296490`, `27311178`, `27330002`, `27382459` and `27412539` and My Summer Car build `20171487`. Install MSCLoader in the game you pass to `--game` so the compiler can reference it.

```sh
python -m pip install -r tools/requirements.txt
python tools/build.py --game "/path/to/My Winter Car" --summer-game "/path/to/My Summer Car"
```

The build produces a ZIP that extracts into `Mods` and a loose `Mods` folder that merges into the game directory. Both are under `dist/` by default. Use `--output` to choose another staging folder. For a single-game build, pass either installation to `--game` and omit `--summer-game`.

To compile only the DLL, set `MWC_GAME_DIR` or `MSC_GAME_DIR` to the respective game folder, then open `GarageDoorway.sln` or build the solution with `dotnet build`. To generate only the mesh data, pass either game to `bake_assets.py` and choose its filename from the layout above.

```sh
python tools/bake_assets.py --game "/path/to/My Summer Car" --output dist/Mods/Assets/GarageDoorway/GarageDoorwayMSC.bin
```

At game load, the mod can reuse the opening after mesh renames, static batch changes, different vertex colors or UVs, and small position changes. If the full fingerprint changes, each wall triangle must still match within 1 mm per corner. The local baker uses measured scene files to generate a new asset pack. See [the implementation notes](docs/implementation.md) for how to check a new build.

## License and release notes

The source code is licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. The mesh packs are generated from each local game installation. [License](LICENSE)

This mod was created with AI Assistance. If you do not like the use of AI in programming please skip this one then and move onto something else. Everything was manually verified and playtested extensively for few days to ensure nothing breaks in the real game. I also reviewed the whole mod's source code manually to ensure it is up to my standards as C# developer. I also benchmarked the performance so everything should run smoothly.

For agents, the [1.4.0 release brief](docs/release-1.4.0.md) covers features, tested builds, and installation details for both games.
