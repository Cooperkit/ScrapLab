# Aerodynamic Wings • ScrapLab 2.17.1

![15°, 30° and 45° wings with one, two and three studs](../modeling/preview/angled-wings.png)

All three angled wings fit a **single block**. The angle is built into the model and the flight physics. You can use one without a bearing. The raised end of the arrow points toward the nose. Count the studs on the trailing edge to tell repainted parts apart.

| Wing | Marking | Suggested use |
| --- | --- | --- |
| 15° | Lime, one stud | Start here for extra lift on a level aircraft. |
| 30° | Green, two studs | More lift at a given forward speed, with more braking. |
| 45° | Turquoise, three studs | Strongest braking of the three. Try on a rotor or as an air brake. |

## Install or update

1. Close Scrap Mechanic and back up the world. Use matching versions and flight settings on the host and each guest PC.
2. Run `ScrapLab.exe`, click the top-left emblem and arm **Patch Bay**. Enable **Aerodynamic Wings** or select **Update** if you already have it. Apply any requested **Stack Size Modifier** update. Better Crafting is independent.
3. Open a full Craftbot, level 1–5. Scroll past Headlight and Range Light. All [15 wing recipes](BETTER-CRAFTING-RECIPES.md#aerodynamic-wings) appear together after **Range Light Large** and before **Glass Tile Block**. They are unlocked by default. Choose one angle per craft. Four Metal Block Level 1, four Wood Block Level 1 and one Glue make **four** matching angled wings in ten seconds before speed bonuses.

**Coming from 2.16.1 or 2.17.0?** Choose **Update** with the wings still installed. Part IDs, grid dimensions, recipes and the flight setting carry over. The update leaves your saves alone. Inspect existing aircraft on a lift before flying. A wing oriented to compensate for the old mesh may need to be remounted, especially if it was attached by its top, bottom, nose or tail. Players coming from 2.16.1 should also test at low altitude because the pressure model has changed.

## Mounting a wing

Attach either narrow side edge to a frame, bearing or another panel. The placement key cycles through four quarter turns for each side. For a matched pair, keep both marked faces up and both arrows pointing forward. For a vertical fin, mount a side edge to the deck and point the arrow forward.

The center of a 1×6×1 panel lies between the third and fourth cells along the arrow. The collision surface follows the airfoil, including the pitch of each angled wing. The nose, tail and broad faces cannot serve as mounting faces. [See the placement checks](#verification).

## First flight

Start with a lightweight frame, centered thrust and a small tail behind the balance point. Mount matching 15° panels on opposite sides near the center of mass. Both marked faces should be on top with both arrows forward. To add more area, place panels side by side.

Take the creation off the lift, accelerate straight ahead and pull up gently. If it pitches abruptly, move the wings closer to the center of mass and check the thrust line. If it slows down too much, decrease the angle before adding thrust. Try the same build with flight paused to compare.

For a propeller, use a bearing with blades on opposite sides of the hub. Point each arrow along **that blade’s direction of travel** around the hub. Opposite blades need opposite arrow directions with the same marked face toward the desired thrust. Start slowly, then reverse both arrows if the thrust goes the wrong way.

## Original panels

![The three original wing profiles at a common scale](../modeling/preview/wings.png)

| Profile | Built-in incidence | Use |
| --- | ---: | --- |
| Standard | 3° | Amber single arrow. Gentle lift in forward flight. |
| High-Lift | 6° | Blue double chevron. More lift and resistance than Standard. |
| Symmetric | 0° | Red split arrow. Neutral when moving edge-on. Place upright as a fin or mount on a bearing for pitch, roll or yaw. |

Each profile comes in **1×1×1, 1×2×1, 1×4×1 and 1×6×1**. The second number measures length along the arrow. One craft makes four singles, two doubles, one four-block panel or a pair of six-block wings. High-Lift also requires plastic. All 15 parts support paint and the same eight side-mount orientations.

### Upgrading from the wide wings

Only the 2.16.0 test build used wider panels. If you used it, back up each affected save and clear the wide wings from worlds, inventories, chests, blueprints and queues **while 2.16.0 is active**. Save, exit the game and disable the pack in 2.16.0 before installing the current version. Keep the old pack if you still need those aircraft. The nine multi-block parts received new IDs in 2.16.1. ScrapLab refuses to silently reshape those saved creations.

### Pause and removal

- **Pause** stops wing forces and keeps all parts, collisions, paint, stacks and recipes. **Resume** restores flight. Close the game first.
- Before **Remove**, clear wings from creations, lifts, storage, inventories, dropped items and queues. Check all affected saves and blueprints. Save, close the game and make a backup.
- After Steam changes files, check each mod in Patch Bay before opening a modded save. Repair missing registrations or graphics and review conflicts. The installer leaves world saves alone.

## Flight model

The reference is [Wings by DasEtwas, Workshop 1390938191](https://steamcommunity.com/sharedfiles/filedetails/?id=1390938191). The comparison used the installed airfoil script. ScrapLab ships its own [server code](../source/Patching/Parts/AerodynamicWings/ScrapLabWing.lua), [models](../source/Patching/Parts/Models/Aero) and [part definitions](../source/Patching/Parts/AerodynamicWings/AerodynamicWings.shapeset). The Workshop mod is not required.

For each quarter-meter cell, the server measures velocity through the wing face, including local rotation. The face normal in local coordinates is `n = (0, −sin θ, cos θ)`. With `u = −velocity · n`, the pressure impulse before safety limits is `n × (0.5 × 2.75 × 0.0625 × u × |u| × 40 × dt)`. Doubling the speed through the face gives four times the pressure. Moving parallel to it adds no aerodynamic drag. Reversing the motion reverses the force. There is no separate stall curve or extra brake along the surface. The game still handles its own drag.

ScrapLab samples each section of long panels independently. A spinning wing tip and the section near its hub can have different speeds. Submerged sections do no work. The script sums impulses and their moments around the body’s center of mass, then uses at most one linear and one angular impulse per moving body per step. This follows the [game physics API](https://scrapmechanic.com/api/namespace_Game_sm_physics.html). Static bodies, both types of lift and paused wings skip simulation.

Rising pressure ramps up. Falling pressure releases immediately, and a reversal clears the previous direction. A cell cannot receive more than its mass times its normal speed in one step. This limits bounce on very light or fast-spinning builds. Speeds at or below 0.08 units per second produce no impulse. Speeds above 600 temporarily disable that section for 400 game ticks.

## Verification

- The subscribed script and ScrapLab matched on 8,640 first-step comparisons at 40 Hz for 0°, 15°, 30° and 45° single cells. These comparisons used six speeds from 0.1 to 60 and 360 directions at a test mass of four per cell. Protective limits and per-section rotation can intentionally change results outside those cases.
- Tested 360 placements and 16,335 speed and incidence cases. In 12,960 additional comparisons, a moving long wing matched the equivalent singles over two ticks, including partial immersion. Pausing stopped all body snapshots, water queries and impulses.
- Verified the three angles on both mesh detail levels with the game importer. Checked map models, inventory icons, all 165 localized entries, queueing, payments, unlocks and collection. Tested updates from active and paused 2.16.1 installations with custom stack sizes and other mods present.
- These are offline tests. A live pilot should check takeoff, steering, rotor thrust, painted appearance, water transitions and multiplayer behavior on a backed-up world.
