using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ScrapLab.WorldMap
{
    public sealed class MapTerrainTileMetadata
    {
        public string Uuid { get; set; }
        public string Category { get; set; }
        public string PreviewRoute { get; set; }
        public bool PreviewAvailable { get; set; }
        public int TileSize { get; set; }
    }

    public sealed class MapTerrainCatalog
    {
        public bool Success { get; set; }
        public string CatalogHash { get; set; }
        public int TileCount { get; set; }
        public int PreviewCount { get; set; }
        public int MissingPreviewCount { get; set; }
        public List<MapTerrainTileMetadata> Tiles { get; set; }
    }

    internal sealed class TerrainTileCatalog
    {
        private sealed class PreviewRecord
        {
            internal string Path;
            internal string Category;
            internal bool Ambiguous;
        }

        private readonly Dictionary<string, PreviewRecord> previews =
            new Dictionary<string, PreviewRecord>(
                StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> routes =
            new Dictionary<string, string>(StringComparer.Ordinal);

        internal TerrainTileCatalog(string gameRoot, TerrainHeaderPass pass = null,
            CancellationToken cancellation = default(CancellationToken))
        {
            if (String.IsNullOrWhiteSpace(gameRoot) ||
                !Directory.Exists(gameRoot))
                return;
            try
            {
                CompiledTerrainTileCatalog catalog =
                    TerrainTileSurfaceDecoder.Index(gameRoot, cancellation, pass);
                foreach (KeyValuePair<string, CompiledTerrainTileSource> pair
                    in catalog.Sources)
                {
                    string route = "terrain/" + pair.Key + ".png";
                    string preview;
                    bool available = catalog.PreviewRoutes.TryGetValue(
                        route, out preview);
                    previews[pair.Key] = new PreviewRecord
                    {
                        Path = available ? preview : String.Empty,
                        Category = pair.Value.Category,
                        Ambiguous = false
                    };
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                previews.Clear();
            }
            foreach (KeyValuePair<string, PreviewRecord> pair in previews)
            {
                if (pair.Value.Ambiguous ||
                    String.IsNullOrWhiteSpace(pair.Value.Path))
                    continue;
                routes.Add("terrain/" + pair.Key + ".png", pair.Value.Path);
            }
        }

        internal IDictionary<string, string> PreviewRoutes
        {
            get { return routes; }
        }

        internal MapTerrainCatalog Describe(IEnumerable<MapTerrainCell> source)
        {
            List<MapTerrainCell> cells = (source ??
                Enumerable.Empty<MapTerrainCell>()).ToList();
            Dictionary<string, int> sizes = new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase);
            foreach (MapTerrainCell cell in cells)
            {
                string uuid = Normalize(cell == null ? null : cell.TileUuid);
                if (String.IsNullOrEmpty(uuid)) continue;
                int size = Math.Max(1,
                    Math.Max(Math.Abs(cell.OffsetX), Math.Abs(cell.OffsetY)) + 1);
                int previous;
                if (!sizes.TryGetValue(uuid, out previous) || size > previous)
                    sizes[uuid] = size;
            }

            List<MapTerrainTileMetadata> tiles = new List<MapTerrainTileMetadata>();
            foreach (KeyValuePair<string, int> pair in sizes.OrderBy(x => x.Key,
                StringComparer.OrdinalIgnoreCase))
            {
                PreviewRecord preview;
                bool found = previews.TryGetValue(pair.Key, out preview) &&
                    !preview.Ambiguous;
                bool previewAvailable = found &&
                    !String.IsNullOrEmpty(preview.Path);
                tiles.Add(new MapTerrainTileMetadata
                {
                    Uuid = pair.Key,
                    Category = found ? preview.Category : "UNKNOWN TILE",
                    PreviewRoute = previewAvailable
                        ? "terrain/" + pair.Key + ".png" : "",
                    PreviewAvailable = previewAvailable,
                    TileSize = pair.Value
                });
            }

            string signature = String.Join("\n", tiles.Select(x =>
                x.Uuid + "|" + x.Category + "|" + x.TileSize.ToString() +
                "|" + (x.PreviewAvailable ? "1" : "0")));
            return new MapTerrainCatalog
            {
                Success = true,
                CatalogHash = Hash(signature),
                TileCount = tiles.Count,
                PreviewCount = tiles.Count(x => x.PreviewAvailable),
                MissingPreviewCount = tiles.Count(x => !x.PreviewAvailable),
                Tiles = tiles
            };
        }

        private static string Normalize(string value)
        {
            Guid uuid;
            return Guid.TryParse(value, out uuid)
                ? uuid.ToString("D").ToLowerInvariant() : String.Empty;
        }

        private static string Hash(string value)
        {
            using (SHA256 sha = SHA256.Create())
                return WorldMapUtilities.ToHex(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? "")));
        }
    }
}
