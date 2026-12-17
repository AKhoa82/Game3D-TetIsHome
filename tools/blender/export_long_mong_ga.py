"""Export the prepared character with a clean Humanoid skeleton for Unity."""

import bpy
import os

root = os.environ.get("LONGMONGGA_EXPORT_DIR") or os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "TetIsHome", "Assets", "Project", "Art", "Characters", "Enemies", "LongMongGa"))
os.makedirs(root, exist_ok=True)
old_rig = bpy.data.objects["rig"]
body = bpy.data.objects["LongMongGa_Body"]

# (Rigify deform bone, Unity bone name, Unity parent name)
mapping = [
    ("DEF-spine", "Hips", None),
    ("DEF-spine.001", "Spine", "Hips"),
    ("DEF-spine.002", "Chest", "Spine"),
    ("DEF-spine.003", "UpperChest", "Chest"),
    ("DEF-spine.004", "NeckBase", "UpperChest"),
    ("DEF-spine.005", "Neck", "NeckBase"),
    ("DEF-spine.006", "Head", "Neck"),
]
for side, label in (("L", "Left"), ("R", "Right")):
    mapping += [
        (f"DEF-pelvis.{side}", label + "Pelvis", "Hips"),
        (f"DEF-thigh.{side}", label + "UpperLeg", label + "Pelvis"),
        (f"DEF-thigh.{side}.001", label + "UpperLegTwist", label + "UpperLeg"),
        (f"DEF-shin.{side}", label + "LowerLeg", label + "UpperLegTwist"),
        (f"DEF-shin.{side}.001", label + "LowerLegTwist", label + "LowerLeg"),
        (f"DEF-foot.{side}", label + "Foot", label + "LowerLegTwist"),
        (f"DEF-toe.{side}", label + "Toes", label + "Foot"),
        (f"DEF-shoulder.{side}", label + "Shoulder", "UpperChest"),
        (f"DEF-upper_arm.{side}", label + "UpperArm", label + "Shoulder"),
        (f"DEF-upper_arm.{side}.001", label + "UpperArmTwist", label + "UpperArm"),
        (f"DEF-forearm.{side}", label + "LowerArm", label + "UpperArmTwist"),
        (f"DEF-forearm.{side}.001", label + "LowerArmTwist", label + "LowerArm"),
        (f"DEF-hand.{side}", label + "Hand", label + "LowerArmTwist"),
    ]

armature = bpy.data.armatures.new("LongMongGa_Skeleton")
rig = bpy.data.objects.new("LongMongGa_Skeleton", armature)
bpy.context.collection.objects.link(rig)
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for old_name, new_name, parent_name in mapping:
    source = old_rig.data.bones[old_name]
    bone = armature.edit_bones.new(new_name)
    bone.head = source.head_local
    bone.tail = source.tail_local
    bone.use_deform = True
    if parent_name:
        bone.parent = armature.edit_bones[parent_name]
bpy.ops.object.mode_set(mode="OBJECT")

for old_name, new_name, _ in mapping:
    group = body.vertex_groups.get(old_name)
    if group:
        group.name = new_name
for modifier in list(body.modifiers):
    if modifier.type == "ARMATURE":
        body.modifiers.remove(modifier)
world = body.matrix_world.copy()
body.parent = rig
body.matrix_parent_inverse = rig.matrix_world.inverted()
body.matrix_world = world
body.modifiers.new("Skin", "ARMATURE").object = rig

# Keep the scanned shoulder and sleeve faces. Deleting stretched faces leaves
# visible holes where the arm meets the vest; weights must be repaired instead.

image = bpy.data.images["Image_0"]
image.filepath_raw = os.path.join(root, "LongMongGa_Albedo.png")
image.file_format = "PNG"
image.save()

bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
body.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=os.path.join(root, "LongMongGa.fbx"),
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    add_leaf_bones=False,
    use_armature_deform_only=True,
    bake_anim=False,
    apply_unit_scale=True,
    path_mode="COPY",
    embed_textures=False,
)
print("EXPORTED", root, "BONES", len(mapping))
