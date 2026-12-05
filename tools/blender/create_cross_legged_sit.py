"""Author a cross-legged sit pose for the project's Humanoid player rig.

Run: blender --background --python create_cross_legged_sit.py -- --output FOLDER
The exported FBX contains an armature action for Unity Humanoid retargeting.
"""
import argparse
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


SOURCE = (Path(__file__).resolve().parents[2]
          / "TetIsHome/Assets/Project/Art/Characters/Player"
          / "Meshy_AI_Brown_Linen_Boy_biped_Animation_Running_withSkin.fbx")


def aim(armature, name, target):
    bpy.context.view_layer.update()
    bone = armature.pose.bones["mixamorig:" + name]
    head = bone.head.copy()
    current = (bone.tail - head).normalized()
    desired = (Vector(target) - head).normalized()
    delta = current.rotation_difference(desired)
    bone.matrix = (Matrix.Translation(head) @ delta.to_matrix().to_4x4()
                   @ Matrix.Translation(-head) @ bone.matrix)
    bpy.context.view_layer.update()


def set_pose(armature, breath=0.0):
    for bone in armature.pose.bones:
        bone.rotation_mode = "QUATERNION"
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()

    hips = armature.pose.bones["mixamorig:Hips"]
    hips.matrix = Matrix.Translation((0, 0, -.46)) @ hips.matrix
    bpy.context.view_layer.update()

    # Slight forward lean toward the bánh chưng workspace.
    spine = armature.pose.bones["mixamorig:Spine"]
    aim(armature, "Spine", spine.head + Vector((0, -.11, .22)))
    spine2 = armature.pose.bones["mixamorig:Spine2"]
    aim(armature, "Spine2", spine2.head + Vector((0, -.015, .15 + breath)))

    # Open the knees to either side and bring the shins across in front.
    for side, sign in (("Left",1),("Right",-1)):
        aim(armature, side+"UpLeg", (.265*sign,-.09,.16))
        aim(armature, side+"Leg", (-.043*sign,-.23,.05))
        ankle = armature.pose.bones["mixamorig:"+side+"Foot"].head
        aim(armature, side+"Foot", ankle+Vector((0,-.16,-.005)))
        toe = armature.pose.bones["mixamorig:"+side+"ToeBase"].head
        aim(armature, side+"ToeBase", toe+Vector((0,-.08,0)))

    # Relax the forearms and hands over the lap.
    for side, sign in (("Left",1),("Right",-1)):
        aim(armature, side+"Arm", (.27*sign,-.20,.60))
        aim(armature, side+"ForeArm", (.18*sign,-.29,.40))
        hand = armature.pose.bones["mixamorig:"+side+"Hand"].head
        aim(armature, side+"Hand", hand+Vector((-.02*sign,-.10,-.025)))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    args.output.mkdir(parents=True, exist_ok=True)

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(SOURCE))
    armature = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    armature.animation_data_clear()
    # Keep the original root name so Unity can reuse the player's Avatar.
    armature.name = "target_character"
    action = bpy.data.actions.new("SitCrossLegged")
    armature.animation_data_create()
    armature.animation_data.action = action

    for frame, breath in ((1,0), (31,.003), (61,0)):
        bpy.context.scene.frame_set(frame)
        set_pose(armature, breath)
        for bone in armature.pose.bones:
            bone.keyframe_insert(data_path="location", frame=frame, group=bone.name)
            bone.keyframe_insert(data_path="rotation_quaternion", frame=frame, group=bone.name)
    bpy.context.scene.frame_start=1
    bpy.context.scene.frame_end=61
    bpy.context.scene.render.fps=30
    bpy.context.scene.frame_set(1)

    # Save a source blend with mesh for visual review, export the armature only.
    bpy.ops.wm.save_as_mainfile(filepath=str(args.output/"SitCrossLegged.blend"))
    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    bpy.context.view_layer.objects.active=armature
    bpy.ops.export_scene.fbx(
        filepath=str(args.output/"SitCrossLegged.fbx"),
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_simplify_factor=0,
        axis_forward="-Z", axis_up="Y",
    )
    print("SIT_EXPORT_OK", len(armature.pose.bones), "bones")


if __name__ == "__main__":
    main()
