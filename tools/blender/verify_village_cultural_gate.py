"""Round-trip check for the exported village gate FBX."""

import sys
from pathlib import Path

import bpy
from mathutils import Vector


path = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(path))
meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
materials = {mat.name for obj in meshes for mat in obj.data.materials if mat is not None}
points = [obj.matrix_world @ Vector(corner) for obj in meshes for corner in obj.bound_box]
minimum = [min(point[axis] for point in points) for axis in range(3)]
maximum = [max(point[axis] for point in points) for axis in range(3)]
dimensions = [maximum[axis] - minimum[axis] for axis in range(3)]
assert len(meshes) > 20, "Missing structural parts"
assert len(materials) >= 9, "Materials were not preserved in the FBX"
assert any("Sign_text" in obj.name for obj in meshes), "Sign text was not exported"
assert dimensions[0] > 11 and dimensions[1] > 2 and dimensions[2] > 6, dimensions
print("VERIFIED", path, "meshes", len(meshes), "materials", len(materials), "XYZ metres", dimensions)
