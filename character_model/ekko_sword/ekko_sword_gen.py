"""Ekko (League of Legends) sword - procedural build script (v3).

Zaun-tech blade: steel body with glowing cyan cutting edges and an energy
fuller line, a chisel-ish tapered tip, a circular "time core" guard with
clock ticks, spokes and an emissive ring, angled horns, a wrapped grip and
a hex pommel with a time gem.

Run inside Blender:
    exec(compile(open(path).read(), path, 'exec'))
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector

OUT_DIR = r"D:\Demo1\character_model\ekko_sword"
os.makedirs(OUT_DIR, exist_ok=True)
HALF_PI = math.pi / 2.0

# ---------------------------------------------------------------- scene reset
for obj in [o for o in bpy.data.objects if o.type == "MESH"]:
    bpy.data.objects.remove(obj, do_unlink=True)

coll = bpy.data.collections.get("EkkoSword")
if coll is None:
    coll = bpy.data.collections.new("EkkoSword")
    bpy.context.scene.collection.children.link(coll)


def link_only(obj):
    for c in list(obj.users_collection):
        if c is not coll:
            c.objects.unlink(obj)
    if obj.name not in coll.objects:
        coll.objects.link(obj)


# ------------------------------------------------------------------ materials
def make_material(name, color, metallic=0.0, roughness=0.5,
                  emission=None, strength=0.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (
                emission[0], emission[1], emission[2], 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = strength
    return mat


M_STEEL = make_material("Ekko_Steel", (0.46, 0.50, 0.56), 1.0, 0.30)
M_EDGE = make_material("Ekko_EnergyEdge", (0.02, 0.22, 0.30), 0.0, 0.25,
                       emission=(0.02, 0.55, 1.00), strength=1.45)
M_DARK = make_material("Ekko_DarkMetal", (0.035, 0.040, 0.050), 0.95, 0.40)
M_BRASS = make_material("Ekko_Brass", (0.55, 0.36, 0.09), 1.0, 0.28)
M_GRIP = make_material("Ekko_Grip", (0.020, 0.023, 0.030), 0.15, 0.85)
M_GEM = make_material("Ekko_TimeGem", (0.02, 0.22, 0.16), 0.0, 0.15,
                      emission=(0.05, 0.95, 0.65), strength=1.8)

# ------------------------------------------------------------------ blade
PROFILE = [(1.00, 0.00), (0.86, -0.55), (0.55, -1.00), (0.00, -0.78),
           (-0.55, -1.00), (-0.86, -0.55), (-1.00, 0.00), (-0.86, 0.55),
           (-0.55, 1.00), (0.00, 0.78), (0.55, 1.00), (0.86, 0.55)]
EDGE_SEGMENTS = {11, 0, 5, 6}

ZS = [0.00, 0.06, 0.16, 0.28, 0.40, 0.52, 0.62, 0.70, 0.755]
SCALES = [0.90, 1.00, 1.02, 1.00, 0.95, 0.86, 0.74, 0.56, 0.32]
BLADE_W = 0.045
BLADE_T = 0.011
TIP = Vector((0.0, 0.0, 0.800))


def blade_half_thickness(z):
    """Approximate blade surface height at the centre ridge for a given z."""
    best = (0.0, 0.90)
    for i in range(len(ZS) - 1):
        if ZS[i] <= z <= ZS[i + 1]:
            f = (z - ZS[i]) / (ZS[i + 1] - ZS[i])
            best = (z, SCALES[i] + (SCALES[i + 1] - SCALES[i]) * f)
            break
    s = best[1]
    return BLADE_T * (0.30 + 0.70 * s) * 0.78


rings = []
for z, s in zip(ZS, SCALES):
    w = BLADE_W * s
    t = BLADE_T * (0.30 + 0.70 * s)
    rings.append([Vector((px * w, py * t, z)) for px, py in PROFILE])

bm = bmesh.new()
ring_verts = [[bm.verts.new(v) for v in ring] for ring in rings]
tip_vert = bm.verts.new(TIP)
bm.verts.ensure_lookup_table()

segments = len(rings) - 1
n = len(PROFILE)
for i in range(segments):
    for j in range(n):
        bm.faces.new((ring_verts[i][j], ring_verts[i][(j + 1) % n],
                      ring_verts[i + 1][(j + 1) % n], ring_verts[i + 1][j]))
for j in range(n):
    bm.faces.new((ring_verts[-1][j], ring_verts[-1][(j + 1) % n], tip_vert))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

blade_mesh = bpy.data.meshes.new("BladeMesh")
bm.to_mesh(blade_mesh)
bm.free()

blade = bpy.data.objects.new("Blade", blade_mesh)
coll.objects.link(blade)
blade.data.materials.append(M_STEEL)
blade.data.materials.append(M_EDGE)

for i in range(segments):
    for j in range(n):
        idx = i * n + j
        is_edge = (i >= segments - 1) or j in EDGE_SEGMENTS
        blade.data.polygons[idx].material_index = 1 if is_edge else 0
for k in range(n):
    blade.data.polygons[segments * n + k].material_index = 1
for p in blade.data.polygons:
    p.use_smooth = False

# glowing fuller line on both faces
fuller_zs = [0.045, 0.15, 0.28, 0.42, 0.55, 0.63]
for side in (1.0, -1.0):
    fb = bmesh.new()
    rows = []
    for z in fuller_zs:
        y = side * (blade_half_thickness(z) + 0.0012)
        half = 0.0028 * (1.0 - 0.55 * (z / 0.63))
        rows.append([fb.verts.new(Vector((-half, y, z))),
                     fb.verts.new(Vector((half, y, z)))])
    for i in range(len(rows) - 1):
        a, b = rows[i]
        c, d = rows[i + 1]
        fb.faces.new((a, b, d, c))
    bmesh.ops.recalc_face_normals(fb, faces=fb.faces)
    fmesh = bpy.data.meshes.new("FullerMesh")
    fb.to_mesh(fmesh)
    fb.free()
    fobj = bpy.data.objects.new("Fuller", fmesh)
    coll.objects.link(fobj)
    fobj.data.materials.append(M_EDGE)


# ------------------------------------------------------------------ helpers
def add_cylinder(name, radius, depth, loc, rot=(0.0, 0.0, 0.0), verts=32,
                 mat=None, smooth=True):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius,
                                        depth=depth, location=loc,
                                        rotation=rot)
    obj = bpy.context.object
    obj.name = name
    if mat:
        obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = smooth
    link_only(obj)
    return obj


def add_torus(name, major, minor, loc, rot=(0.0, 0.0, 0.0), mat=None,
              maj_seg=40, min_seg=10):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                     major_segments=maj_seg,
                                     minor_segments=min_seg,
                                     location=loc, rotation=rot)
    obj = bpy.context.object
    obj.name = name
    if mat:
        obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    link_only(obj)
    return obj


def add_box(name, size, loc, rot=(0.0, 0.0, 0.0), mat=None):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc, rotation=rot)
    obj = bpy.context.object
    obj.name = name
    obj.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if mat:
        obj.data.materials.append(mat)
    link_only(obj)
    return obj


# ------------------------------------------------------------------ guard
add_cylinder("GuardDisc", 0.082, 0.026, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
             verts=48, mat=M_DARK, smooth=False)
add_torus("GuardRing", 0.089, 0.009, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
          mat=M_BRASS, maj_seg=48)
add_torus("GuardGlowRing", 0.055, 0.005, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
          mat=M_EDGE, maj_seg=48)
add_torus("GuardInnerRing", 0.070, 0.0035, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
          mat=M_BRASS, maj_seg=48)

# clock-face ticks (alternating long/short)
for i in range(12):
    a = math.radians(i * 30.0)
    length = 0.020 if i % 3 == 0 else 0.011
    r = 0.0795 - length * 0.5
    add_box("Tick", (length, 0.036, 0.0045),
            (r * math.cos(a), 0.0, r * math.sin(a)),
            rot=(0.0, -a, 0.0), mat=M_BRASS)

# spokes on both faces
for face_y in (0.020, -0.020):
    for ang in (0.0, 90.0, 180.0, 270.0):
        a = math.radians(ang)
        add_box("Spoke", (0.058, 0.007, 0.007),
                (0.031 * math.cos(a), face_y, 0.031 * math.sin(a)),
                rot=(0.0, -a, 0.0), mat=M_DARK)

# central hub + glowing core
add_cylinder("Hub", 0.026, 0.050, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
             verts=6, mat=M_DARK, smooth=False)
add_cylinder("HubCore", 0.016, 0.054, (0.0, 0.0, 0.0), rot=(HALF_PI, 0, 0),
             verts=24, mat=M_GEM, smooth=True)

# angled horns (tips snapped to the outer end of each horn)
HORN_LEN = 0.095
for sx in (1.0, -1.0):
    ang = -sx * math.radians(28.0)
    dir_x = Vector((math.cos(ang), 0.0, -math.sin(ang)))
    horn_center = Vector((sx * 0.112, 0.0, 0.014))
    tip_pos = horn_center + dir_x * (HORN_LEN * 0.5) * sx
    add_box("GuardHornBase", (0.070, 0.030, 0.022),
            (sx * 0.086, 0.0, -0.008), rot=(0.0, ang, 0.0), mat=M_DARK)
    add_box("GuardHorn", (HORN_LEN, 0.021, 0.020),
            horn_center, rot=(0.0, ang, 0.0), mat=M_BRASS)
    add_box("GuardHornTip", (0.016, 0.023, 0.013),
            tip_pos, rot=(0.0, ang, 0.0), mat=M_EDGE)

# collar between guard and blade
add_cylinder("Collar", 0.023, 0.060, (0.0, 0.0, 0.022), verts=12,
             mat=M_DARK, smooth=False)
add_torus("CollarGlow", 0.0205, 0.0035, (0.0, 0.0, 0.034), mat=M_EDGE,
          maj_seg=24, min_seg=8)

# ------------------------------------------------------------------ grip
add_cylinder("Grip", 0.0165, 0.215, (0.0, 0.0, -0.155), verts=16, mat=M_GRIP)
for i in range(7):
    z = -0.062 - i * 0.030
    add_torus("GripWrap", 0.0178, 0.0036, (0.0, 0.0, z),
              mat=M_BRASS if i % 2 == 0 else M_DARK,
              maj_seg=20, min_seg=8)

# ------------------------------------------------------------------ pommel
add_cylinder("Pommel", 0.032, 0.045, (0.0, 0.0, -0.283), verts=6,
             mat=M_DARK, smooth=False)
add_cylinder("PommelCap", 0.024, 0.014, (0.0, 0.0, -0.309), verts=6,
             mat=M_BRASS, smooth=False)
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.015,
                                      location=(0.0, 0.0, -0.318))
gem = bpy.context.object
gem.name = "TimeGem"
gem.data.materials.append(M_GEM)
link_only(gem)

# ------------------------------------------------------------------ finish
parts = [o for o in coll.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
sword = bpy.context.object
sword.name = "Ekko_Sword"
sword.data.name = "Ekko_Sword_Mesh"

bpy.context.scene.cursor.location = (0.0, 0.0, -0.155)
bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

try:
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38.0))
except Exception:
    try:
        bpy.ops.object.shade_auto_smooth(angle=math.radians(38.0))
    except Exception:
        bpy.ops.object.shade_flat()

# ------------------------------------------------------------------ render rig
scene = bpy.context.scene
for o in [o for o in bpy.data.objects
          if o.type in {"CAMERA", "LIGHT"} and o.name.startswith("ES_")]:
    bpy.data.objects.remove(o, do_unlink=True)

cam_data = bpy.data.cameras.new("ES_Cam")
cam = bpy.data.objects.new("ES_Cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (0.62, -2.78, 0.30)
cam_data.lens = 70.0
target = Vector((0.0, 0.0, 0.26))
cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

for name, loc, energy, size, color in [
        ("ES_Key", (-1.6, -2.0, 1.9), 230.0, 1.6, (1.00, 0.96, 0.90)),
        ("ES_Rim", (1.9, -0.6, 1.2), 190.0, 1.2, (0.25, 0.70, 1.00)),
        ("ES_Fill", (0.4, -1.5, -1.4), 55.0, 1.4, (0.55, 0.85, 1.00))]:
    ld = bpy.data.lights.new(name, type="AREA")
    ld.energy = energy
    ld.size = size
    ld.color = color
    lo = bpy.data.objects.new(name, ld)
    lo.location = loc
    d = Vector((0.0, 0.0, 0.2)) - Vector(loc)
    lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(lo)

if scene.world is None:
    scene.world = bpy.data.worlds.new("ES_World")
scene.world.use_nodes = True
bg = scene.world.node_tree.nodes.get("Background")
if bg:
    bg.inputs[0].default_value = (0.015, 0.018, 0.024, 1.0)
    bg.inputs[1].default_value = 1.0

scene.render.resolution_x = 900
scene.render.resolution_y = 1350
scene.render.resolution_percentage = 100
scene.render.film_transparent = False

dims = sword.dimensions
print("EKKO_SWORD_OK verts=%d polys=%d materials=%d dims=(%.3f, %.3f, %.3f)" % (
    len(sword.data.vertices), len(sword.data.polygons),
    len(sword.data.materials), dims.x, dims.y, dims.z))
