CRUSHED CAR STACKS
Two sets of the same models in different colours. Each set has three stacks (neat: 3 cars, messy: 4, tall: 6),
four single crushed cars, a sign and a loose tyre. Any car or stack sits on top of any other, from either set.

Set 1: blue, yellow, red, green.    Texture: tex_crushed_cars
Set 2: pink, teal, white, purple.   Texture: tex_crushed_cars_2.  The names of its stacks, sign and tyre end in _2.

1. Drag the CrushedCarStacks folder into Assets.
2. Tools > Junkyard > Add Crushed Car Stacks, Add Crushed Car Stacks (Set 2), or Add Single Crushed Cars (all 8 colours).
   They land where you are looking.

STACK THEM WHILE BUILDING THE LEVEL
Select two or more, then Tools > Junkyard > Stack Selected Cars. The lowest one stays, the rest go on top.
If two overlap on the ground, that's fine, it sorts them out.

STACK THEM IN THE GAME
Look at a car or pile and press E: the top piece lifts off.
Look at another pile and press E: it drops on top. Look at the ground and press E: it goes down there.
If the bottom one is destroyed, the ones above fall down onto whatever is left.

ON THE STACKABLE CAR COMPONENT
Can Lift (untick it to keep a stack where it is), Reach, Hold Distance, Max Pile (0 = no limit), two sound slots.
From your own script: car.StackOn(otherCar, true);

SIZE
A single car is about 0.55 m thick and up to 4.9 m long. In a pile each one adds about 0.4 m.
