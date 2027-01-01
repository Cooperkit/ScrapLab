# ScrapLab 2.17.0

[Download the complete Windows ZIP](https://github.com/Cooperkit/ScrapLab/releases/download/v2.17.0/ScrapLab-2.17.0.zip) · [GitHub release](https://github.com/Cooperkit/ScrapLab/releases/tag/v2.17.0) · [Changelog](../CHANGELOG.md)

## Update the app

- **2.15 through 2.16.1** check at startup and every 30 minutes. Close other copies and choose **Update + Restart**. For an immediate check, open **Help → Check Updates**.
- **2.14 and earlier** need a one-time full ZIP installation. Close all copies of ScrapLab and extract the complete ZIP into a writable app folder, replacing the old app files. Keep the manifest, three programs, WebView2 libraries and WorldMap folder together. Run `ScrapLab.exe` from the extracted folder.
- **2.17.0 test builds** have the same version number as this release. Replace them with the complete release ZIP to get the final Raid Detector fix.
- If an update is interrupted, reopen ScrapLab. If it cannot open, close all copies and run `ScrapLab.Updater.exe` from the app folder. Keep the hidden `.ScrapLab.Update` folder until recovery finishes.

## Update your mods before playing

Close Scrap Mechanic and back up the world. Click the top-left emblem in ScrapLab and arm **Patch Bay**. The app update preserves your choices. Choose **Update** on the installed cards that offer it. Use matching mods on every participating PC and check **Stack Size Modifier** last. If Steam restored the game files, reapply your previous mods before loading the save.

| Mod | What to check |
| --- | --- |
| [Portable Production](PORTABLE-PRODUCTION.md) | Enable this optional mod for the nine-stick collector and five-output-slot refiner. Craft both after Small Chest. If you tested the side outlet, move that connection to the rear. |
| Wireless Vacuum Pipe and Network Storage Chest | Update installed cards to support the mini outlet. To keep automatic output local, turn off **Auto Send** on the outgoing Link. |
| [Aerodynamic Wings](AERODYNAMIC-WINGS.md) | Update in place from 2.16.1. Inspect aircraft on a lift and remount panels using the narrow sides. Test at low altitude. If you tried the 2.16.0 wide wings, [remove that pack first](AERODYNAMIC-WINGS.md#upgrading-from-the-wide-wings). |
| Raid Detector | Update in place. The detector now occupies five rows in height. Reattach anything supported by the old upper three rows. Its ID, original icon and 256-meter range remain the same. |

Coming from an earlier build? Review the [wireless, crafting and sapling changes](SCRAPLAB-2.16.1.md) and [Developer Commands guidance](SCRAPLAB-2.15.1.md#before-playing-with-developer-commands).

## Windows package

Windows 10 or 11 with .NET Framework 4.8. The embedded map uses the WebView2 Runtime. The portable build is unsigned. The SHA-256 of `ScrapLab-2.17.0.zip` is

`5358EE7DC17976F7F6EB3D8A8D5191FEF505389C5EDAA31304B26BC47696E297`
