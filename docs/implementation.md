# Implementation notes

## Build and packaging

Garage Doorway uses one DLL for both games. Its MSCLoader ID is `GarageDoorway`, its display name is **Garage Doorway**, and its menu version comes from the C# project’s assembly version. My Summer Car build `20171487` and My Winter Car build `27330002` use the same Unity 5.0.0f4, PlayMaker and Mono framework assemblies. The project targets the games’ .NET 3.5-era runtime and can compile against either game’s MSCLoader installation.

The release ZIP has `GarageDoorway.dll` at its root alongside `Assets/GarageDoorway/`, which holds both mesh packs and the source-code license. Extract the ZIP into either game’s `Mods` folder. The loose test build puts the same files in a `Mods` folder for merging into the game directory.

`DoorwayAssets.cs` uses MSCLoader’s current game to open `GarageDoorwayMSC.bin` for My Summer Car or `GarageDoorwayMWC.bin` for My Winter Car. Each pack starts with `GWD1` and three little-endian 32-bit section lengths. The sections hold the wall and collider replacements, both wood surround variants, and the stock WC lamp mesh. In `GDR3`, each render wall’s 32-byte fingerprint is followed by a 32-bit triangle count and three world-space float3 positions per original triangle. Older `GDR2` packs have only the fingerprint and still require an exact match. Legacy `GDR1` data uses the original combined-mesh checks. The mod obtains materials, textures and animation clips from the live scene.

The games share the opening dimensions, triangle cuts, colliders, door donor, lighting circuits and fire markers. My Summer Car puts the wall renderers under `YARD/Building/MeshLOD` and the wood trim under the building’s `LOD` object. Its brick batch has a different vertex fingerprint, so the baker verifies and clips each game’s own walls. The WC fixture also has its own static batch and vertex count in My Summer Car.

## Doorway and lights

- `DoorwayMod.cs` owns MSCLoader settings and the scene lifecycle. On `PostLoad` it checks the house before reading the asset pack, then stages and validates changes before applying them. Returning to the menu or disabling the mod removes the added objects and restores surviving stock geometry. The two optional lights have separate settings. The Pantry light keeps its original saved setting ID.
- `DoorwayLifetime.cs` uses `YARD/Building/HOUSEFIRE/Kitchen/1` as the permanent damage signal for the doorway. The stock kitchen fire FSM activates this mesh at the start of **Burn gfx** and when loading a save with kitchen damage. The Pantry belongs to `YARD/Building/KITCHEN`, so it shares the kitchen's damage state. The six room burn meshes also provide the separate whole-house check for the Debug fire button.
- `WallGeometry.cs` replaces the two batched wall skins and the two blockers across the opening. It keeps the surrounding wall, approach floors and threshold support. `BuildingFrame.cs` and `DoorwayWoodFinish.cs` fit square wooden jambs and a flush sill to the clipped opening. The mod allocates the mesh for the selected swing when it loads the frame. On permanent kitchen damage, the frame swaps to the stock `wood_charred` material. Saves with kitchen damage load directly into this state.
- The passage exposes an open edge under the stock `kitchen1` debris mesh. After kitchen damage, `BuildingFrame.cs` adds a two-triangle face that matches the debris material and UVs along the seam. The face follows the debris transform and visibility. The companion LOD group matches each game’s stock building transition and replaces the door renderer with the debris edge as the kitchen burns.
- `NativeDoor.cs` clones `KITCHEN/DoorPantry`, which has the same handle, hinge clips, sounds and leaf mesh as `DoorMiddleroom`. The clone uses the measured garage doorway leaf fit and attaches to the building root so bathroom damage can destroy the middle room safely. The clone's `Use` FSM controls its own pivot and accepts local input. `ReFrameFsmCompatibility.cs` checks for a temporary ReFrame pause when a door control is disabled. The lifetime checks still cover the door’s hierarchy, renderer and FSM, and heat exchange reads the current open state of sleeping controls.
- `HouseLight.cs` builds the Pantry light from the hallway WC fixture and point light and clones the kitchen rocker with its own local state. A living-room fire can remove both WC donors. The baked fixture can then use the identical material from the surviving kitchen lamp, and the emitter is recreated with the stock WC settings. Permanent kitchen damage removes the Pantry fixture, emitter and switch.
- The front entryway keeps its stock ceiling mesh and uses the same point light as the Pantry. The entryway and hallway meshes share the name `lamp_hallway` under `LIVINGROOM/LOD_livingroom`, so the mod selects the one at the measured front door position. An independent hallway-style rocker mounts inside the front door. The entryway lamp uses the `Livingroom` fuse that feeds the stock hallway lights. Permanent damage signaled by `HOUSEFIRE/Livingroom/1` removes the added emitter and switch, including on save load.
- Both lamps require the house main switch, a powered appliance bus and their respective fuses. A rocker turning on checks power immediately. While the rocker is on, its circuit checks power every 0.1 scaled seconds and changes the light only when its power state changes.
- `OnSave` stores both rocker positions under Garage Doorway’s ID in MSCLoader’s `Mods.txt`. On `PostLoad`, the cloned `Use` FSM starts in its native `Position` state with the saved `Switch` value. Saves without Garage Doorway switch data start with both switches off.

### Porting to a game update

`StaticWallScene.cs` verifies the two rendered walls once during scene load. Unity keeps the stock batches unreadable through the normal mesh API, so the verifier reads the relevant serialized meshes from `level2`. It first looks for a unique subset using the live mesh name, submesh count and renderer bounds. If that lookup finds nothing, it retries without the name and requires a unique match on the live vertex and submesh counts and renderer bounds. Both the center and extents must agree within 1 mm. An ambiguous lookup or a failed surface check stops installation. The retry never renames a live mesh. The log records the live metadata and candidate counts for a failed lookup. It fingerprints the referenced vertex records, including positions and shading attributes, and keeps triangle winding. The comparison tolerates rebatching, renumbered vertices and reordered triangles.

On a fingerprint mismatch, `GDR3` compares the uncut triangles by position. The reader requires an uncompressed, single-stream mesh and locates the float3 position using channel zero’s offset. Each face must match one unused reference face in cyclic order with at most 1 mm of Euclidean displacement per corner. This allows color, normal, tangent and UV changes, including changes to the record stride. The replacement keeps its baked attributes and uses the live material, so a future texture or shading change may look slightly different. Successful fallback and rebatching are logged without interrupting play.

An unidentifiable subset, unsupported layout, changed triangle count, reversed face or larger movement still stops the opening. The wall transform, renderer and collider checks remain in force. A failed opening records `GD-WALL` and a later setup failure records `GD-SETUP` after rollback. The log includes the exception and stack trace. The dialog offers a local copy of the diagnostic code, versions, reason and Steam build when available. ReFrame’s temporary renderer deferral skips this warning.

### Warning dialog

`DoorwayWarning.cs` adds a toggle to the MSCLoader message box. Both dismissal buttons honor the checkbox. The preference lives in the mod settings folder as `warning-mwc.txt` or `warning-msc.txt`. A match requires the same mod version, full loader assembly version (including its build) and Steam build ID. Standalone copies without Steam use the size and UTC modification time of `level2`. A mismatched record is discarded on the next failed install. A preference never skips the install attempt or the log.

Both games use `PlayerInMenu` to release the cursor and disable the two mouse-look controls. While the dialog owns that flag, it temporarily clears only the Escape binding of `Open Menu / Get key` on `/Systems/OptionsDB` (Winter) or `/Systems/Options` (Summer). Closing, unloading or destroying the dialog releases that state. It leaves an existing menu alone. If the stock controls cannot be identified, the warning falls back to the loader's normal input behavior.

The shared assembly GUID `0e5852a3-c8c9-455f-9fa0-089c2f3d041d` is set in the project file. Keep this identity and the case-sensitive mod ID `GarageDoorway` across releases. Each game has its own MSCLoader metadata registration.

The companion LOD group is optional. When a mod removes the `LODGroup` from `YARD/Building`, the opening still goes through the same mesh and collider checks. Its renderers then follow the active state of their house objects without an additional LOD cutoff. See [mod compatibility](compatibility.md) for the investigated mods and the test workflow.

With ReFrame present in My Winter Car, a disabled stock wall renderer postpones application. `DoorwayLifetime` watches the affected renderer and retries once it is enabled or the object disappears. The retry goes through `ApplyDoorway` with the current kitchen-fire state and repeats normal validation.

`tools/bake.py` checks the measured asset hashes before extracting or clipping anything. `tools/bake_lamp.py` extracts the hallway WC fixture from its static batch. A complete asset bake shares one parsed scene across the opening, trim and fixture. The project keeps the measured object IDs for each supported scene beside the matching mesh subsets.

If the hashes change, compare the affected scene paths, batch subsets, triangle selection, transforms and materials before updating them. Check the original collision blockers, doorway fit in both orientations, sill floor support, native handle, lamp placement and electrical gates on the new build. Merely changing the expected hashes does not retarget any mesh or collider.

Steam build `27311178` moved the stored object and mesh IDs. The measured transforms, triangle selections and baked mesh pack match build `27296490`.

Steam build `27330002` repacked the brick wall, garage wall and Pantry trim into changed static batches. The selected wall triangles and vertex attributes match the earlier build. The colliders, trim and Pantry fixture also match.

Build `27382459` changes the brick batch's vertex channels and fingerprint. The measured wall and collision triangles still use the same cuts. The trim and WC lamp sections match the previous pack byte for byte. See [the 1.4.2 compatibility investigation](compatibility.md#my-winter-car-build-27382459) for the comparison.

## Police visits in both games

Both games use the `Activate` FSM on `/Systems/PlayerWanted`. During play, `Idle` receives `WAKEUP` and the game checks the global `PlayerWanted` flag and the time of day. The mod leaves that schedule to the game. The stock `At home` state sets the front door flags and activates `/COPS`. The `CHECK` event calculates the warrant.

On My Winter Car build `27382459`, `Check crime` can go straight to `At home` for saved charges on load. The wake-up check skips dispatch at 0, 2, 4, 20, 22 and 24. When dispatch proceeds, `Activate cops` sends the front door its close event. The separate `BackToHome` FSM deactivates the group on release.

The two stock house arrest boxes measure 0.22 × 3 × 2 m each. Their world X/Z centers are (−13.587, 9.980) and (−10.434, 3.939). Neither rotated box reaches the garage opening between X −17.72 and −15.25 at Z 7.395.

`GaragePolicePatch` takes the inactive group reference from the stock `At home` action. It clones `CopHome4` and the nearby `TriggerRearDoor` under that group. In My Winter Car the apartment has a second trigger with the same name. The garage door objects have different paths in the two games, but the opening is in the same place. The new box spans both leaves from Z 7.52 to 8.92, outside the closed doors. The cloned `Player` FSM retains the player tag filter and delayed event to `PlayerWanted/Activate`. Its animation targets the cloned officer's arm. The game handles the blackout, transfer to jail and sentence. No per-frame polling or garage door changes are needed.

The guard follows the passage through kitchen damage. Restoring the doorway removes the guard. If the stock arrest setup fails validation, installation rolls back the passage. The typed PlayMaker actions come from the game's own `Assembly-CSharp.dll`. The package does not redistribute that assembly.

## Temperature and carbon monoxide

This section applies to My Winter Car. My Summer Car loads the doorway, both lights and the fire test without creating a temperature monitor or heat exchange controller.

Vanilla gets the player's room temperature from a raycast to the region overhead. The Pantry and the strip immediately outside its stock door use `NoRainHouse2`. The main kitchen uses `NoRainHouse1`, which continues into the rest of the house. The garage has its own `NoRainGarage` zone with independent `Temp` and `CarbonMonoxide` values. These shared regions are the smallest stock temperature zones available at the passage.

Vanilla exterior house doors cool both house zones at 0.022 °C per scaled second per open door. The fireplace can add 0.18 °C per scaled second to each house zone. In the garage, vanilla samples the overhead doors' angles to set its cooling and ventilation rates. The sauna has its own heating and door logic. The house regions also feed stock systems such as pipe freezing and the sauna's house-temperature baseline.

Starting with 1.1.0, `DoorwayHeatExchange` reads the stock `DoorOpen` state from both interior doors and updates the three existing `Data/Temp` values after stock PlayMaker updates. It waits for the zones to finish loading. The Pantry exchanges heat through the Pantry-to-garage door. The main kitchen also participates while the kitchen-to-Pantry door is open. Each connected house region begins to cool when it is more than 5 °C warmer than the garage. It keeps its own randomly selected stopping difference of 0.5–5 °C for that exchange. The mod can start a new exchange once the difference exceeds 5 °C again. Closing the kitchen-to-Pantry door ends the kitchen's exchange. Closing the Pantry-to-garage door, switching the feature off or losing an intact doorway ends both exchanges.

At normal speed in quiet rooms, a 10 °C difference initially closes by about 0.18 °C per minute in the Pantry. A 40 °C difference initially closes by about 0.72 °C per minute. The main kitchen exchanges heat at 60% of the Pantry's rate for the same difference. With optional garage warming enabled, the quiet-room calculation puts three quarters of each region's exchange on the house side. With both doors open, the garage gets one quarter from whichever region contributes more. With only the Pantry-to-garage door open, the garage gets one third of the Pantry's usual warming contribution. Pantry cooling uses the same rate on either route. Each side gives way independently to opposing stock temperature trends. Active fireplace heat and overhead-door cooling also count when the stock temperature reaches its limit.

The heat controller tracks door-open time each frame using cached PlayMaker references. It reads temperature readiness, samples trends and applies heat transfers at 0.25 scaled-second intervals.

For a graphical check, start with both overhead garage leaves shut and a garage more than 5 °C colder than the house. Raise **Heat exchange speed** with the garage passage open and the kitchen-to-Pantry door shut. In **Debug**, the Pantry should cool on its own. Open the kitchen-to-Pantry door to add gentler kitchen cooling, then close the garage passage to stop both effects. Enable garage warming for a second pass. Try an active fireplace and open overhead leaves separately to see the house and garage yield to vanilla on the affected side, then repeat at 1× to judge the pace.

## Debug controls

The **Debug** section starts collapsed. In My Winter Car its three readings come from the same stock temperature variables used by the heat exchange. The readouts also work with heat exchange disabled. They sample four times per real second and show the net change over roughly two scaled seconds in °C per minute. The mod reuses the latest formatted text when the reading holds steady. The rate includes vanilla and doorway effects. When the game is paused the latest measured rate stays visible.

The fire test sends the stock room `Simulation` FSM its own `FIRE` event. A room must be ready to accept the event and the house must be intact. The game controls the fire's ignition, extinguishing, permanent damage and spread. The button silently ignores attempts outside 75 m of the parents’ house.

**Start police visit now** requires the garage passage, a player within 75 m, an idle controller and no active visit or jail sentence. It preserves pending warrants. For a clean player it sets `PoliceEvasion` to one. A temporary local event enters `Activate cops` directly, leaving the clock alone. The button restores the event and transition lists and rolls back its charge if dispatch fails. A successful visit uses the normal game save data.

## Release handoff

### Version 1.5.2

The isolated probe read both wall filters’ `mesh` properties before PostLoad. Winter `27412539` with ReFrame 1.2.3 Balanced and Summer `20171487` with ReFrame 0.3.0 each passed 14 checks after both batches changed names. Winter also used the position fallback. With stock names, Winter alone passed 13 checks and Summer with ReFrame passed 14. These checks cover installation, native use, closed collision, traversal in both directions, floor support and teardown.

Winter `27382459` passed 14 checks with both names changed by the probe. Moving one brick corner 10 mm on a disposable copy of that scene still raised GD-WALL after the rename, passing seven warning checks. The standalone scene reader passed 144 checks across four scenes, including duplicate bounds and mismatched counts. The reported intermediate Winter build `27407336` was unavailable.

The baker also recognizes `27412539`. Its collision, trim and fixture data match the previous Winter pack. A separate bake on this newer build passed 14 checks with renamed batches. The staged 1.5.2 ZIP uses the `27382459` Winter bake to preserve both 1.5.1 packs byte for byte.

### Version 1.5.1

The in-place warning update passed 14 normal doorway checks per game with ReFrame. Both MSCLoader builds reported the same assembly GUID. With an incompatible wall, both games accepted Escape input without opening the pause menu and restored the cursor lock, mouse look and menu key after dismissal or teardown. Matching preferences suppressed the warning on relaunch. Tests with altered mod, loader and scene stamps brought it back. A virtual mouse also clicked the checkbox and OK in the standalone Winter reproduction after Continue.

The ZIP matches the loose files. Removing the new reference data and restoring the previous format marker and length reproduced both 1.5.0 packs byte for byte. The replacement walls, collisions, frame and lamp are unchanged.

Isolated Unity checks passed on Winter build `27382459` alone (13), with ReFrame 1.2.3 Balanced (14), and with ReFrame and a `GDR3` pack baked on `27296490` (14). Summer build `20171487` passed 14 checks with ReFrame 0.3.0. These runs covered opening and closing, traversal, threshold support, teardown and no compatibility popup. Moving one brick vertex by 10 mm in a disposable Winter scene produced a single `GD-WALL` dialog and preserved the original walls. Both the ReFrame run and a separate Continue load without ReFrame passed seven warning checks including clipboard contents and dismissal. The isolated profiles had no Steam connection, so the optional Steam build text still needs a Steam playthrough.

The standalone verifier passed 68 checks using the three real scenes and supplied mesh metadata. Cases included reordered triangles, cyclic rotation, reversed winding, repeated faces, non-finite positions, movement inside and outside the tolerance, changed count, missing bounds and legacy fingerprints.

### Version 1.5.0

The updated 1.5.0 package passed 44 isolated Unity checks per game on Summer build `20171487` and Winter build `27382459`. Both games loaded the same DLL through MSCLoader 1.4.2 build 410. Both mesh packs match the first 1.5.0 package.

In each game, the Debug callback ran with time paused. A separate run set a pending charge and sent the stock `WAKEUP` event at 02:00 and 10:00. Police appeared only on the second wake. The checks moved the player across opposite sides of the garage threshold with the doors rotated open. Both runs reached the native arrest sequence. The Debug run continued through transfer to jail and verified the three-day sentence. The checks also covered the 75 m limit, repeated presses, cleanup, reapplying during a visit, the charred passage and Winter-only temperature controls.

For a graphical check, start inside the house on a disposable save. Try the Debug visit with the garage doors closed and again with them already open. Look for an officer standing clear of both doors. Check the approach on foot, the arrest animation at each edge, and the original front door warrant interaction on a separate attempt.

### Version 1.4.1

Compatibility with the supplied Farm Restoration Project and both ReFrame builds was verified in isolated copies of both games. See the [compatibility test matrix](compatibility.md). The two mesh packs match the 1.4.0 packs for the same Steam builds.

### Version 1.4.0

- **My Summer Car, Steam build `20171487`.** 95 isolated Unity checks covered both swing directions, collision and threshold support, the two light circuits, normal ignition and early extinguishing, permanent room damage and the charred passage on a native Continue load. The tests confirmed the heat controls and temperature monitor are absent in this game. The alternate-swing collision check moved a loose stock steering column clear of the test path.
- **My Winter Car, Steam build `27330002`.** 101 isolated Unity checks covered both swings, lights, the three temperature readings, both heat routes, early extinguishing and permanent fire damage, a burned save, and acceptance of a pack baked against build `27296490` after two verified wall rebatches. A separate simulation passed 68 deterministic heat checks.
- Both games loaded the staged DLL through MSCLoader 1.4.2 build 410. The ZIP entries match the loose `Mods` files. The My Winter Car asset pack is byte-for-byte identical to the 1.3.0 pack for that build.
- On the build machine, the median My Winter Car asset bake dropped from 2.44 s to 1.73 s over three runs per version. At runtime, the mod creates only the chosen surround mesh and reuses steady temperature readouts. The heat controller averaged under 1 µs per simulated frame in the isolated Unity timing loop.

The author playtested 1.4.0 in both games and confirmed it worked. After adopting the final filenames, the same mesh bytes passed another 41 isolated checks in My Summer Car and 46 in My Winter Car. The [release brief](release-1.4.0.md) records the player-facing features, install layout, and material for the Nexus listings.

### Earlier versions

The refreshed 1.3.0 package passed 135 isolated Unity checks on Steam build `27330002`. A bake from build `27296490` loaded on the newer scene and logged both changed batches. Both swing directions restored a walkable opening. Changing a single garage-wall vertex in a test copy caused the doorway to reject the wall and the entryway lamp still operated. A further 43 checks passed on build `27296490` with the legacy `GDR1` asset.

Version 1.3.0 passed 92 deterministic thermal checks and 90 isolated Unity checks on Steam build `27311178`. The Unity runs covered the switch's pick ray, the stock fixture lighting up, both optional lighting circuits, both heat routes, early extinguishing, kitchen-only damage and partial and full burned saves. A fixed 240 × 240 software render measured 32.8 ms with the entryway light off and 33.4 ms with it on. The bound heat controller averaged under 1 µs per simulated frame. Check the switch placement, shadows and frame rate on the target hardware during the playthrough.

The 1.2.0 kitchen-fire revision passed 78 isolated Unity checks on Steam build `27311178`. They covered both door swings, early kitchen extinguishing, bathroom fire spreading into the kitchen, the Pantry lamp after loss of its WC donors, and loading saves with and without permanent kitchen damage. The charred frame appeared at the start of permanent kitchen damage and rendered on both sides when loading a burned save. The passage stayed walkable in both directions.

Version 1.2.0 was built against Steam build `27311178`. Isolated Unity checks exercised the MSCLoader settings, live signed readings with heat exchange off, room-specific native ignition, the 75 m fire limit and rejection of all six room choices on a loaded burned save. The thermal regression checks covered both door routes and the new speed range.

Version 1.1.0 passed 39 automated Unity checks per configuration on Steam build `27311178` with the Garage swing and `27296490` with the Pantry swing. The checks exercised the normal MSCLoader load hook, native door transitions, separate room effects, settings, stock heating and cooling opposition, and fire teardown. The release ZIP and loose `Mods` folder contain the same DLL and mesh pack.

Version 1.0.0 passed 53 intact-house checks and 78 fire and settings checks in isolated copies of Steam build `27296490`. The fire checks covered early extinguishing, in-place conversion, destruction of the donor room, partial and full burned saves, the later reveal of the kitchen debris, and traversal in both directions. A separate Proton run loaded the fully burned save through Continue and MSCLoader’s normal `PostLoad` hook. Before-and-after views from two garage-side angles confirmed that the face covers the gap at the sill.

Manual playtesting passed in the isolated copy and the regular installation. A kitchen-origin fire in the regular installation converted the doorway when the kitchen and Pantry took damage during an unsaved run.
