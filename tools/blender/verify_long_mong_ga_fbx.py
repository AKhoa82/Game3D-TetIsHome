"""Render a simple arm pose from the exported FBX for visual verification."""
import bpy
import os
from mathutils import Vector

root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
path = os.environ.get("LONGMONGGA_TEST_FBX") or os.path.join(root, "TetIsHome", "Assets", "Project", "Art", "Characters", "Enemies", "LongMongGa", "LongMongGa.fbx")
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=path)
rig = next(obj for obj in bpy.data.objects if obj.type == "ARMATURE")
body = next(obj for obj in bpy.data.objects if obj.type == "MESH")
for obj in bpy.data.objects:
    print("OBJECT", obj.name, obj.type, "VERTS", len(obj.data.vertices) if obj.type == "MESH" else 0,
          "GROUPS", len(obj.vertex_groups), "LOCATION", tuple(round(v, 2) for v in obj.location))
bone = rig.pose.bones["LeftUpperArm"]
bone.rotation_mode = "XYZ"
bone.rotation_euler.z = float(os.environ.get("LONGMONGGA_ARM_ANGLE", "-1.2"))
bpy.context.view_layer.update()
camera_data = bpy.data.cameras.new("Camera")
camera = bpy.data.objects.new("Camera", camera_data)
bpy.context.collection.objects.link(camera)
camera.location = (0, 3 if os.environ.get("LONGMONGGA_VIEW") == "back" else -3, 0)
camera.rotation_euler = (Vector((0, 0, 0)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera_data.type = "ORTHO"
camera_data.ortho_scale = 1.25
scene = bpy.context.scene
scene.camera = camera
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.color_type = "TEXTURE"
scene.display.shading.light = "STUDIO"
scene.render.resolution_x = 600
scene.render.resolution_y = 800
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = os.path.join(os.environ["TEMP"], os.environ.get("LONGMONGGA_RENDER_NAME") or ("LongMongGa_ExportPose_Candidate.png" if os.environ.get("LONGMONGGA_TEST_FBX") else "LongMongGa_ExportPose.png"))
bpy.ops.render.render(write_still=True)
print("RENDERED", scene.render.filepath, "SKINNED", len(body.vertex_groups))
