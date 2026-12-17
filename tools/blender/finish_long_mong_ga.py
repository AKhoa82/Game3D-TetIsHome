"""Assign anatomy-aware weights to Long Mong Ga's game-ready mesh.

Run from LongMongGa_Rig_Fixed.blend in Blender background mode. The source is
kept intact; this writes LongMongGa_Rig_Final.blend for the Unity export.
"""

import bmesh
import bpy
import os


body = bpy.data.objects["LongMongGa_Body"]
rig = bpy.data.objects["rig"]
mesh = body.data
image = bpy.data.images["Image_0"]
pixels = image.pixels[:]
image_width, image_height = image.size

uv_data = mesh.uv_layers.active.data
vertex_uv = [None] * len(mesh.vertices)
for loop_index, loop in enumerate(mesh.loops):
    if vertex_uv[loop.vertex_index] is None:
        vertex_uv[loop.vertex_index] = tuple(uv_data[loop_index].uv)


def color_for(index):
    uv = vertex_uv[index]
    if uv is None:
        return 0.0, 0.0, 0.0
    x = min(image_width - 1, max(0, int((uv[0] % 1.0) * image_width)))
    y = min(image_height - 1, max(0, int((uv[1] % 1.0) * image_height)))
    offset = 4 * (y * image_width + x)
    return pixels[offset], pixels[offset + 1], pixels[offset + 2]


def smoothstep(low, high, value):
    t = max(0.0, min(1.0, (value - low) / (high - low)))
    return t * t * (3.0 - 2.0 * t)


def blend_by_height(z, bones):
    """Linearly blend the two closest deform bone centers by world height."""
    ordered = sorted(
        ((0.5 * (rig.data.bones[name].head_local.z + rig.data.bones[name].tail_local.z), name)
         for name in bones)
    )
    if z <= ordered[0][0]:
        return {ordered[0][1]: 1.0}
    if z >= ordered[-1][0]:
        return {ordered[-1][1]: 1.0}
    for (lower_z, lower_name), (upper_z, upper_name) in zip(ordered, ordered[1:]):
        if lower_z <= z <= upper_z:
            upper_weight = (z - lower_z) / (upper_z - lower_z)
            return {lower_name: 1.0 - upper_weight, upper_name: upper_weight}
    raise RuntimeError("Could not assign bone by height")


torso_bones = ["DEF-spine"] + [f"DEF-spine.{i:03d}" for i in range(1, 7)]
arm_bones = {}
leg_bones = {}
for side in ("L", "R"):
    arm_bones[side] = [
        f"DEF-shoulder.{side}",
        f"DEF-upper_arm.{side}",
        f"DEF-upper_arm.{side}.001",
        f"DEF-forearm.{side}",
        f"DEF-forearm.{side}.001",
        f"DEF-hand.{side}",
    ]
    leg_bones[side] = [
        f"DEF-pelvis.{side}",
        f"DEF-thigh.{side}",
        f"DEF-thigh.{side}.001",
        f"DEF-shin.{side}",
        f"DEF-shin.{side}.001",
        f"DEF-foot.{side}",
    ]

all_names = torso_bones + arm_bones["L"] + arm_bones["R"] + leg_bones["L"] + leg_bones["R"]
for name in all_names:
    assert name in rig.data.bones, name
body.vertex_groups.clear()
groups = {name: body.vertex_groups.new(name=name).index for name in all_names}

bm = bmesh.new()
bm.from_mesh(mesh)
bm.verts.ensure_lookup_table()
deform = bm.verts.layers.deform.verify()
counts = {"torso": 0, "arm": 0, "leg": 0}

for vertex in bm.verts:
    p = body.matrix_world @ vertex.co
    x, z = p.x, p.z
    abs_x = abs(x)
    red, green, blue = color_for(vertex.index)
    skin = red > 0.28 and green > 0.16 and red > green * 1.12 and green > blue * 1.06

    arm = smoothstep(0.105, 0.145, abs_x)
    if skin:
        arm = max(arm, smoothstep(0.095, 0.125, abs_x))
    elif abs_x < 0.145:
        # The black sleeveless shirt borders the bare arm. Keep its body panels
        # on the spine so they do not stretch into a large sheet when posed.
        arm *= 0.08
    # Fingertips extend below the shirt hem; their arm weight must remain
    # intact or they turn into long spikes when the hand moves.
    arm *= smoothstep(-0.23, -0.19, z)
    if skin and -0.30 < z < 0.10 and abs_x > 0.07:
        arm = 1.0
    arm *= 1.0 - smoothstep(0.32, 0.39, z)

    leg = (1.0 - arm) * (1.0 - smoothstep(-0.14, -0.04, z))
    torso = max(0.0, 1.0 - arm - leg)
    weighted = {}

    def add(weight, bone_weights):
        if weight <= 0:
            return
        for name, share in bone_weights.items():
            weighted[name] = weighted.get(name, 0.0) + weight * share

    add(torso, blend_by_height(z, torso_bones))
    if arm:
        side = "L" if x >= 0 else "R"
        add(arm, blend_by_height(z, arm_bones[side]))
    if leg:
        left = smoothstep(-0.02, 0.02, x)
        add(leg * left, blend_by_height(z, leg_bones["L"]))
        add(leg * (1.0 - left), blend_by_height(z, leg_bones["R"]))

    ranked = sorted(weighted.items(), key=lambda pair: pair[1], reverse=True)[:4]
    total = sum(weight for _, weight in ranked)
    if total <= 0:
        raise RuntimeError(f"No weights for vertex {vertex.index}")
    slot = vertex[deform]
    for key in list(slot.keys()):
        del slot[key]
    for name, weight in ranked:
        if weight > 0.0001:
            slot[groups[name]] = weight / total
    region = max(((torso, "torso"), (arm, "arm"), (leg, "leg")))[1]
    counts[region] += 1

bm.to_mesh(mesh)
bm.free()
mesh.update()
print("REGIONS", counts)
print("UNWEIGHTED", sum(not vertex.groups for vertex in mesh.vertices))

rig.show_in_front = True
bpy.ops.object.select_all(action="DESELECT")
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.context.preferences.filepaths.save_version = 0
out_name = "LongMongGa_Rig_Final02.blend" if bpy.data.filepath.lower().endswith("base02.blend") else "LongMongGa_Rig_Final.blend"
out = os.path.join(os.path.dirname(bpy.data.filepath), out_name)
bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
print("SAVED", out)
