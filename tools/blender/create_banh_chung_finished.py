"""Create a finished, leaf-wrapped banh chung FBX and an optional preview.

Run Blender with --background --python this_file -- --output FOLDER
The cake is 33 cm square, 9 cm thick, and its origin is at the bottom center.
"""
import argparse
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, color, roughness, texture=None):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    if texture is not None:
        image_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        image_node.image = bpy.data.images.load(str(texture), check_existing=True)
        mat.node_tree.links.new(image_node.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def box(name, dimensions, location, mat, bevel):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    modifier = obj.modifiers.new("Soft folded corners", "BEVEL")
    modifier.width = bevel
    modifier.segments = 3
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    weighted = obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    bpy.ops.object.modifier_apply(modifier=weighted.name)
    return obj


def flap(name, points, mat):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], [tuple(range(len(points)))])
    mesh.update()
    uv = mesh.uv_layers.new(name="Leaf veins")
    for loop in mesh.loops:
        px, py, _ = points[loop.vertex_index]
        uv.data[loop.index].uv = (px / .33 + .5, py / .33 + .5)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def ribbon(name, axis, offset, mat, lift):
    # A closed strip follows the top, rounded edges, sides, and underside.
    h = .166
    path = [(-h + .008, .094 + lift), (-.11, .095 + lift),
            (0, .096 + lift), (.11, .095 + lift),
            (h - .008, .094 + lift), (h + .001, .084),
            (h + .002, .046), (h + .001, .008),
            (h - .009, -.001), (0, -.001),
            (-h + .009, -.001), (-h - .001, .008),
            (-h - .002, .046), (-h - .001, .084)]
    width = .014
    verts = []
    for along, height in path:
        for side in (-width / 2, width / 2):
            verts.append((along, offset + side, height) if axis == "X"
                         else (offset + side, along, height))
    faces = []
    for index in range(len(path)):
        next_index = (index + 1) % len(path)
        faces.append((2 * index, 2 * next_index, 2 * next_index + 1, 2 * index + 1))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    solidify = obj.modifiers.new("Thin bamboo strip", "SOLIDIFY")
    solidify.thickness = .0014
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=solidify.name)
    return obj


def seam(name, points, mat):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = .0009
    curve.bevel_resolution = 2
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for spline_point, point in zip(spline.points, points):
        spline_point.co = (*point, 1)
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.convert(target="MESH")
    return bpy.context.object


def build(texture):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    leaf = material("BanhChung_LeafWrap", (.25, .4, .23), .67, texture)
    fold_light = material("BanhChung_LeafFoldLight", (.13, .34, .15), .62, texture)
    fold_dark = material("BanhChung_LeafFoldDark", (.08, .26, .12), .72, texture)
    seam_mat = material("BanhChung_FoldSeam", (.038, .12, .055), .82)
    bamboo = material("BanhChung_BambooTie", (.8, .72, .48), .86)

    box("Wrapped_leaf_body", (.33, .33, .09), (0, 0, .045), leaf, .008)
    s = .155
    z = .092
    flap("Fold_top_front", [(-s, -s, z), (s, -s, z), (.004, .004, z + .003)], fold_light)
    flap("Fold_top_right", [(s, -s, z + .0005), (s, s, z + .0005), (0, .001, z + .0035)], fold_dark)
    flap("Fold_top_back", [(s, s, z + .001), (-s, s, z + .001), (-.003, -.002, z + .004)], fold_light)
    flap("Fold_top_left", [(-s, s, z + .0015), (-s, -s, z + .0015), (0, -.004, z + .0045)], fold_dark)

    for index, corner in enumerate(((-s, -s), (s, -s), (s, s), (-s, s))):
        seam("Leaf_fold_seam_%d" % index,
             [(corner[0] * .98, corner[1] * .98, z + .002),
              (corner[0] * .52, corner[1] * .52, z + .004),
              (0, 0, z + .005)], seam_mat)

    for axis in ("X", "Y"):
        for side in (-1, 1):
            ribbon("Bamboo_tie_%s_%s" % (axis, "left" if side < 0 else "right"),
                   axis, side * .074, bamboo, .003 if axis == "X" else .006)


def export(output):
    bpy.ops.object.select_all(action="DESELECT")
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.export_scene.fbx(filepath=str(output / "BanhChung_Finished.fbx"),
                             use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, path_mode="AUTO")


def preview(path):
    floor = material("Preview_floor", (.23, .16, .09), .9)
    box("Preview_floor", (1.5, 1.5, .02), (0, 0, -.018), floor, .002)
    bpy.ops.object.camera_add(location=(.53, -.67, .58))
    camera = bpy.context.object
    direction = Vector((0, 0, .04)) - camera.location
    camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = .65
    bpy.context.scene.camera = camera
    for position, power, size in (((-.3, -.4, .7), 45, .55), ((.4, .2, .5), 22, .45)):
        bpy.ops.object.light_add(type="AREA", location=position)
        light = bpy.context.object
        light.data.energy = power
        light.data.shape = "DISK"
        light.data.size = size
        light.rotation_euler = (Vector((0, 0, .04)) - light.location).to_track_quat("-Z", "Y").to_euler()
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 900
    scene.render.resolution_y = 900
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--texture", type=Path, required=True)
    parser.add_argument("--preview", type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    args.output.mkdir(parents=True, exist_ok=True)
    build(args.texture)
    export(args.output)
    if args.preview:
        preview(args.preview)
