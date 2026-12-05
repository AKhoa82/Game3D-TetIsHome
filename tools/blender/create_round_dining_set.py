"""Create a dark brown round wood dining table with six matching chairs.

Run with Blender:
    blender --background --python create_round_dining_set.py -- --output FOLDER
Exports RoundWoodDiningSet.blend, RoundWoodDiningSet.fbx, and wood grain PNG.
The floor is Z=0 and dimensions are in metres.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy


def create_wood_texture(path, size=512):
    image = bpy.data.images.new("RoundDining_WoodGrain", width=size, height=size, alpha=False)
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    pixels = [0.0] * (size * size * 4)
    for y in range(size):
        v = y / size
        for x in range(size):
            u = x / size
            waviness = 0.018 * math.sin(v * 22 + u * 7) + 0.009 * math.sin(v * 47)
            broad = math.sin((u + waviness) * math.tau * 29 + 0.45 * math.sin(v * 15))
            fine = math.sin((u + waviness * 0.6) * math.tau * 83)
            knot = math.exp(-((u - 0.69) ** 2 / 0.012 + (v - 0.43) ** 2 / 0.045))
            contour = math.sin(math.sqrt((u - 0.69) ** 2 + (v - 0.43) ** 2) * 165)
            tone = 0.92 + 0.055 * broad + 0.018 * fine + 0.035 * knot * contour
            index = 4 * (y * size + x)
            pixels[index:index + 4] = (
                max(0.02, 0.26 * tone),
                max(0.01, 0.10 * tone),
                max(0.005, 0.047 * tone),
                1.0,
            )
    image.pixels.foreach_set(pixels)
    image.save()
    return image


def material(name, color, roughness=0.56, image=None):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    if image is not None:
        texture = mat.node_tree.nodes.new("ShaderNodeTexImage")
        texture.image = image
        mat.node_tree.links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def finish(obj, mat, bevel=0.0, smooth=False):
    obj.data.materials.append(mat)
    if bevel:
        modifier = obj.modifiers.new("Soft wood edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 3
        obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    if smooth:
        for polygon in obj.data.polygons:
            polygon.use_smooth = True
    return obj


def box(name, xyz, size, mat, bevel=0.004):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, mat, bevel)


def cylinder(name, xyz, radius, depth, mat, vertices=64, bevel=0.01):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius,
                                        depth=depth, location=xyz)
    obj = bpy.context.object
    obj.name = name
    return finish(obj, mat, bevel, smooth=True)


def chair(name, wood, dark):
    chair_root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(chair_root)
    before = set(bpy.context.scene.objects)

    # Square seat, four slightly tapered legs, and a broad curved back panel.
    box(name + "_seat", (0, 0, 0.465), (0.43, 0.43, 0.037), wood, 0.014)
    box(name + "_seat_apron_front", (0, -0.17, 0.414), (0.36, 0.025, 0.075), dark)
    box(name + "_seat_apron_left", (-0.17, 0, 0.414), (0.025, 0.34, 0.075), dark)
    box(name + "_seat_apron_right", (0.17, 0, 0.414), (0.025, 0.34, 0.075), dark)
    for side, x in (("left", -0.175), ("right", 0.175)):
        front = box(f"{name}_{side}_front_leg", (x, -0.17, 0.225),
                    (0.042, 0.045, 0.45), dark, 0.006)
        front.rotation_euler.x = math.radians(-3)
        back = box(f"{name}_{side}_back_post", (x, 0.17, 0.515),
                   (0.045, 0.045, 1.01), dark, 0.006)
        back.rotation_euler.x = math.radians(5)
    box(name + "_front_stretcher", (0, -0.17, 0.19), (0.34, 0.023, 0.025), dark)
    box(name + "_back_stretcher", (0, 0.17, 0.21), (0.34, 0.023, 0.025), dark)
    # A gently arched top rail follows the shape of the photo's chair backs.
    panel = box(name + "_back_panel", (0, 0.179, 0.805),
                (0.355, 0.025, 0.22), wood, 0.013)
    panel.rotation_euler.x = math.radians(5)
    top = box(name + "_arched_top_rail", (0, 0.185, 0.925),
              (0.38, 0.033, 0.027), dark, 0.012)
    top.rotation_euler.x = math.radians(5)
    for x in (-0.11, 0, 0.11):
        top_nub = cylinder(f"{name}_back_detail_{x}", (x, 0.185, 0.946),
                           0.011, 0.018, dark, 12, 0.002)
        top_nub.rotation_euler.x = math.radians(5)

    for obj in set(bpy.context.scene.objects) - before:
        obj.parent = chair_root
    return chair_root


def build(output):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    texture = create_wood_texture(output / "RoundDining_WoodGrain.png")
    wood = material("Round dining dark wood grain", (0.29, 0.12, 0.055), image=texture)
    dark = material("Round dining walnut frame", (0.19, 0.075, 0.03), roughness=0.62)
    edge = material("Round dining polished edge", (0.25, 0.10, 0.042), roughness=0.38)

    set_root = bpy.data.objects.new("RoundWoodDiningSet", None)
    bpy.context.collection.objects.link(set_root)
    table_root = bpy.data.objects.new("RoundTable", None)
    bpy.context.collection.objects.link(table_root)
    before = set(bpy.context.scene.objects)

    cylinder("Table_round_top", (0, 0, 0.755), 0.735, 0.055, wood, 96, 0.014)
    cylinder("Table_edge_band", (0, 0, 0.731), 0.737, 0.017, edge, 96, 0.008)
    cylinder("Table_under_apron", (0, 0, 0.685), 0.57, 0.095, dark, 64, 0.009)
    for sx in (-1, 1):
        for sy in (-1, 1):
            leg = box(f"Table_leg_{sx}_{sy}", (sx * 0.39, sy * 0.39, 0.352),
                      (0.075, 0.075, 0.68), dark, 0.008)
            leg.rotation_euler.x = math.radians(sy * 2.5)
            leg.rotation_euler.y = math.radians(-sx * 2.5)
    box("Table_center_cross_x", (0, 0, 0.19), (0.83, 0.045, 0.046), dark)
    box("Table_center_cross_y", (0, 0, 0.19), (0.045, 0.83, 0.046), dark)
    for obj in set(bpy.context.scene.objects) - before:
        obj.parent = table_root
    table_root.parent = set_root

    for index in range(6):
        angle = index * math.tau / 6 + math.pi / 6
        chair_root = chair(f"Chair_{index + 1:02d}", wood, dark)
        chair_root.location = (1.105 * math.cos(angle), 1.105 * math.sin(angle), 0)
        chair_root.rotation_euler.z = angle - math.pi / 2
        chair_root.parent = set_root
    return set_root


def export(output):
    output.mkdir(parents=True, exist_ok=True)
    build(output)
    blend_path = output / "RoundWoodDiningSet.blend"
    fbx_path = output / "RoundWoodDiningSet.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(fbx_path), use_selection=True,
                             object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
                             path_mode="COPY", embed_textures=True)
    print("Created", fbx_path)
    print("Created", output / "RoundDining_WoodGrain.png")


if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=Path.home() / "TetIsHome_Furniture")
    export(parser.parse_args(arguments).output)
