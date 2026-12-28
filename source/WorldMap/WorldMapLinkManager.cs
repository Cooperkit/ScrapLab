using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    public sealed class WorldMapLinkStatus
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public bool Installed { get; set; }
        public bool NeedsUpdate { get; set; }
        public bool CanInstall { get; set; }
        public bool CanExport { get; set; }
        public string State { get; set; }
        public string Message { get; set; }
        public string RequestId { get; set; }
        public string Generation { get; set; }
        public int CompletedCells { get; set; }
        public int TotalCells { get; set; }
        public int CompletedSurfaceSamples { get; set; }
        public int TotalSurfaceSamples { get; set; }
        public int SurfaceProfileCount { get; set; }
        public int Percent { get; set; }
        public int ExactCellCount { get; set; }
        public string ImportHash { get; set; }
        public string CompatibilityState { get; set; }
    }

    internal sealed class WorldMapLinkManager
    {
        private readonly object sync = new object();
        private readonly Func<MapBaseSnapshot> snapshot;
        private readonly Action<List<MapTerrainCell>, List<MapTerrainSurfaceProfile>,
            WorldMapProbeManifest, string> publish;
        private string exchange;
        private bool awaitingCommand;
        private bool awaitingCancel;
        private string importedGeneration;
        private string importHash;
        private int exactCells;
        private bool cacheChecked;
        private DateTime statusCheckedUtc = DateTime.MinValue;
        private GamePatchResult patchStatus;

        internal WorldMapLinkManager(Func<MapBaseSnapshot> snapshotProvider,
            Action<List<MapTerrainCell>, List<MapTerrainSurfaceProfile>,
                WorldMapProbeManifest, string> publisher)
        {
            snapshot = snapshotProvider;
            publish = publisher;
        }

        // Production offline maps expose installation diagnostics only. Legacy
        // export validation remains available to explicit diagnostic harnesses.
        internal WorldMapLinkManager(Func<MapBaseSnapshot> snapshotProvider)
            : this(snapshotProvider, null) { }

        internal WorldMapLinkStatus GetStatus(bool forcePatchProbe)
        {
            lock (sync)
            {
                RefreshPatchStatus(forcePatchProbe);
                WorldMapLinkStatus result = BaseStatus();
                if (publish == null)
                {
                    result.CanExport = false;
                    if (result.Success && result.Installed && !result.NeedsUpdate)
                        result.State = "DIAGNOSTIC RUNTIME INSTALLED";
                    result.Message = result.NeedsUpdate
                        ? "Close Scrap Mechanic to update the diagnostic Map Link runtime."
                        : "Map Link provides in-game diagnostic commands. This map uses the offline save; legacy terrain exports are not imported. Live tracking is not enabled.";
                    return result;
                }
                LoadCacheOnce(result);
                if (!result.Installed)
                {
                    if (exactCells > 0)
                    {
                        result.State = "SAMPLED TERRAIN AVAILABLE";
                        result.Message = "Validated sampled game terrain is cached. Install Map Link only when you want to refresh it.";
                        result.ExactCellCount = exactCells;
                        result.ImportHash = importHash ?? String.Empty;
                    }
                    return result;
                }
                if (result.NeedsUpdate)
                {
                    result.State = "MAP LINK UPDATE REQUIRED";
                    result.Message = "Close Scrap Mechanic and update Map Link before exporting terrain.";
                    result.CanExport = false;
                    return result;
                }
                ReadProgress(result);
                // Progress is advisory. Import and validation run afterwards so a
                // corrupt or wrong-save commit cannot be hidden by a COMPLETE
                // progress record.
                ImportCommittedIfNew(result);
                if (awaitingCancel && !String.Equals(result.State,
                    "CANCELLED", StringComparison.Ordinal) &&
                    !String.Equals(result.State, "FAILED", StringComparison.Ordinal))
                {
                    result.State = "AWAITING CANCEL COMMAND";
                    result.Message = "In Scrap Mechanic chat, run /slmaptest cancel. The app cannot cancel a running export through cached game resources.";
                }
                else if (awaitingCommand && !String.Equals(result.State,
                    "EXPORTING", StringComparison.Ordinal))
                {
                    result.State = "AWAITING IN-GAME COMMAND";
                    result.Message = "In Scrap Mechanic chat, run /slmaptest export. The app will detect it automatically.";
                }
                // The commit-last pointer and its validated manifest are
                // authoritative. A same-generation FAILED progress record can
                // be stale or a false negative from Scrap Mechanic's JSON read
                // cache, so never let it hide a fully validated generation.
                bool validatedCurrentGeneration = exactCells > 0 &&
                    !String.IsNullOrWhiteSpace(importedGeneration) &&
                    String.Equals(result.Generation, importedGeneration,
                        StringComparison.Ordinal);
                if (exactCells > 0 && (validatedCurrentGeneration ||
                    String.Equals(result.State, "READY TO EXPORT", StringComparison.Ordinal) ||
                    String.Equals(result.State, "COMPLETE", StringComparison.Ordinal)))
                {
                    result.State = "SAMPLED TERRAIN AVAILABLE";
                    result.Message = "A validated 128×96 Overworld surface generation is loaded.";
                }
                result.ExactCellCount = exactCells;
                result.ImportHash = importHash ?? String.Empty;
                result.CanExport = result.Installed &&
                    !String.Equals(result.State, "EXPORTING", StringComparison.Ordinal) &&
                    !String.Equals(result.State, "SAMPLING SURFACE", StringComparison.Ordinal) &&
                    !String.Equals(result.State, "PACKAGING SURFACE", StringComparison.Ordinal);
                return result;
            }
        }

        internal WorldMapLinkStatus Install(bool enabled)
        {
            lock (sync)
            {
                GamePatchResult changed = PatchHelperClient.Execute(
                    PatchHelperProtocol.WorldMapLink, enabled, "");
                patchStatus = changed;
                statusCheckedUtc = DateTime.UtcNow;
                if (!changed.Success)
                    return new WorldMapLinkStatus
                    {
                        Success = false,
                        Error = changed.Cancelled ? "Map Link installation was cancelled." : changed.Error,
                        State = changed.Cancelled ? "CANCELLED" : "INCOMPATIBLE"
                    };
                ResolveExchange();
                return GetStatus(true);
            }
        }

        internal WorldMapLinkStatus BeginExport()
        {
            lock (sync)
            {
                if (publish == null)
                    return new WorldMapLinkStatus { Success = false,
                        State = "OFFLINE MAP", CanExport = false,
                        Error = "Legacy terrain export is unavailable in the offline map." };
                RefreshPatchStatus(true);
                WorldMapLinkStatus status = BaseStatus();
                if (!status.Installed)
                {
                    status.Success = false;
                    status.Error = "Install Map Link before requesting exact terrain.";
                    return status;
                }
                if (status.NeedsUpdate)
                {
                    status.Success = false;
                    status.Error = "Update Map Link before exporting terrain.";
                    return status;
                }
                if (!Directory.Exists(exchange))
                {
                    status.Success = false;
                    status.Error = "The Map Link exchange folder is missing. Repair Map Link while the game is closed.";
                    return status;
                }
                awaitingCommand = true;
                awaitingCancel = false;
                status.State = "AWAITING IN-GAME COMMAND";
                status.Message = "Load the selected Survival world, then run /slmaptest export in game chat.";
                return status;
            }
        }

        internal WorldMapLinkStatus Cancel()
        {
            lock (sync)
            {
                WorldMapLinkStatus result = BaseStatus();
                awaitingCommand = false;
                awaitingCancel = true;
                result.State = "AWAITING CANCEL COMMAND";
                result.Message = "Run /slmaptest cancel in Scrap Mechanic chat. No incomplete generation will be accepted.";
                return result;
            }
        }

        private void RefreshPatchStatus(bool force)
        {
            if (!force && patchStatus != null &&
                (DateTime.UtcNow - statusCheckedUtc).TotalSeconds < 3) return;
            patchStatus = PatchHelperClient.GetStatus(PatchHelperProtocol.WorldMapLink);
            statusCheckedUtc = DateTime.UtcNow;
            ResolveExchange();
        }

        private void ResolveExchange()
        {
            exchange = patchStatus != null && !String.IsNullOrWhiteSpace(patchStatus.GamePath)
                ? Path.Combine(patchStatus.GamePath, "Survival", "ScrapLab", "MapLink", "Exchange")
                : String.Empty;
        }

        private WorldMapLinkStatus BaseStatus()
        {
            if (patchStatus == null || !patchStatus.Success)
                return new WorldMapLinkStatus
                {
                    Success = false,
                    Error = patchStatus == null ? "Map Link status is unavailable." : patchStatus.Error,
                    State = "INCOMPATIBLE"
                };
            bool installed = patchStatus.Installed;
            return new WorldMapLinkStatus
            {
                Success = true,
                Installed = installed,
                NeedsUpdate = patchStatus.NeedsUpdate,
                CanInstall = patchStatus.CanApply,
                CanExport = installed,
                State = patchStatus.NeedsUpdate ? "MAP LINK UPDATE REQUIRED" :
                    installed ? "READY TO EXPORT" : "MAP LINK NOT INSTALLED",
                Message = patchStatus.CompatibilityReason,
                CompatibilityState = patchStatus.CompatibilityState
            };
        }

        private void ReadProgress(WorldMapLinkStatus result)
        {
            if (String.IsNullOrEmpty(exchange)) return;
            string path = Path.Combine(exchange, "progress.json");
            if (!File.Exists(path)) return;
            try
            {
                LinkProgress progress = WorldMapUtilities.CreateSerializer()
                    .Deserialize<LinkProgress>(WorldMapExchangeValidator.NormalizeIntegralJsonNumbers(
                        ReadExchangeText(path, 256 * 1024)));
                if (progress == null || progress.SchemaVersion != 3) return;
                result.RequestId = progress.RequestId;
                result.Generation = progress.Generation;
                result.CompletedCells = progress.CompletedCells;
                result.TotalCells = progress.TotalCells;
                result.CompletedSurfaceSamples = progress.CompletedSurfaceSamples;
                result.TotalSurfaceSamples = progress.TotalSurfaceSamples;
                result.SurfaceProfileCount = progress.SurfaceProfileCount;
                result.Percent = Math.Max(0, Math.Min(100, progress.Percent));
                result.State = progress.State ?? result.State;
                result.Message = progress.Message ?? result.Message;
                if (String.Equals(result.State, "EXPORTING", StringComparison.Ordinal) ||
                    String.Equals(result.State, "SAMPLING SURFACE", StringComparison.Ordinal) ||
                    String.Equals(result.State, "PACKAGING SURFACE", StringComparison.Ordinal))
                    awaitingCommand = false;
                if (String.Equals(result.State, "CANCELLED", StringComparison.Ordinal) ||
                    String.Equals(result.State, "FAILED", StringComparison.Ordinal))
                {
                    awaitingCommand = false;
                    awaitingCancel = false;
                }
            }
            catch { }
        }

        private void ImportCommittedIfNew(WorldMapLinkStatus result)
        {
            if (String.IsNullOrEmpty(exchange)) return;
            string latestPath = Path.Combine(exchange, "latest.json");
            if (!File.Exists(latestPath)) return;
            try
            {
                LinkLatest latest = WorldMapUtilities.CreateSerializer().Deserialize<LinkLatest>(
                    WorldMapExchangeValidator.NormalizeIntegralJsonNumbers(
                        ReadExchangeText(latestPath, 128 * 1024)));
                // Schema 2 contains only the rejected coarse/thumbnail
                // surface. A pre-v4 runtime may leave that old pointer behind
                // until the user intentionally runs a fresh export.
                if (latest == null || latest.SchemaVersion != 3 ||
                    !String.Equals(latest.State, "COMPLETE", StringComparison.Ordinal) ||
                    String.IsNullOrWhiteSpace(latest.Manifest)) return;
                if (String.Equals(importedGeneration, latest.Generation, StringComparison.Ordinal)) return;
                WorldMapExchangeValidationResult validated =
                    WorldMapExchangeValidator.Validate(exchange, latest.Manifest);
                if (!validated.Valid) throw new InvalidDataException(validated.Error);
                if (!String.Equals(validated.Manifest.Generation, latest.Generation, StringComparison.Ordinal) ||
                    validated.Manifest.CellCount != latest.CellCount)
                    throw new InvalidDataException("The Map Link pointer and manifest disagree.");
                MapBaseSnapshot current = snapshot();
                if (current == null) return;
                if (current.World != null && current.World.Seed != 0 &&
                    validated.Manifest.Seed != 0 && current.World.Seed != validated.Manifest.Seed)
                    throw new InvalidDataException(
                        "The exact terrain belongs to a different save seed. Load the selected save and export again.");
                publish(validated.Cells, validated.SurfaceProfiles, validated.Manifest, validated.ImportHash);
                SaveCache(current.SaveFingerprint, validated);
                importedGeneration = validated.Manifest.Generation;
                importHash = validated.ImportHash;
                exactCells = validated.Cells.Count;
                awaitingCommand = false;
                awaitingCancel = false;
            }
            catch (Exception ex)
            {
                result.State = "INCOMPATIBLE";
                result.Message = ex.Message;
            }
        }

        private void SaveCache(string fingerprint, WorldMapExchangeValidationResult value)
        {
            if (String.IsNullOrWhiteSpace(fingerprint)) return;
            string root = ProductPaths.LocalDataPath("WorldMap", "TerrainCache");
            Directory.CreateDirectory(root);
            LinkCache cache = new LinkCache
            {
                SchemaVersion = 3, SaveFingerprint = fingerprint,
                ImportHash = value.ImportHash, Manifest = value.Manifest,
                Cells = value.Cells, SurfaceProfiles = value.SurfaceProfiles,
                CreatedUtc = DateTime.UtcNow.ToString("O"),
                PayloadHash = CachePayloadHash(value.Manifest, value.Cells,
                    value.SurfaceProfiles, value.ImportHash)
            };
            string path = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" +
                value.ImportHash.Substring(0, 12) + ".json");
            WorldMapUtilities.WriteUtf8Atomic(path, WorldMapUtilities.Serialize(cache));
            FileInfo[] files = new DirectoryInfo(root).GetFiles("*.json")
                .OrderByDescending(file => file.CreationTimeUtc).ToArray();
            for (int index = 3; index < files.Length; index++)
                try { files[index].Delete(); } catch { }
        }

        private void LoadCacheOnce(WorldMapLinkStatus result)
        {
            if (cacheChecked || exactCells > 0) return;
            MapBaseSnapshot current = snapshot();
            if (current == null) return;
            cacheChecked = true;
            string root = ProductPaths.LocalDataPath("WorldMap", "TerrainCache");
            if (!Directory.Exists(root)) return;
            foreach (FileInfo file in new DirectoryInfo(root).GetFiles("*.json")
                .OrderByDescending(value => value.CreationTimeUtc).Take(3))
            {
                try
                {
                    if (file.Length <= 0 || file.Length > 96L * 1024 * 1024) continue;
                    LinkCache cache = WorldMapUtilities.CreateSerializer()
                        .Deserialize<LinkCache>(File.ReadAllText(file.FullName, Encoding.UTF8));
                    if (cache == null || cache.SchemaVersion != 3 ||
                        !String.Equals(cache.SaveFingerprint, current.SaveFingerprint,
                            StringComparison.Ordinal) || cache.Manifest == null ||
                        cache.Cells == null || cache.Cells.Count != 12288 ||
                        cache.SurfaceProfiles == null || cache.SurfaceProfiles.Count == 0 ||
                        !String.Equals(cache.PayloadHash,
                            CachePayloadHash(cache.Manifest, cache.Cells,
                                cache.SurfaceProfiles, cache.ImportHash),
                            StringComparison.OrdinalIgnoreCase)) continue;
                    publish(cache.Cells, cache.SurfaceProfiles, cache.Manifest, cache.ImportHash);
                    importedGeneration = cache.Manifest.Generation;
                    importHash = cache.ImportHash;
                    exactCells = cache.Cells.Count;
                    result.Message = "A SHA-256-verified sampled-terrain cache was restored.";
                    return;
                }
                catch { }
            }
        }

        private static string CachePayloadHash(WorldMapProbeManifest manifest,
            List<MapTerrainCell> cells, List<MapTerrainSurfaceProfile> surfaceProfiles,
            string sourceHash)
        {
            string payload = WorldMapUtilities.Serialize(new
            {
                SourceHash = sourceHash ?? String.Empty,
                Manifest = manifest,
                Cells = cells,
                SurfaceProfiles = surfaceProfiles
            });
            return WorldMapUtilities.Sha256(new UTF8Encoding(false).GetBytes(payload));
        }

        private static string ReadExchangeText(string path, int maximumBytes)
        {
            // Scrap Mechanic writes progress and commit JSON while the map is
            // open. File.ReadAllText uses restrictive sharing on Windows and can
            // briefly make sm.json.save fail. A read/write/delete-shared handle
            // observes the file without ever blocking the game's writer.
            using (FileStream input = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = input.Length;
                if (length <= 0 || length > maximumBytes)
                    throw new InvalidDataException(
                        "A Map Link exchange file has an unsafe size.");
                byte[] bytes = new byte[(int)length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int read = input.Read(bytes, offset, bytes.Length - offset);
                    if (read <= 0) throw new EndOfStreamException(
                        "A Map Link exchange file changed while it was being read.");
                    offset += read;
                }
                int start = bytes.Length >= 3 && bytes[0] == 0xef &&
                    bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
                return new UTF8Encoding(false, true).GetString(
                    bytes, start, bytes.Length - start);
            }
        }

        private sealed class LinkProgress
        {
            public int SchemaVersion { get; set; }
            public string RequestId { get; set; }
            public string Generation { get; set; }
            public string State { get; set; }
            public string Message { get; set; }
            public int CompletedCells { get; set; }
            public int TotalCells { get; set; }
            public int CompletedSurfaceSamples { get; set; }
            public int TotalSurfaceSamples { get; set; }
            public int SurfaceProfileCount { get; set; }
            public int Percent { get; set; }
        }

        private sealed class LinkLatest
        {
            public int SchemaVersion { get; set; }
            public string State { get; set; }
            public string Generation { get; set; }
            public string Manifest { get; set; }
            public int CellCount { get; set; }
        }

        private sealed class LinkCache
        {
            public int SchemaVersion { get; set; }
            public string SaveFingerprint { get; set; }
            public string ImportHash { get; set; }
            public string CreatedUtc { get; set; }
            public string PayloadHash { get; set; }
            public WorldMapProbeManifest Manifest { get; set; }
            public List<MapTerrainCell> Cells { get; set; }
            public List<MapTerrainSurfaceProfile> SurfaceProfiles { get; set; }
        }
    }
}
