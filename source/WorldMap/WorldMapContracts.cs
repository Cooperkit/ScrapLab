using System;
using System.Collections.Generic;

namespace ScrapLab.WorldMap
{
    internal static class WorldMapContract
    {
        internal const int SchemaVersion = 1;
        internal const int CellSize = 64;
        internal const int OverworldCellMinX = -64;
        internal const int OverworldCellMaxX = 63;
        internal const int OverworldCellMinY = -48;
        internal const int OverworldCellMaxY = 47;
    }

    public sealed class MapVector3
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
    }

    public sealed class MapQuaternion
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double W { get; set; }
    }

    public sealed class MapBounds3
    {
        public MapVector3 Minimum { get; set; }
        public MapVector3 Maximum { get; set; }
    }

    public sealed class MapCellBounds
    {
        public int XMin { get; set; }
        public int XMax { get; set; }
        public int YMin { get; set; }
        public int YMax { get; set; }
    }

    public sealed class MapWorldDefinition
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public long Seed { get; set; }
        public int CellSize { get; set; }
        public int Padding { get; set; }
        public MapCellBounds Bounds { get; set; }
        public MapVector3 Origin { get; set; }
        public string CoordinateSystem { get; set; }
    }

    public sealed class MapCornerSample
    {
        public double Elevation { get; set; }
        public int CliffLevel { get; set; }
    }

    public sealed class MapTerrainCell
    {
        // Internal index for composed side-world templates. Overworld and serialized
        // tile metadata retain their original UUID and source cell offsets.
        internal string ProjectedKey;
        public int X { get; set; }
        public int Y { get; set; }
        public string TileUuid { get; set; }
        public int OffsetX { get; set; }
        public int OffsetY { get; set; }
        public int Rotation { get; set; }
        public int Flags { get; set; }
        public int GroupId { get; set; }
        public MapCornerSample SouthWest { get; set; }
        public MapCornerSample SouthEast { get; set; }
        public MapCornerSample NorthWest { get; set; }
        public MapCornerSample NorthEast { get; set; }
        public string SurfaceChunkRef { get; set; }
    }

    // One canonical 9x9 interaction profile is decoded for each unique
    // tile-UUID/cell-offset combination. The full 33x33 height and 65x65
    // material grids are consumed transiently by the offline basemap builder;
    // they are deliberately not serialized into the browser snapshot.
    // SurfaceMasks are diagnostic uint32 values from the compiled height MIP,
    // not colors. MaterialWeights0/1 contain four normalized bytes each.
    public sealed class MapTerrainSurfaceProfile
    {
        public string Id { get; set; }
        public string TileUuid { get; set; }
        public int OffsetX { get; set; }
        public int OffsetY { get; set; }
        public int Resolution { get; set; }
        public List<double> DetailHeights { get; set; }
        public List<long> SurfaceMasks { get; set; }
        // Retained only so schema-3 Map Link payloads remain readable. New
        // offline snapshots leave this legacy, incorrectly named field empty.
        public List<int> Colors { get; set; }
        public List<long> MaterialWeights0 { get; set; }
        public List<long> MaterialWeights1 { get; set; }
    }

    public sealed class MapDroppedItemPresentation
    {
        public long Quantity { get; set; }
        public int ValueScore { get; set; }
        public string ValueTier { get; set; }
        public string DropType { get; set; }
        public long RemainingSeconds { get; set; }
        public bool Expired { get; set; }
        public bool Epic { get; set; }
        public bool QuestItem { get; set; }
        public string LimitedLoot { get; set; }
    }

    public sealed class MapUnitPresentation
    {
        public string CatalogKey { get; set; }
        public string Disposition { get; set; }
        public int ThreatRank { get; set; }
        public string Color { get; set; }
        public double MarkerScale { get; set; }
        public bool ExactPosition { get; set; }
        public double? SavedYaw { get; set; }
        public string CatalogSource { get; set; }
        public string SeedType { get; set; }
        public string SeedItemUuid { get; set; }
        public string SeedName { get; set; }
        public bool SeedTypeResolved { get; set; }
        public bool SeedTypeDefaulted { get; set; }
    }

    public sealed class MapRaidRosterEntry
    {
        public string Name { get; set; }
        public string Uuid { get; set; }
        public long Quantity { get; set; }
    }

    public sealed class MapRaidPresentation
    {
        public string State { get; set; }
        public long Tier { get; set; }
        public long ThreatValue { get; set; }
        public long MaximumThreatValue { get; set; }
        public long PlannedEnemyCount { get; set; }
        public int SpawnGroups { get; set; }
        public int LiveRaiderReferences { get; set; }
        public int TrackedCrops { get; set; }
        public bool NeedsSpawnPoints { get; set; }
        public bool LooksStuck { get; set; }
        public bool HasStoredTimeout { get; set; }
        public long StoredTimeoutSeconds { get; set; }
        public List<MapRaidRosterEntry> Enemies { get; set; }
        public List<MapRaidRosterEntry> Crops { get; set; }
    }

    public sealed class MapBeaconPresentation
    {
        public int IconIndex { get; set; }
        public int ColorIndex { get; set; }
        public string Color { get; set; }
        public bool IconAvailable { get; set; }
        public int IconX { get; set; }
        public int IconY { get; set; }
        public int IconWidth { get; set; }
        public int IconHeight { get; set; }
    }

    public sealed class MapEntity
    {
        public string Layer { get; set; }
        public string StableId { get; set; }
        public long SourceRevision { get; set; }
        public string Family { get; set; }
        public string Subtype { get; set; }
        public string Uuid { get; set; }
        public string Name { get; set; }
        public MapVector3 Position { get; set; }
        public MapQuaternion Rotation { get; set; }
        public MapVector3 Scale { get; set; }
        public MapBounds3 Bounds { get; set; }
        public int WorldId { get; set; }
        public int CellX { get; set; }
        public int CellY { get; set; }
        public string IconRef { get; set; }
        public string AssetRef { get; set; }
        public string DetailRef { get; set; }
        public string Confidence { get; set; }
        public string Source { get; set; }
        public string Lifecycle { get; set; }
        public MapDroppedItemPresentation DroppedItem { get; set; }
        public MapUnitPresentation Unit { get; set; }
        public MapRaidPresentation Raid { get; set; }
        public MapBeaconPresentation Beacon { get; set; }
    }

    public sealed class MapLayerSnapshot
    {
        internal MapLayerSnapshot PageHeader()
        {
            var result = (MapLayerSnapshot)MemberwiseClone();
            if (Entities != null) result.Entities = new List<MapEntity>();
            return result;
        }

        public string Key { get; set; }
        public string Coverage { get; set; }
        public string Explanation { get; set; }
        public List<MapEntity> Entities { get; set; }
    }

    public sealed class MapCoverage
    {
        public string Key { get; set; }
        public string State { get; set; }
        public string Explanation { get; set; }
        public long AvailableCount { get; set; }
        public long MappedCount { get; set; }
    }

    public sealed class MapTerrainBasemap
    {
        public string Route { get; set; }
        public string Sha256 { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double MetersPerPixel { get; set; }
        public double WorldMinX { get; set; }
        public double WorldMaxX { get; set; }
        public double WorldMinY { get; set; }
        public double WorldMaxY { get; set; }
        public string PaletteSource { get; set; }
        public string WaterFidelity { get; set; }
        public List<string> BakedLiquidKinds { get; set; }
        public int BakedLiquidPlacementCount { get; set; }
        public int BakedChemicalPlacementCount { get; set; }
        public int BakedOilPlacementCount { get; set; }
        public string RendererVersion { get; set; }
        public double DetailMetersPerPixel { get; set; }
        public int DetailWidth { get; set; }
        public int DetailHeight { get; set; }
        public int TilePixels { get; set; }
        public int TileColumns { get; set; }
        public int TileRows { get; set; }
        public List<MapTerrainBasemapTile> Tiles { get; set; }
        public MapTerrainClosePack CloseTerrain { get; set; }
        public List<MapTerrainFlattenVolume> FlattenVolumes { get; set; }
    }

    public sealed class MapTerrainBasemapTile
    {
        public int Column { get; set; }
        public int Row { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string Route { get; set; }
        public string Sha256 { get; set; }
    }

    // The full compiled surface grids stay in one immutable binary pack.  The
    // browser range-requests only the records required by the close viewport;
    // they are intentionally not expanded into the JSON snapshot.
    public sealed class MapTerrainClosePack
    {
        public string Route { get; set; }
        public string Sha256 { get; set; }
        public long ByteLength { get; set; }
        public int HeightResolution { get; set; }
        public int MaterialResolution { get; set; }
        public int RecordBytes { get; set; }
        public List<MapTerrainCloseProfile> Profiles { get; set; }
    }

    public sealed class MapTerrainCloseProfile
    {
        public string Id { get; set; }
        public long ByteOffset { get; set; }
        public int ByteLength { get; set; }
    }

    public sealed class MapTerrainFlattenVolume
    {
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double Radius { get; set; }
        public double TargetElevation { get; set; }
        public bool LocalCellOnly { get; set; }
        public int CellX { get; set; }
        public int CellY { get; set; }
    }

    public sealed class MapBaseSnapshot
    {
        internal MapBaseSnapshot PageHeader()
        {
            var result = (MapBaseSnapshot)MemberwiseClone();
            if (TerrainCells != null) result.TerrainCells = new List<MapTerrainCell>();
            if (TerrainSurfaceProfiles != null)
                result.TerrainSurfaceProfiles = new List<MapTerrainSurfaceProfile>();
            if (Layers != null) result.Layers = Layers.ConvertAll(layer => layer.PageHeader());
            return result;
        }

        public int SchemaVersion { get; set; }
        public string SnapshotId { get; set; }
        public string SourceMode { get; set; }
        public string SaveFingerprint { get; set; }
        public string DatabaseFingerprint { get; set; }
        public string GameVersion { get; set; }
        public bool LegacyMapOnly { get; set; }
        public string SteamBuildId { get; set; }
        public string CreatedUtc { get; set; }
        public string TerrainFidelity { get; set; }
        public MapWorldDefinition World { get; set; }
        public MapTerrainBasemap TerrainBasemap { get; set; }
        public List<MapTerrainCell> TerrainCells { get; set; }
        public List<MapTerrainSurfaceProfile> TerrainSurfaceProfiles { get; set; }
        public Dictionary<string, string> UnitSeedIcons { get; set; }
        public List<MapLayerSnapshot> Layers { get; set; }
        public List<MapCoverage> Coverage { get; set; }
        public List<string> Warnings { get; set; }
    }

    public sealed class MapLayerDelta
    {
        public string Key { get; set; }
        public List<MapEntity> Upserts { get; set; }
        public List<string> Removals { get; set; }
    }

    public sealed class MapDelta
    {
        public int SchemaVersion { get; set; }
        public string LiveSessionId { get; set; }
        public long Sequence { get; set; }
        public long GameTick { get; set; }
        public string CreatedUtc { get; set; }
        public List<MapLayerDelta> Layers { get; set; }
        public List<MapCoverage> Coverage { get; set; }
        public bool Stale { get; set; }
    }

    public sealed class MapCompositionItem
    {
        public string Uuid { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public long Quantity { get; set; }
    }

    public sealed class MapEntityDetail
    {
        public int SchemaVersion { get; set; }
        public string StableId { get; set; }
        public string Title { get; set; }
        public string Summary { get; set; }
        public List<MapCompositionItem> Composition { get; set; }
        public Dictionary<string, string> Fields { get; set; }
        public List<string> RelatedStableIds { get; set; }
        public List<string> Warnings { get; set; }
    }

    public sealed class WorldMapScanProgress
    {
        public int Stage { get; set; }
        public int StageCount { get; set; }
        public int OverallPercent { get; set; }
        public string StageKey { get; set; }
        public string StageLabel { get; set; }
        public string Message { get; set; }
    }

    public sealed class WorldMapScanStartResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
    }

    public sealed class WorldMapScanOperationStatus
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string OperationId { get; set; }
        public string State { get; set; }
        public bool Terminal { get; set; }
        public bool CanCancel { get; set; }
        public bool FromCache { get; set; }
        public bool BootstrapReady { get; set; }
        public bool BasemapReady { get; set; }
        public bool AssetIndexReady { get; set; }
        public int ReturnDetail { get; set; }
        public int Generation { get; set; }
        public string CacheMode { get; set; }
        public long DurationMilliseconds { get; set; }
        public Dictionary<string, long> StageMilliseconds { get; set; }
        public List<string> ReusedSegments { get; set; }
        public WorldMapScanProgress Progress { get; set; }
        public MapBaseSnapshot Snapshot { get; set; }
    }

    public sealed class WorldMapFixture
    {
        public int SchemaVersion { get; set; }
        public string Source { get; set; }
        public string SaveFingerprint { get; set; }
        public long SaveVersion { get; set; }
        public long GameTick { get; set; }
        public long Seed { get; set; }
        public string DatabaseStatus { get; set; }
        public List<WorldMapFixtureWorld> Worlds { get; set; }
        public WorldMapFixtureBody RepresentativeBody { get; set; }
        public Dictionary<string, long> TableCounts { get; set; }
    }

    public sealed class WorldMapFixtureWorld
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    public sealed class WorldMapFixtureBody
    {
        public long Id { get; set; }
        public int WorldId { get; set; }
        public MapVector3 Position { get; set; }
        public int CellX { get; set; }
        public int CellY { get; set; }
        public MapVector3 MapPosition { get; set; }
    }
}
