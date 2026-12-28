using System;
using System.IO;

namespace ScrapLab.WorldMap
{
    // Decoders are shared by the sparse save overlay and the installed TILE reader.
    // Both operate on bounded, pre-sized blocks. The save itself is never written.
    internal static class MapBlockReader
    {
        internal static int U16(byte[] b, int i)
        {
            return b[i] << 8 | b[i + 1];
        }

        internal static int I32(byte[] b, int i)
        {
            return b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3];
        }

        private static int Length(byte[] input, ref int i, int n, int limit)
        {
            if (n == 15)
            {
                int x;
                do
                {
                    if (i >= input.Length) throw new InvalidDataException("Truncated LZ4 run.");
                    x = input[i++];
                    if (n > limit - x) throw new InvalidDataException("Oversize LZ4 run.");
                    n += x;
                } while (x == 255);
            }
            if (n > limit) throw new InvalidDataException("LZ4 output overflow.");
            return n;
        }

        internal static int Unpack(byte[] input, byte[] output)
        {
            int i = 0, cursor = 0;
            while (i < input.Length)
            {
                byte token = input[i++];
                int n = Length(input, ref i, token >> 4, output.Length - cursor);
                if (n > input.Length - i) throw new InvalidDataException("Truncated LZ4 block.");
                if (n != 0) Buffer.BlockCopy(input, i, output, cursor, n);
                i += n;
                cursor += n;
                if (i == input.Length) break;
                if (input.Length - i < 2) throw new InvalidDataException("Missing LZ4 offset.");
                int distance = input[i] | input[i + 1] << 8;
                i += 2;
                if (distance == 0 || distance > cursor) throw new InvalidDataException("Invalid LZ4 offset.");
                n = 4 + Length(input, ref i, token & 15, output.Length - cursor - 4);
                int from = cursor - distance;
                // Matches may overlap. Reuse the prefix already expanded on each pass.
                while (n > 0)
                {
                    int copy = Math.Min(cursor - from, n);
                    Buffer.BlockCopy(output, from, output, cursor, copy);
                    cursor += copy;
                    n -= copy;
                }
            }
            return cursor;
        }
    }

    internal sealed class WorldVoxelEdit
    {
        internal int X, Y, Z, Count, Mode;
        private readonly byte[] buffer;
        private readonly int startBit;
        private static readonly int[] Morton = BuildMorton();
        private static readonly int[] Octants = { 0, 1, 3, 5, 2, 4, 6, 7 };

        private WorldVoxelEdit(byte[] block, int valueBit)
        {
            buffer = block;
            startBit = valueBit;
        }

        private static int[] BuildMorton()
        {
            int[] lookup = new int[512];
            for (int i = 0; i < lookup.Length; i++)
            {
                int packed = 0;
                for (int axis = 0; axis < 3; axis++)
                    for (int bit = 0; bit < 3; bit++)
                        packed |= ((i >> (bit * 3 + axis)) & 1) << ((2 - axis) * 4 + bit);
                lookup[i] = packed;
            }
            return lookup;
        }

        internal static WorldVoxelEdit Decode(long id, int world, int cellX, int cellY, byte[] blob)
        {
            if (blob == null || blob.Length == 0 || blob.Length > 8192)
                throw new InvalidDataException("Bad voxel record length.");
            // One extra byte allows branch-free reads spanning a byte boundary.
            byte[] b = new byte[34 + 1 + 512 + 4096 + 1];
            int size = MapBlockReader.Unpack(blob, b);
            if (size < 35 || size == b.Length || b[0] != 12 || MapBlockReader.U16(b, 1) != 1 ||
                (uint)MapBlockReader.I32(b, 3) != id ||
                MapBlockReader.I32(b, 7) != cellY || MapBlockReader.I32(b, 11) != cellX ||
                MapBlockReader.U16(b, 15) != world || MapBlockReader.U16(b, 17) != world ||
                (b[31] != 4 && b[31] != 5) || MapBlockReader.U16(b, 32) != size - 34)
                throw new InvalidDataException("Unknown or mismatched voxel record.");
            int x = MapBlockReader.I32(b, 27), y = MapBlockReader.I32(b, 23), z = MapBlockReader.I32(b, 19);
            if ((x >> 2) != cellX || (y >> 2) != cellY ||
                x < -32768 || x > 32767 || y < -32768 || y > 32767 || z < -32768 || z > 32767)
                throw new InvalidDataException("Bad voxel chunk coordinates.");
            int cursor = 35, count = 0;
            for (int flags = b[34]; flags != 0; flags &= flags - 1) cursor += 64;
            if (cursor > size) throw new InvalidDataException("Truncated voxel masks.");
            for (int i = 35; i < cursor; i++)
                for (int mask = b[i]; mask != 0; mask &= mask - 1) count++;
            if (cursor + (count * (b[31] == 4 ? 8 : 5) + 7) / 8 != size)
                throw new InvalidDataException("Bad voxel sample count.");
            return new WorldVoxelEdit(b, cursor * 8)
            {
                X = x, Y = y, Z = z, Count = count, Mode = b[31]
            };
        }

        private int Bits(int position, int length)
        {
            int i = position >> 3;
            return (buffer[i] << 8 | buffer[i + 1]) >> (16 - (position & 7) - length) & ((1 << length) - 1);
        }

        // Installed chunks use the byte order [x][y][z], with Z contiguous.
        // Mode 5 changes density only. Unset bits leave the original sample intact.
        internal void Apply(byte[] samples)
        {
            if (samples == null || samples.Length != 4096)
                throw new ArgumentException("A terrain chunk contains 4096 samples.");
            int mask = 35, density = startBit, material = startBit + Count * 5;
            for (int ordinal = 0; ordinal < 8; ordinal++)
            {
                if ((buffer[34] & (1 << ordinal)) == 0) continue;
                int oct = Octants[ordinal];
                int high = ((oct & 1) << 11) | ((oct & 2) << 6) | ((oct & 4) << 1);
                for (int m = 0; m < 64; m++)
                {
                    int bits = buffer[mask++];
                    if (bits == 0) continue;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        if ((bits & (128 >> bit)) == 0) continue;
                        int index = high | Morton[(m << 3) + bit];
                        int surface = Mode == 4 ? Bits(material, 3) << 5 : samples[index] & 224;
                        samples[index] = (byte)(surface | Bits(density, 5));
                        density += 5;
                        material += 3;
                    }
                }
            }
        }
    }
}
