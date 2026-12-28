using System;
using System.IO;
using System.Threading;

namespace ScrapLab.WorldMap
{
    // Expand one installed mip to a bottom-origin, uncompressed BGRA TGA.
    // The common JS texture path then applies the same UV and color handling
    // as a source-backed character. BC5 stores only the normal's X and Y.
    internal static class WorldCharacterTextureBlocks
    {
        internal static byte[] Mip(string path, int maximum, CancellationToken token)
        {
            WorldCharacterCache.Header header;
            byte[] blocks = WorldCharacterCache.Payload(path, false, out header);
            int width = header.Width, height = header.Height, offset = 0, level = 0;
            int stride = header.Format == 3 ? 8 : 16;
            while (width > maximum || height > maximum)
            {
                if (++level >= header.Levels) throw new InvalidDataException("Missing installed character mip.");
                offset += (width / 4) * (height / 4) * stride;
                width /= 2; height /= 2;
            }
            byte[] pixels = new byte[18 + width * height * 4];
            pixels[2] = 2; pixels[12] = (byte)width; pixels[13] = (byte)(width >> 8);
            pixels[14] = (byte)height; pixels[15] = (byte)(height >> 8);
            pixels[16] = 32; pixels[17] = 8;
            var first = new byte[16];
            var second = new byte[16];
            var palette = new byte[16];
            for (int y = 0; y < height; y += 4)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x += 4, offset += stride)
                {
                    Channel(blocks, offset, palette, first);
                    if (header.Format == 2)
                        Color(blocks, offset + 8, palette);
                    if (header.Format == 4)
                        Channel(blocks, offset + 8, palette, second);
                    uint selectors = header.Format == 2 ? BitConverter.ToUInt32(blocks, offset + 12) : 0;
                    for (int i = 0; i < 16; i++)
                    {
                        int j = 18 + ((y + (i >> 2)) * width + x + (i & 3)) * 4;
                        if (header.Format == 2)
                        {
                            int k = (int)(selectors & 3) * 3;
                            pixels[j] = palette[k]; pixels[j + 1] = palette[k + 1];
                            pixels[j + 2] = palette[k + 2]; pixels[j + 3] = first[i];
                            selectors >>= 2;
                        }
                        else if (header.Format == 3)
                        {
                            pixels[j] = pixels[j + 1] = pixels[j + 2] = first[i];
                            pixels[j + 3] = 255;
                        }
                        else
                        {
                            double nx = first[i] / 127.5 - 1, ny = second[i] / 127.5 - 1;
                            pixels[j] = (byte)Math.Round(127.5 * (1 + Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny))));
                            pixels[j + 1] = second[i]; pixels[j + 2] = first[i]; pixels[j + 3] = 255;
                        }
                    }
                }
            }
            return pixels;
        }

        private static void Channel(byte[] b, int offset, byte[] palette, byte[] outValues)
        {
            int lo = b[offset], hi = b[offset + 1], count = lo > hi ? 7 : 5;
            palette[0] = (byte)lo; palette[1] = (byte)hi;
            palette[6] = 0; palette[7] = 255;
            for (int i = 1; i < count; i++) palette[i + 1] = (byte)(((count - i) * lo + i * hi) / count);
            ulong selectors = BitConverter.ToUInt64(b, offset) >> 16;
            for (int i = 0; i < 16; i++)
            {
                outValues[i] = palette[(int)(selectors & 7)];
                selectors >>= 3;
            }
        }

        private static void Color(byte[] b, int offset, byte[] palette)
        {
            for (int i = 0; i < 2; i++)
            {
                int v = BitConverter.ToUInt16(b, offset + 2 * i);
                int red = v >> 11, green = (v >> 5) & 63, blue = v & 31;
                palette[3 * i] = (byte)((blue << 3) | (blue >> 2));
                palette[3 * i + 1] = (byte)((green << 2) | (green >> 4));
                palette[3 * i + 2] = (byte)((red << 3) | (red >> 2));
            }
            for (int i = 0; i < 3; i++)
            {
                palette[6 + i] = (byte)((2 * palette[i] + palette[3 + i]) / 3);
                palette[9 + i] = (byte)((palette[i] + 2 * palette[3 + i]) / 3);
            }
        }
    }
}
