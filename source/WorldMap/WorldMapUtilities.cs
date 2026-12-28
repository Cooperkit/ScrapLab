using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace ScrapLab.WorldMap
{
    internal static class WorldMapUtilities
    {
        internal static JavaScriptSerializer CreateSerializer()
        {
            return new JavaScriptSerializer
            {
                // A full sampled Overworld snapshot combines the save-object
                // index with up to 96 MB of strictly validated Map Link data.
                MaxJsonLength = 128 * 1024 * 1024,
                RecursionLimit = 128
            };
        }

        internal static string Serialize(object value)
        {
            return CreateSerializer().Serialize(value);
        }

        internal static string Sha256(byte[] value)
        {
            using (SHA256 algorithm = SHA256.Create())
                return ToHex(algorithm.ComputeHash(value));
        }

        internal static string Sha256File(string path)
        {
            using (FileStream input = new FileStream(
                path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            using (SHA256 algorithm = SHA256.Create())
                return ToHex(algorithm.ComputeHash(input));
        }

        internal static void WriteUtf8Atomic(string path, string content)
        {
            string full = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(full);
            if (String.IsNullOrWhiteSpace(directory))
                throw new InvalidOperationException(
                    "The output path has no parent directory.");
            Directory.CreateDirectory(directory);
            string temporary = full + "." +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, content,
                    new UTF8Encoding(false));
                if (File.Exists(full))
                {
                    string swap = full + "." +
                        Guid.NewGuid().ToString("N") + ".swap";
                    try { File.Replace(temporary, full, swap); }
                    finally
                    {
                        if (File.Exists(swap)) File.Delete(swap);
                    }
                }
                else
                {
                    File.Move(temporary, full);
                }
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        internal static string ToHex(byte[] value)
        {
            StringBuilder text = new StringBuilder(value.Length * 2);
            foreach (byte item in value)
                text.Append(item.ToString("x2"));
            return text.ToString();
        }

        internal static bool IsFinite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }
    }
}
