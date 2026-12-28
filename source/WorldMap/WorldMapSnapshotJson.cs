using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ScrapLab.WorldMap
{
    internal static class WorldMapSnapshotJson
    {
        private const int SnapshotCharacterLimit = 128 * 1024 * 1024;

        internal static DataContractJsonSerializer TypedJson(Type type)
        {
            return new DataContractJsonSerializer(type,
                new DataContractJsonSerializerSettings {
                    UseSimpleDictionaryFormat = true,
                    MaxItemsInObjectGraph = 16 * 1024 * 1024
                });
        }

        // The closed snapshot contract has no anonymous or polymorphic
        // members. Write its nested arrays directly, retaining all null fields
        // and dictionary keys. Keep the legacy limit on JSON characters.
        internal static string SerializeSnapshot(MapBaseSnapshot snapshot)
        {
            return SerializeContract(snapshot);
        }

        internal static string SerializeChunk(MapWorldAssetChunkPage page)
        {
            return SerializeContract(page);
        }

        private static string SerializeContract<T>(T value)
        {
            using (MemoryStream output = new MemoryStream())
            {
                TypedJson(typeof(T)).WriteObject(output, value);
                byte[] bytes = output.GetBuffer();
                int length = checked((int)output.Length);
                const int limit = SnapshotCharacterLimit;
                if (length > limit && Encoding.UTF8.GetCharCount(bytes, 0, length) > limit)
                    throw new InvalidOperationException("The map snapshot exceeds the JSON limit.");
                return Encoding.UTF8.GetString(bytes, 0, length);
            }
        }

        // Snapshot sequence v1. The shell preserves all scalar and optional
        // fields. Array lengths and the final true record make partial reads
        // detectable even if a socket closes exactly on a line boundary.
        internal static void WriteSnapshotPages(Stream output, MapBaseSnapshot source)
        {
            MapBaseSnapshot header = source.PageHeader();
            var counts = new List<int> {
                source.TerrainCells == null ? 0 : source.TerrainCells.Count,
                source.TerrainSurfaceProfiles == null ? 0 : source.TerrainSurfaceProfiles.Count
            };
            if (source.Layers != null)
                foreach (var layer in source.Layers)
                    counts.Add(layer.Entities == null ? 0 : layer.Entities.Count);
            using (var writer = new SnapshotPages(output))
            {
                writer.Record(TypedJson(typeof(MapBaseSnapshot)), header);
                writer.Record(TypedJson(typeof(List<int>)), counts);
                writer.Array(source.TerrainCells, 512);
                writer.Array(source.TerrainSurfaceProfiles, 64);
                if (source.Layers != null)
                    foreach (var layer in source.Layers)
                        writer.Array(layer.Entities, 512);
                writer.Record(TypedJson(typeof(bool)), true);
            }
        }

        // Reuse one UTF-8 page instead of creating a single large UTF-16
        // response and a second copy of all bytes on the loopback server.
        private sealed class SnapshotPages : IDisposable
        {
            private readonly MemoryStream buffer = new MemoryStream(512 * 1024);
            private readonly Stream output;
            private long characters;
            internal SnapshotPages(Stream target) { output = target; }
            public void Dispose() { buffer.Dispose(); }

            internal void Record(DataContractJsonSerializer serializer, object data)
            {
                buffer.SetLength(0);
                serializer.WriteObject(buffer, data);
                int count = checked((int)buffer.Length);
                characters += Encoding.UTF8.GetCharCount(buffer.GetBuffer(), 0, count);
                if (characters > SnapshotCharacterLimit)
                    throw new InvalidOperationException("The map snapshot exceeds the JSON limit.");
                buffer.WriteByte(10);
                output.Write(buffer.GetBuffer(), 0, count + 1);
            }

            internal void Array<T>(List<T> items, int size)
            {
                if (items == null || items.Count == 0) return;
                var serializer = TypedJson(typeof(List<T>));
                for (int i = 0; i < items.Count; i += size)
                    Record(serializer, items.GetRange(i, Math.Min(size, items.Count - i)));
            }
        }
    }
}

