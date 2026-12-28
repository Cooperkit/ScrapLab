using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ScrapLab.WorldMap
{
    internal sealed class TerrainBasemapBuildResult
    {
        internal MapTerrainBasemap Descriptor;
        internal string Path;
        internal Dictionary<string, string> Files;
    }

    internal sealed class MapBasemapLiquidPlacement
    {
        internal string StableId;
        internal string DefinitionId;
        internal string Kind;
        internal string Color;
        internal double Opacity;
        internal List<int> DepthColors;
        internal List<int> DepthAlphas;
        internal double CenterX;
        internal double CenterY;
        internal double HalfX;
        internal double HalfY;
        internal double RotationRadians;
        internal double SurfaceZ;
        internal string Source;
    }

    // Produces the whole-world presentation raster and range-addressable close
    // profiles once, off the UI thread. The browser starts with the compact
    // raster/relief representation, then interprets compiled surface masks and
    // repeats installed ground textures only for close, visible cells.
    internal static class TerrainBasemapBuilder
    {
        internal const string RendererVersion =
            "HYBRID-TERRAIN-HEIGHT-4";
        internal const double MetersPerPixel = 1.0;
        internal const double OverviewMetersPerPixel = 2.0;
        internal const int TilePixels = 512;
        internal const int CloseHeightResolution = 33;
        internal const int CloseMaterialResolution = 65;
        internal const int CloseRecordBytes =
            CloseHeightResolution * CloseHeightResolution * 4 +
            CloseMaterialResolution * CloseMaterialResolution * 8;
        private const int CellPixels = 64;

        // An earlier worker can be suspended between incrementing the shared
        // counter and publishing it. Only these infrequent notifications need
        // ordering. The row and tile calculations remain independent.
        internal static Action<int, int> OrderedProgress(Action<int, int> report)
        {
            if (report == null) return null;
            object sync = new object();
            int last = 0;
            return (completed, total) =>
            {
                lock (sync)
                {
                    if (completed <= last) return;
                    last = completed;
                    report(completed, total);
                }
            };
        }

        internal static TerrainBasemapBuildResult Build(
            OfflineTerrainLayout layout, OfflineTerrainSurfaceResult surfaces,
            TerrainMaterialCatalog materials, TerrainWaterCatalog waters,
            string fingerprint,
            CancellationToken cancellation, Action<int, int> progress)
        {
            return Build(layout, surfaces, materials, waters,
                Enumerable.Empty<MapBasemapLiquidPlacement>(), fingerprint,
                cancellation, progress);
        }

        internal static TerrainBasemapBuildResult Build(
            OfflineTerrainLayout layout, OfflineTerrainSurfaceResult surfaces,
            TerrainMaterialCatalog materials, TerrainWaterCatalog waters,
            IEnumerable<MapBasemapLiquidPlacement> liquidSource,
            string fingerprint,
            CancellationToken cancellation, Action<int, int> progress)
        {
            if (layout == null || layout.RenderCells == null ||
                layout.SerializedBounds == null || layout.PlayableBounds == null)
                throw new InvalidDataException(
                    "The complete saved Overworld layout is required for its basemap.");
            if (surfaces == null || surfaces.RawProfiles == null ||
                surfaces.RawProfiles.Count == 0)
                throw new InvalidDataException(
                    "No full-resolution compiled terrain surfaces were decoded.");
            if (materials == null || materials.AverageColors.Length != 9)
                throw new InvalidDataException(
                    "The nine-layer terrain palette is unavailable.");
            if (waters == null)
                throw new InvalidDataException(
                    "The installed terrain water-volume catalog is unavailable.");

            MapCellBounds bounds = layout.SerializedBounds;
            int columns = checked(bounds.XMax - bounds.XMin + 1);
            int rows = checked(bounds.YMax - bounds.YMin + 1);
            if (columns <= 0 || rows <= 0 || columns > 256 || rows > 256 ||
                layout.RenderCells.Count != checked(columns * rows))
                throw new InvalidDataException(
                    "The padded Overworld terrain footprint is incomplete or unsafe.");
            int width = checked(columns * CellPixels);
            int height = checked(rows * CellPixels);
            int overviewWidth = checked(width / 2);
            int overviewHeight = checked(height / 2);
            int tileColumns = (width + TilePixels - 1) / TilePixels;
            int tileRows = (height + TilePixels - 1) / TilePixels;
            string path = CachePath(fingerprint);
            string route = Route(fingerprint);
            float[] shadeHeights = new float[checked(width * height)];
            MapTerrainCell[,] cells = IndexCells(layout.RenderCells,
                bounds, columns, rows);
            var elevation = TerrainElevation.For(layout.RenderCells);
            List<MapBasemapLiquidPlacement> liquids = ValidateLiquids(
                liquidSource);
            Dictionary<string, List<MapBasemapLiquidPlacement>> liquidBuckets =
                BuildLiquidBuckets(liquids, bounds);
            var raster = BindRasterCells(cells, columns, rows,
                surfaces, waters, liquidBuckets);

            int processors = Environment.ProcessorCount;
            // Keep the existing ceiling on small machines and use up to
            // half the logical processors on larger hosts during a cold build.
            int workerCount = Math.Max(1, Math.Min(processors - 1,
                Math.Min(8, Math.Max(4, processors / 2))));
            ParallelOptions parallel = new ParallelOptions
            {
                CancellationToken = cancellation,
                MaxDegreeOfParallelism = workerCount
            };
            progress = OrderedProgress(progress);
            int completedShadeRows = 0;
            Parallel.For(0, height, parallel, delegate(int py)
            {
                int cellRow = py / CellPixels;
                int localPixelY = py % CellPixels;
                int cellY = bounds.YMax - cellRow;
                double fy = 1.0 - (localPixelY + 0.5) / CellPixels;
                int cy = cellY - bounds.YMin;
                for (int px = 0; px < width; px++)
                {
                    int cellX = bounds.XMin + px / CellPixels;
                    double fx = (px % CellPixels + 0.5) / CellPixels;
                    var sample = raster[cellX - bounds.XMin, cy];
                    MapTerrainCell cell = sample.Cell;
                    RawTerrainSurfaceProfile profile = sample.Profile;
                    double rx, ry;
                    Rotate(fx, fy, cell.Rotation, out rx, out ry);
                    double detailHeight = Bilinear(
                        profile.Heights, 33, rx, ry);
                    int target = py * width + px;
                    // Lighting, placement, and water use the same terrain surface.
                    double shadeElevation = elevation.At(cell, fx, fy);
                    shadeHeights[target] = (float)(sample.Water.ApplyFlattening(
                        fx, fy, shadeElevation) + sample.Cliff + detailHeight);
                }
                int completed = Interlocked.Increment(ref completedShadeRows);
                if (progress != null && (completed % 64 == 0 ||
                    completed == height))
                    progress(completed, height + tileColumns * tileRows);
            });

            int[] palette = materials.AverageColors;
            int tileCount = tileColumns * tileRows;
            MapTerrainBasemapTile[] builtTiles =
                new MapTerrainBasemapTile[tileCount];
            string[] builtPaths = new string[tileCount];
            Dictionary<string, string> files = new Dictionary<string, string>(
                StringComparer.Ordinal);
            // Reuse each completed bitmap before it is disposed. This avoids
            // opening and decoding the same image from disk a second
            // time. Repainting an existing cached map still uses the file path.
            ComposeOverview(path, overviewWidth, overviewHeight, delegate(Graphics overview)
            {
                int completedTiles = 0;
                Parallel.For(0, tileCount, parallel, delegate(int tileIndex)
                {
                    int tileRow = tileIndex / tileColumns;
                    int tileColumn = tileIndex % tileColumns;
                    int tileWidth = Math.Min(TilePixels,
                        width - tileColumn * TilePixels);
                    int tileHeight = Math.Min(TilePixels,
                        height - tileRow * TilePixels);
                    byte[] pixels = new byte[checked(tileWidth * tileHeight * 3)];
                    for (int localY = 0; localY < tileHeight; localY++)
                    {
                        int py = tileRow * TilePixels + localY;
                        int cellRow = py / CellPixels;
                        int localPixelY = py % CellPixels;
                        int cellY = bounds.YMax - cellRow;
                        double fy = 1.0 - (localPixelY + 0.5) / CellPixels;
                        for (int localX = 0; localX < tileWidth; localX++)
                        {
                            int px = tileColumn * TilePixels + localX;
                            int cellX = bounds.XMin + px / CellPixels;
                            double fx = (px % CellPixels + 0.5) / CellPixels;
                            var sample = raster[cellX - bounds.XMin, cellY - bounds.YMin];
                            MapTerrainCell cell = sample.Cell;
                            RawTerrainSurfaceProfile profile = sample.Profile;
                            double rx, ry;
                            Rotate(fx, fy, cell.Rotation, out rx, out ry);
                            double red, green, blue;
                            RasterColor(profile.MaterialWeights, rx, ry, palette,
                                out red, out green, out blue);
                            double lighting = Hillshade(
                                shadeHeights, px, py, width, height);
                            red *= lighting; green *= lighting; blue *= lighting;
                            if (sample.Water.HasWater || sample.Liquids != null)
                            {
                                double waterLevel;
                                bool wet = sample.Water.TryGetSurface(fx, fy, out waterLevel);
                                if (wet || sample.Liquids != null)
                                {
                                    double exactHeight = sample.Cliff +
                                        sample.Water.ApplyFlattening(fx, fy, elevation.At(cell, fx, fy)) +
                                        Bilinear(profile.Heights, 33, rx, ry);
                                    if (wet && waterLevel > exactHeight)
                                        ApplyWaterDepth(waterLevel - exactHeight,
                                            ref red, ref green, ref blue);
                                    if (sample.Liquids != null)
                                        ApplyTerrainLiquids(sample.Liquids,
                                            bounds.XMin * WorldMapContract.CellSize + px + 0.5,
                                            (bounds.YMax + 1) * WorldMapContract.CellSize - py - 0.5,
                                            exactHeight, ref red, ref green, ref blue);
                                }
                            }
                            int target = (localY * tileWidth + localX) * 3;
                            pixels[target] = Byte(blue);
                            pixels[target + 1] = Byte(green);
                            pixels[target + 2] = Byte(red);
                        }
                    }
                    string tileRoute = TileRoute(fingerprint, tileColumn, tileRow);
                    string tilePath = TileCachePath(fingerprint, tileColumn, tileRow);
                    SavePngAtomic(tilePath, pixels, tileWidth, tileHeight,
                        overview, tileColumn, tileRow);
                    builtPaths[tileIndex] = tilePath;
                    builtTiles[tileIndex] = new MapTerrainBasemapTile
                    {
                        Column = tileColumn,
                        Row = tileRow,
                        Width = tileWidth,
                        Height = tileHeight,
                        Route = tileRoute,
                        Sha256 = WorldMapUtilities.Sha256(File.ReadAllBytes(tilePath))
                    };
                    int completed = Interlocked.Increment(ref completedTiles);
                    if (progress != null)
                        progress(height + completed,
                            height + tileColumns * tileRows);
                });
            });
            List<MapTerrainBasemapTile> tiles =
                new List<MapTerrainBasemapTile>(tileCount);
            for (int tileIndex = 0; tileIndex < tileCount; tileIndex++)
            {
                MapTerrainBasemapTile tile = builtTiles[tileIndex];
                if (tile == null || String.IsNullOrWhiteSpace(
                    builtPaths[tileIndex]))
                    throw new InvalidDataException(
                        "A parallel basemap tile did not complete safely.");
                tiles.Add(tile);
                files[tile.Route] = builtPaths[tileIndex];
            }

            MapTerrainClosePack closeTerrain = BuildCloseTerrainPack(
                surfaces.RawProfiles, fingerprint, cancellation);
            files[closeTerrain.Route] = CloseCachePath(fingerprint);

            files[route] = path;
            string hash = WorldMapUtilities.Sha256(File.ReadAllBytes(path));
            return new TerrainBasemapBuildResult
            {
                Path = path,
                Descriptor = new MapTerrainBasemap
                {
                    Route = route,
                    Sha256 = hash,
                    Width = overviewWidth,
                    Height = overviewHeight,
                    MetersPerPixel = OverviewMetersPerPixel,
                    WorldMinX = bounds.XMin * WorldMapContract.CellSize,
                    WorldMaxX = (bounds.XMax + 1) * WorldMapContract.CellSize,
                    WorldMinY = bounds.YMin * WorldMapContract.CellSize,
                    WorldMaxY = (bounds.YMax + 1) * WorldMapContract.CellSize,
                    PaletteSource = materials.PaletteSource,
                    WaterFidelity = "INSTALLED WATER VOLUMES · ELEVATION-CLIPPED CHEMICAL/OIL · AUTHORED FLATTEN NODES · GAME HEIGHTS",
                    BakedLiquidKinds = liquids.Select(value =>
                        value.Kind.ToUpperInvariant()).Distinct(
                            StringComparer.Ordinal).OrderBy(value => value,
                                StringComparer.Ordinal).ToList(),
                    BakedLiquidPlacementCount = liquids.Count,
                    BakedChemicalPlacementCount = liquids.Count(value =>
                        String.Equals(value.Kind, "CHEMICAL",
                            StringComparison.OrdinalIgnoreCase)),
                    BakedOilPlacementCount = liquids.Count(value =>
                        String.Equals(value.Kind, "OIL",
                            StringComparison.OrdinalIgnoreCase)),
                    RendererVersion = RendererVersion,
                    DetailMetersPerPixel = MetersPerPixel,
                    DetailWidth = width,
                    DetailHeight = height,
                    TilePixels = TilePixels,
                    TileColumns = tileColumns,
                    TileRows = tileRows,
                    Tiles = tiles,
                    CloseTerrain = closeTerrain,
                    FlattenVolumes = waters.DescribeFlatteners()
                },
                Files = files
            };
        }

        private static List<MapBasemapLiquidPlacement> ValidateLiquids(
            IEnumerable<MapBasemapLiquidPlacement> source)
        {
            List<MapBasemapLiquidPlacement> result = (source ??
                Enumerable.Empty<MapBasemapLiquidPlacement>()).Where(value =>
                    value != null && (String.Equals(value.Kind, "CHEMICAL",
                        StringComparison.OrdinalIgnoreCase) || String.Equals(
                            value.Kind, "OIL",
                            StringComparison.OrdinalIgnoreCase))).OrderBy(
                                value => value.StableId,
                                StringComparer.Ordinal).ToList();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (MapBasemapLiquidPlacement value in result)
            {
                if (String.IsNullOrWhiteSpace(value.StableId) ||
                    !ids.Add(value.StableId) ||
                    !WorldMapUtilities.IsFinite(value.CenterX) ||
                    !WorldMapUtilities.IsFinite(value.CenterY) ||
                    !WorldMapUtilities.IsFinite(value.HalfX) ||
                    !WorldMapUtilities.IsFinite(value.HalfY) ||
                    !WorldMapUtilities.IsFinite(value.RotationRadians) ||
                    !WorldMapUtilities.IsFinite(value.SurfaceZ) ||
                    value.HalfX <= 0 || value.HalfY <= 0 ||
                    (value.DepthColors != null && value.DepthColors.Count > 0 &&
                     (value.DepthAlphas == null ||
                      value.DepthAlphas.Count != value.DepthColors.Count)))
                    throw new InvalidDataException(
                        "A Chemical/Oil volume has an incomplete or duplicate terrain transform.");
            }
            return result;
        }

        private static Dictionary<string, List<MapBasemapLiquidPlacement>>
            BuildLiquidBuckets(IEnumerable<MapBasemapLiquidPlacement> source,
                MapCellBounds bounds)
        {
            Dictionary<string, List<MapBasemapLiquidPlacement>> result =
                new Dictionary<string, List<MapBasemapLiquidPlacement>>(
                    StringComparer.Ordinal);
            foreach (MapBasemapLiquidPlacement value in source)
            {
                double cosine = Math.Cos(value.RotationRadians);
                double sine = Math.Sin(value.RotationRadians);
                double extentX = Math.Abs(cosine) * value.HalfX +
                    Math.Abs(sine) * value.HalfY;
                double extentY = Math.Abs(sine) * value.HalfX +
                    Math.Abs(cosine) * value.HalfY;
                int minimumX = Math.Max(bounds.XMin, (int)Math.Floor(
                    (value.CenterX - extentX) / WorldMapContract.CellSize));
                int maximumX = Math.Min(bounds.XMax, (int)Math.Floor(
                    (value.CenterX + extentX) / WorldMapContract.CellSize));
                int minimumY = Math.Max(bounds.YMin, (int)Math.Floor(
                    (value.CenterY - extentY) / WorldMapContract.CellSize));
                int maximumY = Math.Min(bounds.YMax, (int)Math.Floor(
                    (value.CenterY + extentY) / WorldMapContract.CellSize));
                for (int y = minimumY; y <= maximumY; y++)
                for (int x = minimumX; x <= maximumX; x++)
                {
                    string key = CellKey(x, y);
                    List<MapBasemapLiquidPlacement> values;
                    if (!result.TryGetValue(key, out values))
                    {
                        values = new List<MapBasemapLiquidPlacement>();
                        result.Add(key, values);
                    }
                    values.Add(value);
                }
            }
            return result;
        }

        private static void ApplyTerrainLiquids(
            IEnumerable<MapBasemapLiquidPlacement> candidates,
            double worldX, double worldY, double terrainHeight,
            ref double red, ref double green, ref double blue)
        {
            MapBasemapLiquidPlacement selected = null;
            double selectedDepth = 0, selectedCoverage = 0;
            foreach (MapBasemapLiquidPlacement value in candidates)
            {
                double dx = worldX - value.CenterX;
                double dy = worldY - value.CenterY;
                double cosine = Math.Cos(value.RotationRadians);
                double sine = Math.Sin(value.RotationRadians);
                double localX = cosine * dx + sine * dy;
                double localY = -sine * dx + cosine * dy;
                double edgeDistance = Math.Min(value.HalfX -
                    Math.Abs(localX), value.HalfY - Math.Abs(localY));
                if (edgeDistance < -0.15) continue;
                double depth = value.SurfaceZ - terrainHeight;
                if (depth <= -0.05) continue;
                // At one metre per pixel, a narrow sub-pixel footprint feather
                // removes aliasing without exposing the authored rectangular
                // volume. The terrain-depth edge supplies the recognizable
                // irregular Chemical/Oil shoreline seen by the game shader.
                double coverage = SmoothStep(-0.15, 0.65, edgeDistance) *
                    SmoothStep(-0.05, 0.45, depth);
                if (coverage <= 0.001) continue;
                if (selected == null || value.SurfaceZ > selected.SurfaceZ ||
                    (Math.Abs(value.SurfaceZ - selected.SurfaceZ) < .0001 &&
                        coverage > selectedCoverage))
                {
                    selected = value;
                    selectedDepth = Math.Max(0, depth);
                    selectedCoverage = coverage;
                }
            }
            if (selected == null) return;
            Color color = SampleLiquidDepth(selected, selectedDepth);
            double blend = color.A / 255.0 * selectedCoverage;
            red = Mix(red, color.R, blend);
            green = Mix(green, color.G, blend);
            blue = Mix(blue, color.B, blend);
        }

        private static Color SampleLiquidDepth(
            MapBasemapLiquidPlacement placement, double depth)
        {
            IList<int> colors = placement.DepthColors;
            IList<int> alphas = placement.DepthAlphas;
            if (colors == null || alphas == null || colors.Count < 2 ||
                colors.Count != alphas.Count)
                return ParseLiquidColor(placement);

            // The installed 256-row Water lookup spans the visible shallow-to-
            // deep range. Four metres covers the measured Chemical basins in
            // the selected Overworld (target maximum 3.738 m) without forcing
            // a location-specific exception. Deeper terrain clamps naturally
            // to the installed final row, as the runtime sampler does.
            double sample = Clamp(depth / 4.0) * (colors.Count - 1);
            int first = (int)Math.Floor(sample);
            int second = Math.Min(colors.Count - 1, first + 1);
            double amount = sample - first;
            int a = colors[first], b = colors[second];
            int red = Byte(Mix((a >> 16) & 255, (b >> 16) & 255, amount));
            int green = Byte(Mix((a >> 8) & 255, (b >> 8) & 255, amount));
            int blue = Byte(Mix(a & 255, b & 255, amount));
            int alpha = Byte(Mix(alphas[first], alphas[second], amount));
            return Color.FromArgb(alpha, red, green, blue);
        }

        private static string CellKey(int x, int y)
        {
            return x.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                ":" + y.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
        }

        internal static void ApplyLiquidOverlays(
            TerrainBasemapBuildResult basemap,
            IEnumerable<MapBasemapLiquidPlacement> source,
            CancellationToken cancellation)
        {
            if (basemap == null || basemap.Descriptor == null ||
                basemap.Files == null)
                throw new ArgumentNullException("basemap");
            MapTerrainBasemap descriptor = basemap.Descriptor;
            List<MapBasemapLiquidPlacement> placements = (source ??
                Enumerable.Empty<MapBasemapLiquidPlacement>())
                .Where(value => value != null &&
                    (String.Equals(value.Kind, "CHEMICAL",
                        StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(value.Kind, "OIL",
                        StringComparison.OrdinalIgnoreCase)))
                .OrderBy(value => value.StableId,
                    StringComparer.Ordinal).ToList();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (MapBasemapLiquidPlacement placement in placements)
            {
                cancellation.ThrowIfCancellationRequested();
                if (String.IsNullOrWhiteSpace(placement.StableId) ||
                    !ids.Add(placement.StableId))
                    throw new InvalidDataException(
                        "A Chemical/Oil basemap placement has a missing or duplicate stable ID.");
                if (!WorldMapUtilities.IsFinite(placement.CenterX) ||
                    !WorldMapUtilities.IsFinite(placement.CenterY) ||
                    !WorldMapUtilities.IsFinite(placement.HalfX) ||
                    !WorldMapUtilities.IsFinite(placement.HalfY) ||
                    !WorldMapUtilities.IsFinite(placement.RotationRadians) ||
                    placement.HalfX <= 0 || placement.HalfY <= 0)
                    throw new InvalidDataException(
                        "A Chemical/Oil basemap placement has an unsafe transform.");
            }

            Dictionary<string, List<MapBasemapLiquidPlacement>> byTile =
                new Dictionary<string, List<MapBasemapLiquidPlacement>>(
                    StringComparer.Ordinal);
            HashSet<string> mapped = new HashSet<string>(
                StringComparer.Ordinal);
            foreach (MapBasemapLiquidPlacement placement in placements)
            {
                double cosine = Math.Cos(placement.RotationRadians);
                double sine = Math.Sin(placement.RotationRadians);
                double extentX = Math.Abs(cosine) * placement.HalfX +
                    Math.Abs(sine) * placement.HalfY;
                double extentY = Math.Abs(sine) * placement.HalfX +
                    Math.Abs(cosine) * placement.HalfY;
                double minimumPixelX = (placement.CenterX - extentX -
                    descriptor.WorldMinX) / descriptor.DetailMetersPerPixel;
                double maximumPixelX = (placement.CenterX + extentX -
                    descriptor.WorldMinX) / descriptor.DetailMetersPerPixel;
                double minimumPixelY = (descriptor.WorldMaxY -
                    (placement.CenterY + extentY)) /
                    descriptor.DetailMetersPerPixel;
                double maximumPixelY = (descriptor.WorldMaxY -
                    (placement.CenterY - extentY)) /
                    descriptor.DetailMetersPerPixel;
                if (maximumPixelX < 0 || maximumPixelY < 0 ||
                    minimumPixelX >= descriptor.DetailWidth ||
                    minimumPixelY >= descriptor.DetailHeight) continue;
                int minimumColumn = Math.Max(0, Math.Min(
                    descriptor.TileColumns - 1,
                    (int)Math.Floor(Math.Max(0, minimumPixelX) /
                        descriptor.TilePixels)));
                int maximumColumn = Math.Max(0, Math.Min(
                    descriptor.TileColumns - 1,
                    (int)Math.Floor(Math.Min(descriptor.DetailWidth - .000001,
                        maximumPixelX) / descriptor.TilePixels)));
                int minimumRow = Math.Max(0, Math.Min(
                    descriptor.TileRows - 1,
                    (int)Math.Floor(Math.Max(0, minimumPixelY) /
                        descriptor.TilePixels)));
                int maximumRow = Math.Max(0, Math.Min(
                    descriptor.TileRows - 1,
                    (int)Math.Floor(Math.Min(descriptor.DetailHeight - .000001,
                        maximumPixelY) / descriptor.TilePixels)));
                for (int row = minimumRow; row <= maximumRow; row++)
                for (int column = minimumColumn; column <= maximumColumn; column++)
                {
                    string key = column.ToString() + ":" + row.ToString();
                    List<MapBasemapLiquidPlacement> values;
                    if (!byTile.TryGetValue(key, out values))
                    {
                        values = new List<MapBasemapLiquidPlacement>();
                        byTile[key] = values;
                    }
                    values.Add(placement);
                    mapped.Add(placement.StableId);
                }
            }
            if (mapped.Count != placements.Count)
                throw new InvalidDataException(
                    "One or more resolved Chemical/Oil placements fall outside the saved basemap bounds.");

            Dictionary<string, MapTerrainBasemapTile> tileIndex =
                descriptor.Tiles.ToDictionary(value =>
                    value.Column.ToString() + ":" + value.Row.ToString(),
                    StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<MapBasemapLiquidPlacement>> group
                in byTile.OrderBy(value => value.Key, StringComparer.Ordinal))
            {
                cancellation.ThrowIfCancellationRequested();
                MapTerrainBasemapTile tile;
                string tilePath;
                if (!tileIndex.TryGetValue(group.Key, out tile) ||
                    !basemap.Files.TryGetValue(tile.Route, out tilePath) ||
                    !File.Exists(tilePath))
                    throw new InvalidDataException(
                        "A Chemical/Oil overlay references a missing basemap tile.");
                Bitmap bitmap;
                using (Image sourceImage = Image.FromFile(tilePath))
                {
                    if (sourceImage.Width != tile.Width ||
                        sourceImage.Height != tile.Height)
                        throw new InvalidDataException(
                            "A Chemical/Oil overlay tile has unexpected dimensions.");
                    bitmap = new Bitmap(tile.Width, tile.Height,
                        PixelFormat.Format24bppRgb);
                    using (Graphics copy = Graphics.FromImage(bitmap))
                    {
                        copy.CompositingMode = CompositingMode.SourceCopy;
                        copy.DrawImageUnscaled(sourceImage, 0, 0);
                    }
                }
                using (bitmap)
                {
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.CompositingMode = CompositingMode.SourceOver;
                        graphics.CompositingQuality =
                            CompositingQuality.HighQuality;
                        graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        foreach (MapBasemapLiquidPlacement placement in
                            group.Value.OrderBy(value => value.StableId,
                                StringComparer.Ordinal))
                            DrawLiquid(graphics, descriptor, tile, placement);
                    }
                    SaveBitmapAtomic(tilePath, bitmap);
                }
                tile.Sha256 = WorldMapUtilities.Sha256(
                    File.ReadAllBytes(tilePath));
            }

            descriptor.BakedLiquidKinds = placements.Select(value =>
                value.Kind.ToUpperInvariant()).Distinct(
                    StringComparer.Ordinal).OrderBy(value => value,
                        StringComparer.Ordinal).ToList();
            descriptor.BakedLiquidPlacementCount = placements.Count;
            descriptor.BakedChemicalPlacementCount = placements.Count(value =>
                String.Equals(value.Kind, "CHEMICAL",
                    StringComparison.OrdinalIgnoreCase));
            descriptor.BakedOilPlacementCount = placements.Count(value =>
                String.Equals(value.Kind, "OIL",
                    StringComparison.OrdinalIgnoreCase));
            descriptor.WaterFidelity =
                "INSTALLED WATER VOLUMES · CHEMICAL/OIL BASEMAP SURFACES · " +
                "AUTHORED FLATTEN NODES · GAME HEIGHTS";
            SaveOverviewAtomic(basemap.Path, descriptor.Tiles,
                basemap.Files, descriptor.Width, descriptor.Height);
            descriptor.Sha256 = WorldMapUtilities.Sha256(
                File.ReadAllBytes(basemap.Path));
        }

        private static void DrawLiquid(Graphics graphics,
            MapTerrainBasemap descriptor, MapTerrainBasemapTile tile,
            MapBasemapLiquidPlacement placement)
        {
            double cosine = Math.Cos(placement.RotationRadians);
            double sine = Math.Sin(placement.RotationRadians);
            double ux = cosine * placement.HalfX;
            double uy = sine * placement.HalfX;
            double vx = -sine * placement.HalfY;
            double vy = cosine * placement.HalfY;
            double[] x =
            {
                placement.CenterX - ux - vx,
                placement.CenterX + ux - vx,
                placement.CenterX + ux + vx,
                placement.CenterX - ux + vx
            };
            double[] y =
            {
                placement.CenterY - uy - vy,
                placement.CenterY + uy - vy,
                placement.CenterY + uy + vy,
                placement.CenterY - uy + vy
            };
            PointF[] points = new PointF[4];
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = new PointF(
                    (float)((x[index] - descriptor.WorldMinX) /
                        descriptor.DetailMetersPerPixel -
                        tile.Column * descriptor.TilePixels),
                    (float)((descriptor.WorldMaxY - y[index]) /
                        descriptor.DetailMetersPerPixel -
                        tile.Row * descriptor.TilePixels));
            }
            Color color = ParseLiquidColor(placement);
            using (SolidBrush brush = new SolidBrush(color))
                graphics.FillPolygon(brush, points, FillMode.Winding);
        }

        private static Color ParseLiquidColor(
            MapBasemapLiquidPlacement placement)
        {
            string value = (placement.Color ?? String.Empty).Trim()
                .TrimStart('#');
            int red, green, blue;
            if (value.Length != 6 || !Int32.TryParse(value.Substring(0, 2),
                    System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out red) || !Int32.TryParse(value.Substring(2, 2),
                    System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out green) || !Int32.TryParse(value.Substring(4, 2),
                    System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out blue))
            {
                bool oil = String.Equals(placement.Kind, "OIL",
                    StringComparison.OrdinalIgnoreCase);
                red = oil ? 9 : 238;
                green = oil ? 8 : 20;
                blue = oil ? 14 : 138;
            }
            double fallback = String.Equals(placement.Kind, "OIL",
                StringComparison.OrdinalIgnoreCase) ? .98 : .78;
            double opacity = placement.Opacity > 0 ?
                placement.Opacity : fallback;
            opacity = Math.Max(.18, Math.Min(1, opacity));
            return Color.FromArgb(Byte(opacity * 255), red, green, blue);
        }

        private static MapTerrainClosePack BuildCloseTerrainPack(
            IDictionary<string, RawTerrainSurfaceProfile> source,
            string fingerprint, CancellationToken cancellation)
        {
            if (source == null || source.Count == 0)
                throw new InvalidDataException(
                    "Close terrain requires the decoded compiled profiles.");
            List<KeyValuePair<string, RawTerrainSurfaceProfile>> profiles =
                source.OrderBy(value => value.Key,
                    StringComparer.OrdinalIgnoreCase).ToList();
            string path = CloseCachePath(fingerprint);
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temporary = path + "." + Guid.NewGuid().ToString("N") +
                ".tmp";
            List<MapTerrainCloseProfile> index =
                new List<MapTerrainCloseProfile>(profiles.Count);
            try
            {
                using (FileStream stream = new FileStream(temporary,
                    FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    1024 * 1024, FileOptions.SequentialScan))
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    foreach (KeyValuePair<string, RawTerrainSurfaceProfile> pair
                        in profiles)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        RawTerrainSurfaceProfile profile = pair.Value;
                        if (profile == null || profile.Heights == null ||
                            profile.Heights.Length != CloseHeightResolution *
                                CloseHeightResolution ||
                            profile.MaterialWeights == null ||
                            profile.MaterialWeights.Length !=
                                CloseMaterialResolution *
                                CloseMaterialResolution * 8)
                            throw new InvalidDataException(
                                "A close terrain profile has invalid dimensions: " +
                                pair.Key);
                        long offset = stream.Position;
                        foreach (float height in profile.Heights)
                        {
                            if (Single.IsNaN(height) ||
                                Single.IsInfinity(height))
                                throw new InvalidDataException(
                                    "A close terrain height is not finite.");
                            writer.Write(height);
                        }
                        writer.Write(profile.MaterialWeights);
                        int length = checked((int)(stream.Position - offset));
                        if (length != CloseRecordBytes)
                            throw new InvalidDataException(
                                "A close terrain record has an invalid size.");
                        index.Add(new MapTerrainCloseProfile
                        {
                            Id = pair.Key,
                            ByteOffset = offset,
                            ByteLength = length
                        });
                    }
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            FileInfo file = new FileInfo(path);
            return new MapTerrainClosePack
            {
                Route = CloseRoute(fingerprint),
                Sha256 = WorldMapUtilities.Sha256(File.ReadAllBytes(path)),
                ByteLength = file.Length,
                HeightResolution = CloseHeightResolution,
                MaterialResolution = CloseMaterialResolution,
                RecordBytes = CloseRecordBytes,
                Profiles = index
            };
        }

        // Validation visits these files for both the initial manifest and
        // the final scene. Hash the actual bytes on both passes. Keep a single
        // read handle through image validation to avoid reopening a changed
        // file and large temporary arrays for the overview and close pack.
        private static bool MatchesMapFile(string path, string expected,
            int width, int height)
        {
            using (FileStream input = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan))
            using (System.Security.Cryptography.SHA256 sha =
                System.Security.Cryptography.SHA256.Create())
            {
                string actual = WorldMapUtilities.ToHex(sha.ComputeHash(input));
                if (!String.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (width == 0) return true;
                input.Position = 0;
                using (Image image = Image.FromStream(input, false, true))
                    return image.Width == width && image.Height == height;
            }
        }

        internal static bool Validate(string fingerprint,
            MapTerrainBasemap descriptor, out string path)
        {
            path = CachePath(fingerprint);
            try
            {
                if (descriptor == null || descriptor.Route != Route(fingerprint) ||
                    descriptor.Width <= 0 || descriptor.Height <= 0 ||
                    descriptor.Width > 8192 || descriptor.Height > 8192 ||
                    Math.Abs(descriptor.MetersPerPixel -
                        OverviewMetersPerPixel) > 0.0001 ||
                    Math.Abs((descriptor.WorldMaxX - descriptor.WorldMinX) /
                        descriptor.MetersPerPixel - descriptor.Width) > 0.01 ||
                    Math.Abs((descriptor.WorldMaxY - descriptor.WorldMinY) /
                        descriptor.MetersPerPixel - descriptor.Height) > 0.01 ||
                    Math.Abs(descriptor.DetailMetersPerPixel -
                        MetersPerPixel) > 0.0001 ||
                    descriptor.DetailWidth != descriptor.Width * 2 ||
                    descriptor.DetailHeight != descriptor.Height * 2 ||
                    descriptor.TilePixels != TilePixels ||
                    descriptor.TileColumns != (descriptor.DetailWidth +
                        TilePixels - 1) / TilePixels ||
                    descriptor.TileRows != (descriptor.DetailHeight +
                        TilePixels - 1) / TilePixels ||
                    descriptor.BakedLiquidKinds == null ||
                    descriptor.BakedLiquidPlacementCount < 0 ||
                    descriptor.BakedChemicalPlacementCount < 0 ||
                    descriptor.BakedOilPlacementCount < 0 ||
                    descriptor.BakedChemicalPlacementCount +
                        descriptor.BakedOilPlacementCount !=
                        descriptor.BakedLiquidPlacementCount ||
                    descriptor.BakedLiquidKinds.Any(value =>
                        !String.Equals(value, "CHEMICAL",
                            StringComparison.Ordinal) &&
                        !String.Equals(value, "OIL",
                            StringComparison.Ordinal)) ||
                    descriptor.FlattenVolumes == null ||
                    descriptor.FlattenVolumes.Count > 100000 ||
                    descriptor.FlattenVolumes.Any(value => value == null ||
                        !WorldMapUtilities.IsFinite(value.CenterX) ||
                        !WorldMapUtilities.IsFinite(value.CenterY) ||
                        !WorldMapUtilities.IsFinite(value.Radius) ||
                        !WorldMapUtilities.IsFinite(value.TargetElevation) ||
                        value.Radius <= 0 || value.Radius > 4096 ||
                        value.LocalCellOnly && (Math.Abs(value.Radius - 16.0) >
                            0.001 || Math.Abs(value.CenterX -
                                (value.CellX + 0.5) * WorldMapContract.CellSize) >
                            0.001 || Math.Abs(value.CenterY -
                                (value.CellY + 0.5) * WorldMapContract.CellSize) >
                            0.001)) ||
                    descriptor.Tiles == null || descriptor.Tiles.Count !=
                        descriptor.TileColumns * descriptor.TileRows ||
                    descriptor.RendererVersion != RendererVersion ||
                    !MatchesMapFile(path, descriptor.Sha256, descriptor.Width,
                        descriptor.Height)) return false;
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (MapTerrainBasemapTile tile in descriptor.Tiles)
                {
                    if (tile == null || tile.Column < 0 || tile.Row < 0 ||
                        tile.Column >= descriptor.TileColumns ||
                        tile.Row >= descriptor.TileRows ||
                        tile.Width != Math.Min(TilePixels,
                            descriptor.DetailWidth - tile.Column * TilePixels) ||
                        tile.Height != Math.Min(TilePixels,
                            descriptor.DetailHeight - tile.Row * TilePixels) ||
                        tile.Route != TileRoute(fingerprint, tile.Column, tile.Row) ||
                        !seen.Add(tile.Route)) return false;
                }
                // Check every descriptor and its unique route before starting
                // any parallel reads. Limit temporary raster memory and disk I/O.
                int failed = 0;
                Parallel.ForEach(descriptor.Tiles, new ParallelOptions {
                    MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount)
                }, (tile, state) =>
                {
                    string tilePath = TileCachePath(fingerprint, tile.Column, tile.Row);
                    if (!MatchesMapFile(tilePath, tile.Sha256, tile.Width, tile.Height))
                    {
                        Interlocked.Exchange(ref failed, 1);
                        state.Stop();
                    }
                });
                if (failed != 0) return false;
                MapTerrainClosePack close = descriptor.CloseTerrain;
                string closePath = CloseCachePath(fingerprint);
                if (close == null || close.Route != CloseRoute(fingerprint) ||
                    close.HeightResolution != CloseHeightResolution ||
                    close.MaterialResolution != CloseMaterialResolution ||
                    close.RecordBytes != CloseRecordBytes ||
                    close.Profiles == null || close.Profiles.Count == 0 ||
                    close.Profiles.Count > 65536 ||
                    close.ByteLength != (long)close.Profiles.Count *
                        CloseRecordBytes || !File.Exists(closePath)) return false;
                FileInfo closeFile = new FileInfo(closePath);
                if (closeFile.Length != close.ByteLength ||
                    !MatchesMapFile(closePath, close.Sha256, 0, 0)) return false;
                long expectedOffset = 0;
                string previousId = null;
                foreach (MapTerrainCloseProfile profile in close.Profiles)
                {
                    if (profile == null ||
                        String.IsNullOrWhiteSpace(profile.Id) ||
                        profile.ByteOffset != expectedOffset ||
                        profile.ByteLength != CloseRecordBytes ||
                        previousId != null && StringComparer.OrdinalIgnoreCase
                            .Compare(previousId, profile.Id) >= 0) return false;
                    previousId = profile.Id;
                    expectedOffset += profile.ByteLength;
                }
                return true;
            }
            catch { return false; }
        }

        internal static Dictionary<string, string> ResolveFiles(
            string fingerprint, MapTerrainBasemap descriptor)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(
                StringComparer.Ordinal);
            if (descriptor == null) return result;
            result[Route(fingerprint)] = CachePath(fingerprint);
            foreach (MapTerrainBasemapTile tile in descriptor.Tiles ??
                new List<MapTerrainBasemapTile>())
                if (tile != null && tile.Route == TileRoute(fingerprint,
                    tile.Column, tile.Row))
                    result[tile.Route] = TileCachePath(fingerprint,
                        tile.Column, tile.Row);
            if (descriptor.CloseTerrain != null &&
                descriptor.CloseTerrain.Route == CloseRoute(fingerprint))
                result[descriptor.CloseTerrain.Route] =
                    CloseCachePath(fingerprint);
            return result;
        }

        internal static string CachePath(string fingerprint)
        {
            return Path.Combine(CacheRoot(), "basemap-" +
                ShortHash(fingerprint) + ".png");
        }

        internal static string Route(string fingerprint)
        {
            return "terrain-derived/basemap-" + ShortHash(fingerprint) + ".png";
        }

        internal static string TileCachePath(string fingerprint, int column,
            int row)
        {
            return Path.Combine(CacheRoot(), "basemap-" + ShortHash(fingerprint) +
                "-" + column.ToString() + "-" + row.ToString() + ".png");
        }

        internal static string TileRoute(string fingerprint, int column, int row)
        {
            return "terrain-derived/basemap-" + ShortHash(fingerprint) + "-" +
                column.ToString() + "-" + row.ToString() + ".png";
        }

        internal static string CloseCachePath(string fingerprint)
        {
            return Path.Combine(CacheRoot(), "terrain-close-" +
                ShortHash(fingerprint) + ".bin");
        }

        internal static string CloseRoute(string fingerprint)
        {
            return "terrain-derived/close-" + ShortHash(fingerprint) + ".bin";
        }

        private static string CacheRoot()
        {
            string root = Environment.GetEnvironmentVariable(
                "SCRAPLAB_WORLDMAP_CACHE");
            return String.IsNullOrWhiteSpace(root)
                ? Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                    "ScrapLab", "WorldMap", "Cache")
                : Path.GetFullPath(root);
        }

        private static string ShortHash(string value)
        {
            string hash = WorldMapUtilities.Sha256(
                System.Text.Encoding.UTF8.GetBytes(value ?? String.Empty));
            return hash.Substring(0, 12);
        }

        private static MapTerrainCell[,] IndexCells(List<MapTerrainCell> source,
            MapCellBounds bounds, int columns, int rows)
        {
            MapTerrainCell[,] result = new MapTerrainCell[columns, rows];
            foreach (MapTerrainCell cell in source)
                result[cell.X - bounds.XMin, cell.Y - bounds.YMin] = cell;
            return result;
        }

        private static double CliffHeight(MapTerrainCell cell)
        {
            return Math.Min(Math.Min(cell.SouthWest.CliffLevel,
                cell.SouthEast.CliffLevel), Math.Min(cell.NorthWest.CliffLevel,
                cell.NorthEast.CliffLevel)) * 8.0;
        }

        private static double Bilinear(float[] values, int resolution,
            double x, double y)
        {
            double gx = Clamp(x) * (resolution - 1);
            double gy = Clamp(y) * (resolution - 1);
            int x0 = (int)Math.Floor(gx), y0 = (int)Math.Floor(gy);
            int x1 = Math.Min(resolution - 1, x0 + 1);
            int y1 = Math.Min(resolution - 1, y0 + 1);
            return Mix(Mix(values[y0 * resolution + x0],
                values[y0 * resolution + x1], gx - x0),
                Mix(values[y1 * resolution + x0],
                values[y1 * resolution + x1], gx - x0), gy - y0);
        }

        private sealed class RasterCell
        {
            internal MapTerrainCell Cell;
            internal RawTerrainSurfaceProfile Profile;
            internal TerrainWaterCatalog.CellSampler Water;
            internal List<MapBasemapLiquidPlacement> Liquids;
            internal double Cliff;
        }

        private static RasterCell[,] BindRasterCells(MapTerrainCell[,] cells,
            int columns, int rows, OfflineTerrainSurfaceResult surfaces,
            TerrainWaterCatalog waters,
            Dictionary<string, List<MapBasemapLiquidPlacement>> liquids)
        {
            var result = new RasterCell[columns, rows];
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                MapTerrainCell cell = cells[x, y];
                var r = new RasterCell { Cell = cell, Water = waters.BindCell(cell),
                    Cliff = CliffHeight(cell) };
                if (!surfaces.RawProfiles.TryGetValue(cell.SurfaceChunkRef, out r.Profile))
                    throw new InvalidDataException("Terrain surface profile " +
                        cell.SurfaceChunkRef + " is unavailable while composing the basemap.");
                liquids.TryGetValue(CellKey(cell.X, cell.Y), out r.Liquids);
                result[x, y] = r;
            }
            return result;
        }

        // Every raster sample is a pixel centre in the 64x64 interior of
        // a 65x65 weight grid, including all four rotations. The four weights
        // are bytes, so integer quarter units reproduce both bilinear mixes
        // and the final normalization exactly without a per-pixel array.
        private static void RasterColor(byte[] weights, double x, double y,
            int[] palette, out double red, out double green, out double blue)
        {
            int start = ((int)(y * CellPixels) * CloseMaterialResolution +
                (int)(x * CellPixels)) * 8;
            const int stride = CloseMaterialResolution * 8;
            int r = 0, g = 0, b = 0, sum = 0;
            for (int layer = 0; layer < 8; layer++)
            {
                int i = start + layer;
                int weight = weights[i] + weights[i + 8] +
                    weights[i + stride] + weights[i + stride + 8];
                if (weight == 0) continue;
                int color = palette[layer];
                r += ((color >> 16) & 255) * weight;
                g += ((color >> 8) & 255) * weight;
                b += (color & 255) * weight;
                sum += weight;
            }
            int rest = Math.Max(0, 4 * 255 - sum), last = palette[8];
            double divisor = sum + rest;
            red = (r + ((last >> 16) & 255) * rest) / divisor;
            green = (g + ((last >> 8) & 255) * rest) / divisor;
            blue = (b + (last & 255) * rest) / divisor;
        }

        private static void Rotate(double x, double y, int rotation,
            out double resultX, out double resultY)
        {
            if (rotation == 1) { resultX = y; resultY = 1 - x; }
            else if (rotation == 2) { resultX = 1 - x; resultY = 1 - y; }
            else if (rotation == 3) { resultX = 1 - y; resultY = x; }
            else { resultX = x; resultY = y; }
        }

        internal static double Hillshade(float[] heights, int x, int y,
            int width, int height)
        {
            // A wider derivative footprint blends first-derivative changes in
            // the per-cell detail MIPs. Exact heights still control geometry
            // and liquid depth; only cartographic lighting is smoothed.
            const int radius = 5;
            int left = Math.Max(0, x - radius);
            int right = Math.Min(width - 1, x + radius);
            int up = Math.Max(0, y - radius);
            int down = Math.Min(height - 1, y + radius);
            double dx = (heights[y * width + right] -
                heights[y * width + left]) / ((right - left) * MetersPerPixel);
            double dy = (heights[up * width + x] -
                heights[down * width + x]) / ((down - up) * MetersPerPixel);
            double nx = -dx, ny = -dy, nz = 1;
            double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            double dot = (nx * -0.48 + ny * 0.52 + nz * 0.70) / length;
            return Math.Max(0.52, Math.Min(1.13, 0.69 + dot * 0.40));
        }

        private static void ApplyWaterDepth(double depth, ref double red,
            ref double green, ref double blue)
        {
            double shore = SmoothStep(0.0, 1.6, depth);
            double shelf = SmoothStep(0.8, 6.0, depth);
            double deep = SmoothStep(5.0, 24.0, depth);
            double shallowRed = Mix(62, 42, shore);
            double shallowGreen = Mix(145, 119, shore);
            double shallowBlue = Mix(157, 151, shore);
            double waterBlend = Mix(0.38, 0.72, shore);
            red = Mix(red, shallowRed, waterBlend);
            green = Mix(green, shallowGreen, waterBlend);
            blue = Mix(blue, shallowBlue, waterBlend);
            red = Mix(red, 23, shelf * 0.72);
            green = Mix(green, 78, shelf * 0.72);
            blue = Mix(blue, 117, shelf * 0.72);
            red = Mix(red, 8, deep * 0.82);
            green = Mix(green, 37, deep * 0.82);
            blue = Mix(blue, 70, deep * 0.82);
        }

        private static double Mix(double a, double b, double t) { return a + (b - a) * t; }
        private static double SmoothStep(double minimum, double maximum,
            double value)
        {
            double t = Clamp((value - minimum) / (maximum - minimum));
            return t * t * (3 - 2 * t);
        }
        private static double Clamp(double value) { return Math.Max(0, Math.Min(1, value)); }
        private static byte Byte(double value) { return (byte)Math.Max(0, Math.Min(255, Math.Round(value))); }

        private static void SaveOverviewAtomic(string path,
            IEnumerable<MapTerrainBasemapTile> tiles,
            IDictionary<string, string> files, int width, int height)
        {
            ComposeOverview(path, width, height, delegate(Graphics graphics)
            {
                foreach (MapTerrainBasemapTile tile in tiles.OrderBy(value =>
                    value.Row).ThenBy(value => value.Column))
                {
                    using (Image image = Image.FromFile(files[tile.Route]))
                        DrawOverviewTile(graphics, image, tile.Column, tile.Row);
                }
            });
        }

        private static void ComposeOverview(string path, int width, int height,
            Action<Graphics> compose)
        {
            using (Bitmap overview = new Bitmap(width, height,
                PixelFormat.Format24bppRgb))
            {
                using (Graphics graphics = Graphics.FromImage(overview))
                {
                    graphics.CompositingMode =
                        System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    graphics.InterpolationMode =
                        System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    graphics.PixelOffsetMode =
                        System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    compose(graphics);
                }
                SaveBitmapAtomic(path, overview);
            }
        }

        private static void DrawOverviewTile(Graphics graphics, Image image,
            int column, int row)
        {
            // The tile rectangles are disjoint. Only the GDI+ target is shared.
            int width = image.Width, height = image.Height;
            lock (graphics)
            {
                graphics.DrawImage(image, new Rectangle(
                    column * TilePixels / 2, row * TilePixels / 2,
                    width / 2, height / 2), 0, 0, width, height, GraphicsUnit.Pixel);
            }
        }

        private static void SavePngAtomic(string path, byte[] pixels,
            int width, int height, Graphics overview, int column, int row)
        {
            using (Bitmap bitmap = new Bitmap(width, height,
                PixelFormat.Format24bppRgb))
            {
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0,
                    width, height), ImageLockMode.WriteOnly,
                    PixelFormat.Format24bppRgb);
                try
                {
                    if (data.Stride != width * 3)
                        throw new InvalidDataException(
                            "The basemap bitmap has an unexpected row stride.");
                    Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                }
                finally { bitmap.UnlockBits(data); }
                SaveBitmapAtomic(path, bitmap);
                DrawOverviewTile(overview, bitmap, column, row);
            }
        }

        private static void SaveBitmapAtomic(string path, Bitmap bitmap)
        {
            if (bitmap == null) throw new ArgumentNullException("bitmap");
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temporary = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                bitmap.Save(temporary, ImageFormat.Png);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
