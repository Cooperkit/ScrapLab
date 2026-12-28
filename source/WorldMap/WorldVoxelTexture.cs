using System;
using System.IO;

namespace ScrapLab.WorldMap
{
    // Installed voxel packs use RGB independently of alpha. A decoder which
    // premultiplies transparent input destroys both palette coordinates.
    internal static class WorldVoxelTexture
    {
        internal const int Width = 512;

        internal static byte[] Read(string path, ulong[] sums)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 19 || info.Length > 80000000 ||
                !String.Equals(info.Extension, ".tga", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Missing or invalid installed voxel texture.");
            return Reduce(File.ReadAllBytes(path), Width, sums);
        }

        // Work in TGA origin order and emit a bottom-up array with (0,0)
        // at lower left. Three 16-bit lanes hold the unpremultiplied sums.
        internal static byte[] Reduce(byte[] bytes, int side, ulong[] sums)
        {
            if (bytes == null || bytes.Length < 19 || side < 1 || side > Width || sums.Length < side * side)
                throw new InvalidDataException("Invalid voxel texture size.");
            int width = bytes[12] | bytes[13] << 8, height = bytes[14] | bytes[15] << 8;
            int type = bytes[2], bpp = bytes[16] / 8, header = bytes[17];
            bool indexed = type == 1 || type == 9;
            if (bytes[1] != (indexed ? 1 : 0) || width != height || width > 4096 ||
                width < side || (side & (side - 1)) != 0 || (width & (width - 1)) != 0 ||
                width > side * 8 || (header & 0xc0) != 0 ||
                !((indexed || type == 3 || type == 11) && bytes[16] == 8 ||
                  (type == 2 || type == 10) && (bytes[16] == 24 || bytes[16] == 32)))
                throw new InvalidDataException("Unsupported voxel TGA header.");
            int n = width * height, factor = width / side, shift = 0, stride = 0;
            while (1 << shift < factor) shift++;
            while (1 << stride < width) stride++;
            int rowShift = stride + shift;
            int flip = ((header & 32) != 0 ? side * (side - 1) : 0) |
                ((header & 16) != 0 ? side - 1 : 0);
            int p = 18 + bytes[0], at = 0;
            var palette = indexed ? new ulong[256] : null;
            if (indexed)
            {
                if (bytes[3] != 0 || bytes[4] != 0 || bytes[5] != 0 || bytes[6] != 1 ||
                    (bytes[7] != 24 && bytes[7] != 32) || p + 256 * (bytes[7] / 8) > bytes.Length)
                    throw new InvalidDataException("Invalid voxel height palette.");
                for (int i = 0; i < 256; i++, p += bytes[7] / 8)
                    palette[i] = (ulong)bytes[p + 2] | (ulong)bytes[p + 1] << 16 | (ulong)bytes[p] << 32;
            }
            Array.Clear(sums, 0, side * side);
            while (at < n)
            {
                int count = n - at, delta = bpp;
                if (type >= 9)
                {
                    if (p >= bytes.Length) throw new InvalidDataException("Truncated voxel packet.");
                    int flag = bytes[p++];
                    if ((flag & 128) != 0) delta = 0;
                    count = (flag & 127) + 1;
                }
                if (at + count > n || p + (count - 1) * delta + bpp > bytes.Length)
                    throw new InvalidDataException("Invalid voxel packet length.");
                int stop = at + count;
                for (; at < stop; at++, p += delta)
                {
                    ulong value = indexed ? palette[bytes[p]] : bpp == 1 ? bytes[p] :
                        (ulong)bytes[p + 2] | (ulong)bytes[p + 1] << 16 | (ulong)bytes[p] << 32;
                    int dest = ((at >> rowShift) * side + ((at >> shift) & (side - 1))) ^ flip;
                    sums[dest] += value;
                }
                if (delta == 0) p += bpp;
            }
            var result = new byte[side * side * 3];
            int divisor = factor * factor, round = divisor / 2;
            for (int i = 0; i < side * side; i++)
            {
                ulong v = sums[i];
                result[i * 3] = (byte)(((int)(v & 65535) + round) / divisor);
                result[i * 3 + 1] = (byte)(((int)(v >> 16 & 65535) + round) / divisor);
                result[i * 3 + 2] = (byte)(((int)(v >> 32) + round) / divisor);
            }
            return result;
        }
    }
}
