using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ScrapLab.WorldMap
{
    // SLP1 supplements the public JSON page. Double precision is essential
    // for rotated anchors on half-open chunk boundaries. The table is local
    // to a page so retries and parallel world visits remain independent.
    internal sealed class WorldPlacementPage
    {
        private readonly Dictionary<string, ushort> index =
            new Dictionary<string, ushort>(StringComparer.Ordinal);
        private readonly List<string> strings = new List<string>();
        private readonly MemoryStream buffer;
        private readonly BinaryWriter output;

        private WorldPlacementPage(int count)
        {
            buffer = new MemoryStream(1024 + 224 * count);
            output = new BinaryWriter(buffer, Encoding.UTF8, true);
        }

        internal static Tuple<long, Action<Stream>> Encode(MapWorldAssetChunkPage page)
        {
            if (page == null || !page.Success || page.Placements == null ||
                page.Placements.Count > WorldAssetChunkService.PageSize) return null;
            var encoder = new WorldPlacementPage(page.Placements.Count);
            encoder.Write(page);
            byte[] bytes = encoder.buffer.GetBuffer();
            int count = checked((int)encoder.buffer.Length);
            encoder.output.Dispose();
            encoder.buffer.Dispose();
            return Tuple.Create((long)count, new Action<Stream>(s => s.Write(bytes, 0, count)));
        }

        private void Text(string value)
        {
            if (value == null) { output.Write(UInt16.MaxValue); return; }
            ushort i;
            if (!index.TryGetValue(value, out i))
            {
                if (strings.Count >= UInt16.MaxValue) throw new InvalidDataException("Too many placement strings.");
                index.Add(value, i = (ushort)strings.Count);
                strings.Add(value);
            }
            output.Write(i);
        }

        private void Vector(MapVector3 v)
        {
            output.Write(v.X); output.Write(v.Y); output.Write(v.Z);
        }

        private void Write(MapWorldAssetChunkPage page)
        {
            output.Write(0x31504c53);
            output.Write(0);
            output.Write(page.Placements.Count);
            foreach (var p in page.Placements)
            {
                int mask = (p.Proxy ? 1 : 0) | (p.Position != null ? 2 : 0) |
                    (p.Rotation != null ? 4 : 0) | (p.Scale != null ? 8 : 0) |
                    (p.VisualOffset != null ? 16 : 0) | (p.TextureGridOrigin != null ? 32 : 0) |
                    (p.ColorMap != null ? 64 : 0) | (p.JointLength != 0 ? 128 : 0) |
                    (p.VisualWidth != 0 || p.VisualDepth != 0 || p.VisualHeight != 0 ? 256 : 0) |
                    (p.VisualShapeCount != 0 || p.VisualExpectedShapeCount != 0 ||
                        p.VisualPublishedShapeCount != 0 || p.VisualUnresolvedShapeCount != 0 ? 512 : 0);
                output.Write((ushort)mask);
                Text(p.StableId); Text(p.Uuid); Text(p.DefinitionId); Text(p.Name); Text(p.ContextName);
                Text(p.Family); Text(p.SourceKind); Text(p.Source); Text(p.Color);
                output.Write(p.CellX); output.Write(p.CellY); output.Write(p.DecalLayer);
                output.Write(p.SourceEntityId);
                if (p.Position != null) Vector(p.Position);
                if (p.Rotation != null)
                {
                    output.Write(p.Rotation.X); output.Write(p.Rotation.Y);
                    output.Write(p.Rotation.Z); output.Write(p.Rotation.W);
                }
                if (p.Scale != null) Vector(p.Scale);
                if (p.VisualOffset != null) Vector(p.VisualOffset);
                if (p.TextureGridOrigin != null) Vector(p.TextureGridOrigin);
                if (p.ColorMap != null)
                {
                    output.Write(checked((ushort)p.ColorMap.Count));
                    foreach (var pair in p.ColorMap) { Text(pair.Key); Text(pair.Value); }
                }
                if ((mask & 128) != 0) output.Write(p.JointLength);
                if ((mask & 256) != 0)
                {
                    output.Write(p.VisualWidth); output.Write(p.VisualDepth); output.Write(p.VisualHeight);
                }
                if ((mask & 512) != 0)
                {
                    output.Write(p.VisualShapeCount); output.Write(p.VisualExpectedShapeCount);
                    output.Write(p.VisualPublishedShapeCount); output.Write(p.VisualUnresolvedShapeCount);
                }
            }
            int offset = checked((int)buffer.Position);
            buffer.Position = 4;
            output.Write(offset);
            buffer.Position = offset;
            // Encode the rarely changing metadata as JSON. A single UTF-8
            // decode of the table avoids thousands of TextDecoder calls.
            string metadata = WorldMapUtilities.Serialize(new {
                page.Success, page.Error, page.SchemaVersion, page.SceneFingerprint, page.ChunkId,
                page.OriginX, page.OriginY, page.ChunkSize, page.Detail, page.PageIndex,
                page.PageCount, page.PageSize, page.ExpectedCount, page.Complete,
                page.ContentHash, page.PageHash, page.FamilyCounts
            });
            byte[] header = Encoding.UTF8.GetBytes(metadata);
            output.Write(header.Length);
            output.Write(header);
            output.Write(strings.Count);
            foreach (string s in strings) output.Write(s.Length);
            output.Write(Encoding.UTF8.GetBytes(String.Concat(strings)));
            if (buffer.Length > 32 * 1024 * 1024) throw new InvalidDataException("Oversized placement page.");
        }
    }
}
