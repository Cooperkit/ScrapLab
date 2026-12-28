using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    public sealed class MapWorldAssetTemplatePlacement
    {
        internal OfflineMechanism Motion;
        internal string MotionOwner;
        internal MapWorldAssetTemplatePlacement Copy() { return (MapWorldAssetTemplatePlacement)MemberwiseClone(); }
        public string SourceId { get; set; }
        public string[] Conditions { get; set; }
        public string Uuid { get; set; }
        public string DefinitionId { get; set; }
        public string Name { get; set; }
        public string ContextName { get; set; }
        public string Family { get; set; }
        public string SourceKind { get; set; }
        public string Source { get; set; }
        public MapVector3 Position { get; set; }
        public MapVector3 ElevationAnchor { get; set; }
        public MapQuaternion Rotation { get; set; }
        public MapVector3 Scale { get; set; }
        public string Color { get; set; }
        public int DecalLayer { get; set; }
        public Dictionary<string, string> ColorMap { get; set; }
        public MapVector3 VisualOffset { get; set; }
        public double VisualWidth { get; set; }
        public double VisualDepth { get; set; }
        public double VisualHeight { get; set; }
        public int VisualShapeCount { get; set; }
        public int VisualExpectedShapeCount { get; set; }
        public int VisualPublishedShapeCount { get; set; }
        public int VisualUnresolvedShapeCount { get; set; }
        public bool Proxy { get; set; }
        public int PrefabDepth { get; set; }
    }

    public sealed class MapWorldAssetTemplateCell
    {
        public string Key { get; set; }
        public string TileUuid { get; set; }
        public int OffsetX { get; set; }
        public int OffsetY { get; set; }
        public string Clutter { get; set; }
        public Dictionary<string, int> ClutterCounts { get; set; }
        public List<MapWorldAssetTemplatePlacement> Placements { get; set; }
        public List<MapEffectNode> Effects { get; set; }
        internal List<OfflineRoomNode> Rooms;
    }

    public sealed class MapWorldAssetPlacement
    {
        public string StableId { get; set; }
        public string Uuid { get; set; }
        public string DefinitionId { get; set; }
        public string Name { get; set; }
        public string ContextName { get; set; }
        public string Family { get; set; }
        public string SourceKind { get; set; }
        public string Source { get; set; }
        public MapVector3 Position { get; set; }
        public MapQuaternion Rotation { get; set; }
        public MapVector3 Scale { get; set; }
        public int CellX { get; set; }
        public int CellY { get; set; }
        public string Color { get; set; }
        public int DecalLayer { get; set; }
        public Dictionary<string, string> ColorMap { get; set; }
        public MapVector3 VisualOffset { get; set; }
        public MapVector3 TextureGridOrigin { get; set; }
        public double JointLength { get; set; }
        public double VisualWidth { get; set; }
        public double VisualDepth { get; set; }
        public double VisualHeight { get; set; }
        public int VisualShapeCount { get; set; }
        public int VisualExpectedShapeCount { get; set; }
        public int VisualPublishedShapeCount { get; set; }
        public int VisualUnresolvedShapeCount { get; set; }
        public bool Proxy { get; set; }
        public long SourceEntityId { get; set; }
    }

    public sealed class MapWorldAssetScene
    {
        internal bool ReadInteriorRooms;
        internal List<OfflineRoomBox> InteriorRooms;
        public MapSavedFireState Fires { get; set; }
        public string SceneFingerprint { get; set; }
        public string CatalogFingerprint { get; set; }
        public int TemplateCount { get; set; }
        public int TemplatePlacementCount { get; set; }
        public int PersistentHarvestableCount { get; set; }
        public int PersistentHarvestableCoordinateMatchCount { get; set; }
        public int SuppressedDroppedHarvestableCount { get; set; }
        public int ClutterCellCount { get; set; }
        public int MissingDefinitionCount { get; set; }
        public List<string> UsedUuids { get; set; }
        public List<string> ClutterDefinitionIds { get; set; }
        public List<string> ClutterUuids { get; set; }
        public List<string> ClutterNames { get; set; }
        public List<string> Warnings { get; set; }
        public Dictionary<string, MapWorldAssetTemplateCell> Templates { get; set; }
        internal int RecordedPoses, ResolvedPoses, MovedPoses, AttachedPoses, ParentPoses;
        internal SavedArenaTrack Track;
        internal Dictionary<int, string> InstanceKeys;
        internal string TemplateKey(MapTerrainCell cell)
        {
            string key;
            if (InstanceKeys != null && InstanceKeys.TryGetValue(OfflineWorldLayout.Key(cell.X, cell.Y), out key))
                return key;
            return WorldAssetSceneBuilder.CellTemplateKey(cell);
        }
        public Dictionary<string, List<MapWorldAssetPlacement>> PersistentCells { get; set; }
    }

    public sealed class MapWorldAssetViewport
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string SceneFingerprint { get; set; }
        public bool Truncated { get; set; }
        public int Count { get; set; }
        public int FocusCount { get; set; }
        public bool FocusTruncated { get; set; }
        public int OverscanCount { get; set; }
        public List<MapWorldAssetPlacement> Placements { get; set; }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private const string WaterAssetUuid =
            "990cce84-a683-4ea6-83cc-d0aee5e71e15";
        private static readonly HashSet<string> LiquidAssetUuids =
            new HashSet<string>(new[]
            {
                WaterAssetUuid,
                "8e85f36d-c4b2-41bf-bf8e-33cd79e4534f",
                "43180d39-6e19-4e08-9d60-631c2b7009b5",
                "1237e993-b7bf-4729-9de6-89342321385d",
                "15c3de2e-54ff-4732-9da8-c1ffd785122c",
                "f0f2db63-1f2e-4aae-8dc4-ab7cd6fe2658",
                "40151920-f883-4d59-8f5d-c9d52222a6f8"
            }, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> GridAlignedLiquidUuids =
            new HashSet<string>(new[]
            {
                WaterAssetUuid,
                "f0f2db63-1f2e-4aae-8dc4-ab7cd6fe2658",
                "40151920-f883-4d59-8f5d-c9d52222a6f8"
            }, StringComparer.OrdinalIgnoreCase);
        private sealed class BlueprintFootprint
        {
            internal string Name;
            internal MapVector3 Offset;
            internal double Width;
            internal double Depth;
            internal double Height;
            internal int ShapeCount;
            internal int ExpectedVisibleShapeCount;
            internal int UnresolvedShapeCount;
            internal int NonVisualShapeCount;
            internal List<BlueprintShape> Shapes = new List<BlueprintShape>();
        }

        private sealed class BlueprintShape
        {
            internal string Uuid;
            internal string Kind;
            internal string Color;
            internal MapVector3 Position;
            internal MapQuaternion Rotation;
            internal double Width;
            internal double Depth;
            internal double Height;
        }

        private const int CellSize = WorldMapContract.CellSize;
        private const int MaximumPrefabDepth = 8;
        private const int MaximumTemplatePlacements = 500000;
        // The largest shipped warehouse blueprint currently contains 1,616
        // child records.  The former 256-record ceiling collapsed 37 authored
        // warehouse/ruin blueprints into opaque footprint boxes, hiding their
        // registered blocks and parts.  Keep the bound above the installed
        // game's measured maximum while retaining a hard corruption guard.
        private const int MaximumExpandedBlueprintShapes = 2048;

        internal static string SourceFingerprint(string gameRoot,
            CompiledTerrainTileCatalog terrainCatalog)
        {
            List<string> parts = new List<string>();
            foreach (CompiledTerrainTileSource source in terrainCatalog.Sources.Values)
            {
                string sidecar = Path.ChangeExtension(source.Path, ".tileson");
                AddIdentity(parts, new FileInfo(sidecar));
            }
            string survival = Path.Combine(gameRoot, "Survival");
            if (Directory.Exists(survival))
            {
                foreach (FileInfo file in new DirectoryInfo(survival).EnumerateFiles(
                    "*.prefab*", SearchOption.AllDirectories))
                    if (file.Extension.Equals(".prefabson", StringComparison.OrdinalIgnoreCase) ||
                        file.Extension.Equals(".prefab", StringComparison.OrdinalIgnoreCase))
                        AddIdentity(parts, file);
            }
            return WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                String.Join("\n", parts.OrderBy(value => value,
                    StringComparer.OrdinalIgnoreCase))));
        }

        internal static MapWorldAssetScene Build(string gameRoot,
            WorldAssetCatalog catalog, CompiledTerrainTileCatalog terrainCatalog,
            IEnumerable<MapTerrainCell> terrainCells,
            CreationScanSnapshot creations, CancellationToken cancellation,
            Action<int, int> progress,
            ISet<long> excludedHarvestableIds = null,
            TerrainWaterCatalog water = null, string verifiedScene = null,
            bool savedShapesOnly = false, int parallelism = 4)
        {
            if (catalog == null || terrainCatalog == null)
                throw new ArgumentNullException("catalog");
            MapWorldAssetScene scene = new MapWorldAssetScene
            {
                SceneFingerprint = verifiedScene ?? SourceFingerprint(gameRoot, terrainCatalog),
                CatalogFingerprint = catalog.Fingerprint,
                UsedUuids = new List<string>(),
                // Environment clutter is intentionally absent from the map.
                // Keep the dormant scene fields empty so neither summaries nor
                // close-view queries can reconstruct grass, twigs, tiny stones,
                // flowers, or any other compiled clutter-grid sample.
                ClutterDefinitionIds = new List<string>(),
                ClutterUuids = new List<string>(),
                ClutterNames = new List<string>(),
                Warnings = new List<string>(),
                Templates = new Dictionary<string, MapWorldAssetTemplateCell>(
                    StringComparer.OrdinalIgnoreCase),
                PersistentCells = new Dictionary<string, List<MapWorldAssetPlacement>>(
                    StringComparer.Ordinal)
            };
            HashSet<string> requested = new HashSet<string>((terrainCells ??
                Enumerable.Empty<MapTerrainCell>()).Where(cell => cell != null)
                .Select(cell => cell.TileUuid), StringComparer.OrdinalIgnoreCase);
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> uuids = requested.OrderBy(value => value,
                StringComparer.OrdinalIgnoreCase).ToList();
            // A tile can nest many prefab and blueprint files. Keep parsed
            // documents local to one worker. Merge compact template results
            // in UUID order so scheduling never changes placement IDs.
            int completed = 0;
            MapWorldAssetScene[] tiles = new MapWorldAssetScene[uuids.Count];
            var bounds = new OfflinePrefabBounds();
            ParallelOptions options = new ParallelOptions
            {
                CancellationToken = cancellation,
                MaxDegreeOfParallelism = Math.Max(1, Math.Min(parallelism,
                    Environment.ProcessorCount - 1))
            };
            Parallel.For(0, uuids.Count, options, delegate(int i)
            {
                string uuid = uuids[i];
                cancellation.ThrowIfCancellationRequested();
                CompiledTerrainTileSource source;
                if (!terrainCatalog.Sources.TryGetValue(uuid, out source)) return;
                string sidecar = Path.ChangeExtension(source.Path, ".tileson");
                MapWorldAssetScene tile = tiles[i] = new MapWorldAssetScene
                {
                    ReadInteriorRooms = savedShapesOnly,
                    Warnings = new List<string>(),
                    Templates = new Dictionary<string, MapWorldAssetTemplateCell>(
                        StringComparer.OrdinalIgnoreCase)
                };
                if (!File.Exists(sidecar))
                {
                    tile.Warnings.Add("Installed tile asset sidecar is missing: " + uuid);
                    return;
                }
                // Water validation is mandatory, even when an optional model
                // template subsequently falls back to a proxy.
                Dictionary<string, object> parsed = water == null ||
                    String.IsNullOrWhiteSpace(uuid) ? null : water.ReadTile(uuid, sidecar);
                HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    DecodeTemplate(gameRoot, catalog, source, sidecar, tile,
                        ids, savedShapesOnly ? null : new Dictionary<string, BlueprintFootprint>(
                            StringComparer.OrdinalIgnoreCase), cancellation, parsed, bounds);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception exception)
                {
                    tile.Warnings.Add("Tile " + uuid +
                        " asset content uses a visible proxy because: " + exception.Message);
                }
                tile.UsedUuids = ids.ToList();
                lock (tiles)
                {
                    scene.TemplatePlacementCount += tile.TemplatePlacementCount;
                    if (scene.TemplatePlacementCount > MaximumTemplatePlacements)
                        throw new InvalidDataException(
                            "Installed tile templates exceed the bounded asset-placement limit.");
                    completed++;
                    if (progress != null) progress(completed, uuids.Count);
                }
            });
            foreach (MapWorldAssetScene tile in tiles)
            {
                cancellation.ThrowIfCancellationRequested();
                if (tile == null) continue;
                foreach (var pair in tile.Templates)
                    scene.Templates.Add(pair.Key, pair.Value);
                scene.MissingDefinitionCount += tile.MissingDefinitionCount;
                scene.Warnings.AddRange(tile.Warnings);
                if (tile.UsedUuids != null) used.UnionWith(tile.UsedUuids);
            }

            scene.TemplateCount = scene.Templates.Count;
            scene.UsedUuids = used.OrderBy(value => value,
                StringComparer.OrdinalIgnoreCase).ToList();
            AddPersistentHarvestables(scene, catalog, creations,
                excludedHarvestableIds, cancellation);
            return scene;
        }

        internal static void AddPersistentHarvestables(
            MapWorldAssetScene scene, WorldAssetCatalog catalog,
            CreationScanSnapshot creations, ISet<long> excludedHarvestableIds,
            CancellationToken cancellation, int selectedWorld = 1)
        {
            if (scene == null || catalog == null)
                throw new ArgumentNullException("scene");
            if (scene.PersistentHarvestableCount != 0 ||
                scene.SuppressedDroppedHarvestableCount != 0)
                throw new InvalidOperationException(
                    "Persistent Harvestables were already attached to this scene.");
            HashSet<string> used = new HashSet<string>(scene.UsedUuids ??
                new List<string>(), StringComparer.OrdinalIgnoreCase);
            // Current persistent harvestables are authoritative. The raw tile
            // harvestable stream is intentionally not added to templates.
            int persistentIndex = 0;
            foreach (CreationInfo creation in (creations == null ||
                creations.Creations == null ? Enumerable.Empty<CreationInfo>() :
                creations.Creations).Where(item => item != null &&
                    item.WorldId == selectedWorld && String.Equals(item.EntityKind,
                        "HARVESTABLE", StringComparison.OrdinalIgnoreCase)))
            {
                if ((persistentIndex++ & 1023) == 0)
                    cancellation.ThrowIfCancellationRequested();
                long sourceEntityId = creation.HarvestableIds == null ? 0 :
                    creation.HarvestableIds.FirstOrDefault();
                if (sourceEntityId > 0 && excludedHarvestableIds != null &&
                    excludedHarvestableIds.Contains(sourceEntityId))
                {
                    scene.SuppressedDroppedHarvestableCount++;
                    continue;
                }
                if (creation.Position == null ||
                    !WorldMapUtilities.IsFinite(creation.Position.X) ||
                    !WorldMapUtilities.IsFinite(creation.Position.Y) ||
                    !WorldMapUtilities.IsFinite(creation.Position.Z)) continue;
                string uuid = NormalizeUuid(creation.RepresentativeUuid);
                MapWorldAssetDefinition definition = catalog.Find(uuid);
                if (definition != null && !definition.Visible) continue;
                string family = definition == null ? FamilyFromName(
                    creation.ObjectFamily + " " + creation.Name) :
                    definition.Family;
                int cellX = WorldMapCoordinates.WorldToCell(creation.Position.X);
                int cellY = WorldMapCoordinates.WorldToCell(creation.Position.Y);
                MapWorldAssetPlacement placement = new MapWorldAssetPlacement
                {
                    StableId = "world-asset:save:" + creation.Key,
                    Uuid = uuid,
                    DefinitionId = definition == null ? String.Empty :
                        definition.DefinitionId,
                    Name = definition == null ? creation.Name : definition.Name,
                    Family = family,
                    SourceKind = "HARVESTABLE",
                    Source = "SAVE HARVESTABLE TABLE",
                    Position = new MapVector3
                    {
                        X = creation.Position.X, Y = creation.Position.Y,
                        Z = creation.Position.Z
                    },
                    Rotation = creation.Rotation == null ? IdentityRotation() :
                        Normalize(new MapQuaternion
                        {
                            X = creation.Rotation.X,
                            Y = creation.Rotation.Y,
                            Z = creation.Rotation.Z,
                            W = creation.Rotation.W
                        }),
                    Scale = new MapVector3 { X = .25, Y = .25, Z = .25 },
                    CellX = cellX, CellY = cellY,
                    Color = creation.HarvestableColor ?? String.Empty,
                    ColorMap = definition == null ||
                        definition.DefaultColorMap == null ?
                        new Dictionary<string, string>(
                            StringComparer.OrdinalIgnoreCase) :
                        new Dictionary<string, string>(
                            definition.DefaultColorMap,
                            StringComparer.OrdinalIgnoreCase),
                    Proxy = definition == null || !definition.MeshSupported,
                    SourceEntityId = sourceEntityId
                };
                AddPersistent(scene, placement);
                if (Math.Abs(WorldMapCoordinates.WorldToCell(
                        creation.Position.X) - creation.HarvestableCellX) <= 1 &&
                    Math.Abs(WorldMapCoordinates.WorldToCell(
                        creation.Position.Y) - creation.HarvestableCellY) <= 1)
                    scene.PersistentHarvestableCoordinateMatchCount++;
                if (!String.IsNullOrEmpty(uuid)) used.Add(uuid);
                if (definition == null) scene.MissingDefinitionCount++;
                scene.PersistentHarvestableCount++;
            }
            scene.UsedUuids = used.OrderBy(value => value,
                StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static void AddPhysicalCreations(MapWorldAssetScene scene,
            WorldAssetCatalog catalog, CreationScanSnapshot snapshot,
            CancellationToken cancellation)
        {
            if (scene == null || catalog == null)
                throw new ArgumentNullException("scene");
            if (scene.PersistentCells.Values.SelectMany(value => value)
                .Any(value => (value.SourceKind ?? String.Empty).StartsWith(
                    "CREATION_", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(
                    "Physical creation geometry was already attached to this scene.");
            if (snapshot == null || snapshot.PhysicalBodies == null ||
                snapshot.PhysicalShapes == null) return;

            Dictionary<long, PhysicalCreationBodyRecord> bodies =
                snapshot.PhysicalBodies.Where(value => value != null)
                    .ToDictionary(value => value.Id);
            Dictionary<string, CreationInfo> creations = snapshot.ByKey ??
                new Dictionary<string, CreationInfo>(
                    StringComparer.OrdinalIgnoreCase);
            HashSet<string> used = new HashSet<string>(scene.UsedUuids ??
                new List<string>(), StringComparer.OrdinalIgnoreCase);
            int mapped = 0;
            int omitted = snapshot.PhysicalGeometryInvalidBodyCount, hidden = 0;
            int index = 0;
            foreach (PhysicalCreationShapeRecord shape in
                snapshot.PhysicalShapes)
            {
                if ((index++ & 2047) == 0)
                    cancellation.ThrowIfCancellationRequested();
                PhysicalCreationBodyRecord body;
                CreationInfo creation;
                if (shape == null || !shape.TransformValid ||
                    !bodies.TryGetValue(shape.BodyId, out body) ||
                    !body.TransformValid ||
                    String.IsNullOrWhiteSpace(body.CreationKey) ||
                    !creations.TryGetValue(body.CreationKey, out creation))
                {
                    omitted++;
                    continue;
                }
                MapWorldAssetDefinition definition = catalog.Find(shape.Uuid);
                // Hidden trigger/collision shapes have known transforms but
                // no game draw. Count them separately from missing geometry.
                if (definition != null && definition.VisualKind == "NONVISUAL")
                {
                    creation.NonVisualShapeCount++;
                    hidden++;
                    continue;
                }
                if (definition != null && !definition.Visible)
                {
                    creation.PhysicalGeometryOmittedCount++;
                    omitted++;
                    continue;
                }
                bool storedBounds = shape.Type ==
                    PhysicalCreationTransforms.ShapeBlock || shape.Type ==
                    PhysicalCreationTransforms.ShapeWedge;
                bool definitionBounds = ReliablePhysicalBounds(definition);
                bool exactBounds = storedBounds || definitionBounds;
                PositionInfo bounds = PhysicalBounds(shape,
                    definitionBounds ? definition : null);
                if (!Finite(bounds) || bounds.X <= 0 || bounds.Y <= 0 ||
                    bounds.Z <= 0)
                {
                    creation.PhysicalGeometryOmittedCount++;
                    omitted++;
                    continue;
                }
                if (!exactBounds)
                {
                    // Keep an honest visible proxy, but do not call the group
                    // exact: an unknown part or a known part with only generic
                    // environmental fallback dimensions has no trustworthy
                    // collision half-bounds. Never turn it into an 8 m blob.
                    creation.PhysicalGeometryOmittedCount++;
                    omitted++;
                }
                PositionInfo center = PhysicalCreationTransforms.ComposeCenter(
                    body.Position, body.Rotation, shape.LocalGridPosition,
                    shape.LocalRotation, bounds);
                QuaternionInfo rotation = PhysicalCreationTransforms.Multiply(
                    body.Rotation, shape.LocalRotation);
                if (!Finite(center) || !Finite(rotation) ||
                    !WorldMapCoordinates.IsInsideOverworld(center.X, center.Y))
                {
                    creation.PhysicalGeometryOmittedCount++;
                    omitted++;
                    continue;
                }
                string family = LooseCreation(creation) ? "loose" :
                    "creations";
                string sourceKind = shape.Type ==
                    PhysicalCreationTransforms.ShapeBlock ? "CREATION_BLOCK" :
                    shape.Type == PhysicalCreationTransforms.ShapeWedge
                        ? "CREATION_WEDGE" : "CREATION_PART";
                MapVector3 scale = new MapVector3 { X = 1, Y = 1, Z = 1 };
                MapWorldAssetPlacement placement =
                    new MapWorldAssetPlacement
                    {
                        StableId = "world-asset:creation:" + creation.Key +
                            ":" + shape.Id.ToString(
                                CultureInfo.InvariantCulture),
                        Uuid = NormalizeUuid(shape.Uuid),
                        // Without reliable part bounds, omit the installed
                        // model route as well: modelUnit would otherwise scale
                        // the model toward the catalogue's family fallback.
                        DefinitionId = !exactBounds || definition == null
                            ? String.Empty : definition.DefinitionId,
                        Name = definition == null ? "Unknown Shape " +
                            Short(shape.Uuid) : definition.Name,
                        ContextName = creation.Name,
                        Family = family,
                        SourceKind = sourceKind,
                        Source = "SAVE RIGIDBODY + CHILDSHAPE",
                        Position = new MapVector3
                        {
                            X = center.X, Y = center.Y, Z = center.Z
                        },
                        Rotation = new MapQuaternion
                        {
                            X = rotation.X, Y = rotation.Y,
                            Z = rotation.Z, W = rotation.W
                        },
                        Scale = scale,
                        CellX = WorldMapCoordinates.WorldToCell(center.X),
                        CellY = WorldMapCoordinates.WorldToCell(center.Y),
                        Color = shape.Color ?? String.Empty,
                        ColorMap = definition == null ||
                            definition.DefaultColorMap == null
                                ? new Dictionary<string, string>(
                                    StringComparer.OrdinalIgnoreCase)
                                : new Dictionary<string, string>(
                                    definition.DefaultColorMap,
                                    StringComparer.OrdinalIgnoreCase),
                        // Block and wedge texture UVs are generated in
                        // body-local grid space. Preserve the serialized
                        // minimum corner so compressed shapes retain a stable
                        // phase through paging and binary cache reloads.
                        TextureGridOrigin = shape.Type ==
                                PhysicalCreationTransforms.ShapeBlock ||
                            shape.Type == PhysicalCreationTransforms.ShapeWedge
                                ? new MapVector3
                                {
                                    X = shape.LocalGridPosition.X,
                                    Y = shape.LocalGridPosition.Y,
                                    Z = shape.LocalGridPosition.Z
                                }
                                : null,
                        // Proxies always consume exact game-space extents.
                        // Parametric block/wedge geometry consumes these exact
                        // game-space extents directly.
                        VisualWidth = bounds.X,
                        VisualDepth = bounds.Y,
                        VisualHeight = bounds.Z,
                        VisualShapeCount = 1,
                        VisualExpectedShapeCount = 1,
                        VisualPublishedShapeCount = 1,
                        VisualUnresolvedShapeCount = definition == null ? 1 : 0,
                        Proxy = !exactBounds || definition == null ||
                            (!definition.MeshSupported &&
                             String.IsNullOrWhiteSpace(definition.DiffuseRoute)),
                        SourceEntityId = shape.Id
                    };
                AddPersistent(scene, placement);
                ExpandPhysicalBounds(creation, center, rotation, bounds);
                creation.PhysicalGeometryShapeCount++;
                mapped++;
                if (!String.IsNullOrEmpty(placement.Uuid))
                    used.Add(placement.Uuid);
                if (definition == null) scene.MissingDefinitionCount++;
            }
            Dictionary<long, PhysicalCreationShapeRecord> shapes = snapshot.PhysicalShapes
                .Where(value => value != null).ToDictionary(value => value.Id);
            foreach (PhysicalCreationJointRecord joint in snapshot.PhysicalJoints ??
                new List<PhysicalCreationJointRecord>())
            {
                cancellation.ThrowIfCancellationRequested();
                PhysicalCreationShapeRecord shapeA, shapeB;
                PhysicalCreationBodyRecord bodyA, bodyB;
                CreationInfo creation;
                if (!joint.TransformValid || !shapes.TryGetValue(joint.ShapeA, out shapeA) ||
                    !bodies.TryGetValue(shapeA.BodyId, out bodyA) || !bodyA.TransformValid ||
                    String.IsNullOrEmpty(bodyA.CreationKey) ||
                    !creations.TryGetValue(bodyA.CreationKey, out creation)) continue;
                MapWorldAssetDefinition definition = catalog.Find(joint.Uuid);
                if (definition == null || !definition.Visible || !definition.MeshSupported)
                { omitted++; continue; }
                PositionInfo bounds = new PositionInfo { X = definition.Width,
                    Y = definition.Height, Z = definition.Depth };
                PositionInfo center = PhysicalCreationTransforms.ComposeJointCenter(bodyA.Position,
                    bodyA.Rotation, joint.AnchorA, joint.RotationA, bounds);
                QuaternionInfo rotation = PhysicalCreationTransforms.Multiply(bodyA.Rotation,
                    joint.RotationA);
                double length = bounds.Z;
                if (!String.IsNullOrEmpty(definition.PoseModelRoute) && joint.EndpointBValid &&
                    shapes.TryGetValue(joint.ShapeB, out shapeB) &&
                    bodies.TryGetValue(shapeB.BodyId, out bodyB) && bodyB.TransformValid)
                {
                    PositionInfo faceBounds = new PositionInfo { X = bounds.X, Y = bounds.Y };
                    PositionInfo start = PhysicalCreationTransforms.ComposeJointCenter(bodyA.Position,
                        bodyA.Rotation, joint.AnchorA, joint.RotationA, faceBounds);
                    PositionInfo end = PhysicalCreationTransforms.ComposeJointCenter(bodyB.Position,
                        bodyB.Rotation, joint.AnchorB, joint.RotationB, faceBounds);
                    PositionInfo axis = PhysicalCreationTransforms.Rotate(rotation,
                        new PositionInfo { Z = 1 });
                    double span = (end.X - start.X) * axis.X +
                        (end.Y - start.Y) * axis.Y + (end.Z - start.Z) * axis.Z;
                    if (WorldMapUtilities.IsFinite(span) && span >= 0 && span < 256) length = span;
                }
                if (!Finite(center) || !WorldMapCoordinates.IsInsideOverworld(center.X, center.Y))
                    continue;
                PositionInfo shift = PhysicalCreationTransforms.Rotate(rotation,
                    new PositionInfo { Z = (length - bounds.Z) * .5 });
                MapWorldAssetPlacement placement = new MapWorldAssetPlacement
                {
                    StableId = "world-asset:creation:" + creation.Key + ":joint:" +
                        joint.Id.ToString(CultureInfo.InvariantCulture),
                    Uuid = joint.Uuid, DefinitionId = definition.DefinitionId,
                    Name = definition.Name, ContextName = creation.Name,
                    Family = LooseCreation(creation) ? "loose" : "creations",
                    SourceKind = "CREATION_JOINT", Source = "SAVE RIGIDBODY + JOINT",
                    Position = new MapVector3 { X = center.X, Y = center.Y, Z = center.Z },
                    Rotation = new MapQuaternion { X = rotation.X, Y = rotation.Y,
                        Z = rotation.Z, W = rotation.W },
                    Scale = new MapVector3 { X = 1, Y = 1, Z = 1 },
                    VisualOffset = new MapVector3 { X = shift.X, Y = shift.Y, Z = shift.Z },
                    JointLength = length, VisualWidth = bounds.X,
                    VisualDepth = bounds.Y, VisualHeight = length,
                    CellX = WorldMapCoordinates.WorldToCell(center.X),
                    CellY = WorldMapCoordinates.WorldToCell(center.Y),
                    Color = joint.Color, ColorMap = definition.DefaultColorMap,
                    VisualShapeCount = 1, VisualExpectedShapeCount = 1,
                    VisualPublishedShapeCount = 1, SourceEntityId = joint.Id
                };
                AddPersistent(scene, placement);
                ExpandPhysicalBounds(creation, new PositionInfo { X = center.X + shift.X,
                    Y = center.Y + shift.Y, Z = center.Z + shift.Z }, rotation,
                    new PositionInfo { X = bounds.X, Y = bounds.Y, Z = Math.Max(.02, length) });
                used.Add(joint.Uuid); mapped++;
            }
            scene.UsedUuids = used.OrderBy(value => value,
                StringComparer.OrdinalIgnoreCase).ToList();
            if (omitted > 0)
                scene.Warnings.Add(omitted.ToString(
                    CultureInfo.InvariantCulture) +
                    " physical body/shape record(s) kept their coarse marker because an exact transform or visible definition was unavailable.");
            if (mapped == 0 && snapshot.PhysicalShapes.Count > hidden)
                scene.Warnings.Add(
                    "No saved physical shapes passed exact-geometry validation; creation summaries remain available.");
        }

        private static PositionInfo PhysicalBounds(
            PhysicalCreationShapeRecord shape,
            MapWorldAssetDefinition definition)
        {
            if (shape.Type == PhysicalCreationTransforms.ShapeBlock ||
                shape.Type == PhysicalCreationTransforms.ShapeWedge)
                return new PositionInfo
                {
                    X = shape.SizeX * PhysicalCreationTransforms.BlockMeters,
                    Y = shape.SizeY * PhysicalCreationTransforms.BlockMeters,
                    Z = shape.SizeZ * PhysicalCreationTransforms.BlockMeters
                };
            return new PositionInfo
            {
                X = definition == null ? .25 :
                    Math.Max(.02, definition.Width),
                Y = definition == null ? .25 :
                    Math.Max(.02, definition.Height),
                Z = definition == null ? .25 :
                    Math.Max(.02, definition.Depth)
            };
        }

        private static bool ReliablePhysicalBounds(
            MapWorldAssetDefinition definition)
        {
            if (definition == null) return false;
            string source = definition.BoundsSource ?? String.Empty;
            return source.StartsWith("COLLISION_",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(source, "BLOCK_UNIT",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(source, "RENDERABLE_OCCLUDER",
                    StringComparison.OrdinalIgnoreCase);
        }

        private static void ExpandPhysicalBounds(CreationInfo creation,
            PositionInfo center, QuaternionInfo rotation, PositionInfo bounds)
        {
            PositionInfo x = PhysicalCreationTransforms.Rotate(rotation,
                new PositionInfo { X = bounds.X * .5 });
            PositionInfo y = PhysicalCreationTransforms.Rotate(rotation,
                new PositionInfo { Y = bounds.Y * .5 });
            PositionInfo z = PhysicalCreationTransforms.Rotate(rotation,
                new PositionInfo { Z = bounds.Z * .5 });
            PositionInfo extent = new PositionInfo
            {
                X = Math.Abs(x.X) + Math.Abs(y.X) + Math.Abs(z.X),
                Y = Math.Abs(x.Y) + Math.Abs(y.Y) + Math.Abs(z.Y),
                Z = Math.Abs(x.Z) + Math.Abs(y.Z) + Math.Abs(z.Z)
            };
            PositionInfo minimum = new PositionInfo
            {
                X = center.X - extent.X,
                Y = center.Y - extent.Y,
                Z = center.Z - extent.Z
            };
            PositionInfo maximum = new PositionInfo
            {
                X = center.X + extent.X,
                Y = center.Y + extent.Y,
                Z = center.Z + extent.Z
            };
            if (creation.PhysicalBoundsMinimum == null)
            {
                creation.PhysicalBoundsMinimum = minimum;
                creation.PhysicalBoundsMaximum = maximum;
                return;
            }
            creation.PhysicalBoundsMinimum.X = Math.Min(
                creation.PhysicalBoundsMinimum.X, minimum.X);
            creation.PhysicalBoundsMinimum.Y = Math.Min(
                creation.PhysicalBoundsMinimum.Y, minimum.Y);
            creation.PhysicalBoundsMinimum.Z = Math.Min(
                creation.PhysicalBoundsMinimum.Z, minimum.Z);
            creation.PhysicalBoundsMaximum.X = Math.Max(
                creation.PhysicalBoundsMaximum.X, maximum.X);
            creation.PhysicalBoundsMaximum.Y = Math.Max(
                creation.PhysicalBoundsMaximum.Y, maximum.Y);
            creation.PhysicalBoundsMaximum.Z = Math.Max(
                creation.PhysicalBoundsMaximum.Z, maximum.Z);
        }

        private static bool LooseCreation(CreationInfo creation)
        {
            return (creation.Classification ?? String.Empty).StartsWith(
                "LOOSE ", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(creation.ObjectFamily, "SALVAGE & DEBRIS",
                    StringComparison.OrdinalIgnoreCase);
        }

        private static double SafeRatio(double numerator, double denominator)
        {
            return Math.Max(.0001, Math.Min(512,
                numerator / Math.Max(.0001, Math.Abs(denominator))));
        }

        internal static List<MapBasemapLiquidPlacement> BuildBasemapLiquids(
            MapWorldAssetScene scene, IEnumerable<MapTerrainCell> terrainCells,
            WorldAssetCatalog catalog, TerrainWaterCatalog terrain,
            CancellationToken cancellation)
        {
            if (scene == null || catalog == null || terrain == null)
                throw new ArgumentNullException("scene");
            List<MapBasemapLiquidPlacement> result =
                new List<MapBasemapLiquidPlacement>();
            HashSet<string> stableIds = new HashSet<string>(
                StringComparer.Ordinal);
            int seen = 0;
            foreach (MapTerrainCell cell in terrainCells ??
                Enumerable.Empty<MapTerrainCell>())
            {
                if ((seen++ & 255) == 0)
                    cancellation.ThrowIfCancellationRequested();
                if (cell == null) continue;
                MapWorldAssetTemplateCell template;
                if (!scene.Templates.TryGetValue(scene.TemplateKey(cell), out template)) continue;
                foreach (MapWorldAssetTemplatePlacement local in
                    template.Placements ??
                        new List<MapWorldAssetTemplatePlacement>())
                {
                    // Authored water is baked with the default tile state.
                    if (!OfflineTileState.Visible(local.Conditions, null)) continue;
                    MapWorldAssetDefinition definition = catalog.Find(
                        local.Uuid);
                    if (definition == null || !String.Equals(
                            definition.VisualKind, "LIQUID",
                            StringComparison.OrdinalIgnoreCase)) continue;
                    string kind = (definition.LiquidKind ?? String.Empty)
                        .Trim().ToUpperInvariant();
                    if (kind != "CHEMICAL" && kind != "OIL") continue;

                    double rx, ry;
                    RotateLocal(local.Position.X, local.Position.Y,
                        cell.Rotation, out rx, out ry);
                    MapQuaternion worldRotation = Multiply(
                        RotationZ(cell.Rotation * Math.PI / 2.0),
                        local.Rotation ?? IdentityRotation());
                    MapVector3 axis = Rotate(worldRotation,
                        new MapVector3 { X = 1 });
                    double horizontalLength = Math.Sqrt(
                        axis.X * axis.X + axis.Y * axis.Y);
                    double angle = horizontalLength < 0.000001
                        ? cell.Rotation * Math.PI / 2.0
                        : Math.Atan2(axis.Y, axis.X);
                    double anchorX = cell.X * CellSize + rx;
                    double anchorY = cell.Y * CellSize + ry;
                    if (local.ElevationAnchor != null)
                    {
                        double arx, ary;
                        RotateLocal(local.ElevationAnchor.X,
                            local.ElevationAnchor.Y, cell.Rotation,
                            out arx, out ary);
                        anchorX = cell.X * CellSize + arx;
                        anchorY = cell.Y * CellSize + ary;
                    }
                    MapVector3 thickness = Rotate(worldRotation,
                        new MapVector3
                        {
                            Y = local.Scale == null ? 1 : local.Scale.Y
                        });
                    double surfaceOffset = Math.Abs(thickness.Z) * .5;
                    double centerZ = terrain.TerrainBaseAt(anchorX,
                        anchorY, cell) + local.Position.Z;
                    if (GridAlignedLiquidUuids.Contains(local.Uuid))
                        centerZ = WaterGridOffset(centerZ, surfaceOffset);
                    string stableId = "basemap-liquid:" + cell.X + ":" +
                        cell.Y + ":" + local.SourceId;
                    if (!stableIds.Add(stableId))
                        throw new InvalidDataException(
                            "A resolved basemap liquid placement is duplicated: " +
                            stableId);
                    MapBasemapLiquidPlacement placement =
                        new MapBasemapLiquidPlacement
                        {
                            StableId = stableId,
                            DefinitionId = definition.DefinitionId,
                            Kind = kind,
                            Color = definition.LiquidColor,
                            Opacity = definition.LiquidOpacity,
                            DepthColors = definition.LiquidDepthColors == null ?
                                new List<int>() : new List<int>(
                                    definition.LiquidDepthColors),
                            DepthAlphas = definition.LiquidDepthAlphas == null ?
                                new List<int>() : new List<int>(
                                    definition.LiquidDepthAlphas),
                            CenterX = cell.X * CellSize + rx,
                            CenterY = cell.Y * CellSize + ry,
                            HalfX = SafeLiquidScale(local.Scale == null ? 1 :
                                local.Scale.X) * .5,
                            HalfY = SafeLiquidScale(local.Scale == null ? 1 :
                                local.Scale.Z) * .5,
                            RotationRadians = angle,
                            SurfaceZ = centerZ + surfaceOffset,
                            Source = local.Source
                        };
                    if (!WorldMapUtilities.IsFinite(placement.CenterX) ||
                        !WorldMapUtilities.IsFinite(placement.CenterY) ||
                        !WorldMapUtilities.IsFinite(placement.HalfX) ||
                        !WorldMapUtilities.IsFinite(placement.HalfY) ||
                        !WorldMapUtilities.IsFinite(placement.RotationRadians) ||
                        !WorldMapUtilities.IsFinite(placement.SurfaceZ))
                        throw new InvalidDataException(
                            "A resolved Chemical/Oil placement has a non-finite transform.");
                    result.Add(placement);
                }
            }
            return result.OrderBy(value => value.StableId,
                StringComparer.Ordinal).ToList();
        }

        private static double SafeLiquidScale(double value)
        {
            // A single underground pool can span several hundred metres.
            // Match liquidScale in Web/assets.js for picks, depth and color.
            return Math.Min(16384, Math.Max(.02, Math.Abs(value)));
        }

        internal static List<MapEntity> BuildSummaries(MapWorldAssetScene scene,
            IEnumerable<MapTerrainCell> terrainCells, long revision)
        {
            Dictionary<string, Summary> summaries = new Dictionary<string, Summary>(
                StringComparer.Ordinal);
            foreach (MapTerrainCell cell in terrainCells ??
                Enumerable.Empty<MapTerrainCell>())
            {
                MapWorldAssetTemplateCell template;
                string templateKey = scene.TemplateKey(cell);
                if (scene.Templates.TryGetValue(templateKey, out template))
                {
                    foreach (MapWorldAssetTemplatePlacement placement in
                        template.Placements ?? new List<MapWorldAssetTemplatePlacement>())
                        if (!IsAuthoredBlueprint(placement.SourceKind))
                            AddSummary(summaries, cell.X, cell.Y,
                                placement.Family, 1);
                }
                List<MapWorldAssetPlacement> saved;
                if (scene.PersistentCells.TryGetValue(CellKey(cell.X, cell.Y), out saved))
                    foreach (MapWorldAssetPlacement placement in saved)
                        if (!String.Equals(placement.Family, "creations",
                            StringComparison.OrdinalIgnoreCase) &&
                            !String.Equals(placement.Family, "loose",
                                StringComparison.OrdinalIgnoreCase))
                            AddSummary(summaries, cell.X, cell.Y,
                                placement.Family, 1);
            }
            return summaries.Values.Select(value => SummaryEntity(value, revision))
                .OrderBy(value => value.CellY).ThenBy(value => value.CellX)
                .ThenBy(value => value.Layer, StringComparer.Ordinal).ToList();
        }

        // Terrain collections are final when the scan is published. Each
        // query still chooses its own cells, families, detail and bounds.
        internal sealed class TerrainIndex
        {
            internal readonly MapBaseSnapshot Source;
            internal readonly Dictionary<string, MapTerrainCell> Cells;
            internal readonly TerrainElevation Elevation;
            internal readonly Dictionary<string, List<MapTerrainFlattenVolume>> Flatteners;

            internal TerrainIndex(MapBaseSnapshot snapshot)
            {
                Source = snapshot;
                Cells = (snapshot.TerrainCells ?? new List<MapTerrainCell>())
                    .Where(cell => cell != null)
                    .ToDictionary(cell => CellKey(cell.X, cell.Y), StringComparer.Ordinal);
                Elevation = TerrainElevation.For(snapshot.TerrainCells);
                Flatteners = IndexFlattenVolumes(snapshot.TerrainBasemap == null ? null :
                    snapshot.TerrainBasemap.FlattenVolumes);
            }
        }

        internal static MapWorldAssetViewport Query(MapWorldAssetScene scene,
            MapBaseSnapshot snapshot, double minimumX, double maximumX,
            double minimumY, double maximumY, ISet<string> families,
            string detail, int maximum, double focusMinimumX = Double.NaN,
            double focusMaximumX = Double.NaN, double focusMinimumY = Double.NaN,
            double focusMaximumY = Double.NaN, int hardMaximum = 75000,
            TerrainIndex terrain = null)
        {
            List<MapWorldAssetPlacement> result = new List<MapWorldAssetPlacement>();
            int limit = Math.Max(1, Math.Min(Math.Max(1, hardMaximum), maximum));
            if (terrain == null || !Object.ReferenceEquals(terrain.Source, snapshot))
                terrain = new TerrainIndex(snapshot);
            var cells = terrain.Cells;
            var flatteners = terrain.Flatteners;
            int minCellX = WorldMapCoordinates.WorldToCell(minimumX);
            int maxCellX = WorldMapCoordinates.WorldToCell(maximumX);
            int minCellY = WorldMapCoordinates.WorldToCell(minimumY);
            int maxCellY = WorldMapCoordinates.WorldToCell(maximumY);
            bool close = String.Equals(detail, "close", StringComparison.OrdinalIgnoreCase);
            bool focused = !Double.IsNaN(focusMinimumX) &&
                !Double.IsNaN(focusMaximumX) && !Double.IsNaN(focusMinimumY) &&
                !Double.IsNaN(focusMaximumY) && !Double.IsInfinity(focusMinimumX) &&
                !Double.IsInfinity(focusMaximumX) && !Double.IsInfinity(focusMinimumY) &&
                !Double.IsInfinity(focusMaximumY);
            if (focused)
            {
                double rawFocusMinimumX = Math.Min(focusMinimumX, focusMaximumX);
                double rawFocusMaximumX = Math.Max(focusMinimumX, focusMaximumX);
                double rawFocusMinimumY = Math.Min(focusMinimumY, focusMaximumY);
                double rawFocusMaximumY = Math.Max(focusMinimumY, focusMaximumY);
                focusMinimumX = Math.Max(minimumX, Math.Min(maximumX,
                    rawFocusMinimumX));
                focusMaximumX = Math.Max(minimumX, Math.Min(maximumX,
                    rawFocusMaximumX));
                focusMinimumY = Math.Max(minimumY, Math.Min(maximumY,
                    rawFocusMinimumY));
                focusMaximumY = Math.Max(minimumY, Math.Min(maximumY,
                    rawFocusMaximumY));
            }
            List<MapTerrainCell> visibleCells = cells.Values.Where(cell =>
                cell.X >= minCellX && cell.X <= maxCellX &&
                cell.Y >= minCellY && cell.Y <= maxCellY)
                .OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToList();
            List<List<MapWorldAssetPlacement>> focusBuckets =
                new List<List<MapWorldAssetPlacement>>();
            List<List<MapWorldAssetPlacement>> overscanBuckets =
                new List<List<MapWorldAssetPlacement>>();
            foreach (MapTerrainCell cell in visibleCells)
            {
                List<MapWorldAssetPlacement> cellPlacements =
                    new List<MapWorldAssetPlacement>();
                MapWorldAssetTemplateCell template;
                if (scene.Templates.TryGetValue(scene.TemplateKey(cell), out template))
                {
                    foreach (MapWorldAssetTemplatePlacement local in
                        template.Placements ??
                            new List<MapWorldAssetTemplatePlacement>())
                    {
                        // Tile blueprints are spawn recipes. Current RigidBody/ChildShape
                        // records are the sole owner of physical creation geometry, even
                        // when the recipe's original shell was dismantled or moved.
                        if (IsAuthoredBlueprint(local.SourceKind)) continue;
                        if (!Wanted(families, local.Family)) continue;
                        MapWorldAssetPlacement world = Place(cell, local,
                            terrain.Elevation, flatteners);
                        if (Inside(world.Position, minimumX, maximumX,
                            minimumY, maximumY)) cellPlacements.Add(world);
                    }
                }
                List<MapWorldAssetPlacement> persistent;
                if (scene.PersistentCells.TryGetValue(CellKey(cell.X, cell.Y),
                    out persistent))
                {
                    foreach (MapWorldAssetPlacement item in persistent)
                    {
                        if (Wanted(families, item.Family) && Inside(item.Position,
                            minimumX, maximumX, minimumY, maximumY))
                            cellPlacements.Add(item);
                    }
                }
                if (!focused)
                {
                    if (cellPlacements.Count > 0) overscanBuckets.Add(cellPlacements);
                    continue;
                }
                List<MapWorldAssetPlacement> focus = cellPlacements.Where(item =>
                    Inside(item.Position, focusMinimumX, focusMaximumX,
                        focusMinimumY, focusMaximumY)).ToList();
                List<MapWorldAssetPlacement> overscan = cellPlacements.Where(item =>
                    !Inside(item.Position, focusMinimumX, focusMaximumX,
                        focusMinimumY, focusMaximumY)).ToList();
                if (focus.Count > 0) focusBuckets.Add(focus);
                if (overscan.Count > 0) overscanBuckets.Add(overscan);
            }
            bool focusTruncated = focused && AppendFair(result, focusBuckets, limit);
            int focusCount = result.Count;
            bool overscanTruncated = AppendFair(result, overscanBuckets,
                Math.Max(0, limit - result.Count));
            return View(scene, result, focusTruncated || overscanTruncated,
                focusCount, focusTruncated);
        }

        private static bool AppendFair(List<MapWorldAssetPlacement> result,
            IList<List<MapWorldAssetPlacement>> rawBuckets, int maximum)
        {
            List<List<MapWorldAssetPlacement>> buckets = (rawBuckets ??
                new List<List<MapWorldAssetPlacement>>()).Where(bucket =>
                    bucket != null && bucket.Count > 0).ToList();
            int total = buckets.Sum(bucket => bucket.Count);
            int initialCount = result.Count;
            if (maximum <= 0) return total > 0;
            if (total <= maximum)
            {
                foreach (List<MapWorldAssetPlacement> bucket in buckets)
                    result.AddRange(bucket);
                return false;
            }
            int direct = Math.Max(1, maximum / Math.Max(1, buckets.Count));
            List<List<MapWorldAssetPlacement>> remaining =
                new List<List<MapWorldAssetPlacement>>();
            foreach (List<MapWorldAssetPlacement> bucket in buckets)
            {
                List<MapWorldAssetPlacement> selected = SamplePrioritized(bucket,
                    Math.Min(direct, bucket.Count)).ToList();
                result.AddRange(selected);
                HashSet<MapWorldAssetPlacement> emitted =
                    new HashSet<MapWorldAssetPlacement>(selected);
                remaining.Add(bucket.Where(item => !emitted.Contains(item))
                    .OrderBy(PlacementPriority).ThenBy(FamilyPlacementPriority)
                    .ThenByDescending(PlacementFootprint).ThenBy(item =>
                        item.StableId, StringComparer.Ordinal).ToList());
            }
            for (int round = 0; result.Count - initialCount < maximum; round++)
            {
                bool emitted = false;
                foreach (List<MapWorldAssetPlacement> bucket in remaining)
                {
                    if (round >= bucket.Count) continue;
                    result.Add(bucket[round]); emitted = true;
                    if (result.Count - initialCount >= maximum) break;
                }
                if (!emitted) break;
            }
            return true;
        }

        private static IEnumerable<MapWorldAssetPlacement> SamplePrioritized(
            IList<MapWorldAssetPlacement> values, int maximum)
        {
            if (values == null || values.Count == 0 || maximum <= 0) yield break;
            if (values.Count <= maximum)
            {
                foreach (MapWorldAssetPlacement value in values) yield return value;
                yield break;
            }
            List<IGrouping<string, MapWorldAssetPlacement>> groups = values
                .GroupBy(value => value.Family ?? "structures",
                    StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => FamilyPriority(group.Key)).ToList();
            HashSet<string> emitted = new HashSet<string>(StringComparer.Ordinal);
            List<IGrouping<string, MapWorldAssetPlacement>> reservedGroups =
                groups.Take(maximum).ToList();
            int reserved = reservedGroups.Count;
            foreach (IGrouping<string, MapWorldAssetPlacement> group in
                reservedGroups)
            {
                MapWorldAssetPlacement candidate = group.OrderBy(PlacementPriority)
                    .ThenByDescending(PlacementFootprint)
                    .ThenBy(value => value.StableId, StringComparer.Ordinal)
                    .First();
                if (emitted.Add(candidate.StableId)) yield return candidate;
            }
            int remaining = maximum - reserved;
            if (remaining <= 0) yield break;
            List<MapWorldAssetPlacement> ordered = values
                .Where(value => !emitted.Contains(value.StableId))
                .OrderBy(PlacementPriority).ThenBy(FamilyPlacementPriority)
                .ThenByDescending(PlacementFootprint)
                .ThenBy(value => value.StableId, StringComparer.Ordinal).ToList();
            if (ordered.Count <= remaining)
            {
                foreach (MapWorldAssetPlacement value in ordered) yield return value;
                yield break;
            }
            double stride = (double)ordered.Count / remaining;
            for (int index = 0; index < remaining; index++)
                yield return ordered[Math.Min(ordered.Count - 1,
                    (int)Math.Floor(index * stride))];
        }

        private static void DecodeTemplate(string gameRoot,
            WorldAssetCatalog catalog, CompiledTerrainTileSource tile,
            string path, MapWorldAssetScene scene, ISet<string> used,
            IDictionary<string, BlueprintFootprint> blueprintCache,
            CancellationToken cancellation, Dictionary<string, object> parsed,
            OfflinePrefabBounds bounds)
        {
            Dictionary<string, object> root = ReadJson(path, parsed);
            Dictionary<string, object> entities = WorldAssetCatalog.Object(root,
                "entities");
            Transform identity = Transform.Identity;
            var omitted = TileOmissions(tile, entities, cancellation);
            AddEffects(catalog, scene, tile, entities, identity, "root", null, used);
            AddObjects(catalog, scene, tile, path, "root", "assets", "ASSET",
                entities, identity, used, blueprintCache, omitted: omitted);
            AddObjects(catalog, scene, tile, path, "root", "kinematics", "KINEMATIC",
                entities, identity, used, blueprintCache);
            AddObjects(catalog, scene, tile, path, "root", "decals", "DECAL",
                entities, identity, used, blueprintCache);
            AddObjects(catalog, scene, tile, path, "root", "blueprints", "BLUEPRINT",
                entities, identity, used, blueprintCache);
            HashSet<string> stack = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            List<Dictionary<string, object>> prefabs = WorldAssetCatalog.Objects(
                entities, "prefabs");
            for (int prefabIndex = 0; prefabIndex < prefabs.Count; prefabIndex++)
            {
                if (omitted.Contains(prefabs[prefabIndex])) continue;
                ExpandPrefab(gameRoot, catalog, scene, tile,
                    prefabs[prefabIndex], identity, "prefab:" +
                    prefabIndex.ToString(CultureInfo.InvariantCulture), 0, null,
                    stack, used, blueprintCache, cancellation, bounds);
            }
            // Do not decode terrain clutter grids. They are dense decorative
            // environment scatter rather than authored world objects, and
            // omitting them here removes them from summaries, caches, viewport
            // responses, and every browser quality level.
        }

        private static void ExpandPrefab(string gameRoot,
            WorldAssetCatalog catalog, MapWorldAssetScene scene,
            CompiledTerrainTileSource tile, Dictionary<string, object> prefab,
            Transform parent, string instancePath, int depth,
            MapVector3 rootAnchor, ISet<string> stack,
            ISet<string> used, IDictionary<string, BlueprintFootprint> blueprintCache,
            CancellationToken cancellation, OfflinePrefabBounds bounds, string[] inherited = null)
        {
            cancellation.ThrowIfCancellationRequested();
            if (WorldAssetCatalog.Boolean(prefab, "exclude", false)) return;
            var conditions = OfflineTileState.Conditions(prefab, inherited);
            if (depth >= MaximumPrefabDepth)
                throw new InvalidDataException("Prefab nesting exceeds eight levels.");
            Transform transform = parent.Combine(ReadTransform(prefab));
            string token = WorldAssetCatalog.Text(prefab, "path");
            string resource = catalog.ResolveToken(token);
            string sidecar = String.IsNullOrWhiteSpace(resource) ? String.Empty :
                Path.ChangeExtension(resource, ".prefabson");
            if (String.IsNullOrWhiteSpace(sidecar) || !File.Exists(sidecar))
                throw new FileNotFoundException("Prefab sidecar is missing.", token);
            if (!stack.Add(sidecar))
                throw new InvalidDataException("Recursive prefab cycle detected.");
            try
            {
                // All nested members sample the transformed bounds of the
                // outer prefab, even if they occupy different tile sections.
                MapVector3 elevationAnchor = rootAnchor ?? PrefabAnchor(
                    bounds.Lookup(resource, scene.Warnings), transform.Position,
                    transform.Rotation, transform.Scale, tile.Width, tile.Height);
                Dictionary<string, object> root = ReadJson(sidecar);
                Dictionary<string, object> entities = WorldAssetCatalog.Object(root,
                    "entities");
                AddEffects(catalog, scene, tile, entities, transform, instancePath, elevationAnchor, used, conditions);
                AddObjects(catalog, scene, tile, sidecar, instancePath,
                    "assets", "ASSET",
                    entities, transform, used, blueprintCache, elevationAnchor,
                    depth + 1, conditions);
                AddObjects(catalog, scene, tile, sidecar, instancePath,
                    "kinematics", "KINEMATIC",
                    entities, transform, used, blueprintCache, elevationAnchor,
                    depth + 1, conditions);
                AddObjects(catalog, scene, tile, sidecar, instancePath,
                    "decals", "DECAL",
                    entities, transform, used, blueprintCache, elevationAnchor,
                    depth + 1, conditions);
                AddObjects(catalog, scene, tile, sidecar, instancePath,
                    "blueprints", "BLUEPRINT",
                    entities, transform, used, blueprintCache, elevationAnchor,
                    depth + 1, conditions);
                List<Dictionary<string, object>> children =
                    WorldAssetCatalog.Objects(entities, "prefabs");
                for (int childIndex = 0; childIndex < children.Count; childIndex++)
                    ExpandPrefab(gameRoot, catalog, scene, tile,
                        children[childIndex], transform, instancePath + "/prefab:" +
                        childIndex.ToString(CultureInfo.InvariantCulture),
                        depth + 1, elevationAnchor, stack, used, blueprintCache,
                        cancellation, bounds, conditions);
            }
            finally { stack.Remove(sidecar); }
        }

        private static void AddEffects(WorldAssetCatalog catalog, MapWorldAssetScene scene,
            CompiledTerrainTileSource tile, Dictionary<string, object> entities,
            Transform parent, string path, MapVector3 anchor, ISet<string> used, string[] inherited = null)
        {
            int index = 0;
            foreach (var raw in WorldAssetCatalog.Objects(entities, "nodes"))
            {
                index++;
                if (WorldAssetCatalog.Boolean(raw, "exclude", false)) continue;
                var node = WorldMapEffectScene.ReadNode(raw);
                if (node == null)
                {
                    if (scene.ReadInteriorRooms) AddRoom(scene, tile, raw, parent, inherited);
                    continue;
                }
                var t = parent.Combine(ReadTransform(raw));
                if (!Finite(t.Position) || !Finite(t.Scale)) continue;
                int x = Math.Max(0, Math.Min(tile.Width - 1, (int)Math.Floor(t.Position.X / CellSize)));
                int y = Math.Max(0, Math.Min(tile.Height - 1, (int)Math.Floor(t.Position.Y / CellSize)));
                node.Local = new MapWorldAssetTemplatePlacement {
                    Conditions = OfflineTileState.Conditions(raw, inherited),
                    SourceId = path + ":effect:" + WorldAssetCatalog.Text(raw, "guid") + ":" + index,
                    Uuid = "", SourceKind = node.Fire ? "FIRE" : "EFFECT", Name = node.Effect,
                    Position = new MapVector3 { X = t.Position.X - x * CellSize, Y = t.Position.Y - y * CellSize, Z = t.Position.Z },
                    ElevationAnchor = anchor == null ? null : new MapVector3 { X = anchor.X - x * CellSize, Y = anchor.Y - y * CellSize, Z = anchor.Z },
                    Rotation = t.Rotation, Scale = t.Scale
                };
                var cell = Template(scene, tile.Uuid, x, y);
                if (cell.Effects == null) cell.Effects = new List<MapEffectNode>();
                cell.Effects.Add(node);
                AddEffectDecals(catalog, scene, cell, node, used);
            }
        }

        private static void AddObjects(WorldAssetCatalog catalog,
            MapWorldAssetScene scene, CompiledTerrainTileSource tile,
            string source, string instancePath, string list, string kind,
            Dictionary<string, object> entities, Transform parent,
            ISet<string> used, IDictionary<string, BlueprintFootprint> blueprintCache,
            MapVector3 elevationAnchor = null, int prefabDepth = 0, string[] inherited = null,
            ISet<Dictionary<string, object>> omitted = null)
        {
            // In a generated interior, the current saved rigid bodies are the
            // authority. Do not expand abandoned prefab blueprint geometry.
            if (blueprintCache == null && kind == "BLUEPRINT") return;
            int index = 0, extra = 0;
            foreach (Dictionary<string, object> raw in
                WorldAssetCatalog.Objects(entities, list))
            {
                if (WorldAssetCatalog.Boolean(raw, "exclude", false)) continue;
                var conditions = OfflineTileState.Conditions(raw, inherited);
                Transform transform = parent.Combine(ReadTransform(raw));
                if (!Finite(transform.Position) || !Finite(transform.Scale)) continue;
                int offsetX = Math.Max(0, Math.Min(tile.Width - 1,
                    (int)Math.Floor(transform.Position.X / CellSize)));
                int offsetY = Math.Max(0, Math.Min(tile.Height - 1,
                    (int)Math.Floor(transform.Position.Y / CellSize)));
                string uuid = NormalizeUuid(WorldAssetCatalog.Text(raw, "uuid"));
                MapWorldAssetDefinition definition = catalog.Find(uuid);
                if (definition != null && !definition.Visible) continue;
                // Reserve omitted slots as well, keeping all surviving selection IDs stable.
                int sourceIndex = OfflineTileState.Visible(conditions, null) ? index++ : --extra;
                if (omitted != null && omitted.Contains(raw)) continue;
                BlueprintFootprint blueprint = String.Equals(kind, "BLUEPRINT",
                    StringComparison.OrdinalIgnoreCase) ? ReadBlueprintFootprint(
                        raw, catalog, blueprintCache) : null;
                string name = definition == null
                    ? (kind == "BLUEPRINT" ? (blueprint == null ?
                        "Authored Creation" : blueprint.Name) :
                        "Unknown " + kind + " " + Short(uuid)) : definition.Name;
                string family = definition == null
                    ? (kind == "DECAL" ? "roads" : "structures") :
                        definition.Family;
                Dictionary<string, object> colorMap = WorldAssetCatalog.Object(raw,
                    "colorMap");
                string color = WorldAssetCatalog.Text(raw, "color");
                Dictionary<string, string> normalizedColorMap = definition == null ||
                    definition.DefaultColorMap == null ?
                    new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase) :
                    new Dictionary<string, string>(definition.DefaultColorMap,
                        StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, string> pair in colorMap
                    .Where(pair => !String.IsNullOrWhiteSpace(pair.Key))
                    .ToDictionary(pair => pair.Key, pair => NormalizeColor(
                        Convert.ToString(pair.Value, CultureInfo.InvariantCulture)),
                        StringComparer.OrdinalIgnoreCase))
                    normalizedColorMap[pair.Key] = pair.Value;
                MapWorldAssetTemplatePlacement placement =
                    new MapWorldAssetTemplatePlacement
                {
                    Conditions = conditions,
                    Motion = kind == "KINEMATIC" ? ReadMechanism(raw) : null,
                    SourceId = (instancePath ?? "root") + ":" + list + ":" +
                        WorldAssetCatalog.Text(raw, "guid") + ":" +
                        sourceIndex.ToString(CultureInfo.InvariantCulture),
                    Uuid = uuid,
                    DefinitionId = definition == null ? String.Empty :
                        definition.DefinitionId,
                    Name = name,
                    ContextName = PlacementContextName(name, source,
                        prefabDepth),
                    Family = family,
                    SourceKind = definition != null && String.Equals(
                        definition.VisualKind, "LIQUID",
                        StringComparison.OrdinalIgnoreCase) ? "LIQUID" : kind,
                    Source = Relative(source),
                    Position = new MapVector3
                    {
                        X = transform.Position.X - offsetX * CellSize,
                        Y = transform.Position.Y - offsetY * CellSize,
                        Z = transform.Position.Z
                    },
                    ElevationAnchor = elevationAnchor == null ? null :
                        new MapVector3
                        {
                            X = elevationAnchor.X - offsetX * CellSize,
                            Y = elevationAnchor.Y - offsetY * CellSize,
                            Z = elevationAnchor.Z
                        },
                    Rotation = transform.Rotation,
                    Scale = transform.Scale,
                    Color = kind == "DECAL" ? NormalizeDecalColor(color) : NormalizeColor(color),
                    DecalLayer = kind == "DECAL" ? ReadDecalLayer(raw) : 0,
                    ColorMap = normalizedColorMap,
                    VisualOffset = blueprint == null ? new MapVector3() :
                        blueprint.Offset,
                    VisualWidth = blueprint == null ? 0 : blueprint.Width,
                    VisualDepth = blueprint == null ? 0 : blueprint.Depth,
                    VisualHeight = blueprint == null ? 0 : blueprint.Height,
                    VisualShapeCount = blueprint == null ||
                        blueprint.Shapes.Count == 0 ? 0 : blueprint.ShapeCount,
                    VisualExpectedShapeCount = blueprint == null ? 0 :
                        blueprint.ExpectedVisibleShapeCount,
                    VisualPublishedShapeCount = blueprint == null ? 0 :
                        blueprint.Shapes.Count,
                    VisualUnresolvedShapeCount = blueprint == null ? 0 :
                        blueprint.UnresolvedShapeCount,
                    Proxy = definition == null || !definition.MeshSupported,
                    PrefabDepth = prefabDepth
                };
                MapWorldAssetTemplateCell cell = Template(scene, tile.Uuid,
                    offsetX, offsetY);
                cell.Placements.Add(placement);
                scene.TemplatePlacementCount++;
                if (!String.IsNullOrEmpty(uuid)) used.Add(uuid);
                if (definition == null && kind != "BLUEPRINT")
                    scene.MissingDefinitionCount++;
                if (blueprint != null && blueprint.Shapes.Count > 0)
                    AddBlueprintShapes(catalog, scene, tile, source, placement,
                        transform, blueprint, elevationAnchor, prefabDepth, used);
            }
        }

        private static void AddBlueprintShapes(WorldAssetCatalog catalog,
            MapWorldAssetScene scene, CompiledTerrainTileSource tile,
            string source, MapWorldAssetTemplatePlacement wrapper,
            Transform blueprintTransform, BlueprintFootprint blueprint,
            MapVector3 elevationAnchor, int prefabDepth, ISet<string> used)
        {
            int index = 0;
            foreach (BlueprintShape shape in blueprint.Shapes)
            {
                Transform transform = blueprintTransform.Combine(new Transform
                {
                    Position = shape.Position,
                    Rotation = shape.Rotation,
                    Scale = UnitScale()
                });
                int offsetX = Math.Max(0, Math.Min(tile.Width - 1,
                    (int)Math.Floor(transform.Position.X / CellSize)));
                int offsetY = Math.Max(0, Math.Min(tile.Height - 1,
                    (int)Math.Floor(transform.Position.Y / CellSize)));
                MapWorldAssetDefinition definition = catalog.Find(shape.Uuid);
                // Blueprint expansion must obey the same visibility contract as
                // prefab and saved-harvestable expansion. Otherwise invisible
                // quest/editor connectors enter the server's expected chunk
                // count and are then filtered by the browser, making an intact
                // chunk look incomplete forever.
                if (definition != null && !definition.Visible)
                {
                    index++;
                    continue;
                }
                Dictionary<string, string> colors = definition == null ||
                    definition.DefaultColorMap == null ?
                    new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase) :
                    new Dictionary<string, string>(definition.DefaultColorMap,
                        StringComparer.OrdinalIgnoreCase);
                MapWorldAssetTemplatePlacement placement =
                    new MapWorldAssetTemplatePlacement
                {
                    Conditions = wrapper.Conditions,
                    SourceId = wrapper.SourceId + ":shape:" + index.ToString(
                        CultureInfo.InvariantCulture),
                    Uuid = shape.Uuid,
                    DefinitionId = definition == null ? String.Empty :
                        definition.DefinitionId,
                    Name = definition == null ? "Blueprint Shape " +
                        Short(shape.Uuid) : definition.Name,
                    ContextName = wrapper.ContextName,
                    Family = "structures",
                    SourceKind = shape.Kind,
                    Source = Relative(source),
                    Position = new MapVector3
                    {
                        X = transform.Position.X - offsetX * CellSize,
                        Y = transform.Position.Y - offsetY * CellSize,
                        Z = transform.Position.Z
                    },
                    ElevationAnchor = elevationAnchor == null ? null :
                        new MapVector3
                        {
                            X = elevationAnchor.X - offsetX * CellSize,
                            Y = elevationAnchor.Y - offsetY * CellSize,
                            Z = elevationAnchor.Z
                        },
                    Rotation = transform.Rotation,
                    Scale = transform.Scale,
                    Color = shape.Color,
                    ColorMap = colors,
                    VisualWidth = shape.Width,
                    VisualDepth = shape.Depth,
                    VisualHeight = shape.Height,
                    VisualShapeCount = 1,
                    VisualExpectedShapeCount = 1,
                    VisualPublishedShapeCount = 1,
                    VisualUnresolvedShapeCount = definition == null ? 1 : 0,
                    Proxy = definition == null || !definition.MeshSupported,
                    PrefabDepth = prefabDepth
                };
                Template(scene, tile.Uuid, offsetX, offsetY).Placements.Add(
                    placement);
                scene.TemplatePlacementCount++;
                if (definition != null && !String.IsNullOrEmpty(shape.Uuid))
                    used.Add(shape.Uuid);
                index++;
            }
        }

        private static BlueprintFootprint ReadBlueprintFootprint(
            IDictionary<string, object> placement, WorldAssetCatalog catalog,
            IDictionary<string, BlueprintFootprint> cache)
        {
            object raw;
            if (placement == null || !placement.TryGetValue("resource", out raw) ||
                raw == null) return BlueprintFallback("Authored Creation");
            Dictionary<string, object> inline = raw as Dictionary<string, object>;
            if (inline != null) return ParseBlueprint(inline,
                "Authored Creation", catalog);
            string token = Convert.ToString(raw, CultureInfo.InvariantCulture);
            string path = catalog.ResolveToken(token);
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return BlueprintFallback(BlueprintName(token));
            BlueprintFootprint cached;
            if (cache.TryGetValue(path, out cached)) return cached;
            try { cached = ParseBlueprint(ReadJson(path), BlueprintName(path),
                catalog); }
            catch { cached = BlueprintFallback(BlueprintName(path)); }
            cache[path] = cached;
            return cached;
        }

        private static BlueprintFootprint ParseBlueprint(
            IDictionary<string, object> blueprint, string name,
            WorldAssetCatalog catalog)
        {
            List<BlueprintShape> resultShapeBuffer = new List<BlueprintShape>();
            double minX = Double.MaxValue, minY = Double.MaxValue,
                minZ = Double.MaxValue, maxX = Double.MinValue,
                maxY = Double.MinValue, maxZ = Double.MinValue;
            int count = 0;
            int expectedVisible = 0, unresolved = 0, nonVisual = 0;
            foreach (Dictionary<string, object> body in
                WorldAssetCatalog.Objects(blueprint, "bodies"))
            foreach (Dictionary<string, object> child in
                WorldAssetCatalog.Objects(body, "childs"))
            {
                Dictionary<string, object> position = WorldAssetCatalog.Object(
                    child, "pos");
                Dictionary<string, object> bounds = WorldAssetCatalog.Object(
                    child, "bounds");
                double x = BlueprintNumber(position, "x", 0),
                    y = BlueprintNumber(position, "y", 0),
                    z = BlueprintNumber(position, "z", 0);
                double width = Math.Max(1, BlueprintNumber(bounds, "x", 1)),
                    depth = Math.Max(1, BlueprintNumber(bounds, "y", 1)),
                    height = Math.Max(1, BlueprintNumber(bounds, "z", 1));
                string uuid = NormalizeUuid(WorldAssetCatalog.Text(child,
                    "shapeId"));
                MapWorldAssetDefinition definition = catalog.Find(uuid);
                bool hasStoredBounds = bounds.Count > 0;
                bool block = definition != null && String.Equals(
                    definition.SourceKind, "SHAPE_BLOCK",
                    StringComparison.OrdinalIgnoreCase) || definition == null &&
                    hasStoredBounds;
                bool wedge = definition != null && String.Equals(
                    definition.SourceKind, "SHAPE_WEDGE",
                    StringComparison.OrdinalIgnoreCase);
                int xaxis = (int)BlueprintNumber(child, "xaxis", 1);
                int zaxis = (int)BlueprintNumber(child, "zaxis", 3);
                MapVector3 extent = block ? new MapVector3
                {
                    X = width,
                    Y = depth,
                    Z = height
                } : BlueprintOrientedExtent(
                    definition == null ? 1 : definition.Width / .25,
                    definition == null ? 1 : definition.Height / .25,
                    definition == null ? 1 : definition.Depth / .25,
                    xaxis, zaxis);
                minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                minZ = Math.Min(minZ, z);
                maxX = Math.Max(maxX, x + extent.X);
                maxY = Math.Max(maxY, y + extent.Y);
                maxZ = Math.Max(maxZ, z + extent.Z);
                const double unit = .25;
                MapVector3 center = block ? new MapVector3
                {
                    X = (x + extent.X * .5) * unit,
                    Y = (y + extent.Y * .5) * unit,
                    Z = (z + extent.Z * .5) * unit
                } : BlueprintPartCenter(x, y, z,
                    definition == null ? 1 : definition.Width / unit,
                    definition == null ? 1 : definition.Height / unit,
                    definition == null ? 1 : definition.Depth / unit,
                    xaxis, zaxis);
                bool visible = definition == null || definition.Visible;
                if (!visible) nonVisual++;
                else
                {
                    expectedVisible++;
                    if (definition == null) unresolved++;
                    resultShapeBuffer.Add(new BlueprintShape
                    {
                        Uuid = uuid,
                        Kind = definition == null ? (block ?
                            "BLUEPRINT_UNKNOWN_BLOCK" : "BLUEPRINT_UNKNOWN") :
                            block ? "BLUEPRINT_BLOCK" : wedge ?
                                "BLUEPRINT_WEDGE" : "BLUEPRINT_PART",
                        Color = NormalizeColor(WorldAssetCatalog.Text(child,
                            "color")),
                        Position = center,
                        Rotation = QuaternionFromAxes(xaxis, zaxis),
                        Width = block ? width * unit : 0,
                        Depth = block ? depth * unit : 0,
                        Height = block ? height * unit : 0
                    });
                }
                count++;
            }
            if (count == 0) return BlueprintFallback(name);
            const double blueprintUnit = 0.25;
            BlueprintFootprint result = new BlueprintFootprint
            {
                Name = name,
                Offset = new MapVector3
                {
                    X = (minX + maxX) * .5 * blueprintUnit,
                    Y = (minY + maxY) * .5 * blueprintUnit,
                    Z = (minZ + maxZ) * .5 * blueprintUnit
                },
                Width = Clamp((maxX - minX) * blueprintUnit, .5, 256),
                Depth = Clamp((maxY - minY) * blueprintUnit, .5, 256),
                Height = Clamp((maxZ - minZ) * blueprintUnit, .5, 128),
                ShapeCount = count,
                ExpectedVisibleShapeCount = expectedVisible,
                UnresolvedShapeCount = unresolved,
                NonVisualShapeCount = nonVisual
            };
            if (expectedVisible <= MaximumExpandedBlueprintShapes)
                result.Shapes.AddRange(resultShapeBuffer);
            return result;
        }

        internal static MapVector3 BlueprintOrientedExtent(double sizeX,
            double sizeY, double sizeZ, int xaxis, int zaxis)
        {
            MapVector3 x = AxisVector(xaxis, 1);
            MapVector3 z = AxisVector(zaxis, 3);
            MapVector3 y = new MapVector3
            {
                X = z.Y * x.Z - z.Z * x.Y,
                Y = z.Z * x.X - z.X * x.Z,
                Z = z.X * x.Y - z.Y * x.X
            };
            if (Math.Abs(y.X) + Math.Abs(y.Y) + Math.Abs(y.Z) < .5)
                y = AxisVector(2, 2);
            sizeX = Math.Max(1, Math.Abs(sizeX));
            sizeY = Math.Max(1, Math.Abs(sizeY));
            sizeZ = Math.Max(1, Math.Abs(sizeZ));
            return new MapVector3
            {
                X = Math.Abs(x.X) * sizeX + Math.Abs(y.X) * sizeY +
                    Math.Abs(z.X) * sizeZ,
                Y = Math.Abs(x.Y) * sizeX + Math.Abs(y.Y) * sizeY +
                    Math.Abs(z.Y) * sizeZ,
                Z = Math.Abs(x.Z) * sizeX + Math.Abs(y.Z) * sizeY +
                    Math.Abs(z.Z) * sizeZ
            };
        }

        internal static MapVector3 BlueprintPartCenter(double x, double y,
            double z, double sizeX, double sizeY, double sizeZ, int xaxis,
            int zaxis)
        {
            MapVector3 extent = BlueprintOrientedExtent(sizeX, sizeY, sizeZ,
                xaxis, zaxis);
            const double unit = .25;
            return new MapVector3
            {
                X = (x + extent.X * .5) * unit,
                Y = (y + extent.Y * .5) * unit,
                Z = (z + extent.Z * .5) * unit
            };
        }

        private static BlueprintFootprint BlueprintFallback(string name)
        {
            return new BlueprintFootprint
            {
                Name = String.IsNullOrWhiteSpace(name) ? "Authored Creation" : name,
                Offset = new MapVector3(), Width = 2.5, Depth = 2.5,
                Height = 2, ShapeCount = 0, ExpectedVisibleShapeCount = 0,
                UnresolvedShapeCount = 0, NonVisualShapeCount = 0
            };
        }

        private static string BlueprintName(string value)
        {
            string result;
            try { result = Path.GetFileNameWithoutExtension(value); }
            catch { result = "Authored Creation"; }
            result = (result ?? "Authored Creation").Replace('_', ' ').Trim();
            return String.IsNullOrWhiteSpace(result) ? "Authored Creation" :
                CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                    result.ToLowerInvariant());
        }

        private static double BlueprintNumber(IDictionary<string, object> source,
            string key, double fallback)
        {
            object raw;
            if (source == null || !source.TryGetValue(key, out raw) || raw == null)
                return fallback;
            double value;
            return Double.TryParse(Convert.ToString(raw,
                CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) &&
                WorldMapUtilities.IsFinite(value) ? value : fallback;
        }

        private static MapQuaternion QuaternionFromAxes(int xaxis, int zaxis)
        {
            MapVector3 x = AxisVector(xaxis, 1);
            MapVector3 z = AxisVector(zaxis, 3);
            MapVector3 y = new MapVector3
            {
                X = z.Y * x.Z - z.Z * x.Y,
                Y = z.Z * x.X - z.X * x.Z,
                Z = z.X * x.Y - z.Y * x.X
            };
            double m00 = x.X, m01 = y.X, m02 = z.X;
            double m10 = x.Y, m11 = y.Y, m12 = z.Y;
            double m20 = x.Z, m21 = y.Z, m22 = z.Z;
            double trace = m00 + m11 + m22;
            MapQuaternion q = new MapQuaternion();
            if (trace > 0)
            {
                double s = Math.Sqrt(trace + 1.0) * 2;
                q.W = .25 * s; q.X = (m21 - m12) / s;
                q.Y = (m02 - m20) / s; q.Z = (m10 - m01) / s;
            }
            else if (m00 > m11 && m00 > m22)
            {
                double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2;
                q.W = (m21 - m12) / s; q.X = .25 * s;
                q.Y = (m01 + m10) / s; q.Z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2;
                q.W = (m02 - m20) / s; q.X = (m01 + m10) / s;
                q.Y = .25 * s; q.Z = (m12 + m21) / s;
            }
            else
            {
                double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2;
                q.W = (m10 - m01) / s; q.X = (m02 + m20) / s;
                q.Y = (m12 + m21) / s; q.Z = .25 * s;
            }
            return Normalize(q);
        }

        private static MapVector3 AxisVector(int axis, int fallback)
        {
            int value = axis == 0 ? fallback : axis;
            double sign = value < 0 ? -1 : 1;
            int field = Math.Abs(value);
            return new MapVector3
            {
                X = field == 1 ? sign : 0,
                Y = field == 2 ? sign : 0,
                Z = field == 3 ? sign : 0
            };
        }

        private static void DecodeClutter(WorldAssetCatalog catalog,
            MapWorldAssetScene scene, CompiledTerrainTileSource tile,
            Dictionary<string, object> root, ISet<string> used)
        {
            Dictionary<string, object> terrain = WorldAssetCatalog.Object(root,
                "terrain");
            Dictionary<string, object> clutter = WorldAssetCatalog.Object(terrain,
                "clutter");
            object rawCells;
            if (!clutter.TryGetValue("cells", out rawCells) || rawCells == null)
                return;
            IEnumerable values = rawCells as IEnumerable;
            if (values == null || rawCells is string) return;
            List<string> cells = values.Cast<object>().Select(value =>
                Convert.ToString(value, CultureInfo.InvariantCulture)).ToList();
            int expected = tile.Width * tile.Height;
            if (cells.Count != expected)
                throw new InvalidDataException("Clutter cell count does not match tile size.");
            for (int index = 0; index < cells.Count; index++)
            {
                string encoded = PadBase64(cells[index]);
                byte[] compressed = Convert.FromBase64String(encoded);
                byte[] decoded = LuaStorage.DecompressLz4Block(compressed);
                if (decoded.Length != 128 * 128)
                    throw new InvalidDataException(
                        "A clutter grid did not decode to exactly 128×128 indexes.");
                MapWorldAssetTemplateCell cell = Template(scene, tile.Uuid,
                    index % tile.Width, index / tile.Width);
                cell.Clutter = Convert.ToBase64String(compressed);
                for (int sample = 0; sample < decoded.Length; sample++)
                {
                    int clutterIndex = decoded[sample];
                    if (clutterIndex == 255) continue;
                    if (clutterIndex < 0 ||
                        clutterIndex >= catalog.ClutterDefinitions.Count)
                        throw new InvalidDataException(
                            "A clutter grid references an unknown installed clutter index.");
                    MapWorldAssetDefinition definition =
                        catalog.ClutterDefinitions[clutterIndex];
                    if (!definition.Visible) continue;
                    string uuid = definition.Uuid;
                    if (!String.IsNullOrEmpty(uuid)) used.Add(uuid);
                    int count;
                    cell.ClutterCounts.TryGetValue(uuid, out count);
                    cell.ClutterCounts[uuid] = count + 1;
                }
                scene.ClutterCellCount++;
            }
        }

        private static IEnumerable<MapWorldAssetPlacement> QueryClutter(
            MapWorldAssetScene scene, MapTerrainCell cell,
            MapWorldAssetTemplateCell template, MapBaseSnapshot snapshot,
            IDictionary<string, MapTerrainSurfaceProfile> profiles,
            double minX, double maxX, double minY, double maxY, int maximum)
        {
            if (maximum <= 0) yield break;
            var terrain = new TerrainIndex(snapshot);
            byte[] compressed = Convert.FromBase64String(PadBase64(template.Clutter));
            byte[] decoded = LuaStorage.DecompressLz4Block(compressed);
            if (decoded.Length != 16384) yield break;
            int nonEmpty = decoded.Count(value => value != 255 &&
                scene.ClutterDefinitionIds != null &&
                value < scene.ClutterDefinitionIds.Count &&
                !String.IsNullOrWhiteSpace(scene.ClutterDefinitionIds[value]));
            int stride = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(
                Math.Max(1.0, (double)nonEmpty / Math.Max(1, maximum)))));
            int emitted = 0;
            for (int y = 0; y < 128 && emitted < maximum; y += stride)
            {
                for (int x = 0; x < 128 && emitted < maximum; x += stride)
                {
                    int index = decoded[y * 128 + x];
                    if (index == 255) continue;
                    string definitionId = scene.ClutterDefinitionIds != null &&
                        index < scene.ClutterDefinitionIds.Count ?
                        scene.ClutterDefinitionIds[index] : String.Empty;
                    if (String.IsNullOrWhiteSpace(definitionId)) continue;
                    string uuid = scene.ClutterUuids != null &&
                        index < scene.ClutterUuids.Count ?
                        scene.ClutterUuids[index] : String.Empty;
                    string name = scene.ClutterNames != null &&
                        index < scene.ClutterNames.Count ?
                        scene.ClutterNames[index] : "Ground Detail";
                    double localX = (x + .5) * .5;
                    double localY = (y + .5) * .5;
                    double rx, ry;
                    RotateLocal(localX, localY, cell.Rotation, out rx, out ry);
                    double worldX = cell.X * CellSize + rx;
                    double worldY = cell.Y * CellSize + ry;
                    if (worldX < minX || worldX > maxX || worldY < minY ||
                        worldY > maxY) continue;
                    yield return new MapWorldAssetPlacement
                    {
                        StableId = "world-asset:clutter:" + cell.X + ":" +
                            cell.Y + ":" + x + ":" + y,
                        Uuid = uuid,
                        DefinitionId = definitionId,
                        Name = String.IsNullOrWhiteSpace(name) ?
                            "Ground Detail" : name,
                        Family = "ground",
                        SourceKind = "CLUTTER",
                        Source = "INSTALLED TILE CLUTTER GRID",
                        Position = new MapVector3
                        {
                            X = worldX, Y = worldY,
                            Z = HeightAt(cell, profiles, worldX, worldY, terrain)
                        },
                        Rotation = IdentityRotation(), Scale = UnitScale(),
                        CellX = cell.X, CellY = cell.Y,
                        Proxy = true, Color = String.Empty
                    };
                    emitted++;
                }
            }
        }

        internal static Func<MapTerrainCell, MapWorldAssetTemplatePlacement, MapWorldAssetPlacement> DiscoveryResolver(MapBaseSnapshot snapshot)
        {
            var heights = TerrainElevation.For(snapshot.TerrainCells);
            var flatteners = IndexFlattenVolumes(snapshot.TerrainBasemap == null ? null : snapshot.TerrainBasemap.FlattenVolumes);
            return (cell, local) => Place(cell, local, heights, flatteners);
        }

        private static MapWorldAssetPlacement Place(MapTerrainCell cell,
            MapWorldAssetTemplatePlacement local, TerrainElevation heights,
            IDictionary<string, List<MapTerrainFlattenVolume>> flatteners)
        {
            int rotation = cell.ProjectedKey == null ? cell.Rotation : 0;
            double rx, ry;
            RotateLocal(local.Position.X, local.Position.Y, rotation,
                out rx, out ry);
            double worldX = cell.X * CellSize + rx;
            double worldY = cell.Y * CellSize + ry;
            double anchorX = worldX, anchorY = worldY;
            if (local.ElevationAnchor != null)
            {
                double arx, ary;
                RotateLocal(local.ElevationAnchor.X, local.ElevationAnchor.Y,
                    rotation, out arx, out ary);
                anchorX = cell.X * CellSize + arx;
                anchorY = cell.Y * CellSize + ary;
            }
            MapQuaternion tileRotation = RotationZ(rotation * Math.PI / 2.0);
            MapQuaternion worldRotation = Multiply(tileRotation, local.Rotation);
            bool lakeWater = String.Equals(local.Uuid, WaterAssetUuid,
                    StringComparison.OrdinalIgnoreCase) &&
                TerrainType(cell.Flags) == 8;
            double worldZ;
            if (lakeWater)
            {
                // terrain_overworld.lua fixes lake water to the same horizontal
                // quaternion and deliberately omits the cell elevation term.
                worldRotation = Normalize(new MapQuaternion
                    { X = Math.Sqrt(.5), W = Math.Sqrt(.5) });
                worldZ = CliffHeight(cell) + local.Position.Z;
            }
            else
                worldZ = MacroHeightAt(cell, anchorX, anchorY, flatteners, heights) +
                    local.Position.Z;
            MapVector3 visualOffset = local.VisualOffset == null ?
                new MapVector3() : new MapVector3
                {
                    X = local.VisualOffset.X,
                    Y = local.VisualOffset.Y,
                    Z = local.VisualOffset.Z
                };
            if (LiquidAssetUuids.Contains(local.Uuid))
            {
                // Liquid meshes are authored X/Z surfaces with local Y volume
                // thickness. Only that scaled Y axis contributes to the world
                // surface height; rotating the complete scale vector lets yaw
                // incorrectly mix pond width into elevation.
                MapVector3 thickness = Rotate(worldRotation, new MapVector3
                {
                    X = 0, Y = local.Scale.Y, Z = 0
                });
                double surfaceOffset = Math.Abs(thickness.Z) * .5;
                if (GridAlignedLiquidUuids.Contains(local.Uuid))
                    worldZ = WaterGridOffset(worldZ, surfaceOffset);
                visualOffset.Z += surfaceOffset;
            }
            return new MapWorldAssetPlacement
            {
                StableId = "world-asset:tile:" + cell.X + ":" + cell.Y + ":" +
                    local.SourceId,
                Uuid = local.Uuid,
                DefinitionId = local.DefinitionId,
                Name = local.Name,
                ContextName = local.ContextName,
                Family = local.Family,
                SourceKind = local.SourceKind,
                Source = local.Source,
                Position = new MapVector3
                {
                    X = worldX, Y = worldY,
                    Z = worldZ
                },
                Rotation = worldRotation,
                Scale = local.Scale,
                CellX = cell.X, CellY = cell.Y,
                Color = local.Color,
                DecalLayer = local.DecalLayer,
                ColorMap = local.ColorMap == null ?
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) :
                    new Dictionary<string, string>(local.ColorMap,
                        StringComparer.OrdinalIgnoreCase),
                VisualOffset = visualOffset,
                VisualWidth = local.VisualWidth,
                VisualDepth = local.VisualDepth,
                VisualHeight = local.VisualHeight,
                VisualShapeCount = local.VisualShapeCount,
                VisualExpectedShapeCount = local.VisualExpectedShapeCount,
                VisualPublishedShapeCount = local.VisualPublishedShapeCount,
                VisualUnresolvedShapeCount = local.VisualUnresolvedShapeCount,
                Proxy = local.Proxy
            };
        }

        private static double HeightAt(MapTerrainCell cell,
            IDictionary<string, MapTerrainSurfaceProfile> profiles,
            double worldX, double worldY, TerrainIndex terrain)
        {
            double fx = Clamp(worldX / CellSize - cell.X, 0, 1);
            double fy = Clamp(worldY / CellSize - cell.Y, 0, 1);
            double height = MacroHeightAt(cell, worldX, worldY, terrain.Flatteners, terrain.Elevation);
            MapTerrainSurfaceProfile profile;
            if (!String.IsNullOrWhiteSpace(cell.SurfaceChunkRef) &&
                profiles.TryGetValue(cell.SurfaceChunkRef, out profile) &&
                profile.Resolution >= 2 && profile.DetailHeights != null &&
                profile.DetailHeights.Count == profile.Resolution * profile.Resolution)
            {
                double px, py;
                InverseRotate(fx, fy, cell.Rotation, out px, out py);
                double sx = Clamp(px, 0, 1) * (profile.Resolution - 1);
                double sy = Clamp(py, 0, 1) * (profile.Resolution - 1);
                int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy);
                int x1 = Math.Min(profile.Resolution - 1, x0 + 1);
                int y1 = Math.Min(profile.Resolution - 1, y0 + 1);
                double tx = sx - x0, ty = sy - y0;
                height += Mix(Mix(profile.DetailHeights[y0 * profile.Resolution + x0],
                    profile.DetailHeights[y0 * profile.Resolution + x1], tx),
                    Mix(profile.DetailHeights[y1 * profile.Resolution + x0],
                    profile.DetailHeights[y1 * profile.Resolution + x1], tx), ty);
            }
            return height;
        }

        private static double MacroHeightAt(MapTerrainCell cell,
            double worldX, double worldY,
            IDictionary<string, List<MapTerrainFlattenVolume>> flatteners, TerrainElevation heights)
        {
            cell = heights.CellAt((int)Math.Floor(worldX / CellSize), (int)Math.Floor(worldY / CellSize), cell);
            double fx = Clamp(worldX / CellSize - cell.X, 0, 1);
            double fy = Clamp(worldY / CellSize - cell.Y, 0, 1);
            double elevation = heights.At(cell, fx, fy);
            elevation = ApplyFlattening(cell, worldX, worldY, elevation,
                flatteners);
            return elevation + Math.Min(Math.Min(
                cell.SouthWest.CliffLevel, cell.SouthEast.CliffLevel), Math.Min(
                cell.NorthWest.CliffLevel, cell.NorthEast.CliffLevel)) * 8.0;
        }

        private static Dictionary<string, List<MapTerrainFlattenVolume>>
            IndexFlattenVolumes(IEnumerable<MapTerrainFlattenVolume> source)
        {
            Dictionary<string, List<MapTerrainFlattenVolume>> result =
                new Dictionary<string, List<MapTerrainFlattenVolume>>(
                    StringComparer.Ordinal);
            foreach (MapTerrainFlattenVolume volume in source ??
                Enumerable.Empty<MapTerrainFlattenVolume>())
            {
                if (volume == null || volume.Radius <= 0) continue;
                if (volume.LocalCellOnly)
                {
                    string localKey = CellKey(volume.CellX, volume.CellY);
                    List<MapTerrainFlattenVolume> localBucket;
                    if (!result.TryGetValue(localKey, out localBucket))
                    {
                        localBucket = new List<MapTerrainFlattenVolume>();
                        result.Add(localKey, localBucket);
                    }
                    localBucket.Add(volume);
                    continue;
                }
                double reach = volume.Radius * 2.0;
                // The installed sampler gathers FLATTEN nodes only from
                // this cell and the eight surrounding cells.
                int minimumX = Math.Max(volume.CellX - 1, (int)Math.Floor((volume.CenterX - reach) / CellSize));
                int maximumX = Math.Min(volume.CellX + 1, (int)Math.Floor((volume.CenterX + reach) / CellSize));
                int minimumY = Math.Max(volume.CellY - 1, (int)Math.Floor((volume.CenterY - reach) / CellSize));
                int maximumY = Math.Min(volume.CellY + 1, (int)Math.Floor((volume.CenterY + reach) / CellSize));
                for (int y = minimumY; y <= maximumY; y++)
                for (int x = minimumX; x <= maximumX; x++)
                {
                    string key = CellKey(x, y);
                    List<MapTerrainFlattenVolume> bucket;
                    if (!result.TryGetValue(key, out bucket))
                    {
                        bucket = new List<MapTerrainFlattenVolume>();
                        result.Add(key, bucket);
                    }
                    bucket.Add(volume);
                }
            }
            return result;
        }

        private static double ApplyFlattening(MapTerrainCell cell,
            double worldX, double worldY, double elevation,
            IDictionary<string, List<MapTerrainFlattenVolume>> flatteners)
        {
            List<MapTerrainFlattenVolume> candidates;
            if (flatteners == null || !flatteners.TryGetValue(
                CellKey(cell.X, cell.Y), out candidates)) return elevation;
            double strongest = 0, target = elevation;
            foreach (MapTerrainFlattenVolume volume in candidates)
            {
                double dx = worldX - volume.CenterX;
                double dy = worldY - volume.CenterY;
                double normalized = Math.Sqrt(dx * dx + dy * dy) /
                    volume.Radius;
                if (normalized >= 2.0) continue;
                double amount = Clamp((normalized - 2.0) / -1.0, 0, 1);
                double blend = amount * amount * (3.0 - 2.0 * amount);
                if (blend <= strongest) continue;
                strongest = blend;
                target = volume.TargetElevation;
            }
            return elevation + (target - elevation) * strongest;
        }

        private static double CliffHeight(MapTerrainCell cell)
        {
            return Math.Min(Math.Min(cell.SouthWest.CliffLevel,
                cell.SouthEast.CliffLevel), Math.Min(cell.NorthWest.CliffLevel,
                cell.NorthEast.CliffLevel)) * 8.0;
        }

        private static int TerrainType(int flags)
        {
            return (flags & 0xf000) >> 12;
        }

        private static double WaterGridOffset(double centerHeight,
            double surfaceOffset)
        {
            double level = centerHeight + surfaceOffset;
            double quarter = Math.Round(level * 4.0) / 4.0;
            if (Math.Abs(level - quarter) < .01)
                return quarter - .01 - surfaceOffset;
            return centerHeight;
        }

        private static int PlacementPriority(MapWorldAssetPlacement value)
        {
            if (value == null) return 99;
            if (String.Equals(value.SourceKind, "LIQUID",
                    StringComparison.OrdinalIgnoreCase)) return -1;
            if (String.Equals(value.SourceKind, "KINEMATIC",
                    StringComparison.OrdinalIgnoreCase)) return 0;
            if (String.Equals(value.SourceKind, "BLUEPRINT",
                    StringComparison.OrdinalIgnoreCase)) return 1;
            if (String.Equals(value.Family, "structures",
                    StringComparison.OrdinalIgnoreCase)) return 2;
            if (String.Equals(value.Family, "roads",
                    StringComparison.OrdinalIgnoreCase)) return 3;
            if (String.Equals(value.SourceKind, "HARVESTABLE",
                    StringComparison.OrdinalIgnoreCase)) return 4;
            if (String.Equals(value.Family, "rocks",
                    StringComparison.OrdinalIgnoreCase)) return 5;
            if (String.Equals(value.Family, "vegetation",
                    StringComparison.OrdinalIgnoreCase)) return 6;
            return 7;
        }

        private static int FamilyPlacementPriority(MapWorldAssetPlacement value)
        { return FamilyPriority(value == null ? String.Empty : value.Family); }

        private static int FamilyPriority(string value)
        {
            if (String.Equals(value, "structures", StringComparison.OrdinalIgnoreCase))
                return 0;
            if (String.Equals(value, "roads", StringComparison.OrdinalIgnoreCase))
                return 1;
            if (String.Equals(value, "rocks", StringComparison.OrdinalIgnoreCase))
                return 2;
            if (String.Equals(value, "vegetation", StringComparison.OrdinalIgnoreCase))
                return 3;
            return 4;
        }

        private static double PlacementFootprint(MapWorldAssetPlacement value)
        {
            if (value == null) return 0;
            return Math.Max(1, value.VisualWidth) * Math.Max(1, value.VisualDepth) *
                Math.Max(1, value.VisualHeight);
        }

        private static MapEntity SummaryEntity(Summary value, long revision)
        {
            // The rendered map deliberately includes the eight-cell graphics
            // border. Those authored island/ocean cells live outside the
            // playable-coordinate guard used by CellCenter, but their assets
            // are still visible map content and must retain their real center.
            MapVector3 center = new MapVector3
            {
                X = (value.CellX + 0.5) * CellSize,
                Y = (value.CellY + 0.5) * CellSize,
                Z = 0
            };
            return new MapEntity
            {
                Layer = value.Family,
                StableId = "world-assets:summary:" + value.Family + ":" +
                    value.CellX + ":" + value.CellY,
                SourceRevision = revision,
                Family = value.Family.ToUpperInvariant(),
                Subtype = "CELL SUMMARY",
                Uuid = String.Empty,
                Name = value.Count.ToString("N0", CultureInfo.InvariantCulture) +
                    " " + value.Family.ToUpperInvariant(),
                Position = center,
                Rotation = IdentityRotation(),
                Scale = UnitScale(),
                Bounds = new MapBounds3
                {
                    Minimum = new MapVector3 { X = center.X - 30, Y = center.Y - 30, Z = 0 },
                    Maximum = new MapVector3 { X = center.X + 30, Y = center.Y + 30, Z = 8 }
                },
                WorldId = 1, CellX = value.CellX, CellY = value.CellY,
                Confidence = "AUTHORED CELL SUMMARY",
                Source = "INSTALLED TILE + CURRENT SAVE",
                Lifecycle = "STATIC ENVIRONMENT",
                DetailRef = String.Empty
            };
        }

        private static void AddSummary(IDictionary<string, Summary> values,
            int cellX, int cellY, string family, int count)
        {
            string key = family + ":" + cellX + ":" + cellY;
            Summary value;
            if (!values.TryGetValue(key, out value))
            {
                value = new Summary { CellX = cellX, CellY = cellY, Family = family };
                values[key] = value;
            }
            value.Count += count;
        }

        private static MapWorldAssetTemplateCell Template(MapWorldAssetScene scene,
            string uuid, int offsetX, int offsetY)
        {
            string key = TemplateKey(uuid, offsetX, offsetY);
            MapWorldAssetTemplateCell value;
            if (!scene.Templates.TryGetValue(key, out value))
            {
                value = new MapWorldAssetTemplateCell
                {
                    Key = key, TileUuid = uuid, OffsetX = offsetX,
                    OffsetY = offsetY, Clutter = String.Empty,
                    ClutterCounts = new Dictionary<string, int>(
                        StringComparer.OrdinalIgnoreCase),
                    Placements = new List<MapWorldAssetTemplatePlacement>()
                };
                scene.Templates[key] = value;
            }
            return value;
        }

        private static void AddPersistent(MapWorldAssetScene scene,
            MapWorldAssetPlacement placement)
        {
            string key = CellKey(placement.CellX, placement.CellY);
            List<MapWorldAssetPlacement> values;
            if (!scene.PersistentCells.TryGetValue(key, out values))
            {
                values = new List<MapWorldAssetPlacement>();
                scene.PersistentCells[key] = values;
            }
            values.Add(placement);
        }

        private static Dictionary<string, object> ReadJson(string path,
            Dictionary<string, object> parsed = null)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists || info.Length <= 0 || info.Length > 64L * 1024L * 1024L)
                throw new InvalidDataException("An asset template has an unsafe size.");
            if (parsed != null) return parsed;
            Dictionary<string, object> value = OfflineTemplateJson.Read(
                WorldAssetCatalog.StripComments(File.ReadAllText(path)));
            if (value == null) throw new InvalidDataException("Asset template JSON is malformed.");
            return value;
        }

        private static Transform ReadTransform(Dictionary<string, object> source)
        {
            Dictionary<string, object> raw = WorldAssetCatalog.Object(source,
                "transform");
            double[] position = WorldAssetCatalog.Vector(raw, "position");
            double[] rotation = WorldAssetCatalog.Vector(raw, "rotation");
            double[] scale = WorldAssetCatalog.Vector(raw, "scale");
            return new Transform
            {
                Position = position.Length == 3 ? new MapVector3
                    { X = position[0], Y = position[1], Z = position[2] } :
                    new MapVector3(),
                Rotation = rotation.Length == 3 ? Euler(rotation[0], rotation[1],
                    rotation[2]) : IdentityRotation(),
                Scale = scale.Length == 3 ? new MapVector3
                    { X = scale[0], Y = scale[1], Z = scale[2] } : UnitScale()
            };
        }

        private static MapQuaternion Euler(double x, double y, double z)
        {
            double hx = x * Math.PI / 360.0, hy = y * Math.PI / 360.0,
                hz = z * Math.PI / 360.0;
            double cx = Math.Cos(hx), sx = Math.Sin(hx), cy = Math.Cos(hy),
                sy = Math.Sin(hy), cz = Math.Cos(hz), sz = Math.Sin(hz);
            return Normalize(new MapQuaternion
            {
                X = sx * cy * cz + cx * sy * sz,
                Y = cx * sy * cz - sx * cy * sz,
                Z = cx * cy * sz + sx * sy * cz,
                W = cx * cy * cz - sx * sy * sz
            });
        }

        private static MapQuaternion Multiply(MapQuaternion a, MapQuaternion b)
        {
            return Normalize(new MapQuaternion
            {
                X = a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                Y = a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                Z = a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                W = a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z
            });
        }

        private static MapVector3 Rotate(MapQuaternion q, MapVector3 v)
        {
            MapQuaternion p = new MapQuaternion { X = v.X, Y = v.Y, Z = v.Z, W = 0 };
            MapQuaternion inverse = new MapQuaternion
                { X = -q.X, Y = -q.Y, Z = -q.Z, W = q.W };
            MapQuaternion r = MultiplyRaw(MultiplyRaw(q, p), inverse);
            return new MapVector3 { X = r.X, Y = r.Y, Z = r.Z };
        }

        private static MapQuaternion MultiplyRaw(MapQuaternion a, MapQuaternion b)
        {
            return new MapQuaternion
            {
                X = a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                Y = a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                Z = a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                W = a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z
            };
        }

        private static MapQuaternion Normalize(MapQuaternion value)
        {
            double length = Math.Sqrt(value.X * value.X + value.Y * value.Y +
                value.Z * value.Z + value.W * value.W);
            if (length < 0.000001) return IdentityRotation();
            value.X /= length; value.Y /= length; value.Z /= length; value.W /= length;
            return value;
        }

        private static MapQuaternion RotationZ(double radians)
        {
            return new MapQuaternion { Z = Math.Sin(radians / 2.0),
                W = Math.Cos(radians / 2.0) };
        }

        private static void RotateLocal(double x, double y, int rotation,
            out double rx, out double ry)
        {
            if (rotation == 1) { rx = CellSize - y; ry = x; }
            else if (rotation == 2) { rx = CellSize - x; ry = CellSize - y; }
            else if (rotation == 3) { rx = y; ry = CellSize - x; }
            else { rx = x; ry = y; }
        }

        private static void InverseRotate(double x, double y, int rotation,
            out double rx, out double ry)
        {
            if (rotation == 1) { rx = y; ry = 1 - x; }
            else if (rotation == 2) { rx = 1 - x; ry = 1 - y; }
            else if (rotation == 3) { rx = 1 - y; ry = x; }
            else { rx = x; ry = y; }
        }

        internal static string CellTemplateKey(MapTerrainCell cell)
        { return cell.ProjectedKey ?? TemplateKey(cell.TileUuid, cell.OffsetX, cell.OffsetY); }

        private static string TemplateKey(string uuid, int x, int y)
        { return (uuid ?? String.Empty).ToLowerInvariant() + ":" + x + ":" + y; }
        private static string CellKey(int x, int y)
        { return x.ToString(CultureInfo.InvariantCulture) + ":" +
            y.ToString(CultureInfo.InvariantCulture); }
        private static bool Wanted(ISet<string> values, string value)
        { return values == null || values.Count == 0 || values.Contains(value); }
        private static bool Inside(MapVector3 p, double minX, double maxX,
            double minY, double maxY)
        { return p != null && p.X >= minX && p.X <= maxX &&
            p.Y >= minY && p.Y <= maxY; }
        private static bool Finite(MapVector3 value)
        { return value != null && WorldMapUtilities.IsFinite(value.X) &&
            WorldMapUtilities.IsFinite(value.Y) && WorldMapUtilities.IsFinite(value.Z); }
        private static bool Finite(PositionInfo value)
        { return value != null && WorldMapUtilities.IsFinite(value.X) &&
            WorldMapUtilities.IsFinite(value.Y) && WorldMapUtilities.IsFinite(value.Z); }
        private static bool Finite(QuaternionInfo value)
        { return value != null && WorldMapUtilities.IsFinite(value.X) &&
            WorldMapUtilities.IsFinite(value.Y) &&
            WorldMapUtilities.IsFinite(value.Z) &&
            WorldMapUtilities.IsFinite(value.W); }
        private static MapQuaternion IdentityRotation()
        { return new MapQuaternion { W = 1 }; }
        private static MapVector3 UnitScale()
        { return new MapVector3 { X = 1, Y = 1, Z = 1 }; }
        private static double Mix(double a, double b, double t) { return a + (b - a) * t; }
        private static double Clamp(double value, double min, double max)
        { return Math.Max(min, Math.Min(max, value)); }
        private static string NormalizeUuid(string value)
        { Guid uuid; return Guid.TryParse(value, out uuid) ?
            uuid.ToString("D").ToLowerInvariant() : String.Empty; }
        private static string Short(string value)
        { return String.IsNullOrWhiteSpace(value) ? "OBJECT" : value.Substring(0,
            Math.Min(8, value.Length)); }
        internal static bool IsAuthoredBlueprint(string kind)
        {
            return String.Equals(kind, "BLUEPRINT", StringComparison.OrdinalIgnoreCase) ||
                (kind ?? String.Empty).StartsWith("BLUEPRINT_", StringComparison.OrdinalIgnoreCase);
        }

        private static int ReadDecalLayer(IDictionary<string, object> raw)
        {
            int layer;
            return Int32.TryParse(WorldAssetCatalog.Text(raw, "layer"),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out layer) ? layer : 0;
        }

        internal static string NormalizeDecalColor(string value)
        {
            string text = (value ?? String.Empty).Trim().TrimStart('#');
            return text.Length == 8 && text.All(Uri.IsHexDigit)
                ? "#" + text.ToLowerInvariant() : NormalizeColor(value);
        }

        private static string NormalizeColor(string value)
        {
            string text = (value ?? String.Empty).Trim().TrimStart('#');
            return text.Length >= 6 && text.Take(6).All(Uri.IsHexDigit)
                ? "#" + text.Substring(0, 6).ToLowerInvariant() : String.Empty;
        }
        private static string PlacementContextName(string name, string source,
            int prefabDepth)
        {
            bool contextualComponent = String.Equals(name,
                "Env Building Parking", StringComparison.OrdinalIgnoreCase);
            if ((prefabDepth <= 0 && !contextualComponent) ||
                String.IsNullOrWhiteSpace(source))
                return String.Empty;
            string raw = Path.GetFileNameWithoutExtension(source) ?? String.Empty;
            StringBuilder text = new StringBuilder(raw.Length + 8);
            for (int index = 0; index < raw.Length; index++)
            {
                char current = raw[index];
                if (current == '_' || current == '-')
                {
                    if (text.Length > 0 && text[text.Length - 1] != ' ')
                        text.Append(' ');
                    continue;
                }
                char previous = index > 0 ? raw[index - 1] : '\0';
                if (text.Length > 0 && text[text.Length - 1] != ' ' &&
                    ((Char.IsDigit(current) && !Char.IsDigit(previous)) ||
                     (Char.IsUpper(current) && Char.IsLower(previous))))
                    text.Append(' ');
                text.Append(current);
            }
            string normalized = String.Join(" ", text.ToString().Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return String.IsNullOrWhiteSpace(normalized) ? String.Empty :
                CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                    normalized.ToLowerInvariant());
        }
        private static string Relative(string value)
        { return String.IsNullOrWhiteSpace(value) ? String.Empty :
            Path.GetFileName(value); }
        private static string FamilyFromName(string value)
        {
            string lower = (value ?? String.Empty).ToLowerInvariant();
            if (lower.Contains("tree") || lower.Contains("plant") ||
                lower.Contains("farm")) return "vegetation";
            if (lower.Contains("rock") || lower.Contains("stone") ||
                lower.Contains("amber")) return "rocks";
            return "structures";
        }
        private static string PadBase64(string value)
        {
            string text = value ?? String.Empty;
            int remainder = text.Length % 4;
            return remainder == 0 ? text : text + new string('=', 4 - remainder);
        }
        private static void AddIdentity(ICollection<string> parts, FileInfo info)
        {
            if (!info.Exists) { parts.Add("missing:" + info.FullName); return; }
            parts.Add(info.FullName.ToUpperInvariant() + "|" + info.Length + "|" +
                info.LastWriteTimeUtc.Ticks);
        }
        private static MapWorldAssetViewport View(MapWorldAssetScene scene,
            List<MapWorldAssetPlacement> values, bool truncated,
            int focusCount = 0, bool focusTruncated = false)
        {
            return new MapWorldAssetViewport { Success = true, Error = String.Empty,
                SceneFingerprint = scene.SceneFingerprint, Truncated = truncated,
                Count = values.Count, FocusCount = focusCount,
                FocusTruncated = focusTruncated,
                OverscanCount = Math.Max(0, values.Count - focusCount),
                Placements = values };
        }

        private sealed class Summary
        { internal int CellX; internal int CellY; internal string Family; internal int Count; }

        internal static MapVector3 PrefabAnchor(OfflinePrefabBounds.Record record,
            MapVector3 position, MapQuaternion rotation, MapVector3 scale, int width, int height)
        {
            if (record.Missing) return position;
            if (record.Center != null) return TransformPoint(position, rotation, scale, record.Center);
            // The legacy script uses local (0,0,0) in the root's owning cell.
            return new MapVector3 {
                X = CellSize * Clamp(Math.Floor(position.X / CellSize), 0, width - 1),
                Y = CellSize * Clamp(Math.Floor(position.Y / CellSize), 0, height - 1)
            };
        }

        private static MapVector3 TransformPoint(MapVector3 position, MapQuaternion rotation,
            MapVector3 scale, MapVector3 point)
        {
            MapVector3 rotated = Rotate(rotation, new MapVector3 {
                X = point.X * scale.X,
                Y = point.Y * scale.Y,
                Z = point.Z * scale.Z
            });
            return new MapVector3 {
                X = position.X + rotated.X,
                Y = position.Y + rotated.Y,
                Z = position.Z + rotated.Z
            };
        }

        private sealed class Transform
        {
            internal MapVector3 Position;
            internal MapQuaternion Rotation;
            internal MapVector3 Scale;
            internal static Transform Identity
            {
                get { return new Transform { Position = new MapVector3(),
                    Rotation = IdentityRotation(), Scale = UnitScale() }; }
            }
            internal Transform Combine(Transform child)
            {
                return new Transform
                {
                    Position = TransformPoint(Position, Rotation, Scale, child.Position),
                    Rotation = Multiply(Rotation, child.Rotation),
                    Scale = new MapVector3
                    {
                        X = Scale.X * child.Scale.X,
                        Y = Scale.Y * child.Scale.Y,
                        Z = Scale.Z * child.Scale.Z
                    }
                };
            }
        }
    }
}
