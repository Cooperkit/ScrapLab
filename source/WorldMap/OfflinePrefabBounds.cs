using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace ScrapLab.WorldMap
{
    // A .prefabson holds editor transforms. The companion compiled .prefab
    // carries the root AABB used by DefaultLoadPrefabProcedure. Keep this
    // cache local to one scene build so an updated install is read afresh.
    internal sealed class OfflinePrefabBounds
    {
        private readonly ConcurrentDictionary<string, Record> records =
            new ConcurrentDictionary<string, Record>(StringComparer.OrdinalIgnoreCase);

        internal sealed class Record
        {
            internal MapVector3 Center; // v12 has no bounds and uses the cell origin
            internal bool Missing;
        }

        internal Record Lookup(string resource, List<string> warnings)
        {
            string path = Path.ChangeExtension(resource, ".prefab");
            var record = records.GetOrAdd(path, Read);
            if (record.Missing)
            {
                string message = "Unverified prefab bounds for " + Path.GetFileName(path) +
                    ". Using its placement origin for ground height.";
                if (!warnings.Contains(message)) warnings.Add(message);
            }
            return record;
        }

        private static Record Read(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.Read | FileShare.Delete, 160, FileOptions.None))
                {
                    byte[] header = new byte[160];
                    int n = 0;
                    while (n < header.Length)
                    {
                        int read = stream.Read(header, n, header.Length - n);
                        if (read == 0) break;
                        n += read;
                    }
                    Record result = Decode(header, n, stream.Length);
                    if (result != null) return result;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new Record { Missing = true };
        }

        private static double Float(byte[] bytes, int offset)
        {
            return BitConverter.ToSingle(BitConverter.GetBytes(MapBlockReader.I32(bytes, offset)), 0);
        }

        internal static Record Decode(byte[] bytes, int available, long length)
        {
            if (bytes == null || available < 136 || available > bytes.Length ||
                length < available || length > Int32.MaxValue / 8 ||
                MapBlockReader.I32(bytes, 0) != 0x46455250) return null; // FERP
            int version = MapBlockReader.I32(bytes, 4);
            if (version != 12 && version != 13) return null;
            int start = version == 13 ? 160 : 136;
            if (available < start) return null;
            long end = start * 8;
            for (int i = 8; i < 136; i += 16)
            {
                int count = MapBlockReader.I32(bytes, i + 4);
                int size = MapBlockReader.I32(bytes, i + 12);
                if (MapBlockReader.I32(bytes, i) != end ||
                    MapBlockReader.I32(bytes, i + 8) != 0 ||
                    count < 0 || size < 0 || (size & 7) != 0 ||
                    count > size / 8 || (count == 0) != (size == 0)) return null;
                end += size;
            }
            if (end != length * 8) return null;
            if (version == 12) return new Record();
            double[] mid = new double[3];
            for (int i = 0; i < 3; i++)
            {
                double a = Float(bytes, 136 + i * 4), b = Float(bytes, 148 + i * 4);
                if (!(a >= -1000000 && a <= b && b <= 1000000)) return null;
                mid[i] = (a + b) * .5;
            }
            return new Record { Center = new MapVector3 { X = mid[0], Y = mid[1], Z = mid[2] } };
        }
    }
}
