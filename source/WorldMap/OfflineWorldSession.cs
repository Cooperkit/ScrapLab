using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Immutable per-save catalog. Requests carry a world ID and the root
    // snapshot ID. There is deliberately no process-wide "current world".
    internal sealed class OfflineWorldSession : IDisposable
    {
        private readonly WorldMapOperationManager root;
        private readonly WorldMapScanData owner;
        private readonly string operation;
        private readonly object sync = new object(), builder = new object();
        private readonly Dictionary<int, WorldMapOperationManager> loaded =
            new Dictionary<int, WorldMapOperationManager>();
        private readonly LinkedList<int> lru = new LinkedList<int>();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private OfflineWorldSources sources;
        private const int MaxInteriors = 6, MaxRetained = 235000;
        private int retained;
        private readonly object environment;
        private readonly Lazy<byte[]> colorTables;
        internal byte[] Colors { get { return colorTables.Value; } }
        internal readonly OfflineWorldRegistry Registry;
        internal readonly WorldVoxelMaterials Materials;
        internal readonly HashSet<string> UnitUuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal OfflineWorldSession(WorldMapOperationManager scans, string operationId)
        {
            root = scans;
            operation = operationId;
            owner = root.VerifiedData(operationId);
            if (owner == null || owner.AssetCatalog == null || owner.TerrainCatalog == null)
                throw new InvalidOperationException("Worlds are available after the read-only scan finishes.");
            Materials = new WorldVoxelMaterials(owner.AssetCatalog);
            colorTables = new Lazy<byte[]>(() => OfflineEnvironment.ColorTables(owner.AssetCatalog));
            CheckSave();
            using (var db = SqliteDatabase.OpenReadOnly(owner.SourcePath))
            {
                Registry = OfflineWorldRegistry.Read(db, lifetime.Token);
                environment = OfflineEnvironment.Read(db, owner.AssetCatalog);
                try
                {
                    using (var rows = db.Prepare("SELECT DISTINCT substr(data,19,18) FROM Unit " +
                        "WHERE worldId BETWEEN 1 AND 65533 AND length(data)>=36 LIMIT 8192"))
                        while (rows.Read())
                        {
                            byte[] bytes = rows.GetBlob(0);
                            UnitUuids.Add(WorldMapOfflineScanner.ReadUuid(bytes, 0));
                            UnitUuids.Add(WorldMapOfflineScanner.ReadUuid(bytes, 2));
                        }
                }
                catch (SqliteException) { }
            }
            foreach (var u in owner.Snapshot.Layers.SelectMany(l => l.Entities).Where(e => e.Unit != null))
                UnitUuids.Add(u.Uuid);
            owner.Voxels = WorldVoxelField.Build(owner.SourcePath, Registry.Worlds[1], null,
                owner.TerrainCatalog, owner.Snapshot.TerrainCells, lifetime.Token);
            WorldAssetSceneBuilder.BindVoxelWater(owner, lifetime.Token);
            CheckSave();
        }

        private void CheckSave()
        {
            lifetime.Token.ThrowIfCancellationRequested();
            if (root.VerifiedData(operation) != owner || RaidService.IsGameRunning() ||
                !String.Equals(CreationCleaner.Fingerprint(owner.SourcePath), owner.Snapshot.DatabaseFingerprint,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The save is active or has changed. Close the game and reopen the offline map.");
        }

        internal object Describe()
        {
            return new { Success = true, Root = owner.Snapshot.SnapshotId, Generation = owner.Generation,
                Worlds = Registry.Worlds.Values.OrderBy(w => w.Id).ToArray(), Portals = Registry.Portals,
                Environment = environment, Overworld = DescribeScene(owner) };
        }

        internal static object DescribeScene(WorldMapScanData data)
        {
            var field = data.Voxels;
            return new { Success = true, Id = data.Snapshot.World.Id, SnapshotId = data.Snapshot.SnapshotId,
                Generation = data.Generation, View = data.Interior,
                data.DurationMilliseconds, data.StageMilliseconds,
                Field = field == null ? null : new {
                    Chunks = field.Count, Dense = field.Dense, Bytes = field.ByteLength,
                    PackedPages = field.PackedPages, SharedPages = field.SharedPages,
                    Edited = field.EditedChunks, Samples = field.EditedSamples,
                    Empty = field.EmptyRows, Unsupported = field.Unsupported, Paths = field.Veins, field.Water
                }
            };
        }

        // KiB-scale retention estimates from SceneMemoryChecks. Template
        // records expand into separate placements on paged reads. Persistent
        // objects are shared across family filters. Keep an independent count
        // ceiling for per-view state and uncommon layouts.
        private static int Cost(WorldMapScanData data)
        {
            long saved = data.AssetScene.PersistentCells.Values.Sum(x => (long)x.Count);
            long charge = 4096 + data.Snapshot.TerrainCells.Count +
                3L * data.AssetScene.TemplatePlacementCount + (7 * saved + 7) / 8 +
                (data.Voxels == null ? 0 : data.Voxels.ByteLength / 1024);
            return (int)Math.Min(charge, MaxRetained);
        }

        private WorldMapOperationManager Cached(int id)
        {
            if (id == 1) return root;
            lock (sync)
            {
                WorldMapOperationManager result;
                if (!loaded.TryGetValue(id, out result)) return null;
                lru.Remove(id); lru.AddLast(id);
                return result;
            }
        }

        internal WorldMapOperationManager Resolve(int id)
        {
            lifetime.Token.ThrowIfCancellationRequested();
            OfflineDestination world;
            if (!Registry.Worlds.TryGetValue(id, out world)) throw new InvalidDataException("Unknown saved world.");
            var result = Cached(id);
            if (result != null) return result;
            // One reconstruction per session, with independent locks for hot
            // reads. Active Overworld and other tabs never wait for a cold build.
            lock (builder)
            {
                result = Cached(id);
                if (result != null) return result;
                CheckSave();
                if (sources == null) sources = OfflineWorldSources.Read(owner.SourcePath,
                    Registry, owner.AssetCatalog, lifetime.Token, owner.TerrainCatalog);
                var data = WorldMapOfflineScanner.Interior(owner, sources, world, lifetime.Token);
                CheckSave();
                result = WorldMapOperationManager.FromVerifiedWorld(operation, data);
                lock (sync)
                {
                    lifetime.Token.ThrowIfCancellationRequested();
                    retained += Cost(data);
                    while (lru.Count > 0 && (lru.Count >= MaxInteriors || retained > MaxRetained))
                    {
                        int evict = lru.First.Value;
                        retained -= Cost(loaded[evict].VerifiedData(operation));
                        // Read views hold only managed indexes. Drop ownership,
                        // allowing an in-flight page to finish on the old index.
                        loaded.Remove(evict); lru.RemoveFirst();
                    }
                    lru.AddLast(id); loaded[id] = result;
                }
            }
            return result;
        }

        internal WorldMapOperationManager Parse(ref string route)
        {
            string[] parts = route.Split(new[] { '/' }, 4);
            int id;
            if (parts.Length != 4 || parts[0] != "world" || parts[1] != owner.Snapshot.SnapshotId ||
                !Int32.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out id) ||
                parts[2] != id.ToString(CultureInfo.InvariantCulture) || String.IsNullOrEmpty(parts[3]))
                throw new InvalidDataException("Invalid or expired map world address.");
            route = parts[3];
            return Resolve(id);
        }

        public void Dispose()
        {
            lifetime.Cancel();
            lock (sync) { loaded.Clear(); lru.Clear(); retained = 0; }
        }
    }
}
