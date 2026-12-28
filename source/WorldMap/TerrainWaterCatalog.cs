using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed class TerrainWaterVolume
    {
        internal double CenterX;
        internal double CenterY;
        internal double HalfX;
        internal double HalfY;
        internal double YawRadians;
        internal double SurfaceZ;

        internal bool Contains(double x, double y)
        {
            double dx = x - CenterX, dy = y - CenterY;
            double cosine = Math.Cos(YawRadians);
            double sine = Math.Sin(YawRadians);
            double localX = cosine * dx + sine * dy;
            double localY = -sine * dx + cosine * dy;
            const double epsilon = 0.001;
            return Math.Abs(localX) <= HalfX + epsilon &&
                Math.Abs(localY) <= HalfY + epsilon;
        }
    }

    internal sealed class TerrainFlattenVolume
    {
        internal double CenterX;
        internal double CenterY;
        internal double Radius;
        internal int CellOffsetX;
        internal int CellOffsetY;
    }

    internal sealed class TerrainWorldFlattenVolume
    {
        internal double CenterX;
        internal double CenterY;
        internal double Radius;
        internal double TargetElevation;
        internal bool LocalCellOnly;
        internal int CellX;
        internal int CellY;
    }

    // Scrap Mechanic does not use one global sea plane. Water is authored as
    // a collection of transformed Water.prefab boxes inside each terrain tile.
    // This focused decoder reads those installed definitions without expanding
    // unrelated tile assets, so dry depressions remain dry and each lake keeps
    // the height chosen by the game's terrain author.
    internal sealed class TerrainWaterCatalog
    {
        private const string WaterPrefabSuffix =
            "/localprefabs/environment_prefabs/water.prefab";
        private const double CellSize = WorldMapContract.CellSize;

        private readonly Dictionary<string, List<TerrainWaterVolume>> volumes =
            new Dictionary<string, List<TerrainWaterVolume>>(
                StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<TerrainFlattenVolume>> flatteners =
            new Dictionary<string, List<TerrainFlattenVolume>>(
                StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MapTerrainCell> terrainCells =
            new Dictionary<string, MapTerrainCell>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<TerrainWorldFlattenVolume>>
            flattenBuckets = new Dictionary<string,
                List<TerrainWorldFlattenVolume>>(StringComparer.Ordinal);
        private readonly List<TerrainWorldFlattenVolume> worldFlatteners =
            new List<TerrainWorldFlattenVolume>();

        internal int TileCount { get { return volumes.Count; } }
        internal int VolumeCount
        {
            get { return volumes.Values.Sum(item => item.Count); }
        }

        internal List<MapTerrainFlattenVolume> DescribeFlatteners()
        {
            return worldFlatteners.OrderBy(value => value.CenterY)
                .ThenBy(value => value.CenterX).ThenBy(value => value.Radius)
                .Select(value => new MapTerrainFlattenVolume
                {
                    CenterX = value.CenterX,
                    CenterY = value.CenterY,
                    Radius = value.Radius,
                    TargetElevation = value.TargetElevation,
                    LocalCellOnly = value.LocalCellOnly,
                    CellX = value.CellX,
                    CellY = value.CellY
                }).ToList();
        }

        internal static TerrainWaterCatalog Build(
            CompiledTerrainTileCatalog catalog,
            IEnumerable<MapTerrainCell> cells,
            CancellationToken cancellation)
        {
            return Build(catalog, cells, 0, false, cancellation);
        }

        internal static TerrainWaterCatalog Build(
            CompiledTerrainTileCatalog catalog,
            IEnumerable<MapTerrainCell> cells,
            long worldSeed,
            CancellationToken cancellation)
        {
            return Build(catalog, cells, worldSeed, true, cancellation);
        }

        private static TerrainWaterCatalog Build(
            CompiledTerrainTileCatalog catalog,
            IEnumerable<MapTerrainCell> cells,
            long worldSeed,
            bool includeSeededFlatteners,
            CancellationToken cancellation)
        {
            if (catalog == null || catalog.Sources == null)
                throw new ArgumentNullException("catalog");
            TerrainWaterCatalog result = new TerrainWaterCatalog();
            List<MapTerrainCell> cellList = (cells ??
                Enumerable.Empty<MapTerrainCell>()).Where(cell => cell != null)
                .ToList();
            HashSet<string> requested = new HashSet<string>(
                cellList.Where(cell =>
                        !String.IsNullOrWhiteSpace(cell.TileUuid))
                    .Select(cell => cell.TileUuid),
                StringComparer.OrdinalIgnoreCase);
            foreach (string uuid in requested.OrderBy(
                item => item, StringComparer.OrdinalIgnoreCase))
            {
                cancellation.ThrowIfCancellationRequested();
                CompiledTerrainTileSource source;
                if (!catalog.Sources.TryGetValue(uuid, out source))
                    continue;
                string definition = Path.ChangeExtension(source.Path, ".tileson");
                if (!File.Exists(definition)) continue;
                result.ReadTile(uuid, definition);
            }
            result.BindWorld(cellList, worldSeed, includeSeededFlatteners);
            return result;
        }

        // One tile per worker. The scene compiler consumes the same parsed
        // definition. Only the small water and terrain
        // records survive this step. Strict water decoding still fails closed.
        internal Dictionary<string, object> ReadTile(string uuid, string definition)
        {
            Dictionary<string, object> root = OfflineTemplateJson.Read(File.ReadAllText(definition));
            List<TerrainFlattenVolume> decodedFlatteners;
            List<TerrainWaterVolume> decoded = Decode(definition, root,
                out decodedFlatteners);
            if (decoded.Count > 0 || decodedFlatteners.Count > 0)
            {
                lock (volumes)
                {
                    if (decoded.Count > 0) volumes.Add(uuid, decoded);
                    if (decodedFlatteners.Count > 0)
                        flatteners.Add(uuid, decodedFlatteners);
                }
            }
            return root;
        }

        private TerrainElevation elevation;

        internal void BindWorld(IEnumerable<MapTerrainCell> cells,
            long worldSeed, bool includeSeededFlatteners)
        {
            var cellList = cells as List<MapTerrainCell>;
            if (cellList == null || cellList.Any(c => c == null))
                cellList = cells.Where(c => c != null).ToList();
            elevation = TerrainElevation.For(cellList);
            foreach (MapTerrainCell cell in cellList)
                terrainCells[CellKey(cell.X, cell.Y)] = cell;
            BuildWorldFlatteners(cellList, worldSeed, includeSeededFlatteners);
        }

        internal bool TryGetSurface(MapTerrainCell cell,
            double fractionX, double fractionY, out double surface)
        {
            return BindCell(cell).TryGetSurface(fractionX, fractionY, out surface);
        }

        // Bind the immutable tile data once for all 4,096 pixels in a cell.
        // This keeps the seeded flattening and surface rules shared with
        // individual point queries without formatting keys for every sample.
        internal struct CellSampler
        {
            internal MapTerrainCell Cell;
            internal List<TerrainWorldFlattenVolume> Flatteners;
            internal List<TerrainWaterVolume> Water;
            internal bool HasWater { get { return Water != null; } }
            internal double PlacementHeight;

            internal double ApplyFlattening(double fx, double fy, double elevation)
            {
                return Flatteners == null ? elevation : Flatten(Cell,
                    Flatteners, fx, fy, elevation);
            }

            internal bool TryGetSurface(double fx, double fy, out double surface)
            {
                surface = 0;
                if (Water == null) return false;
                double rx, ry;
                Rotate(fx, fy, Cell.Rotation, out rx, out ry);
                double tileX = (Cell.OffsetX + rx) * CellSize;
                double tileY = (Cell.OffsetY + ry) * CellSize;
                bool found = false;
                foreach (TerrainWaterVolume volume in Water)
                {
                    if (!volume.Contains(tileX, tileY)) continue;
                    double candidate = volume.SurfaceZ + PlacementHeight;
                    if (!found || candidate > surface)
                    {
                        surface = candidate;
                        found = true;
                    }
                }
                return found;
            }
        }

        internal CellSampler BindCell(MapTerrainCell cell)
        {
            var result = new CellSampler { Cell = cell };
            if (cell == null) return result;
            flattenBuckets.TryGetValue(CellKey(cell.X, cell.Y), out result.Flatteners);
            if (String.IsNullOrWhiteSpace(cell.TileUuid) ||
                !volumes.TryGetValue(cell.TileUuid, out result.Water)) return result;
            // terrain_overworld.lua deliberately omits elevation for lake
            // cells, but adds it for authored water in ordinary POI tiles.
            result.PlacementHeight = CliffHeight(cell);
            if (TerrainType(cell.Flags) != 8)
                result.PlacementHeight += result.ApplyFlattening(0.5, 0.5,
                    Elevation(cell, 0.5, 0.5));
            return result;
        }

        // Mirrors getElevationHeightAt + getCliffHeightAt for an authored
        // asset position. Liquid surface visibility is based on this placement
        // height, not on the rectangular prefab bounds alone.
        internal double TerrainBaseAt(double worldX, double worldY,
            MapTerrainCell fallback)
        {
            int cellX = (int)Math.Floor(worldX / CellSize);
            int cellY = (int)Math.Floor(worldY / CellSize);
            MapTerrainCell cell;
            if (!terrainCells.TryGetValue(CellKey(cellX, cellY), out cell))
            {
                cell = fallback;
                cellX = cell == null ? cellX : cell.X;
                cellY = cell == null ? cellY : cell.Y;
            }
            if (cell == null)
                throw new InvalidDataException(
                    "A liquid placement falls outside the saved terrain grid.");
            double fractionX = Clamp(worldX / CellSize - cellX);
            double fractionY = Clamp(worldY / CellSize - cellY);
            return ApplyFlattening(cell, fractionX, fractionY,
                Elevation(cell, fractionX, fractionY)) + CliffHeight(cell);
        }

        // terrain_overworld.lua applies every authored FLATTEN node before it
        // places water or samples terrain. Without this step a horizontal POI
        // pond cuts through the generated macro slope as a large rectangle.
        internal double ApplyFlattening(MapTerrainCell cell,
            double fractionX, double fractionY, double elevation)
        {
            if (cell == null)
                return elevation;
            List<TerrainWorldFlattenVolume> candidates;
            if (!flattenBuckets.TryGetValue(CellKey(cell.X, cell.Y),
                out candidates)) return elevation;
            return Flatten(cell, candidates, fractionX, fractionY, elevation);
        }

        private static double Flatten(MapTerrainCell cell,
            List<TerrainWorldFlattenVolume> candidates, double fractionX,
            double fractionY, double elevation)
        {
            double worldX = (cell.X + fractionX) * CellSize;
            double worldY = (cell.Y + fractionY) * CellSize;
            double strongest = 0;
            double target = elevation;
            foreach (TerrainWorldFlattenVolume flattener in candidates)
            {
                if (flattener.Radius <= 0) continue;
                double dx = worldX - flattener.CenterX;
                double dy = worldY - flattener.CenterY;
                double normalized = Math.Sqrt(dx * dx + dy * dy) /
                    flattener.Radius;
                if (normalized >= 2.0) continue;
                double blend = SmoothStep(2.0, 1.0, normalized);
                if (blend <= strongest) continue;
                target = flattener.TargetElevation;
                strongest = blend;
            }
            return elevation + (target - elevation) * strongest;
        }

        // getElevationHeightAt gathers authored FLATTEN nodes from the
        // surrounding 3x3 cells and adds a deterministic radius-16 building
        // spot to some otherwise empty cells. Materialize both rules once so
        // the raster compositor, streamed mesh, liquids, and assets share the
        // same height function as the game.
        private void BuildWorldFlatteners(IEnumerable<MapTerrainCell> cells,
            long worldSeed, bool includeSeededFlatteners)
        {
            List<MapTerrainCell> cellList = cells.ToList();
            Dictionary<string, TerrainWorldFlattenVolume> unique =
                new Dictionary<string, TerrainWorldFlattenVolume>(
                    StringComparer.Ordinal);
            HashSet<string> authoredOwnerCells = new HashSet<string>(
                StringComparer.Ordinal);
            foreach (MapTerrainCell cell in cellList)
            {
                List<TerrainFlattenVolume> definitions;
                if (!flatteners.TryGetValue(cell.TileUuid, out definitions))
                    continue;
                foreach (TerrainFlattenVolume definition in definitions)
                {
                    // getNodesForCell returns a node only for the tile-cell
                    // offset containing its authored center.
                    if (definition.CellOffsetX != cell.OffsetX ||
                        definition.CellOffsetY != cell.OffsetY) continue;
                    authoredOwnerCells.Add(CellKey(cell.X, cell.Y));

                    // terrain_overworld.lua rounds node positions before
                    // RotateLocal, so mirror that detail here.
                    double localX = Math.Floor(definition.CenterX + 0.5) /
                        CellSize - cell.OffsetX;
                    double localY = Math.Floor(definition.CenterY + 0.5) /
                        CellSize - cell.OffsetY;
                    double rotatedX, rotatedY;
                    InverseRotate(localX, localY, cell.Rotation,
                        out rotatedX, out rotatedY);
                    double centerGridX = cell.X + rotatedX;
                    double centerGridY = cell.Y + rotatedY;
                    double centerX = centerGridX * CellSize;
                    double centerY = centerGridY * CellSize;
                    string identity = centerX.ToString("R",
                        CultureInfo.InvariantCulture) + ":" +
                        centerY.ToString("R", CultureInfo.InvariantCulture) +
                        ":" + definition.Radius.ToString("R",
                            CultureInfo.InvariantCulture);
                    if (unique.ContainsKey(identity)) continue;
                    double centerElevation = SampleElevation(centerGridX,
                        centerGridY, cell);
                    unique.Add(identity, new TerrainWorldFlattenVolume
                    {
                        CenterX = centerX,
                        CenterY = centerY,
                        Radius = definition.Radius,
                        // Exact quarter-meter snap from getElevationHeightAt.
                        TargetElevation = Math.Floor(centerElevation * 4.0 +
                            0.5) * 0.25,
                        CellX = cell.X,
                        CellY = cell.Y
                    });
                }
            }

            if (includeSeededFlatteners)
            {
                foreach (MapTerrainCell cell in cellList)
                {
                    if (cell.Flags != 0 || HasAuthoredNeighbor(
                        authoredOwnerCells, cell.X, cell.Y) ||
                        ScrapMechanicIntNoise2d(cell.X, cell.Y,
                            unchecked(worldSeed + 358L)) % 7U != 0U) continue;
                    double centerGridX = cell.X + 0.5;
                    double centerGridY = cell.Y + 0.5;
                    double centerElevation = SampleElevation(centerGridX,
                        centerGridY, cell);
                    unique["seeded:" + CellKey(cell.X, cell.Y)] =
                        new TerrainWorldFlattenVolume
                        {
                            CenterX = centerGridX * CellSize,
                            CenterY = centerGridY * CellSize,
                            Radius = 16.0,
                            TargetElevation = Math.Floor(centerElevation * 4.0 +
                                0.5) * 0.25,
                            LocalCellOnly = true,
                            CellX = cell.X,
                            CellY = cell.Y
                        };
                }
            }

            foreach (TerrainWorldFlattenVolume volume in unique.Values)
            {
                worldFlatteners.Add(volume);
                if (volume.LocalCellOnly)
                {
                    AddFlattenBucket(volume.CellX, volume.CellY, volume);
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
                    AddFlattenBucket(x, y, volume);
            }
        }

        private void AddFlattenBucket(int x, int y,
            TerrainWorldFlattenVolume volume)
        {
            string key = CellKey(x, y);
            List<TerrainWorldFlattenVolume> bucket;
            if (!flattenBuckets.TryGetValue(key, out bucket))
            {
                bucket = new List<TerrainWorldFlattenVolume>();
                flattenBuckets.Add(key, bucket);
            }
            bucket.Add(volume);
        }

        private static bool HasAuthoredNeighbor(ISet<string> owners,
            int cellX, int cellY)
        {
            for (int y = cellY - 1; y <= cellY + 1; y++)
            for (int x = cellX - 1; x <= cellX + 1; x++)
                if (owners.Contains(CellKey(x, y))) return true;
            return false;
        }

        // Exact 32-bit mixer used by sm.noise.intNoise2d in the installed
        // 64-bit game executable. Overflow and signed shifts are intentional.
        internal static uint ScrapMechanicIntNoise2d(int x, int y, long seed)
        {
            unchecked
            {
                int value = NoiseHash(y);
                value = NoiseHash(value + x);
                value = NoiseHash(value + (int)seed);
                return (uint)value;
            }
        }

        private static int NoiseHash(int value)
        {
            unchecked
            {
                value = (~value) + (value << 15);
                value ^= value >> 12;
                value += value << 2;
                value ^= value >> 4;
                value *= 2057;
                value ^= value >> 16;
                return value;
            }
        }

        private double SampleElevation(double gridX, double gridY,
            MapTerrainCell fallback)
        {
            int x = (int)Math.Floor(gridX);
            int y = (int)Math.Floor(gridY);
            MapTerrainCell cell;
            if (!terrainCells.TryGetValue(CellKey(x, y), out cell))
                cell = fallback;
            return Elevation(cell, Clamp(gridX - x), Clamp(gridY - y));
        }

        private static List<TerrainWaterVolume> Decode(string path,
            Dictionary<string, object> root,
            out List<TerrainFlattenVolume> decodedFlatteners)
        {
            Dictionary<string, object> entities = Object(root, "entities");
            object[] prefabs = Array(entities, "prefabs");
            List<TerrainWaterVolume> result =
                new List<TerrainWaterVolume>();
            decodedFlatteners = new List<TerrainFlattenVolume>();
            foreach (object raw in prefabs)
            {
                Dictionary<string, object> prefab = raw as
                    Dictionary<string, object>;
                if (prefab == null) continue;
                object pathValue;
                string assetPath = prefab.TryGetValue("path", out pathValue)
                    ? Convert.ToString(pathValue, CultureInfo.InvariantCulture)
                    : String.Empty;
                string normalized = (assetPath ?? String.Empty)
                    .Replace('\\', '/').ToLowerInvariant();
                if (!normalized.EndsWith(WaterPrefabSuffix,
                    StringComparison.Ordinal)) continue;
                Dictionary<string, object> transform = Object(prefab, "transform");
                double[] position = Vector(transform, "position");
                double[] rotation = Vector(transform, "rotation");
                double[] scale = Vector(transform, "scale");
                if (position.Length != 3 || rotation.Length != 3 ||
                    scale.Length != 3)
                    throw new InvalidDataException(
                        "A terrain water volume has an incomplete transform in " + path);
                if (Math.Abs(Math.Abs(rotation[0]) - 90.0) > 0.1)
                    throw new InvalidDataException(
                        "A terrain water volume is not a horizontal surface in " + path);
                double rawSurface = position[2] + Math.Abs(scale[1]) * 0.5;
                double quarter = Math.Round(rawSurface * 4.0) / 4.0;
                // Exact WaterSurfaceGridOffset from terrain_util2.lua. The
                // -0.01 value is a local anti-z-fighting correction, not sea level.
                double surface = Math.Abs(rawSurface - quarter) < 0.01
                    ? quarter - 0.01 : rawSurface;
                result.Add(new TerrainWaterVolume
                {
                    CenterX = position[0],
                    CenterY = position[1],
                    HalfX = Math.Abs(scale[0]) * 0.5,
                    HalfY = Math.Abs(scale[2]) * 0.5,
                    YawRadians = rotation[1] * Math.PI / 180.0,
                    SurfaceZ = surface
                });
            }
            foreach (object raw in Array(entities, "nodes"))
            {
                Dictionary<string, object> node = raw as
                    Dictionary<string, object>;
                if (node == null || !HasTag(node, "FLATTEN")) continue;
                Dictionary<string, object> transform = Object(node, "transform");
                double[] position = Vector(transform, "position");
                double[] scale = Vector(transform, "scale");
                if (position.Length != 3 || scale.Length != 3)
                    throw new InvalidDataException(
                        "A terrain FLATTEN node has an incomplete transform in " + path);
                double radius = Math.Abs(scale[0]) * 0.5;
                if (radius <= 0 || Double.IsNaN(radius) ||
                    Double.IsInfinity(radius))
                    throw new InvalidDataException(
                        "A terrain FLATTEN node has an invalid radius in " + path);
                decodedFlatteners.Add(new TerrainFlattenVolume
                {
                    CenterX = position[0],
                    CenterY = position[1],
                    Radius = radius,
                    CellOffsetX = (int)Math.Floor(position[0] / CellSize),
                    CellOffsetY = (int)Math.Floor(position[1] / CellSize)
                });
            }
            return result;
        }

        private static bool HasTag(Dictionary<string, object> source,
            string wanted)
        {
            foreach (object value in Array(source, "tags"))
                if (String.Equals(Convert.ToString(value,
                    CultureInfo.InvariantCulture), wanted,
                    StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static Dictionary<string, object> Object(
            Dictionary<string, object> source, string key)
        {
            object value;
            Dictionary<string, object> result = source != null &&
                source.TryGetValue(key, out value)
                ? value as Dictionary<string, object> : null;
            return result ?? new Dictionary<string, object>(
                StringComparer.OrdinalIgnoreCase);
        }

        private static object[] Array(Dictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) ||
                value == null) return new object[0];
            object[] array = value as object[];
            if (array != null) return array;
            System.Collections.ArrayList list = value as
                System.Collections.ArrayList;
            return list == null ? new object[0] : list.ToArray();
        }

        private static double[] Vector(Dictionary<string, object> source,
            string key)
        {
            return Array(source, key).Select(value => Convert.ToDouble(
                value, CultureInfo.InvariantCulture)).ToArray();
        }

        private double Elevation(MapTerrainCell cell,
            double fractionX, double fractionY)
        {
            if (elevation != null) return elevation.At(cell, fractionX, fractionY);
            // Individual, unbound tiles do not have their neighbours.
            double south = Mix(cell.SouthWest.Elevation,
                cell.SouthEast.Elevation, fractionX);
            double north = Mix(cell.NorthWest.Elevation,
                cell.NorthEast.Elevation, fractionX);
            return Mix(south, north, fractionY);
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

        private static void Rotate(double x, double y, int rotation,
            out double resultX, out double resultY)
        {
            if (rotation == 1) { resultX = y; resultY = 1 - x; }
            else if (rotation == 2) { resultX = 1 - x; resultY = 1 - y; }
            else if (rotation == 3) { resultX = 1 - y; resultY = x; }
            else { resultX = x; resultY = y; }
        }

        private static void InverseRotate(double x, double y, int rotation,
            out double resultX, out double resultY)
        {
            if (rotation == 1) { resultX = 1 - y; resultY = x; }
            else if (rotation == 2) { resultX = 1 - x; resultY = 1 - y; }
            else if (rotation == 3) { resultX = y; resultY = 1 - x; }
            else { resultX = x; resultY = y; }
        }

        private static double SmoothStep(double edge0, double edge1,
            double value)
        {
            double amount = Clamp((value - edge0) / (edge1 - edge0));
            return amount * amount * (3.0 - 2.0 * amount);
        }

        private static double Clamp(double value)
        {
            return Math.Max(0.0, Math.Min(1.0, value));
        }

        private static string CellKey(int x, int y)
        {
            return x.ToString(CultureInfo.InvariantCulture) + ":" +
                y.ToString(CultureInfo.InvariantCulture);
        }

        private static double Mix(double a, double b, double amount)
        {
            return a + (b - a) * amount;
        }
    }
}
