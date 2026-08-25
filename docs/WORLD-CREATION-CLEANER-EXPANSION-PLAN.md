# World Creation Cleaner expansion plan

## Goal

Expand the cleaner from an inventory-visible creation scanner into a complete,
safety-classified world-object audit. The scanner should expose player builds,
loose salvage, persistent debris, and environment objects while permanently
locking progression and generated system infrastructure.

## Safety model

1. **Player creations** remain removable only after every body, bound, shape,
   joint, controller, container, and shape-group dependency is proven.
2. **Loose salvage and debris** may include internal/non-inventory shapes when
   their registered shape-set family proves that they are physical remains,
   resource cores, broken tree/stone pieces, voxel chunks, robot debris, or
   similar recoverable clutter.
3. **Environment objects** from the `Harvestable` table are indexed and shown,
   including trees, burnt trees, stones, crystals, fences, props, and farmable
   objects. They are view-only in this revision because many harvestables own
   script state outside the row itself.
4. **Protected world systems** are locked using explicit definition families and
   UUID/source evidence, not inventory visibility. Vault, elevator, warehouse,
   hideout, quest, portal, dungeon, power-station, builder-guide, and similar
   progression records can never enter cleanup sets.
5. **Uncertain records** stay visible but remain one-at-a-time review items only
   when rigid-body dependency closure is complete. Filtered cleanup always
   excludes them.

## Implementation stages

### 1. Correct ownership mapping

- Resolve shape-hosted controllers through `ChildShape`.
- Resolve joint-hosted controllers through `Joint`, then through the joint's
  owning creation.
- Mark ambiguous cross-creation hosts dependency-blocked.
- Verify cleanup leaves no orphan shape-hosted or joint-hosted controllers.

### 2. Metadata-driven physical classification

- Build a shape-definition catalog containing UUID, source file, inventory
  visibility, and object family.
- Recognize physical salvage families even when `showInInventory` is false.
- Protect explicit system/progression families before any player-build heuristic.
- Give internal objects useful names such as Haybot Spine, Metal Resource Core,
  Broken Tree Part, Broken Stone Part, Voxel Chunk, and Robot Debris.

### 3. Environment catalog

- Stream and decode `Harvestable` rows.
- Resolve UUIDs through every installed vanilla and ScrapLab harvestable set.
- Classify natural environment, farmables, props, loot, planted objects, and
  protected systems separately.
- Keep system/progression harvestables permanently locked and all other
  harvestables view-only until script-state deletion can be proven.

### 4. Cleaner UI

- Add object-family filtering for Creations, Salvage & Debris, Environment, and
  Protected Systems.
- Show uncertain records instead of silently hiding them.
- Show entity type and family in rows and the inspector.
- Preserve virtualized paging, selections, and scroll position.

### 5. Validation

- Add regression checks for joint-hosted controller ownership, internal salvage
  visibility, protected system shapes, Harvestable indexing, and read-only scan
  behavior.
- Run the complete application build and Creation Cleaner regression suite.

## Deferred deletion work

Deleting native environment harvestables is deliberately deferred until each
harvestable script family has a proven `GenericData`/`ScriptData` ownership map.
Showing an object is safe; deleting only its visible `Harvestable` row without
its script state is not.
