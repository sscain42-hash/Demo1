"""Stylised Zaun character from the concept art, built with Blender + ViperMesh.

White/silver spiky hair, red facial/abdominal/shoulder tattoos, cropped dark
leather top with crossed straps and gold buckles, arm bracers with buckles,
cargo pants with thigh pouches, layered red/black knee fabric and red boots.

Run: exec(compile(open(path).read(), path, 'exec'))
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector

OUT_DIR = r"D:\Demo1\character_model\ekko_character"
os.makedirs(OUT_DIR, exist_ok=True)

for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
    bpy.data.objects.remove(obj, do_unlink=True)

coll = bpy.data.collections.get("ZaunCharacter")
if coll is None:
    coll = bpy.data.collections.new("ZaunCharacter")
    bpy.context.scene.collection.children.link(coll)


def link_only(obj):
    for c in list(obj.users_collection):
        if c is not coll:
            c.objects.unlink(obj)
    if obj.name not in coll.objects:
        coll.objects.link(obj)


# ---------------------------------------------------------------- materials
def mat(name, color, metallic=0.0, roughness=0.5, emission=None, strength=0.0):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = roughness
    if emission is not None:
        if "Emission Color" in b.inputs:
            b.inputs["Emission Color"].default_value = (*emission, 1.0)
        if "Emission Strength" in b.inputs:
            b.inputs["Emission Strength"].default_value = strength
    return m


SKIN = mat("ZC_Skin", (0.66, 0.44, 0.34), 0.0, 0.72)
HAIR = mat("ZC_HairSilver", (0.58, 0.62, 0.67), 0.12, 0.55)
LEATHER = mat("ZC_Leather", (0.028, 0.036, 0.032), 0.15, 0.52)
LEATHER2 = mat("ZC_LeatherLight", (0.042, 0.055, 0.048), 0.15, 0.48)
CLOTH = mat("ZC_Cloth", (0.022, 0.026, 0.024), 0.0, 0.88)
RED = mat("ZC_RedLeather", (0.42, 0.018, 0.025), 0.15, 0.50)
GOLD = mat("ZC_Brass", (0.72, 0.52, 0.14), 1.0, 0.25)
TATTOO = mat("ZC_Tattoo", (0.68, 0.025, 0.045), 0.0, 0.85)
EYEWHITE = mat("ZC_EyeWhite", (0.92, 0.90, 0.86), 0.0, 0.35)
IRIS = mat("ZC_RedIris", (0.62, 0.03, 0.04), 0.0, 0.30, emission=(0.25, 0.01, 0.01), strength=0.5)
DARK = mat("ZC_Dark", (0.012, 0.015, 0.014), 0.0, 0.6)


# ---------------------------------------------------------------- helpers
def add_ellipsoid(name, center, radii, material, seg=20, rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings,
                                         radius=1.0, location=center)
    o = bpy.context.object
    o.name = name
    o.scale = radii
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material)
    for p in o.data.polygons:
        p.use_smooth = True
    link_only(o)
    return o


def add_cone_between(name, p1, p2, r1, r2, material, sides=14):
    p1, p2 = Vector(p1), Vector(p2)
    d = p2 - p1
    length = d.length
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=r1, radius2=r2,
                                    depth=length, location=(p1 + p2) * 0.5)
    o = bpy.context.object
    o.name = name
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    o.data.materials.append(material)
    for p in o.data.polygons:
        p.use_smooth = True
    link_only(o)
    return o


def add_box(name, center, size, rotation=(0, 0, 0), material=None, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center, rotation=rotation)
    o = bpy.context.object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material or LEATHER)
    if bevel > 0:
        mod = o.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        bpy.context.view_layer.objects.active = o
        try:
            bpy.ops.object.modifier_apply(modifier="Bevel")
        except Exception:
            pass
    link_only(o)
    return o


def add_torus(name, center, major, minor, rotation=(0, 0, 0),
              material=None, maj=32, min_seg=8, scale=None):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=maj, minor_segments=min_seg,
                                     location=center, rotation=rotation)
    o = bpy.context.object
    o.name = name
    if scale:
        o.scale = scale
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material or LEATHER)
    for p in o.data.polygons:
        p.use_smooth = True
    link_only(o)
    return o


def add_line(name, points, radius, material):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.resolution_u = 6
    cu.bevel_depth = radius
    cu.bevel_resolution = 2
    spl = cu.splines.new("POLY")
    spl.points.add(len(points) - 1)
    for i, p in enumerate(points):
        spl.points[i].co = (p[0], p[1], p[2], 1.0)
    o = bpy.data.objects.new(name, cu)
    coll.objects.link(o)
    o.data.materials.append(material)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.object
    link_only(o)
    return o


def loft(name, rings, material, cap=True):
    """rings: list of list of Vector, each ring same vertex count."""
    verts = [v for ring in rings for v in ring]
    faces = []
    n = len(rings[0])
    for i in range(len(rings) - 1):
        for j in range(n):
            faces.append((i * n + j, i * n + (j + 1) % n,
                          (i + 1) * n + (j + 1) % n, (i + 1) * n + j))
    if cap:
        faces.append(tuple(range(n - 1, -1, -1)))
        faces.append(tuple((len(rings) - 1) * n + j for j in range(n)))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    o = bpy.data.objects.new(name, mesh)
    coll.objects.link(o)
    o.data.materials.append(material)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def ellipse_ring(cx, cy, cz, rx, ry, count=16):
    return [Vector((cx + rx * math.cos(2 * math.pi * i / count),
                    cy + ry * math.sin(2 * math.pi * i / count), cz))
            for i in range(count)]


def buckle(name, center, scale=(1, 1, 1), rotation=(0, 0, 0)):
    add_torus(name + "_frame", center, 0.014 * scale[0], 0.0035,
              rotation=rotation, material=GOLD, maj=12, min_seg=6,
              scale=(1.0, 0.75 * scale[1], 1.0 * scale[2]))
    add_box(name + "_pin", center, (0.002, 0.002, 0.020 * scale[2]),
            rotation=rotation, material=GOLD)


# ================================================================ BODY
# torso skin base
torso_rings = [
    ellipse_ring(0, 0, 1.470, 0.158, 0.082),
    ellipse_ring(0, 0, 1.420, 0.168, 0.090),
    ellipse_ring(0, 0, 1.350, 0.148, 0.084),
    ellipse_ring(0, 0, 1.270, 0.134, 0.079),
    ellipse_ring(0, 0, 1.190, 0.120, 0.073),
    ellipse_ring(0, 0, 1.120, 0.108, 0.070),
    ellipse_ring(0, 0, 1.050, 0.116, 0.080),
]
loft("Torso_Skin", torso_rings, SKIN)
add_cone_between("Neck", (0, 0, 1.470), (0, 0, 1.570), 0.042, 0.038, SKIN, sides=16)

# cropped leather top overlay
top_rings = [
    ellipse_ring(0, 0, 1.475, 0.164, 0.089),
    ellipse_ring(0, 0, 1.420, 0.174, 0.096),
    ellipse_ring(0, 0, 1.350, 0.154, 0.090),
    ellipse_ring(0, 0, 1.285, 0.140, 0.085),
    ellipse_ring(0, 0, 1.265, 0.138, 0.084),
]
loft("Cropped_Top", top_rings, LEATHER)
for s in (1.0, -1.0):
    add_box("VestPanel", (s * 0.080, -0.076, 1.390),
            (0.070, 0.020, 0.130), rotation=(0, s * math.radians(6), 0),
            material=LEATHER2, bevel=0.004)

# high collar
add_torus("Collar", (0, 0, 1.475), 0.110, 0.026, material=LEATHER,
          maj=28, scale=(1.35, 0.92, 1.0))
add_torus("CollarTrim", (0, 0, 1.492), 0.108, 0.007, material=LEATHER2,
          maj=28, scale=(1.35, 0.92, 1.0))

# crossed chest straps + buckles
for s in (1.0, -1.0):
    add_box("ChestStrap", (s * 0.055, -0.100, 1.365),
            (0.038, 0.012, 0.33), rotation=(0, s * math.radians(28), 0),
            material=LEATHER2, bevel=0.003)
    buckle("ChestBuckle", (s * 0.092, -0.112, 1.345), (0.65, 0.65, 0.65),
           (0, s * math.radians(28), 0))
    buckle("ChestBuckleLow", (s * 0.028, -0.112, 1.290), (0.6, 0.6, 0.6),
           (0, s * math.radians(28), 0))
    add_box("StrapPocket", (s * 0.125, -0.090, 1.305),
            (0.045, 0.020, 0.060), material=LEATHER)

# side straps
for s in (1.0, -1.0):
    add_box("SideStrap", (s * 0.148, -0.030, 1.330),
            (0.018, 0.10, 0.030), rotation=(0, 0, 0), material=LEATHER2)
    buckle("SideBuckle", (s * 0.162, -0.085, 1.330), (0.7, 0.7, 0.7),
           (math.pi / 2, 0, 0))

# abdomen tattoo (spiral + small flame arc), on front surface y ~ -0.078
spiral = []
for i in range(46):
    t = i / 45.0
    a = t * math.pi * 3.2
    r = 0.050 * (1.0 - 0.78 * t)
    spiral.append((r * math.cos(a), -0.083 - 0.002 * math.sin(a),
                   1.175 + r * 1.15 * math.sin(a)))
add_line("Tattoo_Spiral", spiral, 0.0035, TATTOO)
add_line("Tattoo_Flame", [
    (-0.030, -0.081, 1.245), (-0.017, -0.083, 1.265),
    (-0.004, -0.084, 1.250), (0.010, -0.083, 1.272),
    (0.025, -0.081, 1.245)], 0.0032, TATTOO)

# waist / hips
add_ellipsoid("Hips", (0, 0, 1.010), (0.138, 0.090, 0.105), LEATHER)
add_torus("WaistBelt", (0, 0, 1.055), 0.135, 0.022, material=LEATHER2,
          maj=32, scale=(1.0, 0.70, 1.0))
buckle("WaistBuckle", (0, -0.101, 1.050), (1.1, 1.1, 1.1))
for s in (1.0, -1.0):
    buckle("BeltSideBuckle", (s * 0.105, -0.070, 1.055), (0.75, 0.75, 0.75))

# ================================================================ HEAD
add_ellipsoid("Head", (0, 0, 1.655), (0.106, 0.103, 0.132), SKIN, seg=24, rings=16)
add_ellipsoid("Chin", (0, -0.014, 1.585), (0.060, 0.072, 0.045), SKIN)
for s in (1.0, -1.0):
    add_ellipsoid("Ear", (s * 0.106, 0.002, 1.655), (0.018, 0.020, 0.035), SKIN)
    # eyes (larger, sharper anime style)
    add_ellipsoid("Eye", (s * 0.045, -0.095, 1.670),
                  (0.029, 0.012, 0.013), EYEWHITE, seg=16, rings=10)
    add_ellipsoid("Iris", (s * 0.045, -0.105, 1.670),
                  (0.012, 0.005, 0.012), IRIS, seg=12, rings=8)
    add_box("Brow", (s * 0.047, -0.099, 1.692), (0.050, 0.008, 0.007),
            rotation=(0, 0, s * math.radians(-11)), material=DARK)
    # red cheek markings
    add_line("FaceMark", [
        (s * 0.052, -0.093, 1.635), (s * 0.065, -0.088, 1.622),
        (s * 0.076, -0.078, 1.605)], 0.0040, TATTOO)
add_box("Mouth", (0, -0.103, 1.608), (0.024, 0.004, 0.003), material=DARK)
add_cone_between("Nose", (0, -0.100, 1.652), (0, -0.112, 1.633),
                 0.010, 0.005, SKIN, sides=10)

# layered silver hair: short crown spikes + swept bangs + side locks
add_ellipsoid("HairCap", (0, 0.008, 1.715), (0.112, 0.110, 0.075), HAIR,
              seg=22, rings=12)
spikes = [
    (0.00, 0.00, 0.095, 0.028, (0.0, 0.15, 0.0)),
    (-0.045, -0.015, 0.085, 0.026, (-0.30, 0.10, 0.0)),
    (0.045, -0.015, 0.085, 0.026, (0.30, 0.10, 0.0)),
    (-0.075, 0.025, 0.075, 0.024, (-0.55, 0.25, 0.0)),
    (0.075, 0.025, 0.075, 0.024, (0.55, 0.25, 0.0)),
    (-0.090, 0.060, 0.065, 0.022, (-0.70, 0.40, 0.0)),
    (0.090, 0.060, 0.065, 0.022, (0.70, 0.40, 0.0)),
    (0.00, -0.060, 0.080, 0.028, (0.0, -0.45, 0.0)),
    (-0.055, -0.055, 0.070, 0.024, (-0.40, -0.35, 0.0)),
    (0.055, -0.055, 0.070, 0.024, (0.40, -0.35, 0.0)),
    (-0.040, 0.080, 0.060, 0.022, (-0.25, 0.60, 0.0)),
    (0.040, 0.080, 0.060, 0.022, (0.25, 0.60, 0.0)),
    (0.00, 0.090, 0.070, 0.026, (0.0, 0.75, 0.0)),
]
for i, (x, y, h, r, tilt) in enumerate(spikes):
    base = Vector((x, y + 0.010, 1.762))
    direction = Vector((tilt[0], tilt[1], 1.0)).normalized()
    add_cone_between("HairSpike_%02d" % i, base, base + direction * h,
                     r, 0.001, HAIR, sides=9)

# bangs sweeping down across the forehead
for i, (x, drop, tilt) in enumerate([
        (-0.075, 0.090, -0.45), (-0.045, 0.105, -0.25),
        (-0.012, 0.095, -0.10), (0.020, 0.110, 0.12),
        (0.055, 0.095, 0.32), (0.080, 0.080, 0.50)]):
    base = Vector((x, -0.075, 1.760))
    tip = Vector((x + tilt * 0.045, -0.108, 1.760 - drop))
    add_cone_between("Bang_%02d" % i, base, tip, 0.026, 0.002, HAIR, sides=8)

# side locks beside the ears
for s in (1.0, -1.0):
    add_cone_between("SideLock", (s * 0.100, 0.005, 1.740),
                     (s * 0.112, -0.020, 1.625), 0.022, 0.004, HAIR, sides=9)

# ================================================================ ARMS
for s in (1.0, -1.0):
    shoulder = (s * 0.184, 0.0, 1.438)
    elbow = (s * 0.420, 0.0, 1.255)
    wrist = (s * 0.625, 0.0, 1.070)

    add_ellipsoid("Shoulder", shoulder, (0.045, 0.050, 0.052), SKIN)
    add_cone_between("UpperArm", shoulder, elbow, 0.042, 0.035, SKIN)

    # shoulder red tattoo arcs
    for k in range(3):
        pts = []
        for i in range(12):
            t = i / 11.0
            a = -0.9 + t * 1.9 + k * 0.35
            px = s * (0.190 + 0.045 * t)
            py = -0.050 * math.cos(a) - 0.012
            pz = 1.440 - 0.055 * t + 0.035 * math.sin(a)
            pts.append((px, py, pz))
        add_line("ShoulderTattoo_%d" % k, pts, 0.0030, TATTOO)

    add_ellipsoid("Elbow", elbow, (0.050, 0.050, 0.050), LEATHER)
    # bracer
    add_cone_between("Bracer", elbow, wrist, 0.055, 0.043, LEATHER, sides=16)
    add_torus("BracerCuff", wrist, 0.050, 0.008, material=RED, maj=20)
    add_torus("BracerTop", (s * 0.440, 0, 1.240), 0.055, 0.007,
              material=RED, maj=20)

    # buckles along outer forearm
    for k in range(5):
        t = (k + 0.5) / 5.0
        px = s * (0.440 + (0.625 - 0.440) * t)
        pz = 1.240 + (1.070 - 1.240) * t
        add_box("BracerStrap", (px, -0.048, pz), (0.010, 0.075, 0.016),
                rotation=(0, 0, 0), material=LEATHER2)
        buckle("BracerBuckle", (px, -0.090, pz), (0.62, 0.62, 0.62))

    # hand / fingerless glove
    palm = (s * 0.656, 0.0, 1.045)
    add_ellipsoid("Palm", palm, (0.042, 0.024, 0.048), LEATHER)
    for f in range(4):
        fx = s * (0.675 + f * 0.011)
        fy = (f - 1.5) * 0.013
        add_cone_between("Finger_%d" % f,
                         (s * 0.680, fy, 1.020),
                         (fx + s * 0.032, fy, 0.975),
                         0.008, 0.005, SKIN, sides=8)
    add_cone_between("Thumb",
                     (s * 0.635, -0.020, 1.035),
                     (s * 0.665, -0.045, 1.000),
                     0.011, 0.007, SKIN, sides=8)

# ================================================================ LEGS
for s in (1.0, -1.0):
    hip = (s * 0.086, 0.0, 0.965)
    knee = (s * 0.098, 0.0, 0.535)
    ankle = (s * 0.100, 0.0, 0.150)

    add_cone_between("Thigh", hip, knee, 0.076, 0.058, CLOTH, sides=20)
    add_ellipsoid("Knee", knee, (0.068, 0.070, 0.070), LEATHER)
    add_cone_between("Shin", knee, ankle, 0.067, 0.046, LEATHER, sides=16)

    # thigh cargo pouch
    px = s * 0.180
    add_box("ThighPouch", (px, -0.010, 0.790),
            (0.045, 0.070, 0.145), material=LEATHER, bevel=0.004)
    add_box("PouchFlap", (px, -0.050, 0.838),
            (0.050, 0.012, 0.060), material=LEATHER2)
    buckle("PouchBuckle", (px, -0.065, 0.830), (0.7, 0.7, 0.7))

    # thigh straps + buckles
    for z, r in [(0.735, 0.082), (0.625, 0.074)]:
        add_torus("ThighStrap", (s * 0.092, 0, z), r, 0.006,
                  material=LEATHER2, maj=24)
        buckle("ThighBuckle", (s * 0.092, -0.088, z), (0.7, 0.7, 0.7))

    # layered red/black fabric at knee
    add_cone_between("RedKneeFabric", (s * 0.098, 0, 0.585),
                     (s * 0.098, 0, 0.455), 0.072, 0.090, RED, sides=20)
    add_torus("KneeFabricTrim", (s * 0.098, 0, 0.460), 0.087, 0.006,
              material=LEATHER, maj=24)
    add_box("KneeFabricTab", (s * 0.098, -0.105, 0.505),
            (0.030, 0.010, 0.080), material=LEATHER2)
    buckle("KneeFabricBuckle", (s * 0.098, -0.112, 0.535), (0.8, 0.8, 0.8))

    # boot shaft + toe + sole
    add_cone_between("BootShaft", (s * 0.100, 0, 0.320),
                     (s * 0.100, 0, 0.060), 0.062, 0.070, LEATHER, sides=16)
    add_ellipsoid("BootToe", (s * 0.100, -0.050, 0.060),
                  (0.073, 0.105, 0.045), LEATHER)
    add_ellipsoid("RedSole", (s * 0.100, -0.015, 0.020),
                  (0.078, 0.115, 0.022), RED)
    for z in (0.260, 0.190):
        add_torus("BootBand", (s * 0.100, 0, z), 0.064, 0.007,
                  material=RED, maj=24)
        buckle("BootBuckle", (s * 0.100, -0.073, z), (0.7, 0.7, 0.7))
    add_torus("ToeBand", (s * 0.100, -0.045, 0.065), 0.060, 0.006,
              material=RED, maj=24, rotation=(math.pi / 2, 0, 0),
              scale=(1.0, 1.35, 1.0))

# ================================================================ finish
parts = [o for o in coll.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
char = bpy.context.object
char.name = "Ekko_Character"
char.data.name = "Ekko_Character_Mesh"

bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
try:
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(42.0))
except Exception:
    bpy.ops.object.shade_flat()

# ---------------------------------------------------------------- render rig
scene = bpy.context.scene
for o in [o for o in bpy.data.objects
          if o.type in {"CAMERA", "LIGHT"} and o.name.startswith("ZC_")]:
    bpy.data.objects.remove(o, do_unlink=True)

cam_data = bpy.data.cameras.new("ZC_Cam")
cam = bpy.data.objects.new("ZC_Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (0.0, -4.25, 1.02)
cam_data.lens = 58.0
target = Vector((0.0, 0.0, 0.93))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

for name, loc, energy, size, color in [
        ("ZC_Key", (-1.9, -2.4, 2.6), 125.0, 2.0, (1.00, 0.96, 0.90)),
        ("ZC_Rim", (1.8, 0.9, 2.1), 130.0, 1.5, (0.55, 0.80, 1.00)),
        ("ZC_Fill", (1.4, -2.0, 0.7), 55.0, 1.8, (0.85, 0.92, 1.00))]:
    ld = bpy.data.lights.new(name, type="AREA")
    ld.energy = energy
    ld.size = size
    ld.color = color
    lo = bpy.data.objects.new(name, ld)
    lo.location = loc
    d = Vector((0.0, 0.0, 0.9)) - Vector(loc)
    lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(lo)

if scene.world is None:
    scene.world = bpy.data.worlds.new("ZC_World")
scene.world.use_nodes = True
bg = scene.world.node_tree.nodes.get("Background")
if bg:
    bg.inputs[0].default_value = (0.055, 0.060, 0.070, 1.0)
    bg.inputs[1].default_value = 0.8

scene.render.resolution_x = 900
scene.render.resolution_y = 1350
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
try:
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "Medium High Contrast"
except Exception:
    pass

d = char.dimensions
print("ZC_OK verts=%d polys=%d materials=%d dims=(%.3f, %.3f, %.3f)" % (
    len(char.data.vertices), len(char.data.polygons),
    len(char.data.materials), d.x, d.y, d.z))
