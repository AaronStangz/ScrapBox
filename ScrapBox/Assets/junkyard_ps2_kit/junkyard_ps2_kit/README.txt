JUNKYARD PS2 KIT
glb/       one file per model (texture embedded, baked AO in vertex colours)
obj/       same models as OBJ + MTL + PNG (no vertex colours)
textures/  8-bit 256-colour PNGs
junkyard_scene.glb  the assembled yard (121 objects, 61,872 triangles)

Units: metres. Y up. Cars face +Z. Origin at ground level.
Shade by multiplying texture x vertex colour (Unity glTFast and Godot do this on import;
in Blender plug the Color Attribute into a Multiply with the image).

COMPACTOR (glb/compactor_animated.glb)
Parts: body, ram (slides +Z), gate (slides +Y), lever (rotates on X). Clip: crush_cycle, 4.2 s, linear keys.
  0.0 lever pulled   0.3-1.9 ram crushes 1.0 m   2.25-2.65 gate lifts   2.70-2.85 ram kicks the cube out   3.2-4.2 everything resets
point_scrap_drop = middle of the hopper: put the trigger that accepts scrap here (about 1.6 x 0.6 x 1.2 m).
point_cube_spawn = bottom centre of the finished cube. Spawn a cube at 1.9 s, launch it at 2.8 s along +Z at about 6 m/s with 2.5 m/s upward.
Cubes are 0.8 m with the origin on the ground.

Everything is opaque: no transparency anywhere. Thin metal is modelled with a front and a back,
so normal single-sided materials (backface culling on) work.

Cars     car_sedan               1716 tris  512x512
Cars     car_pickup              1786 tris  512x512
Cars     car_hatchback           1721 tris  512x512
Cars     car_burnt_shell         1225 tris  512x512
Cars     car_crushed             2184 tris  512x512
Barrels  barrel_drum              388 tris  256x256
Barrels  barrel_dented            388 tris  256x256
Barrels  barrel_tipped_open       444 tris  256x256
Barrels  barrel_burn              725 tris  256x128
Rims     rim_steel                624 tris  256x256
Rims     rim_alloy_5spoke         561 tris  256x256
Rims     rim_wire                 512 tris  256x256
Rims     rim_with_tire            903 tris  256x256
Rims     rim_hubcap               240 tris  256x256
Rims     tire_bald                240 tris  256x256
Fridges  fridge_two_door          169 tris  256x256
Fridges  fridge_door_open         207 tris  256x256
Fridges  fridge_toppled           143 tris  256x256
Fridges  fridge_retro             237 tris  256x256
Stoves   stove_electric           330 tris  256x256
Stoves   stove_gas_open           534 tris  256x256
Stoves   stove_potbelly           762 tris  128x128
Trash cubes trash_cube_mixed         220 tris  256x128
Trash cubes trash_cube_car           220 tris  256x128
Trash cubes trash_cube_appliance     220 tris  256x128
Loose scrap scrap_sheet               64 tris  128x128
Loose scrap scrap_car_panel           64 tris  128x128
Loose scrap scrap_pipe                90 tris  128x128
Loose scrap scrap_muffler            133 tris  128x128
Compactor compactor_body          1005 tris  512x512
Compactor compactor_ram             44 tris  512x512
Compactor compactor_gate            36 tris  512x512
Compactor compactor_lever           74 tris  512x512
Yard     yard_fence_panel         112 tris  128x128
Yard     yard_scrap_heap          803 tris  256x256
Yard     yard_ground              800 tris  256x256
