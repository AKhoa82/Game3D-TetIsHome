"""Build an alternate, higher-detail rigging base from the user's backup."""

import bmesh
import bpy
import os

assert bpy.data.filepath.lower().endswith("longmongga_rig.blend1")
if bpy.context.object and bpy.context.object.mode != "OBJECT":
    bpy.ops.object.mode_set(mode="OBJECT")
metarig = bpy.data.objects["metarig"]
meshes = [bpy.data.objects[f"Object_{i}"] for i in range(2, 8)]

bpy.ops.object.select_all(action="DESELECT")
metarig.select_set(True)
bpy.context.view_layer.objects.active = metarig
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
try:
    import rigify  # noqa: F401
except ImportError:
    bpy.ops.preferences.addon_enable(module="rigify")
bpy.ops.pose.rigify_generate()
rig = bpy.data.objects["rig"]

bpy.ops.object.select_all(action="DESELECT")
for obj in meshes:
    obj.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.join()
body = meshes[0]
body.name = "LongMongGa_Body"
bm = bmesh.new()
bm.from_mesh(body.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00001)
bm.to_mesh(body.data)
bm.free()

modifier = body.modifiers.new("GameMeshDecimate", "DECIMATE")
modifier.ratio = 0.2
bpy.context.view_layer.objects.active = body
bpy.ops.object.modifier_apply(modifier=modifier.name)

world = body.matrix_world.copy()
body.parent = rig
body.matrix_parent_inverse = rig.matrix_world.inverted()
body.matrix_world = world
skin = body.modifiers.new("Armature", "ARMATURE")
skin.object = rig

metarig.hide_set(True)
rig.show_in_front = True
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
bpy.context.view_layer.objects.active = rig

out = os.path.join(os.path.dirname(bpy.data.filepath), "LongMongGa_Rig_Base02.blend")
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
print("SAVED", out, len(body.data.vertices), len(body.data.polygons))
