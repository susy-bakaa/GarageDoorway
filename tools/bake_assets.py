# Copyright (C) 2026 susy_baka
# Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

"""Build Garage Doorway's mesh data from a local game installation."""

import argparse
from pathlib import Path
import struct
import sys
from tempfile import TemporaryDirectory

sys.dont_write_bytecode = True

from bake import bake_scene, load_scene
from bake_lamp import bake_lamp


PACK_NAMES = {
    "mywintercar_Data": "GarageDoorwayMWC.bin",
    "mysummercar_Data": "GarageDoorwayMSC.bin",
}


def find_game_data(game_dir: Path) -> Path:
    game_dir = game_dir.resolve()
    candidates = [game_dir / name for name in PACK_NAMES]
    matches = [path for path in candidates if path.is_dir()]
    if len(matches) != 1:
        raise ValueError(f"Expected a My Winter Car or My Summer Car installation at {game_dir}")
    return matches[0]


def bake_asset_file(game_data: Path, destination: Path) -> None:
    scene, layout = load_scene(game_data)
    destination.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="garage-doorway-assets-", dir=destination.parent) as scratch:
        scratch_dir = Path(scratch)
        doorway, trim, lamp = (scratch_dir / f"{name}.bin" for name in ("doorway", "trim", "lamp"))
        bake_scene(scene, layout, doorway, trim)
        bake_lamp(scene, layout, lamp)

        sections = [path.read_bytes() for path in (doorway, trim, lamp)]
        asset_file = scratch_dir / "packed.bin"
        with asset_file.open("wb") as output:
            output.write(struct.pack("<4sIII", b"GWD1", *(len(section) for section in sections)))
            for section in sections:
                output.write(section)
        asset_file.replace(destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", required=True, type=Path, help="My Winter Car or My Summer Car installation folder")
    parser.add_argument("--output", required=True, type=Path, help="Path for the generated game mesh pack")
    args = parser.parse_args()
    try:
        bake_asset_file(find_game_data(args.game), args.output)
    except (OSError, ValueError) as error:
        parser.exit(1, f"Asset bake failed: {error}\n")
    print(f"Wrote {args.output.resolve()}")
