using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Sparse, world-space samples. A single byte represents a uniform chunk.
    // The field is immutable after construction. No per-frame SQLite or tile reads.
    internal sealed partial class WorldVoxelField
    {
        private const int MaxChunks = 131072;
        private const int MaxDense = 40960;
        private readonly Dictionary<long, byte[]> chunks = new Dictionary<long, byte[]>();
        private static readonly byte[][] Uniform = Enumerable.Range(0, 256)
            .Select(value => new[] { (byte)value }).ToArray();
        internal byte Background { get; private set; }
        internal int TileChunks, EditedChunks, EditedSamples, EmptyRows, Unsupported,
            Veins, Dense, World;
        internal int Count { get { return chunks.Count; } }
        internal int ByteLength { get { return sealedLength!=0 ? sealedLength : 16 + Count * 8 + Dense * 4096; } }
        private readonly int depth;
        private readonly MapCellBounds bounds;

        internal WorldVoxelField(OfflineDestination world, MapCellBounds grid)
        {
            World = world.Id;
            depth = world.Depth;
            bounds = grid;
            Background = (byte)(world.Kind == "underground" && world.Depth != 8 ? 255 : 0);
        }

        private static long Key(int x, int y, int z)
        {
            return ((long)(ushort)x << 32) | ((long)(ushort)y << 16) | (ushort)z;
        }

        private static int X(long key) { return (short)(key >> 32); }
        private static int Y(long key) { return (short)(key >> 16); }
        private static int Z(long key) { return (short)key; }

        internal byte Sample(int x, int y, int z)
        {
            byte[] b;
            if (!chunks.TryGetValue(Key(x >> 4, y >> 4, z >> 4), out b)) return Background;
            return SampleByte(b, ((x & 15) << 8) | ((y & 15) << 4) | (z & 15));
        }

        private void Set(long key, byte[] data)
        {
            if (sealedLength!=0) throw new InvalidOperationException("The voxel field is immutable.");
            byte[] current;
            if (chunks.TryGetValue(key, out current) && current.Length != 1) Dense--;
            if (data.Length == 1 && data[0] == Background) chunks.Remove(key);
            else
            {
                chunks[key] = data;
                if (data.Length != 1) Dense++;
            }
            if (Dense > MaxDense || chunks.Count > MaxChunks)
                throw new InvalidDataException("The voxel field exceeds the bounded world budget.");
        }

        private static byte[] Compact(byte[] data)
        {
            byte initial = data[0];
            for (int i = 1; i < data.Length; i++)
                if (data[i] != initial) return data;
            return Uniform[initial];
        }

        private byte[] Mutable(long key)
        {
            if (sealedLength!=0) throw new InvalidOperationException("The voxel field is immutable.");
            byte[] current;
            if (!chunks.TryGetValue(key, out current)) current = Uniform[Background];
            if (current.Length != 1) return current;
            byte[] data = new byte[4096];
            if (current[0] != 0)
            {
                data[0] = current[0];
                for (int size = 1; size < data.Length; size *= 2) Buffer.BlockCopy(data, 0, data, size, size);
            }
            return data;
        }

        internal void Overlay(WorldVoxelEdit edit)
        {
            if (edit.Count == 0) { EmptyRows++; return; }
            long key = Key(edit.X, edit.Y, edit.Z);
            byte[] target = Mutable(key);
            edit.Apply(target);
            Set(key, Compact(target));
            EditedChunks++; EditedSamples += edit.Count;
        }

        private void ReadEdits(string path, CancellationToken token)
        {
            try
            {
                using (var db = SqliteDatabase.OpenReadOnly(path))
                {
                    using (var table = db.Prepare("SELECT 1 FROM sqlite_master " +
                        "WHERE type='table' AND name='VoxelTerrain' COLLATE NOCASE LIMIT 1"))
                        if (!table.Read()) return;
                    ReadRows(db, token);
                }
            }
            catch (SqliteException) { Unsupported++; }
        }

        private void ReadRows(SqliteDatabase db, CancellationToken token)
        {
            using (var row = db.Prepare("SELECT id,x,y,CASE WHEN length(data)<=8192 THEN data END " +
                "FROM VoxelTerrain WHERE worldId=? ORDER BY id"))
            {
                row.BindInt64(1, World);
                while (row.Read())
                {
                    token.ThrowIfCancellationRequested();
                    WorldVoxelEdit edit;
                    try { edit = WorldVoxelEdit.Decode(row.GetInt64(0), World, checked((int)row.GetInt64(1)),
                        checked((int)row.GetInt64(2)), row.GetBlob(3)); }
                    catch (InvalidDataException) { Unsupported++; continue; }
                    Overlay(edit);
                }
            }
        }

        private static byte[] ReadCell(BinaryReader reader, CompiledTerrainTileSource source, int x, int y)
        {
            if (source.CellHeaderSize < 388 || source.Version < 15) return null;
            long offset = source.CellHeaderOffset + (long)(x + y * source.Width) * source.CellHeaderSize + 372;
            reader.BaseStream.Position = offset;
            int count = reader.ReadInt32(), start = reader.ReadInt32(), size = reader.ReadInt32(), raw = reader.ReadInt32();
            if (count == 0) return null;
            if (count < 0 || count > 2048 || size <= 0 || raw != count * 4108 ||
                size > raw + raw / 255 + 32 || start < 0 || start + (long)size > source.Length)
                throw new InvalidDataException("Invalid TILE voxel directory.");
            reader.BaseStream.Position = start;
            byte[] bytes = reader.ReadBytes(size), data = new byte[raw];
            if (bytes.Length != size || MapBlockReader.Unpack(bytes, data) != raw)
                throw new InvalidDataException("Truncated TILE voxel stream.");
            return data;
        }

        private static readonly int[][] Rotations = IndexRotations();
        private static int[][] IndexRotations()
        {
            int[][] lookup = Enumerable.Range(0, 4).Select(_ => new int[4096]).ToArray();
            for (int i = 0; i < 4096; i++)
            {
                int x = i >> 8, y = i >> 4 & 15, z = i & 15;
                lookup[0][i] = i;
                lookup[1][i] = ((15 - y) << 8) | (x << 4) | z;
                lookup[2][i] = ((15 - x) << 8) | ((15 - y) << 4) | z;
                lookup[3][i] = (y << 8) | ((15 - x) << 4) | z;
            }
            return lookup;
        }

        internal void CopySection(OfflineTileSection part, byte[] records)
        {
            if (records == null) return;
            bool masked = part.Cave || part.Pocket;
            int[] rotation = Rotations[part.Rotation];
            for (int pos = 0; pos < records.Length; pos += 4108)
            {
                int x = BitConverter.ToInt32(records, pos), y = BitConverter.ToInt32(records, pos + 4);
                int z = BitConverter.ToInt32(records, pos + 8);
                if (x < part.FromX || x >= part.FromX + part.Width || y < part.FromY ||
                    y >= part.FromY + part.Height || z < (World == 1 ? -256 : 0) ||
                    z >= (World == 1 ? 256 : part.Levels)) continue;
                double rx, ry;
                part.Rotate(x, y, 1, 1, out rx, out ry);
                if (rx < 0 || rx >= 4 || ry < 0 || ry >= 4) continue;
                long key = Key(part.X * 4 + (int)rx, part.Y * 4 + (int)ry, z + part.ToZ);
                TileChunks++;
                int start = pos + 12;
                byte first = records[start];
                int i = 1;
                while (i < 4096 && records[start + i] == first) i++;
                if (i == 4096)
                {
                    if (!masked || first == 0 || first >= 32) Set(key, Uniform[first]);
                    continue;
                }
                byte[] target = masked ? Mutable(key) : new byte[4096];
                if (!masked && part.Rotation == 0) Buffer.BlockCopy(records, start, target, 0, 4096);
                else
                    for (int n = 0; n < 4096; n++)
                    {
                        byte value = records[start + n];
                        if (!masked || value == 0 || value >= 32) target[rotation[n]] = value;
                    }
                Set(key, masked ? Compact(target) : target);
            }
        }

        private void Tiles(IEnumerable<OfflineTileSection> sections, CompiledTerrainTileCatalog catalog,
            CancellationToken token)
        {
            // Only reuse blocks for repeated source cells. Preserve saved composition
            // order when several cropped pockets overlap a primary tile or cave.
            var cache = new Dictionary<string, byte[]>();
            long held = 0;
            var files = new Dictionary<string, BinaryReader>();
            try
            {
                foreach (var part in sections)
                {
                    token.ThrowIfCancellationRequested();
                    CompiledTerrainTileSource source;
                    if (!catalog.Sources.TryGetValue(part.Uuid, out source) ||
                        part.OffsetX < 0 || part.OffsetY < 0 || part.OffsetX >= source.Width ||
                        part.OffsetY >= source.Height) { Unsupported++; continue; }
                    if (source.Version != 15 || source.CellHeaderSize != 388)
                    {
                        if (World != 1) Unsupported++;
                        continue;
                    }
                    string id = part.Uuid + ":" + part.OffsetX + ":" + part.OffsetY;
                    byte[] raw;
                    if (!cache.TryGetValue(id, out raw))
                    {
                        BinaryReader file;
                        if (!files.TryGetValue(part.Uuid, out file))
                        {
                            if (files.Count >= 64)
                            {
                                foreach (var stream in files.Values) stream.Dispose();
                                files.Clear();
                            }
                            files[part.Uuid] = file = new BinaryReader(File.OpenRead(source.Path));
                        }
                        try { raw = ReadCell(file, source, part.OffsetX, part.OffsetY); }
                        catch (InvalidDataException) { Unsupported++; continue; }
                        if (raw == null || (part.Pocket && held + raw.Length <= 24 * 1024 * 1024))
                        {
                            cache[id] = raw;
                            if (raw != null) held += raw.Length;
                        }
                    }
                    CopySection(part, raw);
                }
            }
            finally { foreach (var file in files.Values) file.Dispose(); }
        }

        internal static WorldVoxelField Build(string path, OfflineDestination world,
            OfflineWorldLayout layout, CompiledTerrainTileCatalog catalog, List<MapTerrainCell> surface,
            CancellationToken token, int parallelism = 4)
        {
            var field = new WorldVoxelField(world, layout == null ? null : layout.Bounds);
            if (world.Kind == "underground" && layout != null && layout.Bounds != null)
            {
                field.Foundation(token, parallelism);
                field.Tiles(layout.Sections, catalog, token);
                field.ResourcePaths(layout.Tunnels, token);
            }
            else if (world.Id == 1 && surface != null)
            {
                field.Tiles(surface.Select(c => new OfflineTileSection {
                    X = c.X, Y = c.Y, OffsetX = c.OffsetX, OffsetY = c.OffsetY,
                    Uuid = c.TileUuid, Rotation = c.Rotation
                }), catalog, token);
            }
            field.ReadEdits(path, token);
            field.Seal(token);
            return field;
        }

        // A bend in a tunnel can extend past every saved unit and prop.
        // Include the whole field plus the surface interpolation halo.
        internal void IncludeIn(OfflineWorldView view)
        {
            foreach (long key in chunks.Keys)
            {
                int x = X(key) * 16, y = Y(key) * 16, z = Z(key) * 16;
                view.XMin = Math.Min(view.XMin, x - 1);
                view.YMin = Math.Min(view.YMin, y - 1);
                view.ZMin = Math.Min(view.ZMin, z - 1);
                view.XMax = Math.Max(view.XMax, x + 17);
                view.YMax = Math.Max(view.YMax, y + 17);
                view.ZMax = Math.Max(view.ZMax, z + 17);
            }
        }
    }
}
