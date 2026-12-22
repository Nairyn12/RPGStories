WOLF — Unity import guide
==========================

Files:
  Wolf.fbx
  Textures/Wolf_BaseColor.png  (sRGB)
  Textures/Wolf_Normal.png     (Normal map, tangent space, OpenGL)
  Textures/Wolf_AO.png         (Ambient occlusion, grayscale)
  Textures/Wolf_Roughness.png  (grayscale, roughness ~0.84)
  Wolf.blend                   (source scene with rig and actions)

Import steps (Unity 2021+/2022+/Unity 6, URP):
1. Copy the whole folder into Assets/ (outside of this pack it's not needed).
2. Select Wolf.fbx in the Project window:
   - Model tab: Scale Factor = 1, Convert Units = on, Bake Axis Conversion = off
   - Rig tab: Animation Type = Generic, Avatar Definition = Create From This Model
   - Animation tab: Import Animation = on, Loop Time = on for Idle and Walk
   - Materials tab: Import Materials = off (use the material below)
3. Create a URP/Lit material "Wolf_Fur":
   - Base Map: Textures/Wolf_BaseColor.png
   - Normal Map: Textures/Wolf_Normal.png (Normal Map import type)
   - Occlusion: Textures/Wolf_AO.png (strength ~0.6-0.8)
   - Metallic: 0, Smoothness: ~0.18 (roughness ~0.82)
   - Assign material to the "Wolf_Body" mesh renderer (submesh "Wolf_Fur") and to "Wolf_LowerJaw"/ears if they were not joined.
   Other materials (WolfEyeIris, WolfEyePupil, WolfEyeRim, WolfNose, WolfTeeth, WolfClaws,
   WolfMouth, WolfTongue) are simple PBR colors exported from Blender; URP/Lit with
   Metallic 0 works for them.
4. Animations (baked into FBX as Generic takes, 30 FPS):
   - Idle (3.0 s, loop)
   - Walk (1.067 s, loop, in-place: move the character with your controller, disable Apply Root Motion)
   - LieDown (1.0 s, stand -> lie)
   - LieIdle (2.5 s, loop: lying and looking around)
   - GetUp (1.0 s, lie -> stand)
   - LieDown_LookAround_GetUp (4.5 s, full sequence: lie down -> lies looking around -> gets up)
   Enable Loop Time only for Idle, Walk and LieIdle.

Notes:
- Fur is represented ONLY by the texture and normal map (no particle hair, low-poly).
- Eyes are separate geometry (submesh/material slots WolfEyeIris/WolfEyePupil/WolfEyeRim).
- Model is ~10k tris for the fur body plus small eye/nose/teeth/claw meshes.
- Forward axis in Blender: +Y; exported FBX uses standard -Z forward / Y up conversion.
