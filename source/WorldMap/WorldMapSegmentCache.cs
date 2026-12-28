using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ScrapLab.WorldMap
{
    // Phase 4X cache primitives.  Large asset scenes are deliberately not
    // serialized through JavaScriptSerializer: its complete object graph and
    // the former base64 wrapper dominated verified warm startup.
    internal static class WorldMapSegmentCache
    {
        // Version 11 adds stream-local references for repeated scene strings.
        private const int SceneFormatVersion = 11;
        private const int MaximumStringBytes = 4 * 1024 * 1024;
        private const int MaximumCollectionCount = 1000000;
        private const long MaximumSceneBytes = 192L * 1024L * 1024L;
        private static readonly byte[] SceneMagic =
            Encoding.ASCII.GetBytes("SLWMAS01");

        internal static string Root
        {
            get
            {
                string value = Environment.GetEnvironmentVariable(
                    "SCRAPLAB_WORLDMAP_CACHE");
                if (!String.IsNullOrWhiteSpace(value))
                    return Path.GetFullPath(value);
                return Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                    "ScrapLab", "WorldMap", "Cache");
            }
        }

        internal static string SegmentPath(string family, string key,
            string name)
        {
            string shortKey = WorldMapUtilities.Sha256(
                Encoding.UTF8.GetBytes(key ?? String.Empty)).Substring(0, 24);
            return Path.Combine(Root, family, shortKey, name);
        }

        // These are closed, typed cache records. Reading directly into the
        // declared DTOs avoids a second tree of dictionaries and boxed numbers.
        // Keep the on-disk JSON contract and the compressed/expanded byte limits.
        internal static void WriteJsonGzipAtomic(string path, object value)
        {
            WriteAtomic(path, delegate(Stream output)
            {
                using (GZipStream gzip = new GZipStream(output,
                    CompressionMode.Compress, true))
                    WorldMapSnapshotJson.TypedJson(value.GetType()).WriteObject(gzip, value);
            });
        }

        internal static T ReadJsonGzip<T>(string path, long maximumExpanded)
        {
            if (!File.Exists(path)) return default(T);
            using (FileStream input = OpenRead(path))
            using (GZipStream gzip = new GZipStream(input,
                CompressionMode.Decompress, false))
            using (MemoryStream expanded = new MemoryStream())
            {
                CopyBounded(gzip, expanded, maximumExpanded);
                expanded.Position = 0;
                return (T)WorldMapSnapshotJson.TypedJson(typeof(T)).ReadObject(expanded);
            }
        }

        internal static void WriteSceneAtomic(string path,
            MapWorldAssetScene scene)
        {
            if (scene == null) throw new ArgumentNullException("scene");
            WriteAtomic(path, delegate(Stream output)
            {
                using (GZipStream gzip = new GZipStream(output,
                    CompressionLevel.Fastest, true))
                // Keep primitive writes out of the compressor's inner loop.
                using (BufferedStream buffer = new BufferedStream(gzip, 64 * 1024))
                using (SceneWriter writer = new SceneWriter(buffer))
                {
                    writer.Write(SceneMagic);
                    writer.Write(SceneFormatVersion);
                    WriteScene(writer, scene);
                }
            });
        }

        internal static MapWorldAssetScene ReadScene(string path)
        {
            if (!File.Exists(path)) return null;
            FileInfo info = new FileInfo(path);
            if (info.Length <= 0 || info.Length > MaximumSceneBytes)
                throw new InvalidDataException(
                    "The world-asset cache segment has an unsafe size.");
            using (FileStream input = OpenRead(path))
            using (GZipStream gzip = new GZipStream(input,
                CompressionMode.Decompress, false))
            // Scene placements have many short fields. Inflate blocks rather
            // than entering GZipStream for each bool, integer and coordinate.
            using (BufferedStream buffer = new BufferedStream(gzip, 64 * 1024))
            using (SceneReader reader = new SceneReader(buffer))
            {
                byte[] magic = ReadExact(reader, SceneMagic.Length);
                for (int index = 0; index < magic.Length; index++)
                    if (magic[index] != SceneMagic[index])
                        throw new InvalidDataException(
                            "The world-asset cache segment has an invalid header.");
                if (reader.ReadInt32() != SceneFormatVersion)
                    throw new InvalidDataException(
                        "The world-asset cache segment uses an unsupported schema.");
                return ReadScene(reader);
            }
        }

        internal static MapWorldAssetScene CloneStatic(
            MapWorldAssetScene source)
        {
            if (source == null) return null;
            return new MapWorldAssetScene
            {
                SceneFingerprint = source.SceneFingerprint,
                CatalogFingerprint = source.CatalogFingerprint,
                TemplateCount = source.TemplateCount,
                TemplatePlacementCount = source.TemplatePlacementCount,
                PersistentHarvestableCount = 0,
                PersistentHarvestableCoordinateMatchCount = 0,
                SuppressedDroppedHarvestableCount = 0,
                ClutterCellCount = source.ClutterCellCount,
                MissingDefinitionCount = source.MissingDefinitionCount,
                UsedUuids = new List<string>(source.UsedUuids ??
                    new List<string>()),
                ClutterDefinitionIds = new List<string>(
                    source.ClutterDefinitionIds ?? new List<string>()),
                ClutterUuids = new List<string>(source.ClutterUuids ??
                    new List<string>()),
                ClutterNames = new List<string>(source.ClutterNames ??
                    new List<string>()),
                Warnings = new List<string>(source.Warnings ??
                    new List<string>()),
                // Templates are immutable after publication and intentionally
                // shared inside one process generation.
                Templates = source.Templates,
                Fires = null,
                PersistentCells = new Dictionary<string,
                    List<MapWorldAssetPlacement>>(StringComparer.Ordinal)
            };
        }

        // The scanner binds the current pose after merging the persistent
        // segment. Saving a derived copy here would duplicate every mechanism
        // on a warm scan. Leave all unrelated lists shared and immutable.
        private static Dictionary<string,List<MapWorldAssetPlacement>> PersistentObjects(MapWorldAssetScene source)
        {
            var result = new Dictionary<string,List<MapWorldAssetPlacement>>(StringComparer.Ordinal);
            if (source.PersistentCells == null) return result;
            if (source.ResolvedPoses == 0) return source.PersistentCells;
            foreach (var pair in source.PersistentCells)
            {
                var list = pair.Value;
                if (list.Exists(DerivedPose)) list = list.FindAll(p => !DerivedPose(p));
                if (list.Count > 0) result.Add(pair.Key,list);
            }
            return result;
        }

        private static bool DerivedPose(MapWorldAssetPlacement p)
        {
            return p != null && p.SourceKind == "KINEMATIC" && p.StableId != null &&
                p.StableId.StartsWith("world-asset:tile:", StringComparison.Ordinal);
        }

        internal static MapWorldAssetScene ExtractPersistent(
            MapWorldAssetScene source)
        {
            return new MapWorldAssetScene
            {
                SceneFingerprint = source.SceneFingerprint,
                CatalogFingerprint = source.CatalogFingerprint,
                PersistentHarvestableCount = source.PersistentHarvestableCount,
                PersistentHarvestableCoordinateMatchCount =
                    source.PersistentHarvestableCoordinateMatchCount,
                SuppressedDroppedHarvestableCount =
                    source.SuppressedDroppedHarvestableCount,
                MissingDefinitionCount = source.MissingDefinitionCount,
                UsedUuids = new List<string>(source.UsedUuids ??
                    new List<string>()),
                Warnings = new List<string>(),
                Templates = new Dictionary<string, MapWorldAssetTemplateCell>(
                    StringComparer.OrdinalIgnoreCase),
                Fires = source.Fires,
                PersistentCells = PersistentObjects(source),
                ClutterDefinitionIds = new List<string>(),
                ClutterUuids = new List<string>(),
                ClutterNames = new List<string>()
            };
        }

        internal static void MergePersistent(MapWorldAssetScene target,
            MapWorldAssetScene persistent)
        {
            if (target == null || persistent == null) return;
            // Browser chunks include save-owned placements, so the merged
            // scene must carry the save-generation fingerprint instead of the
            // immutable installed-scene key.
            if (!String.IsNullOrWhiteSpace(persistent.SceneFingerprint))
                target.SceneFingerprint = persistent.SceneFingerprint;
            target.PersistentHarvestableCount =
                persistent.PersistentHarvestableCount;
            target.PersistentHarvestableCoordinateMatchCount =
                persistent.PersistentHarvestableCoordinateMatchCount;
            target.SuppressedDroppedHarvestableCount =
                persistent.SuppressedDroppedHarvestableCount;
            target.MissingDefinitionCount = Math.Max(
                target.MissingDefinitionCount,
                persistent.MissingDefinitionCount);
            target.Fires = persistent.Fires;
            target.PersistentCells = persistent.PersistentCells ??
                new Dictionary<string, List<MapWorldAssetPlacement>>(
                    StringComparer.Ordinal);
            HashSet<string> used = new HashSet<string>(target.UsedUuids ??
                new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (string uuid in persistent.UsedUuids ?? new List<string>())
                used.Add(uuid);
            target.UsedUuids = new List<string>(used);
        }

        private static void WriteAtomic(string path, Action<Stream> writer)
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            string temporary = full + "." + Guid.NewGuid().ToString("N") +
                ".tmp";
            try
            {
                using (FileStream output = new FileStream(temporary,
                    FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    1024 * 1024, FileOptions.SequentialScan))
                {
                    writer(output);
                    output.Flush(true);
                }
                if (File.Exists(full))
                {
                    string backup = full + "." +
                        Guid.NewGuid().ToString("N") + ".swap";
                    try { File.Replace(temporary, full, backup); }
                    finally { if (File.Exists(backup)) File.Delete(backup); }
                }
                else File.Move(temporary, full);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static FileStream OpenRead(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
        }

        private static void CopyBounded(Stream input, Stream output,
            long maximum)
        {
            byte[] buffer = new byte[128 * 1024];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > maximum)
                    throw new InvalidDataException(
                        "A World Map cache segment exceeds its bounded size.");
                output.Write(buffer, 0, read);
            }
        }

        private static void WriteScene(SceneWriter writer,
            MapWorldAssetScene value)
        {
            WriteString(writer, WorldMapUtilities.Serialize(value.Fires));
            WriteString(writer, value.SceneFingerprint);
            WriteString(writer, value.CatalogFingerprint);
            writer.Write(value.TemplateCount);
            writer.Write(value.TemplatePlacementCount);
            writer.Write(value.PersistentHarvestableCount);
            writer.Write(value.PersistentHarvestableCoordinateMatchCount);
            writer.Write(value.SuppressedDroppedHarvestableCount);
            writer.Write(value.ClutterCellCount);
            writer.Write(value.MissingDefinitionCount);
            WriteStrings(writer, value.UsedUuids);
            WriteStrings(writer, value.ClutterDefinitionIds);
            WriteStrings(writer, value.ClutterUuids);
            WriteStrings(writer, value.ClutterNames);
            WriteStrings(writer, value.Warnings);
            Dictionary<string, MapWorldAssetTemplateCell> templates =
                value.Templates ?? new Dictionary<string,
                    MapWorldAssetTemplateCell>();
            WriteCount(writer, templates.Count);
            foreach (KeyValuePair<string, MapWorldAssetTemplateCell> pair in
                templates)
            {
                WriteString(writer, pair.Key);
                WriteTemplate(writer, pair.Value);
            }
            Dictionary<string, List<MapWorldAssetPlacement>> cells =
                value.PersistentCells ?? new Dictionary<string,
                    List<MapWorldAssetPlacement>>();
            WriteCount(writer, cells.Count);
            foreach (KeyValuePair<string, List<MapWorldAssetPlacement>> pair in
                cells)
            {
                WriteString(writer, pair.Key);
                List<MapWorldAssetPlacement> placements = pair.Value ??
                    new List<MapWorldAssetPlacement>();
                WriteCount(writer, placements.Count);
                foreach (MapWorldAssetPlacement placement in placements)
                    WritePlacement(writer, placement);
            }
        }

        private static MapWorldAssetScene ReadScene(SceneReader reader)
        {
            MapWorldAssetScene value = new MapWorldAssetScene
            {
                Fires = WorldMapUtilities.CreateSerializer().Deserialize<MapSavedFireState>(ReadString(reader)),
                SceneFingerprint = ReadString(reader),
                CatalogFingerprint = ReadString(reader),
                TemplateCount = reader.ReadInt32(),
                TemplatePlacementCount = reader.ReadInt32(),
                PersistentHarvestableCount = reader.ReadInt32(),
                PersistentHarvestableCoordinateMatchCount = reader.ReadInt32(),
                SuppressedDroppedHarvestableCount = reader.ReadInt32(),
                ClutterCellCount = reader.ReadInt32(),
                MissingDefinitionCount = reader.ReadInt32(),
                UsedUuids = ReadStrings(reader),
                ClutterDefinitionIds = ReadStrings(reader),
                ClutterUuids = ReadStrings(reader),
                ClutterNames = ReadStrings(reader),
                Warnings = ReadStrings(reader),
                Templates = new Dictionary<string,
                    MapWorldAssetTemplateCell>(StringComparer.OrdinalIgnoreCase),
                PersistentCells = new Dictionary<string,
                    List<MapWorldAssetPlacement>>(StringComparer.Ordinal)
            };
            int templateCount = ReadCount(reader);
            for (int index = 0; index < templateCount; index++)
                value.Templates.Add(ReadString(reader), ReadTemplate(reader));
            int cellCount = ReadCount(reader);
            for (int index = 0; index < cellCount; index++)
            {
                string key = ReadString(reader);
                int placementCount = ReadCount(reader);
                List<MapWorldAssetPlacement> placements =
                    new List<MapWorldAssetPlacement>(placementCount);
                for (int item = 0; item < placementCount; item++)
                    placements.Add(ReadPlacement(reader));
                value.PersistentCells.Add(key, placements);
            }
            return value;
        }

        private static void WriteTemplate(SceneWriter writer,
            MapWorldAssetTemplateCell value)
        {
            writer.Write(value != null);
            if (value == null) return;
            WriteString(writer, value.Key);
            WriteString(writer, value.TileUuid);
            writer.Write(value.OffsetX);
            writer.Write(value.OffsetY);
            WriteString(writer, WorldMapUtilities.Serialize(value.Effects));
            WriteString(writer, value.Clutter);
            WriteDictionary(writer, value.ClutterCounts);
            List<MapWorldAssetTemplatePlacement> placements = value.Placements ??
                new List<MapWorldAssetTemplatePlacement>();
            WriteCount(writer, placements.Count);
            foreach (MapWorldAssetTemplatePlacement placement in placements)
                WriteTemplatePlacement(writer, placement);
        }

        private static MapWorldAssetTemplateCell ReadTemplate(
            SceneReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            MapWorldAssetTemplateCell value = new MapWorldAssetTemplateCell
            {
                Key = ReadString(reader), TileUuid = ReadString(reader),
                OffsetX = reader.ReadInt32(), OffsetY = reader.ReadInt32(),
                Effects = WorldMapUtilities.CreateSerializer().Deserialize<List<MapEffectNode>>(ReadString(reader)),
                Clutter = ReadString(reader),
                ClutterCounts = ReadIntDictionary(reader),
                Placements = new List<MapWorldAssetTemplatePlacement>()
            };
            int count = ReadCount(reader);
            for (int index = 0; index < count; index++)
                value.Placements.Add(ReadTemplatePlacement(reader));
            return value;
        }

        private static void WriteTemplatePlacement(SceneWriter writer,
            MapWorldAssetTemplatePlacement value)
        {
            writer.Write(value != null); if (value == null) return;
            WriteCommon(writer, value.SourceId, value.Uuid, value.DefinitionId,
                value.Name, value.ContextName, value.Family, value.SourceKind,
                value.Source, value.Position, value.Rotation, value.Scale,
                value.Color, value.ColorMap, value.VisualOffset,
                value.VisualWidth, value.VisualDepth, value.VisualHeight,
                value.VisualShapeCount, value.VisualExpectedShapeCount,
                value.VisualPublishedShapeCount, value.VisualUnresolvedShapeCount,
                value.Proxy);
            WriteVector(writer, value.ElevationAnchor);
            writer.Write(value.PrefabDepth);
            writer.Write(value.DecalLayer);
            writer.Write(value.Conditions != null);
            if (value.Conditions != null) WriteStrings(writer, value.Conditions);
            writer.Write(value.Motion != null);
            if (value.Motion != null)
            {
                WriteString(writer, value.Motion.Tag);
                WriteString(writer, value.Motion.Name);
                WriteString(writer, value.Motion.Parent);
                writer.Write(value.Motion.Offsets.Length);
                for (int i=0; i<value.Motion.Offsets.Length; i++)
                {
                    WriteVector(writer,value.Motion.Offsets[i]);
                    WriteQuaternion(writer,value.Motion.Rotations[i]);
                }
            }
        }

        private static MapWorldAssetTemplatePlacement ReadTemplatePlacement(
            SceneReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            Common value = ReadCommon(reader);
            return new MapWorldAssetTemplatePlacement
            {
                SourceId = value.Id, Uuid = value.Uuid,
                DefinitionId = value.DefinitionId, Name = value.Name,
                ContextName = value.ContextName, Family = value.Family,
                SourceKind = value.SourceKind, Source = value.Source,
                Position = value.Position, Rotation = value.Rotation,
                Scale = value.Scale, Color = value.Color,
                ColorMap = value.ColorMap, VisualOffset = value.VisualOffset,
                VisualWidth = value.VisualWidth,
                VisualDepth = value.VisualDepth,
                VisualHeight = value.VisualHeight,
                VisualShapeCount = value.VisualShapeCount,
                VisualExpectedShapeCount = value.VisualExpectedShapeCount,
                VisualPublishedShapeCount = value.VisualPublishedShapeCount,
                VisualUnresolvedShapeCount = value.VisualUnresolvedShapeCount,
                Proxy = value.Proxy, ElevationAnchor = ReadVector(reader),
                PrefabDepth = reader.ReadInt32(), DecalLayer = reader.ReadInt32(),
                Conditions = reader.ReadBoolean() ? ReadStrings(reader).ToArray() : null,
                Motion = reader.ReadBoolean() ? ReadMotion(reader) : null
            };
        }

        private static OfflineMechanism ReadMotion(SceneReader reader)
        {
            string tag=ReadString(reader), name=ReadString(reader), parent=ReadString(reader);
            int n=ReadCount(reader);
            if (n>OfflineMechanism.NodeLimit || tag != null && tag.Length>256 ||
                name != null && name.Length > 256 || parent != null && parent.Length > 256)
                throw new InvalidDataException("Invalid cached motion path.");
            var path=new OfflineMechanism { Tag=tag, Name=name, Parent=parent,
                Offsets=new MapVector3[n], Rotations=new MapQuaternion[n] };
            for (int i=0; i<n; i++)
            {
                path.Offsets[i]=ReadVector(reader);
                path.Rotations[i]=ReadQuaternion(reader);
                if (path.Offsets[i] == null || path.Rotations[i] == null)
                    throw new InvalidDataException("Incomplete cached motion path.");
            }
            return path;
        }

        private static void WritePlacement(SceneWriter writer,
            MapWorldAssetPlacement value)
        {
            writer.Write(value != null); if (value == null) return;
            WriteCommon(writer, value.StableId, value.Uuid, value.DefinitionId,
                value.Name, value.ContextName, value.Family, value.SourceKind,
                value.Source, value.Position, value.Rotation, value.Scale,
                value.Color, value.ColorMap, value.VisualOffset,
                value.VisualWidth, value.VisualDepth, value.VisualHeight,
                value.VisualShapeCount, value.VisualExpectedShapeCount,
                value.VisualPublishedShapeCount, value.VisualUnresolvedShapeCount,
                value.Proxy);
            writer.Write(value.CellX); writer.Write(value.CellY);
            writer.Write(value.SourceEntityId);
            writer.Write(value.JointLength);
            WriteVector(writer, value.TextureGridOrigin);
            writer.Write(value.DecalLayer);
        }

        private static MapWorldAssetPlacement ReadPlacement(SceneReader reader)
        {
            if (!reader.ReadBoolean()) return null;
            Common value = ReadCommon(reader);
            return new MapWorldAssetPlacement
            {
                StableId = value.Id, Uuid = value.Uuid,
                DefinitionId = value.DefinitionId, Name = value.Name,
                ContextName = value.ContextName, Family = value.Family,
                SourceKind = value.SourceKind, Source = value.Source,
                Position = value.Position, Rotation = value.Rotation,
                Scale = value.Scale, Color = value.Color,
                ColorMap = value.ColorMap, VisualOffset = value.VisualOffset,
                VisualWidth = value.VisualWidth,
                VisualDepth = value.VisualDepth,
                VisualHeight = value.VisualHeight,
                VisualShapeCount = value.VisualShapeCount,
                VisualExpectedShapeCount = value.VisualExpectedShapeCount,
                VisualPublishedShapeCount = value.VisualPublishedShapeCount,
                VisualUnresolvedShapeCount = value.VisualUnresolvedShapeCount,
                Proxy = value.Proxy, CellX = reader.ReadInt32(),
                CellY = reader.ReadInt32(), SourceEntityId = reader.ReadInt64(),
                JointLength = reader.ReadDouble(),
                TextureGridOrigin = ReadVector(reader), DecalLayer = reader.ReadInt32()
            };
        }

        private static void WriteCommon(SceneWriter writer, string id,
            string uuid, string definitionId, string name, string contextName,
            string family, string sourceKind, string source, MapVector3 position,
            MapQuaternion rotation, MapVector3 scale, string color,
            Dictionary<string, string> colorMap, MapVector3 visualOffset,
            double visualWidth, double visualDepth, double visualHeight,
            int shapeCount, int expectedCount, int publishedCount,
            int unresolvedCount, bool proxy)
        {
            WriteString(writer, id); writer.Shared(uuid);
            writer.Shared(definitionId); writer.Shared(name);
            writer.Shared(contextName); writer.Shared(family);
            writer.Shared(sourceKind); writer.Shared(source);
            WriteVector(writer, position); WriteQuaternion(writer, rotation);
            WriteVector(writer, scale); writer.Shared(color);
            WriteDictionary(writer, colorMap); WriteVector(writer, visualOffset);
            writer.Write(visualWidth); writer.Write(visualDepth);
            writer.Write(visualHeight); writer.Write(shapeCount);
            writer.Write(expectedCount); writer.Write(publishedCount);
            writer.Write(unresolvedCount); writer.Write(proxy);
        }

        private static Common ReadCommon(SceneReader reader)
        {
            return new Common
            {
                Id = ReadString(reader), Uuid = reader.Shared(),
                DefinitionId = reader.Shared(), Name = reader.Shared(),
                ContextName = reader.Shared(), Family = reader.Shared(),
                SourceKind = reader.Shared(), Source = reader.Shared(),
                Position = ReadVector(reader), Rotation = ReadQuaternion(reader),
                Scale = ReadVector(reader), Color = reader.Shared(),
                ColorMap = ReadStringDictionary(reader),
                VisualOffset = ReadVector(reader),
                VisualWidth = reader.ReadDouble(),
                VisualDepth = reader.ReadDouble(),
                VisualHeight = reader.ReadDouble(),
                VisualShapeCount = reader.ReadInt32(),
                VisualExpectedShapeCount = reader.ReadInt32(),
                VisualPublishedShapeCount = reader.ReadInt32(),
                VisualUnresolvedShapeCount = reader.ReadInt32(),
                Proxy = reader.ReadBoolean()
            };
        }

        private static void WriteVector(SceneWriter writer, MapVector3 value)
        {
            writer.Write(value != null); if (value == null) return;
            writer.Write(value.X); writer.Write(value.Y); writer.Write(value.Z);
        }
        private static MapVector3 ReadVector(SceneReader reader)
        {
            return !reader.ReadBoolean() ? null : new MapVector3
            { X = reader.ReadDouble(), Y = reader.ReadDouble(), Z = reader.ReadDouble() };
        }
        private static void WriteQuaternion(SceneWriter writer,
            MapQuaternion value)
        {
            writer.Write(value != null); if (value == null) return;
            writer.Write(value.X); writer.Write(value.Y); writer.Write(value.Z);
            writer.Write(value.W);
        }
        private static MapQuaternion ReadQuaternion(SceneReader reader)
        {
            return !reader.ReadBoolean() ? null : new MapQuaternion
            { X = reader.ReadDouble(), Y = reader.ReadDouble(),
                Z = reader.ReadDouble(), W = reader.ReadDouble() };
        }

        private static void WriteStrings(SceneWriter writer,
            IList<string> values)
        {
            values = values ?? new List<string>(); WriteCount(writer, values.Count);
            foreach (string value in values) WriteString(writer, value);
        }
        private static List<string> ReadStrings(SceneReader reader)
        {
            int count = ReadCount(reader); List<string> values = new List<string>(count);
            for (int index = 0; index < count; index++) values.Add(ReadString(reader));
            return values;
        }
        private static void WriteDictionary(SceneWriter writer,
            IDictionary<string, string> values)
        {
            values = values ?? new Dictionary<string, string>();
            WriteCount(writer, values.Count);
            foreach (KeyValuePair<string, string> pair in values)
            { writer.Shared(pair.Key); writer.Shared(pair.Value); }
        }
        private static Dictionary<string, string> ReadStringDictionary(
            SceneReader reader)
        {
            int count = ReadCount(reader); Dictionary<string, string> values =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < count; index++)
                values[reader.Shared()] = reader.Shared();
            return values;
        }
        private static void WriteDictionary(SceneWriter writer,
            IDictionary<string, int> values)
        {
            values = values ?? new Dictionary<string, int>();
            WriteCount(writer, values.Count);
            foreach (KeyValuePair<string, int> pair in values)
            { WriteString(writer, pair.Key); writer.Write(pair.Value); }
        }
        private static Dictionary<string, int> ReadIntDictionary(
            SceneReader reader)
        {
            int count = ReadCount(reader); Dictionary<string, int> values =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < count; index++)
                values[ReadString(reader)] = reader.ReadInt32();
            return values;
        }

        // A scene repeats the same registry text across large numbers of
        // placements. Store short repeated fields once per stream. Strings
        // are immutable. No dictionary or map record is shared or interned.
        private static bool CanShare(string value, int count)
        {
            return value != null && value.Length <= 512 && count < 32768;
        }

        private sealed class SceneWriter : BinaryWriter
        {
            private readonly Dictionary<string, int> keys =
                new Dictionary<string, int>(StringComparer.Ordinal);

            internal readonly byte[] Scratch = new byte[1024];
            internal SceneWriter(Stream stream) : base(stream, Encoding.UTF8, true) { }

            internal void Shared(string value)
            {
                int index;
                if (value != null && keys.TryGetValue(value, out index))
                {
                    Write(-2-index);
                    return;
                }
                WriteString(this, value);
                if (CanShare(value, keys.Count)) keys.Add(value, keys.Count);
            }
        }

        private sealed class SceneReader : BinaryReader
        {
            private readonly List<string> values = new List<string>();

            internal readonly byte[] Scratch = new byte[1024];
            internal SceneReader(Stream stream) : base(stream, Encoding.UTF8, true) { }

            internal string Shared()
            {
                int length = ReadInt32();
                if (length < -1)
                {
                    int index = -2-length;
                    if (index >= values.Count)
                        throw new InvalidDataException("Invalid cached string reference.");
                    return values[index];
                }
                string value = ReadLiteral(this, length);
                if (CanShare(value, values.Count)) values.Add(value);
                return value;
            }
        }

        private static void WriteString(SceneWriter writer, string value)
        {
            if (value == null) { writer.Write(-1); return; }
            // UTF-8 takes at most three bytes per UTF-16 code unit.
            if (value.Length <= writer.Scratch.Length / 3)
            {
                int length = Encoding.UTF8.GetBytes(value, 0, value.Length, writer.Scratch, 0);
                writer.Write(length);
                if (length != 0) writer.Write(writer.Scratch, 0, length);
                return;
            }
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            if (bytes.Length > MaximumStringBytes)
                throw new InvalidDataException("A cached string is too large.");
            writer.Write(bytes.Length); writer.Write(bytes);
        }
        private static string ReadString(SceneReader reader)
        {
            return ReadLiteral(reader, reader.ReadInt32());
        }
        private static string ReadLiteral(SceneReader reader, int length)
        {
            if (length == -1) return null;
            if (length < 0 || length > MaximumStringBytes)
                throw new InvalidDataException("A cached string is too large.");
            if (length == 0) return String.Empty;
            if (length > reader.Scratch.Length) return Encoding.UTF8.GetString(ReadExact(reader, length));
            for (int offset = 0; offset < length;)
            {
                int n = reader.Read(reader.Scratch, offset, length - offset);
                if (n == 0) throw new EndOfStreamException();
                offset += n;
            }
            return Encoding.UTF8.GetString(reader.Scratch, 0, length);
        }
        private static byte[] ReadExact(SceneReader reader, int length)
        {
            byte[] value = reader.ReadBytes(length);
            if (value.Length != length) throw new EndOfStreamException();
            return value;
        }
        private static void WriteCount(SceneWriter writer, int value)
        {
            if (value < 0 || value > MaximumCollectionCount)
                throw new InvalidDataException("A cached collection is too large.");
            writer.Write(value);
        }
        private static int ReadCount(SceneReader reader)
        {
            int value = reader.ReadInt32();
            if (value < 0 || value > MaximumCollectionCount)
                throw new InvalidDataException("A cached collection is too large.");
            return value;
        }

        private struct Common
        {
            internal string Id, Uuid, DefinitionId, Name, ContextName, Family,
                SourceKind, Source, Color;
            internal MapVector3 Position, Scale, VisualOffset;
            internal MapQuaternion Rotation;
            internal Dictionary<string, string> ColorMap;
            internal double VisualWidth, VisualDepth, VisualHeight;
            internal int VisualShapeCount, VisualExpectedShapeCount,
                VisualPublishedShapeCount, VisualUnresolvedShapeCount;
            internal bool Proxy;
        }
    }
}
