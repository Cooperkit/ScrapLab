using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace ScrapLab.WorldMap
{
    // Read only the installed, skinned variant selected by an actual .rend.
    // The suffix is opaque. Never guess a variant from file ordering or date.
    internal sealed class WorldCharacterCache
    {
        private readonly string root;
        private readonly Dictionary<string, string> resolved =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal WorldCharacterCache(string game) { root = Path.Combine(game, "Cache"); }

        internal string Resolve(string token)
        {
            string result;
            if (resolved.TryGetValue(token, out result)) return result;
            bool isMesh = token.EndsWith(".dae", StringComparison.OrdinalIgnoreCase);
            string stem = Path.GetFileNameWithoutExtension(token);
            if (!token.StartsWith("$CUSTOMIZATION_DATA/Character/", StringComparison.Ordinal) ||
                (!isMesh && !token.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)) ||
                !Regex.IsMatch(stem, "^[a-zA-Z0-9_-]{1,128}$"))
                throw new InvalidDataException("Unknown customization reference.");
            var candidates = Variants(stem, isMesh);
            if (candidates.Count > 1 && !isMesh)
            {
                // Some textures have identical names in Data and customization.
                // Match the source group of the corresponding installed skin.
                int suffix = stem.LastIndexOf('_');
                if (suffix > 0)
                {
                    var owners = Variants(stem.Substring(0, suffix), true);
                    if (owners.Count == 1)
                        candidates.RemoveAll(c => c.Group != owners[0].Group);
                }
            }
            if (candidates.Count != 1)
                throw new InvalidDataException("Missing or ambiguous installed character resource: " + stem);
            return resolved[token] = candidates[0].FileName;
        }

        private List<Header> Variants(string stem, bool mesh)
        {
            var result = new List<Header>();
            string folder = Path.Combine(root, mesh ? "Mesh" : "Textures");
            string extension = mesh ? ".mco" : ".tco";
            if (!Directory.Exists(folder)) return result;
            int variants = 0;
            foreach (string path in Directory.EnumerateFiles(folder, stem + "_????????????????" + extension))
            {
                if (++variants > 32) throw new InvalidDataException("Too many character variants.");
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.Length != stem.Length + 17 || !Regex.IsMatch(name.Substring(stem.Length), "^_[0-9a-fA-F]{16}$")) continue;
                using (var file = File.OpenRead(path))
                {
                    var h = ReadHeader(file, mesh);
                    if (h != null) result.Add(h);
                }
            }
            return result;
        }

        internal sealed class Header
        {
            internal string FileName;
            internal int Group, Size, Packed, Width, Height, Format, Levels;
        }

        private static Header ReadHeader(FileStream file, bool mesh)
        {
            if (file.Length < (mesh ? 36 : 48) || file.Length > 32 * 1024 * 1024) return null;
            using (var r = new BinaryReader(file, System.Text.Encoding.UTF8, true))
            {
                if (r.ReadInt32() != 4) return null;
                var h = new Header { FileName = file.Name, Group = r.ReadInt32() };
                r.ReadUInt32();
                if (r.ReadInt32() != (mesh ? 12 : 24)) return null;
                h.Packed = r.ReadInt32();
                h.Size = r.ReadInt32();
                if (h.Packed < 1 || h.Size < 1 || h.Size > (mesh ? 16 : 24) * 1024 * 1024) return null;
                if (mesh)
                {
                    // 32-byte vertices with skinned tangent basis. The compact
                    // shadow and additional facial pose layouts are different.
                    if (r.ReadInt32() != 13 || r.ReadInt32() != 5475 || r.ReadInt32() != 0) return null;
                }
                else
                {
                    if (r.ReadInt32() != 2) return null;
                    h.Width = r.ReadInt32(); h.Height = r.ReadInt32();
                    h.Format = r.ReadInt32(); h.Levels = r.ReadInt32();
                    if (r.ReadInt32() != 0 || h.Width < 4 || h.Height < 4 ||
                        h.Width > 4096 || h.Height > 4096 || h.Format < 2 || h.Format > 4 ||
                        h.Levels < 1 || h.Levels > 11) return null;
                    int bytes = 0;
                    for (int level = 0; level < h.Levels; level++)
                    {
                        int w = h.Width >> level, y = h.Height >> level;
                        if (w % 4 != 0 || y % 4 != 0 || w < 4 || y < 4) return null;
                        bytes += w * y / (h.Format == 3 ? 2 : 1);
                    }
                    if (bytes != h.Size) return null;
                }
                return file.Length - file.Position == h.Packed ? h : null;
            }
        }

        internal static Header TextureInfo(string path)
        {
            using (var file = File.OpenRead(path))
            {
                var info = ReadHeader(file, false);
                if (info == null) throw new InvalidDataException("Unsupported installed character texture.");
                return info;
            }
        }

        internal static byte[] Payload(string path, bool mesh, out Header info)
        {
            using (var file = File.OpenRead(path))
            using (var reader = new BinaryReader(file))
            {
                info = ReadHeader(file, mesh);
                if (info == null) throw new InvalidDataException("Invalid installed character header.");
                byte[] input = reader.ReadBytes(info.Packed), output = new byte[info.Size];
                if (input.Length != info.Packed || MapBlockReader.Unpack(input, output) != output.Length)
                    throw new InvalidDataException("Incomplete installed character block.");
                return output;
            }
        }
    }
}
