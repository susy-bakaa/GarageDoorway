# Mod compatibility

## Compatibility fixes in 1.4.1

**Farm Restoration Project 2.05** removes the parents’ house `LODGroup` in its `OnLoad` hook. Its **LOG Group Removal** checkbox controls a different group at the abandoned farmhouse. Garage Doorway 1.4.0 refused the opening when the parents’ group was missing. The verified replacements, door and burned-kitchen passage now work with the visibility of their house objects. The test used the supplied Farm Restoration Project archive with OASIS 1.4.2. [Farm Restoration Project](https://www.nexusmods.com/mysummercar/mods/9344)

**ReFrame** can put both pantry door `Use` FSMs to sleep while the player is away. Garage Doorway 1.4.0 saw its disabled `Use` and removed the entire opening. In 1.4.1 it recognizes FSMs tracked as paused by ReFrame’s `PlayMakerEventGuard.IsPaused`. ReFrame still controls when those FSMs sleep and wake. Garage Doorway retains their open state for heat exchange. [Winter Car ReFrame](https://www.nexusmods.com/mywintercar/mods/3557) · [Summer Car ReFrame](https://www.nexusmods.com/mysummercar/mods/13131)

In **My Winter Car**, ReFrame’s distance culling can temporarily disable the stock wall renderers. If that has already happened when the doorway attempts to load, 1.4.1 waits for the renderer to come back, then validates and applies the opening. The companion LOD follows the game’s global LOD detail setting.

## In-game checks

The tests used isolated game copies with MSCLoader 1.4.2 build 410. My Summer Car was Steam build `20171487` and My Winter Car was build `27330002`.

| Game and other mods | Configurations checked |
| --- | --- |
| My Winter Car, ReFrame 1.2.3 | Safe, Balanced, Performance, Experimental, Custom and ReFrame off. The Custom test used 50% LOD detail, 40% object culling distance, 20 m shadows and 25 m light culling. It delayed application until ReFrame had culled the house walls 560 m away and checked that the doorway appeared on return. Live preset changes and the master toggle were exercised. Experimental also passed heat exchange with both door controls asleep and the Debug fire test with the stock fire simulation asleep. |
| My Summer Car, ReFrame 0.3.0 | Default features, the master toggle during play and a run with proximity sleep disabled. |
| My Summer Car, Farm Restoration Project 2.05 | With OASIS 1.4.2, the stock LOD group was absent. The native door, collision, charred passage and loading the scene again were exercised. |
| My Summer Car, ReFrame 0.3.0 and Farm Restoration Project 2.05 | Both mods active with default options. The door survived ReFrame sleeping its controls and worked after returning to the house. The Debug fire test woke the kitchen simulation and the burned passage stayed walkable. |

The automated probe used MSCLoader’s normal game-load hooks. It drove the native `Use` state, checked collision in both directions and checked threshold support and teardown. The local `garage-door/comp-issues/validation-1.4.1/` folder holds the probe source and log excerpts. Graphical checks of handle targeting and the house’s distant appearance are still useful after an optimization mod or game update.

## Known conflict

**Home Garage Door** uses the MSCLoader ID `Home_garage_door`. Garage Doorway skips its own passage when it detects this mod. Use one of the two passages at a time.

## Investigating a compatibility issue

1. Keep the original mod archives, reproduction saves and logs in `garage-door/comp-issues/` alongside the source and `prototype/` folders. On the development machine this is `/mnt/hdd1/Modding/My Winter Car/creation/garage-door/comp-issues/`. The `GarageDoorway/` entry there is a symlink to the Git checkout. Use the full path when working from that checkout.
2. Record the game Steam build, MSCLoader build, Garage Doorway version, other mod versions, settings and the save location in the world. The `Detected As` and `Calling … (for mod …)` lines in `output_log.txt` capture versions and load order. Keep the first Garage Doorway message and the relevant lines around it.
3. Use a separate game copy, mod folder and disposable save. Establish a baseline with Garage Doorway on its own, then add the reported mod and its dependencies. Use MSCLoader’s normal hooks so the test captures what happened by `PostLoad` and what changes during play. The two ReFrame releases share a DLL filename and mod ID, so use the archive for the game under test.
4. For a visibility or load failure, inspect the `LODGroup` on `YARD/Building`, the wall renderers and their replacement children, the colliders, and `KITCHEN/DoorPantry/Pivot/Handle`'s `Use` FSM. Log the first state that differs and when it changes. Check renderer visibility close to the house, the closed collision and open passage, and whether the door still works after leaving and returning. Try loading a save away from the house and changing the optimizer’s settings during play.
5. Match the first failing check to the current source and the other mod’s load hook or update code. Only relax a check when the runtime state is understood. Keep the wall fingerprints, transform and collider validation in place when adapting to renderer or LOD changes. Repeat the failing case with the proposed fix and check the burned-kitchen passage, cleanup and another load. Record any cases still awaiting a graphical check.
