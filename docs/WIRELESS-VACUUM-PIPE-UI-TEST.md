# Wireless Vacuum Pipe controls and routing checks

Definition 21 adds **Auto Send** to Link mode. An existing placement must
keep its channel, identity, mode and transfer scope. Only automatic machine
outputs leaving that pipe should change when the player turns Auto Send off.

## Automated qualification

Run from the publication-kit root with Scrap Mechanic closed:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\WirelessVacuumPipeUiRegression.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\WirelessPipePerformanceOptimizationRegression.ps1
node .\verification\test_patch_bay.mjs
```

For the behavior test, use a disposable game fixture under `work` with both
Wireless Vacuum Pipe and Network Storage Chest installed. Use Python with
Lupa's Lua 5.4 runtime. Run the first command on the 2.15.1 fixture before
applying the update. Replace `wiretest` with the fixture name.

```powershell
python .\verification\verify_link_auto_send.py .\work\wiretest --baseline
powershell -NoProfile -ExecutionPolicy Bypass -File .\verification\Test-PatchCycle.ps1 -Name wiretest -SelectMods WirelessVacuumPipe -Phase ExpectUpdate,Enable,Noop,Probe
python .\verification\verify_link_auto_send.py .\work\wiretest
```

The test runs the installed Lua code with simulated game objects. It checks
the pump snapshot, Craftbot output selection, manual chest transfers, save
reloads, permissions, parallel links and relays. Check the actual panel and
unloaded-cell engine behavior in game as well.

## In-game visual and interaction test

Test at 1280x720, 1920x1080, and the monitor's native high resolution.

1. Place a Wireless Vacuum Pipe and open it. Confirm the panel is centered,
   fully on screen, and leaves the hotbar visible.
2. Switch through **Link**, **Send**, and **Receive**. Exactly one mode button
   must be selected and the gold active-mode value must match it.
3. In Link mode, confirm **Auto Send On** appears in the scope row. Turn it
   off. In Send and Receive, toggle between **Direct Container Only** and
   **Entire Pipe Network**. Switch back to Link and reopen the panel. Confirm
   **Auto Send Off** persists independently of the directional scope.
4. Paint two endpoints the same color. Confirm the swatch and hex channel
   update, the match count becomes one, and linked world names are readable.
5. Exercise these states and verify the lamp color and text agree:
   **Unpaired/Channel Empty** amber, **Linked/Sending/Ready to Receive** green,
   **Cross-World Linked** cyan, **Disabled by Logic** grey, manager unavailable
   red, and remote-cell limit orange.
6. Link matching endpoints in two or more worlds. Confirm each panel shows the
   correct current world and up to two matching world names; additional worlds
   must collapse into a compact `+N MORE` count without clipped text.
7. Hold a logic input off and on while the panel is open. Status must refresh
   without flicker, button-state loss, or the panel reopening.
8. Connect a pump and small local chest to one Link and a base chest to a
   matching Link. With Auto Send on, run until overflow reaches the base.
   Turn it off beside the pump. Verify that the local chest refills after a
   withdrawal and the base count stops increasing when local storage fills.
9. Pull water from the base with a Craftbot and manually deposit through a
   Network Storage Chest. Check that a producer can still send in the reverse
   direction. Repeat across worlds, after leaving the pump area and after
   saving and reopening. Turn Auto Send back on and confirm overflow resumes.
10. Add a second Link exit on a different color. Turning off one exit should
    leave the other available. With both off, neither exit should carry
    automatic output. Explicit Send routes keep their own rules.
11. Place the local chest behind the pump-side Link. With Auto Send off, the
    physical chest should still fill even when the native container list
    omits it. Disconnecting the peer restores ordinary unpaired behavior.

## Existing-install update test

1. Start with an intact v2.15.1 Wireless Vacuum Pipe installation.
2. Open ScrapLab and confirm the mod remains installed but offers its normal
   compact update action.
3. Apply the update with the game closed. Confirm the part remains registered
   in the save and the redesigned panel opens.
4. Interrupt or simulate failure during a disposable test installation and
   verify the complete prior definition is restored.
5. Confirm disabling still uses the existing save-sensitive warning; the UI
   update itself must never show that removal warning.
