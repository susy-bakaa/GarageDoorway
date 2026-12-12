# Garage Doorway 1.4.0 release brief

- **Author** susy_baka
- **MSCLoader mod ID** `GarageDoorway`
- **Main file** `GarageDoorway-1.4.0.zip` for both My Summer Car and My Winter Car

> Adds a working door between the parents’ garage and Pantry, with optional lights for the Pantry and front entryway.

## What players get in both games

The new passage opens through the garage wall into the Pantry. The door uses familiar house-door interactions, with the stock swing animation and sounds. It blocks the passage when shut and can swing into either room. A wooden surround and flush sill match the house.

The mod adds two separately configurable lights. Each has a wall switch and runs on the house supply and the appropriate stock fuse. The Pantry switch sits beside the existing kitchen-to-Pantry door. The front entryway switch sits inside the front door and lights the existing ceiling fixture by the fuse box.

If a kitchen fire causes permanent damage, the garage door and Pantry light are removed and the opening stays walkable with a charred frame and sill. A permanently burned kitchen loads in that state. Fires in other rooms leave the garage door in place until the kitchen takes damage. Permanent living-room damage removes the added entryway light.

## Settings to list

| MSCLoader setting | Default | What it does |
| --- | --- | --- |
| **Door opens into (on next game load)** | Garage | Choose **Garage** or **Pantry**, then return to the main menu and reload your game. |
| **Add pantry light and switch** | Off | Adds the Pantry light and rocker on the Kitchen fuse. |
| **Add entryway light and switch** | Off | Lights the front entryway fixture and adds a rocker on the same fuse as the stock hallway lights. |
| **Debug** | Collapsed | The optional fire test starts a stock fire in a selected room while you’re within 75 m of the parents’ intact house. Test on a disposable save, since saving can preserve permanent damage. |

### Temperature options for the My Winter Car page

| MSCLoader setting | Default | What it does |
| --- | --- | --- |
| **Enable doorway heat exchange** | Off | Opening the new door lets a garage more than 5 °C colder gradually cool the Pantry. Opening the stock kitchen-to-Pantry door also lets the kitchen cool at a gentler rate. |
| **Let the house warm the garage (requires heat exchange)** | Off | Allows heat from the house to warm the garage. Opening both doors gives the full warming effect. The fireplace and open overhead garage doors still influence their own sides. |
| **Heat exchange speed (×)** | 1× | Adjusts the transfer from 0.1× to 100×. Heat settings take effect during play. |

My Winter Car’s **Debug** section also shows the Pantry, Kitchen and Garage temperatures and their recent change in °C per minute. In My Summer Car, **Debug** contains the fire test.

## Requirements, install and update

Use the MSCLoader installer for the game you’re playing. The release was tested with MSCLoader 1.4.2 build 410 in both games. [Official MSCLoader release](https://github.com/piotrulos/MSCModLoader/releases/tag/v1.4.2)

Extract the ZIP **into the game’s `Mods` folder**. The download serves both games and the DLL picks the current game’s mesh pack. The files should be in these locations.

```text
Mods/GarageDoorway.dll
Mods/Assets/GarageDoorway/GarageDoorwayMSC.bin
Mods/Assets/GarageDoorway/GarageDoorwayMWC.bin
Mods/Assets/GarageDoorway/LICENSE
```

Under Proton, specify `WINEDLLOVERRIDES="winhttp=n,b" %command%` in the game’s Steam launch options. [MSCLoader Proton setup](https://github.com/piotrulos/MSCModLoader/discussions/225)

If updating from a 1.4.0 test package, replace the DLL and both packs together. Remove the preview files `GarageDoorway-MSC.bin` and `GarageDoorway.bin` from the asset folder. Finish the update before launching the game.

## Compatibility and support

| Game | Tested Steam build | Features |
| --- | --- | --- |
| My Summer Car | `20171487` | Door, both optional lights, and house-fire behavior |
| My Winter Car | `27330002` | Door, both optional lights, house-fire behavior, and optional heat exchange and temperature readouts |

The author playtested 1.4.0 in both games. The isolated checks covered the two swing directions, wall and threshold collision, light switches and fuses, and opening a burned save. My Winter Car also passed the two heat routes and the live temperature readouts. [Implementation and verification details](implementation.md)

Use one garage-door mod at a time. Garage Doorway leaves the stock wall in place when it detects **Home Garage Door** or cannot verify the wall geometry. If the passage is missing on an intact save, check the exact DLL and pack locations first. The MSCLoader log identifies the reason under `[Garage Doorway]`. Move loose parts away from the passage if they physically block it.

## Material for the two Nexus listings

Use the shared description, settings, and install layout on both pages. Put the temperature section on the My Winter Car listing. Name the tested game build on each page and cross-link the companion listing once both URLs exist.

Capture the closed and open passage from the garage or Pantry, show the optional switches in context, and use screenshots from the game named on each page. An additional My Winter Car screenshot can show the temperature readouts with both doors open.

The source is licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. Link the matching GitHub source for the download once the repository exists. The ZIP carries the license under `Assets/GarageDoorway`. [Source license](../LICENSE)

The mesh packs contain geometry baked from installed game files. Confirm distribution permission for that game-derived content before uploading a package containing it. [Nexus Mods File Submission Guidelines](https://help.nexusmods.com/article/28-file-submission-guidelines)
