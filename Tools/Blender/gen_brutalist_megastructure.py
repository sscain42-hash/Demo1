# gen_brutalist_megastructure.py
# Blender headless generator: brutalist sci-fi megastructure prop for Unity URP.
#
# Usage:
#   blender.exe -b --factory-startup -P gen_brutalist_megastructure.py -- [blend_in] [out_dir]
#
#   blend_in : optional path to an existing .blend to open (default: empty scene)
#   out_dir  : optional output dir (default: <repo>/Assets/Model/Brutalist)
#
# Outputs: BrutalistMegastructure.fbx, BrutalistMegastructure.glb,
#          BrutalistMegastructure.blend
#
# Does NOT modify any C# scripts or existing assets.

import bpy
import math
import os
import random
import sys

# ---------------------------------------------------------------- args
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BLEND_IN = argv[0] if len(argv) > 0 else None
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = argv[1] if len(argv) > 1 else os.path.join(REPO_ROOT, "Assets", "Model", "Brutalist")

os.makedirs(OUT_DIR, exist_ok=True)

# ---------------------------------------------------------------- scene
if BLEND_IN and os.path.isfile(BLEND_IN):
    bpy.ops.wm.open_mainfile(filepath=BLEND_IN)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)

COL_NAME = "BrutalistMegastructure"
col = bpy.data.collections.new(COL_NAME)
bpy.context.scene.collection.children.link(col)

root = bpy.data.objects.new("BRUTALIST_MEGA_ROOT", None)
col.objects.link(root)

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

MAT_CONCRETE_DARK = make_mat("MAT_Concrete_Dark", (0.16, 0.16, 0.17), roughness=0.95)
MAT_CONCRETE = make_mat("MAT_Concrete", (0.28, 0.28, 0.30), roughness=0.9)
MAT_CONCRETE_LIGHT = make_mat("MAT_Concrete_Light", (0.42, 0.42, 0.44), roughness=0.85)
MAT_METAL = make_mat("MAT_Metal_Dark", (0.10, 0.11, 0.12), metallic=0.85, roughness=0.45)
MAT_RUST = make_mat("MAT_Rust_Trim", (0.35, 0.18, 0.08), metallic=0.4, roughness=0.7)
MAT_EMISSIVE = make_mat("MAT_Emissive_Cyan", (0.02, 0.05, 0.06),
                        emission=(0.1, 0.9, 1.0), emission_strength=6.0)
MAT_EMISSIVE_AMBER = make_mat("MAT_Emissive_Amber", (0.08, 0.05, 0.01),
                              emission=(1.0, 0.55, 0.1), emission_strength=5.0)
MAT_GLASS_DARK = make_mat("MAT_Glass_Dark", (0.03, 0.05, 0.08), metallic=0.6, roughness=0.15)

# ---------------------------------------------------------------- helpers
random.seed(1337)
_counter = [0]

def _name(prefix):
    _counter[0] += 1
    return f"{prefix}_{_counter[0]:03d}"

def _finish(obj, mat, bevel=0.0, bevel_segments=2, parent=root):
    obj.data.materials.append(mat)
    if bevel > 0.0:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = bevel_segments
        mod.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    col.objects.link(obj)
    obj.parent = parent
    return obj

def add_box(name, loc, scale, mat, rot=(0.0, 0.0, 0.0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = _name(name)
    obj.scale = (scale[0] / 2.0, scale[1] / 2.0, scale[2] / 2.0)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _finish(obj, mat, bevel)

def add_cyl(name, loc, radius, depth, mat, rot=(0.0, 0.0, 0.0), vertices=16, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius,
                                        depth=depth, location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = _name(name)
    return _finish(obj, mat, bevel)

def add_ico(name, loc, radius, mat, scale=(1.0, 1.0, 1.0), subdiv=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    obj = bpy.context.active_object
    obj.name = _name(name)
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return _finish(obj, mat, 0.0)

# ---------------------------------------------------------------- build
# Overall footprint ~ 24m x 24m, height ~ 46m. Brutalist: stacked concrete
# masses, deep reveals, buttress fins, band slabs, rooftop hardware.

BASE_Y = 0.0

# --- Tiered plinth (3 shrinking slabs) ------------------------------------
tiers = [
    (0.0, 22.0, 22.0, 2.0),
    (0.0, 18.0, 18.0, 4.0),
    (0.0, 14.0, 14.0, 6.0),
]
for i, (x, sx, sy, z_top) in enumerate(tiers):
    add_box("Plinth_Tier", (x, 0.0, z_top / 2.0), (sx, sy, z_top),
            MAT_CONCRETE_DARK if i % 2 == 0 else MAT_CONCRETE, bevel=0.15)

# --- Buttress fins around plinth (angled hard-surface supports) -----------
fin_angles = [0, 45, 90, 135, 180, 225, 270, 315]
for a in fin_angles:
    rad = math.radians(a)
    fx, fy = math.cos(rad) * 11.2, math.sin(rad) * 11.2
    add_box("Buttress_Fin", (fx, fy, 3.0), (2.4, 1.2, 6.0), MAT_CONCRETE,
            rot=(0.0, 0.0, rad + math.pi / 4), bevel=0.08)

# --- Main tower: stacked boxes with setbacks ------------------------------
tower_spec = [
    # (z_bottom, height, sx, sy, mat)
    (6.0, 10.0, 12.0, 12.0, MAT_CONCRETE),
    (16.0, 9.0, 10.0, 10.0, MAT_CONCRETE_DARK),
    (25.0, 8.0, 8.0, 8.0, MAT_CONCRETE),
    (33.0, 7.0, 6.5, 6.5, MAT_CONCRETE_DARK),
]
for i, (z0, h, sx, sy, mat) in enumerate(tower_spec):
    add_box("Tower_Block", (0.0, 0.0, z0 + h / 2.0), (sx, sy, h), mat, bevel=0.2)
    # protruding band slab at each setback
    add_box("Band_Slab", (0.0, 0.0, z0 + h - 0.25), (sx + 0.8, sy + 0.8, 0.5),
            MAT_CONCRETE_LIGHT, bevel=0.05)

# --- Deep vertical reveals (dark inset strips on tower faces) -------------
for level, (z0, h, sx, sy, _) in enumerate(tower_spec):
    face_off = sy / 2.0 + 0.02
    for side in (-1, 1):
        for k in range(3):
            ox = (k - 1) * (sx / 3.2)
            add_box("Reveal", (ox, side * face_off, z0 + h / 2.0),
                    (0.9, 0.12, h * 0.82), MAT_METAL, bevel=0.02)
    # emissive slit windows between reveals
    for k in range(2):
        ox = (k - 0.5) * (sx / 3.0)
        add_box("Window_Slit", (ox, face_off + 0.03, z0 + h / 2.0),
                (0.35, 0.1, h * 0.7), MAT_EMISSIVE, bevel=0.01)

# --- Corner pilasters -----------------------------------------------------
for sx_sign in (-1, 1):
    for sy_sign in (-1, 1):
        add_box("Pilaster", (sx_sign * 6.4, sy_sign * 6.4, 11.0),
                (1.4, 1.4, 10.0), MAT_CONCRETE_LIGHT, bevel=0.1)

# --- Rooftop: penthouse + antenna spire + radar bar -----------------------
add_box("Penthouse", (0.0, 0.0, 41.5), (5.0, 5.0, 3.0), MAT_CONCRETE_DARK, bevel=0.15)
add_box("Roof_Beacon", (0.0, 0.0, 43.6), (0.8, 0.8, 1.2), MAT_EMISSIVE_AMBER, bevel=0.05)
add_cyl("Antenna_Mast", (1.8, -1.8, 45.5), 0.12, 4.0, MAT_METAL, vertices=8)
add_cyl("Antenna_Tip", (1.8, -1.8, 48.2), 0.05, 0.8, MAT_EMISSIVE, vertices=8)
add_box("Radar_Bar", (-1.6, 1.6, 42.6), (3.2, 0.3, 0.5), MAT_METAL,
        rot=(0.0, math.radians(18), 0.0), bevel=0.05)

# --- Side machinery: tanks, pipes, vents ----------------------------------
tank_positions = [
    (8.5, 4.0, 2.2, 5.0), (-8.5, -3.0, 2.2, 4.0), (-7.5, 7.0, 1.8, 3.5),
]
for i, (tx, ty, r, h) in enumerate(tank_positions):
    add_cyl("Tank", (tx, ty, 6.0 + h / 2.0), r, h, MAT_METAL, vertices=20,
            bevel=0.08)
    add_cyl("Tank_Cap", (tx, ty, 6.0 + h + 0.15), r * 0.55, 0.3, MAT_RUST,
            vertices=20)

# horizontal pipe runs connecting tanks to tower
for (tx, ty, _, _), (px, py) in zip(tank_positions, [(6.2, 3.0), (-6.2, -2.4), (-5.8, 5.6)]):
    dx, dy = px - tx, py - ty
    length = math.hypot(dx, dy)
    ang = math.atan2(dy, dx)
    add_cyl("Pipe_Run", ((tx + px) / 2.0, (ty + py) / 2.0, 7.2), 0.28, length,
            MAT_RUST, rot=(0.0, math.pi / 2.0, -ang), vertices=12)

# vent boxes scattered on lower tier
for i in range(6):
    a = random.uniform(0, math.pi * 2)
    rr = random.uniform(8.5, 10.5)
    add_box("Vent", (math.cos(a) * rr, math.sin(a) * rr, 7.2 + random.uniform(0, 1.5)),
            (1.1, 0.9, random.uniform(1.2, 2.4)), MAT_METAL, bevel=0.05)

# --- Entry gate: dark recess + amber threshold -----------------------------
add_box("Gate_Recess", (0.0, 7.05, 3.2), (4.0, 0.5, 5.0), MAT_METAL, bevel=0.1)
add_box("Gate_Door", (0.0, 7.32, 3.0), (3.0, 0.3, 4.0), MAT_GLASS_DARK, bevel=0.05)
add_box("Gate_Threshold", (0.0, 7.4, 0.4), (4.4, 0.8, 0.8), MAT_EMISSIVE_AMBER, bevel=0.05)

# --- Hazard stripe blocks near base ---------------------------------------
for i in range(8):
    a = math.radians(i * 45 + 22)
    add_box("Hazard_Block", (math.cos(a) * 11.6, math.sin(a) * 11.6, 1.0),
            (1.6, 0.4, 0.8), MAT_RUST if i % 2 else MAT_CONCRETE_LIGHT, bevel=0.05)

# ---------------------------------------------------------------- cleanup
# Apply all remaining object transforms (rotation + scale) for clean export.
bpy.ops.object.select_all(action="DESELECT")
for obj in col.objects:
    if obj.type == "MESH":
        obj.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

# Smart UV unwrap everything for Unity material slots.
for obj in col.objects:
    if obj.type != "MESH":
        continue
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    try:
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    except Exception:
        pass
    bpy.ops.object.mode_set(mode="OBJECT")

# Select only our objects for export.
bpy.ops.object.select_all(action="DESELECT")
export_objs = [o for o in col.objects]
for o in export_objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = export_objs[0] if export_objs else None

fbx_path = os.path.join(OUT_DIR, "BrutalistMegastructure.fbx")
glb_path = os.path.join(OUT_DIR, "BrutalistMegastructure.glb")
blend_path = os.path.join(OUT_DIR, "BrutalistMegastructure.blend")

bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    apply_scale_options="FBX_SCALE_NONE",
    apply_unit_scale=True,
    bake_space_transform=False,
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    path_mode="AUTO",
)

bpy.ops.export_scene.gltf(
    filepath=glb_path,
    use_selection=True,
    export_format="GLB",
    export_apply=True,
    export_yup=True,
)

bpy.ops.wm.save_as_mainfile(filepath=blend_path)

print(f"[BRUTALIST] Exported {len(export_objs)} objects -> {OUT_DIR}")
print(f"[BRUTALIST] FBX: {fbx_path}")
print(f"[BRUTALIST] GLB: {glb_path}")
