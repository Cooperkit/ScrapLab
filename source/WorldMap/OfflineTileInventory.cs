using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // The editable .tileson can contain records that never made it into the
    // installed TILE. Many legitimate origins are outside the tile bounds.
    // Compare the compiled multiset, never clip a mesh or a nested transform.
    internal static partial class WorldAssetSceneBuilder
    {
        internal static HashSet<Dictionary<string, object>> TileOmissions(
            CompiledTerrainTileSource tile, Dictionary<string, object> entities,
            CancellationToken cancellation)
        {
            var omitted = new HashSet<Dictionary<string, object>>();
            if (tile.Version != 15 || tile.CellHeaderSize != 388 ||
                tile.Width <= 0 || tile.Width > 256 || tile.Height <= 0 || tile.Height > 256 ||
                tile.CellHeaderOffset < 48 || String.IsNullOrEmpty(tile.Path)) return omitted;
            var assets = WorldAssetCatalog.Objects(entities, "assets");
            var prefabs = WorldAssetCatalog.Objects(entities, "prefabs");
            if (assets.Count == 0 && prefabs.Count == 0) return omitted;

            int size = tile.Width * tile.Height * tile.CellHeaderSize;
            if (size > 4 * 1024 * 1024 || tile.CellHeaderOffset + (long)size > tile.Length) return omitted;
            try
            {
                using (var stream = new FileStream(tile.Path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new BinaryReader(stream))
                {
                    if (stream.Length != tile.Length) return omitted;
                    stream.Position = tile.CellHeaderOffset;
                    byte[] headers = reader.ReadBytes(size);
                    if (headers.Length != size) return omitted;
                    CompareTileEntries(tile, reader, headers, assets, false, omitted, cancellation);
                    CompareTileEntries(tile, reader, headers, prefabs, true, omitted, cancellation);
                }
            }
            catch (IOException) { omitted.Clear(); }
            catch (UnauthorizedAccessException) { omitted.Clear(); }
            catch (InvalidDataException) { omitted.Clear(); }
            catch (ArgumentException) { omitted.Clear(); }
            return omitted;
        }

        private static void CompareTileEntries(CompiledTerrainTileSource tile,
            BinaryReader reader, byte[] headers, List<Dictionary<string, object>> entries, bool prefab,
            HashSet<Dictionary<string, object>> omitted, CancellationToken cancellation)
        {
            if (entries.Count == 0 || entries.Count > MaximumTemplatePlacements) return;
            int first = prefab ? 196 : 84, stride = prefab ? 4 : 16;
            int expected = entries.Count(e => !WorldAssetCatalog.Boolean(e, "exclude", false));
            int total = 0;
            for (int offset = first; offset < headers.Length; offset += tile.CellHeaderSize)
            for (int index = offset; index < offset + stride; index += 4)
            {
                int count = BitConverter.ToInt32(headers, index);
                if (count < 0 || count > expected - total) return;
                total += count;
            }
            // Equal counts in the shipping set also agree on identity and XYZ.
            // Never infer omissions from an empty or incompatible directory.
            if (total == 0 || total == expected) return;
            var remaining = new Dictionary<string, int>(StringComparer.Ordinal);
            int budget = 32 * 1024 * 1024;
            for (int cell = 0; cell < tile.Width * tile.Height; ++cell)
            {
                cancellation.ThrowIfCancellationRequested();
                int offset = first + cell * tile.CellHeaderSize;
                for (int index = offset; index < offset + stride; index += 4)
                {
                    int count = BitConverter.ToInt32(headers, index);
                    if (count == 0) continue;
                    int start = BitConverter.ToInt32(headers, index + stride);
                    int length = BitConverter.ToInt32(headers, index + 2 * stride);
                    int raw = BitConverter.ToInt32(headers, index + 3 * stride);
                    if (start < tile.CellHeaderOffset + (long)headers.Length ||
                        raw < count * (prefab ? 50 : 58) || raw > budget ||
                        length <= 0 || length > raw + raw / 255 + 32 ||
                        start + (long)length > tile.Length) return;
                    budget -= raw;
                    reader.BaseStream.Position = start;
                    byte[] packed = reader.ReadBytes(length), data = new byte[raw];
                    if (packed.Length != length || MapBlockReader.Unpack(packed, data) != raw) return;
                    using (var block = new BinaryReader(new MemoryStream(data, false)))
                    {
                        for (int n = 0; n < count; ++n)
                        {
                            double x = block.ReadSingle() + (cell % tile.Width) * (double)CellSize;
                            double y = block.ReadSingle() + (cell / tile.Width) * (double)CellSize;
                            double z = block.ReadSingle();
                            block.BaseStream.Position += 28; // quaternion and scale
                            string name;
                            if (prefab)
                            {
                                int size = block.ReadInt32();
                                if (size < 1 || size > 4096) return;
                                name = Encoding.UTF8.GetString(block.ReadBytes(size));
                            }
                            else
                            {
                                name = BitConverter.ToString(block.ReadBytes(16)).Replace("-", "");
                                SkipTileNames(block, 4); // colour name + RGBA
                            }
                            SkipTileNames(block, 0); // tags
                            if (prefab) block.ReadInt32(); // flags
                            string key = TileEntryKey(name, x, y, z);
                            int value;
                            remaining.TryGetValue(key, out value);
                            remaining[key] = value + 1;
                        }
                        if (block.BaseStream.Position != raw) return;
                    }
                }
            }

            // An ambiguous partial match in a group of coincident placements
            // cannot determine which paint, rotation or tags should survive.
            var groups = entries.Where(e => !WorldAssetCatalog.Boolean(e, "exclude", false)).GroupBy(e =>
            {
                string name = prefab ? WorldAssetCatalog.Text(e, "path") :
                    WorldAssetCatalog.Text(e, "uuid").Replace("-", "").ToUpperInvariant();
                var p = ReadTransform(e).Position;
                return TileEntryKey(name, p.X, p.Y, p.Z);
            });
            var missing = new List<Dictionary<string, object>>();
            foreach (var group in groups)
            {
                int count;
                if (!remaining.TryGetValue(group.Key, out count)) missing.AddRange(group);
                else if (count != group.Count()) return;
                else remaining.Remove(group.Key);
            }
            if (remaining.Count == 0 && missing.Count == expected - total) omitted.UnionWith(missing);
        }

        private static void SkipTileNames(BinaryReader block, int extra)
        {
            int count = block.ReadByte();
            for (int i = 0; i < count; ++i)
            {
                int length = block.ReadByte();
                block.BaseStream.Position += length + extra;
            }
        }

        private static string TileEntryKey(string name, double x, double y, double z)
        {
            if (String.IsNullOrEmpty(name) || !(Math.Abs(x) <= 1000000 &&
                Math.Abs(y) <= 1000000 && Math.Abs(z) <= 1000000))
                throw new InvalidDataException("Unsupported TILE placement.");
            // A single precision, cell-relative position round-trips to the
            // sidecar at 1/256 m. This key never changes rendered positions.
            return String.Format(CultureInfo.InvariantCulture, "{0},{1},{2}/{3}",
                (int)Math.Round(x * 256), (int)Math.Round(y * 256), (int)Math.Round(z * 256), name);
        }
    }
}
