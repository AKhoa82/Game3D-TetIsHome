"""Legacy diagnostic for stretched arm faces; does not edit the mesh."""

import bpy
from mathutils import Vector

body = bpy.data.objects["LongMongGa_Body"]
rig = bpy.data.objects["rig"]
mesh = body.data

def stretched_faces():
    bpy.context.view_layer.update()
    evaluated = body.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    bad = set()
    for face in mesh.polygons:
        ids = list(face.vertices)
        for i in range(len(ids)):
            a, b = ids[i], ids[(i + 1) % len(ids)]
            original = (mesh.vertices[a].co - mesh.vertices[b].co).length
            posed = (evaluated.vertices[a].co - evaluated.vertices[b].co).length
            if posed > 0.045 and posed > original * 3.5:
                bad.add(face.index)
                break
    body.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    return bad

bad = set()
for hand in ("hand_ik.L", "hand_ik.R"):
    bone = rig.pose.bones[hand]
    original_matrix = bone.matrix.copy()
    bone.matrix = original_matrix @ __import__("mathutils").Matrix.Translation(Vector((0.12 if hand.endswith("L") else -0.12, 0, 0.18)))
    bad.update(stretched_faces())
    bone.matrix = original_matrix

print("STRETCHED_FACES", len(bad), "OF", len(mesh.polygons))
print("Use repair_long_mong_ga_weights.py on the intact mesh instead of deleting faces.")
