using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed class CompiledTerrainTileSource
    {
        internal string Uuid;
        internal string Path;
        internal string Category;
        internal int Version;
        internal int Width;
        internal int Height;
        internal int CellHeaderOffset;
        internal int CellHeaderSize;
        internal long Length;
        internal long ModifiedTicks;
    }

    // Short-lived handoff between the preview worker and the save scanner.
    // Only parsed headers are shared. Each reader enumerates its own files
    // and rebuilds its own fingerprint, categories and optional route table.
    internal sealed class TerrainHeaderPass
    {
        private readonly ConcurrentDictionary<string, CompiledTerrainTileSource> headers =
            new ConcurrentDictionary<string, CompiledTerrainTileSource>(StringComparer.OrdinalIgnoreCase);

        internal CompiledTerrainTileSource Read(FileInfo file, string root)
        {
            CompiledTerrainTileSource item;
            if (headers.TryGetValue(file.FullName, out item) &&
                file.Length == item.Length && file.LastWriteTimeUtc.Ticks == item.ModifiedTicks)
                return item;
            item = TerrainTileSurfaceDecoder.ReadHeader(file, root);
            headers[file.FullName] = item;
            return item;
        }
    }

    internal sealed class CompiledTerrainTileCatalog
    {
        internal string Fingerprint;
        internal Dictionary<string, CompiledTerrainTileSource> Sources;
        internal Dictionary<string, string> PreviewRoutes;
    }

    internal sealed class OfflineTerrainSurfaceResult
    {
        internal List<MapTerrainSurfaceProfile> Profiles;
        internal Dictionary<string, RawTerrainSurfaceProfile> RawProfiles;
        internal int MissingProfileCount;
        internal List<string> Warnings;
    }

    internal sealed class RawTerrainSurfaceProfile
    {
        internal string Id;
        internal string TileUuid;
        internal int OffsetX;
        internal int OffsetY;
        internal float[] Heights;
        internal uint[] SurfaceMasks;
        internal byte[] MaterialWeights;
    }

    // Decoder for Scrap Mechanic's compiled TILE container. MIP 0 stores a
    // 33x33 float-height/uint32-surface-mask grid followed by a 65x65
    // eight-channel material grid. The full grids feed the offline basemap and
    // immutable close-terrain range pack; a compact 9x9 profile remains in the
    // browser snapshot for instant interaction and fallback relief.
    internal static class TerrainTileSurfaceDecoder
    {
        private const uint TileMagic = 0x454c4954;
        private const int BaseHeaderLength = 60;
        private const int MinimumCellHeaderLength = 0x48;
        private const int MipHeightColorLength = 33 * 33 * 8;
        private const int MipMaterialLength = 65 * 65 * 8;
        private const int Mip0Length = MipHeightColorLength + MipMaterialLength;

        internal static CompiledTerrainTileCatalog Index(
            string gameRoot, CancellationToken cancellation, TerrainHeaderPass pass = null)
        {
            if (String.IsNullOrWhiteSpace(gameRoot) || !Directory.Exists(gameRoot))
                throw new DirectoryNotFoundException(
                    "Scrap Mechanic is required to reconstruct the saved terrain.");
            Dictionary<string, CompiledTerrainTileSource> sources =
                new Dictionary<string, CompiledTerrainTileSource>(
                    StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> previewRoutes =
                new Dictionary<string, string>(StringComparer.Ordinal);
            StringBuilder signature = new StringBuilder();
            string[] roots =
            {
                Path.Combine(gameRoot, "Survival", "Terrain"),
                Path.Combine(gameRoot, "Data", "Terrain")
            };
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                // FileInfo supplied by directory enumeration already contains
                // the size and write time. Opening each adjacent .tileson or
                // probing a missing .png individually adds thousands of stats.
                var files = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (file.Extension.Equals(".tile", StringComparison.OrdinalIgnoreCase) ||
                        file.Extension.Equals(".tileson", StringComparison.OrdinalIgnoreCase) ||
                        file.Extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
                        files.Add(file.FullName, file);
                }
                var list = files.Values.Where(f => f.Extension.Equals(".tile", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).ToArray();
                var entries = new CompiledTerrainTileSource[list.Length];
                try
                {
                    Parallel.For(0, list.Length, new ParallelOptions {
                        CancellationToken = cancellation,
                        MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2))
                    }, i => entries[i] = pass == null ? ReadHeader(list[i], root) : pass.Read(list[i], root));
                }
                catch (AggregateException failure)
                {
                    cancellation.ThrowIfCancellationRequested();
                    throw failure.Flatten().InnerExceptions[0];
                }
                // Preserve installed source order, duplicate rejection and hash inputs.
                foreach (CompiledTerrainTileSource source in entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path = source.Path;
                    CompiledTerrainTileSource existing;
                    if (sources.TryGetValue(source.Uuid, out existing))
                    {
                        if (!Equivalent(existing, source))
                            throw new InvalidDataException(
                                "Terrain tile " + source.Uuid +
                                " is registered by more than one different compiled file.");
                        continue;
                    }
                    sources.Add(source.Uuid, source);
                    string preview = Path.ChangeExtension(path, ".png");
                    if (files.ContainsKey(preview))
                        previewRoutes["terrain/" + source.Uuid + ".png"] =
                            Path.GetFullPath(preview);
                    signature.Append(source.Uuid).Append('|')
                        .Append(Relative(gameRoot, source.Path)).Append('|')
                        .Append(source.Version).Append('|')
                        .Append(source.Width).Append('x').Append(source.Height).Append('|')
                        .Append(source.Length).Append('|')
                        .Append(source.ModifiedTicks);
                    string definition = Path.ChangeExtension(path, ".tileson");
                    FileInfo definitionInfo;
                    if (files.TryGetValue(definition, out definitionInfo))
                    {
                        signature.Append("|WATERDEF|")
                            .Append(definitionInfo.Length).Append('|')
                            .Append(definitionInfo.LastWriteTimeUtc.Ticks);
                    }
                    signature.Append('\n');
                }
            }
            if (sources.Count == 0)
                throw new InvalidDataException(
                    "No compiled Scrap Mechanic terrain tiles were found.");
            return new CompiledTerrainTileCatalog
            {
                Fingerprint = Hash(signature.ToString()),
                Sources = sources,
                PreviewRoutes = previewRoutes
            };
        }

        internal static OfflineTerrainSurfaceResult Decode(
            CompiledTerrainTileCatalog catalog,
            IEnumerable<MapTerrainCell> terrainCells,
            CancellationToken cancellation,
            Action<int, int> progress)
        {
            if (catalog == null || catalog.Sources == null)
                throw new ArgumentNullException("catalog");
            List<MapTerrainCell> cells = (terrainCells ??
                Enumerable.Empty<MapTerrainCell>()).ToList();
            Dictionary<string, MapTerrainCell> requested =
                new Dictionary<string, MapTerrainCell>(StringComparer.OrdinalIgnoreCase);
            foreach (MapTerrainCell cell in cells)
            {
                if (cell == null || String.IsNullOrWhiteSpace(cell.SurfaceChunkRef))
                    continue;
                if (!requested.ContainsKey(cell.SurfaceChunkRef))
                    requested.Add(cell.SurfaceChunkRef, cell);
            }
            List<MapTerrainSurfaceProfile> profiles =
                new List<MapTerrainSurfaceProfile>(requested.Count);
            Dictionary<string, RawTerrainSurfaceProfile> rawProfiles =
                new Dictionary<string, RawTerrainSurfaceProfile>(
                    StringComparer.OrdinalIgnoreCase);
            List<string> warnings = new List<string>();
            int missing = 0;
            int current = 0;
            foreach (KeyValuePair<string, MapTerrainCell> pair in requested
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
            {
                cancellation.ThrowIfCancellationRequested();
                CompiledTerrainTileSource source;
                try
                {
                    if (!catalog.Sources.TryGetValue(pair.Value.TileUuid, out source))
                        throw new FileNotFoundException(
                            "The compiled tile is not installed.");
                    RawTerrainSurfaceProfile raw = DecodeRawProfile(source,
                        pair.Value.OffsetX, pair.Value.OffsetY, pair.Key);
                    rawProfiles.Add(pair.Key, raw);
                    profiles.Add(ToInteractionProfile(raw));
                }
                catch (Exception error)
                {
                    if (error is OutOfMemoryException) throw;
                    missing++;
                    if (warnings.Count < 12)
                        warnings.Add("Tile " + pair.Value.TileUuid + " offset " +
                            pair.Value.OffsetX.ToString(CultureInfo.InvariantCulture) + "," +
                            pair.Value.OffsetY.ToString(CultureInfo.InvariantCulture) +
                            " could not be decoded: " + error.Message);
                }
                current++;
                if (progress != null) progress(current, requested.Count);
            }
            if (missing > warnings.Count)
                warnings.Add((missing - warnings.Count).ToString(
                    CultureInfo.InvariantCulture) +
                    " additional terrain profile(s) could not be decoded.");
            return new OfflineTerrainSurfaceResult
            {
                Profiles = profiles,
                RawProfiles = rawProfiles,
                MissingProfileCount = missing,
                Warnings = warnings
            };
        }

        internal static MapTerrainSurfaceProfile DecodeProfile(
            CompiledTerrainTileSource source, int offsetX, int offsetY,
            string profileId)
        {
            return ToInteractionProfile(DecodeRawProfile(source, offsetX,
                offsetY, profileId));
        }

        internal static RawTerrainSurfaceProfile DecodeRawProfile(
            CompiledTerrainTileSource source, int offsetX, int offsetY,
            string profileId)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (offsetX < 0 || offsetY < 0 ||
                offsetX >= source.Width || offsetY >= source.Height)
                throw new InvalidDataException(
                    "The saved cell offset is outside the compiled tile.");
            long headerPosition = checked((long)source.CellHeaderOffset +
                (long)(offsetX + offsetY * source.Width) * source.CellHeaderSize);
            byte[] header = ReadRange(source.Path, headerPosition,
                source.CellHeaderSize);
            int mipIndex = ReadInt32(header, 0x00);
            int compressedSize = ReadInt32(header, 0x18);
            int uncompressedSize = ReadInt32(header, 0x30);
            if (mipIndex < 0 || compressedSize <= 0 ||
                uncompressedSize != Mip0Length)
                throw new InvalidDataException(
                    "The compiled tile MIP-0 descriptor is unsupported.");
            if ((long)mipIndex + compressedSize > source.Length)
                throw new InvalidDataException(
                    "The compiled tile MIP-0 payload is truncated.");
            byte[] compressed = ReadRange(source.Path, mipIndex, compressedSize);
            byte[] mip = LuaStorage.DecompressLz4Block(compressed);
            if (mip.Length != uncompressedSize)
                throw new InvalidDataException(
                    "The compiled tile MIP-0 checksum length is invalid.");

            float[] heights = new float[33 * 33];
            uint[] masks = new uint[33 * 33];
            for (int vertex = 0; vertex < heights.Length; vertex++)
            {
                int vertexOffset = vertex * 8;
                float height = ReadSingle(mip, vertexOffset);
                if (Single.IsNaN(height) || Single.IsInfinity(height) ||
                    Math.Abs(height) > 4096)
                    throw new InvalidDataException(
                        "The compiled tile contains an invalid height sample.");
                heights[vertex] = height;
                masks[vertex] = ReadUInt32(mip, vertexOffset + 4);
            }
            byte[] materials = new byte[MipMaterialLength];
            Buffer.BlockCopy(mip, MipHeightColorLength, materials, 0,
                materials.Length);
            return new RawTerrainSurfaceProfile
            {
                Id = profileId,
                TileUuid = source.Uuid,
                OffsetX = offsetX,
                OffsetY = offsetY,
                Heights = heights,
                SurfaceMasks = masks,
                MaterialWeights = materials
            };
        }

        private static MapTerrainSurfaceProfile ToInteractionProfile(
            RawTerrainSurfaceProfile raw)
        {
            List<double> heights = new List<double>(81);
            List<long> masks = new List<long>(81);
            List<long> weights0 = new List<long>(81);
            List<long> weights1 = new List<long>(81);
            for (int sampleY = 0; sampleY < 9; sampleY++)
            {
                for (int sampleX = 0; sampleX < 9; sampleX++)
                {
                    int vertexX = sampleX * 4;
                    int vertexY = sampleY * 4;
                    int vertex = vertexY * 33 + vertexX;
                    heights.Add(Math.Round(raw.Heights[vertex], 4));
                    masks.Add(raw.SurfaceMasks[vertex]);

                    int materialX = sampleX * 8;
                    int materialY = sampleY * 8;
                    int materialOffset = (materialY * 65 + materialX) * 8;
                    weights0.Add(ReadUInt32(raw.MaterialWeights, materialOffset));
                    weights1.Add(ReadUInt32(raw.MaterialWeights, materialOffset + 4));
                }
            }
            return new MapTerrainSurfaceProfile
            {
                Id = raw.Id,
                TileUuid = raw.TileUuid,
                OffsetX = raw.OffsetX,
                OffsetY = raw.OffsetY,
                Resolution = 9,
                DetailHeights = heights,
                SurfaceMasks = masks,
                Colors = new List<int>(),
                MaterialWeights0 = weights0,
                MaterialWeights1 = weights1
            };
        }

        internal static CompiledTerrainTileCatalog InteriorCatalog(string gameRoot,
            CompiledTerrainTileCatalog terrain, CancellationToken cancel)
        {
            var result = new CompiledTerrainTileCatalog
            {
                Sources = new Dictionary<string, CompiledTerrainTileSource>(
                    terrain.Sources, StringComparer.OrdinalIgnoreCase),
                Fingerprint = terrain.Fingerprint,
                PreviewRoutes = new Dictionary<string, string>(StringComparer.Ordinal)
            };
            string root = Path.Combine(gameRoot, "Survival", "DungeonTiles");
            if (!Directory.Exists(root)) return result;
            foreach (string path in Directory.EnumerateFiles(root, "*.tile", SearchOption.AllDirectories))
            {
                cancel.ThrowIfCancellationRequested();
                CompiledTerrainTileSource source;
                try { source = ReadHeader(new FileInfo(path), root); }
                catch (InvalidDataException) { continue; }
                if (!result.Sources.ContainsKey(source.Uuid)) result.Sources.Add(source.Uuid, source);
            }
            return result;
        }

        internal static CompiledTerrainTileSource ReadHeader(
            FileInfo info, string terrainRoot)
        {
            string path = info.FullName;
            if (info.Length < BaseHeaderLength)
                throw new InvalidDataException(
                    "Compiled terrain tile header is truncated: " + path);
            byte[] header = ReadRange(path, 0, BaseHeaderLength);
            if (ReadUInt32(header, 0) != TileMagic)
                throw new InvalidDataException(
                    "Compiled terrain tile has an invalid signature: " + path);
            int version = ReadInt32(header, 4);
            int width = ReadInt32(header, 32);
            int height = ReadInt32(header, 36);
            int cellHeaderOffset = ReadInt32(header, 40);
            int cellHeaderSize = ReadInt32(header, 44);
            if (version < 1 || version > 1000000 || width < 1 || width > 256 ||
                height < 1 || height > 256 || cellHeaderOffset < BaseHeaderLength ||
                cellHeaderSize < MinimumCellHeaderLength || cellHeaderSize > 4096 ||
                (long)cellHeaderOffset + (long)width * height * cellHeaderSize > info.Length)
                throw new InvalidDataException(
                    "Compiled terrain tile has unsupported header values: " + path);
            string uuid = Uuid(header, 8);
            return new CompiledTerrainTileSource
            {
                Uuid = uuid,
                Path = info.FullName,
                Category = Category(terrainRoot, info.FullName),
                Version = version,
                Width = width,
                Height = height,
                CellHeaderOffset = cellHeaderOffset,
                CellHeaderSize = cellHeaderSize,
                Length = info.Length,
                ModifiedTicks = info.LastWriteTimeUtc.Ticks
            };
        }

        private static bool Equivalent(
            CompiledTerrainTileSource left, CompiledTerrainTileSource right)
        {
            return left.Length == right.Length && left.Width == right.Width &&
                left.Height == right.Height &&
                String.Equals(left.Path, right.Path, StringComparison.OrdinalIgnoreCase);
        }

        private static string Uuid(byte[] value, int offset)
        {
            StringBuilder hex = new StringBuilder(32);
            for (int index = 0; index < 16; index++)
                hex.Append(value[offset + index].ToString("x2", CultureInfo.InvariantCulture));
            string raw = hex.ToString();
            return raw.Substring(0, 8) + "-" + raw.Substring(8, 4) + "-" +
                raw.Substring(12, 4) + "-" + raw.Substring(16, 4) + "-" +
                raw.Substring(20, 12);
        }

        private static string Category(string root, string path)
        {
            string relative = Relative(root, path);
            string[] parts = relative.Split(new[]
            {
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar
            }, StringSplitOptions.RemoveEmptyEntries);
            string value = parts.Length > 1 ? parts[parts.Length - 2] : "terrain";
            return value.Replace('_', ' ').Replace('-', ' ').ToUpperInvariant();
        }

        private static string Relative(string root, string path)
        {
            string prefix = Path.GetFullPath(root).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(path);
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? full.Substring(prefix.Length) : full;
        }

        private static byte[] ReadRange(string path, long offset, int count)
        {
            byte[] result = new byte[count];
            using (FileStream stream = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                stream.Position = offset;
                int total = 0;
                while (total < count)
                {
                    int read = stream.Read(result, total, count - total);
                    if (read <= 0)
                        throw new EndOfStreamException(
                            "The compiled terrain tile ended unexpectedly.");
                    total += read;
                }
            }
            return result;
        }

        private static int ReadInt32(byte[] value, int offset)
        {
            return unchecked((int)ReadUInt32(value, offset));
        }

        private static uint ReadUInt32(byte[] value, int offset)
        {
            return (uint)(value[offset] | value[offset + 1] << 8 |
                value[offset + 2] << 16 | value[offset + 3] << 24);
        }

        private static float ReadSingle(byte[] value, int offset)
        {
            byte[] bytes = new byte[4];
            Buffer.BlockCopy(value, offset, bytes, 0, 4);
            if (!BitConverter.IsLittleEndian) Array.Reverse(bytes);
            return BitConverter.ToSingle(bytes, 0);
        }

        private static string Hash(string value)
        {
            using (SHA256 sha = SHA256.Create())
                return WorldMapUtilities.ToHex(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(value ?? String.Empty)));
        }
    }
}
