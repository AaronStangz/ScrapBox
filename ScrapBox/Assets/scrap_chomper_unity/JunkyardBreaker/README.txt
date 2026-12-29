SCRAP CHOMPER: a weird tool that breaks props

1. Drag the JunkyardBreaker folder into Assets.
2. Select your props in the Hierarchy, then Tools > Junkyard > Make Selected Props Breakable.
3. Select your player's camera, then Tools > Junkyard > Give Player The Scrap Chomper.
4. Press Play and hold left mouse near a prop. Three bites breaks it.

Tuning: hits, piece count and how long pieces last are on each prop's Breakable component.
Reach, damage and force are on the ScrapChomper component.
From your own code: GetComponent<Breakable>().Hit(point, direction);

Model: scrap_chomper.fbx (use this in Unity), plus a .glb with a baked "chomp" clip for other engines.
