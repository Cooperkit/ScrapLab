using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapScanData
    {
        internal string SourcePath;
        internal OfflineWorldView Interior;
        internal readonly object SurfaceRegionLock = new object();
        internal List<OfflinePlacementRegion> SurfaceRegions;
        internal OfflineWorldLayout Layout;
        internal CompiledTerrainTileCatalog TerrainCatalog;
        internal WorldVoxelField Voxels;
        // Server-private. These strings are tied to this verified read view
        // and its loopback file registrations, never serialized to disk.
        internal volatile string EffectsJson, AssetsJson;
        internal string Fingerprint;
        internal string TerrainFingerprint;
        internal string InstallationFingerprint;
        internal bool FromCache;
        internal bool BootstrapOnly;
        internal int Generation;
        internal long DurationMilliseconds;
        internal Dictionary<string, long> StageMilliseconds;
        internal List<string> ReusedSegments;
        internal MapBaseSnapshot Snapshot;
        internal string BasemapPath;
        internal Dictionary<string, string> BasemapFiles;
        internal MapWorldAssetScene AssetScene;
        // Runtime-only. Serve resource routes from the immutable catalog that
        // verified this exact scene, including when opening a segmented cache.
        internal WorldAssetCatalog AssetCatalog;
        internal Dictionary<string, MapEntityDetail> Details;
        internal Dictionary<string, List<MapEntity>> Cells;
    }

    internal sealed class WorldMapCacheRecord
    {
        public int CacheSchemaVersion { get; set; }
        public string SourcePath { get; set; }
        public string Fingerprint { get; set; }
        public MapBaseSnapshot Snapshot { get; set; }
        public List<MapEntityDetail> Details { get; set; }
        public string AssetSceneArchive { get; set; }
    }

    [DataContract]
    internal sealed class WorldMapStaticCacheRecord
    {
        [DataMember] public int CacheSchemaVersion { get; set; }
        [DataMember] public string TerrainRecordFingerprint { get; set; }
        [DataMember] public string TerrainFingerprint { get; set; }
        [DataMember] public string InstallationFingerprint { get; set; }
        [DataMember] public MapWorldDefinition World { get; set; }
        [DataMember] public MapTerrainBasemap TerrainBasemap { get; set; }
        [DataMember] public List<MapTerrainCell> TerrainCells { get; set; }
        [DataMember] public List<MapTerrainSurfaceProfile> TerrainSurfaceProfiles { get; set; }
        [DataMember] public List<MapCoverage> Coverage { get; set; }
        [DataMember] public List<string> Warnings { get; set; }
        [DataMember] public string AssetSceneSha256 { get; set; }
    }

    [DataContract]
    internal sealed class WorldMapTerrainBootstrapIndex
    {
        [DataMember] public int SchemaVersion { get; set; }
        [DataMember] public string TerrainRecordFingerprint { get; set; }
        [DataMember] public string TerrainFingerprint { get; set; }
    }

    [DataContract]
    internal sealed class WorldMapDynamicCacheRecord
    {
        [DataMember] public int CacheSchemaVersion { get; set; }
        [DataMember] public string SourcePath { get; set; }
        [DataMember] public string DynamicFingerprint { get; set; }
        [DataMember] public string TerrainFingerprint { get; set; }
        [DataMember] public long GameTick { get; set; }
        [DataMember] public MapBaseSnapshot Snapshot { get; set; }
        [DataMember] public List<MapEntityDetail> Details { get; set; }
        [DataMember] public string PersistentSceneSha256 { get; set; }
    }

    internal sealed class WorldMapStaticData
    {
        internal string TerrainRecordFingerprint;
        internal string TerrainFingerprint;
        internal string InstallationFingerprint;
        internal MapWorldDefinition World;
        internal MapTerrainBasemap Basemap;
        internal List<MapTerrainCell> Cells;
        internal List<MapTerrainSurfaceProfile> Profiles;
        internal List<MapCoverage> Coverage;
        internal List<string> Warnings;
        internal MapWorldAssetScene AssetScene;
        internal bool FromCache;
    }

    internal sealed class WorldMapAdditionalRecords
    {
        internal List<MapLayerSnapshot> Layers;
        internal Dictionary<string, MapEntityDetail> Details;
        internal Dictionary<string, string> UnitSeedIcons;
    }

    internal sealed class WorldMapDynamicTasks
    {
        internal Task<CreationScanSnapshot> Creations;
        internal Task<AnalysisResult> Activity;
        internal Task<WorldMapAdditionalRecords> Additional;
    }

    internal sealed class SeedbotSeedDefinition
    {
        internal string Type;
        internal string Uuid;
        internal string Name;
    }

    internal static partial class WorldMapOfflineScanner
    {
        // Saved portals now use verified XYZ and voxel rows report effective samples.
        internal const int CacheSchemaVersion = 57;
        // Static and dynamic scene binaries both carry the decal-layer contract.
        private const int StaticSegmentCacheSchemaVersion = 19;
        private const int DynamicSegmentCacheSchemaVersion = 24;
        private const int MaximumAssetSceneBytes = 128 * 1024 * 1024;
        private const int MaximumAssetArchiveBytes = 48 * 1024 * 1024;
        private const int OverworldId = 1;

        internal static WorldMapScanData Scan(string path,
            CancellationToken cancellation,
            Action<WorldMapScanProgress> report)
        {
            return Scan(path, cancellation, report, null);
        }

        internal static WorldMapScanData Scan(string path,
            CancellationToken cancellation,
            Action<WorldMapScanProgress> report,
            Action<WorldMapScanData> bootstrap, TerrainHeaderPass pass = null)
        {
            Stopwatch clock = Stopwatch.StartNew();
            ScanManifestReader<WorldMapStaticCacheRecord> staticRecords =
                new ScanManifestReader<WorldMapStaticCacheRecord>();
            ScanManifestReader<WorldMapDynamicCacheRecord> dynamicRecords =
                new ScanManifestReader<WorldMapDynamicCacheRecord>();
            Dictionary<string, long> stageMilliseconds =
                new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            List<string> reusedSegments = new List<string>();
            long previousCheckpoint = 0;
            Action<string> checkpoint = delegate(string key)
            {
                long now = clock.ElapsedMilliseconds;
                stageMilliseconds[key] = Math.Max(0, now - previousCheckpoint);
                previousCheckpoint = now;
            };
            bool bootstrapPublished = false;
            string full = ValidatePath(path);
            if (RaidService.IsGameRunning())
                throw new InvalidOperationException(
                    "Scrap Mechanic is running. Close the game completely before scanning the save map.");
            long saveVersion;
            long gameTick;
            long seed;
            Dictionary<int, string> worldNames;
            string databaseStatus;
            Report(report, 1, 10, 2, "schema", "READING WORLD METADATA",
                "Resolving the Overworld, seed, and supported save tables.");
            using (SqliteDatabase database = SqliteDatabase.OpenReadOnly(full))
            {
                databaseStatus = database.QuickCheck();
                if (!String.Equals(databaseStatus, "ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(
                        "SQLite reported database damage. World Map scanning stopped.");
                using (SqliteDatabase.SqliteStatement statement = database.Prepare(
                    "SELECT savegameversion,gametick,seed FROM Game LIMIT 1"))
                {
                    if (!statement.Read())
                        throw new InvalidDataException("The selected save has no Game record.");
                    saveVersion = statement.GetInt64(0);
                    gameTick = statement.GetInt64(1);
                    seed = statement.GetInt64(2);
                }
                worldNames = WorldStorage.ReadWorldNames(database);
            }
            checkpoint("metadata");

            Report(report, 2, 10, 6, "terrain-layout",
                "DECODING SAVED TERRAIN LAYOUT",
                "Hashing the exact world-1 terrain record and decoding its saved grid.");
            OfflineTerrainLayout terrain = WorldMapOfflineTerrainReader.Read(
                full, cancellation);
            if (terrain.Seed != seed)
                throw new InvalidDataException(
                    "The Overworld terrain seed does not match the selected save metadata.");
            checkpoint("terrain-layout");
            // Look up installed sources while the scanner publishes its
            // initial terrain and hashes the save. Only the scan thread is
            // allowed to publish snapshots or progress.
            string saveIdentity = null;
            WorldMapInstalledSources installed = ReadInParallel(delegate
            {
                string root = GameInstallLocator.Find();
                if (String.IsNullOrWhiteSpace(root))
                    throw new DirectoryNotFoundException(
                        "Scrap Mechanic is required to reconstruct the saved Overworld terrain.");
                return WorldMapInstalledSourceCache.Get(root, cancellation, pass);
            }, delegate
            {
                string provisionalFingerprint = WorldMapUtilities.Sha256(
                    Encoding.UTF8.GetBytes("BOOTSTRAP-V2|" +
                        Path.GetFullPath(full).ToUpperInvariant() + "|" +
                        terrain.RecordFingerprint));
                WorldMapScanData instantTerrain;
                if (bootstrap != null && TryLoadInstantTerrainBootstrap(full,
                    provisionalFingerprint, terrain, saveVersion, cancellation,
                    staticRecords, out instantTerrain))
                {
                    instantTerrain.DurationMilliseconds = clock.ElapsedMilliseconds;
                    instantTerrain.FromCache = true;
                    instantTerrain.BootstrapOnly = true;
                    instantTerrain.Generation = 2;
                    reusedSegments.Add("instant-terrain-basemap");
                    AttachTelemetry(instantTerrain, stageMilliseconds,
                        reusedSegments);
                    bootstrap(instantTerrain);
                    bootstrapPublished = true;
                    Report(report, 2, 10, 8, "instant-terrain",
                        "CACHED WORLD MAP READY",
                        "Opening the verified terrain overview while installed assets are checked in the background.");
                }
                if (bootstrap != null && !bootstrapPublished)
                {
                    MapBaseSnapshot provisionalSnapshot = new MapBaseSnapshot
                    {
                        SchemaVersion = WorldMapContract.SchemaVersion,
                        SnapshotId = "bootstrap-" +
                            ShortHash(provisionalFingerprint),
                        SourceMode = "OFFLINE SAVE · DETAIL STREAMING",
                        SaveFingerprint = provisionalFingerprint,
                        GameVersion = "SAVE VERSION " + saveVersion.ToString(
                            CultureInfo.InvariantCulture),
                        SteamBuildId = String.Empty,
                        CreatedUtc = DateTime.UtcNow.ToString("o",
                            CultureInfo.InvariantCulture),
                        TerrainFidelity =
                            "EXACT TILE LAYOUT · DETAIL CACHE LOADING",
                        World = new MapWorldDefinition
                        {
                            Id = OverworldId,
                            Name = WorldStorage.ResolveName(worldNames, OverworldId),
                            Kind = "OVERWORLD", Seed = seed,
                            CellSize = WorldMapContract.CellSize,
                            Padding = terrain.Padding,
                            Bounds = terrain.SerializedBounds,
                            Origin = new MapVector3
                            {
                                X = terrain.SerializedBounds.XMin *
                                    WorldMapContract.CellSize,
                                Y = terrain.SerializedBounds.YMin *
                                    WorldMapContract.CellSize, Z = 0
                            },
                            CoordinateSystem =
                                "SCRAP MECHANIC WORLD XYZ · NORTH +Y"
                        },
                        TerrainCells = terrain.RenderCells,
                        TerrainSurfaceProfiles =
                            new List<MapTerrainSurfaceProfile>(),
                        Layers = NewLayers(),
                        Coverage = new List<MapCoverage>
                        {
                            new MapCoverage
                            {
                                Key = "terrain", State = "BOOTSTRAP READY",
                                Explanation = "The exact saved cell layout is interactive while one-meter terrain and save layers load in the background.",
                                AvailableCount = terrain.RenderCells.Count,
                                MappedCount = terrain.RenderCells.Count
                            }
                        },
                        Warnings = new List<string>
                        {
                            "Installed terrain detail and dynamic save layers are still loading; the current cell layout remains read-only and geographically authoritative."
                        }
                    };
                    WorldMapScanData provisional = BuildData(full,
                        provisionalFingerprint, provisionalFingerprint,
                        String.Empty, false, clock.ElapsedMilliseconds,
                        provisionalSnapshot,
                        new Dictionary<string, MapEntityDetail>(
                            StringComparer.OrdinalIgnoreCase), null);
                    provisional.BootstrapOnly = true;
                    provisional.Generation = 1;
                    AttachTelemetry(provisional, stageMilliseconds,
                        reusedSegments);
                    bootstrap(provisional);
                    bootstrapPublished = true;
                }
                saveIdentity = CreationCleaner.Fingerprint(full);
                Report(report, 3, 10, 10, "installation",
                    "VERIFYING INSTALLED MAP SOURCES",
                    "Reusing unchanged terrain, registry, prefab, model, and texture catalogs.");
            }, cancellation);
            string gameRoot = installed.GameRoot;
            checkpoint("installed-catalogs");
            string terrainFingerprint = BuildTerrainFingerprint(terrain,
                installed);
            string fingerprint = BuildDynamicFingerprint(full, saveIdentity,
                terrainFingerprint, saveVersion, gameTick);
            WorldMapScanData bootstrapData;
            if (bootstrap != null && TryLoadBootstrapCache(full, fingerprint,
                terrainFingerprint, installed.InstallationKey, cancellation,
                staticRecords, dynamicRecords, out bootstrapData))
            {
                bootstrapData.DurationMilliseconds = clock.ElapsedMilliseconds;
                bootstrapData.FromCache = true;
                bootstrapData.BootstrapOnly = true;
                bootstrapData.Generation = 2;
                reusedSegments.Add("terrain-manifest");
                reusedSegments.Add("dynamic-snapshot");
                AttachTelemetry(bootstrapData, stageMilliseconds,
                    reusedSegments);
                bootstrap(bootstrapData);
                bootstrapPublished = true;
                Report(report, 3, 10, 12, "bootstrap",
                    "BOOTSTRAP MAP READY",
                    "Terrain and save markers are interactive while installed asset chunks finish verification.");
            }
            else if (bootstrap != null && TryLoadTerrainBootstrap(full,
                fingerprint, terrainFingerprint, installed.InstallationKey,
                saveVersion, cancellation, staticRecords, out bootstrapData))
            {
                bootstrapData.DurationMilliseconds = clock.ElapsedMilliseconds;
                bootstrapData.FromCache = true;
                bootstrapData.BootstrapOnly = true;
                bootstrapData.Generation = 2;
                reusedSegments.Add("terrain-manifest");
                reusedSegments.Add("terrain-basemap");
                AttachTelemetry(bootstrapData, stageMilliseconds,
                    reusedSegments);
                bootstrap(bootstrapData);
                bootstrapPublished = true;
                Report(report, 3, 10, 12, "terrain-bootstrap",
                    "VERIFIED TERRAIN MAP READY",
                    "The one-meter terrain is interactive while this save generation's markers load.");
            }

            WorldMapDynamicTasks pending = null;
            // Read ahead without moving the visible scanner past the work it
            // is actually waiting for. The worker can publish once we join it.
            bool awaitingCreations = false;
            if (!File.Exists(DynamicRecordPath(fingerprint)))
                pending = StartDynamicTasks(full, gameTick, saveVersion, cancellation, value =>
                {
                    if (report != null && Volatile.Read(ref awaitingCreations)) report(value);
                });

            // Decode the two independent scenes together. Publication still
            // merges only fully verified records for this save and installation.
            WorldMapStaticData staticData = null;
            PersistentSegment persistent = null;
            Action readStatic = () => TryLoadStaticCache(terrainFingerprint,
                installed.InstallationKey, cancellation, staticRecords,
                out staticData);
            if (pending == null && File.Exists(StaticScenePath(terrainFingerprint)))
                persistent = ReadInParallel(() => ReadPersistentSegment(full,
                    fingerprint, terrainFingerprint, cancellation, dynamicRecords),
                    readStatic, cancellation);
            else
                readStatic();
            if (staticData == null)
            {
                persistent = null;
                staticData = BuildStaticData(gameRoot, terrain, installed,
                    terrainFingerprint, seed, worldNames, cancellation, report);
                if (pending == null)
                    persistent = ReadPersistentSegment(full, fingerprint,
                        terrainFingerprint, cancellation, dynamicRecords);
            }
            else
            {
                if (!reusedSegments.Contains("terrain-basemap"))
                    reusedSegments.Add("terrain-basemap");
                if (!reusedSegments.Contains("static-asset-scene"))
                    reusedSegments.Add("static-asset-scene");
                Report(report, 4, 10, 28, "terrain-cache",
                    "VERIFIED TERRAIN CACHE READY",
                    "The exact saved terrain, one-meter tiles, and authored templates were reused.");
            }
            staticData.TerrainRecordFingerprint = terrain.RecordFingerprint;
            SaveTerrainBootstrapIndex(staticData);
            checkpoint("terrain-static");

            WorldMapScanData cached;
            if (TryLoadDynamicCache(full, fingerprint, terrainFingerprint,
                installed.InstallationKey, staticData, cancellation,
                persistent, out cached))
            {
                cached.AssetCatalog = installed.WorldAssets;
                cached.TerrainCatalog = installed.TerrainCatalog;
                cached.DurationMilliseconds = clock.ElapsedMilliseconds;
                cached.FromCache = true;
                cached.Generation = 3;
                reusedSegments.Add("dynamic-snapshot");
                reusedSegments.Add("persistent-harvestables");
                checkpoint("dynamic-cache");
                AttachTelemetry(cached, stageMilliseconds, reusedSegments);
                Report(report, 10, 10, 100, "complete",
                    "SEGMENTED OFFLINE MAP READY",
                    "Verified terrain and save segments reopened without rebuilding the basemap.");
                return cached;
            }

            Report(report, 5, 10, 46, "creations", "CHECKING SAVED OBJECTS",
                "Verifying creations, dropped items and activity in the selected save.");
            Volatile.Write(ref awaitingCreations, true);
            if (pending == null)
                pending = StartDynamicTasks(full, gameTick, saveVersion, cancellation, report);
            CreationScanSnapshot creationSnapshot = Result(pending.Creations);
            AnalysisResult activity = Result(pending.Activity);
            WorldMapAdditionalRecords additional = Result(pending.Additional);
            if (!activity.Success)
                throw new InvalidDataException(activity.Error ??
                    "Raid and pickup records could not be decoded.");
            HashSet<long> droppedHarvestables = new HashSet<long>(
                activity.DroppedItems.Select(item => item.EntityId));

            Report(report, 6, 10, 64, "world-assets",
                "ATTACHING SAVED WORLD ASSETS",
                "Attaching the new save generation to the reused authored asset scene.");
            MapWorldAssetScene assetScene =
                WorldMapSegmentCache.CloneStatic(staticData.AssetScene);
            BindSavedTileState(full, assetScene, staticData, cancellation);
            WorldAssetSceneBuilder.AddPersistentHarvestables(assetScene,
                installed.WorldAssets, creationSnapshot, droppedHarvestables,
                cancellation);
            WorldAssetSceneBuilder.AddPhysicalCreations(assetScene,
                installed.WorldAssets, creationSnapshot, cancellation);
            assetScene.Fires = WorldMapEffectScene.ReadFires(full, cancellation);
            assetScene.SceneFingerprint = WorldMapUtilities.Sha256(
                Encoding.UTF8.GetBytes("SAVE-SCENE-V9|" +
                    (assetScene.SceneFingerprint ?? String.Empty) + "|" +
                    fingerprint));
            List<MapLayerSnapshot> layers = NewLayers();
            Dictionary<string, MapLayerSnapshot> layerByKey = layers.ToDictionary(
                item => item.Key, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, MapEntityDetail> details =
                new Dictionary<string, MapEntityDetail>(StringComparer.OrdinalIgnoreCase);
            int unpositionedCreations = 0;
            int nonOverworldCreations = 0;

            Report(report, 7, 10, 76, "normalize", "NORMALIZING CREATIONS",
                "Building stable map entities and compact inspector details.");
            int creationIndex = 0;
            foreach (CreationInfo creation in creationSnapshot.Creations)
            {
                if ((creationIndex++ & 511) == 0)
                    cancellation.ThrowIfCancellationRequested();
                if (creation.WorldId != OverworldId)
                {
                    nonOverworldCreations++;
                    continue;
                }
                if (!Finite(creation.Position) ||
                    !WorldMapCoordinates.IsInsideOverworld(
                        creation.Position.X, creation.Position.Y))
                {
                    unpositionedCreations++;
                    continue;
                }

                if (String.Equals(creation.EntityKind, "HARVESTABLE",
                    StringComparison.OrdinalIgnoreCase))
                    continue;

                string layer = IsLoose(creation) ? "loose" : "creations";
                MapEntity entity = CreationEntity(creation, layer, gameTick);
                layerByKey[layer].Entities.Add(entity);
                details[entity.StableId] = CreationDetail(creation, entity);
            }
            foreach (MapEntity entity in WorldAssetSceneBuilder.BuildSummaries(
                assetScene, staticData.Cells, gameTick))
            {
                layerByKey[entity.Layer].Entities.Add(entity);
            }

            Report(report, 8, 10, 79, "records", "READING MAP RECORDS",
                "Merging independently decoded units, portals, and changed voxel cells.");
            MergeAdditional(additional, layerByKey, details);
            AddActivity(activity, gameTick, layerByKey, details);
            WorldMapDiscoveryRecords.Add(full, gameRoot, installed.TerrainCatalog,
                staticData.Cells, assetScene, layerByKey, details, cancellation);

            Report(report, 9, 10, 90, "index", "BUILDING SPATIAL INDEX",
                "Indexing signed cells, clusters, searchable labels, and lazy details.");
            List<MapCoverage> coverage = BuildCoverage(layers,
                creationSnapshot, activity, unpositionedCreations,
                nonOverworldCreations);
            AddMotionCoverage(coverage, assetScene);
            coverage.InsertRange(0, staticData.Coverage ??
                new List<MapCoverage>());
            List<string> warnings = new List<string>
            {
                "Saved units represent persistent save records, not a guarantee that those units are currently loaded or alive."
            };
            warnings.AddRange(staticData.Warnings ?? new List<string>());
            warnings.AddRange(assetScene.Warnings ?? new List<string>());
            if (unpositionedCreations > 0)
                warnings.Add(unpositionedCreations.ToString(CultureInfo.InvariantCulture) +
                    " Overworld object record(s) had no safe finite position and were omitted.");
            if (nonOverworldCreations > 0)
                warnings.Add(nonOverworldCreations.ToString(CultureInfo.InvariantCulture) +
                    " record(s) belong to other worlds. Use the world selector to view them.");
            if (saveVersion == 26)
                warnings.Add("Legacy save. External audit tools, current raid storage and beacons do not apply.");
            warnings.AddRange(terrain.ConversionWarnings);
            if (activity.Warnings != null && activity.Warnings.Count > 0)
                warnings.Add("Some raid or pickup records reported diagnostics; the unaffected map layers remain available.");

            MapBaseSnapshot snapshot = new MapBaseSnapshot
            {
                SchemaVersion = WorldMapContract.SchemaVersion,
                SnapshotId = "offline-" + ShortHash(fingerprint),
                SourceMode = "OFFLINE SAVE + INSTALLED GAME",
                SaveFingerprint = fingerprint,
                DatabaseFingerprint = saveIdentity,
                LegacyMapOnly = saveVersion == 26,
                GameVersion = "SAVE VERSION " + saveVersion.ToString(CultureInfo.InvariantCulture),
                SteamBuildId = String.Empty,
                CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                TerrainFidelity = staticData.Profiles != null &&
                    staticData.Profiles.Count > 0
                    ? "1 METER TILED BASEMAP · INSTALLED WORLD ASSETS"
                    : "EXACT TILE LAYOUT · PARTIAL RAW SURFACE",
                World = staticData.World,
                TerrainBasemap = staticData.Basemap,
                TerrainCells = staticData.Cells,
                TerrainSurfaceProfiles = staticData.Profiles,
                UnitSeedIcons = additional.UnitSeedIcons,
                Layers = layers,
                Coverage = coverage,
                Warnings = warnings
            };

            WorldMapScanData result = BuildData(full, fingerprint,
                terrainFingerprint, installed.InstallationKey, false,
                clock.ElapsedMilliseconds, snapshot, details, assetScene);
            result.AssetCatalog = installed.WorldAssets;
            result.TerrainCatalog = installed.TerrainCatalog;
            result.Generation = 3;
            checkpoint("dynamic-rebuild");
            AttachTelemetry(result, stageMilliseconds, reusedSegments);
            if (bootstrap != null && !bootstrapPublished)
            {
                bootstrap(result);
                bootstrapPublished = true;
            }
            string finalSaveIdentity = CreationCleaner.Fingerprint(full);
            if (!String.Equals(saveIdentity, finalSaveIdentity,
                StringComparison.OrdinalIgnoreCase) ||
                !WorldMapInstalledSourceCache.StillCurrent(installed,
                    cancellation))
                throw new IOException(
                    "The save or installed terrain catalog changed during the map scan. Nothing was cached; run the scan again.");
            SaveDynamicCache(result);
            checkpoint("cache-publication");
            Report(report, 10, 10, 100, "complete", "OFFLINE WORLD MAP READY",
                staticData.Cells.Count.ToString("N0", CultureInfo.InvariantCulture) +
                " terrain cells and " +
                CountEntities(layers).ToString("N0", CultureInfo.InvariantCulture) +
                " records reconstructed; unchanged terrain products were not repeated.");
            result.DurationMilliseconds = clock.ElapsedMilliseconds;
            AttachTelemetry(result, stageMilliseconds, reusedSegments);
            return result;
        }

        private static void AttachTelemetry(WorldMapScanData data,
            IDictionary<string, long> timings,
            IEnumerable<string> reusedSegments)
        {
            if (data == null) return;
            data.StageMilliseconds = new Dictionary<string, long>(timings ??
                new Dictionary<string, long>(),
                StringComparer.OrdinalIgnoreCase);
            data.ReusedSegments = (reusedSegments ?? new string[0])
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string BuildTerrainFingerprint(OfflineTerrainLayout terrain,
            WorldMapInstalledSources installed)
        {
            return WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                "TERRAIN-V1|" + (terrain.RecordFingerprint ?? String.Empty) +
                "|" + installed.InstallationKey + "|" +
                TerrainBasemapBuilder.RendererVersion + "|" +
                TerrainBasemapBuilder.MetersPerPixel.ToString(
                    CultureInfo.InvariantCulture)));
        }

        private static string BuildDynamicFingerprint(string path,
            string saveIdentity, string terrainFingerprint, long saveVersion,
            long gameTick)
        {
            return WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                (saveVersion == 28 ? "DYNAMIC-V16|" : "DYNAMIC-V15|") + WorldMapDiscoveryRecords.PoiStamp() + "|" + Path.GetFullPath(path).ToUpperInvariant() +
                "|" + saveIdentity + "|" + terrainFingerprint + "|" +
                saveVersion.ToString(CultureInfo.InvariantCulture) + "|" +
                gameTick.ToString(CultureInfo.InvariantCulture)));
        }

        private static string StaticRecordPath(string terrainFingerprint)
        {
            return WorldMapSegmentCache.SegmentPath("terrain",
                terrainFingerprint, "manifest.json.gz");
        }

        private static string StaticScenePath(string terrainFingerprint)
        {
            return WorldMapSegmentCache.SegmentPath("terrain",
                terrainFingerprint, "asset-scene.bin.gz");
        }

        private static string TerrainBootstrapIndexPath(
            string terrainRecordFingerprint)
        {
            return WorldMapSegmentCache.SegmentPath("terrain-layout",
                terrainRecordFingerprint, "index.json.gz");
        }

        private static string DynamicRecordPath(string fingerprint)
        {
            return WorldMapSegmentCache.SegmentPath("saves", fingerprint,
                "manifest.json.gz");
        }

        private static string DynamicScenePath(string fingerprint)
        {
            return WorldMapSegmentCache.SegmentPath("saves", fingerprint,
                "saved-world-assets.bin.gz");
        }

        // The complete installed-source audit can take several seconds on a
        // cold process.  The terrain BLOB itself is already authoritative for
        // deciding whether a previously built basemap belongs to this world,
        // so reopen that owned cache first and verify installed sources in the
        // background.  No save or game file is modified by this fast path.
        private static bool TryLoadInstantTerrainBootstrap(string path,
            string fingerprint, OfflineTerrainLayout layout, long saveVersion,
            CancellationToken cancellation,
            ScanManifestReader<WorldMapStaticCacheRecord> records,
            out WorldMapScanData data)
        {
            data = null;
            List<string> manifests = new List<string>();
            try
            {
                string indexPath = TerrainBootstrapIndexPath(
                    layout.RecordFingerprint);
                WorldMapTerrainBootstrapIndex index =
                    WorldMapSegmentCache.ReadJsonGzip<
                        WorldMapTerrainBootstrapIndex>(indexPath,
                            256 * 1024);
                if (index != null && index.SchemaVersion == 1 &&
                    String.Equals(index.TerrainRecordFingerprint,
                        layout.RecordFingerprint,
                        StringComparison.OrdinalIgnoreCase) &&
                    !String.IsNullOrWhiteSpace(index.TerrainFingerprint))
                    manifests.Add(StaticRecordPath(index.TerrainFingerprint));

                // One-time migration for caches written before the tiny
                // terrain-layout index existed.  The candidate count is
                // bounded and newest caches are preferred.
                string root = Path.Combine(WorldMapSegmentCache.Root,
                    "terrain");
                if (Directory.Exists(root))
                {
                    manifests.AddRange(Directory.EnumerateFiles(root,
                        "manifest.json.gz", SearchOption.AllDirectories)
                        .OrderByDescending(value =>
                            File.GetLastWriteTimeUtc(value)).Take(24));
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }

            foreach (string manifest in manifests.Distinct(
                StringComparer.OrdinalIgnoreCase))
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    WorldMapStaticCacheRecord record =
                        records.Read(manifest);
                    if (record == null ||
                        record.CacheSchemaVersion != StaticSegmentCacheSchemaVersion ||
                        !TerrainLayoutMatches(layout, record) ||
                        !QuickBasemapAvailable(record.TerrainFingerprint,
                            record.TerrainBasemap)) continue;
                    MapBaseSnapshot snapshot = new MapBaseSnapshot
                    {
                        SchemaVersion = WorldMapContract.SchemaVersion,
                        SnapshotId = "terrain-fast-" + ShortHash(fingerprint),
                        SourceMode = "OFFLINE SAVE · BACKGROUND VERIFY",
                        SaveFingerprint = fingerprint,
                        GameVersion = "SAVE VERSION " +
                            saveVersion.ToString(CultureInfo.InvariantCulture),
                        SteamBuildId = String.Empty,
                        CreatedUtc = DateTime.UtcNow.ToString("o",
                            CultureInfo.InvariantCulture),
                        TerrainFidelity =
                            "CACHED WORLD MAP · BACKGROUND VERIFY",
                        World = record.World,
                        TerrainBasemap = record.TerrainBasemap,
                        TerrainCells = record.TerrainCells,
                        TerrainSurfaceProfiles =
                            record.TerrainSurfaceProfiles,
                        Layers = NewLayers(),
                        Coverage = new List<MapCoverage>(record.Coverage ??
                            new List<MapCoverage>()),
                        Warnings = (record.Warnings ?? new List<string>())
                            .Concat(new[] {
                                "The exact cached terrain layout is visible while installed-source hashes and save markers are verified in the background."
                            }).ToList()
                    };
                    data = BuildData(path, fingerprint,
                        record.TerrainFingerprint,
                        record.InstallationFingerprint, true, 0, snapshot,
                        new Dictionary<string, MapEntityDetail>(
                            StringComparer.OrdinalIgnoreCase), null);
                    SaveTerrainBootstrapIndex(new WorldMapStaticData
                    {
                        TerrainRecordFingerprint = layout.RecordFingerprint,
                        TerrainFingerprint = record.TerrainFingerprint
                    });
                    return true;
                }
                catch (OperationCanceledException) { throw; }
                catch { }
            }
            return false;
        }

        private static bool TerrainLayoutMatches(OfflineTerrainLayout layout,
            WorldMapStaticCacheRecord record)
        {
            if (layout == null || record == null || record.World == null ||
                record.TerrainCells == null ||
                record.TerrainSurfaceProfiles == null ||
                record.TerrainSurfaceProfiles.Count == 0 ||
                record.World.Seed != layout.Seed ||
                record.World.Padding != layout.Padding ||
                !SameBounds(record.World.Bounds, layout.SerializedBounds))
                return false;
            if (!String.IsNullOrWhiteSpace(record.TerrainRecordFingerprint))
                return String.Equals(record.TerrainRecordFingerprint,
                    layout.RecordFingerprint,
                    StringComparison.OrdinalIgnoreCase);
            if (record.TerrainCells.Count != layout.RenderCells.Count)
                return false;
            for (int index = 0; index < record.TerrainCells.Count; index++)
                if (!SameCell(record.TerrainCells[index],
                    layout.RenderCells[index])) return false;
            return true;
        }

        private static bool SameBounds(MapCellBounds left,
            MapCellBounds right)
        {
            return left != null && right != null && left.XMin == right.XMin &&
                left.XMax == right.XMax && left.YMin == right.YMin &&
                left.YMax == right.YMax;
        }

        private static bool SameCell(MapTerrainCell left, MapTerrainCell right)
        {
            return left != null && right != null && left.X == right.X &&
                left.Y == right.Y && left.OffsetX == right.OffsetX &&
                left.OffsetY == right.OffsetY &&
                left.Rotation == right.Rotation && left.Flags == right.Flags &&
                left.GroupId == right.GroupId &&
                String.Equals(left.TileUuid, right.TileUuid,
                    StringComparison.OrdinalIgnoreCase) &&
                String.Equals(left.SurfaceChunkRef, right.SurfaceChunkRef,
                    StringComparison.OrdinalIgnoreCase) &&
                SameCorner(left.SouthWest, right.SouthWest) &&
                SameCorner(left.SouthEast, right.SouthEast) &&
                SameCorner(left.NorthWest, right.NorthWest) &&
                SameCorner(left.NorthEast, right.NorthEast);
        }

        private static bool SameCorner(MapCornerSample left,
            MapCornerSample right)
        {
            return left != null && right != null &&
                left.Elevation == right.Elevation &&
                left.CliffLevel == right.CliffLevel;
        }

        private static bool QuickBasemapAvailable(string terrainFingerprint,
            MapTerrainBasemap descriptor)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(terrainFingerprint) ||
                    descriptor == null || descriptor.Route !=
                        TerrainBasemapBuilder.Route(terrainFingerprint) ||
                    descriptor.RendererVersion !=
                        TerrainBasemapBuilder.RendererVersion ||
                    descriptor.Width <= 0 || descriptor.Height <= 0 ||
                    descriptor.Width > 8192 || descriptor.Height > 8192 ||
                    descriptor.MetersPerPixel !=
                        TerrainBasemapBuilder.OverviewMetersPerPixel ||
                    descriptor.DetailMetersPerPixel !=
                        TerrainBasemapBuilder.MetersPerPixel ||
                    descriptor.DetailWidth != descriptor.Width * 2 ||
                    descriptor.DetailHeight != descriptor.Height * 2 ||
                    descriptor.TilePixels != TerrainBasemapBuilder.TilePixels ||
                    descriptor.TileColumns <= 0 || descriptor.TileRows <= 0 ||
                    descriptor.Tiles == null || descriptor.Tiles.Count !=
                        descriptor.TileColumns * descriptor.TileRows ||
                    descriptor.CloseTerrain == null ||
                    descriptor.CloseTerrain.Route !=
                        TerrainBasemapBuilder.CloseRoute(terrainFingerprint) ||
                    descriptor.CloseTerrain.RecordBytes !=
                        TerrainBasemapBuilder.CloseRecordBytes ||
                    descriptor.CloseTerrain.Profiles == null ||
                    descriptor.CloseTerrain.Profiles.Count == 0 ||
                    descriptor.FlattenVolumes == null)
                    return false;
                FileInfo overview = new FileInfo(
                    TerrainBasemapBuilder.CachePath(terrainFingerprint));
                if (!overview.Exists || overview.Length <= 0) return false;
                foreach (MapTerrainBasemapTile tile in descriptor.Tiles)
                {
                    if (tile == null || tile.Column < 0 || tile.Row < 0 ||
                        tile.Column >= descriptor.TileColumns ||
                        tile.Row >= descriptor.TileRows || tile.Route !=
                            TerrainBasemapBuilder.TileRoute(terrainFingerprint,
                                tile.Column, tile.Row)) return false;
                    FileInfo file = new FileInfo(
                        TerrainBasemapBuilder.TileCachePath(terrainFingerprint,
                            tile.Column, tile.Row));
                    if (!file.Exists || file.Length <= 0) return false;
                }
                FileInfo close = new FileInfo(
                    TerrainBasemapBuilder.CloseCachePath(terrainFingerprint));
                if (!close.Exists || close.Length !=
                    descriptor.CloseTerrain.ByteLength) return false;
                return true;
            }
            catch { return false; }
        }

        private static void SaveTerrainBootstrapIndex(
            WorldMapStaticData data)
        {
            if (data == null ||
                String.IsNullOrWhiteSpace(data.TerrainRecordFingerprint) ||
                String.IsNullOrWhiteSpace(data.TerrainFingerprint)) return;
            try
            {
                WorldMapSegmentCache.WriteJsonGzipAtomic(
                    TerrainBootstrapIndexPath(data.TerrainRecordFingerprint),
                    new WorldMapTerrainBootstrapIndex
                    {
                        SchemaVersion = 1,
                        TerrainRecordFingerprint =
                            data.TerrainRecordFingerprint,
                        TerrainFingerprint = data.TerrainFingerprint
                    });
            }
            catch { }
        }

        private static bool TryLoadStaticCache(string terrainFingerprint,
            string installationFingerprint, CancellationToken cancellation,
            ScanManifestReader<WorldMapStaticCacheRecord> records,
            out WorldMapStaticData data)
        {
            data = null;
            string recordPath = StaticRecordPath(terrainFingerprint);
            string scenePath = StaticScenePath(terrainFingerprint);
            if (!File.Exists(recordPath) || !File.Exists(scenePath)) return false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapStaticCacheRecord record =
                    records.Read(recordPath);
                if (record == null ||
                    record.CacheSchemaVersion != StaticSegmentCacheSchemaVersion ||
                    !String.Equals(record.TerrainFingerprint,
                        terrainFingerprint, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(record.InstallationFingerprint,
                        installationFingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    record.World == null || record.TerrainBasemap == null ||
                    record.TerrainCells == null ||
                    record.TerrainSurfaceProfiles == null ||
                    String.IsNullOrWhiteSpace(record.AssetSceneSha256) ||
                    !String.Equals(WorldMapUtilities.Sha256File(scenePath),
                        record.AssetSceneSha256,
                        StringComparison.OrdinalIgnoreCase)) return false;
                string basemapPath;
                if (!TerrainBasemapBuilder.Validate(terrainFingerprint,
                    record.TerrainBasemap, out basemapPath)) return false;
                MapWorldAssetScene scene =
                    WorldMapSegmentCache.ReadScene(scenePath);
                if (scene == null || scene.PersistentHarvestableCount != 0)
                    return false;
                data = new WorldMapStaticData
                {
                    TerrainRecordFingerprint =
                        record.TerrainRecordFingerprint,
                    TerrainFingerprint = terrainFingerprint,
                    InstallationFingerprint = installationFingerprint,
                    World = record.World,
                    Basemap = record.TerrainBasemap,
                    Cells = record.TerrainCells,
                    Profiles = record.TerrainSurfaceProfiles,
                    Coverage = record.Coverage ?? new List<MapCoverage>(),
                    Warnings = record.Warnings ?? new List<string>(),
                    AssetScene = scene,
                    FromCache = true
                };
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        private static WorldMapStaticData BuildStaticData(string gameRoot,
            OfflineTerrainLayout terrain, WorldMapInstalledSources installed,
            string terrainFingerprint, long seed,
            IDictionary<int, string> worldNames,
            CancellationToken cancellation,
            Action<WorldMapScanProgress> report)
        {
            TerrainWaterCatalog terrainWaters = new TerrainWaterCatalog();
            Report(report, 4, 10, 13, "terrain-surface",
                "RECONSTRUCTING GAME TERRAIN",
                "No verified terrain segment exists; decoding installed tile surfaces once.");
            // Both jobs read the same immutable cell layout. Water and
            // templates share the parsed sidecars, while raw height/material
            // fields use independent compiled TILE streams.
            bool overlap = Environment.ProcessorCount >= 8;
            MapWorldAssetScene staticScene = null;
            Action templates = delegate
            {
                int start = overlap ? 13 : 20;
                Report(report, 4, 10, start, "terrain-assets",
                    "COMPILING AUTHORED WORLD ASSETS",
                    "Decoding reusable tile surfaces, water and nested prefabs.");
                staticScene = WorldAssetSceneBuilder.Build(
                    gameRoot, installed.WorldAssets, installed.TerrainCatalog,
                    terrain.RenderCells, null, cancellation,
                    delegate(int completed, int total)
                    {
                        int percent = start + (int)Math.Round(Math.Max(0,
                            Math.Min(1, total == 0 ? 1.0 :
                                (double)completed / total)) * (23 - start));
                        Report(report, 4, 10, percent, "terrain-assets",
                            "COMPILING AUTHORED WORLD ASSETS",
                            completed.ToString("N0", CultureInfo.InvariantCulture) +
                            " / " + total.ToString("N0", CultureInfo.InvariantCulture) +
                            " installed templates decoded.");
                    }, water: terrainWaters, verifiedScene: installed.WorldAssetSourceFingerprint);
            };
            OfflineTerrainSurfaceResult terrainSurface;
            if (overlap)
                terrainSurface = ReadInParallel(() => TerrainTileSurfaceDecoder.Decode(
                    installed.TerrainCatalog, terrain.RenderCells, cancellation, null),
                    templates, cancellation);
            else
            {
                terrainSurface = TerrainTileSurfaceDecoder.Decode(installed.TerrainCatalog,
                    terrain.RenderCells, cancellation,
                    delegate(int completed, int total)
                    {
                        int percent = 13 + (int)Math.Round(Math.Max(0,
                            Math.Min(1, total == 0 ? 1.0 :
                                (double)completed / total)) * 7);
                        Report(report, 4, 10, percent, "terrain-surface",
                            "RECONSTRUCTING GAME TERRAIN",
                            completed.ToString("N0", CultureInfo.InvariantCulture) +
                            " / " + total.ToString("N0", CultureInfo.InvariantCulture) +
                            " reusable tile surfaces decoded.");
                    });
                templates();
            }
            terrainWaters.BindWorld(terrain.RenderCells, seed, true);
            List<MapBasemapLiquidPlacement> liquids =
                WorldAssetSceneBuilder.BuildBasemapLiquids(staticScene,
                    terrain.RenderCells, installed.WorldAssets, terrainWaters,
                    cancellation);
            Report(report, 4, 10, 24, "terrain-basemap",
                "COMPOSING ONE-METER TERRAIN TILES",
                "Building this terrain generation once; later saves reuse it.");
            TerrainBasemapBuildResult basemap = TerrainBasemapBuilder.Build(
                terrain, terrainSurface, installed.TerrainMaterials,
                terrainWaters, liquids, terrainFingerprint, cancellation,
                delegate(int completed, int total)
                {
                    int percent = 24 + (int)Math.Round(Math.Max(0,
                        Math.Min(1, total == 0 ? 1.0 :
                            (double)completed / total)) * 21);
                    Report(report, 4, 10, percent, "terrain-basemap",
                        "COMPOSING ONE-METER TERRAIN TILES",
                        completed.ToString("N0", CultureInfo.InvariantCulture) +
                        " / " + total.ToString("N0", CultureInfo.InvariantCulture) +
                        " raster rows and tiles completed.");
                });
            HashSet<string> decoded = new HashSet<string>(
                terrainSurface.Profiles.Select(value => value.Id),
                StringComparer.OrdinalIgnoreCase);
            List<MapCoverage> coverage = new List<MapCoverage>
            {
                new MapCoverage
                {
                    Key = "terrain",
                    State = terrainSurface.MissingProfileCount == 0
                        ? "OFFLINE CARTOGRAPHIC BASEMAP"
                        : "PARTIAL RAW GAME TERRAIN",
                    Explanation = "Exact saved terrain and installed TILE data are retained independently of dynamic save generations.",
                    AvailableCount = terrain.RenderCells.Count,
                    MappedCount = terrainSurface.MissingProfileCount == 0
                        ? terrain.RenderCells.Count : terrain.RenderCells.Count(
                            cell => decoded.Contains(cell.SurfaceChunkRef))
                },
                new MapCoverage
                {
                    Key = "world_assets",
                    State = staticScene.MissingDefinitionCount == 0
                        ? "INSTALLED ASSET SCENE" : "ASSET SCENE WITH PROXIES",
                    Explanation = "Immutable installed tile and prefab templates are cached separately from saved Harvestables.",
                    AvailableCount = staticScene.TemplatePlacementCount,
                    MappedCount = staticScene.TemplatePlacementCount
                }
            };
            List<string> warnings = new List<string>(terrainSurface.Warnings ??
                new List<string>());
            warnings.AddRange(staticScene.Warnings ?? new List<string>());
            MapTerrainMaterialCatalog material =
                installed.TerrainMaterials.Describe();
            if (!String.IsNullOrWhiteSpace(material.Error))
                warnings.Add("Terrain palette notice: " + material.Error);
            WorldMapStaticData data = new WorldMapStaticData
            {
                TerrainRecordFingerprint = terrain.RecordFingerprint,
                TerrainFingerprint = terrainFingerprint,
                InstallationFingerprint = installed.InstallationKey,
                World = new MapWorldDefinition
                {
                    Id = OverworldId,
                    Name = WorldStorage.ResolveName(worldNames, OverworldId),
                    Kind = "OVERWORLD", Seed = seed,
                    CellSize = WorldMapContract.CellSize,
                    Padding = terrain.Padding, Bounds = terrain.SerializedBounds,
                    Origin = new MapVector3
                    {
                        X = terrain.SerializedBounds.XMin *
                            WorldMapContract.CellSize,
                        Y = terrain.SerializedBounds.YMin *
                            WorldMapContract.CellSize, Z = 0
                    },
                    CoordinateSystem = "SCRAP MECHANIC WORLD XYZ · NORTH +Y"
                },
                Basemap = basemap.Descriptor,
                Cells = terrain.RenderCells,
                Profiles = terrainSurface.Profiles,
                Coverage = coverage,
                Warnings = warnings,
                AssetScene = staticScene,
                FromCache = false
            };
            terrainSurface.RawProfiles.Clear();
            terrainSurface.RawProfiles = null;
            SaveStaticCache(data);
            return data;
        }

        private static void SaveStaticCache(WorldMapStaticData data)
        {
            string scenePath = StaticScenePath(data.TerrainFingerprint);
            WorldMapSegmentCache.WriteSceneAtomic(scenePath, data.AssetScene);
            WorldMapStaticCacheRecord record = new WorldMapStaticCacheRecord
            {
                CacheSchemaVersion = StaticSegmentCacheSchemaVersion,
                TerrainRecordFingerprint = data.TerrainRecordFingerprint,
                TerrainFingerprint = data.TerrainFingerprint,
                InstallationFingerprint = data.InstallationFingerprint,
                World = data.World, TerrainBasemap = data.Basemap,
                TerrainCells = data.Cells,
                TerrainSurfaceProfiles = data.Profiles,
                Coverage = data.Coverage,
                Warnings = data.Warnings,
                AssetSceneSha256 = WorldMapUtilities.Sha256File(scenePath)
            };
            WorldMapSegmentCache.WriteJsonGzipAtomic(
                StaticRecordPath(data.TerrainFingerprint), record);
        }

        private sealed class PersistentSegment
        {
            internal WorldMapDynamicCacheRecord Record;
            internal MapWorldAssetScene Scene;
        }

        private static PersistentSegment ReadPersistentSegment(string path,
            string fingerprint, string terrainFingerprint,
            CancellationToken cancellation,
            ScanManifestReader<WorldMapDynamicCacheRecord> records)
        {
            string recordPath = DynamicRecordPath(fingerprint);
            string scenePath = DynamicScenePath(fingerprint);
            if (!File.Exists(recordPath) || !File.Exists(scenePath)) return null;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapDynamicCacheRecord record =
                    records.Read(recordPath);
                if (record == null ||
                    record.CacheSchemaVersion != DynamicSegmentCacheSchemaVersion ||
                    !String.Equals(Path.GetFullPath(path), record.SourcePath,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(fingerprint, record.DynamicFingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(terrainFingerprint,
                        record.TerrainFingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    record.Snapshot == null ||
                    String.IsNullOrWhiteSpace(record.PersistentSceneSha256) ||
                    !String.Equals(WorldMapUtilities.Sha256File(scenePath),
                        record.PersistentSceneSha256,
                        StringComparison.OrdinalIgnoreCase)) return null;
                MapWorldAssetScene scene = WorldMapSegmentCache.ReadScene(scenePath);
                if (scene == null || record != records.Read(recordPath) ||
                    !String.Equals(WorldMapUtilities.Sha256File(scenePath),
                        record.PersistentSceneSha256,
                        StringComparison.OrdinalIgnoreCase)) return null;
                return new PersistentSegment { Record = record, Scene = scene };
            }
            catch (OperationCanceledException) { throw; }
            catch { return null; }
        }

        private static void BindSavedTileState(string path, MapWorldAssetScene scene,
            WorldMapStaticData terrain, CancellationToken cancellation)
        {
            var state = OfflineTileState.Read(path, OverworldId, cancellation);
            state.BindOverworld(scene, terrain.Cells);
            WorldAssetSceneBuilder.BindMotion(scene, terrain.Cells, terrain.Basemap, state, null, cancellation);
        }

        private static bool TryLoadDynamicCache(string path,
            string fingerprint, string terrainFingerprint,
            string installationFingerprint, WorldMapStaticData staticData,
            CancellationToken cancellation, PersistentSegment persistent,
            out WorldMapScanData data)
        {
            data = null;
            if (persistent == null) return false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapDynamicCacheRecord record = persistent.Record;
                MapWorldAssetScene scene = WorldMapSegmentCache.CloneStatic(
                    staticData.AssetScene);
                WorldMapSegmentCache.MergePersistent(scene, persistent.Scene);
                BindSavedTileState(path, scene, staticData, cancellation);
                MapBaseSnapshot snapshot = record.Snapshot;
                snapshot.World = staticData.World;
                snapshot.TerrainBasemap = staticData.Basemap;
                snapshot.TerrainCells = staticData.Cells;
                snapshot.TerrainSurfaceProfiles = staticData.Profiles;
                snapshot.Coverage = (staticData.Coverage ??
                    new List<MapCoverage>()).Concat(snapshot.Coverage ??
                        new List<MapCoverage>()).ToList();
                Dictionary<string, MapLayerSnapshot> layers = snapshot.Layers
                    .ToDictionary(value => value.Key,
                        StringComparer.OrdinalIgnoreCase);
                foreach (MapEntity entity in WorldAssetSceneBuilder.BuildSummaries(
                    scene, staticData.Cells, record.GameTick))
                    layers[entity.Layer].Entities.Add(entity);
                Dictionary<string, MapEntityDetail> details =
                    (record.Details ?? new List<MapEntityDetail>())
                    .Where(value => value != null &&
                        !String.IsNullOrEmpty(value.StableId))
                    .ToDictionary(value => value.StableId,
                        StringComparer.OrdinalIgnoreCase);
                data = BuildData(path, fingerprint, terrainFingerprint,
                    installationFingerprint, true, 0, snapshot, details, scene);
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        private static bool TryLoadBootstrapCache(string path,
            string fingerprint, string terrainFingerprint,
            string installationFingerprint, CancellationToken cancellation,
            ScanManifestReader<WorldMapStaticCacheRecord> staticRecords,
            ScanManifestReader<WorldMapDynamicCacheRecord> dynamicRecords,
            out WorldMapScanData data)
        {
            data = null;
            string staticPath = StaticRecordPath(terrainFingerprint);
            string dynamicPath = DynamicRecordPath(fingerprint);
            if (!File.Exists(staticPath) || !File.Exists(dynamicPath))
                return false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapStaticCacheRecord terrain =
                    staticRecords.Read(staticPath);
                if (terrain == null ||
                    terrain.CacheSchemaVersion != StaticSegmentCacheSchemaVersion ||
                    !String.Equals(terrain.TerrainFingerprint,
                        terrainFingerprint, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(terrain.InstallationFingerprint,
                        installationFingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    terrain.World == null || terrain.TerrainBasemap == null ||
                    terrain.TerrainCells == null ||
                    terrain.TerrainSurfaceProfiles == null) return false;

                bool validated = false;
                WorldMapDynamicCacheRecord dynamic = ReadInParallel(
                    () => dynamicRecords.Read(dynamicPath), delegate
                {
                    string basemapPath;
                    validated = TerrainBasemapBuilder.Validate(terrainFingerprint,
                        terrain.TerrainBasemap, out basemapPath);
                }, cancellation);
                if (!validated || dynamic == null ||
                    dynamic.CacheSchemaVersion != DynamicSegmentCacheSchemaVersion ||
                    !String.Equals(dynamic.DynamicFingerprint, fingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(dynamic.TerrainFingerprint,
                        terrainFingerprint, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(Path.GetFullPath(path), dynamic.SourcePath,
                        StringComparison.OrdinalIgnoreCase) ||
                    dynamic.Snapshot == null) return false;
                // Bootstrap and final publication share immutable decoded
                // records, never the lists that receive static summaries.
                MapBaseSnapshot snapshot = CompactDynamicSnapshot(dynamic.Snapshot);
                snapshot.World = terrain.World;
                snapshot.TerrainBasemap = terrain.TerrainBasemap;
                snapshot.TerrainCells = terrain.TerrainCells;
                snapshot.TerrainSurfaceProfiles =
                    terrain.TerrainSurfaceProfiles;
                snapshot.Coverage = (terrain.Coverage ??
                    new List<MapCoverage>()).Concat(snapshot.Coverage ??
                        new List<MapCoverage>()).ToList();
                Dictionary<string, MapEntityDetail> details =
                    (dynamic.Details ?? new List<MapEntityDetail>())
                    .Where(value => value != null &&
                        !String.IsNullOrEmpty(value.StableId))
                    .ToDictionary(value => value.StableId,
                        StringComparer.OrdinalIgnoreCase);
                data = BuildData(path, fingerprint, terrainFingerprint,
                    installationFingerprint, true, 0, snapshot, details, null);
                data.BootstrapOnly = true;
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        private static bool TryLoadTerrainBootstrap(string path,
            string fingerprint, string terrainFingerprint,
            string installationFingerprint, long saveVersion,
            CancellationToken cancellation,
            ScanManifestReader<WorldMapStaticCacheRecord> records,
            out WorldMapScanData data)
        {
            data = null;
            string staticPath = StaticRecordPath(terrainFingerprint);
            string scenePath = StaticScenePath(terrainFingerprint);
            if (!File.Exists(staticPath) || !File.Exists(scenePath)) return false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapStaticCacheRecord terrain =
                    records.Read(staticPath);
                if (terrain == null ||
                    terrain.CacheSchemaVersion != StaticSegmentCacheSchemaVersion ||
                    !String.Equals(terrain.TerrainFingerprint,
                        terrainFingerprint, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(terrain.InstallationFingerprint,
                        installationFingerprint,
                        StringComparison.OrdinalIgnoreCase) ||
                    terrain.World == null || terrain.TerrainBasemap == null ||
                    terrain.TerrainCells == null ||
                    terrain.TerrainSurfaceProfiles == null ||
                    String.IsNullOrWhiteSpace(terrain.AssetSceneSha256) ||
                    !String.Equals(WorldMapUtilities.Sha256File(scenePath),
                        terrain.AssetSceneSha256,
                        StringComparison.OrdinalIgnoreCase)) return false;
                string basemapPath;
                if (!TerrainBasemapBuilder.Validate(terrainFingerprint,
                    terrain.TerrainBasemap, out basemapPath)) return false;
                MapBaseSnapshot snapshot = new MapBaseSnapshot
                {
                    SchemaVersion = WorldMapContract.SchemaVersion,
                    SnapshotId = "terrain-" + ShortHash(fingerprint),
                    SourceMode = "OFFLINE SAVE · MARKERS LOADING",
                    SaveFingerprint = fingerprint,
                    GameVersion = "SAVE VERSION " + saveVersion.ToString(
                        CultureInfo.InvariantCulture),
                    SteamBuildId = String.Empty,
                    CreatedUtc = DateTime.UtcNow.ToString("o",
                        CultureInfo.InvariantCulture),
                    TerrainFidelity =
                        "1 METER TILED BASEMAP · SAVE LAYERS LOADING",
                    World = terrain.World,
                    TerrainBasemap = terrain.TerrainBasemap,
                    TerrainCells = terrain.TerrainCells,
                    TerrainSurfaceProfiles = terrain.TerrainSurfaceProfiles,
                    Layers = NewLayers(),
                    Coverage = new List<MapCoverage>(terrain.Coverage ??
                        new List<MapCoverage>()),
                    Warnings = (terrain.Warnings ?? new List<string>()).Concat(
                        new[] { "Dynamic save markers are still loading; verified terrain remains interactive." }).ToList()
                };
                data = BuildData(path, fingerprint, terrainFingerprint,
                    installationFingerprint, true, 0, snapshot,
                    new Dictionary<string, MapEntityDetail>(
                        StringComparer.OrdinalIgnoreCase), null);
                data.BootstrapOnly = true;
                data.Generation = 2;
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        private static void SaveDynamicCache(WorldMapScanData data)
        {
            string scenePath = DynamicScenePath(data.Fingerprint);
            WorldMapSegmentCache.WriteSceneAtomic(scenePath,
                WorldMapSegmentCache.ExtractPersistent(data.AssetScene));
            MapBaseSnapshot compact = CompactDynamicSnapshot(data.Snapshot);
            long gameTick = compact.Layers.SelectMany(value => value.Entities ??
                new List<MapEntity>()).Select(value => value.SourceRevision)
                .DefaultIfEmpty(0).Max();
            WorldMapDynamicCacheRecord record = new WorldMapDynamicCacheRecord
            {
                CacheSchemaVersion = DynamicSegmentCacheSchemaVersion,
                SourcePath = Path.GetFullPath(data.SourcePath),
                DynamicFingerprint = data.Fingerprint,
                TerrainFingerprint = data.TerrainFingerprint,
                GameTick = gameTick,
                Snapshot = compact,
                Details = data.Details.Values.OrderBy(value => value.StableId,
                    StringComparer.Ordinal).ToList(),
                PersistentSceneSha256 = WorldMapUtilities.Sha256File(scenePath)
            };
            WorldMapSegmentCache.WriteJsonGzipAtomic(
                DynamicRecordPath(data.Fingerprint), record);
        }

        private static MapBaseSnapshot CompactDynamicSnapshot(
            MapBaseSnapshot source)
        {
            HashSet<string> staticLayers = new HashSet<string>(new[]
            { "vegetation", "rocks", "structures", "roads", "ground" },
                StringComparer.OrdinalIgnoreCase);
            List<MapLayerSnapshot> layers = (source.Layers ??
                new List<MapLayerSnapshot>()).Select(value =>
                new MapLayerSnapshot
                {
                    Key = value.Key, Coverage = value.Coverage,
                    Explanation = value.Explanation,
                    Entities = staticLayers.Contains(value.Key)
                        ? new List<MapEntity>()
                        : new List<MapEntity>(value.Entities ??
                            new List<MapEntity>())
                }).ToList();
            return new MapBaseSnapshot
            {
                SchemaVersion = source.SchemaVersion,
                SnapshotId = source.SnapshotId,
                SourceMode = source.SourceMode,
                SaveFingerprint = source.SaveFingerprint,
                DatabaseFingerprint = source.DatabaseFingerprint,
                LegacyMapOnly = source.LegacyMapOnly,
                GameVersion = source.GameVersion,
                SteamBuildId = source.SteamBuildId,
                CreatedUtc = source.CreatedUtc,
                TerrainFidelity = source.TerrainFidelity,
                UnitSeedIcons = source.UnitSeedIcons == null
                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(source.UnitSeedIcons,
                        StringComparer.Ordinal),
                Layers = layers,
                Coverage = (source.Coverage ?? new List<MapCoverage>())
                    .Where(value => !String.Equals(value.Key, "terrain",
                        StringComparison.OrdinalIgnoreCase) &&
                        !String.Equals(value.Key, "world_assets",
                            StringComparison.OrdinalIgnoreCase)).ToList(),
                Warnings = source.Warnings
            };
        }

        private static WorldMapDynamicTasks StartDynamicTasks(string path,
            long gameTick, long saveVersion, CancellationToken cancellation,
            Action<WorldMapScanProgress> report)
        {
            TaskCreationOptions options = TaskCreationOptions.LongRunning;
            return new WorldMapDynamicTasks
            {
                Creations = Task.Factory.StartNew(delegate
                {
                    return new CreationCleaner.MapReader().Read(path, OverworldId, cancellation,
                        delegate(CreationScanProgress value)
                        {
                            int percent = 46 + (int)Math.Round(Math.Max(0,
                                Math.Min(100, value.OverallPercent)) * .17);
                            Report(report, 5, 10, percent, "creations",
                                value.StageLabel, value.Message);
                        });
                }, cancellation, options, TaskScheduler.Default),
                Activity = Task.Factory.StartNew(delegate
                {
                    cancellation.ThrowIfCancellationRequested();
                    return saveVersion == 26 ? OfflineLegacyStorage.Drops(path, false, cancellation) :
                        RaidService.Analyze(path);
                }, cancellation, options, TaskScheduler.Default),
                Additional = Task.Factory.StartNew(delegate
                {
                    List<MapLayerSnapshot> layers = NewLayers();
                    Dictionary<string, MapLayerSnapshot> byKey =
                        layers.ToDictionary(value => value.Key,
                            StringComparer.OrdinalIgnoreCase);
                    Dictionary<string, MapEntityDetail> details =
                        new Dictionary<string, MapEntityDetail>(
                            StringComparer.OrdinalIgnoreCase);
                    Dictionary<string, string> unitSeedIcons =
                        new Dictionary<string, string>(StringComparer.Ordinal);
                    ReadAdditionalRecords(path, gameTick, byKey, details,
                        unitSeedIcons, cancellation);
                    return new WorldMapAdditionalRecords
                    {
                        Layers = layers,
                        Details = details,
                        UnitSeedIcons = unitSeedIcons
                    };
                }, cancellation, options, TaskScheduler.Default)
            };
        }

        private static T Result<T>(Task<T> task)
        {
            try { return task.Result; }
            catch (AggregateException error)
            {
                Exception value = error.Flatten().InnerExceptions.FirstOrDefault();
                if (value is OperationCanceledException)
                    throw (OperationCanceledException)value;
                throw value ?? error;
            }
        }

        private static void MergeAdditional(WorldMapAdditionalRecords source,
            IDictionary<string, MapLayerSnapshot> layers,
            IDictionary<string, MapEntityDetail> details)
        {
            foreach (MapLayerSnapshot layer in source.Layers ??
                new List<MapLayerSnapshot>())
                if (layers.ContainsKey(layer.Key))
                    layers[layer.Key].Entities.AddRange(layer.Entities ??
                        new List<MapEntity>());
            foreach (KeyValuePair<string, MapEntityDetail> pair in
                source.Details ?? new Dictionary<string, MapEntityDetail>())
                details[pair.Key] = pair.Value;
        }

        private static string ValidatePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Select a survival save before opening World Map.");
            string full = Path.GetFullPath(path);
            if (!File.Exists(full))
                throw new FileNotFoundException("The selected save no longer exists.", full);
            if (!String.Equals(Path.GetExtension(full), ".db",
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("World Map accepts Scrap Mechanic .db saves only.");
            return full;
        }

        private static string BuildFingerprint(string path,
            string terrainCatalogFingerprint, string materialFingerprint,
            string worldAssetCatalogFingerprint,
            string worldAssetSourceFingerprint)
        {
            return Path.GetFullPath(path).ToUpperInvariant() + "|" +
                CreationCleaner.Fingerprint(path) + "|TERRAIN|" +
                (terrainCatalogFingerprint ?? String.Empty) + "|MATERIALS|" +
                (materialFingerprint ?? String.Empty) + "|BASEMAP|" +
                TerrainBasemapBuilder.RendererVersion + "|" +
                TerrainBasemapBuilder.MetersPerPixel.ToString(
                    CultureInfo.InvariantCulture) + "|WORLD-ASSETS|" +
                (worldAssetCatalogFingerprint ?? String.Empty) + "|" +
                (worldAssetSourceFingerprint ?? String.Empty);
        }

        private static List<MapLayerSnapshot> NewLayers()
        {
            return new List<MapLayerSnapshot>
            {
                Layer("landmarks", "REGISTERED SITES", "Installed POI registrations matched to saved tile footprints; centres are navigation targets, not doorways."),
                Layer("beacons", "SAVED BEACONS", "Saved beacon registry resolved to current physical shapes."),
                Layer("portals", "PORTAL ENDPOINTS", "Saved entrances with verified coordinates, connections and marked cell-centre fallbacks."),
                Layer("creations", "SAVE-DERIVED", "Joint-grouped physical creations from World Creation Cleaner."),
                Layer("loose", "SAVE-DERIVED", "Loose physical parts and registered salvage bodies."),
                Layer("drops", "SAVE-DERIVED", "Decoded loose inventory pickups with cell-verified save transforms."),
                Layer("raids", "SAVE-DERIVED", "Persisted scheduled or active raid centers."),
                Layer("robots", "SAVED RECORDS", "Persistent Unit rows; not live-world coverage."),
                Layer("vegetation", "INSTALLED + SAVED", "Trees, bushes, crops, and foliage from current saved harvestables and authored assets."),
                Layer("rocks", "INSTALLED + SAVED", "Rocks, cliffs, minerals, and breakable resource objects."),
                Layer("structures", "INSTALLED", "Authored structures, props, kinematics, and blueprint footprints."),
                Layer("roads", "INSTALLED", "Authored roads, markings, and environmental decals."),
                Layer("ground", "INSTALLED ASSETS", "Authored ground-level assets; procedural environment clutter is intentionally hidden."),
                Layer("voxel", "SAVED CHUNKS", "Saved voxel chunks with changed samples or unrecognised data. Empty delta masks are omitted.")
            };
        }

        private static MapLayerSnapshot Layer(string key, string coverage,
            string explanation)
        {
            return new MapLayerSnapshot
            {
                Key = key,
                Coverage = coverage,
                Explanation = explanation,
                Entities = new List<MapEntity>()
            };
        }

        private static MapEntity CreationEntity(CreationInfo creation,
            string layer, long revision)
        {
            double footprint = Math.Max(2.0,
                Math.Min(48.0, Math.Sqrt(Math.Max(1.0,
                    creation.BlockCount + creation.PartCount + creation.WedgeCount))));
            MapEntity entity = Entity(layer, creation.Key, revision,
                creation.EntityKind, creation.Classification,
                creation.RepresentativeUuid, creation.Name,
                creation.Position.X, creation.Position.Y, creation.Position.Z,
                footprint, footprint,
                Math.Max(2.0, Math.Min(32.0, creation.BodyCount * 2.0)),
                creation.WorldId, creation.Confidence,
                "WORLD CREATION CLEANER", creation.Key);
            if (creation.PhysicalGeometryShapeCount > 0 &&
                Finite(creation.PhysicalBoundsMinimum) &&
                Finite(creation.PhysicalBoundsMaximum))
            {
                PositionInfo minimum = creation.PhysicalBoundsMinimum;
                PositionInfo maximum = creation.PhysicalBoundsMaximum;
                entity.Position = new MapVector3
                {
                    X = (minimum.X + maximum.X) * .5,
                    Y = (minimum.Y + maximum.Y) * .5,
                    Z = (minimum.Z + maximum.Z) * .5
                };
                entity.Bounds = new MapBounds3
                {
                    Minimum = new MapVector3
                    { X = minimum.X, Y = minimum.Y, Z = minimum.Z },
                    Maximum = new MapVector3
                    { X = maximum.X, Y = maximum.Y, Z = maximum.Z }
                };
                entity.CellX = WorldMapCoordinates.WorldToCell(
                    entity.Position.X);
                entity.CellY = WorldMapCoordinates.WorldToCell(
                    entity.Position.Y);
                entity.Confidence = creation.PhysicalGeometryOmittedCount == 0
                    ? creation.Confidence + " · EXACT SHAPE BOUNDS"
                    : creation.Confidence + " · PARTIAL SHAPE BOUNDS";
                if (creation.PhysicalGeometryOmittedCount == 0 &&
                    creation.PhysicalGeometryShapeCount + creation.NonVisualShapeCount == creation.ShapeCount)
                    entity.AssetRef = "EXACT_PHYSICAL";
            }
            else if (creation.NonVisualShapeCount > 0 && creation.NonVisualShapeCount == creation.ShapeCount)
            {
                entity.AssetRef = "NONVISUAL";
                entity.Confidence = "HIDDEN GAME COLLISION";
            }
            return entity;
        }

        private static MapEntityDetail CreationDetail(CreationInfo creation,
            MapEntity entity)
        {
            Dictionary<string, string> fields = BaseFields(entity);
            fields["Classification"] = creation.Classification;
            fields["Blocks"] = creation.BlockCount.ToString("N0", CultureInfo.InvariantCulture);
            fields["Wedges"] = creation.WedgeCount.ToString("N0", CultureInfo.InvariantCulture);
            fields["Placed parts"] = creation.PartCount.ToString("N0", CultureInfo.InvariantCulture);
            fields["Bodies / joints"] = creation.BodyCount.ToString(CultureInfo.InvariantCulture) +
                " / " + creation.JointCount.ToString(CultureInfo.InvariantCulture);
            fields["Stored items"] = creation.StoredItemQuantity.ToString("N0", CultureInfo.InvariantCulture);
            fields["Rendered shapes"] = creation.PhysicalGeometryShapeCount
                .ToString("N0", CultureInfo.InvariantCulture) + " / " +
                creation.ShapeCount.ToString("N0",
                    CultureInfo.InvariantCulture);
            if (creation.NonVisualShapeCount > 0)
                fields["Hidden by game"] = creation.NonVisualShapeCount.ToString("N0", CultureInfo.InvariantCulture);
            if (creation.PhysicalGeometryOmittedCount > 0)
                fields["Omitted geometry"] =
                    creation.PhysicalGeometryOmittedCount.ToString("N0",
                        CultureInfo.InvariantCulture);
            string composition = String.Join(", ", creation.Items.Take(8)
                .Select(item => item.Name + " ×" + item.Quantity.ToString("N0", CultureInfo.InvariantCulture)));
            if (!String.IsNullOrEmpty(composition)) fields["Build items"] = composition;
            fields["Protection"] = creation.CanDelete ? "Cleaner review required" : (creation.ProtectionReason ?? "Protected system");
            fields["Non-empty containers"] = creation.NonEmptyContainers.ToString(CultureInfo.InvariantCulture);
            fields["Occupied storage slots"] = creation.OccupiedStorageSlots.ToString(CultureInfo.InvariantCulture);
            var detail = Detail(entity, creation.Classification + " · " +
                creation.Confidence, fields, creation.SafetyEvidence);
            detail.Composition = creation.Items.Select(item => new MapCompositionItem {
                Uuid = item.Uuid, Name = item.Name, Quantity = item.Quantity, Kind = item.Kind }).ToList();
            return detail;
        }

        private static void AddDensity(
            IDictionary<string, DensityAccumulator> density,
            CreationInfo creation)
        {
            int cellX = WorldMapCoordinates.WorldToCell(creation.Position.X);
            int cellY = WorldMapCoordinates.WorldToCell(creation.Position.Y);
            string key = cellX.ToString(CultureInfo.InvariantCulture) + ":" +
                cellY.ToString(CultureInfo.InvariantCulture);
            DensityAccumulator item;
            if (!density.TryGetValue(key, out item))
            {
                item = new DensityAccumulator { CellX = cellX, CellY = cellY };
                density[key] = item;
            }
            item.Count++;
            string family = creation.ObjectFamily ?? "ENVIRONMENT";
            int current;
            item.Families.TryGetValue(family, out current);
            item.Families[family] = current + 1;
        }

        private static MapEntity DensityEntity(DensityAccumulator value,
            long revision)
        {
            MapVector3 center = WorldMapCoordinates.CellCenter(
                value.CellX, value.CellY, 0);
            string name = value.Count.ToString("N0", CultureInfo.InvariantCulture) +
                " HARVESTABLES";
            return Entity("trees", "map:harvestables:" + value.CellX + ":" + value.CellY,
                revision, "NATURE", "CELL DENSITY", String.Empty, name,
                center.X, center.Y, 0, 56, 56, 4, OverworldId,
                "EXACT CELL · AGGREGATED", "HARVESTABLE TABLE", String.Empty);
        }

        private static MapEntityDetail DensityDetail(DensityAccumulator value,
            MapEntity entity)
        {
            Dictionary<string, string> fields = BaseFields(entity);
            fields["Objects in cell"] = value.Count.ToString("N0", CultureInfo.InvariantCulture);
            fields["Families"] = String.Join(", ", value.Families
                .OrderByDescending(pair => pair.Value)
                .Take(8)
                .Select(pair => pair.Key + " ×" + pair.Value));
            return Detail(entity,
                "Registered environment objects aggregated by exact save cell.",
                fields, new List<string>());
        }

        private static void AddActivity(AnalysisResult activity, long revision,
            IDictionary<string, MapLayerSnapshot> layers,
            IDictionary<string, MapEntityDetail> details, int selectedWorld = OverworldId)
        {
            foreach (DroppedItemInfo item in activity.DroppedItems)
            {
                if (item.WorldId != selectedWorld || !Finite(item.Position)) continue;
                MapEntity entity = Entity("drops", "map:drop:" + item.EntityId,
                    revision, "DROPPED ITEM", item.DropType, item.Uuid,
                    item.Name, item.Position.X, item.Position.Y, item.Position.Z,
                    2, 2, 2, item.WorldId,
                    "EXACT SAVE TRANSFORM · CELL VERIFIED",
                    "LOOSE PICKUP STORAGE",
                    "drop:" + item.EntityId);
                string icon;
                if (activity.DroppedItemIcons != null &&
                    activity.DroppedItemIcons.TryGetValue(item.Uuid ??
                        String.Empty, out icon))
                    entity.IconRef = icon ?? String.Empty;
                entity.DroppedItem = new MapDroppedItemPresentation
                {
                    Quantity = item.Quantity,
                    ValueScore = item.ValueScore,
                    ValueTier = item.ValueTier ?? String.Empty,
                    DropType = item.DropType ?? String.Empty,
                    RemainingSeconds = item.RemainingSeconds,
                    Expired = item.Expired,
                    Epic = item.Epic,
                    QuestItem = item.QuestItem,
                    LimitedLoot = item.LimitedLoot ?? String.Empty
                };
                layers["drops"].Entities.Add(entity);
                Dictionary<string, string> fields = BaseFields(entity);
                fields["Quantity"] = item.Quantity.ToString("N0", CultureInfo.InvariantCulture);
                fields[activity.SaveVersion == 26 ? "Saved lifetime" : "Expiry"] = item.Expired ? "PENDING WORLD CLEANUP" :
                    item.RemainingSeconds.ToString("N0", CultureInfo.InvariantCulture) + " seconds";
                fields["Value tier"] = item.ValueTier;
                details[entity.StableId] = Detail(entity, item.Description,
                    fields, new List<string>());
            }
            if (selectedWorld != OverworldId) return;
            foreach (RaidInfo raid in activity.Raids)
            {
                if (raid.Center == null || !Finite(raid.Center)) continue;
                MapEntity entity = Entity("raids", "map:raid:" + raid.Key,
                    revision, "RAID", raid.State, String.Empty,
                    "RAID " + raid.Number.ToString(CultureInfo.InvariantCulture) +
                    " · TIER " + raid.Tier.ToString(CultureInfo.InvariantCulture),
                    raid.Center.X, raid.Center.Y, raid.Center.Z,
                    256, 256, 12, OverworldId, "DECODED RAID CENTER",
                    "RAID MANAGER", raid.Key);
                long remainingTicks = Math.Max(0,
                    raid.TimeoutTick - raid.TickCounter);
                entity.Raid = new MapRaidPresentation
                {
                    State = raid.State,
                    Tier = raid.Tier,
                    ThreatValue = raid.ThreatValue,
                    MaximumThreatValue = raid.MaximumThreatValue,
                    PlannedEnemyCount = raid.PlannedEnemyCount,
                    SpawnGroups = raid.SpawnGroups,
                    LiveRaiderReferences = raid.LiveRaiderReferences,
                    TrackedCrops = raid.TrackedCrops,
                    NeedsSpawnPoints = raid.NeedsSpawnPoints,
                    LooksStuck = raid.LooksStuck,
                    HasStoredTimeout = raid.TimeoutTick > raid.TickCounter,
                    StoredTimeoutSeconds = remainingTicks / 40,
                    Enemies = (raid.Enemies ?? new List<EnemyInfo>())
                        .Select(item => new MapRaidRosterEntry
                        {
                            Name = item.Name,
                            Uuid = item.Uuid,
                            Quantity = item.Quantity
                        }).ToList(),
                    Crops = (raid.Crops ?? new List<EnemyInfo>())
                        .Select(item => new MapRaidRosterEntry
                        {
                            Name = item.Name,
                            Uuid = item.Uuid,
                            Quantity = item.Quantity
                        }).ToList()
                };
                layers["raids"].Entities.Add(entity);
                Dictionary<string, string> fields = BaseFields(entity);
                fields["State"] = raid.State;
                fields["Tier"] = raid.Tier.ToString(CultureInfo.InvariantCulture);
                fields["Threat"] = raid.ThreatValue.ToString(CultureInfo.InvariantCulture) +
                    " / " + raid.MaximumThreatValue.ToString(CultureInfo.InvariantCulture);
                fields["Planned robots"] = raid.PlannedEnemyCount.ToString("N0", CultureInfo.InvariantCulture);
                fields["Spawn groups"] = raid.SpawnGroups.ToString("N0", CultureInfo.InvariantCulture);
                fields["Live raiders"] = raid.LiveRaiderReferences.ToString("N0", CultureInfo.InvariantCulture);
                if (entity.Raid.HasStoredTimeout)
                    fields["Stored timeout"] = entity.Raid.StoredTimeoutSeconds
                        .ToString("N0", CultureInfo.InvariantCulture) + " seconds";
                if (entity.Raid.Enemies.Count > 0)
                    fields["Enemy roster"] = String.Join(", ",
                        entity.Raid.Enemies.Select(item => item.Name + " ×" +
                            item.Quantity.ToString("N0", CultureInfo.InvariantCulture)));
                if (entity.Raid.Crops.Count > 0)
                    fields["Target crops"] = String.Join(", ",
                        entity.Raid.Crops.Select(item => item.Name + " ×" +
                            item.Quantity.ToString("N0", CultureInfo.InvariantCulture)));
                details[entity.StableId] = Detail(entity,
                    "Persisted scheduled or active raid record.", fields,
                    raid.Notes ?? new List<string>());
            }
        }

        private static void ReadAdditionalRecords(string path, long revision,
            IDictionary<string, MapLayerSnapshot> layers,
            IDictionary<string, MapEntityDetail> details,
            IDictionary<string, string> unitSeedIcons,
            CancellationToken cancellation, int selectedWorld = OverworldId,
            OfflineWorldRegistry registry = null, WorldMapUnitCatalog installedUnits = null)
        {
            WorldMapUnitCatalog unitCatalog = installedUnits ?? WorldMapUnitCatalog.Build(
                GameInstallLocator.Find());
            Dictionary<string, SeedbotSeedDefinition> seedCatalog = selectedWorld == OverworldId
                ? BuildSeedbotSeedCatalog(unitSeedIcons) : null;
            List<MapEntity> unitEntities = new List<MapEntity>();
            Dictionary<uint, MapEntity> seedbots =
                new Dictionary<uint, MapEntity>();
            using (SqliteDatabase database = SqliteDatabase.OpenReadOnly(path))
            {
                long saveVersion, ignoredTick;
                database.ReadGameInfo(out saveVersion, out ignoredTick);
                try
                {
                    using (SqliteDatabase.SqliteStatement statement = database.Prepare(
                        "SELECT id,worldId,x,y,data FROM Unit WHERE worldId=? ORDER BY id"))
                    {
                        statement.BindInt64(1, selectedWorld);
                        int seen = 0;
                        while (statement.Read())
                        {
                            if ((seen++ & 255) == 0) cancellation.ThrowIfCancellationRequested();
                            int worldId = checked((int)statement.GetInt64(1));
                            if (worldId != selectedWorld) continue;
                            int cellX = checked((int)statement.GetInt64(2));
                            int cellY = checked((int)statement.GetInt64(3));
                            byte[] data = statement.GetBlob(4);
                            bool exactPosition;
                            PositionInfo position = UnitPosition(data, cellX, cellY, out exactPosition);
                            // Unit payloads use a 16-byte record header followed
                            // by a two-byte field prefix; the UUID begins at 18.
                            // The old generic map read from 20, shifting the UUID
                            // and making every saved unit look unknown.
                            string uuid = ReadUuid(data, 18);
                            long id = statement.GetInt64(0);
                            WorldMapUnitDefinition unit = unitCatalog.Find(uuid);
                            if (unit.CatalogKey == "unit_unknown")
                            {
                                // Keep a catalog-validated compatibility probe
                                // for saves from another binary schema. Never
                                // accept an arbitrary alternate byte sequence.
                                string alternateUuid = ReadUuid(data, 20);
                                WorldMapUnitDefinition alternate =
                                    unitCatalog.Find(alternateUuid);
                                if (alternate.CatalogKey != "unit_unknown")
                                {
                                    uuid = alternateUuid;
                                    unit = alternate;
                                }
                            }
                            double markerScale = Math.Max(.65,
                                Math.Min(1.4, unit.MarkerScale));
                            MapEntity entity = Entity("robots", "map:unit:" + id,
                                revision, "SAVED UNIT", unit.CatalogKey, uuid,
                                unit.Name, position.X, position.Y, position.Z,
                                2.2 * markerScale, 2.2 * markerScale,
                                3.6 * markerScale,
                                worldId, exactPosition
                                    ? "SAVED RECORD · POSITION VERIFIED"
                                    : "SAVED RECORD · EXACT CELL · APPROXIMATE CENTER",
                                "UNIT TABLE", "unit:" + id);
                            entity.IconRef = unit.IconRoute;
                            entity.Unit = new MapUnitPresentation
                            {
                                CatalogKey = unit.CatalogKey,
                                Disposition = unit.Disposition,
                                ThreatRank = unit.ThreatRank,
                                Color = unit.Color,
                                MarkerScale = markerScale,
                                ExactPosition = exactPosition,
                                CatalogSource = unit.CatalogSource,
                                SavedYaw = SavedUnitYaw(data, id, worldId, cellX, cellY,
                                    uuid, exactPosition, saveVersion)
                            };
                            if (entity.Unit.SavedYaw.HasValue)
                            {
                                double half = entity.Unit.SavedYaw.Value * .5;
                                entity.Rotation.Z = Math.Sin(half);
                                entity.Rotation.W = Math.Cos(half);
                            }
                            layers["robots"].Entities.Add(entity);
                            unitEntities.Add(entity);
                            if (String.Equals(unit.CatalogKey, "unit_seedbot",
                                StringComparison.OrdinalIgnoreCase))
                            {
                                if (seedCatalog == null) seedCatalog = BuildSeedbotSeedCatalog(unitSeedIcons);
                                ApplySeedbotSeed(entity, seedCatalog, "tomato",
                                    true, true);
                                if (id >= 0 && id <= UInt32.MaxValue)
                                    seedbots[(uint)id] = entity;
                                else
                                    ApplySeedbotSeed(entity, seedCatalog,
                                        "tomato", false, false);
                            }
                        }
                    }
                }
                catch (SqliteException) { }

                if (seedbots.Count > 0 && saveVersion != 26)
                {
                    try
                    {
                        using (SqliteDatabase.SqliteStatement statement =
                            database.Prepare(
                                "SELECT key,worldId,data FROM ScriptData WHERE worldId=? ORDER BY rowid"))
                        {
                            statement.BindInt64(1, selectedWorld);
                            int seen = 0;
                            while (statement.Read())
                            {
                                if ((seen++ & 255) == 0)
                                    cancellation.ThrowIfCancellationRequested();
                                if (checked((int)statement.GetInt64(1)) !=
                                    selectedWorld) continue;
                                byte[] key = statement.GetBlob(0);
                                uint unitId;
                                MapEntity seedbot;
                                if (!TryReadUnitScriptKey(key, out unitId) ||
                                    !seedbots.TryGetValue(unitId, out seedbot))
                                    continue;
                                try
                                {
                                    ScriptPayload payload = LuaStorage.ParseScriptData(
                                        statement.GetBlob(2));
                                    if (payload.WorldId != selectedWorld ||
                                        !SameBytes(key, payload.Key))
                                    {
                                        ApplySeedbotSeed(seedbot, seedCatalog,
                                            "tomato", false, false);
                                        continue;
                                    }
                                    LuaTable root = payload.Value as LuaTable;
                                    if (root == null)
                                    {
                                        ApplySeedbotSeed(seedbot, seedCatalog,
                                            "tomato", false, false);
                                        continue;
                                    }
                                    object rawSeed = root.Get("seedType");
                                    string seedType = rawSeed as string;
                                    if (String.IsNullOrWhiteSpace(seedType))
                                        ApplySeedbotSeed(seedbot, seedCatalog,
                                            "tomato", true, true);
                                    else if (seedCatalog.ContainsKey(
                                        seedType.Trim().ToLowerInvariant()))
                                        ApplySeedbotSeed(seedbot, seedCatalog,
                                            seedType, true, false);
                                    else
                                        ApplySeedbotSeed(seedbot, seedCatalog,
                                            "tomato", false, false);
                                }
                                catch
                                {
                                    ApplySeedbotSeed(seedbot, seedCatalog,
                                        "tomato", false, false);
                                }
                            }
                        }
                    }
                    catch (SqliteException) { }
                }

                foreach (MapEntity entity in unitEntities)
                {
                    MapUnitPresentation unit = entity.Unit;
                    Dictionary<string, string> fields = BaseFields(entity);
                    fields["UUID"] = String.IsNullOrEmpty(entity.Uuid)
                        ? "UNRESOLVED" : entity.Uuid;
                    fields["Unit type"] = entity.Name;
                    fields["Disposition"] = unit.Disposition;
                    fields["Threat rank"] = unit.ThreatRank.ToString(
                        CultureInfo.InvariantCulture) + " / 4";
                    fields["Position"] = unit.ExactPosition ?
                        "EXACT SAVED XYZ" : "AUTHORITATIVE CELL CENTER";
                    fields["Facing"] = unit.SavedYaw.HasValue
                        ? (Math.Round(360 - unit.SavedYaw.Value * 180 / Math.PI, 1) % 360)
                            .ToString("0.#", CultureInfo.InvariantCulture) + "° CLOCKWISE FROM NORTH · SAVED"
                        : "UNKNOWN · NEUTRAL DISPLAY";
                    fields["Catalog"] = unit.CatalogSource;
                    List<string> warnings = new List<string>();
                    if (String.Equals(unit.CatalogKey, "unit_seedbot",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        fields["Carries"] = unit.SeedName;
                        fields["Seed type"] = unit.SeedType;
                        fields["Seed item UUID"] = unit.SeedItemUuid;
                        fields["Seed storage"] = unit.SeedTypeResolved
                            ? (unit.SeedTypeDefaulted
                                ? "GAME DEFAULT · TOMATO"
                                : "DECODED FROM SCRIPTDATA")
                            : "UNRESOLVED · TOMATO FALLBACK";
                        if (!unit.SeedTypeResolved)
                            warnings.Add("Seedbot storage was malformed or used an unknown seedType; the game-default tomato icon is shown safely.");
                    }
                    details[entity.StableId] = Detail(entity,
                        "Persistent saved unit. This is offline snapshot state, not live-world coverage.",
                        fields, warnings);
                }

                if (registry == null) registry = OfflineWorldRegistry.Read(database, cancellation);
                foreach (var endpoint in registry.Portals)
                {
                    if (endpoint.World != selectedWorld) continue;
                    var p = endpoint.Position;
                    string destination = endpoint.Destination == 0 ? "UNPAIRED ENTRANCE" :
                        (endpoint.Destination == selectedWorld ? "LOCAL TRANSFER" :
                        "TO " + endpoint.DestinationName.ToUpperInvariant());
                    MapEntity portal = Entity("portals", endpoint.Id, revision, "PORTAL",
                        endpoint.Destination == 0 ? "NO SAVED EXIT" : "WORLD LINK", String.Empty,
                        destination, p.X, p.Y, p.Z, 4, 4, 4, selectedWorld, endpoint.Exact ?
                        "VERIFIED SAVED XYZ" : "EXACT CELL · APPROXIMATE CENTER", "PORTAL TABLE",
                        endpoint.Id.Substring(4));
                    layers["portals"].Entities.Add(portal);
                    var fields = BaseFields(portal);
                    fields["Destination"] = endpoint.DestinationName ?? "No linked destination in this save";
                    if (endpoint.Destination != 0)
                    {
                        fields["Destination world"] = endpoint.Destination.ToString(CultureInfo.InvariantCulture);
                        fields["Arrival"] = String.Format(CultureInfo.InvariantCulture,
                            "{0:0.##}, {1:0.##}, {2:0.##}{3}", endpoint.Arrival.X,
                            endpoint.Arrival.Y, endpoint.Arrival.Z, endpoint.ArrivalExact ? "" : " (cell centre)");
                    }
                    details[portal.StableId] = Detail(portal, endpoint.Destination == 0 ?
                        "The save contains an entrance without a paired destination." :
                        "This link leads to a saved portal endpoint.", fields, new List<string>());
                }
                try
                {
                    using (var statement = database.Prepare(
                        "SELECT id,x,y,length(data),CASE WHEN length(data)<=8192 THEN data END " +
                        "FROM VoxelTerrain WHERE worldId=? ORDER BY id"))
                    {
                        statement.BindInt64(1, selectedWorld);
                        while (statement.Read())
                        {
                            cancellation.ThrowIfCancellationRequested();
                            long id = statement.GetInt64(0);
                            int cellX = checked((int)statement.GetInt64(1));
                            int cellY = checked((int)statement.GetInt64(2));
                            WorldVoxelEdit edit = null;
                            try { edit = WorldVoxelEdit.Decode(id, selectedWorld, cellX, cellY, statement.GetBlob(4)); }
                            catch (InvalidDataException) { }
                            if (edit != null && edit.Count == 0) continue;
                            var p = edit == null ? DatabaseCellCenter(cellX, cellY) : new MapVector3
                            {
                                X = edit.X * 16 + 8, Y = edit.Y * 16 + 8, Z = edit.Z * 16 + 8
                            };
                            string label = edit == null ? "UNKNOWN VOXEL DATA" : "VOXEL EDIT";
                            MapEntity entity = Entity("voxel", "map:voxel:" + id,
                                revision, "VOXEL TERRAIN", label, String.Empty,
                                label + " · " + cellX + ", " + cellY, p.X, p.Y, p.Z,
                                edit == null ? 64 : 16, edit == null ? 64 : 16, 16,
                                selectedWorld, edit == null ? "SAVED CELL ONLY" : "VERIFIED CHUNK CENTRE",
                                "VOXELTERRAIN TABLE", "voxel:" + id);
                            if (edit != null)
                            {
                                entity.Bounds.Minimum.Z = p.Z - 8;
                                entity.Bounds.Maximum.Z = p.Z + 8;
                            }
                            layers["voxel"].Entities.Add(entity);
                            var fields = BaseFields(entity);
                            fields["Payload bytes"] = statement.GetInt64(3).ToString("N0", CultureInfo.InvariantCulture);
                            if (edit != null)
                            {
                                fields["Chunk"] = edit.X + ", " + edit.Y + ", " + edit.Z;
                                fields["Edited samples"] = edit.Count.ToString("N0", CultureInfo.InvariantCulture);
                                fields["Channels"] = edit.Mode == 4 ? "Density and material" : "Density";
                            }
                            details[entity.StableId] = Detail(entity, edit == null ?
                                "The saved cell is known. Its voxel format could not be read." :
                                "Saved modifications within a 16 metre chunk. The marker identifies its centre.",
                                fields, new List<string>());
                        }
                    }
                }
                catch (SqliteException) { }
            }
        }

        // The first float after the foot origin agrees with the game's
        // atan2(-direction.x, direction.y) on stationary quest actors. Only
        // accept the complete verified layout. The next angle can differ.
        internal static double? SavedUnitYaw(byte[] data, long id, int worldId,
            int cellX, int cellY, string uuid, bool exact, long saveVersion = 31)
        {
            if (!exact || data == null || data.Length < 60 || data[0] != 11 ||
                MapBlockReader.U16(data, 1) != 1 || MapBlockReader.I32(data, 3) != id ||
                data[7] != 255 || MapBlockReader.I32(data, 8) != cellY ||
                MapBlockReader.I32(data, 12) != cellX || MapBlockReader.U16(data, 16) != worldId ||
                MapBlockReader.U16(data, 34) != worldId || ReadUuid(data, 18) != uuid) return null;
            // Common pose, version-specific tails. Format 28 appends a count
            // followed by that many (slot, id) pairs, even for a single unit.
            if (saveVersion == 26)
            {
                if (data.Length != 60 || MapBlockReader.I32(data, 56) != 0) return null;
            }
            else if (saveVersion == 28)
            {
                if (data.Length < 65 || MapBlockReader.I32(data, 60) != 0 ||
                    data.Length != 65 + 5 * data[64]) return null;
                for (int i = 0; i < data[64]; i++) if (data[65 + 5 * i] != i) return null;
            }
            else if (data.Length != 69 || MapBlockReader.I32(data, 60) != 0 ||
                data[64] != 0 || MapBlockReader.I32(data, 65) != -1) return null;
            double yaw = ReadBigFloat(data, 48);
            if (!WorldMapUtilities.IsFinite(yaw) || Math.Abs(yaw) > 100000) return null;
            return Math.IEEERemainder(yaw, Math.PI * 2);
        }

        private static PositionInfo UnitPosition(byte[] data, int cellX, int cellY,
            out bool exact)
        {
            exact = false;
            if (data != null && data.Length >= 48)
            {
                double worldY = ReadBigFloat(data, 40);
                double worldX = ReadBigFloat(data, 44);
                double z = data.Length >= 40 ? ReadBigFloat(data, 36) : 0;
                if (WorldMapUtilities.IsFinite(z) && Math.Abs(z) < 65536 &&
                    Math.Abs(worldX) < 524288 && Math.Abs(worldY) < 524288 &&
                    WorldMapUtilities.IsFinite(worldX) &&
                    WorldMapUtilities.IsFinite(worldY) &&
                    WorldMapCoordinates.WorldToCell(worldX) == cellX &&
                    WorldMapCoordinates.WorldToCell(worldY) == cellY)
                {
                    exact = true;
                    return new PositionInfo { X = worldX, Y = worldY, Z = z };
                }
            }
            MapVector3 center = DatabaseCellCenter(cellX, cellY);
            return new PositionInfo { X = center.X, Y = center.Y, Z = 0 };
        }

        private static MapVector3 DatabaseCellCenter(int cellX, int cellY)
        {
            return new MapVector3
            {
                X = cellX * WorldMapContract.CellSize + WorldMapContract.CellSize / 2.0,
                Y = cellY * WorldMapContract.CellSize + WorldMapContract.CellSize / 2.0,
                Z = 0
            };
        }

        private static MapEntity Entity(string layer, string stableId,
            long revision, string family, string subtype, string uuid,
            string name, double x, double y, double z,
            double bx, double by, double bz, int worldId,
            string confidence, string source, string detailRef)
        {
            return new MapEntity
            {
                Layer = layer,
                StableId = stableId,
                SourceRevision = revision,
                Family = family,
                Subtype = subtype,
                Uuid = uuid ?? String.Empty,
                Name = name ?? "UNNAMED MAP OBJECT",
                Position = new MapVector3 { X = x, Y = y, Z = z },
                Rotation = new MapQuaternion { X = 0, Y = 0, Z = 0, W = 1 },
                Scale = new MapVector3 { X = 1, Y = 1, Z = 1 },
                Bounds = new MapBounds3
                {
                    Minimum = new MapVector3 { X = x - bx / 2, Y = y - by / 2, Z = z },
                    Maximum = new MapVector3 { X = x + bx / 2, Y = y + by / 2, Z = z + bz }
                },
                WorldId = worldId,
                CellX = WorldMapCoordinates.WorldToCell(x),
                CellY = WorldMapCoordinates.WorldToCell(y),
                IconRef = String.Empty,
                AssetRef = String.Empty,
                DetailRef = detailRef ?? stableId,
                Confidence = confidence,
                Source = source,
                Lifecycle = "SNAPSHOT"
            };
        }

        private static Dictionary<string, string> BaseFields(MapEntity entity)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "World", entity.WorldId.ToString(CultureInfo.InvariantCulture) },
                { "Cell", entity.CellX.ToString(CultureInfo.InvariantCulture) + ", " + entity.CellY.ToString(CultureInfo.InvariantCulture) },
                { "Coordinates", entity.Position.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " + entity.Position.Y.ToString("0.00", CultureInfo.InvariantCulture) + ", " + entity.Position.Z.ToString("0.00", CultureInfo.InvariantCulture) },
                { "Source", entity.Source },
                { "Confidence", entity.Confidence }
            };
        }

        private static Dictionary<string, SeedbotSeedDefinition>
            BuildSeedbotSeedCatalog(IDictionary<string, string> icons)
        {
            string[,] values = new string[,]
            {
                { "tomato", "38e41fb5-dd50-4294-829d-a517f0282fed", "Tomato Seed" },
                { "carrot", "9c82a525-8a8b-4483-9595-505aaa042486", "Carrot Seed" },
                { "redbeet", "64051718-a3f1-422b-bda3-277efa0c4545", "Redbeet Seed" },
                { "cotton", "93c27ab2-4930-4654-ba1c-bcfe35e966f6", "Cotton Seed" },
                { "pigmentflower", "c44b27da-88cf-4e17-b872-6236a1172688", "Pigment Flower Seed" },
                { "potato", "eb1ef696-5c05-4662-9e47-fe1e0875ff84", "Potato Seed" },
                { "banana", "22beade5-38ca-47b4-a2ee-32403f58a862", "Banana Seed" },
                { "blueberry", "4b6d2bee-d0f1-4e56-96f0-d2596388cad2", "Blueberry Seed" },
                { "orange", "bee966b0-b5e5-41da-b992-5d363ab85ae4", "Orange Seed" },
                { "broccoli", "1c6756ca-3a60-4dcb-a5d1-353edf818308", "Broccoli Seed" },
                { "pineapple", "9edb6f7c-fb44-4348-a1c4-8afb41b92d8a", "Pineapple Seed" },
                { "chili", "8883e0ee-8a6e-423a-a4e0-583d9bf105bd", "Chili Seed" }
            };
            ItemCatalog.PrimeIcons(Enumerable.Range(0, values.GetLength(0)).Select(i => values[i, 1]));
            Dictionary<string, SeedbotSeedDefinition> result =
                new Dictionary<string, SeedbotSeedDefinition>(
                    StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < values.GetLength(0); index++)
            {
                SeedbotSeedDefinition seed = new SeedbotSeedDefinition
                {
                    Type = values[index, 0],
                    Uuid = values[index, 1],
                    Name = values[index, 2]
                };
                ItemCatalogEntry item = ItemCatalog.Find(seed.Uuid);
                if (item != null)
                {
                    if (!String.IsNullOrWhiteSpace(item.Name) &&
                        !String.Equals(item.Name, "Unknown item",
                            StringComparison.OrdinalIgnoreCase))
                        seed.Name = item.Name;
                    if (!String.IsNullOrWhiteSpace(item.IconDataUrl))
                        icons[seed.Type] = item.IconDataUrl;
                }
                result[seed.Type] = seed;
            }
            return result;
        }

        private static void ApplySeedbotSeed(MapEntity entity,
            IDictionary<string, SeedbotSeedDefinition> catalog,
            string requestedType, bool resolved, bool defaulted)
        {
            string normalized = String.IsNullOrWhiteSpace(requestedType)
                ? "tomato" : requestedType.Trim().ToLowerInvariant();
            SeedbotSeedDefinition seed;
            if (!catalog.TryGetValue(normalized, out seed))
            {
                seed = catalog["tomato"];
                resolved = false;
                defaulted = false;
            }
            entity.IconRef = "seed-icon:" + seed.Type;
            entity.Unit.SeedType = seed.Type;
            entity.Unit.SeedItemUuid = seed.Uuid;
            entity.Unit.SeedName = seed.Name;
            entity.Unit.SeedTypeResolved = resolved;
            entity.Unit.SeedTypeDefaulted = defaulted;
        }

        private static bool TryReadUnitScriptKey(byte[] key, out uint value)
        {
            value = 0;
            if (key == null || key.Length != 4) return false;
            value = (uint)(key[0] | key[1] << 8 | key[2] << 16 |
                key[3] << 24);
            return true;
        }

        private static bool SameBytes(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null || left.Length != right.Length)
                return false;
            for (int index = 0; index < left.Length; index++)
                if (left[index] != right[index]) return false;
            return true;
        }

        private static MapEntityDetail Detail(MapEntity entity, string summary,
            Dictionary<string, string> fields, IEnumerable<string> warnings)
        {
            return new MapEntityDetail
            {
                SchemaVersion = WorldMapContract.SchemaVersion,
                StableId = entity.StableId,
                Title = entity.Name,
                Summary = summary ?? String.Empty,
                Fields = fields,
                RelatedStableIds = new List<string>(),
                Warnings = warnings == null ? new List<string>() :
                    warnings.Where(value => !String.IsNullOrWhiteSpace(value)).Take(12).ToList()
            };
        }

        private static List<MapCoverage> BuildCoverage(
            IList<MapLayerSnapshot> layers, CreationScanSnapshot creations,
            AnalysisResult activity, int unpositioned, int otherWorld)
        {
            List<MapCoverage> result = layers.Select(layer => new MapCoverage
            {
                Key = layer.Key,
                State = layer.Coverage,
                Explanation = layer.Explanation,
                AvailableCount = layer.Entities.Count,
                MappedCount = layer.Entities.Count
            }).ToList();
            if (activity.SaveVersion == 26)
                foreach (var row in result.Where(v => v.Key == "raids" || v.Key == "beacons"))
                {
                    row.State = "UNAVAILABLE";
                    row.Explanation = "This save predates current raid and beacon storage.";
                }
            int physicalAvailable = creations.PhysicalShapes == null ? 0 :
                creations.PhysicalShapes.Count;
            int hidden = creations.Creations == null ? 0 : creations.Creations.Sum(c => c.NonVisualShapeCount);
            if (hidden > 0)
            {
                physicalAvailable -= hidden;
                result.Add(new MapCoverage {
                    Key = "nonvisual_shapes", State = "HIDDEN BY GAME",
                    Explanation = "These saved shapes have intentionally invisible installed renderables.",
                    AvailableCount = hidden, MappedCount = 0
                });
            }
            int physicalMapped = creations.Creations == null ? 0 :
                creations.Creations.Sum(value =>
                    value.PhysicalGeometryShapeCount);
            int physicalOmitted = creations.Creations == null ? 0 :
                creations.Creations.Sum(value =>
                    value.PhysicalGeometryOmittedCount);
            result.Add(new MapCoverage
            {
                Key = "physical_creation_geometry",
                State = creations.PhysicalGeometryInvalidBodyCount == 0 &&
                    creations.PhysicalGeometryInvalidShapeCount == 0 &&
                    physicalOmitted == 0 && physicalMapped == physicalAvailable
                        ? "EXACT SAVED SHAPE GEOMETRY" : "PARTIAL",
                Explanation = "RigidBody and ChildShape transforms are decoded into paged exact map geometry; unresolved shapes keep their searchable coarse marker.",
                AvailableCount = physicalAvailable,
                MappedCount = physicalMapped
            });
            result.Add(new MapCoverage
            {
                Key = "omitted",
                State = unpositioned == 0 ? "COMPLETE" : "PARTIAL",
                Explanation = "Records without a verified position are omitted.",
                AvailableCount = unpositioned + otherWorld,
                MappedCount = 0
            });
            return result;
        }

        private static bool IsLoose(CreationInfo creation)
        {
            return creation.Classification.StartsWith("LOOSE ",
                StringComparison.OrdinalIgnoreCase) ||
                String.Equals(creation.ObjectFamily, "SALVAGE & DEBRIS",
                    StringComparison.OrdinalIgnoreCase);
        }

        private static bool Finite(PositionInfo value)
        {
            return value != null && WorldMapUtilities.IsFinite(value.X) &&
                WorldMapUtilities.IsFinite(value.Y) &&
                WorldMapUtilities.IsFinite(value.Z);
        }

        private static double ReadBigFloat(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 4 > data.Length) return 0;
            byte[] value = new byte[4];
            value[0] = data[offset + 3]; value[1] = data[offset + 2];
            value[2] = data[offset + 1]; value[3] = data[offset];
            return BitConverter.ToSingle(value, 0);
        }

        internal static string ReadUuid(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + 16 > data.Length)
                return String.Empty;
            StringBuilder hex = new StringBuilder(32);
            for (int index = 15; index >= 0; index--)
                hex.Append(data[offset + index].ToString("x2", CultureInfo.InvariantCulture));
            string value = hex.ToString();
            return value.Substring(0, 8) + "-" + value.Substring(8, 4) + "-" +
                value.Substring(12, 4) + "-" + value.Substring(16, 4) + "-" +
                value.Substring(20, 12);
        }

        private static int CountEntities(IEnumerable<MapLayerSnapshot> layers)
        {
            return layers.Sum(layer => layer.Entities == null ? 0 : layer.Entities.Count);
        }

        private static string ShortHash(string value)
        {
            string hash = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(value));
            return hash.Substring(0, 12).ToUpperInvariant();
        }

        private static string CachePath(string fingerprint)
        {
            string root = Environment.GetEnvironmentVariable(
                "SCRAPLAB_WORLDMAP_CACHE");
            if (String.IsNullOrWhiteSpace(root))
            {
                root = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                    "ScrapLab", "WorldMap", "Cache");
            }
            else root = Path.GetFullPath(root);
            return Path.Combine(root, "snapshot-" + ShortHash(fingerprint) + ".json");
        }

        private static bool TryLoadCache(string path, string fingerprint,
            CancellationToken cancellation, out WorldMapScanData data)
        {
            data = null;
            string cache = CachePath(fingerprint);
            if (!File.Exists(cache)) return false;
            try
            {
                cancellation.ThrowIfCancellationRequested();
                WorldMapCacheRecord record = WorldMapUtilities.CreateSerializer()
                    .Deserialize<WorldMapCacheRecord>(File.ReadAllText(cache));
                if (record == null || record.CacheSchemaVersion != CacheSchemaVersion ||
                    !String.Equals(Path.GetFullPath(path), record.SourcePath,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(fingerprint, record.Fingerprint,
                    StringComparison.OrdinalIgnoreCase) || record.Snapshot == null)
                    return false;
                string basemapPath;
                if (!TerrainBasemapBuilder.Validate(fingerprint,
                    record.Snapshot.TerrainBasemap, out basemapPath)) return false;
                Dictionary<string, MapEntityDetail> details =
                    (record.Details ?? new List<MapEntityDetail>())
                    .Where(item => item != null && !String.IsNullOrEmpty(item.StableId))
                    .ToDictionary(item => item.StableId, StringComparer.OrdinalIgnoreCase);
                MapWorldAssetScene assetScene = RestoreAssetScene(
                    record.AssetSceneArchive);
                if (assetScene == null) return false;
                data = BuildData(path, fingerprint, true, 0, record.Snapshot,
                    details, assetScene);
                data.BasemapPath = basemapPath;
                data.BasemapFiles = TerrainBasemapBuilder.ResolveFiles(
                    fingerprint, record.Snapshot.TerrainBasemap);
                return true;
            }
            catch (OperationCanceledException) { throw; }
            catch { return false; }
        }

        private static void SaveCache(WorldMapScanData data)
        {
            WorldMapCacheRecord record = new WorldMapCacheRecord
            {
                CacheSchemaVersion = CacheSchemaVersion,
                SourcePath = Path.GetFullPath(data.SourcePath),
                Fingerprint = data.Fingerprint,
                Snapshot = data.Snapshot,
                AssetSceneArchive = ArchiveAssetScene(data.AssetScene),
                Details = data.Details.Values.OrderBy(item => item.StableId,
                    StringComparer.Ordinal).ToList()
            };
            WorldMapUtilities.WriteUtf8Atomic(CachePath(data.Fingerprint),
                WorldMapUtilities.Serialize(record));
        }

        private static string ArchiveAssetScene(MapWorldAssetScene scene)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            byte[] json = Encoding.UTF8.GetBytes(
                WorldMapUtilities.Serialize(scene));
            if (json.Length <= 0 || json.Length > MaximumAssetSceneBytes)
                throw new InvalidDataException(
                    "The world-asset scene exceeds the bounded cache limit.");
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output,
                    CompressionMode.Compress, true))
                    gzip.Write(json, 0, json.Length);
                if (output.Length > MaximumAssetArchiveBytes)
                    throw new InvalidDataException(
                        "The compressed world-asset cache exceeds its bounded limit.");
                return Convert.ToBase64String(output.ToArray());
            }
        }

        private static MapWorldAssetScene RestoreAssetScene(string archive)
        {
            if (String.IsNullOrWhiteSpace(archive)) return null;
            byte[] compressed = Convert.FromBase64String(archive);
            if (compressed.Length <= 0 || compressed.Length >
                MaximumAssetArchiveBytes)
                throw new InvalidDataException(
                    "The compressed world-asset cache has an unsafe size.");
            using (MemoryStream input = new MemoryStream(compressed, false))
            using (GZipStream gzip = new GZipStream(input,
                CompressionMode.Decompress, false))
            using (MemoryStream output = new MemoryStream())
            {
                byte[] buffer = new byte[64 * 1024];
                int read;
                while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (output.Length + read > MaximumAssetSceneBytes)
                        throw new InvalidDataException(
                            "The expanded world-asset cache exceeds its bounded limit.");
                    output.Write(buffer, 0, read);
                }
                string json = Encoding.UTF8.GetString(output.ToArray());
                return WorldMapUtilities.CreateSerializer()
                    .Deserialize<MapWorldAssetScene>(json);
            }
        }

        private static WorldMapScanData BuildData(string path,
            string fingerprint, bool fromCache, long duration,
            MapBaseSnapshot snapshot,
            Dictionary<string, MapEntityDetail> details,
            MapWorldAssetScene assetScene)
        {
            return BuildData(path, fingerprint, fingerprint, String.Empty,
                fromCache, duration, snapshot, details, assetScene);
        }

        private static WorldMapScanData BuildData(string path,
            string fingerprint, string terrainFingerprint,
            string installationFingerprint, bool fromCache, long duration,
            MapBaseSnapshot snapshot,
            Dictionary<string, MapEntityDetail> details,
            MapWorldAssetScene assetScene)
        {
            Dictionary<string, List<MapEntity>> cells =
                new Dictionary<string, List<MapEntity>>(StringComparer.Ordinal);
            foreach (MapLayerSnapshot layer in snapshot.Layers ??
                new List<MapLayerSnapshot>())
            {
                foreach (MapEntity entity in layer.Entities ?? new List<MapEntity>())
                {
                    if (String.IsNullOrEmpty(entity.Layer)) entity.Layer = layer.Key;
                    string key = entity.CellX.ToString(CultureInfo.InvariantCulture) + ":" +
                        entity.CellY.ToString(CultureInfo.InvariantCulture);
                    List<MapEntity> bucket;
                    if (!cells.TryGetValue(key, out bucket))
                    {
                        bucket = new List<MapEntity>();
                        cells[key] = bucket;
                    }
                    bucket.Add(entity);
                }
            }
            return new WorldMapScanData
            {
                SourcePath = Path.GetFullPath(path),
                Fingerprint = fingerprint,
                TerrainFingerprint = terrainFingerprint,
                InstallationFingerprint = installationFingerprint,
                FromCache = fromCache,
                DurationMilliseconds = duration,
                Snapshot = snapshot,
                BasemapPath = TerrainBasemapBuilder.CachePath(terrainFingerprint),
                BasemapFiles = TerrainBasemapBuilder.ResolveFiles(terrainFingerprint,
                    snapshot.TerrainBasemap),
                AssetScene = assetScene,
                Details = details,
                Cells = cells
            };
        }

        private static void Report(Action<WorldMapScanProgress> report,
            int stage, int count, int percent, string key,
            string label, string message)
        {
            if (report == null) return;
            report(new WorldMapScanProgress
            {
                Stage = stage,
                StageCount = count,
                OverallPercent = Math.Max(0, Math.Min(100, percent)),
                StageKey = key,
                StageLabel = label,
                Message = message
            });
        }

        // Both readers must finish inside the cache lease. Preserve the
        // scanner's original error if its callback and the reader both fail.
        private static T ReadInParallel<T>(Func<T> read, Action onScanner,
            CancellationToken cancellation)
        {
            Task<T> background = Task.Run(read, cancellation);
            try { onScanner(); }
            catch
            {
                try { background.GetAwaiter().GetResult(); }
                catch { /* The scanner's exception takes precedence. */ }
                throw;
            }
            return background.GetAwaiter().GetResult();
        }

        // Scoped to one scan and one manifest per family. Bootstrap and final
        // verification used to expand/parse the same large JSON up to three
        // times. Rehash the compressed bytes on every access so even a change
        // preserving length/timestamps invalidates reuse. All caller schema,
        // installed-source, basemap and scene checks still run independently.
        private sealed class ScanManifestReader<T> where T : class
        {
            private string cachedPath;
            private string cachedHash;
            private T cachedValue;

            internal T Read(string path)
            {
                if (!File.Exists(path))
                {
                    cachedPath = cachedHash = null;
                    cachedValue = null;
                    return null;
                }
                string hash = WorldMapUtilities.Sha256File(path);
                if (String.Equals(path, cachedPath,
                        StringComparison.OrdinalIgnoreCase) &&
                    String.Equals(hash, cachedHash, StringComparison.Ordinal))
                    return cachedValue;
                T value = WorldMapSegmentCache.ReadJsonGzip<T>(path,
                    64L * 1024L * 1024L);
                if (!String.Equals(hash, WorldMapUtilities.Sha256File(path),
                    StringComparison.Ordinal))
                    throw new IOException("The map manifest changed while reading it.");
                cachedPath = path;
                cachedHash = hash;
                cachedValue = value;
                return value;
            }
        }

        private sealed class DensityAccumulator
        {
            internal int CellX;
            internal int CellY;
            internal int Count;
            internal readonly Dictionary<string, int> Families =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
