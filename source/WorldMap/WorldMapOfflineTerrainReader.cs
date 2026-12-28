using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed class OfflineTerrainLayout
    {
        internal long ScriptRowId;
        internal string RecordFingerprint;
        internal readonly List<string> ConversionWarnings = new List<string>();
        internal bool Converted;
        internal long Seed;
        internal int Padding;
        internal MapCellBounds SerializedBounds;
        internal MapCellBounds PlayableBounds;
        internal List<MapTerrainCell> Cells;
        internal List<MapTerrainCell> RenderCells;
    }

    // Reads the authoritative terrain layout saved by terrain_overworld.lua
    // through sm.terrainData.save. This is a read-only operation; it does not
    // attempt to regenerate the world from the seed.
    internal static class WorldMapOfflineTerrainReader
    {
        private const int OverworldId = 1;
        private static readonly object CacheSync = new object();
        private static CachedTerrainLayout cached;

        internal static OfflineTerrainLayout Read(
            string databasePath, CancellationToken cancellation)
        {
            string full = Path.GetFullPath(databasePath);
            FileInfo file = new FileInfo(full);
            CachedTerrainLayout previous;
            lock (CacheSync) previous = cached;
            if (previous != null && !previous.Layout.Converted && String.Equals(previous.Path, full,
                StringComparison.OrdinalIgnoreCase))
            {
                if (previous.Length == file.Length &&
                    previous.ModifiedTicks == file.LastWriteTimeUtc.Ticks)
                    return previous.Layout;
                try
                {
                    using (SqliteDatabase probe = SqliteDatabase.OpenReadOnly(full))
                    using (SqliteDatabase.SqliteStatement statement = probe.Prepare(
                        "SELECT data FROM ScriptData WHERE worldId=1 AND rowid=? LIMIT 1"))
                    {
                        statement.BindInt64(1, previous.Layout.ScriptRowId);
                        if (statement.Read())
                        {
                            string hash = WorldMapUtilities.Sha256(
                                statement.GetBlob(0));
                            if (String.Equals(hash,
                                previous.Layout.RecordFingerprint,
                                StringComparison.OrdinalIgnoreCase))
                            {
                                lock (CacheSync)
                                {
                                    previous.Length = file.Length;
                                    previous.ModifiedTicks =
                                        file.LastWriteTimeUtc.Ticks;
                                    cached = previous;
                                }
                                return previous.Layout;
                            }
                        }
                    }
                }
                catch (SqliteException)
                {
                    // Fall back to the structural scan below. A moved or
                    // replaced terrain row must never inherit the old layout.
                }
            }
            OfflineTerrainLayout match = null;
            using (SqliteDatabase database = SqliteDatabase.OpenReadOnly(full))
            {
                bool legacy = OfflineLegacyStorage.UsesChannels(database);
                using (SqliteDatabase.SqliteStatement statement = database.Prepare(
                    legacy ? "SELECT rowid,data FROM ScriptData WHERE worldId=1 AND channel=1 AND id=1 AND length(data)<=8388608" :
                    "SELECT rowid,data FROM ScriptData WHERE worldId=1 ORDER BY rowid"))
                while (statement.Read())
                {
                    cancellation.ThrowIfCancellationRequested();
                    byte[] raw = statement.GetBlob(1);
                    LuaTable root;
                    if (legacy) root = OfflineLegacyStorage.Terrain(raw, OverworldId);
                    else
                    {
                        try { root = LuaStorage.ParseScriptData(raw).Value as LuaTable; }
                        catch (Exception error)
                        {
                            if (error is OutOfMemoryException) throw;
                            continue;
                        }
                    }
                    if (!LooksLikeTerrain(root)) continue;
                    if (match != null)
                        throw new InvalidDataException(
                            "More than one authoritative Overworld terrain record was found.");
                    var conversion = root.Get("uid") == null ? OfflineLegacyTiles.Load(cancellation) : null;
                    match = Decode(statement.GetInt64(0), root, cancellation, conversion);
                    match.RecordFingerprint = WorldMapUtilities.Sha256(raw);
                    if (conversion != null)
                    {
                        match.Converted = true;
                        conversion.Report(match.ConversionWarnings);
                        string mapping = String.Join("|", conversion.Used.Select(pair =>
                            pair.Key.ToString(CultureInfo.InvariantCulture) + "=" + pair.Value));
                        match.RecordFingerprint = WorldMapUtilities.Sha256(System.Text.Encoding.UTF8.GetBytes(
                            "LEGACY-1|" + match.RecordFingerprint + "|" + mapping));
                    }
                }
            }
            if (match == null)
                throw new InvalidDataException(
                    "The selected save does not contain a supported Overworld terrain record.");
            lock (CacheSync)
            {
                cached = new CachedTerrainLayout
                {
                    Path = full, Length = file.Length,
                    ModifiedTicks = file.LastWriteTimeUtc.Ticks,
                    Layout = match
                };
            }
            return match;
        }

        private sealed class CachedTerrainLayout
        {
            internal string Path;
            internal long Length;
            internal long ModifiedTicks;
            internal OfflineTerrainLayout Layout;
        }

        private static bool LooksLikeTerrain(LuaTable root)
        {
            if (root == null || root.IsArray) return false;
            return root.Get("bounds") is LuaTable &&
                   ((root.Get("uid") is LuaTable && root.Get("xOffset") is LuaTable && root.Get("yOffset") is LuaTable) ||
                    (root.Get("uid") == null && root.Get("tileId") is LuaTable &&
                        root.Get("tileOffsetX") is LuaTable && root.Get("tileOffsetY") is LuaTable)) &&
                   root.Get("flags") is LuaTable &&
                   root.Get("rotation") is LuaTable &&
                   root.Get("elevation") is LuaTable &&
                   root.Get("cliffLevel") is LuaTable;
        }

        private static OfflineTerrainLayout Decode(
            long rowId, LuaTable root, CancellationToken cancellation, OfflineLegacyTiles conversion)
        {
            int version = Integer(root.Get("version") ?? 1, "terrain version");
            if (version != (conversion == null ? 2 : 1))
                throw new InvalidDataException(
                    "The save uses unsupported Overworld terrain version " +
                    version.ToString(CultureInfo.InvariantCulture) + ".");
            // Stock legacy bounds are 144 x 112. Only this exact padding
            // and playable grid pass the checks below when the field is absent.
            int padding = Integer(root.Get("padding") ?? 8, "terrain padding");
            if (padding < 0 || padding > 64)
                throw new InvalidDataException("The Overworld terrain padding is invalid.");
            LuaTable bounds = Table(root, "bounds");
            MapCellBounds serialized = new MapCellBounds
            {
                XMin = Integer(bounds.Get("xMin"), "terrain xMin"),
                XMax = Integer(bounds.Get("xMax"), "terrain xMax"),
                YMin = Integer(bounds.Get("yMin"), "terrain yMin"),
                YMax = Integer(bounds.Get("yMax"), "terrain yMax")
            };
            if (serialized.XMax < serialized.XMin || serialized.YMax < serialized.YMin)
                throw new InvalidDataException("The Overworld terrain bounds are inverted.");
            MapCellBounds playable = new MapCellBounds
            {
                XMin = serialized.XMin + padding,
                XMax = serialized.XMax - padding,
                YMin = serialized.YMin + padding,
                YMax = serialized.YMax - padding
            };
            if (playable.XMin != WorldMapContract.OverworldCellMinX ||
                playable.XMax != WorldMapContract.OverworldCellMaxX ||
                playable.YMin != WorldMapContract.OverworldCellMinY ||
                playable.YMax != WorldMapContract.OverworldCellMaxY)
                throw new InvalidDataException(
                    "The saved Overworld bounds do not match ScrapLab's supported 128 by 96 terrain grid.");

            LuaTable flags = Table(root, "flags");
            LuaTable uids = Table(root, conversion == null ? "uid" : "tileId");
            LuaTable xOffsets = Table(root, conversion == null ? "xOffset" : "tileOffsetX");
            LuaTable yOffsets = Table(root, conversion == null ? "yOffset" : "tileOffsetY");
            LuaTable rotations = Table(root, "rotation");
            LuaTable groups = root.Get("groupId") as LuaTable;
            LuaTable elevations = Table(root, "elevation");
            LuaTable cliffs = Table(root, "cliffLevel");
            int serializedWidth = serialized.XMax - serialized.XMin + 1;
            int serializedHeight = serialized.YMax - serialized.YMin + 1;
            List<MapTerrainCell> renderCells = new List<MapTerrainCell>(
                checked(serializedWidth * serializedHeight));
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);

            for (int y = serialized.YMin; y <= serialized.YMax; y++)
            {
                cancellation.ThrowIfCancellationRequested();
                LuaTable flagRow = Row(flags, y, "flags");
                LuaTable uidRow = Row(uids, y, "uid");
                LuaTable xRow = Row(xOffsets, y, "xOffset");
                LuaTable yRow = Row(yOffsets, y, "yOffset");
                LuaTable rotationRow = Row(rotations, y, "rotation");
                LuaTable groupRow = groups == null ? null : Row(groups, y, "groupId");
                for (int x = serialized.XMin; x <= serialized.XMax; x++)
                {
                    object tile = uidRow.Get(x);
                    LuaUserData uid = tile as LuaUserData;
                    string uuid = conversion != null ? conversion.Resolve(Integer(tile, "legacy tile")) :
                        uid != null && uid.Type == "Uuid" ? uid.Uuid : null;
                    if (String.IsNullOrWhiteSpace(uuid))
                        throw new InvalidDataException(CellMessage(x, y,
                            "has no valid terrain tile UUID"));
                    int rotation = Integer(rotationRow.Get(x), "terrain rotation");
                    if (rotation < 0 || rotation > 3)
                        throw new InvalidDataException(CellMessage(x, y,
                            "has an unsupported tile rotation"));
                    int offsetX = Integer(xRow.Get(x), "terrain X offset");
                    int offsetY = Integer(yRow.Get(x), "terrain Y offset");
                    if (offsetX < 0 || offsetY < 0 || offsetX > 255 || offsetY > 255)
                        throw new InvalidDataException(CellMessage(x, y,
                            "has an invalid source-tile offset"));
                    string key = x.ToString(CultureInfo.InvariantCulture) + ":" +
                        y.ToString(CultureInfo.InvariantCulture);
                    if (!keys.Add(key))
                        throw new InvalidDataException("The terrain cell grid contains a duplicate coordinate.");
                    string profile = SurfaceProfileId(uuid, offsetX, offsetY);
                    renderCells.Add(new MapTerrainCell
                    {
                        X = x,
                        Y = y,
                        TileUuid = uuid.ToLowerInvariant(),
                        OffsetX = offsetX,
                        OffsetY = offsetY,
                        Rotation = rotation,
                        Flags = Integer(flagRow.Get(x), "terrain flags"),
                        GroupId = groupRow == null ? 0 : Integer(groupRow.Get(x), "terrain group"),
                        SouthWest = Corner(elevations, cliffs, x, y),
                        SouthEast = Corner(elevations, cliffs, x + 1, y),
                        NorthWest = Corner(elevations, cliffs, x, y + 1),
                        NorthEast = Corner(elevations, cliffs, x + 1, y + 1),
                        SurfaceChunkRef = profile
                    });
                }
            }
            if (renderCells.Count != serializedWidth * serializedHeight)
                throw new InvalidDataException(
                    "The decoded padded Overworld terrain grid is incomplete.");
            List<MapTerrainCell> cells = renderCells.Where(cell =>
                cell.X >= playable.XMin && cell.X <= playable.XMax &&
                cell.Y >= playable.YMin && cell.Y <= playable.YMax).ToList();
            if (cells.Count != 128 * 96)
                throw new InvalidDataException(
                    "The decoded playable Overworld terrain grid is incomplete.");
            return new OfflineTerrainLayout
            {
                ScriptRowId = rowId,
                Seed = Integer64(root.Get("seed"), "terrain seed"),
                Padding = padding,
                SerializedBounds = serialized,
                PlayableBounds = playable,
                Cells = cells,
                RenderCells = renderCells
            };
        }

        internal static string SurfaceProfileId(string uuid, int offsetX, int offsetY)
        {
            return (uuid ?? String.Empty).ToLowerInvariant() + ":" +
                offsetX.ToString(CultureInfo.InvariantCulture) + ":" +
                offsetY.ToString(CultureInfo.InvariantCulture);
        }

        private static MapCornerSample Corner(
            LuaTable elevations, LuaTable cliffs, int x, int y)
        {
            return new MapCornerSample
            {
                Elevation = Number(Row(elevations, y, "elevation").Get(x),
                    "terrain elevation"),
                CliffLevel = Integer(Row(cliffs, y, "cliffLevel").Get(x),
                    "terrain cliff level")
            };
        }

        private static LuaTable Table(LuaTable root, string name)
        {
            LuaTable value = root.Get(name) as LuaTable;
            if (value == null)
                throw new InvalidDataException("The Overworld terrain record is missing " + name + ".");
            return value;
        }

        private static LuaTable Row(LuaTable table, int y, string name)
        {
            LuaTable row = table.Get(y) as LuaTable;
            if (row == null)
                throw new InvalidDataException("The Overworld " + name +
                    " table is missing row " + y.ToString(CultureInfo.InvariantCulture) + ".");
            return row;
        }

        private static int Integer(object value, string name)
        {
            double number = Number(value, name);
            if (number < Int32.MinValue || number > Int32.MaxValue ||
                Math.Abs(number - Math.Round(number)) > 0.000001)
                throw new InvalidDataException("The " + name + " value is not an integer.");
            return checked((int)Math.Round(number));
        }

        private static long Integer64(object value, string name)
        {
            double number = Number(value, name);
            if (number < Int64.MinValue || number > Int64.MaxValue ||
                Math.Abs(number - Math.Round(number)) > 0.000001)
                throw new InvalidDataException("The " + name + " value is not an integer.");
            return checked((long)Math.Round(number));
        }

        private static double Number(object value, string name)
        {
            double number;
            if (value is double) number = (double)value;
            else if (value is float) number = (float)value;
            else if (value is long) number = (long)value;
            else if (value is int) number = (int)value;
            else if (value is short) number = (short)value;
            else if (value is sbyte) number = (sbyte)value;
            else throw new InvalidDataException("The " + name + " value is missing or invalid.");
            if (Double.IsNaN(number) || Double.IsInfinity(number))
                throw new InvalidDataException("The " + name + " value is not finite.");
            return number;
        }

        private static string CellMessage(int x, int y, string message)
        {
            return "Terrain cell " + x.ToString(CultureInfo.InvariantCulture) + ", " +
                y.ToString(CultureInfo.InvariantCulture) + " " + message + ".";
        }
    }
}
