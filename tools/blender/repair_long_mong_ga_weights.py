"""Smooth arm-to-torso weights on the intact Long Mong Ga scan.

Run against LongMongGa_Rig_Final02.blend. The source texture contains dark
tattoos, so color-based skin detection left isolated torso-weighted vertices
inside the arms. They create the long triangles seen when the arms swing.
"""

import bmesh
import bpy
import os

body = bpy.data.objects["LongMongGa_Body"]
mesh = body.data
bm = bmesh.new()
bm.from_mesh(mesh)
bm.verts.ensure_lookup_table()
deform = bm.verts.layers.deform.verify()
neighbors = [[] for _ in bm.verts]
for edge in bm.edges:
    a, b = edge.verts
    neighbors[a.index].append(b.index)
    neighbors[b.index].append(a.index)

target = []
for vertex in bm.verts:
    point = body.matrix_world @ vertex.co
    target.append(abs(point.x) > 0.06 and -0.17 < point.z < 0.37)

weights = [dict(vertex[deform]) for vertex in bm.verts]
print("REPAIR_TARGET_VERTICES", sum(target), "OF", len(target))
for _ in range(10):
    new_weights = list(weights)
    for index, affected in enumerate(target):
        if not affected or not neighbors[index]:
            continue
        average = {}
        for neighbor in neighbors[index]:
            for group, weight in weights[neighbor].items():
                average[group] = average.get(group, 0.0) + weight / len(neighbors[index])
        blended = {}
        for group in weights[index].keys() | average.keys():
            blended[group] = .25 * weights[index].get(group, 0.0) + .75 * average.get(group, 0.0)
        ranked = sorted(blended.items(), key=lambda item: item[1], reverse=True)[:4]
        total = sum(weight for _, weight in ranked)
        new_weights[index] = {group: weight / total for group, weight in ranked if weight > .001}
    weights = new_weights

for index, affected in enumerate(target):
    if affected:
        slot = bm.verts[index][deform]
        for group in list(slot.keys()):
            del slot[group]
        for group, weight in weights[index].items():
            slot[group] = weight
bm.to_mesh(mesh)
bm.free()
mesh.update()

bpy.context.preferences.filepaths.save_version = 0
out = os.path.join(os.path.dirname(bpy.data.filepath), "LongMongGa_Rig_Repaired.blend")
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
print("REPAIRED", out)
