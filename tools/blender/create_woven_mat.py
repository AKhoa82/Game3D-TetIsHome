"""Build open and upright rolled woven mat FBXs with matching two-sided artwork.

First run create_woven_mat_textures.py in the same output folder. Then run:
    blender --background --python create_woven_mat.py -- --output FOLDER
Models use metres; the floor is Z=0. The open mat is 1.9 m by 0.9 m.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy


def textured_material(name, image_path, roughness=0.9):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (0.84, 0.79, 0.67, 1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    texture = mat.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(str(image_path), check_existing=True)
    mat.node_tree.links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def color_material(name, color):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = 0.84
    return mat


def mat_surface(name, width, length, z, material, upward):
    # A low grid adds small ripples, keeping the silhouette close to the floor.
    nx, ny = 18, 38
    vertices = []
    uvs = []
    for j in range(ny + 1):
        v = j / ny
        y = (v - 0.5) * length
        for i in range(nx + 1):
            u = i / nx
            x = (u - 0.5) * width
            ripple = 0.0015 * math.sin(u * math.tau * 3) * math.sin(v * math.tau * 4)
            vertices.append((x, y, z + ripple))
            uvs.append((u, v))
    faces = []
    face_uvs = []
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            b = a + 1
            c = a + nx + 1
            d = c + 1
            face = (a, b, d, c) if upward else (a, c, d, b)
            faces.append(face)
            face_uvs.append(tuple(uvs[index] for index in face))
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    layer = mesh.uv_layers.new(name="Pattern UV")
    for polygon, uv_face in zip(mesh.polygons, face_uvs):
        for loop_index, uv in zip(polygon.loop_indices, uv_face):
            layer.data[loop_index].uv = uv
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    return obj


def box(name, xyz, size, material, bevel=0.001):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(material)
    if bevel:
        modifier = obj.modifiers.new("Soft woven edge", "BEVEL")
        modifier.width = bevel
        modifier.segments = 2
    return obj


def cylinder(name, xyz, radius, depth, material, vertices=64):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=xyz)
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(material)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return obj


def open_mat(materials):
    width, length = 0.90, 1.90
    mat_surface("Mat_front_full_pattern", width, length, 0.011,
                materials["front"], True)
    mat_surface("Mat_reverse_faded_pattern", width, length, 0.003,
                materials["reverse"], False)
    # Sewn red side edges give the two printed faces a visible thickness.
    for x in (-width/2, width/2):
        box(f"Mat_side_binding_{x}", (x, 0, 0.007),
            (0.006, length, 0.009), materials["red"], 0.001)
    for y in (-length/2, length/2):
        box(f"Mat_end_binding_{y}", (0, y, 0.007),
            (width, 0.006, 0.009), materials["red"], 0.001)


def rolled_side(material):
    radius, height, segments = 0.112, 0.94, 80
    vertices = []
    for z in (0.008, height):
        for index in range(segments + 1):
            # Turn the floral print toward the default front view of the prop.
            angle = index * math.tau / segments + 0.78
            vertices.append((radius * math.cos(angle), radius * math.sin(angle), z))
    faces = []
    for index in range(segments):
        faces.append((index, index + 1, segments + 1 + index + 1,
                      segments + 1 + index))
    mesh = bpy.data.meshes.new("Rolled_Mat_Sleeve_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    layer = mesh.uv_layers.new(name="Rolled pattern UV")
    for index, polygon in enumerate(mesh.polygons):
        uv_face = ((index / segments, 0), ((index + 1) / segments, 0),
                   ((index + 1) / segments, 1), (index / segments, 1))
        for loop_index, uv in zip(polygon.loop_indices, uv_face):
            layer.data[loop_index].uv = uv
    obj = bpy.data.objects.new("Rolled_Mat_Floral_Outside", mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    for polygon in mesh.polygons:
        polygon.use_smooth = True


def rolled_mat(materials):
    rolled_side(materials["rolled"])
    cylinder("Rolled_Mat_top_straw", (0, 0, 0.941), 0.109, 0.006, materials["straw"])
    cylinder("Rolled_Mat_bottom_straw", (0, 0, 0.005), 0.109, 0.009, materials["straw"])
    # Concentric coils show the mat is wound rather than a solid cylinder.
    for index, radius in enumerate((0.019, 0.037, 0.055, 0.073, 0.091, 0.108)):
        bpy.ops.mesh.primitive_torus_add(major_segments=80, minor_segments=8,
                                         major_radius=radius, minor_radius=0.0035,
                                         location=(0, 0, 0.946))
        ring = bpy.context.object
        ring.name = f"Rolled_Mat_top_coil_{index+1}"
        ring.data.materials.append(materials["red"] if index in (0, 5) else materials["reverse_straw"])
        for polygon in ring.data.polygons:
            polygon.use_smooth = True
    cylinder("Rolled_Mat_inner_core", (0, 0, 0.949), 0.009, 0.005, materials["red"])


def export_model(name, builder, materials, output):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    builder(materials)
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    for obj in list(bpy.context.scene.objects):
        if obj != root:
            obj.parent = root
    blend_path = output / (name + ".blend")
    fbx_path = output / (name + ".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=str(blend_path))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(fbx_path), use_selection=True,
                             object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False)
    print("Created", fbx_path)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    output_path = parser.parse_args(args).output
    for filename in ("WovenMat_Open_Pattern.png", "WovenMat_Reverse_Pattern.png",
                     "WovenMat_Rolled_Pattern.png"):
        if not (output_path / filename).is_file():
            raise FileNotFoundError(output_path / filename)
    materials = {
        "front": textured_material("Woven mat front pattern", output_path / "WovenMat_Open_Pattern.png"),
        "reverse": textured_material("Woven mat reverse faded pattern", output_path / "WovenMat_Reverse_Pattern.png"),
        "rolled": textured_material("Woven mat rolled floral pattern", output_path / "WovenMat_Rolled_Pattern.png"),
        "red": color_material("Woven mat red binding", (0.60, 0.13, 0.17)),
        "straw": color_material("Woven mat straw coil", (0.84, 0.79, 0.66)),
        "reverse_straw": color_material("Woven mat faded coil", (0.76, 0.73, 0.64)),
    }
    export_model("WovenMat_Open", open_mat, materials, output_path)
    export_model("WovenMat_Rolled", rolled_mat, materials, output_path)
