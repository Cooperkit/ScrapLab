# Aerodynamic Wings • ScrapLab 2.16.1

![The three wing families side by side at a common scale](../modeling/preview/wings.png)

## First flight

1. Close Scrap Mechanic. Back up your save and start with a disposable test world. Use matching game files, mod versions and settings on the host and guests.
2. Run `ScrapLab.exe`, click the top-left emblem and arm Patch Bay. Enable **Aerodynamic Wings**. If you already use Stack Size Modifier, apply its **Update** when the item catalog changes. **Better Crafting** is independent.
3. Open a full Craftbot, level 1–5. Look after **Thruster Level 1**. These wings are unlocked by default. [All 12 recipes](BETTER-CRAFTING-RECIPES.md#aerodynamic-wings) use level 1 wood, level 1 metal and glue. High-Lift also uses plastic.
4. For a first test, craft one pair of six-block Standard panels. Attach them to opposite sides of a lightweight frame near the center of mass, both stamps up and both arrows pointing forward. Fit centered thrust and a small tail aft of the main wings. Rotate the parts individually so the markings agree.
5. Take the creation off the lift. Accelerate straight ahead and use gentle pitch input. If it pitches abruptly, move the wings closer to the balance point and check that the thrust line passes through it. If it stalls, lower the nose to regain speed. Mount extra panels side by side or try High-Lift if a heavier build needs more lift.

| Profile | Default color and markings | Use |
| --- | --- | --- |
| Standard | Amber, solid arrow | Main wings and cruising |
| High-Lift | Blue, double chevron and thicker nose | More lift at low speed, with more drag |
| Symmetric | Red, split arrow and hinge marks | Zero lift at level incidence. Use on bearings for elevators or ailerons. Mount upright for fins and rudders. |

Every profile comes in **1×1×1, 1×2×1, 1×4×1 and 1×6×1** (width × length × height). Each wing is one block wide. The second number measures the distance along the arrow from the trailing edge to the nose. To increase the wingspan, mount panels side by side. The shapes are paintable and support all 24 placement rotations. A full-height box provides attachment faces even where the metal skin tapers.

One craft produces four singles, two doubles, one four-block wing or a pair of six-block wings. One glue binds four blocks of wing. Crafting sixes in pairs keeps the material cost and time per block constant within a profile.

### Upgrading from the wide wings

Only the 2.16.0 test build used wider panels. If you never installed them, enable the new pack directly. If you still have the old pack installed, back up every affected save and clear the wide wings from your worlds, inventories, chests, blueprints and crafting queues with the old version active. Save, close the game and disable Aerodynamic Wings in **2.16.0**. Then enable the new pack in **2.16.1**. Keep the old pack in place if you still need those creations.

The single-block IDs remain the same. The other nine parts have new IDs so existing aircraft cannot silently change shape or collide with adjacent blocks. ScrapLab checks for the earlier pack before changing the wing catalog. It does not convert saved creations.

### Pause and removal

- **Pause** turns off wing lift and drag while retaining IDs, collisions, inventory items, paint, recipes and models. **Resume** restores flight. Change either with the game closed.
- **Remove** unregisters all 12 shapes. Before using the switch, clear all wing items from creations, lifts, storage, inventories, dropped items and crafting queues. Check every affected save and any shared blueprints. Back up and close the game. Use Pause if any creation still needs the parts.
- After Steam changes files, recheck each installed mod before opening a save. Repair missing registrations or graphics in Patch Bay. Investigate a conflict before loading a world. The app does not rewrite world saves to install, pause or remove this mod.

## How it works

[The part definitions](../source/Patching/Parts/AerodynamicWings/AerodynamicWings.shapeset) assign a stable ID, length and profile to each surface. Each part has a near and distant model and a matching inventory image. All 12 parts share one paintable material with three 512×512 textures. The helper registers the items, translations in 11 languages, icons, Craftbot recipes and default unlocks as one reversible operation. Its [catalog](../source/Patching/AerodynamicWingsCatalog.cs) and [patch service](../source/Patching/AerodynamicWingsPatchService.cs) preserve unrelated registrations during removal.

[ScrapLabWing.lua](../source/Patching/Parts/AerodynamicWings/ScrapLabWing.lua) runs on the server. Each loaded panel registers at creation and leaves on unload or destruction. On a fixed step the script takes one motion snapshot per participating body. It skips static or stationary bodies and both kinds of lift. It reads current body membership so a weld, split or bearing can change which body receives the force.

The marked face points along local +Z, the rounded nose along +Y and the one-block width along X. Each quarter-meter section along the length uses the body's linear velocity plus the angular velocity crossed with its displacement from the center of mass. Pitch changes the normal speed of the front and rear sections in opposite directions. The script skips submerged sections. Lift acts across the projected flow and drag opposes it. Lift fades at steep angles and cuts out in reverse. The pressure term stops increasing above 60 game units per second. A second limit bounds the impulse at a long time step.

The script adds each off-center moment once and applies at most one linear and one angular impulse per body. There is no world search, per-frame raycast, idle animation or wing networking loop. The engine interfaces are documented in [ShapeClass](https://scrapmechanic.com/api/class_Game_ShapeClass.html), [Body](https://scrapmechanic.com/api/userdata_Game_Body.html) and [sm.physics](https://scrapmechanic.com/api/namespace_Game_sm_physics.html).

## Verification on Scrap Mechanic 1.1.0.917

The tests used two isolated copies of Steam build 27478613. One had the original game targets. The other included the existing mods and a 5× stack profile. No player save or running game was needed.

| Check | Observed result |
| --- | --- |
| Craftbot data and Lua | With both options enabled, 527 → 543 recipes in the clean fixture and 529 → 545 with logistics. All 12 wings had a valid item, recipe, title and unlock. The tests cover ingredient shortage, queueing, early collection, a full inventory and collecting once. |
| Better Crafting | The [audit](BETTER-CRAFTING-RECIPES.md) verified all 61 decorative adjustments and four new recipes. 52 decorative recipes still required their normal unlocks. Tested all four heads through 24 grid and collection cases including mixed inventories, stale selections and missing inputs. The repeat handler delivered eight batches to simulated storage. It waited for the selected head when only other types were available. The helper recognized and upgraded the original eight-file install. |
| Assets | Blender reimported 24 meshes. The game's Assimp importer accepted both detail levels. Checked bounds, normals, paint channels, UVs, 19 custom icon cells, unchanged atlas pixels elsewhere and 132 localized wing entries. The map catalog resolved every wing and all three texture routes. |
| Server script | Exercised 24 rotations per part and 8,712 velocity cases, including pitch damping, reverse flow, stall, immersion, splitting and unloading. A six-block panel and six singles gave matching forces and moments at equal mass, including partial immersion. The separate physics sweep compared 12,960 cases. |
| Paused state | One script file changed. All parts remained installed. Running all 12 panel callbacks produced zero body snapshots, liquid checks or impulses. Reapplying preserved pause. |
| Patching | Tested clean installs, older patches, both logistics orders, independent removal and flight pause. The helper refused to overwrite the previous wide-wing pack. Locking the final Craftbot script left all 11 Better Crafting targets unchanged during installation and removal. |
| All Mods | Installed 14 gameplay mods, touched zero files on repeat and removed all 14. Verified 117 original hashes afterward. The first trial exposed a temporary Windows replacement failure in Resource Locator. The known-build installer now uses the shared retry function. A controlled overlapping lock passed on both install and removal. |
| Model rollback | Injected a write failure on the six-block Symmetric model. Installation rollback preserved all 9,714 checked files, and removal rollback preserved all 10,000 files on the mixed fixture. |
| Recovery | Simulated Steam restoring the core, decorative and reward recipes, the recipe manager, Craftbot script, icon XML and PNG. Removed a paused flight script. All were repairable. Edited scripts, shapes, recipe entries and unrelated XML changes were refused. Removal restored 33 files byte for byte. |

### Script timing

These are milliseconds per simulated fixed step in a standalone Lua 5.4 host with mock vector, liquid, body and impulse calls. Each entry is the median of seven 40-step runs after warm-up. The numbers cover callback and calculation cost in this harness. Game engine calls, solver time, GPU work and network behavior require an in-game measurement.

| Moving cells | One body, 6-cell panels | One body, singles | Separate body per single |
| ---: | ---: | ---: | ---: |
| 6 | 0.012 | 0.042 | 0.072 |
| 30 | 0.065 | 0.301 | 0.336 |
| 126 | 0.315 | 1.292 | 1.429 |
| 252 | 0.616 | 2.551 | 2.904 |

At a forward speed of 20 the script gave a bare level Standard panel 23.46 units/s² of upward acceleration and High-Lift 46.11. Symmetric gave zero. These values exclude the mass of the frame, pilot, thrust equipment and cargo. They are calibration points. The flight model has no wind, wing interference or engine-level fluid simulation.

**In-game checks still needed**

Check actual takeoff speed for a complete vehicle, steering authority, paint under the native shader, the sign of turns on a real hinged surface, collision fit, interaction with the waterline and remote pilot smoothing. Test a lightweight pair first. Compare against the same vehicle with flight paused, and use a second player to check multiplayer behavior. Also check which ingredient the native Craftbot displays when filtering for Scrap Metal Blocks and queue one of each head. Offline tests exercise the game scripts with simulated GUI and network calls.
