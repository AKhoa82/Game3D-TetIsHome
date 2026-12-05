"""Create a wide metal bowl with 60 separate thin pork belly slices.

Run in Blender: blender --background --python create_pork_belly_pot.py -- --output FOLDER
The individual FBX is centered at the origin for a future held-item view.
"""
import argparse
import math
import random
import sys
from pathlib import Path

import bpy


def material(name, rgb, roughness):
    result = bpy.data.materials.new(name)
    result.diffuse_color = (*rgb, 1)
    result.use_nodes = True
    shader = result.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Roughness"].default_value = roughness
    return result


def mesh(name, vertices, faces, materials, face_materials=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    for mat in materials:
        data.materials.append(mat)
    if face_materials:
        for face, index in zip(data.polygons, face_materials):
            face.material_index = index
    return obj


def lathe(name, profile, mat, segments=64):
    vertices = [(r * math.cos(2*math.pi*i/segments),
                 r * math.sin(2*math.pi*i/segments), z)
                for r,z in profile for i in range(segments)]
    faces = [(j*segments+i, j*segments+(i+1)%segments,
              (j+1)*segments+(i+1)%segments, (j+1)*segments+i)
             for j in range(len(profile)-1) for i in range(segments)]
    result = mesh(name, vertices, faces, [mat])
    for polygon in result.data.polygons:
        polygon.use_smooth = True
    return result


def torus(name, radius, tube, height, mat, arc=2*math.pi, angle=0, segments=64):
    sides = 10
    vertices = []
    for i in range(segments+1):
        a = angle + arc*i/segments
        for j in range(sides):
            b = 2*math.pi*j/sides
            r = radius + tube*math.cos(b)
            vertices.append((r*math.cos(a), r*math.sin(a), height+tube*math.sin(b)))
    faces = []
    for i in range(segments):
        for j in range(sides):
            a=i*sides+j
            b=i*sides+(j+1)%sides
            faces.append((a,b,b+sides,a+sides))
    return mesh(name, vertices, faces, [mat])


def bowl(m):
    # A rimmed aluminium mixing bowl like the first photo, with a visible hollow interior.
    profile = [(.0,.004),(.115,.004),(.147,.011),(.177,.029),
               (.198,.055),(.213,.084),(.222,.112),(.226,.126),
               (.220,.128),(.215,.112),(.203,.084),(.188,.060),
               (.170,.038),(.143,.023),(.112,.017),(.0,.017)]
    lathe("Pot_Bowl", profile, m["metal"])
    torus("Pot_RolledRim", .223, .006, .126, m["metal_light"])
    # Gentle radial wear marks make the empty interior readable.
    for side in (-1, 1):
        a = 0 if side == 1 else math.pi
        torus("Pot_Handle_%s" % ("Right" if side == 1 else "Left"),
              .257, .008, .109, m["metal_dark"], arc=.63, angle=a-.315, segments=20)
        for off in (-.035,.035):
            x = side*.221
            y = off
            bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6,
                                                  radius=1, location=(x,y,.105))
            obj=bpy.context.object
            obj.name="Pot_HandleRivet"
            obj.scale=(.005,.005,.004)
            obj.data.materials.append(m["metal_dark"])


def pork_piece(name, m, center=(0,0,0), angle=0, seed=1):
    rng = random.Random(seed)
    # Thin elongated slices, with an uneven edge and visible alternating meat/fat.
    length = rng.uniform(.087,.105)
    width = rng.uniform(.034,.045)
    corners = [(-.43,-.50),(-.15,-.47),(.20,-.50),(.43,-.43),
               (.50,-.24),(.47,.18),(.40,.48),(.11,.50),
               (-.30,.47),(-.50,.32),(-.47,-.04),(-.50,-.31)]
    contour = [(x*length+rng.uniform(-.004,.004),
                y*width+rng.uniform(-.003,.003)) for x,y in corners]
    edge_count=len(contour)
    heights = [0,.0025,.0045,.0075,.0105,.013]
    layers = [0,2,0,1,3]
    verts=[]
    c,s=math.cos(angle),math.sin(angle)
    for level,z in enumerate(heights):
        for x,y in contour:
            xx=x*(1-.012*level)+rng.uniform(-.0008,.0008)
            yy=y*(1-.012*level)+rng.uniform(-.0008,.0008)
            verts.append((center[0]+xx*c-yy*s,center[1]+xx*s+yy*c,
                          center[2]+z+rng.uniform(-.001,.001)))
    faces=[]
    indices=[]
    faces.append(tuple(reversed(range(edge_count))))
    indices.append(0)
    for level in range(5):
        for i in range(edge_count):
            faces.append((level*edge_count+i, level*edge_count+(i+1)%edge_count,
                          (level+1)*edge_count+(i+1)%edge_count,(level+1)*edge_count+i))
            indices.append(layers[level])
    faces.append(tuple(range(5*edge_count,6*edge_count)))
    indices.append(2)
    # Small pale fat veins on the exposed cut face.
    for stripe in (-.009,.008):
        start=len(verts)
        for x,y in ((-.031,stripe-.001),(.029,stripe+.001),
                    (.029,stripe+.003),(-.031,stripe+.001)):
            verts.append((center[0]+x*c-y*s,center[1]+x*s+y*c,
                          center[2]+.0142))
        faces.append(tuple(range(start,start+4)))
        indices.append(1)
    result=mesh(name,verts,faces,
                [m["lean"],m["fat"],m["lean_light"],m["skin"]], indices)
    bevel=result.modifiers.new("Soft cut edges", "BEVEL")
    bevel.width=.001
    bevel.segments=2
    bevel.affect="EDGES"
    bpy.context.view_layer.objects.active=result
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    result.data.materials.append(m["fat"])
    return result


def pot_with_meat(m):
    bowl(m)
    # Six staggered layers of ten. Later numbered slices are on top and
    # disappear first when taken in Unity.
    rng=random.Random(911)
    for layer,(radius,z) in enumerate(((.065,.022),(.087,.037),
                                       (.108,.052),(.112,.067),
                                       (.115,.082),(.105,.097))):
        for slot in range(10):
            i=layer*10+slot+1
            theta=2*math.pi*(slot+.18*(layer%2))/8+rng.uniform(-.16,.16)
            r=(radius+rng.uniform(-.012,.012)) if slot<8 else rng.uniform(0,.04)
            x=r*math.cos(theta)
            y=r*math.sin(theta)
            pork_piece("PorkPiece_%02d"%i,m,(x,y,z),
                       angle=theta+math.pi/2+rng.uniform(-.6,.6),seed=170+i)


def lone_piece(m):
    pork_piece("PorkPiece",m,(0,0,.002),seed=171)


def export(name, builder, m, out):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    builder(m)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active=next(iter(bpy.context.scene.objects))
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+".blend")))
    bpy.ops.export_scene.fbx(filepath=str(out/(name+".fbx")),
                             use_selection=True, apply_unit_scale=True,
                             object_types={"MESH"},axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False)
    print("Exported",name,len(bpy.context.scene.objects),"objects")


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    args.output.mkdir(parents=True,exist_ok=True)
    m={
        "metal":material("Pork pot brushed aluminium",(.63,.65,.64),.34),
        "metal_light":material("Pork pot silver rim",(.79,.80,.76),.28),
        "metal_dark":material("Pork pot dark handle",(.33,.35,.34),.43),
        "lean":material("Pork belly rose lean",(.41,.13,.17),.56),
        "lean_light":material("Pork belly pink lean",(.58,.29,.29),.55),
        "fat":material("Pork belly ivory fat",(.82,.73,.68),.45),
        "skin":material("Pork belly skin",(.65,.42,.36),.55),
    }
    export("Pot_PorkBelly",pot_with_meat,m,args.output)
    export("PorkBelly_Piece",lone_piece,m,args.output)


if __name__=="__main__":
    main()
