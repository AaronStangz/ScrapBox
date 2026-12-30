RADIO TOWER
1. Drag the RadioTower folder into Assets.
2. Tools > Junkyard > Add Radio Tower. It comes with colliders, so the player can walk up the stairs.
   The bottom step and the big sign are on the side its blue Z arrow points to.
3. Stairs too steep? They rise 37 degrees. On a Character Controller, Slope Limit must be 40 or more
   (Unity starts it at 45). Step Offset 0.3 gets you onto the concrete base.

ON THE RADIO TOWER COMPONENT
Blink Time, Light Range and Light Power: the red light on top.
Dish Swing and Dish Speed: the dish. Set Dish Swing to 0 to stop it.
Radio Sound: drop in any clip and it loops from the deck, louder as you get closer.

SIZE
Base 6.4 x 6.4 m, deck 12 m up, 23 m to the tip. Stairs are about 1 m wide.
The base goes 0.5 m into the ground, so it can sit on bumpy sand.

Move by hand: radio_dish (rotate Y), radio_beacon (the red light).
