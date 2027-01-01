using System;
using System.IO;

namespace RaidRescue
{
    // The installed chest maps U to the left half of its texture. The standalone
    // connector FBXs use the full interval. ShapeRenderable does not reliably
    // apply an interactable UV frame, so bind that one frame as a static map.
    // Keep the original BGR(A), alpha, origin and normal vectors, with no resize.
    internal static class PortableConnectorTextures
    {
        internal static byte[] ReadFrame(string game, string file)
        {
            string native = "obj_interactive_container_connectorpoint_" + file.Substring("MiniPort_".Length);
            string path = Path.Combine(game, @"Survival\Objects\Textures\containers", native);
            if (!File.Exists(path) || new FileInfo(path).Length > 40 * 1024 * 1024)
                throw new InvalidDataException("Check the installed Scrap Mechanic connector texture " + native + ".");
            byte[] source = File.ReadAllBytes(path);
            if (source.Length < 18 || source[1] != 0 || (source[2] != 2 && source[2] != 10) ||
                (source[16] != 24 && source[16] != 32) || (source[17] & 0xd0) != 0)
                throw new InvalidDataException("Unsupported connector texture format in " + native + ".");
            int width = source[12] | (source[13] << 8);
            int size = source[14] | (source[15] << 8);
            if (size < 1 || size > 2048 || width != size * 2)
                throw new InvalidDataException("Expected two square connector frames in " + native + ".");
            int channels = source[16] / 8;
            byte[] frame = new byte[18 + size * size * channels];
            frame[2] = 2;
            frame[12] = frame[14] = source[14];
            frame[13] = frame[15] = source[15];
            frame[16] = source[16];
            frame[17] = source[17];

            // RLE packets may cross both the frame boundary and the scanline.
            int input = 18 + source[0], pixel = 0, count = width * size;
            while (pixel < count)
            {
                if (input >= source.Length) throw new InvalidDataException("Truncated " + native);
                int header = source[2] == 10 ? source[input++] : Math.Min(count - pixel, 128) - 1;
                int length = 1 + (header & 127);
                bool repeat = (header & 128) != 0;
                int bytes = channels * (repeat ? 1 : length);
                if (input + bytes > source.Length || pixel + length > count)
                    throw new InvalidDataException("Invalid connector texture packet in " + native);
                for (int i = 0; i < length; )
                {
                    int column = pixel % width;
                    int run = Math.Min(length - i, (column < size ? size : width) - column);
                    if (column < size)
                    {
                        int output = 18 + ((pixel / width) * size + column) * channels;
                        if (repeat)
                        {
                            for (int j = 0; j < run; j++)
                                Buffer.BlockCopy(source, input, frame, output + j * channels, channels);
                        }
                        else Buffer.BlockCopy(source, input + i * channels, frame, output, run * channels);
                    }
                    i += run;
                    pixel += run;
                }
                input += bytes;
            }
            return frame;
        }

        // A Steam update can replace the sheet. Accept a prior generated frame
        // only at its own exact path and with its original output digest.
        internal static bool WasInstalled(string relative, string digest)
        {
            AdaptivePatchReceipt receipt = AdaptivePatchSupport.LoadReceipt("PortableProduction");
            if (receipt == null || receipt.Files == null) return false;
            AdaptivePatchReceiptFile file = AdaptivePatchSupport.FindReceiptFile(receipt, relative);
            return file != null && file.SourceHash == "MISSING" &&
                String.Equals(file.OutputHash, digest, StringComparison.OrdinalIgnoreCase);
        }
    }
}
