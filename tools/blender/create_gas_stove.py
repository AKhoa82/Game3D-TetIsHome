"""Create a detailed two-burner gas stove for Tet Is Home.

Run in Blender's Scripting workspace, or from a terminal:
    blender --background --python create_gas_stove.py -- --output C:/path/to/output

The script saves GasStove_TwoBurners.blend and exports GasStove_TwoBurners.fbx.
It only writes to the chosen output folder; it does not open or edit a Unity scene.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy


def material(name, color, metallic=0.0, roughness=0.45):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    mat.use_nodes = True
    surface = mat.node_tree.nodes.get("Principled BSDF")
    surface.inputs["Base Color"].default_value = (*color, 1.0)
    surface.inputs["Metallic"].default_value = metallic
    surface.inputs["Roughness"].default_value = roughness
    return mat


def finish(obj, mat, bevel=0.0, smooth=False):
    obj.data.materials.append(mat)
    if bevel:
        modifier = obj.modifiers.new("Soft metal edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 3
        obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    if smooth:
        for face in obj.data.polygons:
            face.use_smooth = True
    return obj


def box(name, location, dimensions, mat, bevel=0.008):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, mat, bevel)


def cylinder(name, location, radius, depth, mat, vertices=48, bevel=0.005, rotation=None):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=location)
    obj = bpy.context.object
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    return finish(obj, mat, bevel, smooth=True)


def torus(name, location, major, minor, mat, rotation=None):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=64,
        minor_segments=10,
        location=location,
        major_radius=major,
        minor_radius=minor,
    )
    obj = bpy.context.object
    obj.name = name
    if rotation:
        obj.rotation_euler = rotation
    return finish(obj, mat, smooth=True)


def sphere(name, location, scale, mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    return finish(obj, mat, smooth=True)


def tube(name, points, radius, mat):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.resolution_u = 20
    curve.bevel_depth = radius
    curve.bevel_resolution = 4
    spline = curve.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for point, coordinate in zip(spline.bezier_points, points):
        point.co = coordinate
        point.handle_left_type = "AUTO"
        point.handle_right_type = "AUTO"
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    curve.materials.append(mat)
    return obj


def create_burner(index, x, y, mats):
    prefix = f"Burner_{index:02d}"
    cylinder(prefix + "_ChromeSeat", (x, y, 0.885), 0.166, 0.015, mats["steel"])
    cylinder(prefix + "_CastIronHead", (x, y, 0.903), 0.120, 0.025, mats["iron"])
    cylinder(prefix + "_DarkCap", (x, y, 0.922), 0.079, 0.015, mats["black"])
    torus(prefix + "_OuterRing", (x, y, 0.906), 0.142, 0.008, mats["steel"])

    # Dark gas ports break up the circular head and read well from above.
    for port in range(32):
        angle = port * math.tau / 32
        px = x + 0.105 * math.cos(angle)
        py = y + 0.105 * math.sin(angle)
        cylinder(f"{prefix}_Port_{port:02d}", (px, py, 0.918), 0.004, 0.002,
                 mats["black"], vertices=8, bevel=0)

    # Four angled cast-iron pot supports with raised tips.
    for arm in range(4):
        angle = math.pi / 4 + arm * math.pi / 2
        support = box(f"{prefix}_PotSupport_{arm + 1}",
                      (x + 0.154 * math.cos(angle), y + 0.154 * math.sin(angle), 0.944),
                      (0.19, 0.032, 0.025), mats["iron"], 0.006)
        support.rotation_euler.z = angle
        cylinder(f"{prefix}_SupportFoot_{arm + 1}",
                 (x + 0.212 * math.cos(angle), y + 0.212 * math.sin(angle), 0.95),
                 0.018, 0.018, mats["iron"], vertices=16, bevel=0.003)


def create_knob(index, x, mats):
    prefix = f"Knob_{index:02d}"
    cylinder(prefix + "_Socket", (x, -0.363, 0.759), 0.065, 0.014, mats["steel"],
             rotation=(math.pi / 2, 0, 0))
    cylinder(prefix + "_Grip", (x, -0.392, 0.759), 0.051, 0.055, mats["black"],
             rotation=(math.pi / 2, 0, 0))
    cylinder(prefix + "_Face", (x, -0.422, 0.759), 0.039, 0.004, mats["knob"],
             rotation=(math.pi / 2, 0, 0))
    box(prefix + "_WhiteMark", (x, -0.428, 0.783), (0.006, 0.003, 0.023),
        mats["white"], 0.001)
    for dot, angle in enumerate((-75, -45, -15, 15, 45)):
        radians = math.radians(angle)
        box(f"{prefix}_HeatDot_{dot}",
            (x + 0.078 * math.sin(radians), -0.372, 0.759 + 0.078 * math.cos(radians)),
            (0.006, 0.003, 0.006), mats["white"], 0.001)


def build():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    mats = {
        "steel": material("Brushed stainless steel", (0.48, 0.50, 0.49), 0.82, 0.27),
        "iron": material("Cast iron", (0.065, 0.070, 0.074), 0.64, 0.48),
        "black": material("Black enamel", (0.025, 0.032, 0.038), 0.38, 0.24),
        "knob": material("Knob graphite", (0.14, 0.15, 0.15), 0.25, 0.36),
        "white": material("Control marks", (0.82, 0.82, 0.76), 0.0, 0.65),
        "blue": material("Gas cylinder blue", (0.07, 0.28, 0.51), 0.30, 0.32),
        "rubber": material("Gas hose rubber", (0.035, 0.04, 0.04), 0.0, 0.72),
        "brass": material("Brass regulator", (0.61, 0.43, 0.18), 0.78, 0.28),
    }

    # Full-size floor-standing frame; the origin is on the floor at its centre.
    for x in (-0.56, 0.56):
        for y in (-0.28, 0.28):
            box(f"Frame_Leg_{x}_{y}", (x, y, 0.415), (0.034, 0.034, 0.83), mats["steel"])
            box(f"Rubber_Foot_{x}_{y}", (x, y, 0.025), (0.056, 0.056, 0.05), mats["rubber"])
    for y in (-0.28, 0.28):
        box(f"Frame_Rail_{y}", (0, y, 0.18), (1.14, 0.026, 0.026), mats["steel"])
    box("Cylinder_Shelf", (0, 0.02, 0.19), (1.08, 0.47, 0.018), mats["steel"], 0.005)

    # Bevels, a raised glass/enamel cooking surface, and a separate front panel.
    box("Stove_Housing", (0, 0, 0.805), (1.20, 0.70, 0.16), mats["steel"], 0.022)
    box("Enamel_Cooktop", (0, 0.015, 0.895), (1.15, 0.65, 0.026), mats["black"], 0.018)
    box("Front_Control_Panel", (0, -0.355, 0.794), (1.16, 0.022, 0.135),
        mats["steel"], 0.008)
    box("Rear_Raised_Lip", (0, 0.335, 0.925), (1.17, 0.025, 0.08), mats["steel"])
    for x in (-0.545, 0.545):
        for y in (-0.29, 0.29):
            cylinder(f"Top_Screw_{x}_{y}", (x, y, 0.911), 0.008, 0.003,
                     mats["steel"], vertices=12, bevel=0.001)

    create_burner(1, -0.315, 0.015, mats)
    create_burner(2, 0.315, 0.015, mats)
    create_knob(1, -0.315, mats)
    create_knob(2, 0.315, mats)

    # Cylinder, valve and curved hose make the gas connection identifiable.
    cylinder("Gas_Tank_Body", (0.0, 0.065, 0.39), 0.145, 0.34, mats["blue"], bevel=0.018)
    sphere("Gas_Tank_Shoulder", (0.0, 0.065, 0.56), (0.14, 0.14, 0.055), mats["blue"])
    cylinder("Gas_Tank_Neck", (0.0, 0.065, 0.61), 0.045, 0.07, mats["blue"])
    torus("Gas_Tank_Handle", (0.0, 0.065, 0.65), 0.075, 0.012, mats["blue"],
          rotation=(math.pi / 2, 0, 0))
    cylinder("Brass_Valve", (0.0, 0.065, 0.651), 0.027, 0.03, mats["brass"])
    tube("Flexible_Gas_Hose", [
        (0.02, 0.065, 0.65), (0.18, 0.10, 0.66), (0.30, 0.23, 0.68),
        (0.34, 0.32, 0.76), (0.34, 0.31, 0.82),
    ], 0.012, mats["rubber"])

    # One parent makes it easy to move the complete prop in Blender and Unity.
    root = bpy.data.objects.new("GasStove_TwoBurners", None)
    bpy.context.collection.objects.link(root)
    for obj in list(bpy.context.scene.objects):
        if obj != root:
            obj.parent = root
    return root


def export(output):
    output.mkdir(parents=True, exist_ok=True)
    blend_path = output / "GasStove_TwoBurners.blend"
    fbx_path = output / "GasStove_TwoBurners.fbx"
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))

    # Convert only the hose curve for FBX; the .blend keeps its editable curve.
    hose = bpy.data.objects.get("Flexible_Gas_Hose")
    bpy.ops.object.select_all(action="DESELECT")
    hose.select_set(True)
    bpy.context.view_layer.objects.active = hose
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_unit_scale=True,
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
    )
    print(f"Created: {blend_path}")
    print(f"Created: {fbx_path}")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=Path.home() / "TetIsHome_GasStove")
    options = parser.parse_args(args)
    build()
    export(options.output)
