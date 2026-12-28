using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapInstalledSources
    {
        internal string GameRoot;
        internal string SourceStamp;
        internal string InstallationKey;
        internal CompiledTerrainTileCatalog TerrainCatalog;
        internal TerrainMaterialCatalog TerrainMaterials;
        internal WorldAssetCatalog WorldAssets;
        internal string WorldAssetSourceFingerprint;
    }

    // Catalogs are immutable after construction. Reusing them within the app
    // avoids reparsing thousands of installed registry/renderable records each
    // time the same save is refreshed.
    internal static class WorldMapInstalledSourceCache
    {
        private static readonly object Sync = new object();
        private static WorldMapInstalledSources current;

        internal static void Clear() { lock (Sync) { current = null; } }

        internal static WorldMapInstalledSources Get(string gameRoot,
            CancellationToken cancellation, TerrainHeaderPass pass = null)
        {
            string full = Path.GetFullPath(gameRoot);
            // Directory timestamps are only a hint: Steam, validation tools,
            // and manual repairs can replace a file in place without touching
            // every ancestor directory.  The bounded metadata stamp is cheap
            // compared with rebuilding the catalogs and prevents a stale
            // process-wide catalog from validating a segmented cache.
            var observed = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            string stamp = ReadStamp(full, cancellation, observed);
            lock (Sync)
            {
                if (current != null && String.Equals(current.GameRoot, full,
                    StringComparison.OrdinalIgnoreCase) && String.Equals(
                    current.SourceStamp, stamp, StringComparison.Ordinal))
                    return current;
            }
            // The installed object registry and the terrain index read disjoint
            // inputs. Join both before publishing a single verified generation.
            var registry = Task.Run(() => WorldAssetCatalog.Build(full, cancellation, observed),
                cancellation);
            var tiles = Task.Run(() =>
            {
                var catalog = TerrainTileSurfaceDecoder.Index(full, cancellation, pass);
                return new {
                    Terrain = catalog,
                    Materials = new TerrainMaterialCatalog(full),
                    Source = WorldAssetSceneBuilder.SourceFingerprint(full, catalog)
                };
            }, cancellation);
            Task.WhenAll(registry, tiles).GetAwaiter().GetResult();
            CompiledTerrainTileCatalog terrain = tiles.Result.Terrain;
            TerrainMaterialCatalog materials = tiles.Result.Materials;
            WorldAssetCatalog assets = registry.Result;
            string assetSources = tiles.Result.Source;
            string installationKey = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                "INSTALL-V2|" + stamp + "|" + terrain.Fingerprint + "|" +
                materials.BasemapFingerprint + "|" + assets.Fingerprint + "|" +
                assetSources));
            WorldMapInstalledSources result = new WorldMapInstalledSources
            {
                GameRoot = full,
                SourceStamp = stamp,
                InstallationKey = installationKey,
                TerrainCatalog = terrain,
                TerrainMaterials = materials,
                WorldAssets = assets,
                WorldAssetSourceFingerprint = assetSources
            };
            lock (Sync)
            {
                current = result;
                return current;
            }
        }

        internal static bool StillCurrent(WorldMapInstalledSources value,
            CancellationToken cancellation)
        {
            return value != null && String.Equals(value.SourceStamp,
                ComputeStamp(value.GameRoot, cancellation),
                StringComparison.Ordinal);
        }

        private static string ComputeStamp(string gameRoot,
            CancellationToken cancellation)
        {
            return ReadStamp(gameRoot, cancellation, null);
        }

        // Keep one short-lived view of native directory metadata during a
        // rebuild. Callers verifying a completed generation always read afresh.
        private static string ReadStamp(string gameRoot, CancellationToken cancellation,
            Dictionary<string, FileInfo> observed)
        {
            cancellation.ThrowIfCancellationRequested();
            string[] roots =
            {
                Path.Combine(gameRoot, "Data", "Effects"),
                Path.Combine(gameRoot, "Data", "Character"),
                Path.Combine(gameRoot, "Survival", "Character"),
                Path.Combine(gameRoot, "ChallengeData", "Character"),
                Path.Combine(gameRoot, "Survival", "Scripts", "game"),
                Path.Combine(gameRoot, "Survival", "Scripts", "terrain"),
                Path.Combine(gameRoot, "Data", "Gui", "Resolutions", "1920x1080", "Beacon"),
                Path.Combine(gameRoot, "Survival", "Gui", "NodeIcons"),
                Path.Combine(gameRoot, "Data", "Harvestables"),
                Path.Combine(gameRoot, "Survival", "Harvestables"),
                Path.Combine(gameRoot, "Survival", "Kinematics"),
                Path.Combine(gameRoot, "Survival", "DungeonTiles"),
                Path.Combine(gameRoot, "Data", "Mesh"),
                Path.Combine(gameRoot, "Survival", "Meshes"),
                Path.Combine(gameRoot, "Data", "Textures"),
                Path.Combine(gameRoot, "Survival", "Textures"),
                Path.Combine(gameRoot, "Survival", "Projectiles"),
                Path.Combine(gameRoot, "Survival", "Lighting"),
                Path.Combine(gameRoot, "Data", "Weather"),
                Path.Combine(gameRoot, "Data", "Particles"),
                Path.Combine(gameRoot, "Survival", "Effects"),
                Path.Combine(gameRoot, "Survival", "Decals"),
                Path.Combine(gameRoot, "Survival", "Particles"),
                Path.Combine(gameRoot, "Data", "Terrain"),
                Path.Combine(gameRoot, "Data", "Objects"),
                Path.Combine(gameRoot, "Data", "Render"),
                Path.Combine(gameRoot, "Survival", "Terrain"),
                Path.Combine(gameRoot, "Survival", "Objects"),
                Path.Combine(gameRoot, "Survival", "LocalPrefabs")
            };
            HashSet<string> extensions = new HashSet<string>(new[]
            {
                ".effectset", ".tile", ".tileson", ".prefab", ".prefabson", ".json", ".assetset",
                ".harvestableset", ".kinematicset", ".clutterset",
                ".decalset", ".shapeset", ".rend", ".tga", ".png",
                ".fbx", ".dae", ".mesh", ".lua", ".exr",
                ".voxelmaterialset", ".surface", ".rendersettings",
                ".todsettings", ".fogsettings", ".weather"
            }, StringComparer.OrdinalIgnoreCase);
            // Root readers use private buffers. Only the scanner merges the
            // results, in root order. A failed read invalidates the whole scan.
            var files = observed == null ? null : new List<FileInfo>[roots.Length];
            var entries = new List<string>[roots.Length];
            var options = new ParallelOptions {
                CancellationToken = cancellation,
                MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2))
            };
            try
            {
                Parallel.For(0, roots.Length, options, index =>
                {
                    string root = roots[index];
                    var rows = entries[index] = new List<string>();
                    var list = files == null ? null : files[index] = new List<FileInfo>();
                    if (!Directory.Exists(root)) return;
                    int seen = 0;
                    foreach (FileInfo info in new DirectoryInfo(root).EnumerateFiles("*",
                        SearchOption.AllDirectories))
                    {
                        if ((seen++ & 255) == 0) cancellation.ThrowIfCancellationRequested();
                        if (!extensions.Contains(info.Extension)) continue;
                        if (list != null) list.Add(info);
                        rows.Add(info.FullName.Substring(gameRoot.Length)
                            .Replace('\\', '/').ToLowerInvariant() + "|" +
                            info.Length.ToString(CultureInfo.InvariantCulture) + "|" +
                            info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                    }
                });
            }
            catch (AggregateException failure)
            {
                cancellation.ThrowIfCancellationRequested();
                throw failure.Flatten().InnerExceptions[0];
            }
            var identities = new List<string>(entries.Sum(e => e.Count));
            foreach (var rows in entries) identities.AddRange(rows);
            if (files != null)
                foreach (var list in files)
                    foreach (var info in list) observed[info.FullName] = info;
            cancellation.ThrowIfCancellationRequested();
            identities.Sort(StringComparer.Ordinal);
            return WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                String.Join("\n", identities)));
        }
    }
}
