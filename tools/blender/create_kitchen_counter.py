"""Make a Vietnamese home kitchen counter with brown wood cabinets and a two-burner gas hob.

Run in Blender's Scripting workspace, or:
    blender --background --python create_kitchen_counter.py -- --output C:/your/folder

Exports KitchenCounter_GasStove.blend and KitchenCounter_GasStove.fbx.
The script starts from an empty Blender scene and does not edit Unity scenes.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy


def mat(name, color, metallic=0.0, roughness=0.45):
    result = bpy.data.materials.new(name)
    result.diffuse_color = (*color, 1)
    result.use_nodes = True
    shader = result.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return result


def finish(obj, material, bevel=0.0, smooth=False):
    obj.data.materials.append(material)
    if bevel:
        edge = obj.modifiers.new("Rounded edges", "BEVEL")
        edge.width = bevel
        edge.segments = 3
        obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    if smooth:
        for polygon in obj.data.polygons:
            polygon.use_smooth = True
    return obj


def box(name, position, dimensions, material, bevel=0.005):
    bpy.ops.mesh.primitive_cube_add(size=1, location=position)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, material, bevel)


def cylinder(name, position, radius, depth, material, bevel=0.002,
             vertices=32, rotation=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius,
                                        depth=depth, location=position)
    obj = bpy.context.object
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    return finish(obj, material, bevel, smooth=True)


def ring(name, position, radius, thickness, material):
    bpy.ops.mesh.primitive_torus_add(major_segments=48, minor_segments=8,
                                     location=position, major_radius=radius,
                                     minor_radius=thickness)
    obj = bpy.context.object
    obj.name = name
    return finish(obj, material, smooth=True)


def make_burner(name, x, y, materials):
    steel = materials["steel"]
    iron = materials["iron"]
    black = materials["black"]
    cylinder(f"{name}_steel_seat", (x, y, 0.916), 0.162, 0.012, steel)
    ring(f"{name}_rim", (x, y, 0.927), 0.137, 0.007, steel)
    cylinder(f"{name}_burner_head", (x, y, 0.932), 0.112, 0.023, iron)
    cylinder(f"{name}_burner_cap", (x, y, 0.949), 0.075, 0.012, black)
    for index in range(24):
        angle = index * math.tau / 24
        cylinder(f"{name}_gas_port_{index:02d}",
                 (x + 0.099 * math.cos(angle), y + 0.099 * math.sin(angle), 0.946),
                 0.0035, 0.002, black, bevel=0, vertices=8)
    for index in range(4):
        angle = math.pi / 4 + index * math.pi / 2
        support = box(f"{name}_pot_support_{index + 1}",
                      (x + 0.12 * math.cos(angle), y + 0.12 * math.sin(angle), 0.965),
                      (0.17, 0.026, 0.025), iron, 0.004)
        support.rotation_euler.z = angle
        cylinder(f"{name}_support_tip_{index + 1}",
                 (x + 0.18 * math.cos(angle), y + 0.18 * math.sin(angle), 0.97),
                 0.016, 0.012, iron, vertices=12)


def cabinet_door(index, x, materials):
    brown = materials["brown"]
    inset = materials["brown_light"]
    frame = materials["cream"]
    handle = materials["handle"]
    box(f"Cabinet_{index}_cream_frame", (x, -0.316, 0.395),
        (0.626, 0.027, 0.604), frame, 0.008)
    box(f"Cabinet_{index}_brown_door", (x, -0.335, 0.395),
        (0.576, 0.018, 0.552), brown, 0.010)
    box(f"Cabinet_{index}_inset_panel", (x, -0.346, 0.387),
        (0.494, 0.005, 0.444), inset, 0.005)
    hinge_side = -1 if index % 2 else 1
    handle_x = x + hinge_side * 0.22
    cylinder(f"Cabinet_{index}_handle", (handle_x, -0.363, 0.61),
             0.010, 0.016, handle, rotation=(math.pi / 2, 0, 0), vertices=20)
    for z in (0.16, 0.63):
        box(f"Cabinet_{index}_hinge_{z}", (x - hinge_side * 0.292, -0.354, z),
            (0.012, 0.012, 0.055), frame, 0.002)


def build():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    materials = {
        "cream": mat("Cabinet dark walnut frame", (0.18, 0.075, 0.025), roughness=0.68),
        "brown": mat("Cabinet warm brown wood", (0.27, 0.115, 0.045), roughness=0.64),
        "brown_light": mat("Cabinet lighter wood inset", (0.34, 0.16, 0.075), roughness=0.7),
        "counter": mat("Dark stone countertop", (0.18, 0.21, 0.22), roughness=0.43),
        "counter_edge": mat("Countertop edge", (0.31, 0.33, 0.31), roughness=0.54),
        "steel": mat("Brushed steel", (0.46, 0.48, 0.47), metallic=0.78, roughness=0.3),
        "iron": mat("Seasoned cast iron", (0.055, 0.06, 0.065), metallic=0.48, roughness=0.56),
        "black": mat("Black enamel hob", (0.025, 0.03, 0.033), metallic=0.2, roughness=0.35),
        "handle": mat("Aged brass handles", (0.47, 0.33, 0.15), metallic=0.7, roughness=0.4),
        "ivory": mat("Small ivory markings", (0.82, 0.77, 0.65), roughness=0.7),
        "wood": mat("Chopping board wood", (0.50, 0.28, 0.13), roughness=0.77),
    }

    # 2.8 m wide fitted cabinet; back at +Y, front at -Y, floor at Z=0.
    box("Cabinet_main_body", (0, 0, 0.42), (2.76, 0.60, 0.73), materials["cream"], 0.016)
    box("Cabinet_recessed_toe_kick", (0, -0.26, 0.065),
        (2.66, 0.035, 0.13), materials["counter_edge"], 0.005)
    box("Cabinet_front_rail", (0, -0.318, 0.746),
        (2.72, 0.035, 0.08), materials["cream"], 0.006)
    box("Cabinet_left_side", (-1.379, -0.01, 0.41),
        (0.028, 0.62, 0.76), materials["cream"], 0.004)
    box("Cabinet_right_side", (1.379, -0.01, 0.41),
        (0.028, 0.62, 0.76), materials["cream"], 0.004)
    for index, x in enumerate((-1.02, -0.34, 0.34, 1.02), 1):
        cabinet_door(index, x, materials)
    for x in (-0.68, 0, 0.68):
        box(f"Cabinet_vertical_divider_{x}", (x, -0.349, 0.39),
            (0.030, 0.030, 0.64), materials["cream"], 0.002)

    box("Stone_countertop", (0, 0, 0.835),
        (2.84, 0.67, 0.055), materials["counter"], 0.012)
    box("Stone_countertop_front_edge", (0, -0.342, 0.823),
        (2.84, 0.016, 0.063), materials["counter_edge"], 0.005)
    box("Stone_rear_splash_guard", (0, 0.317, 0.929),
        (2.84, 0.029, 0.16), materials["counter_edge"], 0.008)

    # Compact recessed gas stove on the right side of the counter.
    box("Two_burner_hob_frame", (0.57, -0.01, 0.872),
        (1.29, 0.53, 0.028), materials["steel"], 0.014)
    box("Two_burner_black_glass", (0.57, -0.01, 0.891),
        (1.255, 0.50, 0.014), materials["black"], 0.012)
    make_burner("Burner_left", 0.28, 0.035, materials)
    make_burner("Burner_right", 0.86, 0.035, materials)
    for index, x in enumerate((0.28, 0.86), 1):
        cylinder(f"Hob_control_{index}_socket", (x, -0.209, 0.907),
                 0.044, 0.008, materials["steel"])
        cylinder(f"Hob_control_{index}_knob", (x, -0.209, 0.925),
                 0.034, 0.029, materials["black"], bevel=0.004)
        box(f"Hob_control_{index}_white_mark", (x, -0.209, 0.942),
            (0.005, 0.021, 0.003), materials["ivory"], 0.001)

    # A detachable-looking board and small canisters add the lived-in kitchen feel.
    board = box("Wooden_chopping_board", (-0.91, -0.03, 0.879),
                (0.55, 0.36, 0.028), materials["wood"], 0.018)
    board.rotation_euler.z = math.radians(-8)
    for index, x in enumerate((-1.16, -0.99, -0.82), 1):
        cylinder(f"Seasoning_jar_{index}", (x, 0.226, 0.927),
                 0.049, 0.13, materials["brown_light"], bevel=0.006)
        cylinder(f"Seasoning_jar_{index}_lid", (x, 0.226, 1.000),
                 0.054, 0.018, materials["handle"], bevel=0.003)

    root = bpy.data.objects.new("KitchenCounter_GasStove", None)
    bpy.context.collection.objects.link(root)
    for obj in list(bpy.context.scene.objects):
        if obj != root:
            obj.parent = root
    return root


def export(output):
    output.mkdir(parents=True, exist_ok=True)
    blend_path = output / "KitchenCounter_GasStove.blend"
    fbx_path = output / "KitchenCounter_GasStove.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path), use_selection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
    )
    print("Created", blend_path)
    print("Created", fbx_path)


if __name__ == "__main__":
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=Path.home() / "TetIsHome_GasStove")
    options = parser.parse_args(arguments)
    build()
    export(options.output)
