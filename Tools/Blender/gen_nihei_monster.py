# gen_nihei_monster.py
# Blender headless generator: Tsutomu Nihei / Blame!-style bio-mechanical
# monster with a pre-built armature rig + simple idle animation, for Unity.
#
# Usage:
#   blender.exe -b --factory-startup -P gen_nihei_monster.py -- [blend_in] [out_dir]
#
#   blend_in : optional existing .blend to open (default: empty scene)
#   out_dir  : optional output dir (default: <repo>/Assets/Model/Monsters/NiheiMonster)
#
# Outputs: NiheiMonster.fbx, NiheiMonster.glb, NiheiMonster.blend
# Does NOT modify any C# scripts or existing assets.

import bpy
import math
import os
import sys
from mathutils import Vector, Quaternion

# ---------------------------------------------------------------- args
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BLEND_IN = argv[0] if len(argv) > 0 else None
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = argv[1] if len(argv) > 1 else os.path.join(REPO_ROOT, "Assets", "Model", "Monsters", "NiheiMonster")
os.makedirs(OUT_DIR, exist_ok=True)

if BLEND_IN and os.path.isfile(BLEND_IN):
    bpy.ops.wm.open_mainfile(filepath=BLEND_IN)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)

COL_NAME = "NiheiMonster"
col = bpy.data.collections.new(COL_NAME)
bpy.context.scene.collection.children.link(col)

# ---------------------------------------------------------------- materials
def make_mat(name, color, metallic=0.0, roughness=0.9, emission=None, emission_strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return m

MAT_SKIN = make_mat("MAT_Nihei_Skin", (0.62, 0.65, 0.68), roughness=0.55)
MAT_SKIN_DARK = make_mat("MAT_Nihei_SkinDark", (0.38, 0.40, 0.43), roughness=0.6)
MAT_CHITIN = make_mat("MAT_Nihei_Chitin", (0.07, 0.08, 0.09), roughness=0.5, metallic=0.2)
MAT_EYE = make_mat("MAT_Nihei_Eye", (0.0, 0.0, 0.0), roughness=0.15)
MAT_MOUTH = make_mat("MAT_Nihei_Maw", (0.02, 0.01, 0.01), roughness=0.8)
MAT_NODE = make_mat("MAT_Nihei_Node", (0.01, 0.02, 0.02),
                    emission=(0.15, 0.9, 0.8), emission_strength=4.0)

# ---------------------------------------------------------------- helpers
_counter = [0]

def _name(prefix):
    _counter[0] += 1
    return f"{prefix}_{_counter[0]:03d}"

def _move_to_col(obj):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)
    return obj

def finish(obj, mat, bevel=0.0):
    obj.data.materials.append(mat)
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return _move_to_col(obj)

def add_box(name, loc, scale, mat, rot=(0.0, 0.0, 0.0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = _name(name)
    obj.scale = (scale[0] / 2.0, scale[1] / 2.0, scale[2] / 2.0)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, mat, bevel)

def add_cyl(name, loc, radius, depth, mat, rot=(0.0, 0.0, 0.0), vertices=12, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius,
                                        depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = _name(name)
    return finish(obj, mat, bevel)

def add_cone(name, loc, r1, r2, depth, mat, rot=(0.0, 0.0, 0.0), vertices=8):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=r1, radius2=r2,
                                    depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = _name(name)
    return finish(obj, mat, 0.0)

def add_ico(name, loc, radius, scale, mat, subdiv=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    obj = bpy.context.active_object
    obj.name = _name(name)
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, mat, 0.0)

def quat_from_dir(direction):
    """Quaternion rotating +Z onto direction vector."""
    d = Vector(direction).normalized()
    return Vector((0, 0, 1)).rotation_difference(d)

def add_strut(name, p1, p2, thickness, mat, bevel=0.02, flatten_y=1.0):
    """Box strut stretched between two points (limbs, tail, tendrils)."""
    p1, p2 = Vector(p1), Vector(p2)
    mid = (p1 + p2) / 2.0
    direction = p2 - p1
    length = direction.length
    obj = add_box(name, mid, (thickness, thickness * flatten_y, length), mat,
                  bevel=bevel)
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = quat_from_dir(direction)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return obj

# ================================================================ SKELETON
# Bone layout (Blender Z-up, monster faces -Y). All units meters.
# (name, head, tail, parent)
BONES = [
    ("Hips",       (0.00, 0.00, 1.55), (0.00, 0.00, 1.75), None),
    ("Spine",      (0.00, 0.00, 1.75), (0.00, 0.00, 2.05), "Hips"),
    ("Chest",      (0.00, 0.00, 2.05), (0.00, 0.00, 2.45), "Spine"),
    ("Neck",       (0.00, -0.02, 2.45), (0.00, -0.08, 2.85), "Chest"),
    ("Head",       (0.00, -0.08, 2.85), (0.00, -0.18, 3.75), "Neck"),
    ("UpperArm.L", (0.45, 0.00, 2.45), (0.95, -0.02, 2.10), "Chest"),
    ("Forearm.L",  (0.95, -0.02, 2.10), (1.40, -0.05, 1.75), "UpperArm.L"),
    ("Hand.L",     (1.40, -0.05, 1.75), (1.68, -0.08, 1.50), "Forearm.L"),
    ("UpperArm.R", (-0.45, 0.00, 2.45), (-0.95, -0.02, 2.10), "Chest"),
    ("Forearm.R",  (-0.95, -0.02, 2.10), (-1.40, -0.05, 1.75), "UpperArm.R"),
    ("Hand.R",     (-1.40, -0.05, 1.75), (-1.68, -0.08, 1.50), "Forearm.R"),
    ("Thigh.L",    (0.32, 0.02, 1.45), (0.38, 0.05, 0.80), "Hips"),
    ("Shin.L",     (0.38, 0.05, 0.80), (0.40, 0.10, 0.15), "Thigh.L"),
    ("Foot.L",     (0.40, 0.10, 0.15), (0.42, -0.35, 0.05), "Shin.L"),
    ("Thigh.R",    (-0.32, 0.02, 1.45), (-0.38, 0.05, 0.80), "Hips"),
    ("Shin.R",     (-0.38, 0.05, 0.80), (-0.40, 0.10, 0.15), "Thigh.R"),
    ("Foot.R",     (-0.40, 0.10, 0.15), (-0.42, -0.35, 0.05), "Shin.R"),
    ("Tail1",      (0.00, 0.30, 1.40), (0.00, 0.75, 1.15), "Hips"),
    ("Tail2",      (0.00, 0.75, 1.15), (0.00, 1.15, 0.95), "Tail1"),
    ("Tail3",      (0.00, 1.15, 0.95), (0.05, 1.50, 0.80), "Tail2"),
    ("Tail4",      (0.05, 1.50, 0.80), (0.10, 1.75, 0.70), "Tail3"),
    ("Tendril.L.1", (0.30, 0.20, 2.55), (0.65, 0.45, 2.30), "Chest"),
    ("Tendril.L.2", (0.65, 0.45, 2.30), (0.95, 0.75, 2.05), "Tendril.L.1"),
    ("Tendril.L.3", (0.95, 0.75, 2.05), (1.15, 1.00, 1.85), "Tendril.L.2"),
    ("Tendril.R.1", (-0.30, 0.20, 2.55), (-0.65, 0.45, 2.30), "Chest"),
    ("Tendril.R.2", (-0.65, 0.45, 2.30), (-0.95, 0.75, 2.05), "Tendril.R.1"),
    ("Tendril.R.3", (-0.95, 0.75, 2.05), (-1.15, 1.00, 1.85), "Tendril.R.2"),
]

arm_data = bpy.data.armatures.new("NiheiMonster_Armature")
arm_obj = bpy.data.objects.new("NiheiMonster_Armature", arm_data)
col.objects.link(arm_obj)
bpy.context.view_layer.objects.active = arm_obj
bpy.ops.object.mode_set(mode="EDIT")
eb_by_name = {}
for name, head, tail, parent in BONES:
    eb = arm_data.edit_bones.new(name)
    eb.head = head
    eb.tail = tail
    eb_by_name[name] = eb
for name, head, tail, parent in BONES:
    if parent:
        eb_by_name[name].parent = eb_by_name[parent]
bpy.ops.object.mode_set(mode="OBJECT")

# ================================================================ MESH PARTS
# Torso ---------------------------------------------------------------------
add_box("Pelvis", (0, 0, 1.55), (0.62, 0.42, 0.45), MAT_SKIN_DARK, bevel=0.08)
add_box("Abdomen", (0, 0.01, 1.95), (0.55, 0.38, 0.55), MAT_SKIN, bevel=0.1)
add_box("Chest", (0, -0.02, 2.35), (0.78, 0.48, 0.65), MAT_SKIN, bevel=0.12)
# sternum ridge + rib hints (front = -Y)
add_box("Sternum", (0, -0.27, 2.35), (0.18, 0.10, 0.55), MAT_SKIN_DARK, bevel=0.03)
for i in range(3):
    z = 2.15 + i * 0.18
    add_box(f"RibPlate_{i}", (0, -0.24, z), (0.5 - i * 0.08, 0.08, 0.07),
            MAT_CHITIN, bevel=0.02)
# spine spikes along the back (+Y)
for i, z in enumerate([1.85, 2.15, 2.45, 2.65]):
    add_cone(f"SpineSpike_{i}", (0, 0.22 + i * 0.01, z), 0.05, 0.0, 0.28,
             MAT_CHITIN, rot=(math.radians(-35), 0, 0))
# emissive biomech nodes on back/chest
for i, (x, y, z) in enumerate([(0.2, -0.28, 2.3), (-0.22, -0.28, 2.42),
                               (0.0, 0.28, 2.1), (0.15, 0.26, 1.8)]):
    add_ico(f"Node_{i}", (x, y, z), 0.045, (1, 0.6, 1), MAT_NODE, subdiv=1)

# Neck + head ---------------------------------------------------------------
add_cyl("Neck", (0, -0.05, 2.68), 0.16, 0.5, MAT_SKIN, vertices=12, bevel=0.03)
# Nihei-style elongated cranium: tall, narrow, slightly hunched forward
head_loc = (0, -0.14, 3.45)
add_box("Cranium", head_loc, (0.42, 0.5, 0.95), MAT_SKIN, bevel=0.15)
add_box("Brow", (0, -0.38, 3.62), (0.36, 0.14, 0.16), MAT_SKIN_DARK, bevel=0.05)
add_box("Jaw", (0, -0.33, 3.12), (0.30, 0.30, 0.22), MAT_SKIN_DARK, bevel=0.06)
# small black oval eyes set deep
for s in (-1, 1):
    add_box(f"Eye_{'L' if s < 0 else 'R'}", (s * 0.12, -0.405, 3.60),
            (0.07, 0.04, 0.14), MAT_EYE, bevel=0.01)
# maw: dark vertical slit under brow
add_box("Maw", (0, -0.40, 3.38), (0.10, 0.05, 0.34), MAT_MOUTH, bevel=0.01)
# crown tendril nubs
for s in (-1, 1):
    add_cone(f"CrownNub_{'L' if s < 0 else 'R'}", (s * 0.14, 0.05, 3.92),
             0.04, 0.0, 0.3, MAT_CHITIN, rot=(math.radians(20), 0, s * math.radians(15)))

# Arms ----------------------------------------------------------------------
def build_arm(side):
    s = "L" if side > 0 else "R"
    ua_h, ua_t = BONES[[b[0] for b in BONES].index(f"UpperArm.{s}")][1:3]
    fa_h, fa_t = BONES[[b[0] for b in BONES].index(f"Forearm.{s}")][1:3]
    ha_h, ha_t = BONES[[b[0] for b in BONES].index(f"Hand.{s}")][1:3]
    # shoulder pauldron
    add_ico(f"Pauldron_{s}", (ua_h[0] * 1.05, ua_h[1], ua_h[2] + 0.08),
            0.22, (1.2, 1.0, 0.9), MAT_CHITIN, subdiv=2)
    # limb struts following bone segments
    add_strut(f"UpperArmMesh_{s}", ua_h, ua_t, 0.17, MAT_SKIN)
    add_strut(f"ForearmMesh_{s}", fa_h, fa_t, 0.12, MAT_SKIN_DARK)
    add_strut(f"HandMesh_{s}", ha_h, ha_t, 0.10, MAT_SKIN_DARK)
    # claw fingers hanging from hand
    for k in range(3):
        off = (k - 1) * 0.07
        fx = ha_t[0] + off * 0.4
        add_strut(f"Finger_{s}_{k}",
                  (fx, ha_t[1], ha_t[2] - 0.05),
                  (fx * 1.02, ha_t[1] - 0.05, ha_t[2] - 0.42),
                  0.028, MAT_CHITIN, flatten_y=0.7)
    # knuckle node
    add_ico(f"WristNode_{s}", ((fa_t[0] + ha_h[0]) / 2, fa_t[1], fa_t[2]),
            0.05, (1, 1, 1), MAT_NODE, subdiv=1)

build_arm(+1)
build_arm(-1)

# Legs ----------------------------------------------------------------------
def build_leg(side):
    s = "L" if side > 0 else "R"
    th_h, th_t = BONES[[b[0] for b in BONES].index(f"Thigh.{s}")][1:3]
    sh_h, sh_t = BONES[[b[0] for b in BONES].index(f"Shin.{s}")][1:3]
    ft_h, ft_t = BONES[[b[0] for b in BONES].index(f"Foot.{s}")][1:3]
    add_strut(f"ThighMesh_{s}", th_h, th_t, 0.24, MAT_SKIN)
    add_strut(f"ShinMesh_{s}", sh_h, sh_t, 0.15, MAT_SKIN_DARK)
    # foot: strut along foot bone + toe claws
    add_strut(f"FootMesh_{s}", ft_h, ft_t, 0.16, MAT_SKIN_DARK, flatten_y=0.8)
    for k in range(3):
        off = (k - 1) * 0.07
        add_cone(f"ToeClaw_{s}_{k}",
                 (ft_t[0] + off, ft_t[1] - 0.06, ft_t[2] + 0.03),
                 0.025, 0.0, 0.22, MAT_CHITIN,
                 rot=(math.radians(80), 0, 0))
    # knee plate
    add_box(f"KneePlate_{s}", (sh_h[0], sh_h[1] - 0.10, sh_h[2]),
            (0.14, 0.08, 0.22), MAT_CHITIN, bevel=0.03)

build_leg(+1)
build_leg(-1)

# Tail ----------------------------------------------------------------------
tail_names = ["Tail1", "Tail2", "Tail3", "Tail4"]
tail_pts = []
for i, bn in enumerate(tail_names):
    h, t = BONES[[b[0] for b in BONES].index(bn)][1:3]
    tail_pts.append((h, t))
    thick = 0.22 - i * 0.045
    add_strut(f"TailMesh_{i}", h, t, thick, MAT_SKIN if i % 2 == 0 else MAT_SKIN_DARK,
              flatten_y=0.75)
# tail barb spikes on top edge
for i, (h, t) in enumerate(tail_pts):
    mid = ((h[0] + t[0]) / 2, (h[1] + t[1]) / 2, (h[2] + t[2]) / 2 + 0.10)
    add_cone(f"TailBarb_{i}", mid, 0.035, 0.0, 0.2, MAT_CHITIN,
             rot=(math.radians(-30), 0, 0))

# Back tendrils ---------------------------------------------------------------
for side, tag in ((+1, "L"), (-1, "R")):
    for i in range(1, 4):
        bn = f"Tendril.{tag}.{i}"
        h, t = BONES[[b[0] for b in BONES].index(bn)][1:3]
        thick = 0.09 - i * 0.02
        add_strut(f"TendrilMesh_{tag}_{i}", h, t, max(thick, 0.03),
                  MAT_SKIN_DARK, flatten_y=0.6)
    # tip claw
    tip = BONES[[b[0] for b in BONES].index(f"Tendril.{tag}.3")][2]
    add_cone(f"TendrilClaw_{tag}", (tip[0], tip[1], tip[2] - 0.08),
             0.03, 0.0, 0.25, MAT_CHITIN, rot=(math.radians(120), 0, 0))

# ---------------------------------------------------------------- JOIN + SKIN
mesh_objs = [o for o in col.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in mesh_objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = mesh_objs[0]
bpy.ops.object.join()
body = bpy.context.active_object
body.name = "NiheiMonster_Body"
body.parent = arm_obj

# Vertex groups per bone
vg_names = [b[0] for b in BONES]
for vn in vg_names:
    body.vertex_groups.new(name=vn)

# Precompute bone segments
segs = []
for name, head, tail, parent in BONES:
    segs.append((name, Vector(head), Vector(tail)))

def point_seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length

vg_index = {g.name: g.index for g in body.vertex_groups}
weights = {i: [] for i in range(len(body.data.vertices))}
for v in body.data.vertices:
    co = body.matrix_world @ v.co
    best, best_d = 0, 1e9
    for si, (bn, a, b) in enumerate(segs):
        d = point_seg_dist(co, a, b)
        if d < best_d:
            best_d, best = d, si
    weights[v.index] = [(vg_names[best], 1.0)]

for v in body.data.vertices:
    for gname, w in weights[v.index]:
        body.vertex_groups[vg_index[gname]].add([v.index], w, "REPLACE")

mod = body.modifiers.new("Armature", "ARMATURE")
mod.object = arm_obj

# Apply transforms on mesh (armature stays at origin)
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

# ---------------------------------------------------------------- IDLE ANIM
# Subtle breathing/sway loop, 96 frames @24fps = 4s.
scene = bpy.context.scene
scene.frame_start = 1
scene.frame_end = 96
scene.render.fps = 24

pose_bones = arm_obj.pose.bones
anim_bones = {
    "Chest":   {"rot": [(0.02, 0.0, 0.0), (0.05, 0.0, 0.02), (0.02, 0.0, -0.02)]},
    "Head":    {"rot": [(0.03, 0.0, 0.0), (0.06, 0.0, 0.03), (0.03, 0.0, -0.03)]},
    "Tail1":   {"rot": [(0.0, 0.0, 0.0), (0.0, 0.04, 0.0), (0.0, -0.04, 0.0)]},
    "Tail2":   {"rot": [(0.0, 0.0, 0.0), (0.0, 0.05, 0.0), (0.0, -0.05, 0.0)]},
    "Tail3":   {"rot": [(0.0, 0.0, 0.0), (0.0, 0.06, 0.0), (0.0, -0.06, 0.0)]},
    "Tail4":   {"rot": [(0.0, 0.0, 0.0), (0.0, 0.07, 0.0), (0.0, -0.07, 0.0)]},
    "Tendril.L.3": {"rot": [(0.0, 0.0, 0.0), (0.0, 0.0, 0.08), (0.0, 0.0, -0.08)]},
    "Tendril.R.3": {"rot": [(0.0, 0.0, 0.0), (0.0, 0.0, -0.08), (0.0, 0.0, 0.08)]},
}
frames = [1, 48, 96]
for bname, spec in anim_bones.items():
    pb = pose_bones.get(bname)
    if not pb:
        continue
    for f, (rx, ry, rz) in zip(frames, spec["rot"]):
        scene.frame_set(f)
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (rx, ry, rz)
        pb.keyframe_insert("rotation_euler", frame=f)
# loop the action via NLA repeat so Unity sees a seamless idle
if arm_obj.animation_data is None:
    arm_obj.animation_data_create()
track = arm_obj.animation_data.nla_tracks.new()
track.name = "Idle"
track.strips.new("Idle", 1, arm_obj.animation_data.action)
arm_obj.animation_data.action = None

# ---------------------------------------------------------------- EXPORT
bpy.ops.object.select_all(action="DESELECT")
arm_obj.select_set(True)
body.select_set(True)
bpy.context.view_layer.objects.active = arm_obj

fbx_path = os.path.join(OUT_DIR, "NiheiMonster.fbx")
glb_path = os.path.join(OUT_DIR, "NiheiMonster.glb")
blend_path = os.path.join(OUT_DIR, "NiheiMonster.blend")

bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    apply_scale_options="FBX_SCALE_NONE",
    apply_unit_scale=True,
    bake_space_transform=False,
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=True,
    bake_anim_use_all_bones=False,
    path_mode="AUTO",
)

bpy.ops.export_scene.gltf(
    filepath=glb_path,
    use_selection=True,
    export_format="GLB",
    export_apply=True,
    export_yup=True,
    export_animations=True,
)

bpy.ops.wm.save_as_mainfile(filepath=blend_path)

n_verts = len(body.data.vertices)
n_bones = len(arm_data.bones)
print(f"[NIHEI] Body verts={n_verts} bones={n_bones} objects exported=2")
print(f"[NIHEI] FBX: {fbx_path}")
print(f"[NIHEI] GLB: {glb_path}")
