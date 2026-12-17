"""Prepare the supplied skinned GLB and its existing walk cycle for Unity.

Run with Blender --background --python this_file -- source.glb project_root
"""

import bpy
import os
import sys
from mathutils import Matrix

source, project = sys.argv[sys.argv.index("--") + 1:][:2]
source = os.path.abspath(source)
project = os.path.abspath(project)
out_dir = os.path.join(project, "TetIsHome", "Assets", "Project", "Art", "Characters", "NPC", "PoliceOfficer")
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=source)
rig = next(obj for obj in bpy.data.objects if obj.type == "ARMATURE")
assert len(rig.data.bones) == 86, "The supplied GLB rig changed"
assert rig.animation_data and rig.animation_data.action, "The supplied GLB has no animation"
rig.name = "PoliceOfficer_Rig"
rig.data.name = "PoliceOfficer_Skeleton"

# Sketchfab's hierarchy makes the imported character hundreds of metres tall.
# Scale the existing rig and its skinned children together; keep the action intact.
rig.matrix_world = Matrix.Translation((0.0, 0.0, 0.65)) @ Matrix.Scale(0.0013, 4) @ rig.matrix_world

parts = {
    "Object_101": "Body",
    "Object_103": "Head",
    "Object_104": "Eyes",
    "Object_93": "Boots",
    "Object_98": "Uniform",
    "Object_99": "UniformSign",
}
for old, new in parts.items():
    bpy.data.objects[old].name = new

# The supplied cap meshes are far from the character in the GLB. Retain them
# in the Blender source file, but exclude them from the Unity model.
for name in ("Object_95", "Object_96"):
    obj = bpy.data.objects[name]
    obj.name = "Unplaced_" + obj.material_slots[0].material.name
    obj.hide_render = True
    obj.hide_set(True)

base_images = {
    "Body": "Image_9",
    "Head": "Image_10",
    "Eyes": "Image_13",
    "Boots": "Image_0",
    "Uniform": "Image_6",
    "UniformSign": "Image_8",
}
for part, image_name in base_images.items():
    image = bpy.data.images[image_name]
    image.filepath_raw = os.path.join(out_dir, part + "_BaseColor.png")
    image.file_format = "PNG"
    image.save()

bpy.context.preferences.filepaths.save_version = 0
blend_path = os.path.join(project, "PoliceOfficer_Rig.blend")
bpy.ops.wm.save_as_mainfile(filepath=blend_path, compress=True)

bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
for name in parts.values():
    bpy.data.objects[name].select_set(True)
bpy.context.view_layer.objects.active = rig
fbx_path = os.path.join(out_dir, "PoliceOfficer.fbx")
bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    add_leaf_bones=False,
    use_armature_deform_only=True,
    bake_anim=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False,
    bake_anim_simplify_factor=0,
    apply_unit_scale=True,
    path_mode="STRIP",
    embed_textures=False,
)
print("EXPORTED", fbx_path, "BONES", len(rig.data.bones),
      "ANIMATION", rig.animation_data.action.name, "FRAMES", tuple(rig.animation_data.action.frame_range))
