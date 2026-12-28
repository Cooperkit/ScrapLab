# ScrapLab 2.15.1

[Download the Windows ZIP](https://github.com/Cooperkit/ScrapLab/releases/download/v2.15.1/ScrapLab-2.15.1.zip) · [Release notes](https://github.com/Cooperkit/ScrapLab/releases/tag/v2.15.1) · [Map controls and Steam recovery](SCRAPLAB-2.15.0.md)

## Developer Commands and Survival quests

An older **Every Player** installation could skip the opening story, give new
players extra equipment and suppress recipe notifications. The host now shares
command access independently of Survival's developer mode. Both access modes
keep normal Survival rules. Only the host can use `/kick` and `/ban`.

## Update ScrapLab

- **2.15.0** checks GitHub automatically at startup and every 30 minutes.
  Choose **Update + Restart** in the prompt. To check immediately, use
  **Help → Check Updates**. Close any other copies of ScrapLab before updating.
- **2.14 and earlier** need one full ZIP installation. Close ScrapLab and
  extract the entire **ScrapLab-2.15.1.zip** into a writable app folder,
  replacing app files. Keep the three programs, manifest, WebView2 libraries
  and `WorldMap` folder together. Run `ScrapLab.exe` from the extracted folder.
- If the update was interrupted, reopen ScrapLab. If it cannot open, close
  all copies and run `ScrapLab.Updater.exe` from the app folder. Keep the
  hidden `.ScrapLab.Update` folder until recovery finishes.

## Before playing with Developer Commands

1. Close Scrap Mechanic and back up the world. Update ScrapLab on the host
   PC and on each guest PC that will use commands.
2. Open ScrapLab. A recognized active command patch updates in its existing
   mode. Windows may ask for permission to change game files. If you cancel,
   choose **Update** on the Developer Commands card in Patch Bay later.
3. Check the card on each PC. If Steam restored the original scripts, enable
   Developer Commands again. For an unfamiliar edit, review the named file
   before changing it. If a script cache is locked, close the game and retry.
4. The host chooses **Host Only** or **Every Player**. Give shared access
   only to players you trust. Commands can grant items and change world state.
   Start the game after the patch is ready on each participating PC.

If you use other mods, check them and any custom stack sizes before opening
a modded world. The app update leaves saves and existing items alone. It
doesn't fill in story events that an older world already missed. Keep a
backup if your story was already stalled.
