JUNK WAREHOUSE
About 8 x 10 m inside, 5.7 m to the ridge. Units are metres.
Parts: warehouse, and warehouse_door which slides along Z (move it +3.3 to cover the near half of the doorway).

Placing the compactor in Unity: make it a child of the warehouse, Position (-0.8, 0.02, 2.6), Rotation 0.
Its chute then points at the hatch in the end wall and the control side faces the big doors.

Colliders: Mesh Collider (not convex) on both parts.
Lights: warm Point Lights at (0.6, 3.1, -2) and (0.6, 3.1, 1), range about 9, sit inside the hanging lamps.
