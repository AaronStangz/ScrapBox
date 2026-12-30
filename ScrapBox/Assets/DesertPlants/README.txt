DESERT PLANTS  (metres, solid geometry, no transparency)
Bushes: bush_small 0.6 m, bush_round 1.2 m, bush_sage 1.0 m with yellow flowers, bush_dry 0.9 m, bush_dead 0.9 m, tumbleweed 0.9 m
Grass: grass_tuft, grass_tuft_dry (0.4 m), grass_tall_dry (1 m), grass_patch, grass_patch_dry (2 m across)

All share tex_desert_plants.png. Pivots are at ground level, except tumbleweed: its pivot is in the middle so it can roll.

Painting grass on a Unity Terrain
1. On the plant material tick Enable GPU Instancing.
2. Terrain > Paint Details > Edit Details > Add Detail Mesh, pick grass_tuft or grass_tuft_dry, tick Use GPU Instancing.
3. Paint. Use the single tufts for this, not the patches.

Rolling tumbleweed: add a Sphere Collider (radius 0.42) and a Rigidbody (mass 0.5), then push it with AddForce.
Leave colliders off the grass and bushes unless you want them to block the player.
