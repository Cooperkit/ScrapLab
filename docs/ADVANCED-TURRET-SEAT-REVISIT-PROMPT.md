# Advanced Turret Seat — Future Revisit Prompt

Copy the prompt below into a new task when development on the Advanced Turret Seat is ready to resume.

---

## Prompt

Continue development of ScrapLab’s shelved **Advanced Turret Seat** mod, but do not reuse or blindly repair the failed internal two-bearing implementation. Start from research and a disposable physical proof. Do not integrate the feature into ScrapLab’s Patch Catalog until the game has visibly moved a minimal prototype under unattended server control.

### Project context

- Workspace: `C:\Users\emima\Documents\Codex\2026-07-28\ok`
- Repository: `C:\Users\emima\Documents\Codex\2026-07-28\ok\outputs\RaidRescue-Publication-Kit`
- Game: Scrap Mechanic Survival, current installed Steam build at the time of the revisit.
- ScrapLab is a portable C#/WebView2 save viewer and adaptive game-patch manager.
- Preserve all unrelated work and user changes in the dirty worktree.
- Do not publish, push, or create a release unless explicitly requested.

### Feature goal

Create a level-6 Turret Seat that reuses the level-5 model and supports both normal player control and an optional automatic turret mode.

When automatic mode is enabled and the seat is empty, the turret should:

1. Find a supported hostile robot within 100 meters.
2. Aim the turret sphere at the selected robot with stable yaw and pitch movement.
3. Turn on a logic output only when the turret is safely aimed and has a clear firing line.
4. Keep that output on while the firing conditions remain valid, allowing connected guns or continuous tools to operate.
5. Turn the output off immediately if aim, visibility, safety, target validity, or the optional arm input fails.

When a player enters the seat:

- Suspend automatic targeting immediately.
- Force the automatic weapon relay off.
- Give the player normal manual turret control.
- Remember whether automatic mode was enabled.

When the player exits:

- Stop accepting manual aim updates from that player.
- Restore the previously enabled automatic mode without another button press.

Responsiveness should have 15 speed steps:

- Step 1: `1.0 rad/s`
- Each later step: `+0.3 rad/s`
- Step 15: `5.2 rad/s`

Responsiveness should control movement speed, not destabilize motor strength, braking, or accuracy.

### Logic interface

The final part needs:

- An automatic-mode toggle in the Turret Seat interface.
- An optional logic input used as a weapon-arm permission signal.
  - With no arm wire connected, firing is permitted.
  - With an arm wire connected, the signal must be ON before the relay may activate.
- A logic output that turns ON only when all of these are true:
  - Automatic mode is enabled.
  - The seat is unoccupied.
  - A valid hostile target is locked.
  - The target is within range and the pitch envelope.
  - Aim error is within roughly 3 degrees.
  - The turret has settled below a safe angular-speed threshold.
  - A forward safety ray reaches the selected robot without a wall or unrelated creation blocking it.
  - The optional arm input permits firing.
- The relay must remain OFF during tests so connected weapons are never accidentally fired.

### Target priority

Use this exact threat order:

1. Red Tote Bot.
2. Yellow Tote Bot.
3. Red Tapebot.
4. Standard blue Tapebot and taped variants.
5. Farmbot.
6. Haybot.
7. Yellow and green Tapebot variants.
8. Green, Leaf, and Blue Tote Bots.

Any newly visible higher-tier target immediately preempts the current target.

Within the same tier, prefer:

1. A clear firing line.
2. The lowest required turn.
3. The shortest distance.
4. A stable unit-ID tie-breaker.

Add same-tier hysteresis so nearly equal targets do not cause rapid switching.

### What failed previously

Do not assume the earlier architecture can be fixed with more tuning.

The failed redesign used:

- Visible base UUID: `32db35d2-3bab-45b9-9e70-05453098d392`
- Invisible yaw carrier UUID: `92ed721a-270d-42ac-b4df-4459d3efa7ac`
- Visible level-5 sphere UUID: `ce021296-26bb-4d4e-abe6-e614d26dedd8`
- Custom yaw bearing UUID: `b44c4ae5-c4e2-4c5a-97e6-46799d94c3c8`
- Custom pitch bearing UUID: `37e27dc6-c5ec-405e-b7c8-0ad0ff3f36d9`

Definitions 12–14 tried both `Joint:setTargetAngle` and a bounded `Joint:setMotorVelocity` servo. The Lua runtime found both joints and successfully called their APIs, but neither joint physically moved.

The decisive log was:

`C:\Program Files (x86)\Steam\steamapps\common\Scrap Mechanic\Logs\game-20260823-014346.log`

It showed:

- The custom bearings were discovered and reported enabled.
- Their impulse limit was set to `250000`.
- Positive and negative yaw motor commands were issued.
- Positive and negative pitch motor commands were issued.
- Every proof measured `0°` of movement, `0 rad/s` peak speed, and `0` peak applied impulse.
- Target tracking was correctly aborted after the native motor proof failed.

This was not an install, cache, checksum, or stale-definition problem. Definition 14 was installed and executing.

The vanilla Turret Seat does not use ordinary database bearing shapes for its controlled axis. It uses a special `genericRotational` joint named `jnt_gyroseat`, UUID `645a592e-b015-4ca6-b5a7-cc33612870eb`, with a client-controlled sphere and `Interactable:setGyroDirection`. That special behavior is likely why ordinary hidden custom bearings silently failed.

The earlier torque-driven prototype also failed as a production design:

- Low responsiveness stalled several degrees away from targets.
- High responsiveness oscillated and rapidly reversed direction.
- Breakaway impulses and external body torque fought Scrap Mechanic’s gyro behavior.
- Server targeting and client-owned gyro direction did not provide a stable unattended controller.

Do not restore the external-torque controller.

### Required proof-first development process

#### Phase 0 — Fresh engine investigation

Fully inspect the currently installed game before writing the new implementation:

- Every vanilla multishape or interactable that rotates under Lua control.
- All uses of `setTargetAngle`, `setMotorVelocity`, `setMotorImpulse`, `setGyroDirection`, `genericRotational`, and bearing/controller connections.
- How server authority, client ownership, body creation, joint definitions, and multishape loading affect motorized joints.
- Whether a server can directly drive the vanilla turret gyro with no seated client.
- Whether a controller-style interactable can safely command a rotational joint inside one custom multishape.
- Whether the game exposes another deterministic way to rotate a child body or scripted pose without teleporting physics bodies.

Report the evidence and identify the most likely viable mechanism. Do not begin the full mod in this phase.

#### Phase 1 — Disposable one-axis motor proof

Create the smallest possible test part or developer command:

- One visible base.
- One visible arm or pointer.
- One rotational axis.
- No target scanning.
- No GUI.
- No save-sensitive permanent part registration.
- No weapon output.

The server must command positive rotation, stop, command negative rotation, and stop again while no player is seated or interacting.

The automatic diagnostic must measure real world-space movement, angular speed, and final orientation. A successful Lua call is not a pass.

Hard gate: if the pointer does not visibly and measurably move in both directions, stop. Do not build a second axis, targeting, UI, patch service, UUID registrations, or update migration.

#### Phase 2 — Disposable two-axis aiming proof

Only after Phase 1 passes:

- Add independent yaw and pitch axes.
- Point at fixed native marker parts placed around the test station.
- Test positive and negative yaw.
- Test upward and downward pitch.
- Test yaw wraparound across ±180 degrees.
- Test pitch clamping around 50 degrees downward and 75 degrees upward.
- Test speed steps 1, 8, and 15.
- Measure settling time, overshoot, reversal count, and final angular error.
- Test light and heavily attached bodies.

Require stable final error within approximately 3 degrees without a reversal storm or visible shaking.

Hard gate: if this proof is unstable, stop and report the engine limitation. Do not proceed by stacking more impulses or special cases onto an unstable controller.

#### Phase 3 — Targeting proof

Only after the two-axis station passes:

- Add hostile-unit acquisition at 4 Hz.
- Track the locked target and update aim commands at up to 40 Hz, without scanning the full unit list at 40 Hz.
- Implement the exact threat priority and same-tier selection rules.
- Add target hysteresis and immediate higher-tier preemption.
- Test a deterministic moving-target path.
- Detect mechanical obstruction from failure to reduce commanded bearing error.
- After 0.75 seconds without meaningful improvement, mark that target unreachable for five seconds and try another target.
- Hold position if every target is unreachable.

The test must spawn or safely provide representative hostile targets and verify the physical forward ray, not merely the calculated target direction.

#### Phase 4 — Relay and player-control proof

Only after targeting works:

- Add occupied/manual/automatic state transitions.
- Confirm a connected client—not only the host—can manually aim.
- Suspend auto and force the relay off when occupied.
- Resume the saved auto state on exit.
- Add the optional arm input.
- Add the guarded logic output.
- Test clear and obstructed firing rays.
- Test relay gating without activating real connected weapons.

#### Phase 5 — ScrapLab integration

Only after all physical proofs pass:

- Decide whether the old level-6 UUIDs can safely be reused or whether the failed prototype must remain permanently retired.
- Build the real level-6 part using the level-5 appearance.
- Add the Patch Catalog card, status, toggle, update action, helper protocol, elevated coordinator, batch support, adaptive descriptors, backups, receipts, removal warnings, Help, README, and changelog.
- Preserve original game files and use ScrapLab’s atomic patching and rollback rules.
- Detect any obsolete placed prototype and show a clear rebuild-required state.
- Do not claim the feature works based only on automated source tests; require the in-game physical diagnostic to pass.

### Automatic diagnostic requirements

The final diagnostic should use safe temporary native markers and test:

- Required bodies and joints are present.
- Positive and negative yaw.
- Upward and downward pitch.
- Yaw wraparound.
- Pitch limits.
- Responsiveness steps 1, 8, and 15.
- Settling time, overshoot, reversal count, and final error.
- Moving-target tracking.
- Clear and obstructed safety rays.
- Every threat tier.
- Immediate higher-tier preemption.
- Unreachable-target cooldown and alternate-target selection.
- Occupied/manual/automatic state transitions.
- Relay safety without energizing weapons.

Clean all temporary objects on success, failure, timeout, cancellation, script refresh, or the next test start. Summarize passed, failed, and skipped totals in chat and write detailed measurements to the game log.

### Non-negotiable safety rules

- Never treat an API call without physical movement as success.
- Never revive the failed external-torque/breakaway-pulse design.
- Never continue into save-sensitive integration after a failed motor proof.
- Never automatically rewrite placed creations or save data.
- Never energize connected weapons during diagnostics.
- Preserve all unrelated ScrapLab mods and user work.
- Keep installation and removal atomic, checksum-verified, and reversible.

### If deterministic unattended rotation is impossible

Stop and report that conclusion clearly. Then assess safer alternatives without implementing one automatically:

1. A stationary enemy detector that only outputs logic and leaves aiming to separate player-built mechanisms.
2. An aim-assist seat that works only while occupied and uses the vanilla client-controlled gyro.
3. A new weapon part whose scripted projectile direction can aim independently of rotating the physical turret model.
4. A logic targeting sensor that outputs target-present or coarse directional signals for user-built controllers.

The goal of the revisit is to prove a sound engine-supported foundation first—not to repeat a cycle of patching an architecture that cannot physically move.

---

## Current shelving note

The failed implementation was completely removed from ScrapLab after the installed game was verified as `KNOWN CLEAN` and `NOT INSTALLED`. No patch service, runtime, assets, UUID registrations, UI integration, helper action, or test implementation remains. Treat any future attempt as a fresh proof-first design rather than an update to the discarded prototype.
