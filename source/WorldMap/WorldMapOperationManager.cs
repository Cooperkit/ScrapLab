using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapOperationManager : IDisposable
    {
        private readonly object sync = new object();
        private readonly WorldAssetChunkService chunks =
            new WorldAssetChunkService();
        private Operation current;
        private readonly object discoverySync = new object();
        private WorldMapScanData discoveryOwner;
        private WorldMapDiscoveryIndex discovery;

        internal WorldMapScanData VerifiedData(string operationId)
        {
            lock (sync) return !disposed && Ready(operationId) ? current.Result : null;
        }

        internal static WorldMapOperationManager FromVerifiedWorld(string operationId, WorldMapScanData data)
        {
            var view = new WorldMapOperationManager {
                current = new Operation { Id = operationId, Path = data.SourcePath,
                    State = "completed", Terminal = true, Result = data }
            };
            if (data.Interior != null) view.chunks.BudgetInterior(data.AssetScene);
            return view;
        }

        internal WorldMapDiscoveryIndex GetDiscovery(string operationId)
        {
            WorldMapScanData result;
            lock (sync) { result = Ready(operationId) ? current.Result : null; }
            if (result == null || result.AssetScene == null) return null;
            lock (discoverySync)
            {
                if (disposed) return null;
                if (!Object.ReferenceEquals(result, discoveryOwner))
                { discovery = new WorldMapDiscoveryIndex(result); discoveryOwner = result; }
                return discovery;
            }
        }

        private volatile bool disposed;

        internal WorldMapScanStartResult Begin(string path, TerrainHeaderPass pass = null)
        {
            Operation operation;
            lock (sync)
            {
                if (disposed)
                    return Failure("The World Map scanner is shutting down.");
                if (current != null && !current.Terminal)
                    return Failure("A World Map scan is already running.");
                if (current != null && current.Cancellation != null) current.Cancellation.Dispose();
                chunks.Clear();
                operation = new Operation
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Path = path,
                    HeaderPass = pass,
                    State = "queued",
                    Cancellation = new CancellationTokenSource(),
                    Progress = new WorldMapScanProgress
                    {
                        Stage = 0,
                        StageCount = 10,
                        OverallPercent = 0,
                        StageKey = "queued",
                        StageLabel = "QUEUED",
                        Message = "Waiting for the read-only scanner thread."
                    }
                };
                operation.Worker = new Thread(new ThreadStart(
                    delegate { Run(operation); }))
                {
                    IsBackground = true,
                    Name = "ScrapLab World Map scan"
                };
                current = operation;
            }
            try
            {
                operation.Worker.Start();
                return new WorldMapScanStartResult
                {
                    Success = true,
                    Error = String.Empty,
                    OperationId = operation.Id
                };
            }
            catch (Exception exception)
            {
                lock (sync)
                {
                    operation.State = "failed";
                    operation.Terminal = true;
                    operation.Error = exception.Message;
                }
                return Failure("The World Map scan could not start: " + exception.Message);
            }
        }

        internal WorldMapScanOperationStatus GetStatus(string operationId,
            bool includeSnapshot)
        {
            lock (sync)
            {
                if (current == null || !String.Equals(current.Id, operationId,
                    StringComparison.Ordinal))
                {
                    return new WorldMapScanOperationStatus
                    {
                        Success = false,
                        Error = "The World Map scan operation was not found.",
                        OperationId = operationId ?? String.Empty,
                        State = "not_found",
                        Terminal = true,
                        CanCancel = false,
                        Progress = EmptyProgress()
                    };
                }
                return new WorldMapScanOperationStatus
                {
                    Success = true,
                    Error = current.Error ?? String.Empty,
                    OperationId = current.Id,
                    State = current.State,
                    Terminal = current.Terminal,
                    CanCancel = !current.Terminal &&
                        !String.Equals(current.State, "cancelling", StringComparison.Ordinal),
                    FromCache = current.Result != null && current.Result.FromCache,
                    BootstrapReady = current.Result != null,
                    BasemapReady = current.Result != null &&
                        current.Result.Snapshot != null &&
                        current.Result.Snapshot.TerrainBasemap != null,
                    AssetIndexReady = Ready(operationId) &&
                        current.Result.AssetScene != null && current.Result.AssetCatalog != null,
                    Generation = current.Result == null ? 0 :
                        current.Result.Generation,
                    CacheMode = current.Result == null ? "NONE" :
                        current.Result.BootstrapOnly ? "SEGMENTED BOOTSTRAP" :
                        current.Result.FromCache ? "SEGMENTED VERIFIED" :
                        "REBUILT DYNAMIC",
                    DurationMilliseconds = current.Result == null ? 0 :
                        current.Result.DurationMilliseconds,
                    StageMilliseconds = current.Result == null ?
                        new Dictionary<string, long>() :
                        new Dictionary<string, long>(
                            current.Result.StageMilliseconds ??
                            new Dictionary<string, long>(),
                            StringComparer.OrdinalIgnoreCase),
                    ReusedSegments = current.Result == null ?
                        new List<string>() : new List<string>(
                            current.Result.ReusedSegments ?? new List<string>()),
                    Progress = Copy(current.Progress),
                    Snapshot = includeSnapshot && current.Result != null ?
                        current.Result.Snapshot : null
                };
            }
        }

        internal bool Cancel(string operationId)
        {
            lock (sync)
            {
                if (current == null || current.Terminal ||
                    !String.Equals(current.Id, operationId, StringComparison.Ordinal))
                    return false;
                current.State = "cancelling";
                current.Cancellation.Cancel();
                return true;
            }
        }

        internal MapBaseSnapshot GetSnapshot(string operationId)
        {
            lock (sync)
            {
                return Available(operationId) ? current.Result.Snapshot : null;
            }
        }

        internal string ResolveBasemapFile(string operationId, string route)
        {
            lock (sync)
            {
                if (!Available(operationId) || String.IsNullOrWhiteSpace(route) ||
                    current.Result.Snapshot.TerrainBasemap == null ||
                    current.Result.BasemapFiles == null) return null;
                string path;
                if (!current.Result.BasemapFiles.TryGetValue(route, out path) ||
                    String.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
                return path;
            }
        }

        internal void ApplyExactTerrain(string operationId,
            List<MapTerrainCell> cells,
            List<MapTerrainSurfaceProfile> surfaceProfiles,
            WorldMapProbeManifest manifest, string importHash)
        {
            throw new InvalidOperationException(
                "Offline terrain is owned by the save scanner; legacy Map Link imports cannot replace it.");
        }

        internal object GetWorldAssetSelection(string operationId, string stableId,
            double cellX, double cellY)
        {
            lock (sync)
            {
                if (!Ready(operationId) || current.Result.AssetScene == null ||
                    String.IsNullOrWhiteSpace(stableId) || stableId.Length > 512 ||
                    !WorldMapUtilities.IsFinite(cellX) || !WorldMapUtilities.IsFinite(cellY) ||
                    cellX != Math.Floor(cellX) || cellY != Math.Floor(cellY) ||
                    (current.Result.Interior == null ?
                        cellX < -72 || cellX > 71 || cellY < -56 || cellY > 55 :
                        cellX < current.Result.Snapshot.World.Bounds.XMin || cellX > current.Result.Snapshot.World.Bounds.XMax ||
                        cellY < current.Result.Snapshot.World.Bounds.YMin || cellY > current.Result.Snapshot.World.Bounds.YMax))
                    return new { Success = false, Error = "Selected asset lookup is unavailable or invalid." };
                MapWorldAssetPlacement found = null;
                // Current saved shapes/harvestables may have moved to another cell.
                foreach (var list in current.Result.AssetScene.PersistentCells.Values)
                {
                    found = list.Find(item => String.Equals(item.StableId, stableId, StringComparison.Ordinal));
                    if (found != null) break;
                }
                if (found == null)
                {
                    var page = WorldAssetSceneBuilder.Query(current.Result.AssetScene,
                        current.Result.Snapshot, cellX * 64, (cellX + 1) * 64,
                        cellY * 64, (cellY + 1) * 64, null, "close", 75000,
                        cellX * 64, (cellX + 1) * 64, cellY * 64, (cellY + 1) * 64,
                        terrain: chunks.TerrainFor(current.Result.Snapshot));
                    if (!page.Success || page.Truncated)
                        return new { Success = false, Error = "Selected asset coverage is incomplete." };
                    found = page.Placements.Find(item => String.Equals(item.StableId, stableId, StringComparison.Ordinal));
                }
                return new { Success = true, SnapshotId = current.Result.Snapshot.SnapshotId,
                    Generation = current.Result.Generation, Placement = found };
            }
        }

        internal MapEntityDetail GetDetail(string operationId, string stableId)
        {
            lock (sync)
            {
                if (!Available(operationId) || String.IsNullOrEmpty(stableId)) return null;
                MapEntityDetail detail;
                return current.Result.Details.TryGetValue(stableId, out detail)
                    ? detail : null;
            }
        }

        internal WorldAssetCatalog GetWorldAssetCatalog(string operationId,
            out List<string> used)
        {
            lock (sync)
            {
                used = new List<string>();
                if (!Ready(operationId) || current.Result.AssetScene == null)
                    return null;
                if (current.Result.AssetScene.UsedUuids != null)
                    used.AddRange(current.Result.AssetScene.UsedUuids);
                return current.Result.AssetCatalog;
            }
        }

        internal MapWorldAssetViewport QueryWorldAssets(string operationId,
            double minimumX, double maximumX, double minimumY, double maximumY,
            ISet<string> families, string detail, int maximum,
            double focusMinimumX, double focusMaximumX, double focusMinimumY,
            double focusMaximumY)
        {
            lock (sync)
            {
                if (!Ready(operationId) || current.Result.AssetScene == null)
                    return new MapWorldAssetViewport
                    {
                        Success = false,
                        Error = "The installed world-asset scene is not ready.",
                        Placements = new List<MapWorldAssetPlacement>()
                    };
                return WorldAssetSceneBuilder.Query(current.Result.AssetScene,
                    current.Result.Snapshot, minimumX, maximumX, minimumY,
                    maximumY, families, detail, maximum, focusMinimumX,
                    focusMaximumX, focusMinimumY, focusMaximumY,
                    terrain: chunks.TerrainFor(current.Result.Snapshot));
            }
        }

        private MapWorldAssetScene effectOwner;
        private WorldMapEffectScene effectScene;
        internal WorldMapEffectScene GetEffects(string operationId)
        {
            lock (sync)
            {
                if (!Ready(operationId) || current.Result.AssetScene == null || current.Result.AssetScene.Fires == null)
                    throw new InvalidOperationException("Particle save verification is not ready.");
                if (effectOwner != current.Result.AssetScene)
                {
                    var next = WorldMapEffectScene.Build(current.Result.AssetScene, current.Result.Snapshot);
                    effectOwner = current.Result.AssetScene;
                    effectScene = next;
                }
                return effectScene;
            }
        }

        internal MapWorldAssetChunkManifest GetWorldAssetChunkManifest(
            string operationId)
        {
            WorldMapScanData data;
            CancellationToken token;
            lock (sync)
            {
                if (!Ready(operationId) || current.Result.AssetScene == null)
                    return new MapWorldAssetChunkManifest
                    {
                        Success = false,
                        Error = "The installed world-asset scene is not ready."
                    };
                data = current.Result;
                token = current.Cancellation == null ? CancellationToken.None : current.Cancellation.Token;
            }
            var manifest = chunks.Manifest(data.AssetScene, data.Snapshot);
            manifest.ExtendedRegions = WorldAssetSceneBuilder.SurfaceRegions(data, token);
            return manifest;
        }

        internal MapWorldAssetChunkPage GetWorldAssetChunkPage(
            string operationId, double originX, double originY,
            string detail, ISet<string> families, int pageIndex)
        {
            MapWorldAssetScene scene;
            MapBaseSnapshot snapshot;
            lock (sync)
            {
                if (!Ready(operationId) || current.Result.AssetScene == null)
                    return new MapWorldAssetChunkPage
                    {
                        Success = false,
                        Error = "The installed world-asset scene is not ready.",
                        Placements = new List<MapWorldAssetPlacement>()
                    };
                scene = current.Result.AssetScene;
                snapshot = current.Result.Snapshot;
            }
            return chunks.Page(operationId, scene, snapshot, originX, originY,
                detail, families, pageIndex);
        }

        internal List<MapEntity> QueryViewport(string operationId,
            double minimumX, double maximumX, double minimumY, double maximumY,
            ISet<string> layers, int maximum)
        {
            lock (sync)
            {
                List<MapEntity> result = new List<MapEntity>();
                if (!Available(operationId)) return result;
                int minCellX = WorldMapCoordinates.WorldToCell(minimumX);
                int maxCellX = WorldMapCoordinates.WorldToCell(maximumX);
                int minCellY = WorldMapCoordinates.WorldToCell(minimumY);
                int maxCellY = WorldMapCoordinates.WorldToCell(maximumY);
                int limit = Math.Max(1, Math.Min(50000, maximum));
                for (int cellX = minCellX; cellX <= maxCellX; cellX++)
                {
                    for (int cellY = minCellY; cellY <= maxCellY; cellY++)
                    {
                        List<MapEntity> bucket;
                        if (!current.Result.Cells.TryGetValue(cellX + ":" + cellY,
                            out bucket)) continue;
                        foreach (MapEntity entity in bucket)
                        {
                            if (layers != null && layers.Count > 0 &&
                                !layers.Contains(entity.Layer)) continue;
                            if (entity.Position.X < minimumX || entity.Position.X > maximumX ||
                                entity.Position.Y < minimumY || entity.Position.Y > maximumY)
                                continue;
                            result.Add(entity);
                            if (result.Count >= limit) return result;
                        }
                    }
                }
                return result;
            }
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                chunks.Clear();
                if (current != null && !current.Terminal)
                {
                    current.State = "cancelling";
                    current.Cancellation.Cancel();
                }
            }
            lock (discoverySync) { discovery = null; discoveryOwner = null; }
        }

        private void Run(Operation operation)
        {
            try
            {
                using (WorldMapMaintenance.AcquireLease(false)) RunWithCacheLease(operation);
            }
            catch (Exception ex)
            {
                lock (sync) { operation.State = "failed"; operation.Terminal = true; operation.Error = ex.Message; }
            }
            finally { operation.HeaderPass = null; }
        }

        private void RunWithCacheLease(Operation operation)
        {
            lock (sync)
                operation.State = operation.Cancellation.IsCancellationRequested ?
                    "cancelling" : "running";
            try
            {
                WorldMapScanData result = WorldMapOfflineScanner.Scan(
                    operation.Path, operation.Cancellation.Token,
                    delegate(WorldMapScanProgress progress)
                    {
                        lock (sync)
                        {
                            if (ReferenceEquals(current, operation) && !operation.Terminal)
                                operation.Progress = Copy(progress);
                        }
                    }, delegate(WorldMapScanData bootstrap)
                    {
                        lock (sync)
                        {
                            if (!ReferenceEquals(current, operation) ||
                                operation.Terminal) return;
                            operation.Result = bootstrap;
                            operation.State = "bootstrap_ready";
                            bool early = operation.Progress == null || operation.Progress.Stage < 3;
                            operation.Progress = new WorldMapScanProgress
                            {
                                Stage = early ? 2 : 3, StageCount = 10,
                                OverallPercent = Math.Max(early ? 8 : 12,
                                    operation.Progress == null ? 0 :
                                        operation.Progress.OverallPercent),
                                StageKey = "bootstrap",
                                StageLabel = "BOOTSTRAP MAP READY",
                                Message = "The map is interactive while remaining cache and asset verification continues."
                            };
                        }
                    }, operation.HeaderPass);
                lock (sync)
                {
                    if (!ReferenceEquals(current, operation)) return;
                    operation.Result = result;
                    operation.State = "completed";
                    operation.Terminal = true;
                    operation.Progress = new WorldMapScanProgress
                    {
                        Stage = 10, StageCount = 10, OverallPercent = 100,
                        StageKey = "complete", StageLabel = "SNAPSHOT READY",
                        Message = result.FromCache ?
                            "Verified cached snapshot loaded." :
                            "Read-only save snapshot normalized and cached."
                    };
                }
            }
            catch (OperationCanceledException)
            {
                lock (sync)
                {
                    operation.State = "cancelled";
                    operation.Terminal = true;
                    operation.Error = "The World Map scan was cancelled.";
                }
            }
            catch (Exception exception)
            {
                lock (sync)
                {
                    operation.State = "failed";
                    operation.Terminal = true;
                    operation.Error = exception.Message;
                }
            }
        }

        private bool Ready(string operationId)
        {
            return current != null && current.Terminal && current.Result != null &&
                String.Equals(current.State, "completed", StringComparison.Ordinal) &&
                String.Equals(current.Id, operationId, StringComparison.Ordinal);
        }

        private bool Available(string operationId)
        {
            return current != null && current.Result != null &&
                String.Equals(current.Id, operationId, StringComparison.Ordinal);
        }

        private static WorldMapScanStartResult Failure(string error)
        {
            return new WorldMapScanStartResult
            {
                Success = false, Error = error, OperationId = String.Empty
            };
        }

        private static WorldMapScanProgress EmptyProgress()
        {
            return new WorldMapScanProgress
            {
                StageCount = 10, StageKey = "none", StageLabel = "NOT RUNNING",
                Message = String.Empty
            };
        }

        private static WorldMapScanProgress Copy(WorldMapScanProgress value)
        {
            if (value == null) return EmptyProgress();
            return new WorldMapScanProgress
            {
                Stage = value.Stage,
                StageCount = value.StageCount,
                OverallPercent = value.OverallPercent,
                StageKey = value.StageKey,
                StageLabel = value.StageLabel,
                Message = value.Message
            };
        }

        private sealed class Operation
        {
            internal string Id;
            internal string Path;
            internal TerrainHeaderPass HeaderPass;
            internal string State;
            internal string Error;
            internal bool Terminal;
            internal WorldMapScanProgress Progress;
            internal CancellationTokenSource Cancellation;
            internal Thread Worker;
            internal WorldMapScanData Result;
        }
    }
}
