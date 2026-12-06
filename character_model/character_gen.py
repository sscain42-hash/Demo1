"""
Blender Python script to generate a stylized character model
based on the provided concept art.
Character features:
- Female character with short bob-cut hair (pastel rainbow colors)
- Dark futuristic suit with armored sections
- Cybernetic left arm
- High-heeled boots
- Back coat/skirt extension
- Pistol holster
"""

import bpy
import math
from mathutils import Vector

def clear_scene():
    """Clear existing objects from the scene"""
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete()

def create_material(name, color, metallic=0.0, roughness=0.5):
    """Create a basic PBR material"""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    if not mat.node_tree:
        mat.node_tree = bpy.data.node_groups.new(name="Shader Nodes", type='ShaderNodeTree')
    nodes = mat.node_tree.nodes
    bsdf = nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs['Base Color'].default_value = color
        bsdf.inputs['Metallic'].default_value = metallic
        bsdf.inputs['Roughness'].default_value = roughness
    return mat

def create_character_body():
    """Create the main body mesh"""
    # Create body using scaled and positioned primitives
    bpy.ops.mesh.primitive_cube_add(size=2, location=(0, 0, 1))
    body = bpy.context.active_object
    body.name = "Body"
    
    # Scale to form torso
    body.scale = (0.4, 0.25, 0.8)
    
    # Subdivide for smoother shape
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.subdivide(number_cuts=2)
    bpy.ops.object.mode_set(mode='OBJECT')
    
    # Add subdivision surface modifier
    mod = body.modifiers.new(name="Subsurf", type='SUBSURF')
    mod.levels = 2
    mod.render_levels = 2
    
    return body

def create_head():
    """Create the head"""
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.25, location=(0, 0, 1.9))
    head = bpy.context.active_object
    head.name = "Head"
    
    # Scale for stylized proportions
    head.scale = (0.9, 0.85, 1.0)
    
    # Add subdivision
    mod = head.modifiers.new(name="Subsurf", type='SUBSURF')
    mod.levels = 2
    
    return head

def create_hair():
    """Create short bob-cut hair with rainbow colors"""
    # Main hair volume
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.1, 2.05))
    hair = bpy.context.active_object
    hair.name = "Hair"
    hair.scale = (0.5, 0.35, 0.3)
    
    # Add subdivision for smoothness
    mod = hair.modifiers.new(name="Subsurf", type='SUBSURF')
    mod.levels = 2
    
    # Create vertex colors for rainbow effect
    hair.data.vertex_colors.new(name="Rainbow")
    vcol = hair.data.vertex_colors["Rainbow"].data
    
    # Assign colors to vertices (simplified rainbow gradient)
    for i, poly in enumerate(hair.data.polygons):
        for loop_idx in poly.loop_indices:
            if i % 3 == 0:
                vcol[loop_idx].color = (1.0, 0.5, 0.5, 1.0)  # Pink
            elif i % 3 == 1:
                vcol[loop_idx].color = (0.5, 1.0, 0.5, 1.0)  # Green
            else:
                vcol[loop_idx].color = (0.5, 0.5, 1.0, 1.0)  # Blue
    
    return hair

def create_cybernetic_arm():
    """Create the cybernetic left arm"""
    # Upper arm
    bpy.ops.mesh.primitive_cylinder_add(radius=0.08, depth=0.5, location=(-0.5, 0, 1.4), rotation=(0, 0, math.radians(20)))
    upper_arm = bpy.context.active_object
    upper_arm.name = "Cybernetic_UpperArm"
    
    # Lower arm
    bpy.ops.mesh.primitive_cylinder_add(radius=0.07, depth=0.5, location=(-0.8, 0.1, 1.0), rotation=(0, 0, math.radians(30)))
    lower_arm = bpy.context.active_object
    lower_arm.name = "Cybernetic_LowerArm"
    
    # Hand
    bpy.ops.mesh.primitive_cube_add(size=0.15, location=(-1.0, 0.15, 0.7))
    hand = bpy.context.active_object
    hand.name = "Cybernetic_Hand"
    
    # Add mechanical details (armor plates)
    bpy.ops.mesh.primitive_cube_add(size=0.12, location=(-0.5, 0, 1.5))
    shoulder_plate = bpy.context.active_object
    shoulder_plate.name = "Shoulder_Plate"
    shoulder_plate.scale = (1.2, 0.8, 0.5)
    
    return [upper_arm, lower_arm, hand, shoulder_plate]

def create_right_arm():
    """Create the normal right arm"""
    # Upper arm
    bpy.ops.mesh.primitive_cylinder_add(radius=0.07, depth=0.5, location=(0.5, 0, 1.4), rotation=(0, 0, math.radians(-20)))
    upper_arm = bpy.context.active_object
    upper_arm.name = "Right_UpperArm"
    
    # Lower arm
    bpy.ops.mesh.primitive_cylinder_add(radius=0.06, depth=0.5, location=(0.8, 0.1, 1.0), rotation=(0, 0, math.radians(-30)))
    lower_arm = bpy.context.active_object
    lower_arm.name = "Right_LowerArm"
    
    # Hand
    bpy.ops.mesh.primitive_cube_add(size=0.14, location=(1.0, 0.15, 0.7))
    hand = bpy.context.active_object
    hand.name = "Right_Hand"
    
    return [upper_arm, lower_arm, hand]

def create_legs():
    """Create legs with high-heeled boots"""
    # Left leg
    bpy.ops.mesh.primitive_cylinder_add(radius=0.1, depth=0.8, location=(-0.2, 0, 0.3))
    left_leg = bpy.context.active_object
    left_leg.name = "Left_Leg"
    
    # Left boot
    bpy.ops.mesh.primitive_cube_add(size=0.25, location=(-0.2, 0, -0.15))
    left_boot = bpy.context.active_object
    left_boot.name = "Left_Boot"
    left_boot.scale = (0.8, 0.9, 1.2)
    
    # Heel
    bpy.ops.mesh.primitive_cylinder_add(radius=0.03, depth=0.15, location=(-0.25, 0, -0.35))
    left_heel = bpy.context.active_object
    left_heel.name = "Left_Heel"
    
    # Right leg
    bpy.ops.mesh.primitive_cylinder_add(radius=0.1, depth=0.8, location=(0.2, 0, 0.3))
    right_leg = bpy.context.active_object
    right_leg.name = "Right_Leg"
    
    # Right boot
    bpy.ops.mesh.primitive_cube_add(size=0.25, location=(0.2, 0, -0.15))
    right_boot = bpy.context.active_object
    right_boot.name = "Right_Boot"
    right_boot.scale = (0.8, 0.9, 1.2)
    
    # Heel
    bpy.ops.mesh.primitive_cylinder_add(radius=0.03, depth=0.15, location=(0.25, 0, -0.35))
    right_heel = bpy.context.active_object
    right_heel.name = "Right_Heel"
    
    return [left_leg, left_boot, left_heel, right_leg, right_boot, right_heel]

def create_armor_plates():
    """Create armor plates for the suit"""
    # Chest plate
    bpy.ops.mesh.primitive_cube_add(size=0.3, location=(0, 0.15, 1.3))
    chest_plate = bpy.context.active_object
    chest_plate.name = "Chest_Plate"
    chest_plate.scale = (1.0, 0.5, 0.8)
    
    # Shoulder armor (right)
    bpy.ops.mesh.primitive_cube_add(size=0.15, location=(0.55, 0, 1.6))
    right_shoulder = bpy.context.active_object
    right_shoulder.name = "Right_Shoulder_Armor"
    right_shoulder.scale = (1.0, 0.8, 0.6)
    
    # Waist armor
    bpy.ops.mesh.primitive_cube_add(size=0.35, location=(0, 0.1, 0.9))
    waist_armor = bpy.context.active_object
    waist_armor.name = "Waist_Armor"
    waist_armor.scale = (1.0, 0.6, 0.5)
    
    # Leg armor
    bpy.ops.mesh.primitive_cube_add(size=0.2, location=(-0.2, 0, 0.5))
    left_leg_armor = bpy.context.active_object
    left_leg_armor.name = "Left_Leg_Armor"
    left_leg_armor.scale = (0.9, 0.7, 0.6)
    
    bpy.ops.mesh.primitive_cube_add(size=0.2, location=(0.2, 0, 0.5))
    right_leg_armor = bpy.context.active_object
    right_leg_armor.name = "Right_Leg_Armor"
    right_leg_armor.scale = (0.9, 0.7, 0.6)
    
    return [chest_plate, right_shoulder, waist_armor, left_leg_armor, right_leg_armor]

def create_back_coat():
    """Create the back coat/skirt extension"""
    bpy.ops.mesh.primitive_cube_add(size=0.4, location=(0, -0.15, 0.8))
    coat = bpy.context.active_object
    coat.name = "Back_Coat"
    coat.scale = (1.0, 0.3, 1.0)
    
    # Add subdivision for flowy look
    mod = coat.modifiers.new(name="Subsurf", type='SUBSURF')
    mod.levels = 1
    
    return coat

def create_holster():
    """Create pistol holster"""
    bpy.ops.mesh.primitive_cube_add(size=0.12, location=(-0.3, -0.15, 0.7))
    holster = bpy.context.active_object
    holster.name = "Holster"
    holster.scale = (0.8, 0.5, 1.0)
    
    # Simple pistol
    bpy.ops.mesh.primitive_cube_add(size=0.08, location=(-0.35, -0.2, 0.7))
    pistol = bpy.context.active_object
    pistol.name = "Pistol"
    pistol.scale = (0.6, 0.4, 1.5)
    
    return [holster, pistol]

def apply_materials():
    """Apply materials to all objects"""
    # Create materials
    suit_mat = create_material("Suit", (0.1, 0.1, 0.1, 1.0), metallic=0.3, roughness=0.6)
    skin_mat = create_material("Skin", (0.9, 0.75, 0.65, 1.0), metallic=0.0, roughness=0.8)
    cyber_mat = create_material("Cybernetic", (0.4, 0.45, 0.5, 1.0), metallic=0.8, roughness=0.3)
    armor_mat = create_material("Armor", (0.15, 0.15, 0.18, 1.0), metallic=0.5, roughness=0.4)
    boot_mat = create_material("Boots", (0.08, 0.08, 0.08, 1.0), metallic=0.4, roughness=0.5)
    coat_mat = create_material("Coat", (0.12, 0.12, 0.12, 1.0), metallic=0.2, roughness=0.7)
    hair_mat = create_material("Hair", (0.8, 0.6, 0.9, 1.0), metallic=0.0, roughness=0.8)
    
    # Apply materials to objects
    for obj in bpy.context.scene.objects:
        if "Body" in obj.name or "Waist" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = suit_mat
            else:
                obj.data.materials.append(suit_mat)
        elif "Head" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = skin_mat
            else:
                obj.data.materials.append(skin_mat)
        elif "Cybernetic" in obj.name or "Shoulder_Plate" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = cyber_mat
            else:
                obj.data.materials.append(cyber_mat)
        elif "Armor" in obj.name or "Chest" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = armor_mat
            else:
                obj.data.materials.append(armor_mat)
        elif "Boot" in obj.name or "Heel" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = boot_mat
            else:
                obj.data.materials.append(boot_mat)
        elif "Coat" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = coat_mat
            else:
                obj.data.materials.append(coat_mat)
        elif "Hair" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = hair_mat
            else:
                obj.data.materials.append(hair_mat)
        elif "Right" in obj.name and "Arm" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = suit_mat
            else:
                obj.data.materials.append(suit_mat)
        elif "Leg" in obj.name and "Armor" not in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = suit_mat
            else:
                obj.data.materials.append(suit_mat)
        elif "Holster" in obj.name or "Pistol" in obj.name:
            if obj.data.materials:
                obj.data.materials[0] = armor_mat
            else:
                obj.data.materials.append(armor_mat)

def setup_scene():
    """Setup scene lighting and camera"""
    # Add camera
    bpy.ops.object.camera_add(location=(3, -3, 2), rotation=(math.radians(70), 0, math.radians(45)))
    camera = bpy.context.active_object
    bpy.context.scene.camera = camera
    
    # Add light
    bpy.ops.object.light_add(type='SUN', location=(5, -5, 10))
    light = bpy.context.active_object
    light.data.energy = 5
    
    # Add fill light
    bpy.ops.object.light_add(type='POINT', location=(-3, 3, 3))
    fill_light = bpy.context.active_object
    fill_light.data.energy = 3
    fill_light.data.color = (0.8, 0.9, 1.0)

def main():
    """Main function to generate the character"""
    # Clear scene
    clear_scene()
    
    # Create character parts
    print("Creating body...")
    body = create_character_body()
    
    print("Creating head...")
    head = create_head()
    
    print("Creating hair...")
    hair = create_hair()
    
    print("Creating cybernetic arm...")
    cyber_parts = create_cybernetic_arm()
    
    print("Creating right arm...")
    right_arm_parts = create_right_arm()
    
    print("Creating legs...")
    leg_parts = create_legs()
    
    print("Creating armor plates...")
    armor_parts = create_armor_plates()
    
    print("Creating back coat...")
    coat = create_back_coat()
    
    print("Creating holster...")
    holster_parts = create_holster()
    
    print("Applying materials...")
    apply_materials()
    
    print("Setting up scene...")
    setup_scene()
    
    print("Saving blend file...")
    bpy.ops.wm.save_as_mainfile(filepath="D:/Demo1/character_model/character.blend")
    
    print("Exporting to FBX...")
    bpy.ops.export_scene.fbx(
        filepath="D:/Demo1/character_model/character.fbx",
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y'
    )
    
    print("Character generation complete!")
    print("Files saved:")
    print("  - D:/Demo1/character_model/character.blend")
    print("  - D:/Demo1/character_model/character.fbx")

if __name__ == "__main__":
    main()
