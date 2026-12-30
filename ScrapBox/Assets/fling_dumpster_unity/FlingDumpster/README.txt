FLING DUMPSTER (open front, piston floor)
Replacing an older version? Delete the old FlingDumpster folder and the old dumpster and button in your scene first.

1. Drag the FlingDumpster folder into Assets.
2. Tools > Junkyard > Add Fling Dumpster And Button. They arrive linked; move them wherever you want.
3. The open side with the teeth is the front. The load flies out over the back.

ANIMATING IT YOURSELF
Drag the Lift slider on the FlingDumpster component to see the floor and piston move.
1. Tick Use My Own Animation.
2. Select the dumpster, open Window > Animation > Animation, press Create.
3. Add Property > Fling Dumpster (Script) > Lift, and key it: 0 is down, 1 is up. Finish back at 0.
4. Turn off Loop Time on the clip. In the Animator, start in an empty state and go to your clip on a trigger.
5. On the FlingDumpster, On Launch > + > drag in the dumpster > Animator > SetTrigger, and type the trigger name.
The load leaves the floor when Lift passes Release At. Lift fast to throw hard, lift slowly to tip it out.

To key the parts by hand instead, remove the FlingDumpster script and animate:
dumpster_plate (rotate X, 0 to -50), piston_cylinder (rotate X), piston_rod (rotate X and move Y and Z).

Size: 4.6 x 5.5 m inside, floor 0.55 m up with a ramp.
fling_dumpster.glb also has a ready-made "fling" clip.
