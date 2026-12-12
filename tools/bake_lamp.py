# Copyright (C) 2026 susy_baka
# Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

"""Extract the stock hallway WC fixture from the measured scene's static batch."""

import argparse
from pathlib import Path
import struct
import sys

import numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler

sys.dont_write_bytecode = True
from bake import load_scene, local_matrix, write_floats


def bake_lamp(scene, layout, destination):
    fixture = scene.objects[layout.wc_fixture].read()
    components = [scene.objects[ref.m_PathID] for _, ref in fixture.m_Component]
    by_type = {component.type.name: component for component in components}
    renderer = by_type["MeshRenderer"].read()
    source = by_type["MeshFilter"].read().m_Mesh
    if fixture.m_Name != "toilet_lamp 3" or source.m_FileID or renderer.m_SubsetIndices != [layout.wc_subset]:
        raise ValueError("The stock WC fixture batch changed.")

    transform_id = by_type["Transform"].path_id
    world = np.eye(4)
    while transform_id:
        transform = scene.objects[transform_id].read()
        world = local_matrix(transform) @ world
        transform_id = transform.m_Father.m_PathID

    mesh = MeshHandler(source.read())
    mesh.process()
    faces = np.asarray(mesh.get_triangles()[layout.wc_subset])
    used, triangles = np.unique(faces.ravel(), return_inverse=True)
    if faces.shape != (172, 3) or len(used) != layout.wc_vertices:
        raise ValueError("The stock WC fixture topology changed.")

    temporary = destination.with_suffix(".tmp")
    try:
        with temporary.open("wb") as output:
            output.write(struct.pack("<iii", 0x31504D4C, len(used), 1 | 2 | 8))  # LMP1, normals, tangents, UV0
            write_floats(output, np.asarray(mesh.m_Vertices)[used] - world[:3, 3])
            write_floats(output, np.asarray(mesh.m_Normals)[used])
            write_floats(output, np.asarray(mesh.m_Tangents)[used])
            write_floats(output, np.asarray(mesh.m_UV0)[used])
            output.write(struct.pack("<i", len(triangles)))
            output.write(np.asarray(triangles, dtype="<u2").tobytes())
        temporary.replace(destination)
    finally:
        temporary.unlink(missing_ok=True)
    print(f"Wrote {destination}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    scene, layout = load_scene(args.game_data.resolve())
    bake_lamp(scene, layout, args.destination)
