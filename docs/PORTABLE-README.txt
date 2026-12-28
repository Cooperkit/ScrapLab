SCRAPLAB - PORTABLE WINDOWS APP

Extract the entire ZIP into a writable folder, then run ScrapLab.exe.
Keep all files and WorldMap/Web together. Do not run from inside the ZIP.
Windows 10/11 with .NET Framework 4.8 is supported. The embedded map uses
Microsoft Edge WebView2 Runtime. If that runtime is unavailable, the map's
Open in Browser button uses a local browser while its desktop window stays open.
The bundled WebView2 DLLs are required even when using the browser fallback.

UPDATING
Versions before 2.15 need one full-ZIP installation. Close all ScrapLab windows
and extract the complete new ZIP into the app folder, replacing app files.
Save databases, game patches and settings are not part of an app update.
Starting with 2.15, automatic updates verify and replace the complete bundle.
Use a writable folder; app updates never request administrator privileges.

If an update is interrupted, reopen ScrapLab. It recovers before loading the UI.
If it cannot open, close all ScrapLab windows and run ScrapLab.Updater.exe.
Keep the hidden .ScrapLab.Update folder until recovery succeeds; it contains
verified backups. If recovery reports a locked file, close the other copy and
retry. If backups are damaged, keep them and extract the full official ZIP.

AFTER A SCRAP MECHANIC UPDATE
Before opening a modded save, close the game and back up the save. In Patch
Bay, reapply the patches you previously used and check their status. Update
Stack Size Modifier separately if you use it. Check Developer Commands and
Map Link separately too. Use All Mods only if you want all gameplay mods.
If a card reports a conflict, keep the game closed and review the file named
on the card. Keep your save backup until the parts are working in game.

DEVELOPER COMMANDS
With the game closed, open ScrapLab on each PC. An installed, recognized
older command patch updates in its current mode. Approve the Windows prompt
or use Update in Patch Bay later. If Steam restored the original game files,
enable the patch manually. The host chooses Host Only or Every Player.
This grants commands without changing Survival quests or starting inventory.
Already broken quest progress may need separate recovery.

For builds that used the experimental chest, pipe or round radar models,
use Update on each installed part that offers it. The chest and pipe now use
their original game models and icons. The Raid Detector uses a blue signal
fin and its original icon. Tree Saplings keep their individual models.

OFFLINE WORLD MAP
Close Scrap Mechanic, select a Survival save and choose Open World Map.
The map reads the save and installed art locally. It opens on the Overworld.
Initial scans can take tens of seconds. Close detail continues to load.

Click the world name or press W to find a saved destination. Try D3 for
depth 3, L2 for Grow Lab 2, WH2 F1 for Warehouse 2 Floor 1 or #12 for a
world ID. In that picker, use Cell 7, -2 to find destinations with an
entrance in that Overworld cell. Use arrows and Enter or click a result.
Select a portal and choose its saved exit in Overview. Back or Alt + Left
returns to the prior view. Each world remembers its camera, layers and
cut until the map closes, even when it needs to reload the detail.

Inside a structure or tunnel, open the vertical view menu to jump to the
start, a lift, a room, a key location or a level. Cutaway hides ceilings.
Slice isolates a band. Full shows all heights. Survey shows solid voxel
material at the selected height where available. Click rock to inspect it.
Use the slider, Z field or Page Up and Page Down to adjust the height.
Click a sliced wall to see its saved position and full dimensions. Press F
to frame the whole block, including its centre outside the visible slice.
Home frames the world. Use Train in the arena to find the saved carts.

Drag or use arrow keys to pan the map. In 3D, left drag orbits and right,
middle or Shift-drag pans. Q/E rotates, R/T tilts and N or the compass
restores north. C toggles wall avoidance. L opens lighting controls.
Wheel or +/- zooms. Click selects, double-click focuses, F frames the
selection and Escape clears it. Search names, parts or signed cell/metre
coordinates. The title-bar emblem or F3 toggles debug tooltips and stats.

Each session starts fresh. Landmarks are optional. Saved beacons use game
icons and colors. Coverage varies with the save. Only recorded worlds and
known links are available. Supported edits and tunnels are reconstructed.
Ore boundaries, poses, effects and lighting are approximate. Unsupported
models keep fallbacks. Unit positions and raids reflect the save. Live
tracking is unavailable.

BROWSER SESSIONS
Open in Browser / Map Session provides the local link and Copy Link.
The link works on this computer while that desktop map window is open.
Minimizing is okay. Closing the map or app ends the link; reopening creates
a new link. Tabs share one scan and have independent views. Stop Waiting only
pauses that tab. A disconnected loaded map retains its view and offers retry;
reloads after the server closes need a fresh link from ScrapLab.

HELP AND PRIVACY
Use the app's Help for save backup/restore, map controls and cache maintenance.
Saves and installed art stay local and are not included in this package.
Only the release check and a requested update download use GitHub.
Official releases: https://github.com/Cooperkit/ScrapLab/releases/latest
