# Copyright (C) 2026 susy_baka
# Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

"""Build and package Garage Doorway from local game installations."""

import argparse
from pathlib import Path
from shutil import copyfile
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree
from zipfile import ZIP_DEFLATED, ZipFile

sys.dont_write_bytecode = True

from bake_assets import PACK_NAMES, bake_asset_file, find_game_data


ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src" / "GarageDoorway" / "GarageDoorway.csproj"
DLL = Path("GarageDoorway.dll")
ASSETS = Path("Assets") / "GarageDoorway"


def build(game_dir: Path, output: Path, summer_game_dir: Path | None) -> None:
    game_data = find_game_data(game_dir)
    packs = [game_data]
    if summer_game_dir is not None:
        summer_data = find_game_data(summer_game_dir)
        if game_data.name != "mywintercar_Data" or summer_data.name != "mysummercar_Data":
            raise ValueError("For a two-game build, pass My Winter Car to --game and My Summer Car to --summer-game.")
        packs.append(summer_data)

    version = ElementTree.parse(PROJECT).findtext("./PropertyGroup/Version")
    output = output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    archive_path = output / f"GarageDoorway-{version}.zip"

    with TemporaryDirectory(prefix=".garage-doorway-", dir=output) as scratch:
        scratch_dir = Path(scratch)
        compiled = scratch_dir / "compiled"
        subprocess.run([
            "dotnet", "build", str(PROJECT), "--configuration", "Release",
            "--artifacts-path", str(scratch_dir / "build"), "--output", str(compiled),
            f"-p:GameManagedDir={game_data / 'Managed'}",
            "-p:DebugType=none",
        ], check=True)

        files = {}
        for data in packs:
            name = PACK_NAMES[data.name]
            asset_file = scratch_dir / name
            bake_asset_file(data, asset_file)
            files[ASSETS / name] = asset_file

        license_file = scratch_dir / "LICENSE"
        copyfile(ROOT / "LICENSE", license_file)
        files[ASSETS / license_file.name] = license_file
        files[DLL] = compiled / DLL
        archive = scratch_dir / archive_path.name
        with ZipFile(archive, "w", compression=ZIP_DEFLATED, compresslevel=9) as package:
            for relative, source in files.items():
                package.write(source, relative.as_posix())
        with ZipFile(archive) as package:
            if package.testzip() is not None:
                raise OSError("Could not verify the finished archive.")

        for relative, staged in files.items():
            destination = output / "Mods" / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            staged.replace(destination)
        archive.replace(archive_path)

    print(f"Release ZIP: {archive_path}")
    print(f"Loose test files: {output / 'Mods'}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", required=True, type=Path, help="My Winter Car or My Summer Car installation folder")
    parser.add_argument("--summer-game", type=Path, help="Include My Summer Car assets with a My Winter Car build")
    parser.add_argument("--output", type=Path, default=ROOT / "dist", help="Package staging folder")
    args = parser.parse_args()
    try:
        build(args.game, args.output, args.summer_game)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Build failed: {error}\n")
