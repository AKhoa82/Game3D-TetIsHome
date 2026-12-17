import bpy
import os
from mathutils import Matrix, Vector

rig = bpy.data.objects["rig"]
body = bpy.data.objects["LongMongGa_Body"]
source = bpy.data.filepath
for obj in list(bpy.data.objects):
    if obj not in (rig, body):
        bpy.data.objects.remove(obj, do_unlink=True)
camera_data = bpy.data.cameras.new("PreviewCamera")
camera = bpy.data.objects.new("PreviewCamera", camera_data)
bpy.context.collection.objects.link(camera)
camera.location = (0, -3, 0)
camera.rotation_euler = (Vector((0, 0, 0)) - camera.location).to_track_quat("-Z", "Y").to_euler()
camera_data.type = "ORTHO"
camera_data.ortho_scale = 1.25
bpy.context.scene.camera = camera
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.color_type = "TEXTURE"
scene.display.shading.light = "STUDIO"
scene.render.resolution_x = 600
scene.render.resolution_y = 800
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
if "--pose" in __import__("sys").argv:
    bone = rig.pose.bones["hand_ik.L"]
    bone.matrix = bone.matrix @ Matrix.Translation(Vector((0.12, 0, 0.18)))
    bpy.context.view_layer.update()
name = os.path.splitext(os.path.basename(source))[0] + ("_pose" if "--pose" in __import__("sys").argv else "_rest") + ".png"
scene.render.filepath = os.path.join(os.environ["TEMP"], name)
bpy.ops.render.render(write_still=True)
print("RENDERED", scene.render.filepath)
