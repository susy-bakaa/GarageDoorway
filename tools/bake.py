# Copyright (C) 2026 susy_baka
# Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

"""Bake the doorway geometry from a measured game installation."""

import argparse
from base64 import b64encode
from dataclasses import dataclass
from functools import lru_cache
import hashlib
from pathlib import Path
import struct

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler


@dataclass(frozen=True)
class SceneLayout:
    shared_assets_hash: str
    brick_wall: tuple[int, int, int, int]  # GameObject, renderer, combined mesh, subset
    garage_wall: tuple[int, int, int, int]
    wall_collider: tuple[int, int]  # GameObject, collider
    backing_box: int
    pantry_trim: tuple[int, int, int]  # Renderer, combined mesh, subset
    wc_fixture: int
    wc_subset: int = 88
    wc_vertices: int = 177
    wall_group: str = "Mesh"


SCENE_LAYOUTS = {
    # My Summer Car, Steam build 20171487
    "39e5c8f38edd83652325b403e06449eb6fe4e5c588e4dad2bf04b5c9ff406c31": SceneLayout(
        shared_assets_hash="fe5b01d51cb5d8438050909e0261bd0ca77f37e8d1fc359b34314fdd89c7bb0a",
        brick_wall=(3367, 73231, 4, 395),
        garage_wall=(25176, 79097, 8, 7),
        wall_collider=(1193, 91806),
        backing_box=7109,
        pantry_trim=(81817, 4, 432),
        wc_fixture=23962,
        wc_subset=10,
        wc_vertices=176,
        wall_group="MeshLOD",
    ),
    # Steam build 27264526
    "240d2a41646b912775b0e6e174d9c9d781b13933e8c7487790c37a32c247036e": SceneLayout(
        shared_assets_hash="00f1da8287d5ee744fe32aa5b0b748384bbf4923adfc41d3e5b84292deb21c70",
        brick_wall=(4288, 92912, 12, 29),
        garage_wall=(31802, 100295, 10, 17),
        wall_collider=(1529, 115270),
        backing_box=8998,
        pantry_trim=(103810, 12, 81),
        wc_fixture=30318,
    ),
    # Steam build 27296490
    "8f79227db12e8aa84aa5879598172f674eabfde731d0ecaea98a5eca3c97276c": SceneLayout(
        shared_assets_hash="e704d2c17bd06ba61838435e75c9fcfa3ca4739940df3afa171b65e8e6a66e05",
        brick_wall=(4283, 92904, 13, 29),
        garage_wall=(31756, 100289, 2, 17),
        wall_collider=(1505, 115269),
        backing_box=8994,
        pantry_trim=(103811, 13, 81),
        wc_fixture=30276,
    ),
    # Steam build 27311178
    "4eb13cfd5563ca8672d08b62c4b768112f5b2f7e6d32c18a9f9c0e3babfbcfcb": SceneLayout(
        shared_assets_hash="82902d9c7f8cc8ac67cd18d1e63a801f788115bbfcb22f01495226814bebc844",
        brick_wall=(4273, 92911, 17, 29),
        garage_wall=(31769, 100278, 4, 17),
        wall_collider=(1519, 115268),
        backing_box=9016,
        pantry_trim=(103807, 17, 81),
        wc_fixture=30287,
    ),
    # Steam build 27330002
    "a834fdb699e87dedd1901adbd62d0e2f5aa2d59e4a04083cae65061c3ffcfe93": SceneLayout(
        shared_assets_hash="853c34e0c971d9de1bea56c681b02537316d1f9a18f51e2da47f0f2413fc11e8",
        brick_wall=(4287, 92905, 1, 103),
        garage_wall=(31755, 100282, 20, 17),
        wall_collider=(1530, 115269),
        backing_box=8996,
        pantry_trim=(103811, 1, 156),
        wc_fixture=30282,
    ),
    # Steam build 27382459
    "18bd3770833f9235cbb7cf05797373af82aaa4c422f944261c7c215f75a41f74": SceneLayout(
        shared_assets_hash="0b27e3f785c22f9d9f8a2743405e5bf16d502929db2cf4eb19d3c20194ada9fe",
        brick_wall=(4278, 92933, 15, 247),
        garage_wall=(31797, 100323, 4, 11),
        wall_collider=(1504, 115309),
        backing_box=9018,
        pantry_trim=(103839, 3, 0),
        wc_fixture=30322,
    ),
    # Steam build 27412539
    "2bf44ba1050ec0bb09bb4ae5e7989c3cd415e82925c06f6be20c500f8dcbed1a": SceneLayout(
        shared_assets_hash="02e26eba30960b3c7aeb6ecf9b746b9c7c90eba560a2963bddab206de84d3111",
        brick_wall=(4276, 92936, 14, 61),
        garage_wall=(31833, 100321, 11, 17),
        wall_collider=(1521, 115313),
        backing_box=8988,
        pantry_trim=(103843, 14, 104),
        wc_fixture=30326,
        wc_subset=97,
    ),
}

FLOOR = -0.57382
HEAD = 1.50
JAMB_LOW, JAMB_HIGH = 6.05, 6.91
CHANNELS = (
    ("m_Normals", 3, 1),
    ("m_Tangents", 4, 2),
    ("m_Colors", 4, 4),
    ("m_UV0", 2, 8),
    ("m_UV1", 2, 16),
    ("m_UV2", 2, 32),
    ("m_UV3", 2, 64),
)


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def load_scene(game_data):
    level = game_data / "level2"
    layout = SCENE_LAYOUTS.get(sha256(level))
    if layout is None:
        raise ValueError(f"{level} does not match a measured Garage Doorway scene.")
    if sha256(game_data / "sharedassets3.assets") != layout.shared_assets_hash:
        raise ValueError("sharedassets3.assets does not match the measured game scene.")
    return UnityPy.load(str(level)).files[str(level)], layout


def xyz(vector):
    return np.array([vector.x, vector.y, vector.z])


def local_matrix(transform):
    x, y, z, w = (transform.m_LocalRotation.x, transform.m_LocalRotation.y,
                  transform.m_LocalRotation.z, transform.m_LocalRotation.w)
    rotation = np.array([
        [1 - 2 * (y*y + z*z), 2 * (x*y - z*w), 2 * (x*z + y*w)],
        [2 * (x*y + z*w), 1 - 2 * (x*x + z*z), 2 * (y*z - x*w)],
        [2 * (x*z - y*w), 2 * (y*z + x*w), 1 - 2 * (x*x + y*y)],
    ])
    matrix = np.eye(4)
    matrix[:3, :3] = rotation @ np.diag(xyz(transform.m_LocalScale))
    matrix[:3, 3] = xyz(transform.m_LocalPosition)
    return matrix


def write_floats(output, values):
    output.write(np.asarray(values, dtype="<f4").tobytes())


def write_string(output, value):
    encoded = value.encode("utf-8")
    # These verified scene names fit in one byte of BinaryReader's 7-bit length.
    if len(encoded) >= 128:
        raise ValueError(f"Unexpectedly long scene or mesh name: {value}")
    output.write(bytes([len(encoded)]))
    output.write(encoded)


def clip(polygon, axis, plane, direction):
    """Split a polygon and interpolate every vertex channel at each cut point."""
    inside, outside = [], []
    previous = polygon[-1]
    previous_d = (previous[1][axis] - plane) * direction
    for current in polygon:
        current_d = (current[1][axis] - plane) * direction
        if (previous_d < 0) != (current_d < 0):
            fraction = previous_d / (previous_d - current_d)
            intersection = tuple(a + (b - a) * fraction for a, b in zip(previous, current))
            inside.append(intersection)
            outside.append(intersection)
        (inside if current_d >= 0 else outside).append(current)
        previous, previous_d = current, current_d
    return inside, outside


def triangles_outside_opening(polygon):
    # The input is a verified vertical face. Existing floors never enter this function.
    for axis, plane, direction in (
        (1, FLOOR - 0.001, 1), (1, HEAD, -1), (2, JAMB_LOW, 1), (2, JAMB_HIGH, -1),
    ):
        if len(polygon) < 3:
            return
        polygon, outside = clip(polygon, axis, plane, direction)
        for i in range(1, len(outside) - 1):
            triangle = (outside[0], outside[i], outside[i + 1])
            a, b, c = (vertex[1] for vertex in triangle)
            if np.linalg.norm(np.cross(b - a, c - a)) > 1e-8:
                yield triangle


def wall_fingerprint(mesh, triangles):
    vertex_data = mesh.m_VertexData
    data = bytes(vertex_data.m_DataSize)
    if (mesh.m_MeshCompression or not vertex_data.m_VertexCount or
            len(data) % vertex_data.m_VertexCount or
            any(channel.stream != 0 for channel in vertex_data.m_Channels if channel.dimension)):
        raise ValueError(f"Unexpected static wall vertex layout on {mesh.m_Name}")
    stride = len(data) // vertex_data.m_VertexCount
    channels = bytes(value for channel in vertex_data.m_Channels
                     for value in (channel.stream, channel.offset, channel.format, channel.dimension))
    layout = b64encode(struct.pack("<I", vertex_data.m_CurrentChannels) + channels)

    @lru_cache(maxsize=None)
    def vertex(index):
        return b64encode(data[index * stride:(index + 1) * stride])

    # Ignore batch offsets, vertex numbering and triangle order. Keep each triangle's winding.
    faces = []
    for triangle in triangles:
        a, b, c = map(vertex, triangle)
        faces.append(min(a + b + c, b + c + a, c + a + b))
    return hashlib.sha256(layout + b"".join(sorted(faces))).digest()


def write_mesh(output, name, matrix, source, subset, cut_faces, collision):
    handler = MeshHandler(source)
    handler.process()
    triangles = handler.get_triangles()[subset]

    original = np.asarray(handler.m_Vertices)
    if collision:
        local = original
        world = original @ matrix[:3, :3].T + matrix[:3, 3]
    else:
        world = original
        local = (original - matrix[:3, 3]) @ np.linalg.inv(matrix[:3, :3]).T

    arrays = [local]
    channel_flags = 0
    active_channels = []
    for field, width, flag in (() if collision else CHANNELS):
        values = getattr(handler, field, None)
        if values is None:
            continue
        data = np.asarray(values)
        if data.shape != (len(original), width):
            raise ValueError(f"Unexpected {field} format on {name}")
        if flag in (1, 2):
            data = data.copy()
            data[:, :3] = data[:, :3] @ matrix[:3, :3]
        arrays.append(data)
        active_channels.append((width, flag))
        channel_flags |= flag

    source_attributes = np.concatenate(arrays, axis=1)
    vertices = []
    indices = []
    reused = {}
    for number, face in enumerate(triangles):
        if number in cut_faces:
            points = [(source_attributes[index], world[index]) for index in face]
            if np.ptp([point[1][0] for point in points]) > 0.002:
                raise ValueError(f"The intended wall face changed on {name}")
            for triangle in triangles_outside_opening(points):
                for values, _ in triangle:
                    indices.append(len(vertices))
                    vertices.append(values)
            continue

        for index in face:
            if index not in reused:
                reused[index] = len(vertices)
                vertices.append(source_attributes[index])
            indices.append(reused[index])

    if max(cut_faces) >= len(triangles) or len(vertices) > 65535:
        raise ValueError(f"Unexpected triangle or vertex count on {name}")

    write_string(output, name)
    write_string(output, source.m_Name)
    output.write(struct.pack("<?iii", collision, len(original), len(source.m_SubMeshes), 1))
    write_floats(output, matrix[:3, :])
    if not collision:
        output.write(struct.pack("<i", subset))
        output.write(wall_fingerprint(source, triangles))
        # Keep the uncut world-space triangles for updates that change vertex channels.
        if not 1 <= len(triangles) <= 4096:
            raise ValueError(f"Unexpected reference triangle count on {name}")
        output.write(struct.pack("<i", len(triangles)))
        write_floats(output, world[np.asarray(triangles)])
    output.write(struct.pack("<ii", len(vertices), channel_flags))
    values = np.asarray(vertices)
    write_floats(output, values[:, :3])
    start = 3
    for width, flag in active_channels:
        channel = values[:, start:start + width]
        if flag == 4:
            output.write(np.rint(channel).astype("u1").tobytes())
        else:
            write_floats(output, channel)
        start += width
    output.write(struct.pack("<i", len(indices)))
    output.write(np.asarray(indices, dtype="<u2").tobytes())
    print(f"{name}: {len(triangles)} -> {len(indices)//3} triangles, {len(vertices)} vertices")


def write_box_and_threshold(output, matrix):
    # The stock box is one metre in each local dimension. Its world thickness,
    # height and length come from the transform. Preserve the same box outside the recess.
    write_floats(output, matrix[:3, :])
    inverse = np.linalg.inv(matrix)
    x = matrix[0, 3]
    low_y, high_y = sorted((inverse @ [x, y, JAMB_LOW, 1])[1] for y in (FLOOR, HEAD))
    low_z, high_z = sorted((inverse @ [x, FLOOR, z, 1])[2] for z in (JAMB_LOW, JAMB_HIGH))
    for minimum, maximum in (
        ((-.5, -.5, -.5), (.5, .5, low_z)),
        ((-.5, -.5, high_z), (.5, .5, .5)),
        ((-.5, -.5, low_z), (.5, low_y, high_z)),
        ((-.5, high_y, low_z), (.5, .5, high_z)),
    ):
        lo, hi = np.array(minimum), np.array(maximum)
        if np.any(hi <= lo):
            raise ValueError("The opening does not fit the backing collider.")
        write_floats(output, (lo + hi) / 2)
        write_floats(output, hi - lo)

    size_y = 0.045
    write_floats(output, [-14.1155, FLOOR + 0.004 - size_y / 2, (JAMB_LOW + JAMB_HIGH) / 2])
    write_floats(output, [0.199, size_y, JAMB_HIGH - JAMB_LOW])


def head_profile(opens_into_pantry):
    # Keep the existing fit above the door while the side jambs run straight.
    x = np.array([-14.205, -14.135, -14.1042, -14.096, -14.034])
    head = np.array([1.435, 1.431, 1.4275, 1.422, 1.422])
    if opens_into_pantry:
        # Mirror the head profile about the closed slab's center plane.
        x[1:-1] = -2 * 14.1195 - x[-2:0:-1]
        head = head[::-1]
    return x, head


def trim_surface(stock_positions, stock_uv, opens_into_pantry):
    source_x = [-12.93046, -12.80362]
    source_y = [-0.57382, -0.52901, 1.48136, 1.52618]
    source_z = [6.10937, 6.15419, 6.82985, 6.87467]
    x, head = head_profile(opens_into_pantry)
    # Fixed inner edges give each jamb one flat face and a straight sill joint.
    target_z = [6.033, 6.130, 6.830, 6.927]
    cuts = np.interp(x[1:-1], x[[0, -1]], source_x)

    # The stock faces meet within a few micrometres. Snap their shared edges to
    # the same coordinates before deforming so the surround and sill meet exactly.
    positions = stock_positions.copy()
    for axis, knots in enumerate((source_x, source_y, source_z)):
        values = positions[..., axis]
        for knot in knots:
            values[np.abs(values - knot) < 0.00002] = knot

    def reshape(position):
        px, py, pz = position
        px = np.interp(px, source_x, x[[0, -1]])
        new_head = np.interp(px, x, head)
        return (px,
                np.interp(py, source_y, [FLOOR, FLOOR + .004, new_head, 1.520]),
                np.interp(pz, source_z, target_z))

    def bands(polygon):
        for cut in cuts:
            if len(polygon) < 3:
                return
            polygon, before = clip(polygon, 0, cut, 1)
            yield before
        yield polygon

    vertices, uv, normals, tangents = [], [], [], []
    for triangle, triangle_uv in zip(positions, stock_uv):
        for polygon in bands(list(zip(triangle_uv, triangle))):
            for index in range(1, len(polygon) - 1):
                a, b, c = polygon[0], polygon[index], polygon[index + 1]
                p = np.array([reshape(v[1]) for v in (a, b, c)])
                t = np.array([v[0] for v in (a, b, c)])
                edge1, edge2 = p[1:] - p[0]
                normal = np.cross(edge1, edge2)
                if np.linalg.norm(normal) < 1e-8:
                    continue
                normal /= np.linalg.norm(normal)
                tex1, tex2 = t[1:] - t[0]
                determinant = tex1[0] * tex2[1] - tex1[1] * tex2[0]
                tangent = (edge1 * tex2[1] - edge2 * tex1[1]) / determinant
                bitangent = (edge2 * tex1[0] - edge1 * tex2[0]) / determinant
                tangent /= np.linalg.norm(tangent)
                handedness = np.sign(np.dot(np.cross(normal, tangent), bitangent))
                vertices.extend(p)
                uv.extend(t)
                normals.extend([normal] * 3)
                tangents.extend([np.append(tangent, handedness)] * 3)
    return vertices, normals, tangents, uv


def write_trim(scene, destination, trim):
    renderer_id, mesh_id, subset = trim
    # The neighboring Pantry doorway's mitred casing, inner faces and sill are one stock mesh.
    faces = slice(160, 184)
    renderer = scene.objects[renderer_id].read()
    if renderer.m_SubsetIndices != [subset]:
        raise ValueError("The stock pantry trim static batch changed.")
    handler = MeshHandler(scene.objects[mesh_id].read())
    handler.process()
    indices = np.asarray(handler.get_triangles()[subset])[faces]
    stock_positions = np.asarray(handler.m_Vertices)[indices]
    stock_uv = np.asarray(handler.m_UV0)[indices]

    temporary = destination.with_suffix(".tmp")
    try:
        with temporary.open("wb") as output:
            output.write(struct.pack("<i", 0x324D5254))  # TRM2, garage swing then Pantry swing
            for opens_into_pantry in (False, True):
                surface = trim_surface(stock_positions, stock_uv, opens_into_pantry)
                output.write(struct.pack("<i", len(surface[0])))
                for channel in surface:
                    write_floats(output, channel)
        temporary.replace(destination)
    finally:
        temporary.unlink(missing_ok=True)
    print(f"Wrote {destination}")


def bake_scene(scene, layout, destination, trim_destination=None):
    # The measured triangle selections match all supported scene layouts.
    walls = f"YARD/Building/{layout.wall_group}"
    targets = (
        (f"{walls}/house_wall_brick", *layout.brick_wall, (24, 25, 26, 116, 117, 118)),
        (f"{walls}/house_wall_garage", *layout.garage_wall, (8, 9)),
        ("YARD/Building/Colliders/Collider1", *layout.wall_collider, None, 0, (349, 350, 441, 442)),
    )

    @lru_cache(maxsize=None)
    def world_matrix(transform_id):
        transform = scene.objects[transform_id].read()
        matrix = local_matrix(transform)
        parent = transform.m_Father.m_PathID
        return world_matrix(parent) @ matrix if parent else matrix

    def game_object_matrix(object_id):
        game_object = scene.objects[object_id].read()
        return world_matrix(game_object.m_Component[0][1].m_PathID)

    temporary = destination.with_suffix(".tmp")
    try:
        with temporary.open("wb") as output:
            output.write(struct.pack("<ii", 0x33524447, len(targets)))  # GDR3
            for name, object_id, component_id, combined, subset, cut_faces in targets:
                component = scene.objects[component_id].read()
                if combined is None:
                    source = component.m_Mesh.read()
                else:
                    if component.m_SubsetIndices != [subset]:
                        raise ValueError(f"Unexpected static batch on {name}")
                    source = scene.objects[combined].read()
                write_mesh(output, name, game_object_matrix(object_id), source, subset, cut_faces, combined is None)
            write_box_and_threshold(output, game_object_matrix(layout.backing_box))
        temporary.replace(destination)
    finally:
        temporary.unlink(missing_ok=True)
    print(f"Wrote {destination}")
    if trim_destination is not None:
        write_trim(scene, trim_destination, layout.pantry_trim)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game_data", type=Path)
    parser.add_argument("destination", type=Path)
    parser.add_argument("trim_destination", type=Path, nargs="?")
    args = parser.parse_args()
    scene, layout = load_scene(args.game_data.resolve())
    bake_scene(scene, layout, args.destination, args.trim_destination)
