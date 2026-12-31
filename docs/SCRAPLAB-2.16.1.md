# ScrapLab 2.16.1

[Download the Windows ZIP](https://github.com/Cooperkit/ScrapLab/releases/download/v2.16.1/ScrapLab-2.16.1.zip) · [Release notes](https://github.com/Cooperkit/ScrapLab/releases/tag/v2.16.1) · [Map controls and Steam recovery](SCRAPLAB-2.15.0.md)

## Update ScrapLab

- **2.15 and later** check GitHub at startup and every 30 minutes. Close other
  copies and choose **Update + Restart** when prompted. For an immediate
  check, open **Help → Check Updates**.
- **2.14 and earlier** require one complete ZIP installation. Close all copies
  of ScrapLab. Extract **ScrapLab-2.16.1.zip** into a writable app folder,
  replacing app files. Keep the three programs, manifest, WebView2 libraries
  and `WorldMap` together. Run `ScrapLab.exe` from the extracted folder.
- If the update stops halfway, reopen ScrapLab. If it cannot open, close all
  copies and run `ScrapLab.Updater.exe` from the app folder. Keep the hidden
  `.ScrapLab.Update` folder until recovery finishes.

## Before opening a modded world

Close Scrap Mechanic and back up the world. Click the top-left emblem in
ScrapLab and arm **Patch Bay**. Check installed mods on each PC. The app
update keeps your choices. Enable new mods individually or use **All Mods**
if you want the full set. Check Stack Size Modifier after changing parts.
If Steam restored the game files, reapply your previous mods before playing.
Players upgrading from 2.15.0 who share commands should also follow the
[Developer Commands instructions](SCRAPLAB-2.15.1.md#before-playing-with-developer-commands).

| Installed mod | What to do |
| --- | --- |
| Wireless Vacuum Pipe | Choose **Update**. In game, switch **Auto Send** off on the pump-side **Link**. When local storage fills, the pump waits. Incoming items, on-demand pulls and manual deposits still work. Each Link defaults to on, so check any other outbound routes. |
| Tree Saplings | Choose **Update** to fix the Hideout ingredients. Five saplings cost one packed tomato crate for Small, two for Medium or Pine, and three for Large. Existing saplings can stay planted. |
| Better Crafting test build | Finish or cancel queued jobs before updating. Choose **Update** to add the four recycling recipes. |
| Wide wings from the 2.16.0 test build | [Clear the old wings and disable the old pack in 2.16.0 first](AERODYNAMIC-WINGS.md#upgrading-from-the-wide-wings). The new parts have different footprints. Keep the old version if you still need those creations. |

## Two optional mods

### Aerodynamic Wings

The full Craftbot lists 12 paintable wings after **Thruster Level 1**.
Choose Standard for cruising, High-Lift for slower flight or Symmetric for
control surfaces. All are one block wide. Lengths of 1, 2, 4 and 6 blocks
run along the arrow. [See the models and set up a first flight](AERODYNAMIC-WINGS.md).

**Use Pause to switch off flight physics while keeping saved parts.**
Before removing the mod, clear every wing from creations, lifts, inventories,
storage, loose items, blueprints and crafting queues in every affected world.
Save, close the game and make a backup.

### Better Crafting

37 decorative recipes use fewer materials and 24 make more pieces. For
example, one Metal Block Level 1 makes two Pipe Short pieces. Existing
ingredients, unlocks and crafting times stay the same.

After the Totebot statues, choose the Scrap Metal Block recipe showing the
head you want to spend. One Bass, Percussion, Synth Voice or Blip head
makes five blocks in five seconds before speed bonuses.
[See all quantities and recipes](BETTER-CRAFTING-RECIPES.md).

## Windows package

Windows 10 or 11 with .NET Framework 4.8. The embedded map uses the WebView2
Runtime. The portable build is unsigned. The SHA-256 of `ScrapLab-2.16.1.zip` is

`FDD4AF5DCEADBB575D1EB443BCAE1401ABC95E7694EF28A2E19EE9227DCDD8A6`
