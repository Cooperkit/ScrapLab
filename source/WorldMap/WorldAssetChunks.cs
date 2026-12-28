using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TerrainCache = System.Runtime.CompilerServices.ConditionalWeakTable<
    ScrapLab.WorldMap.MapBaseSnapshot, ScrapLab.WorldMap.WorldAssetSceneBuilder.TerrainIndex>;
using System.Text;

namespace ScrapLab.WorldMap
{
    public sealed class MapWorldAssetChunkManifest
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public int SchemaVersion { get; set; }
        public string SceneFingerprint { get; set; }
        public int ChunkSize { get; set; }
        public int PageSize { get; set; }
        public double WorldMinX { get; set; }
        public double WorldMaxX { get; set; }
        public double WorldMinY { get; set; }
        public double WorldMaxY { get; set; }
        public int BinaryVersion { get; set; }
        public int ChunkColumns { get; set; }
        public int ChunkRows { get; set; }
        public object ExtendedRegions { get; set; }
    }

    public sealed class MapWorldAssetChunkPage
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public int SchemaVersion { get; set; }
        public string SceneFingerprint { get; set; }
        public string ChunkId { get; set; }
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public int ChunkSize { get; set; }
        public string Detail { get; set; }
        public int PageIndex { get; set; }
        public int PageCount { get; set; }
        public int PageSize { get; set; }
        public int ExpectedCount { get; set; }
        public bool Complete { get; set; }
        public string ContentHash { get; set; }
        public string PageHash { get; set; }
        public Dictionary<string, int> FamilyCounts { get; set; }
        public List<MapWorldAssetPlacement> Placements { get; set; }
    }

    internal sealed class WorldAssetChunkService
    {
        internal const int SchemaVersion = 1;
        internal const int ChunkSize = 128;
        internal const int PageSize = 1500;
        private const int MaximumChunkPlacements = 250000;
        private const int MaximumCachedChunks = 96;
        private int cachedReferences;
        private int referenceLimit = Int32.MaxValue;

        // Called only while creating an unpublished immutable interior view.
        // Repeated layer combinations can otherwise retain dozens of nearly
        // identical 100,000-entry arrays for one warehouse address.
        internal void BudgetInterior(MapWorldAssetScene scene)
        {
            long records = scene.TemplatePlacementCount + scene.PersistentCells.Values.Sum(items => (long)items.Count);
            referenceLimit = (int)Math.Min(2L * MaximumChunkPlacements, Math.Max(4096L, 2 * records));
        }
        private readonly object sync = new object();
        private readonly Dictionary<string, ChunkPayload> cache =
            new Dictionary<string, ChunkPayload>(StringComparer.Ordinal);
        private readonly LinkedList<string> recency = new LinkedList<string>();
        private readonly Dictionary<string, LinkedListNode<string>> nodes =
            new Dictionary<string, LinkedListNode<string>>(StringComparer.Ordinal);

        // A late request from an older scan can finish after a replacement.
        // Never mix their terrain indexes or retain the older scan here.
        private volatile TerrainCache terrainIndexes = new TerrainCache();

        internal WorldAssetSceneBuilder.TerrainIndex TerrainFor(MapBaseSnapshot snapshot)
        {
            return terrainIndexes.GetValue(snapshot, s => new WorldAssetSceneBuilder.TerrainIndex(s));
        }

        internal void Clear()
        {
            lock (sync)
            {
                terrainIndexes = new TerrainCache();
                cache.Clear();
                cachedReferences = 0;
                recency.Clear();
                nodes.Clear();
            }
        }

        internal MapWorldAssetChunkManifest Manifest(MapWorldAssetScene scene,
            MapBaseSnapshot snapshot)
        {
            if (scene == null || snapshot == null)
                return new MapWorldAssetChunkManifest
                {
                    Success = false,
                    Error = "The installed world-asset scene is not ready."
                };
            MapTerrainBasemap map = snapshot.TerrainBasemap;
            double minX = map == null ? WorldMapCoordinates.WorldMinX : map.WorldMinX;
            double maxX = map == null ? WorldMapCoordinates.WorldMaxXExclusive : map.WorldMaxX;
            double minY = map == null ? WorldMapCoordinates.WorldMinY : map.WorldMinY;
            double maxY = map == null ? WorldMapCoordinates.WorldMaxYExclusive : map.WorldMaxY;
            if (map == null && snapshot.World != null && snapshot.World.Id != 1 && snapshot.World.Bounds != null)
            {
                var bounds = snapshot.World.Bounds;
                minX = bounds.XMin * 64; maxX = (bounds.XMax + 1) * 64;
                minY = bounds.YMin * 64; maxY = (bounds.YMax + 1) * 64;
            }
            minX = AlignFloor(minX); minY = AlignFloor(minY);
            maxX = AlignCeiling(maxX); maxY = AlignCeiling(maxY);
            return new MapWorldAssetChunkManifest
            {
                Success = true,
                Error = String.Empty,
                SchemaVersion = SchemaVersion,
                SceneFingerprint = scene.SceneFingerprint,
                ChunkSize = ChunkSize,
                PageSize = PageSize,
                WorldMinX = minX,
                WorldMaxX = maxX,
                WorldMinY = minY,
                WorldMaxY = maxY,
                BinaryVersion = 1,
                ChunkColumns = (int)Math.Ceiling((maxX - minX) / ChunkSize),
                ChunkRows = (int)Math.Ceiling((maxY - minY) / ChunkSize)
            };
        }

        internal MapWorldAssetChunkPage Page(string operationId,
            MapWorldAssetScene scene, MapBaseSnapshot snapshot,
            double originX, double originY, string detail,
            ISet<string> families, int pageIndex)
        {
            MapWorldAssetChunkManifest manifest = Manifest(scene, snapshot);
            if (!manifest.Success) return Failure(manifest.Error);
            if (!Finite(originX) || !Finite(originY) ||
                Math.Abs(originX / ChunkSize - Math.Round(originX / ChunkSize)) >
                    .000001 ||
                Math.Abs(originY / ChunkSize - Math.Round(originY / ChunkSize)) >
                    .000001)
                return Failure("World-asset chunk coordinates are not aligned.");
            if (originX < manifest.WorldMinX || originX >= manifest.WorldMaxX ||
                originY < manifest.WorldMinY || originY >= manifest.WorldMaxY)
                return Failure("World-asset chunk coordinates are outside the map.");
            string mode = String.Equals(detail, "close",
                StringComparison.OrdinalIgnoreCase) ? "close" : "region";
            string familyKey = String.Join(",", (families ??
                new HashSet<string>()).OrderBy(value => value,
                    StringComparer.OrdinalIgnoreCase));
            string key = (operationId ?? String.Empty) + "|" +
                (scene.SceneFingerprint ?? String.Empty) + "|" +
                originX.ToString("R", CultureInfo.InvariantCulture) + "|" +
                originY.ToString("R", CultureInfo.InvariantCulture) + "|" +
                mode + "|" + familyKey;
            ChunkPayload payload;
            lock (sync)
            {
                if (cache.TryGetValue(key, out payload)) Touch(key);
            }
            if (payload == null)
            {
                payload = Build(scene, snapshot, originX, originY, mode,
                    families);
                lock (sync)
                {
                    ChunkPayload existing;
                    if (cache.TryGetValue(key, out existing)) payload = existing;
                    else
                    {
                        cache[key] = payload;
                        cachedReferences += payload.Placements.Count;
                        Touch(key);
                        Trim();
                    }
                }
            }
            if (pageIndex < 0 || pageIndex >= payload.PageCount)
                return Failure("The requested world-asset chunk page does not exist.");
            int start = pageIndex * PageSize;
            var page = payload.Placements.GetRange(start, Math.Min(PageSize, payload.Placements.Count - start));
            string pageIdentity = String.Join("\n", page.Select(item =>
                item.StableId ?? String.Empty));
            return new MapWorldAssetChunkPage
            {
                Success = true,
                Error = String.Empty,
                SchemaVersion = SchemaVersion,
                SceneFingerprint = scene.SceneFingerprint,
                ChunkId = payload.ChunkId,
                OriginX = originX,
                OriginY = originY,
                ChunkSize = ChunkSize,
                Detail = mode,
                PageIndex = pageIndex,
                PageCount = payload.PageCount,
                PageSize = PageSize,
                ExpectedCount = payload.Placements.Count,
                Complete = pageIndex == payload.PageCount - 1,
                ContentHash = payload.ContentHash,
                PageHash = WorldMapUtilities.Sha256(
                    Encoding.UTF8.GetBytes(pageIdentity)),
                FamilyCounts = new Dictionary<string, int>(payload.FamilyCounts,
                    StringComparer.OrdinalIgnoreCase),
                Placements = page
            };
        }

        private ChunkPayload Build(MapWorldAssetScene scene,
            MapBaseSnapshot snapshot, double originX, double originY,
            string detail, ISet<string> families)
        {
            const double epsilon = .000001;
            // Query across the boundary, then give each unmodified anchor one
            // half-open owner below. Subtracting epsilon from the upper bound
            // lost rotated prefab anchors such as -128.00000000000023 from
            // BOTH chunks. Include adjacent template cells for exact edges too.
            MapWorldAssetViewport viewport = WorldAssetSceneBuilder.Query(scene,
                snapshot, originX - epsilon, originX + ChunkSize + epsilon,
                originY - epsilon, originY + ChunkSize + epsilon, families, detail,
                MaximumChunkPlacements, Double.NaN, Double.NaN, Double.NaN,
                Double.NaN, MaximumChunkPlacements, TerrainFor(snapshot));
            if (!viewport.Success)
                throw new InvalidOperationException(viewport.Error ??
                    "World-asset chunk expansion failed.");
            if (viewport.Truncated)
                throw new InvalidOperationException(
                    "A world-asset chunk exceeds the corruption safety bound.");
            List<MapWorldAssetPlacement> placements = viewport.Placements
                .Where(item => item != null && item.Position != null &&
                    item.Position.X >= originX &&
                    item.Position.X < originX + ChunkSize &&
                    item.Position.Y >= originY &&
                    item.Position.Y < originY + ChunkSize)
                .OrderBy(ChunkPriority)
                .ThenBy(item => item.StableId, StringComparer.Ordinal)
                .ToList();
            if (placements.Any(item => String.IsNullOrWhiteSpace(item.StableId)))
                throw new InvalidOperationException(
                    "A world-asset chunk contains an object without a stable ID.");
            string duplicateId = placements.GroupBy(item => item.StableId,
                StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => group.Key).FirstOrDefault();
            if (!String.IsNullOrEmpty(duplicateId))
                throw new InvalidOperationException(
                    "A world-asset chunk contains duplicate stable ID " +
                    duplicateId + ".");
            string identity = String.Join("\n", placements.Select(item =>
                item.StableId ?? String.Empty));
            string hash = WorldMapUtilities.Sha256(
                Encoding.UTF8.GetBytes(identity));
            string chunkId = "asset-chunk:" + detail + ":" +
                originX.ToString("0", CultureInfo.InvariantCulture) + ":" +
                originY.ToString("0", CultureInfo.InvariantCulture) + ":" +
                hash.Substring(0, 16);
            return new ChunkPayload
            {
                ChunkId = chunkId,
                Placements = placements,
                PageCount = Math.Max(1, (placements.Count + PageSize - 1) /
                    PageSize),
                ContentHash = hash,
                FamilyCounts = placements.GroupBy(item => item.Family ??
                    String.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.Count(),
                        StringComparer.OrdinalIgnoreCase)
            };
        }

        private void Touch(string key)
        {
            LinkedListNode<string> node;
            if (nodes.TryGetValue(key, out node)) recency.Remove(node);
            node = recency.AddLast(key);
            nodes[key] = node;
        }

        private void Trim()
        {
            // Retain the newest immutable payload through its last page.
            while ((cache.Count > MaximumCachedChunks || cachedReferences > referenceLimit && cache.Count > 1) &&
                recency.First != null)
            {
                string key = recency.First.Value;
                recency.RemoveFirst();
                nodes.Remove(key);
                cachedReferences -= cache[key].Placements.Count;
                cache.Remove(key);
            }
        }

        private static MapWorldAssetChunkPage Failure(string error)
        {
            return new MapWorldAssetChunkPage
            {
                Success = false,
                Error = error ?? "World-asset chunk request failed.",
                Placements = new List<MapWorldAssetPlacement>(),
                FamilyCounts = new Dictionary<string, int>()
            };
        }

        private static bool Finite(double value)
        { return !Double.IsNaN(value) && !Double.IsInfinity(value); }
        private static int ChunkPriority(MapWorldAssetPlacement value)
        {
            if (value == null) return 99;
            if (String.Equals(value.SourceKind, "LIQUID",
                StringComparison.OrdinalIgnoreCase)) return 0;
            if (String.Equals(value.SourceKind, "KINEMATIC",
                StringComparison.OrdinalIgnoreCase)) return 1;
            if (String.Equals(value.SourceKind, "BLUEPRINT",
                StringComparison.OrdinalIgnoreCase)) return 2;
            if (String.Equals(value.Family, "roads",
                StringComparison.OrdinalIgnoreCase)) return 3;
            if (String.Equals(value.Family, "structures",
                StringComparison.OrdinalIgnoreCase)) return 4;
            if (String.Equals(value.Family, "rocks",
                StringComparison.OrdinalIgnoreCase)) return 5;
            if (String.Equals(value.Family, "vegetation",
                StringComparison.OrdinalIgnoreCase)) return 6;
            return 7;
        }
        private static double AlignFloor(double value)
        { return Math.Floor(value / ChunkSize) * ChunkSize; }
        private static double AlignCeiling(double value)
        { return Math.Ceiling(value / ChunkSize) * ChunkSize; }

        private sealed class ChunkPayload
        {
            internal string ChunkId;
            internal List<MapWorldAssetPlacement> Placements;
            internal int PageCount;
            internal string ContentHash;
            internal Dictionary<string, int> FamilyCounts;
        }
    }
}
