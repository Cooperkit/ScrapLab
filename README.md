<p align="center">
  <img src="docs/images/scraplab-logo.png" width="190" alt="ScrapLab industrial globe and wrench emblem">
</p>

<h1 align="center">ScrapLab</h1>

<p align="center">
  <strong>Inspect · Repair · Tune</strong><br>
  An offline, backup-first world toolkit for Scrap Mechanic Survival.
</p>

<p align="center">
  <a href="https://github.com/Cooperkit/ScrapLab/releases/latest"><strong>Download the latest release</strong></a>
  ·
  <a href="docs/SCRAPLAB-2.17.1.md">What's new in 2.17.1</a>
  ·
  <a href="#quick-start">Quick start</a>
  ·
  <a href="#safety">Safety</a>
  ·
  <a href="#optional-mod-workshop">Mod workshop</a>
</p>

---

ScrapLab turns a Scrap Mechanic Survival save into a readable world report.
It can inspect database health, locate likely performance hotspots, inventory
loose pickups, recover persisted raid state, and manage optional guarded game
patches through a portable Windows app.

ScrapLab is designed for ordinary players as well as technical world owners.
Read-only tools stay read-only. Every save-editing action creates and verifies
a complete timestamped backup before the original database is changed.

## What ScrapLab can do

| Tool | What it provides |
| --- | --- |
| **World Diagnostics** | Database health, save version, game tick, decoded world names, stored raids, and actionable warnings. |
| **Interactive World Map** | Explore saved worlds, underground terrain, builds, units, drops, portals, raids, landmarks and beacons in the desktop app or a local browser. |
| **Performance Scanner** | Read-only cell-density analysis, evidence-backed hotspot ranking, coverage reporting, cancellation, World Explorer paging, and privacy-safe JSON export. |
| **World Creation Cleaner** | Inspect creations, salvage, debris, and environment objects across every stored world, then remove only reviewed dependency-closed physical groups with a verified backup. |
| **Loose Item Scanner** | Item icons, quantities, values, world names, positions, and despawn state for decoded ground pickups. |
| **Pickup Cleanup** | Remove one pickup, only expired pickups, or every safely decoded loose pickup after confirmation and backup verification. |
| **Raid Recovery** | Release crops registered to persisted raids, clear the stored raid schedule, and repair crops stranded by an older clear. |
| **Mod Workshop** | Install or remove optional quality-of-life Lua patches with exact-code guards, verified backups, rollback, and Steam-update detection. |

ScrapLab leaves player inventories, quests, terrain, and unrelated world objects
alone. Physical creations are edited only when the user explicitly reviews and
confirms them in World Creation Cleaner; protected system structures cannot be
selected.

## Download

**Already on 2.15 or later?** Open ScrapLab and choose **Update + Restart**
when prompted, or use **Help → Check Updates**. With Scrap Mechanic closed,
check **Patch Bay** on each PC for mod updates. See the
[2.17.1 upgrade guide](docs/SCRAPLAB-2.17.1.md) for Totebot recycling and
the new wing recipe location. If you tested the wide wings in 2.16.0,
[remove those parts first](docs/AERODYNAMIC-WINGS.md#upgrading-from-the-wide-wings).

1. Open the [latest ScrapLab release](https://github.com/Cooperkit/ScrapLab/releases/latest).
2. Download the newest complete `ScrapLab-<version>.zip`.
3. Extract the ZIP into its own folder.
4. Keep **all extracted files and folders together**: three ScrapLab programs,
   `ScrapLab.bundle.json`, the WebView2 libraries and notices, `README.txt`,
   and the complete `WorldMap/Web` folder.
5. Run `ScrapLab.exe`.

ScrapLab is portable and supports Windows 10 and Windows 11 with .NET Framework
4.8. The embedded map uses Microsoft Edge WebView2 Runtime; if unavailable,
its **Open in Browser** fallback uses a local browser while the desktop map
window remains open. The bundled WebView2 DLLs are still required. Save inspection
and repair do not require administrator access. Windows asks for administrator
approval only when the optional Mod Workshop needs to change Steam game files.
One approved helper session is reused until ScrapLab closes.

> **Upgrading from a version before 2.15?** Close ScrapLab and extract the full
> new ZIP into the app folder once, replacing the app files. Earlier updaters
> cannot deliver map dependencies. Starting with 2.15, one-click updates install
> the complete bundle. Legacy Raid Rescue settings and patch state still migrate.

## Interactive World Map

Close Scrap Mechanic, select a Survival save and choose **Open World Map**.
The read-only viewer starts on the Overworld. It uses the selected save and
local game installation. Other destinations appear as the save records them.

| To do this | Use these controls |
|---|---|
| Switch worlds | Click the world name or press **W**. Type part of a name, `D3` for depth 3, `L2` for Grow Lab 2, `WH2 F1` for Warehouse 2 Floor 1 or `#12` for a world ID. Use arrows and Enter or click a result. |
| Find an entrance | In the world picker, try `Cell 7, -2` to list destinations with a recorded entrance in that Overworld cell. Add a name or floor to narrow the list. |
| Follow a link | Select a portal and choose a saved exit in **Overview**. Shared lifts offer multiple destinations. **Back** or **Alt + Left** restores the previous view. |
| Explore the map | Drag or use arrow keys to pan. Wheel or +/− zooms. Click to inspect, double-click to focus, F to frame and Escape to clear. Home frames the world. |
| Inspect a building or tunnel | Open the vertical view menu. Jump to the start, a lift, a named room, a key location or a structure height. **Cutaway** hides ceilings, **Slice** isolates a band and **Full** shows all heights. **Survey** hatches solid voxel material where available. Click rock to inspect it. Change Z with the slider, number field or Page Up/Down. |
| Navigate in 3D | Left drag orbits. Right, middle or Shift-drag pans. Q/E rotates, R/T tilts and N or the compass restores north. **C** toggles close wall avoidance. **L** opens lighting options. |
| Find an object | Search names, parts or signed cell/metre coordinates in the active world. Use layers and presets in both views. Press F3 or click the desktop emblem for diagnostic tooltips and rendering statistics. |

Click a wall that crosses the cut to inspect its saved position and full
dimensions. **F** frames the selected object and can move the cut to reveal
its centre.

The viewer can show warehouse floors, grow labs, underground destinations,
the Drillbot arena, saved track sections and supported terrain edits. See
the coverage panel for each world's data and limits. A portal without a
saved destination stays unlinked. Missing models retain visible fallbacks.
Some older or unfamiliar saves have limited coverage. Ore boundaries, unit
animation, sky, lighting and effects approximate their in-game appearance.
Positions and raid information describe a saved snapshot. Live tracking
and free flight are unavailable.

Each world remembers its camera, layers and cut for the current session.
Back can show the last interior immediately when there is enough memory.
It still restores your view if the map has to reload the detail. Reopening
starts fresh. Landmarks are optional. Saved beacons use game icons and
colors. The first scan can take tens of seconds. Nearby detail streams in
after the map becomes usable. Desktop links to Cleaner and Cell Performance
open separate reviews for supported saves.

**Open in Browser / Map Session** provides a local link and Copy Link. Keep
the desktop map window open. Minimizing works. Tabs share a scan and navigate
independently. Stop Waiting affects just that tab. A disconnected tab can
keep a loaded scene. Closing the desktop map ends the link. Obtain a new
one from ScrapLab to reconnect after closing.

Help provides **Clear Map Cache** after all map windows/scans close. Reopening
rebuilds generated data. It also exports local diagnostics with app/cache versions,
cache size and game availability, excluding save names, paths, Steam IDs,
coordinates and browser links. Saves, settings and game patches are unaffected.

## Quick start

### 1. Close Scrap Mechanic

Exit the game completely before opening a save. ScrapLab automatically locks
world controls whenever `ScrapMechanic.exe` or `ScrapMechanicServer.exe` is
running, and unlocks them when the process exits.

### 2. Choose a Survival world

ScrapLab searches every normal Scrap Mechanic `User_*` Survival folder and
puts the newest saves first. Use **Browse** only when the save is not listed.

The default location is:

```text
%APPDATA%\Axolot Games\Scrap Mechanic\User\User_<SteamID>\Save\Survival
```

Choose the normal `.db` file—not a `.scraplab-backup` or legacy
`.raidrescue-backup` file.

### 3. Analyze World

**Analyze World** is read-only. It checks SQLite integrity and builds the main
world report without loading the more expensive loose-pickup inventory.

### 4. Run only the tools you need

- Choose **Scan Performance** for hotspot analysis.
- Choose **Scan Loose Items** for pickup cards and cleanup controls.
- Review **Raid Recovery** only when the world contains persisted raid state
  or orphaned raid crops.

### 5. Read every confirmation

Cleanup and recovery dialogs identify the exact world and planned change.
Keep Scrap Mechanic closed until ScrapLab reports that verification finished.

## Performance scanner

The performance scanner streams supported world records on a background
thread. It currently measures proven, cell-located `Harvestable` and `Unit`
records rather than guessing about unsupported database tables.

Each result includes:

- world and cell coordinates;
- record counts and stored payload bytes;
- category totals;
- measured 3-by-3 neighborhood evidence;
- deterministic severity and confidence explanations;
- coverage and unsupported-schema warnings;
- the largest supported records encountered;
- a bounded, paged World Explorer.

The scanner fingerprints the source before and after scanning. If the save
changes or Scrap Mechanic starts, ScrapLab rejects the stale result. Exported
`ScrapLab-Performance-Report-v3.json` files omit the local save path, raw Lua
payloads, Steam IDs, and player-identifying data.

Hotspot results are leads for investigation, not promises of FPS improvement.
A dense cell can be legitimate, and unsupported record types may still affect
performance.

## World Creation Cleaner

Choose **Scan Creations** while Scrap Mechanic is closed to audit physical
creations and registered environment objects across every world in the selected
save. The dedicated cleaner page provides object-family, item, world, and safety
filters; strict block/part limits; virtualized results; complete build-item
counts; and warnings for non-empty containers or machines.

- Haybot spines/resource cores, broken tree and stone pieces, voxel chunks,
  fossils, and persistent robot debris are shown as **Salvage & Debris**, even
  though many use internal non-inventory shapes.
- Trees, burnt trees, stones, crystals, fences, props, farmables, and other
  `Harvestable` records are visible in the Environment catalog. They remain
  read-only until their script-storage ownership can be proven safely.
- Vault, elevator, warehouse, hideout, quest, portal, dungeon, power-station,
  and other progression structures are permanently view-only.
- Ambiguous static or modded physical groups remain visible and may be reviewed
  only one at a time.
- Multi-selection and cleanup-from-filters include only confidently removable
  groups and always open a review screen.
- Cleanup revalidates the save fingerprint and dependency graph, creates a
  SHA-256-verified database backup, and commits all selected removals in one
  SQLite transaction.
- Dropped inventory pickups remain separate and are never included in creation
  cleanup.

## Loose items

Loose pickups do not load during the normal world analysis. Choose
**Scan Loose Items** when you want the inventory report.

- Items are sorted by recovery value, with progression resources near the top.
- Installed game recipes are used when ScrapLab can prove an item's material
  value; unknown or modded items receive a stable category fallback.
- **Remove Item** changes only the selected decoded pickup and its matching
  Lua-storage record.
- **Clear Expired** removes only pickups already marked pending world cleanup.
- **Clear All Dropped Items** removes every safely decoded pickup in the report.
- Ambiguous or unreadable records are skipped instead of guessed.

Placed blocks, creations, player inventories, containers, quests, and ordinary
world structures are not treated as loose pickups.

## Raid recovery

Scrap Mechanic has officially corrected the original permanent-raid bug, so
ScrapLab no longer presents the old game hotfix button. Offline recovery tools
remain for worlds that already contain unwanted persisted state:

- **Resolve & Clear Raids** releases every verified registered crop and then
  removes the base-game raid-manager record.
- **Repair Orphaned Crops** repairs growing crops still waiting for a raid when
  no active stored raid references them.

Already-spawned robot units are left in the world. Automatically deleting
arbitrary offline units could remove unrelated robots.

## Safety

ScrapLab follows a fail-closed workflow:

1. Confirm Scrap Mechanic is closed.
2. Integrity-check the selected SQLite database.
3. Create a full timestamped backup beside the save.
4. Verify the backup before writing.
5. Re-read the affected records immediately before the change.
6. Make only the selected edit in a transaction.
7. Integrity-check and re-analyze the result.

New backups look like:

```text
MySurvivalWorld.scraplab-backup-20260731-143522-184.db
MySurvivalWorld.scraplab-creation-backup-20260823-194512-031.db
```

To restore one, close the game, preserve the repaired file somewhere else,
copy the backup, and rename the copy to the world's original `.db` filename.
Legacy `.raidrescue-backup` files remain valid restore sources.

## Optional Mod Workshop

Click the small ScrapLab emblem at the far left of the title bar to open the
hidden workshop. Patches change installed Scrap Mechanic scripts, definitions
and assets. The selected save database stays untouched during installation.
After a Steam update, check [the 1.1 recovery steps](docs/SCRAPLAB-2.15.0.md#before-opening-a-modded-save)
before loading a modded world.

The compact **All Mods** switch beside the Patch Catalog search installs every
currently compatible gameplay mod with one administrator approval. Its mixed
state means a compatible mod is missing or has an update ready; blocked mods
are shown as skipped instead of preventing the rest of the batch. Developer
Commands and Stack Size Modifier are always manual and are never changed by
**All Mods**. Bulk removal uses one combined custom-part warning, preserves both
manual mods, leaves the Patch Bay armed, and stops before later removals if any
mod cannot be restored.

| Mod | Effect |
| --- | --- |
| **Developer Commands** | Enables `/fly`, `/spawntree`, `/growalltree`, `/unlimited`, and other dev commands with configurable access. |
| **Stack Size Modifier** | Scales Blocks (including wedges), Interactives, Parts, and Consumables from 1x–20x. |
| **Resource Locator Dots** | Shows Connect Tool dots on refinable resource cores. |
| **Full-Speed Carrying** | Restores normal movement and sprinting while carrying. |
| **Better Engines** | Boosts engine power and top-tier fuel efficiency. |
| **Better Freezer & Beehive** | Adds freezer water input, larger storage, and 4x production. |
| **Better Plasma Drills** | Adds levels 4–5 with stronger, faster, longer-range drilling. |
| **Raid Detector** | Adds a trader-bought 256-meter raid logic sensor. |
| **Tree Saplings** | Adds plantable Small, Medium Leafy, Pine, and Large native-tree saplings with visible growth. |
| **[Portable Production](docs/PORTABLE-PRODUCTION.md)** | Adds a nine-stick Mini Resource Collector and a five-slot Mini Refinebot with a vacuum outlet. |
| **[Aerodynamic Wings](docs/AERODYNAMIC-WINGS.md)** | Adds 15 paintable wings including 15°, 30° and 45° singles. Pause flight to keep all saved parts. |
| **[Better Crafting](docs/BETTER-CRAFTING-RECIPES.md)** | Adjusts 61 decorative recipes and lets you recycle any one Totebot Head into 10 Scrap Metal Blocks. |
| **Wireless Vacuum Pipe** | Links same-color pipe systems, including across worlds. |
| **Network Storage Chest** | Browses local/wireless storage, routes deposits, and sends selected stacks between both sides. |
| **Revival Buff Recovery** | Restores food buffs after a Revival Baguette revive. |
| **Chemical Fertilizer Splash** | Makes chemical projectiles fertilize crops, grow beds, and registered ScrapLab plants. |
| **Dual-Fluid Water Cannon** | Fires connected water and chemical together on a logic pulse. |

Every workshop action checks compatibility, creates verified backups, and
rolls back failed changes. Active uninstall state is stored separately from
timestamped recovery history, so deleting old **Game Backups** cannot change
whether a mod is installed or installable. Recovery retention is bounded.

Stack Size Modifier treats a registered shape without a `stackSize` field as
Scrap Mechanic's vanilla `5`-item capacity. The `1` returned by the item API is
reserved for unknown UUIDs and tools. ScrapLab adds the required field while installed and removes that added field on
uninstall. Existing values are multiplied from their original baseline—never
from an already multiplied value—and the engine-safe result is capped at
65,535. Its scanner follows `blockList`, `wedgeList`, and `partList` in the registered shape sets in both
`Data/Objects/Database/shapesets.json` and
`Survival/Objects/Database/shapesets.json`, including installed ScrapLab custom
items and registered ChallengeData overrides. Visible tools and hidden engine
shapes are validated exemptions and stay at their original limits. Saving Options does not touch the game; install or **Update**
applies the profile. A changed item catalog requires an Update before removal,
so newly registered items cannot be silently left scaled. Before lowering a profile or removing the mod, split every oversized
stack in inventories, hotbars, chests, machines, and creations so it fits the
new limits.

### Custom parts

[Wing models](modeling/preview/wings.png) ·
[Fixed-angle wings](modeling/preview/angled-wings.png) ·
[Raid Detector preview](modeling/preview/detector.png) ·
[Game-ready models and textures](source/Patching/Parts/Models)

- **[Portable Production](docs/PORTABLE-PRODUCTION.md)** adds two machines after
  Small Chest in a full Craftbot. Face the rollers and put the collector on
  the left. Connect the green rear outlet to a chest or pipe. Update Wireless
  Vacuum Pipe and Network Storage Chest if their cards offer an update.
  Keep the mod enabled until both machines are out of every save and queue.
- **Aerodynamic Wings** adds Standard, High-Lift and Symmetric panels in
  lengths of 1, 2, 4 and 6 blocks. Each panel stays one block wide and
  grows along the arrow. Find them after Range Light Large in a full Craftbot.
  Six-block panels come in pairs. Three single-block wings add 15°, 30°
  and 45° of fixed pitch. Try two 15° panels with both arrows forward.
  Attach either narrow side edge. After updating, check existing builds
  on a lift and remount any panels that compensated for the previous
  orientation. With the game closed, **Pause** stops flight forces and keeps saved wings
  registered. Before removing the mod, back up your worlds, clear every
  wing and empty the Craftbot queues. If you installed the wide wings in
  2.16.0, [clear and disable that pack first](docs/AERODYNAMIC-WINGS.md#upgrading-from-the-wide-wings).
- **Raid Detector** — UUID `a638a8aa-6f4f-41c2-9e31-702687066092`. Costs four
  Caged Farmers at the Hideout Trader and outputs logic while a scheduled or
  active raid is within 256 meters. Its synchronized Boolean and numeric output
  powers engines, controllers, and other native logic consumers together.
  Its blue fin raises on placement. The three bands pulse outward during
  an alert. The 3 × 5 × 4 placement grid fits the raised fin. After updating,
  check any parts attached to the upper three rows of the old grid.
- **Tree Saplings** — four 20-stack items grow into matching native tree
  families. Small takes 5 minutes, Medium Leafy and Pine take 7, and Large
  takes 10. Fertilizer runs remaining growth at 2.5× speed. Press E to
  uproot a planted sapling. Each species travels in a [nursery bag](modeling/preview/bags.png)
  and takes root directly in the ground. The first-person soil bag pose
  leaves the center clear. Other players see a two-handed carry.
  Each of the 12 native leaf-bearing crowns rolls once per fall, regardless of
  its visible leaf-cluster count. The three medium spruce crowns produce Pine
  Saplings and the three leafy crowns produce Medium Saplings. Normal falls
  have an 80% chance to drop one matching sapling. Player-hammer falls
  guarantee it. Successful drops
  have a 25% chance for a second sapling, then a 10% chance for a third. The
  planted visuals expand smoothly to 2× base scale for Small, 3× for Medium
  and Pine and 4× for Large. Interaction and tree-clearance rules stay the
  same throughout growth. With both updated mods installed, `/growalltree`
  matures every loaded sapling in the requesting player's current world.
  Obstructed saplings wait for space. Deliver **packed tomato crates** to the
  Hideout. Each trade gives five saplings. Small costs one crate, Medium and
  Pine each cost two, and Large costs three. No caged farmer is required.
  Use **Update** on the Tree Saplings card to fix older trades.
  Remove all sapling items and
  planted saplings before disabling. Fully grown native trees remain safe. Existing
  Chemical Fertilizer Splash installs expose a one-click registry update so
  chemical impacts can fertilize saplings without treating them as watered crops.
- **Wireless Vacuum Pipe** — UUID `a34d9af0-4ba0-431d-b647-2d5435ecf138`.
  Uses the original straight Vacuum Pipe model and wireless inventory icon.
  Craft two from two Vacuum Pipes, two Component Kits, and four Circuit Boards.
  Matching colors use **Link** mode to join pipe systems, or route **Send** networks
  to **Receive**, including across worlds. **Auto Send** starts on for each
  Link. To keep a water pump from filling the base, turn it off on the Link
  beside the pump. The pump can fill local storage and waits when it runs
  out of room. Other machines can still pull water on demand, and incoming
  items and manual Network Storage Chest deposits still work. Each Link has
  its own switch. A second open Link or a separate Send route can still
  carry overflow. Send and Receive default to **Direct Container Only**. Switch to
  **Entire Pipe Network** when wanted. Receive-side machines can pull from Send
  storage, while producer machines on Send (including water pumps) can place
  output into Receive storage. Cross-world routing retains its 64-cell cap.
  Remote cells load on demand, stable ordered container selections are cached
  within hard memory limits until their bodies or wireless route change, and idle
  directional routes use a long backoff so a
  configured but unused cross-world channel does not stay fully simulated.
  Vacuum Pumps retain unchanged input/output route topology for no more than
  five ticks, bound packing-station geometry and item-source probes, and avoid
  scanning an inactive intake trigger. Wireless topology changes invalidate
  the snapshot immediately; item quantities and native container transactions
  remain live and authoritative. Prospectors with no matching input or a full
  output now honor their native 0.4-second retry delay instead of rescanning a
  large unchanged container route on every server tick.
  When a Craftbot opens before a requested cell finishes loading, a bounded
  readiness refresh updates its recipe counts automatically instead of
  requiring another storage UI to be opened first. Machines that retain a
  container list refresh that list when wireless topology becomes ready.
  The Wireless Vacuum Pipe save warning must be followed before removal because
  worlds and creations can contain its custom UUID.
- **Network Storage Chest** — UUID `bc7576a7-f226-459a-883c-e8460e955d63`.
  Uses the original piped Small Chest model and network inventory icon.
  Craft one from a piped Small Chest, ten Component Kits, and twenty Circuit
  Boards. Browse connected storage with search, native colored-type filters,
  a Both/Local/Wireless source filter, and deterministic type/name sorting,
  then route its three-slot tray with
  **Smart Sort** or **Nearest Empty**. Wireless Vacuum Pipe support is optional,
  and connected players deposit through host-authoritative transactions.
  Clicking a player-inventory card stages that card's complete current stack,
  capped by the available tray capacity. The server re-reads the authoritative
  slot before committing the transfer.
  Busy Craftbots and pumps are indexed in the background: unchanged scans are not
  redrawn and changed totals are coalesced. Withdrawals prefer fuller local
  source stacks and commit against exact live slots, so unrelated changes in the
  same chest do not cancel the request. Short item, route, or transaction races
  retry safely under the original click without duplicating or losing items.
  Two explicit **To Local** and **To Wireless** actions move up to one selected
  stack directly between storage sides. Mixed items enable both actions; the
  source filter remains display-only, and wireless partial stacks may be
  combined across same-world and cross-world routes. Smart Sort selects the
  best eligible destination across those routes.
  Live card quantities update in place after
  withdrawals, crafting, pumps, and local/wireless transfers; the bounded
  revision scanner avoids full-grid redraws and ignores unrelated Wireless
  Manager generation churn.

The two logistics recipes follow the ordinary Vacuum Pipe in the Craftbot.
The wings follow Range Light Large and precede Glass Tile Block. Raid Detector and Tree
Saplings remain Hideout trades, and advanced Plasma Drills remain upgrade-only.

All custom icons share the verified **ScrapLab Icon Pack**.

**Better Crafting** works independently of the custom parts. Select **Update**
on an earlier installation for recycling. In a full Craftbot, look after
the Totebot statues for the four Scrap Metal Block recipes. Choose the row
that shows the head you want to use. Bass, Percussion, Synth Voice and Blip
each yield 10 blocks in five seconds at base speed. The
[full change list](docs/BETTER-CRAFTING-RECIPES.md) shows old and new
material costs and outputs. Finish or cancel queued crafts before switching
so saved jobs do not keep the old counts.

> **Custom-part warning:** before disabling one of these mods, remove all of
> its custom parts from worlds, inventories, containers, Lifts, and saved
> creations. Save and close the game first. If Steam removes a registration,
> reinstall the mod before loading an affected save.

### Gameplay patch notes

- **Full-Speed Carrying** is client-side, so each multiplayer user must install
  it to receive normal carry movement and sprinting.
- **Better Freezer & Beehive** gives new machines five input slots, 4x speed,
  and larger output storage. Existing machines keep their current slot count.
- **Better Plasma Drills** adds levels 4 and 5 for 25 and 50 Component Kits,
  with greater speed, range, radius, battery capacity, and unit damage.
- **Developer Commands** leaves Survival quests, starting gear, spawn locations
  and recipe notifications unchanged. Starting in ScrapLab 2.15.1, open the
  updated app on each PC with the game closed. Approve the Windows prompt to
  update a recognized installation in its existing mode, or use **Update**
  in Patch Bay later. If Steam restored the original scripts, enable the
  patch again. The host selects **Host Only** or **Every Player**. Guests
  need the updated command patch for shared access. Only the host gets
  `/kick` and `/ban`. Existing inventory and quest records are left alone.
  Flight and damage protection from `/fly` apply only to the player who
  enabled it. The prototype
  `/spawntree [random|small|medium|pine|large]` places one native tree on the aimed
  terrain. `/growalltree` finishes every loaded planted sapling in the current
  world without bypassing growth-clearance checks. Use Every Player access only
  with people you trust.

> **Advanced drill warning:** remove or downgrade every level-4/5 drill before
> disabling the mod or verifying game files.

> **Dual-Fluid Water Cannon warning:** disconnect Chemical Containers and save
> affected worlds before disabling the mod or verifying game files.

After a Steam update, ScrapLab offers **Update** or reinstall actions only when
it can verify the files. A supported update may restore only part of a mod.
ScrapLab checks the restored game files and the remaining patch receipts before
repairing that combination. Unrecognized edits block writes. When Steam Verify
cleanly removes a patch, ScrapLab
automatically retires its old active receipt before reinstalling it. A compact
superseded marker preserves save-sensitive warnings without allowing stale
backup paths to affect the new transaction. Exact orphaned ScrapLab-owned files
are adopted safely and removed again with the fresh installation.

The shared custom-icon baseline belongs to active patch state, not recovery
history. ScrapLab migrates older baselines automatically and can reconstruct
only its managed transparent atlas tiles when that technical baseline is lost
or corrupt; unrelated game pixels are left untouched.

## Updates and migration

ScrapLab checks the latest stable GitHub release shortly after startup and
every 30 minutes while open. Network failures remain quiet and every offline
tool continues working.

One-click update accepts the official complete release ZIP with GitHub's
published SHA-256 digest. It verifies every file against the bundle manifest,
checks all three program identities/versions and preserves the publisher when
the existing app is signed. The staged updater also replaces its installed copy.
Verified backups and a durable journal support rollback across the entire bundle.
Unknown app-folder files, saves, preferences and installed mods are retained.

If interrupted, reopen ScrapLab to recover before UI startup. If the app cannot
open, close its other windows and run `ScrapLab.Updater.exe`. Keep the hidden
`.ScrapLab.Update` folder until recovery succeeds. Locked files require closing
the other copy and retrying; damaged backups require reinstalling the full ZIP.
Updates never elevate: move a read-only installation into a writable folder.

On first start, ScrapLab copies missing compatible data from:

```text
%LOCALAPPDATA%\Raid Rescue
```

to:

```text
%LOCALAPPDATA%\ScrapLab
```

Preferences, active patch receipts, and verified game-script backups are
migrated without deleting or overwriting the legacy originals. Legacy in-game
Lua identifiers intentionally remain unchanged so installed Raid Rescue
patches can still be detected, configured, and removed safely.

## Build from source

On Windows, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The build uses the .NET Framework compiler included with Windows and produces:

```text
dist\ScrapLab.exe
dist\ScrapLab.PatchHelper.exe
dist\ScrapLab.Updater.exe
dist\ScrapLab.bundle.json
dist\WorldMap\Web\...
release\ScrapLab-2.17.1.zip
release\ScrapLab-2.17.1.zip.sha256
```

The build uses vendored WebView2 libraries and Three.js; it does not download
dependencies. WebView2 Runtime must be available for the embedded map.
To Authenticode-sign a release,
set `SCRAPLAB_SIGN_CERT_SHA1` to the certificate thumbprint and make
`signtool.exe` available. The legacy `RAID_RESCUE_SIGN_CERT_SHA1` variable is
also accepted for existing build machines.

Regression coverage includes database integrity, Lua-storage rewrites,
dropped-item safety, creation grouping and protected-structure classification,
disposable-copy creation cleanup, adaptive patch transactions, companion boundaries, Raid
Detector atlas pixel isolation and byte-exact restoration, update validation,
complete-bundle validation and interrupted-update recovery, cache maintenance,
product migration, performance aggregation and ranking, operation
cancellation, World Explorer paging, and privacy-safe export.

### ScrapLab Tool Forge

The repository also contains a separate, generate-only character-tool builder.
Its first template imports a Blender binary or ASCII leaf-plant FBX 7.x,
previews it on Scrap
Mechanic's installed Clay/Bucket rigs, and stages a reviewable Tree Saplings
held-tool package without editing ScrapLab or the game. The editable FBX stays
in the package, while the game-facing output is a deterministic skinned DAE
with the same `jnt_right_weapon` / `root_bucket_jnt` attachment contract used
by the vanilla Clay tool.

```powershell
powershell -ExecutionPolicy Bypass -File .\build-tool-forge.ps1
```

This produces `dist\ToolForge\ScrapLab.ToolForge.exe` and the standalone
`release\ScrapLab-Tool-Forge-1.0.0.zip`. See
[`docs/SCRAPLAB-TOOL-FORGE.md`](docs/SCRAPLAB-TOOL-FORGE.md) for its safety
boundary, project format, CLI, and integration workflow.

## Privacy

Save inspection and repair happen locally. ScrapLab never uploads a world.
The routine external network request is the GitHub release check; requested
updates download from GitHub. Browser map traffic stays on this computer's
loopback interface. Installed Scrap
Mechanic fonts and item icons are read locally at runtime and are not bundled
with this repository.

## Disclaimer

ScrapLab is an unofficial community project and is not affiliated with or
endorsed by Axolot Games. Keep backups and test repaired worlds before deleting
their recovery copies.
