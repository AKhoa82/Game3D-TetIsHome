"""Build a Vietnamese cultural village gate inspired by the supplied reference.

Run:
    blender --background --python tools/blender/create_village_cultural_gate.py -- \
        --blend tools/blender/source/VillageCulturalGate.blend \
        --fbx TetIsHome/Assets/Project/Art/Environment/ResidentialArea/Models/VillageCulturalGate/VillageCulturalGate.fbx \
        --preview tools/blender/previews/VillageCulturalGate.png

Blender coordinates are metres, Z up, ground at Z=0. The main road runs through
the centre along Y. The editable sign text remains a Text object in the .blend.
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, color, roughness=0.7, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1.0)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


def mesh_object(name, verts, faces, mat, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.materials.append(mat)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if smooth:
        for face in mesh.polygons:
            face.use_smooth = True
    return obj


def box(name, center, size, mat, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new("Subtle rounded stone edges", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj


def cylinder(name, center, radius, height, mat, vertices=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=height, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(mat)
    bevel = obj.modifiers.new("Soft cast edges", "BEVEL")
    bevel.width = min(0.025, radius * 0.15)
    bevel.segments = 2
    obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
    return obj


def curve_tube(name, points, radius, mat):
    data = bpy.data.curves.new(name, "CURVE")
    data.dimensions = "3D"
    data.resolution_u = 16
    data.bevel_depth = radius
    data.bevel_resolution = 3
    spline = data.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for point, xyz in zip(spline.bezier_points, points):
        point.co = xyz
        point.handle_left_type = "AUTO"
        point.handle_right_type = "AUTO"
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(mat)
    return obj


def arch_band(name, left, right, base_z, rise, thickness, depth, mat):
    # A shallow temple arch above each pedestrian passage.
    verts = []
    segments = 28
    for y in (-depth / 2, depth / 2):
        for edge in (0, 1):
            for n in range(segments + 1):
                t = n / segments
                x = left + (right - left) * t
                z = base_z + rise * math.sin(math.pi * t) + edge * thickness
                verts.append((x, y, z))
    faces = []
    stride = segments + 1
    for y_side in range(2):
        offset = y_side * 2 * stride
        for n in range(segments):
            face = (offset+n, offset+n+1, offset+stride+n+1, offset+stride+n)
            faces.append(face if y_side == 0 else tuple(reversed(face)))
    for edge in range(2):
        offset0 = edge * stride
        offset1 = 2 * stride + edge * stride
        for n in range(segments):
            faces.append((offset0+n, offset1+n, offset1+n+1, offset0+n+1))
    for n in (0, segments):
        faces.append((n, stride+n, 3*stride+n, 2*stride+n))
    return mesh_object(name, verts, faces, mat)


def roof_height(x, y, width, half_depth, eave, rise):
    edge = min(1.0, abs(x) / (width / 2))
    curl = 0.34 * edge ** 10
    corner = 0.14 * edge ** 8 * (abs(y) / half_depth) ** 3
    return eave + rise * (1.0 - abs(y) / half_depth) + curl + corner


def roof(name, width, half_depth, eave, rise, materials, tile_cols, tile_rows):
    # Eaves and roof silhouette are separate from tiles so the shape reads at a distance.
    verts = []
    faces = []
    nx = tile_cols
    ny = tile_rows * 2
    for j in range(ny + 1):
        y = -half_depth + 2 * half_depth * j / ny
        for i in range(nx + 1):
            x = -width / 2 + width * i / nx
            verts.append((x, y, roof_height(x, y, width, half_depth, eave, rise)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append((a, a+1, a+nx+2, a+nx+1))
    mesh_object(name + "_clay_underlay", verts, faces, materials["tile_dark"])
    box(name + "_ochre_fascia_front", (0, -half_depth-0.015, eave-0.08),
        (width, 0.12, 0.17), materials["ochre"], 0.035)
    box(name + "_ochre_fascia_back", (0, half_depth+0.015, eave-0.08),
        (width, 0.12, 0.17), materials["ochre"], 0.035)
    box(name + "_dark_soffit", (0, 0, eave-0.16),
        (width-0.20, half_depth*1.82, 0.10), materials["wood_dark"], 0.025)

    tile_vertices = []
    tile_faces = []
    tile_materials = [materials["tile"], materials["tile_light"], materials["tile_dark"]]
    for side in (-1, 1):
        for row in range(tile_rows):
            y0 = side * half_depth * row / tile_rows
            y1 = side * half_depth * (row + 1) / tile_rows
            for col in range(tile_cols):
                # Alternate every second row, as clay roof tiles are laid in a staggered pattern.
                x0 = -width/2 + width*(col + (0.45 if row % 2 else 0))/tile_cols
                x1 = x0 + width/tile_cols - 0.012
                if x1 > width/2: x1 = width/2
                if x0 >= width/2: continue
                start = len(tile_vertices)
                for v in (0.05, 0.95):
                    y = y0 + (y1-y0)*v
                    for u in (0.04, 0.5, 0.96):
                        x = x0 + (x1-x0)*u
                        camber = 0.024 * math.sin(math.pi*u)
                        tile_vertices.append((x, y, roof_height(x, y, width, half_depth, eave, rise)+0.018+camber))
                first = (start, start+1, start+4, start+3)
                second = (start+1, start+2, start+5, start+4)
                if side < 0:
                    first = tuple(reversed(first))
                    second = tuple(reversed(second))
                tile_faces.extend((first, second))
    tile_mesh = bpy.data.meshes.new(name + "_individual_clay_tiles")
    tile_mesh.from_pydata(tile_vertices, [], tile_faces)
    for mat in tile_materials: tile_mesh.materials.append(mat)
    tile_mesh.update()
    for index, face in enumerate(tile_mesh.polygons):
        tile_number = index // 2
        face.material_index = 2 if tile_number % 17 == 0 else (1 if tile_number % 7 == 0 else 0)
    tile_obj = bpy.data.objects.new(name + "_individual_clay_tiles", tile_mesh)
    bpy.context.collection.objects.link(tile_obj)

    # Rounded ochre ridge caps and upturned end finials.
    curve_tube(name + "_ridge", [(-width/2+0.12, 0, eave+rise+0.32),
                                 (0, 0, eave+rise+0.05),
                                 (width/2-0.12, 0, eave+rise+0.32)], 0.055, materials["ochre"])
    for end in (-1, 1):
        x = end * width/2
        for side in (-1, 1):
            y = side * half_depth
            z = roof_height(x, y, width, half_depth, eave, rise)
            curve_tube(name + "_dragon_tail_" + str(end) + "_" + str(side),
                       [(x-end*0.42, y-side*0.10, z-0.06),
                        (x+end*0.08, y, z+0.04),
                        (x+end*0.38, y+side*0.09, z+0.40),
                        (x+end*0.43, y+side*0.09, z+0.53)], 0.045, materials["ochre"])
            cylinder(name + "_finial_tip_" + str(end) + "_" + str(side),
                     (x+end*0.43, y+side*0.09, z+0.53), 0.065, 0.12, materials["gold"])


def sign_text(text, y, z, mat):
    data = bpy.data.curves.new("Editable Vietnamese inscription", "FONT")
    data.body = text
    data.size = 0.43
    data.space_character = 1.12
    data.align_x = "CENTER"
    data.align_y = "CENTER"
    data.extrude = 0.007
    data.bevel_depth = 0.002
    font_path = Path("C:/Windows/Fonts/arialbd.ttf")
    if font_path.exists():
        data.font = bpy.data.fonts.load(str(font_path))
    obj = bpy.data.objects.new("Sign_text_EDIT_ME", data)
    bpy.context.collection.objects.link(obj)
    obj.location = (0, y, z)
    obj.rotation_euler = (math.pi/2, 0, 0)
    data.materials.append(mat)
    return obj


def build():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system = "METRIC"
    mats = {
        "plaster": material("Warm cream lime plaster", (0.83, 0.70, 0.47)),
        "ivory": material("Ivory inscription panel", (0.95, 0.86, 0.65)),
        "ochre": material("Burnt ochre trim", (0.72, 0.26, 0.10)),
        "brick": material("Orange brick pedestal", (0.72, 0.34, 0.15)),
        "stone": material("Weathered sandstone base", (0.53, 0.47, 0.39)),
        "wood_dark": material("Dark carved wood soffit", (0.29, 0.12, 0.055)),
        "tile": material("Terracotta roof tile", (0.66, 0.22, 0.095)),
        "tile_light": material("Sunlit terracotta tile", (0.76, 0.30, 0.13)),
        "tile_dark": material("Aged terracotta grout", (0.49, 0.14, 0.065)),
        "gold": material("Muted gold ornament", (0.80, 0.56, 0.19), 0.44, 0.25),
        "ink": material("Dark red inscription", (0.39, 0.12, 0.07)),
    }

    # Four square posts leave a 6.3 m road passage and two pedestrian openings.
    for index, x in enumerate((-5.55, -3.15, 3.15, 5.55), 1):
        box(f"Pillar_{index}_stone_footing", (x, 0, 0.10), (0.88, 0.95, 0.20), mats["stone"], 0.025)
        box(f"Pillar_{index}_brick_pedestal", (x, 0, 0.38), (0.78, 0.84, 0.43), mats["brick"], 0.035)
        box(f"Pillar_{index}_pedestal_cap", (x, 0, 0.63), (0.83, 0.89, 0.11), mats["ivory"], 0.015)
        box(f"Pillar_{index}_shaft", (x, 0, 2.12), (0.56, 0.60, 2.91), mats["plaster"], 0.022)
        box(f"Pillar_{index}_shaft_top", (x, 0, 3.63), (0.74, 0.77, 0.19), mats["ivory"], 0.019)
        for y in (-0.314, 0.314):
            box(f"Pillar_{index}_vertical_red_trim_L_{y}", (x-0.22, y, 2.12),
                (0.037, 0.022, 2.63), mats["ochre"], 0.006)
            box(f"Pillar_{index}_vertical_red_trim_R_{y}", (x+0.22, y, 2.12),
                (0.037, 0.022, 2.63), mats["ochre"], 0.006)
            for z in (0.84, 3.36):
                box(f"Pillar_{index}_horizontal_red_trim_{y}_{z}", (x, y, z),
                    (0.48, 0.022, 0.038), mats["ochre"], 0.005)
        for z in (0.39, 0.55):
            box(f"Pillar_{index}_brick_inlay_{z}", (x, -0.432, z),
                (0.56, 0.024, 0.035), mats["ivory"], 0.005)

    # The large horizontal arch remains high enough for a player or vehicle.
    box("Main_road_architrave", (0, 0, 3.75), (6.60, 0.82, 0.32), mats["ivory"], 0.018)
    box("Main_road_architrave_red_lower_line", (0, -0.424, 3.59), (6.55, 0.028, 0.045), mats["ochre"])
    box("Main_road_architrave_red_upper_line", (0, -0.424, 3.90), (6.55, 0.028, 0.045), mats["ochre"])
    for side in (-1, 1):
        left, right = (-5.27, -3.43) if side < 0 else (3.43, 5.27)
        arch_band("Pedestrian_arch_" + str(side), left, right, 3.28, 0.36, 0.22, 0.72, mats["ivory"])
        arch_band("Pedestrian_arch_red_edge_" + str(side), left, right, 3.26, 0.36, 0.035, 0.755, mats["ochre"])

    roof("Lower_wide_roof", 12.18, 1.17, 4.05, 0.75, mats, 52, 8)

    # Upper central inscription wall and its framed sign on both sides.
    box("Upper_inscription_wall", (0, 0, 4.92), (7.18, 0.75, 1.12), mats["plaster"], 0.022)
    for y in (-0.397, 0.397):
        box("Inscription_ivory_panel_" + str(y), (0, y, 5.04),
            (6.30, 0.035, 0.69), mats["ivory"], 0.014)
        for z in (4.67, 5.41):
            box("Sign_horizontal_frame_" + str(y) + "_" + str(z), (0, y*1.07, z),
                (6.53, 0.055, 0.055), mats["ochre"], 0.008)
        for x in (-3.24, 3.24):
            box("Sign_vertical_frame_" + str(y) + "_" + str(x), (x, y*1.07, 5.04),
                (0.055, 0.055, 0.79), mats["ochre"], 0.008)
    sign_text("LÀNG VĂN HÓA", -0.436, 5.01, mats["ink"])
    upper_back = sign_text("LÀNG VĂN HÓA", 0.436, 5.01, mats["ink"])
    upper_back.rotation_euler = (math.pi/2, 0, math.pi)
    roof("Upper_central_roof", 8.00, 1.09, 5.67, 0.83, mats, 36, 8)

    # Small lotus-like ridge crest, familiar on Vietnamese village gates.
    for side in (-1, 1):
        curve_tube("Ridge_lotus_leaf_" + str(side),
                   [(side*0.23, 0, 6.53), (side*0.17, 0, 6.77),
                    (side*0.06, 0, 6.93), (0, 0, 6.98)], 0.055, mats["gold"])
    cylinder("Ridge_lotus_base", (0, 0, 6.55), 0.19, 0.10, mats["ochre"])

    root = bpy.data.objects.new("VillageCulturalGate", None)
    bpy.context.collection.objects.link(root)
    for obj in list(bpy.context.scene.objects):
        if obj != root:
            obj.parent = root
    return root


def preview(path):
    # Camera, lights and preview ground are kept out of the exported gate.
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -0.03))
    ground = bpy.context.object
    ground.name = "PREVIEW_ONLY_ground"
    ground.data.materials.append(material("Preview paving", (0.38, 0.39, 0.38)))
    bpy.ops.object.camera_add(location=(11.5, -16, 11.5))
    camera = bpy.context.object
    camera.name = "PREVIEW_ONLY_camera"
    direction = Vector((0, 0, 3.35)) - camera.location
    camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 16.3
    bpy.context.scene.camera = camera
    bpy.ops.object.light_add(type="AREA", location=(-5, -8, 13))
    key = bpy.context.object
    key.name = "PREVIEW_ONLY_softbox"
    key.data.energy = 2200
    key.data.shape = "DISK"
    key.data.size = 9
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
    bpy.context.scene.render.resolution_x = 1500
    bpy.context.scene.render.resolution_y = 1000
    bpy.context.scene.render.resolution_percentage = 100
    bpy.context.scene.render.image_settings.file_format = "PNG"
    bpy.context.scene.render.filepath = str(path)
    bpy.context.scene.world.color = (0.7, 0.75, 0.80)
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(ground, do_unlink=True)
    bpy.data.objects.remove(camera, do_unlink=True)
    bpy.data.objects.remove(key, do_unlink=True)


def export_fbx(path):
    # Keep the Blender source editable; convert duplicate font/curves for stable FBX import.
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        if obj.type in {"MESH", "FONT", "CURVE"}:
            obj.select_set(True)
    bpy.ops.object.convert(target="MESH")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        if obj.name == "VillageCulturalGate" or obj.parent is not None:
            obj.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True,
                             object_types={"EMPTY", "MESH"}, apply_unit_scale=True,
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False)


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--blend", type=Path, required=True)
    parser.add_argument("--fbx", type=Path, required=True)
    parser.add_argument("--preview", type=Path, required=True)
    options = parser.parse_args(args)
    options.blend = options.blend.resolve()
    options.fbx = options.fbx.resolve()
    options.preview = options.preview.resolve()
    for path in (options.blend, options.fbx, options.preview):
        path.parent.mkdir(parents=True, exist_ok=True)
    build()
    bpy.ops.file.pack_all()
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(options.blend))
    preview(options.preview)
    export_fbx(options.fbx)
    print("CREATED", options.blend, options.fbx, options.preview)


if __name__ == "__main__":
    main()
