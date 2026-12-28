# ScrapLab 2.15.0

[Download the portable Windows ZIP](https://github.com/Cooperkit/ScrapLab/releases/download/v2.15.0/ScrapLab-2.15.0.zip) · [Release notes](https://github.com/Cooperkit/ScrapLab/releases/tag/v2.15.0) · [Full guide](../README.md)

## Install or upgrade

1. Close every ScrapLab window, including any open map. Download **ScrapLab-2.15.0.zip** from the release assets. The source archives are for building the app.
2. Extract the entire ZIP to a writable folder. If you use 2.14 or earlier, extract it into your existing app folder and replace the app files. The older updater cannot install all the new dependencies.
3. Keep the files together, including `ScrapLab.bundle.json`, the three programs, the WebView2 libraries and `WorldMap/Web`. Open `ScrapLab.exe` from the extracted folder.

This unsigned build runs on Windows 10 or 11 with .NET Framework 4.8.
The embedded map uses the Microsoft Edge WebView2 Runtime. If the runtime is
unavailable, choose **Open in Browser** and keep the desktop map window open.
Browser tabs share the same scan and can show different views.

To check the official ZIP before extracting, run the following in PowerShell in your download folder.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\ScrapLab-2.15.0.zip
```

The expected SHA-256 is `7CD23BFDD86AA5AEE34B390A120CB01AF08EF5316D4B5B1C19EF0CB9B0D2ED45`.

## Before opening a modded save

Updating the app leaves your saves, settings and installed game patches alone.
If a game update replaced mod files, check them before playing a save that uses custom parts.

1. Close Scrap Mechanic and back up the save. Keep the backup until you have checked your parts and automation in game.
2. Click the main window's ScrapLab emblem to open **Patch Bay**. Update or re-enable the patches you were using. **All Mods** enables every compatible gameplay mod, including ones you may never have used.
3. Check **Stack Size Modifier** and **Developer Commands** separately if you use them. Keep your existing multiplier and access settings.
4. For **Tree Saplings** and **Raid Detector**, use **Update** when offered. The [four nursery bags](../modeling/preview/bags.png) appear in inventory, in hand and when placed as items. The planting preview and planted tree have roots in soil. The [Raid Detector](../modeling/preview/detector.png) keeps its original icon and placement dimensions.
5. If a card flags an unfamiliar modification, keep the game closed and review the file shown. Test with a copy of your save first.

## Explore the saved world

Close the game, select a Survival save and choose **Open World Map**. The
first scan can take tens of seconds. The map opens on the Overworld and
loads nearby detail as you explore. It reads the save and game assets locally.

| Goal | Action |
| --- | --- |
| Find a floor or destination | Click the world name or press **W**. Try `WH2 F1`, `D3`, `L2`, `#12` or `Cell 7, -2`. Choose a result with the mouse or arrows and Enter. |
| Follow a portal | Select it, choose the saved exit in **Overview**, then use **Back** or **Alt + Left** to return. |
| Look inside a building | Choose a room or lift in the vertical view menu. **Cutaway** hides the ceiling. **Slice** isolates a height band. Use **Full** to restore the whole view. |
| Inspect a tunnel | Use **Survey** where available, change height with Page Up or Page Down and click the rock. |
| Find a selection again | Press **F** to frame it or **Home** to fit the world. |

Each world keeps its camera, layers and height settings until you close the
map. The next session starts fresh. Only destinations and links present in
the save are available. Some ore boundaries, poses, lighting and effects are
approximate. Unsupported models use fallback shapes. The viewer shows saved
positions and raid state. Live tracking is unavailable.

## Recover an interrupted app update

Starting with 2.15, ScrapLab checks the entire portable bundle during updates.
Reopen ScrapLab to resume recovery. If it cannot open, close all copies and
run `ScrapLab.Updater.exe` from the app folder. Leave the hidden
`.ScrapLab.Update` folder in place until recovery succeeds. It contains the
backups. If a file is locked, close the other instance and retry. If recovery
reports a damaged backup, keep it and extract the complete official ZIP.
