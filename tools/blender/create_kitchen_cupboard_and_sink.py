"""Build separate brown-wood dish cupboard and matching kitchen sink FBX models.

Blender: blender --background --python create_kitchen_cupboard_and_sink.py -- --output FOLDER
The two models use metres, with the floor at Z=0 and the front facing -Y.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, rgb, metallic=0, roughness=0.55, alpha=1, transmission=0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, alpha)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, alpha)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    bsdf.inputs["Transmission Weight"].default_value = transmission
    if alpha < 1:
        mat.surface_render_method = "DITHERED"
    return mat


WOOD = material("Kitchen warm brown wood", (0.27, 0.115, 0.045), roughness=0.64)
WALNUT = material("Kitchen dark walnut frame", (0.18, 0.075, 0.025), roughness=0.68)
WOOD_LIGHT = material("Kitchen lighter wood panel", (0.34, 0.16, 0.075), roughness=0.70)
STONE = material("Kitchen gray stone countertop", (0.18, 0.21, 0.22), roughness=0.43)
STONE_EDGE = material("Kitchen countertop edge", (0.31, 0.33, 0.31), roughness=0.54)
STEEL = material("Kitchen brushed steel", (0.46, 0.48, 0.47), metallic=0.78, roughness=0.3)
BRASS = material("Kitchen aged brass", (0.47, 0.33, 0.15), metallic=0.7, roughness=0.4)
CERAMIC = material("Kitchen ivory ceramic", (0.78, 0.75, 0.66), roughness=0.28)
CERAMIC_BLUE = material("Kitchen blue ceramic accent", (0.10, 0.21, 0.27), roughness=0.35)
GLASS = material("Kitchen clear glass", (0.60, 0.75, 0.78), roughness=0.12, alpha=0.18, transmission=0.82)
WATER = material("Kitchen sink water", (0.11, 0.22, 0.24), roughness=0.13, alpha=0.75)


def finish(obj, mat, bevel=0.0, smooth=False):
    obj.data.materials.append(mat)
    if bevel:
        modifier = obj.modifiers.new("Soft edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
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


def cylinder(name, xyz, radius, depth, mat, vertices=24, bevel=0.002, rotation=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=xyz)
    obj = bpy.context.object
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    return finish(obj, mat, bevel, smooth=True)


def torus(name, xyz, major, minor, mat):
    bpy.ops.mesh.primitive_torus_add(major_segments=32, minor_segments=8,
                                    major_radius=major, minor_radius=minor, location=xyz)
    return finish(bpy.context.object, mat, smooth=True)


def curved_tube(name, points, radius, mat):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.resolution_u = 12
    curve.bevel_depth = radius
    curve.bevel_resolution = 3
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for point, xyz in zip(spline.points, points):
        point.co = (*xyz, 1)
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.convert(target="MESH")
    obj.select_set(False)
    return obj


def plate_stack(name, x, y, z, count=4):
    for i in range(count):
        level = z + i * 0.024
        cylinder(f"{name}_plate_{i+1}", (x, y, level), 0.119, 0.014, CERAMIC, 32, 0.004)
        torus(f"{name}_blue_rim_{i+1}", (x, y, level + 0.009), 0.105, 0.003, CERAMIC_BLUE)


def bowl(name, x, y, z, radius=0.12):
    cylinder(name + "_base", (x, y, z), radius * 0.75, 0.055, CERAMIC, 32, 0.012)
    torus(name + "_lip", (x, y, z + 0.029), radius, 0.010, CERAMIC)
    cylinder(name + "_inner", (x, y, z + 0.032), radius * 0.80, 0.002, CERAMIC_BLUE, 32, 0)


def cupboard():
    # Freestanding 1.3 m wood cupboard; upper glass doors, lower open dish shelves.
    box("Cupboard_left_post", (-0.625, 0, 0.96), (0.05, 0.47, 1.86), WALNUT)
    box("Cupboard_right_post", (0.625, 0, 0.96), (0.05, 0.47, 1.86), WALNUT)
    box("Cupboard_back", (0, 0.208, 0.94), (1.22, 0.025, 1.80), WOOD)
    box("Cupboard_top", (0, 0, 1.89), (1.35, 0.51, 0.045), WALNUT)
    box("Cupboard_base", (0, 0, 0.08), (1.29, 0.48, 0.065), WALNUT)
    for z in (0.29, 0.68, 1.08, 1.43):
        box(f"Cupboard_shelf_{z}", (0, 0, z), (1.25, 0.43, 0.028), WOOD_LIGHT)
    box("Cupboard_upper_header", (0, -0.22, 1.82), (1.28, 0.035, 0.065), WALNUT)
    box("Cupboard_upper_middle", (0, -0.22, 1.25), (1.28, 0.035, 0.045), WALNUT)
    box("Cupboard_center_mullion", (0, -0.225, 1.535), (0.033, 0.04, 0.52), WALNUT)
    for side, x in (("left", -0.31), ("right", 0.31)):
        # Thin actual glass pane behind wood stiles, visible dishes inside.
        box(f"{side}_door_glass", (x, -0.231, 1.535), (0.55, 0.006, 0.46), GLASS, 0)
        for offset in (-0.285, 0.285):
            box(f"{side}_door_side_{offset}", (x + offset, -0.245, 1.535),
                (0.035, 0.042, 0.55), WALNUT)
        for z in (1.275, 1.795):
            box(f"{side}_door_rail_{z}", (x, -0.245, z), (0.60, 0.042, 0.035), WALNUT)
        box(f"{side}_door_midrail", (x, -0.245, 1.535), (0.60, 0.035, 0.022), WOOD)
        cylinder(f"{side}_door_knob", (0.055 if side == "right" else -0.055, -0.278, 1.48),
                 0.016, 0.028, BRASS, rotation=(math.pi/2, 0, 0))
    # Visible serving dishes in glass cabinet and on open lower shelves.
    plate_stack("Upper_left", -0.31, 0.05, 1.464, 4)
    plate_stack("Upper_right", 0.31, 0.05, 1.464, 4)
    bowl("Top_ceramic_bowl", 0.40, 0.05, 1.115)
    plate_stack("Middle_left", -0.38, 0.05, 0.710, 5)
    plate_stack("Middle_right", 0.30, 0.05, 0.710, 5)
    bowl("Lower_left_bowl", -0.37, 0.05, 0.325)
    bowl("Lower_right_bowl", 0.34, 0.05, 0.325)
    cylinder("Chopstick_basket", (0.02, -0.06, 1.125), 0.045, 0.092, WOOD_LIGHT)
    for i in range(7):
        angle = i * math.tau / 7
        cylinder(f"Chopstick_{i+1}", (0.02 + 0.021*math.cos(angle), -0.06 + 0.021*math.sin(angle), 1.208),
                 0.003, 0.16, WALNUT, 8, 0)
    for x in (-0.54, 0.54):
        box(f"Cupboard_foot_{x}", (x, 0, 0.035), (0.09, 0.42, 0.07), WALNUT)


def sink():
    # The 2.02 m counter has a sink on the left and clear preparation space on the right.
    # Its 0.86 m work surface and 0.71 m depth match the gas stove counter.
    body = box("Sink_main_body", (0, 0, 0.42), (1.96, 0.60, 0.73), WALNUT, 0.014)
    box("Sink_toe_kick", (0, -0.26, 0.065), (1.88, 0.035, 0.13), STONE_EDGE)
    for index, x in enumerate((-0.64, 0.0, 0.64), 1):
        box(f"Sink_cabinet_door_{index}", (x, -0.326, 0.40), (0.60, 0.028, 0.57), WOOD)
        box(f"Sink_cabinet_inset_{index}", (x, -0.344, 0.40), (0.51, 0.008, 0.47), WOOD_LIGHT)
        cylinder(f"Sink_door_handle_{index}", (x + (0.22 if index != 2 else -0.22), -0.366, 0.62),
                 0.011, 0.02, BRASS, rotation=(math.pi/2, 0, 0))
    countertop = box("Sink_countertop", (0, 0, 0.835), (2.02, 0.67, 0.055), STONE, 0.012)
    box("Sink_countertop_front_edge", (0, -0.342, 0.823), (2.02, 0.016, 0.063), STONE_EDGE)
    box("Sink_rear_splash_guard", (0, 0.317, 0.929), (2.02, 0.029, 0.16), STONE_EDGE)
    # Cut through the counter and the upper body so the bowl is a real recess.
    bx, by = -0.47, -0.015
    cutter = box("Temporary_sink_hole", (bx, by, 0.82), (0.58, 0.39, 0.30), STONE, 0)
    for target in (body, countertop):
        modifier = target.modifiers.new("Basin opening", "BOOLEAN")
        modifier.operation = "DIFFERENCE"
        modifier.object = cutter
        bpy.context.view_layer.objects.active = target
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.data.objects.remove(cutter, do_unlink=True)
    box("Sink_basin_bottom", (bx, by, 0.671), (0.58, 0.39, 0.008), STEEL, 0.006)
    for x in (bx - 0.296, bx + 0.296):
        box(f"Sink_basin_side_{x}", (x, by, 0.768), (0.018, 0.39, 0.19), STEEL, 0.004)
        box(f"Sink_rim_side_{x}", (x, by, 0.869), (0.055, 0.47, 0.014), STEEL, 0.005)
    for y in (by - 0.196, by + 0.196):
        box(f"Sink_basin_front_back_{y}", (bx, y, 0.768), (0.58, 0.018, 0.19), STEEL, 0.004)
        box(f"Sink_rim_front_back_{y}", (bx, y, 0.869), (0.64, 0.055, 0.014), STEEL, 0.005)
    for x in (bx - 0.296, bx + 0.296):
        for y in (by - 0.196, by + 0.196):
            box(f"Sink_rim_corner_{x}_{y}", (x, y, 0.870), (0.065, 0.065, 0.018), STEEL, 0.004)
    cylinder("Sink_drain", (bx, by, 0.679), 0.034, 0.007, STEEL)
    cylinder("Sink_drain_dark_center", (bx, by, 0.684), 0.018, 0.002, STONE)
    # Raised tap with downturned spout and two small handles.
    cylinder("Sink_faucet_base", (bx, 0.278, 0.884), 0.046, 0.024, STEEL)
    curved_tube("Sink_faucet_arch", [(bx, 0.278, 0.892), (bx, 0.278, 1.03),
                                      (bx, 0.255, 1.11), (bx, 0.14, 1.13),
                                      (bx, 0.035, 1.10), (bx, 0.035, 1.02)], 0.012, STEEL)
    cylinder("Sink_faucet_tip", (bx, 0.035, 1.014), 0.014, 0.022, STEEL)
    for x in (bx - 0.11, bx + 0.11):
        cylinder(f"Tap_control_base_{x}", (x, 0.278, 0.884), 0.022, 0.024, STEEL)
        box(f"Tap_control_handle_{x}", (x, 0.278, 0.910), (0.071, 0.017, 0.012), STEEL)
    # Narrow draining strip between the sink and the preparation board.
    for i in range(7):
        box(f"Drainboard_ridge_{i}", (0.01 + i*0.043, -0.03, 0.868),
            (0.006, 0.40, 0.005), STEEL, 0.001)
    cylinder("Dish_soap_bottle", (-0.91, 0.226, 0.925), 0.035, 0.13, CERAMIC)
    cylinder("Dish_soap_pump", (-0.91, 0.226, 1.001), 0.012, 0.025, STEEL)
    box("Dish_soap_spout", (-0.89, 0.226, 1.015), (0.05, 0.009, 0.008), STEEL)

    # Keep most of the right-hand surface free for food preparation.
    board = box("Prep_wooden_chopping_board", (0.65, -0.025, 0.878),
                (0.56, 0.39, 0.025), WOOD_LIGHT, 0.014)
    board.rotation_euler.z = math.radians(-4)
    blade = box("Prep_knife_blade", (0.73, -0.267, 0.872),
                (0.23, 0.022, 0.006), STEEL, 0.002)
    blade.rotation_euler.z = math.radians(9)
    handle = box("Prep_knife_handle", (0.57, -0.267, 0.874),
                 (0.105, 0.027, 0.011), WALNUT, 0.003)
    handle.rotation_euler.z = math.radians(9)


def export_one(builder, name, output):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    builder()
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    for obj in list(bpy.context.scene.objects):
        if obj != root:
            obj.parent = root
    bpy.ops.wm.save_as_mainfile(filepath=str(output / f"{name}.blend"))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(output / f"{name}.fbx"), use_selection=True,
                             object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False)
    print("Created", output / f"{name}.fbx")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=Path.home() / "TetIsHome_GasStove")
    parser.add_argument("--only", choices=("both", "cupboard", "sink"), default="both")
    options = parser.parse_args(args)
    output_path = options.output
    output_path.mkdir(parents=True, exist_ok=True)
    if options.only in ("both", "cupboard"):
        export_one(cupboard, "Kitchen_DishCupboard", output_path)
    if options.only in ("both", "sink"):
        export_one(sink, "Kitchen_SinkCounter", output_path)
