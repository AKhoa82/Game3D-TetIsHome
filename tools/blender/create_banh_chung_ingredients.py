"""Create FBX and Blender sources for three bánh chưng ingredients.

Run: blender --background --python create_banh_chung_ingredients.py -- --output FOLDER
"""
import argparse
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def material(name, color, roughness=0.8):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    return mat


def mesh_object(name, verts, faces, mat):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    if "grain" in name.lower() or "bean" in name.lower() or "leaf" in name.lower():
        for polygon in mesh.polygons:
            polygon.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def band(name, rings, mat, cap_start=False, cap_end=False):
    count = len(rings[0])
    verts = [v for ring in rings for v in ring]
    faces = []
    for j in range(len(rings)-1):
        for i in range(count):
            faces.append((j*count+i, j*count+(i+1)%count,
                          (j+1)*count+(i+1)%count, (j+1)*count+i))
    if cap_start:
        center = len(verts)
        verts.append((0, 0, rings[0][0][2]))
        for i in range(count):
            faces.append((center, (i+1)%count, i))
    if cap_end:
        center = len(verts)
        verts.append((0, 0, rings[-1][0][2]))
        offset = (len(rings)-1)*count
        for i in range(count):
            faces.append((center, offset+i, offset+(i+1)%count))
    return mesh_object(name, verts, faces, mat)


def basket(m):
    n = 80
    # A shallow, round Vietnamese bamboo thung: curved bottom and broad 48 cm lip.
    profile = [(0.004, .075), (.010, .107), (.025, .143),
               (.048, .178), (.080, .207), (.120, .230), (.156, .240)]
    def wall_radius(z):
        for (z0,r0),(z1,r1) in zip(profile,profile[1:]):
            if z <= z1:
                t=max(0,min(1,(z-z0)/(z1-z0)))
                return r0+(r1-r0)*t
        return profile[-1][1]
    rings = [[(r*math.cos(i*2*math.pi/n), r*math.sin(i*2*math.pi/n), z)
              for i in range(n)] for z,r in profile]
    band("Basket woven foundation", rings, m["bamboo_dark"], cap_start=True)
    band("Basket inside", [[(r*.985*math.cos(i*2*math.pi/n),
                             r*.985*math.sin(i*2*math.pi/n), z+.001)
                            for i in range(n)] for z,r in reversed(profile)],
         m["bamboo_inner"], cap_end=True)
    # Weave is also visible inside once the ingredients are nearly gone.
    for j in range(9):
        z=.022+j*.0155
        r=wall_radius(z)*.965
        upper=[(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z+.002)
               for i in range(n)]
        lower=[(r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z-.002)
               for i in range(n)]
        band("Basket inner horizontal weave %02d"%j,[upper,lower],
             m["bamboo_light"] if j%2 else m["bamboo_mid"])
    inner_verts,inner_faces=[],[]
    for k in range(48):
        theta=2*math.pi*k/48
        start=len(inner_verts)
        for j in range(18):
            z=.018+j*.135/17
            r=wall_radius(z)*.967
            for off in (-.003,.003):
                a=theta+off/r
                inner_verts.append((r*math.cos(a),r*math.sin(a),z))
            if j:
                q=start+2*(j-1)
                inner_faces.append((q,q+2,q+3,q+1))
    mesh_object("Basket inner upright weave",inner_verts,inner_faces,m["bamboo_light"])
    # Diagonal radial strips alternate over and under the circular weft.
    for side in range(2):
        verts, faces = [], []
        for k in range(64):
            theta = 2*math.pi*(k+.5*side)/64
            start = len(verts)
            for j in range(21):
                t = j/20
                z = .011 + .142*t
                r = wall_radius(z) + .004 + (.0015 if (j+k)%2 else 0)
                a = theta + (.045 if side==0 else -.045)*t
                width = .0045
                for offset in (-width, width):
                    angle = a + offset/r
                    verts.append((r*math.cos(angle), r*math.sin(angle), z))
                if j:
                    q = start + (j-1)*2
                    faces.append((q,q+1,q+3,q+2))
        mesh_object("Basket upright strips %d" % side, verts, faces,
                    m["bamboo_light"] if side == 0 else m["bamboo_mid"])

    for j in range(10):
        z = .018 + j*.0139
        r = wall_radius(z) + .006
        ring_pair = []
        for zz in (z-.0031,z+.0031):
            ring_pair.append([((r+.0015*math.sin(2*math.pi*i/8+j))*math.cos(i*2*math.pi/n),
                               (r+.0015*math.sin(2*math.pi*i/8+j))*math.sin(i*2*math.pi/n),zz)
                              for i in range(n)])
        band("Basket horizontal weave %02d" % j, ring_pair,
             m["bamboo_light"] if j%2 else m["bamboo_mid"])

    # Rounded wrapped rim, made as an 8-sided tube.
    verts, faces = [], []
    for i in range(96):
        a = 2*math.pi*i/96
        for j in range(10):
            b = 2*math.pi*j/10
            rr = .240 + .010*math.cos(b)
            verts.append((rr*math.cos(a),rr*math.sin(a),.156+.010*math.sin(b)))
    for i in range(96):
        for j in range(10):
            faces.append((i*10+j,((i+1)%96)*10+j,
                          ((i+1)%96)*10+(j+1)%10,i*10+(j+1)%10))
    mesh_object("Basket rolled bamboo rim", verts, faces, m["bamboo_light"])

    # Short lashings across the lip, visible like the reference thung.
    for k in range(12):
        a = 2*math.pi*k/12
        verts, faces = [], []
        for j in range(7):
            b = -math.pi*.15 + j*math.pi*1.3/6
            r = .240 + .011*math.cos(b)
            z = .156 + .011*math.sin(b)
            for off in (-.003,.003):
                aa = a+off/r
                verts.append((r*math.cos(aa),r*math.sin(aa),z))
            if j:
                q=2*(j-1)
                faces.append((q,q+1,q+3,q+2))
        mesh_object("Basket rim lashing %02d"%k,verts,faces,m["bamboo_mid"])


def grain_shape(kind, center, angle, scale, verts, faces):
    # Smooth, rounded grains with a full underside; rice is long and tapered,
    # split mung bean is shorter, thicker and slightly flattened.
    if kind == "rice":
        half, width, height = .0039*scale, .00135*scale, .00130*scale
    else:
        half, width, height = .0023*scale, .00195*scale, .0013*scale
    c,s = math.cos(angle),math.sin(angle)
    start = len(verts)
    def point(x,y,z):
        verts.append((center[0]+x*c-y*s,center[1]+x*s+y*c,center[2]+z))
    point(-half,0,0)
    sectors=8
    rings=((-half*.65,.68),(0,1),(half*.65,.68))
    for x,r in rings:
        for j in range(sectors):
            a=2*math.pi*j/sectors
            point(x,width*r*math.cos(a),height*r*math.sin(a))
    point(half,0,0)
    for j in range(sectors):
        faces.append((start,start+1+(j+1)%sectors,start+1+j))
        for k in range(len(rings)-1):
            a=start+1+k*sectors+j
            b=start+1+k*sectors+(j+1)%sectors
            faces.append((a,b,b+sectors,a+sectors))
        a=start+1+(len(rings)-1)*sectors+j
        b=start+1+(len(rings)-1)*sectors+(j+1)%sectors
        faces.append((start+1+len(rings)*sectors,a,b))


def single_grain(kind, m):
    verts,faces=[],[]
    grain_shape(kind,(0,0,.0015),0,1,verts,faces)
    mesh_object("Single " + ("sticky rice grain" if kind=="rice" else "split mung bean"),
                verts,faces,m["rice_grain"] if kind=="rice" else m["mung_grain"])


def food_volume(kind, m):
    base=m["rice_base"] if kind=="rice" else m["mung_base"]
    grain=m["rice_grain"] if kind=="rice" else m["mung_grain"]
    wall=[(.006,.075),(.010,.107),(.025,.143),(.048,.178),
          (.080,.207),(.120,.230),(.156,.240)]
    def wall_radius(z):
        for (z0,r0),(z1,r1) in zip(wall,wall[1:]):
            if z<=z1:
                return r0+(r1-r0)*max(0,min(1,(z-z0)/(z1-z0)))
        return wall[-1][1]
    # Five even, rounded levels. Only the level matching the remaining portions
    # is displayed by BasketIngredientSource. Level zero leaves the basket empty.
    levels=[(.046,.010),(.075,.012),(.104,.014),(.133,.016),(.160,.018)]
    for stock,(top,domed) in enumerate(levels,1):
        rng=random.Random((773 if kind=="rice" else 814)+stock)
        rim_radius=wall_radius(top)-.010
        rings=[]
        side_profile=[(.007,.055),(.015,.102),(.028,.135),(.045,.161),
                      (.075,.192),(.104,.214),(.133,.226),(.160,.230)]
        for z,r in side_profile:
            if z>top:
                break
            rings.append([(r*math.cos(2*math.pi*i/64),
                           r*math.sin(2*math.pi*i/64),z) for i in range(64)])
        if rings[-1][0][2]<top:
            rings.append([(rim_radius*math.cos(2*math.pi*i/64),
                           rim_radius*math.sin(2*math.pi*i/64),top) for i in range(64)])
        for fraction in (.72,.4,.001):
            r=rim_radius*fraction
            z=top+domed*(1-fraction*fraction)
            rings.append([(r*math.cos(2*math.pi*i/64),
                           r*math.sin(2*math.pi*i/64),z) for i in range(64)])
        band("FillStage_%d_Core"%stock,rings,base)
        verts,faces=[],[]
        top_count=int(3400*(rim_radius/.230)**2)
        for _ in range(top_count):
            radius=rim_radius*math.sqrt(rng.random())
            theta=rng.random()*2*math.pi
            z=top+domed*(1-(radius/rim_radius)**2)+rng.uniform(-.001,.002)
            grain_shape(kind,(radius*math.cos(theta),radius*math.sin(theta),z),
                        rng.random()*2*math.pi,rng.uniform(.83,1.17),verts,faces)
        # Grains at the exposed circular edge hide the smooth core silhouette.
        for _ in range(int(650*rim_radius/.230)):
            theta=rng.random()*2*math.pi
            radius=rim_radius+rng.uniform(-.002,.003)
            z=top+rng.uniform(-.006,.003)
            grain_shape(kind,(radius*math.cos(theta),radius*math.sin(theta),z),
                        rng.random()*2*math.pi,rng.uniform(.83,1.17),verts,faces)
        mesh_object("FillStage_%d_Grains"%stock,verts,faces,grain)


def food_handful(kind, m):
    """A single compact portion that can be picked up and put on a dong leaf."""
    rng=random.Random(1229 if kind=="rice" else 4321)
    base=m["rice_base"] if kind=="rice" else m["mung_base"]
    grain=m["rice_grain"] if kind=="rice" else m["mung_grain"]
    # Slightly irregular low mound, 17 cm wide with a flat bottom at z=0.
    profile=[(0,.001),(.001,.065),(.004,.079),(.010,.086),
             (.019,.081),(.028,.069),(.036,.050),(.041,.030),(.043,.001)]
    rings=[]
    for z,r in profile:
        rings.append([((r*(1+.035*math.sin(5*2*math.pi*i/64)+.02*math.cos(9*2*math.pi*i/64)))
                       *math.cos(2*math.pi*i/64),
                       (r*(1+.035*math.sin(5*2*math.pi*i/64)+.02*math.cos(9*2*math.pi*i/64)))
                       *math.sin(2*math.pi*i/64),z) for i in range(64)])
    band("Compact " + kind + " portion body",rings,base)
    def surface_height(radius):
        # Interpolate the domed upper profile from edge to center.
        upper=[(.001,.043),(.030,.041),(.050,.036),(.069,.028),
               (.081,.019),(.086,.010)]
        for (r0,z0),(r1,z1) in zip(upper,upper[1:]):
            if radius<=r1:
                t=max(0,min(1,(radius-r0)/(r1-r0)))
                return z0+(z1-z0)*t
        return .010
    verts,faces=[],[]
    for _ in range(2800 if kind=="rice" else 3600):
        radius=.085*math.sqrt(rng.random())
        theta=rng.random()*2*math.pi
        z=surface_height(radius)+rng.uniform(-.0004,.0015)
        grain_shape(kind,(radius*math.cos(theta),radius*math.sin(theta),z),
                    rng.random()*2*math.pi,rng.uniform(.8,1.2),verts,faces)
    # Grains continue down the curved sides; no smooth solid edge is exposed.
    for _ in range(1900 if kind=="rice" else 2400):
        z=rng.uniform(.001,.027)
        if z<.010:
            r=.079+(z-.004)*.007/.006
        elif z<.019:
            r=.086-(z-.010)*.005/.009
        else:
            r=.081-(z-.019)*.012/.009
        theta=rng.random()*2*math.pi
        r+=rng.uniform(.001,.003)
        grain_shape(kind,(r*math.cos(theta),r*math.sin(theta),z),
                    rng.random()*2*math.pi,rng.uniform(.8,1.15),verts,faces)
    mesh_object("Visible individual " + kind + " grains on portion",verts,faces,grain)


def leaf_texture(name, output, reverse=False):
    """Paint dense curved ribs, a pale midrib and small colour variations."""
    width, height = 512, 1024
    image = bpy.data.images.new(name, width=width, height=height, alpha=True)
    pixels = [0.0] * (width * height * 4)
    for y in range(height):
        t = (y + .5) / height
        for x in range(width):
            u = (x + .5) / width * 2 - 1
            distance = abs(u)
            phase = ((t - .06 * distance**1.3 + .0025 * math.sin(t * 23 + u * 5))
                     * 43) * 2 * math.pi
            ridge = max(0, math.cos(phase)) ** 4
            groove = max(0, math.cos(phase + .9)) ** 7
            midrib = math.exp(-(u / .035) ** 2) * math.sin(math.pi * t) ** .5
            edge = max(0, (distance - .82) / .18)
            grain = (.5 * math.sin(x * .13 + y * .037)
                     + .3 * math.sin(x * .047 - y * .091)
                     + .2 * math.sin(x * .31 + y * .23))
            broad = (.035 * math.sin(t * 14 + u * 3)
                     + .018 * math.sin(u * 32 + t * 2)
                     + .018 * grain)
            if reverse:
                base = (.20, .43, .14)
                vein = .09 * ridge - .023 * groove + .20 * midrib
            else:
                base = (.11, .45, .075)
                vein = .14 * ridge - .045 * groove + .24 * midrib
            shade = broad + vein - .055 * edge - .028 * distance
            index = (y * width + x) * 4
            pixels[index:index + 4] = (
                max(0, min(1, base[0] + shade * .70)),
                max(0, min(1, base[1] + shade)),
                max(0, min(1, base[2] + shade * .38)), 1.0)
    image.pixels.foreach_set(pixels)
    image.filepath_raw = str(output / (name + ".png"))
    image.file_format = "PNG"
    image.save()
    return image


def apply_leaf_texture(mat, image, roughness):
    nodes = mat.node_tree.nodes
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = image
    bsdf = nodes.get("Principled BSDF")
    mat.node_tree.links.new(texture.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = roughness


def add_leaf(name, origin, angle, height, mats, scale=1.0):
    verts, faces, under_faces = [], [], []
    rows, cols = 144, 24
    def surface(u, t, lift=0):
        y = (t - .48) * .62 * scale
        half = .145 * math.sin(math.pi * t) ** .73 * scale
        half *= 1 + .025 * math.sin(t * math.pi * 5 + angle)
        x = half * u + .003 * math.sin(t * math.pi * 2 + angle) * math.sin(math.pi * t)
        rib_phase = ((t - .06 * abs(u)**1.3) * 43) * 2 * math.pi
        rib_relief = .00095 * max(0, math.cos(rib_phase)) ** 6
        z = height + .008 * (1-u*u) * math.sin(math.pi*t) + .005*u*u
        z += .002 * math.sin(t*math.pi*5+u*2)
        z += .0035 * math.exp(-(u / .065) ** 2) * math.sin(math.pi*t)
        z += rib_relief * math.sin(math.pi*t) * min(1, abs(u) * 5)
        z += lift
        return (x*math.cos(angle)-y*math.sin(angle)+origin[0],
                x*math.sin(angle)+y*math.cos(angle)+origin[1], z)
    for i in range(rows+1):
        t = i/rows
        for j in range(cols+1):
            u = j/cols*2-1
            verts.append(surface(u, t))
    for i in range(rows):
        for j in range(cols):
            a = i*(cols+1)+j
            faces.append((a,a+1,a+cols+2,a+cols+1))
            under_faces.append((a+cols+1,a+cols+2,a+1,a))
    for label, polygons, material_key in ((" green face", faces, "leaf"),
                                          (" reverse face", under_faces, "leaf_back")):
        obj = mesh_object(name + label, verts, polygons, mats[material_key])
        uv = obj.data.uv_layers.new(name="Leaf UV")
        for polygon in obj.data.polygons:
            for loop_index in polygon.loop_indices:
                vertex_index = obj.data.loops[loop_index].vertex_index
                uv.data[loop_index].uv = ((vertex_index % (cols + 1)) / cols,
                                          (vertex_index // (cols + 1)) / rows)
    # Raised midrib and many thin veins follow the curved surface.
    vein_verts, vein_faces = [], []
    def ribbon(points, width):
        start = len(vein_verts)
        for k,(x,y,z) in enumerate(points):
            prev = Vector(points[max(0,k-1)])
            nxt = Vector(points[min(len(points)-1,k+1)])
            tangent = nxt-prev
            tangent.z = 0
            tangent.normalize()
            normal = Vector((-tangent.y,tangent.x,0)) * width
            vein_verts.extend([(x-normal.x,y-normal.y,z),(x+normal.x,y+normal.y,z)])
            if k:
                q=start+2*(k-1)
                vein_faces.append((q,q+1,q+3,q+2))
    def pos(x,y,z):
        return (x*math.cos(angle)-y*math.sin(angle)+origin[0],
                x*math.sin(angle)+y*math.cos(angle)+origin[1],z)
    ribbon([surface(0, i/100, .0012) for i in range(101)], .0024*scale)
    for side in (-1,1):
        for i in range(2, 42):
            t0 = i/43 + .003 * math.sin(i * 12.98)
            ribbon([surface(side * (.045 + .88*k/8),
                            min(.995, t0 + .06 * (k/8)**1.3), .0009)
                    for k in range(9)], .00055*scale)
    mesh_object(name + " veins", vein_verts, vein_faces, mats["vein"])
    # Long cut stalk at the base.
    stem_verts, stem_faces = [], []
    for i in range(7):
        y=(-.48*.62-.09+i*.015)*scale
        for s in (-1,1):
            stem_verts.append(pos(s*.003*scale,y,height+.002))
        if i:
            a=2*(i-1)
            stem_faces.append((a,a+1,a+3,a+2))
    mesh_object(name + " stalk",stem_verts,stem_faces,mats["stem"])


def leaf_bundle(m):
    for i in range(12):
        add_leaf("Dong leaf %02d" % (i+1), ((i-5.5)*.010,0),
                 math.radians((i-5.5)*4), .012+i*.002, m, 1.0-(i%3)*.025)
    # A thin reddish tie around the twelve stalks.
    verts,faces=[],[]
    for j in range(2):
        y=-.321+j*.008
        for i in range(32):
            a=2*math.pi*i/32
            verts.append((.063*math.cos(a),y,.024+.018*math.sin(a)))
    for i in range(32):
        faces.append((i,(i+1)%32,32+(i+1)%32,32+i))
    mesh_object("Red tie around dong leaf stalks",verts,faces,m["tie"])


def export(name, builder, mats, output, save_blend=True):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    builder(mats)
    for obj in bpy.context.scene.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = next(iter(bpy.context.scene.objects))
    if save_blend:
        bpy.ops.wm.save_as_mainfile(filepath=str(output/(name+".blend")))
    bpy.ops.export_scene.fbx(filepath=str(output/(name+".fbx")), use_selection=True,
                             apply_unit_scale=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", add_leaf_bones=False)
    print("Exported", name, "objects", len(bpy.context.scene.objects))


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--only-leaves", action="store_true")
    parser.add_argument("--only-bundle", action="store_true")
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    output=args.output
    output.mkdir(parents=True,exist_ok=True)
    mats={
        "bamboo_dark":material("Basket dark bamboo",(.33,.19,.08)),
        "bamboo_inner":material("Basket inside bamboo",(.48,.30,.12)),
        "bamboo_mid":material("Basket medium bamboo",(.54,.34,.14)),
        "bamboo_light":material("Basket golden bamboo",(.68,.47,.21)),
        "rice_base":material("Sticky rice white base",(.82,.81,.73)),
        "rice_grain":material("Sticky rice ivory grains",(.94,.93,.86)),
        "mung_base":material("Mung bean warm yellow base",(.67,.49,.12)),
        "mung_grain":material("Split mung bean yellow grains",(.92,.72,.24)),
        "leaf":material("Dong leaf green front",(.055,.20,.07)),
        "leaf_back":material("Dong leaf muted reverse",(.08,.17,.065)),
        "vein":material("Dong leaf pale veins",(.20,.37,.14)),
        "stem":material("Dong leaf stalk",(.17,.29,.10)),
        "tie":material("Dong leaf red tie",(.55,.13,.12)),
    }
    front = leaf_texture("DongLeaf_Front", output)
    back = leaf_texture("DongLeaf_Back", output, reverse=True)
    apply_leaf_texture(mats["leaf"], front, .36)
    apply_leaf_texture(mats["leaf_back"], back, .57)
    if not args.only_leaves and not args.only_bundle:
        export("Basket_StickyRice", lambda m:(basket(m),food_volume("rice",m)), mats, output)
        export("Basket_MungBeans", lambda m:(basket(m),food_volume("mung",m)), mats, output)
        export("StickyRice_Grain", lambda m:single_grain("rice",m), mats, output)
        export("MungBean_SplitGrain", lambda m:single_grain("mung",m), mats, output)
        export("StickyRice_Handful", lambda m:food_handful("rice",m), mats, output)
        export("MungBean_Handful", lambda m:food_handful("mung",m), mats, output)
    if not args.only_bundle:
        export("DongLeaf_Single", lambda m:add_leaf("Dong leaf",(0,0),0,.012,m), mats, output,
               save_blend=not args.only_leaves)
    export("DongLeaves_Bundle", leaf_bundle, mats, output,
           save_blend=not (args.only_leaves or args.only_bundle))


if __name__=="__main__":
    main()
