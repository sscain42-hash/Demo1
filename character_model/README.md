# Character Model - 3D Generation

## Overview
A stylized 3D character model generated in Blender based on the provided concept art. The character features:

- **Hair**: Short bob-cut with pastel rainbow vertex colors
- **Suit**: Dark futuristic suit with armored sections
- **Cybernetic Arm**: Mechanical left arm with visible joints and plating
- **Armor**: Chest plate, shoulder armor, waist armor, and leg armor
- **Back Coat**: Flowing coat/skirt extension from the waist
- **Holster**: Pistol holster on the lower back/hip
- **Footwear**: High-heeled boots

## Generated Files

1. **character.blend** - Native Blender file containing the full scene with:
   - All character meshes (body, head, hair, arms, legs, armor, accessories)
   - Materials with basic PBR properties
   - Camera and lighting setup
   - Subdivision surface modifiers for smooth surfaces

2. **character.fbx** - Exported FBX file for Unity/other game engines:
   - Ready for import into Unity
   - Scaled appropriately
   - Contains all meshes and materials

3. **character_gen.py** - Python script used to generate the model

## How to Use

### In Blender:
1. Open `character.blend` in Blender
2. You can:
   - Sculpt and refine the model further
   - Add more detailed textures
   - Adjust proportions and poses
   - Add rigging for animation
   - Render high-quality images

### In Unity:
1. Import `character.fbx` into your Unity project
2. The model will import with basic materials
3. You may need to:
   - Reassign or create textures
   - Set up rigging if you want to animate
   - Adjust scale if needed

## Materials

The model uses basic PBR materials with the following properties:

- **Suit**: Dark grey (0.1, 0.1, 0.1), semi-metallic, semi-rough
- **Skin**: Light skin tone (0.9, 0.75, 0.65), non-metallic, rough
- **Cybernetic**: Steel blue (0.4, 0.45, 0.5), highly metallic, smooth
- **Armor**: Dark grey-blue (0.15, 0.15, 0.18), semi-metallic, semi-rough
- **Boots**: Very dark grey (0.08, 0.08, 0.08), semi-metallic, semi-rough
- **Coat**: Dark grey (0.12, 0.12, 0.12), low metallic, rough
- **Hair**: Purple base (0.8, 0.6, 0.9), non-metallic, rough with rainbow vertex colors

## Next Steps for Refinement

To make the model production-ready, consider:

1. **Sculpting**: Add more organic details, muscle definition, and fabric folds
2. **Retopology**: Optimize mesh topology for animation
3. **UV Unwrapping**: Create proper UVs for detailed texturing
4. **Texturing**: Create detailed textures (diffuse, normal, roughness, metallic maps)
5. **Rigging**: Add armature for posing and animation
6. **Hair System**: Replace the simple mesh with a proper particle hair system for the rainbow effect

## Script Customization

You can modify `character_gen.py` to:
- Adjust proportions and scale
- Change colors and material properties
- Add or remove character parts
- Modify the subdivision levels for smoother/rougher surfaces
