using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Distinguish tile cell offsets (64 m) from crops within a source cell (16 m).
    internal sealed class OfflineTileSection
    {
        internal string Uuid;
        internal int X, Y, OffsetX, OffsetY, Rotation, Group;
        internal int FromX, FromY, ToX, ToY, ToZ, Width = 4, Height = 4, Levels = 16;
        internal bool Pocket, Cave;

        internal static OfflineTileSection Decode(int x, int y, int packed, bool pocket, string uuid)
        {
            var part = new OfflineTileSection { Uuid = uuid, X = x, Y = y, Pocket = pocket, Cave = !pocket };
            if (pocket)
            {
                part.ToX = packed >> 8 & 3; part.ToY = packed >> 10 & 3;
                part.ToZ = packed >> 12 & 15;
                part.Width = 1 + (packed >> 16 & 3); part.Height = 1 + (packed >> 18 & 3);
                part.Levels = 1 + (packed >> 20 & 15);
                part.FromX = packed >> 24 & 3; part.FromY = packed >> 26 & 3;
                part.Rotation = packed >> 28 & 3;
            }
            else
            {
                part.ToZ = packed >> 8 & 15;
                part.Levels = 1 + (packed >> 12 & 15);
                part.OffsetX = packed >> 16 & 3; part.OffsetY = packed >> 18 & 3;
                part.Rotation = packed >> 20 & 3;
            }
            return part;
        }

        // Positions rotate about the source rectangle. Discrete sample indices use
        // size - 1 to rotate about the same centre without dropping an edge.
        internal void Rotate(double x, double y, double unit, double edge, out double rx, out double ry)
        {
            x -= FromX * unit;
            y -= FromY * unit;
            switch (Rotation)
            {
                case 1: rx = Height * unit - edge - y; ry = x; break;
                case 2: rx = Width * unit - edge - x; ry = Height * unit - edge - y; break;
                case 3: rx = y; ry = Width * unit - edge - x; break;
                default: rx = x; ry = y; break;
            }
            rx += ToX * unit; ry += ToY * unit;
        }
    }

    internal sealed class OfflineWorldLayout
    {
        internal OfflineDestination World;
        internal bool DarkFloor;
        internal MapCellBounds Bounds;
        internal readonly List<OfflineTileSection> Sections = new List<OfflineTileSection>();
        internal readonly List<string> Warnings = new List<string>();
        internal readonly Dictionary<int, MapTerrainCell> Cells = new Dictionary<int, MapTerrainCell>();
        internal LuaTable Tunnels;
        internal int Unresolved;

        internal static int Key(int x, int y) { return (x << 16) | (y & 65535); }

        private static int Integer(object value)
        {
            if (!(value is int || value is long || value is double || value is float))
                throw new InvalidDataException("Invalid saved grid coordinate.");
            double n = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (n != Math.Truncate(n) || n < Int32.MinValue || n > Int32.MaxValue)
                throw new InvalidDataException("Invalid saved grid value.");
            return (int)n;
        }

        private static string Uuid(object value)
        {
            var user = value as LuaUserData;
            string text = user == null ? value as string : user.Uuid;
            Guid id;
            return Guid.TryParse(text, out id) && id != Guid.Empty ? id.ToString("D") : null;
        }

        private static object Grid(LuaTable layout, string key, int x, int y)
        {
            var table = layout.Get(key) as LuaTable;
            var row = table == null ? null : table.Get(y) as LuaTable;
            return row == null ? null : row.Get(x);
        }

        private void Append(OfflineTileSection part, CompiledTerrainTileCatalog catalog)
        {
            if (Sections.Count >= 32768) throw new InvalidDataException("Too many terrain sections.");
            CompiledTerrainTileSource source;
            if (String.IsNullOrEmpty(part.Uuid) || !catalog.Sources.TryGetValue(part.Uuid, out source) ||
                part.Rotation < 0 || part.Rotation > 3 || part.OffsetX < 0 || part.OffsetX >= source.Width ||
                part.OffsetY < 0 || part.OffsetY >= source.Height)
            {
                Unresolved++;
                return;
            }
            Sections.Add(part);
            MapTerrainCell cell = Cells[Key(part.X, part.Y)];
            if (cell.TileUuid == String.Empty)
            {
                cell.TileUuid = part.Uuid; cell.OffsetX = part.OffsetX; cell.OffsetY = part.OffsetY;
                cell.Rotation = part.Rotation; cell.GroupId = part.Group;
            }
        }

        private void Layer(LuaTable index, LuaTable list, int x, int y,
            bool pocket, CompiledTerrainTileCatalog catalog)
        {
            if (list == null || list.Count == 0) return;
            if (index == null || list.Count > 512)
                throw new InvalidDataException("Invalid layered terrain table.");
            foreach (var item in list.Entries)
            {
                int packed = Integer(item.Value);
                string tile = Uuid(index.Get(packed & 255));
                Append(OfflineTileSection.Decode(x, y, packed, pocket, tile), catalog);
            }
        }

        private void Populate(LuaTable data, CompiledTerrainTileCatalog catalog, CancellationToken token)
        {
            var bounds = data.Get("bounds") as LuaTable;
            // Early warehouses save only a list of tiles at origin. Binning
            // the placements and bodies expands the view to their actual bounds.
            if (bounds == null && !(World.Kind == "warehouse" && data.Get("tiles") is LuaTable))
                throw new InvalidDataException("This world has no saved grid bounds.");
            Bounds = bounds == null ? new MapCellBounds() : new MapCellBounds
            {
                XMin = Integer(bounds.Get("xMin")), XMax = Integer(bounds.Get("xMax")),
                YMin = Integer(bounds.Get("yMin")), YMax = Integer(bounds.Get("yMax"))
            };
            if (Bounds.XMin < -256 || Bounds.XMax > 255 || Bounds.YMin < -256 || Bounds.YMax > 255 ||
                Bounds.XMin > Bounds.XMax || Bounds.YMin > Bounds.YMax ||
                (Bounds.XMax - Bounds.XMin + 1) * (Bounds.YMax - Bounds.YMin + 1) > 16384)
                throw new InvalidDataException("This world's saved bounds exceed the supported grid.");
            var tiles = data.Get("tileList") as LuaTable;
            Tunnels = data.Get("tunnels") as LuaTable;
            for (int y = Bounds.YMin; y <= Bounds.YMax; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = Bounds.XMin; x <= Bounds.XMax; x++)
                {
                    EnsureCell(x, y);
                    string uuid = Uuid(Grid(data, "uid", x, y));
                    if (uuid != null)
                    {
                        Append(new OfflineTileSection {
                            X = x, Y = y, Uuid = uuid, Rotation = Integer(Grid(data, "rotation", x, y) ?? 0),
                            OffsetX = Integer(Grid(data, "xOffset", x, y) ?? 0),
                            OffsetY = Integer(Grid(data, "yOffset", x, y) ?? 0),
                            Group = Integer(Grid(data, "groupId", x, y) ?? 0)
                        }, catalog);
                    }
                    Layer(tiles, Grid(data, "caves", x, y) as LuaTable, x, y, false, catalog);
                    Layer(tiles, Grid(data, "pockets", x, y) as LuaTable, x, y, true, catalog);
                }
            }
            var rooms = data.Get("tiles") as LuaTable;
            if (rooms != null && World.Kind == "warehouse")
            {
                EnsureCell(0, 0);
                foreach (var item in rooms.Entries)
                {
                    string label = item.Value as string;
                    if (label != null && label.IndexOf("DarkFloor", StringComparison.OrdinalIgnoreCase) >= 0)
                        DarkFloor = true;
                    string uuid = Uuid(item.Key);
                    if (uuid == null && (item.Key is long || item.Key is int) && label != null && label.Length < 256)
                    {
                        // The label is only compared with registered files, never opened.
                        foreach (var source in catalog.Sources.Values)
                        {
                            if (String.Equals(Path.GetFileName(Path.GetDirectoryName(source.Path)), "DungeonTiles",
                                    StringComparison.OrdinalIgnoreCase) &&
                                String.Equals("$SURVIVAL_DATA/DungeonTiles/" + Path.GetFileName(source.Path),
                                    label, StringComparison.OrdinalIgnoreCase))
                            {
                                uuid = source.Uuid;
                                break;
                            }
                        }
                    }
                    Append(new OfflineTileSection { Uuid = uuid }, catalog);
                }
            }
            if (Unresolved > 0) Warnings.Add(Unresolved + " terrain sections have no matching installed source.");
        }

        internal MapTerrainCell EnsureCell(int x, int y)
        {
            int key = Key(x, y);
            MapTerrainCell cell;
            if (Cells.TryGetValue(key, out cell)) return cell;
            if (Math.Abs((long)x) > 8191 || Math.Abs((long)y) > 8191 || Cells.Count >= 32768)
                throw new InvalidDataException("Interior placement exceeds the supported grid.");
            var flat = new MapCornerSample();
            cell = new MapTerrainCell
            {
                X = x, Y = y, TileUuid = String.Empty, SurfaceChunkRef = String.Empty,
                ProjectedKey = "interior:" + x + ":" + y,
                SouthWest = flat, NorthWest = flat, SouthEast = flat, NorthEast = flat
            };
            Cells.Add(key, cell);
            return cell;
        }

        internal static OfflineWorldLayout Read(string path, OfflineDestination world,
            CompiledTerrainTileCatalog catalog, CancellationToken token)
        {
            var layout = new OfflineWorldLayout { World = world };
            using (var db = SqliteDatabase.OpenReadOnly(path))
            {
                bool legacy = OfflineLegacyStorage.UsesChannels(db);
                string selector = legacy ? "channel=1 AND id=worldId" : "uid=X'" + OfflineWorldRegistry.TerrainUid + "'";
                using (var row = db.Prepare("SELECT data FROM ScriptData WHERE worldId=? AND " +
                    selector + " AND length(data)<=8388608 ORDER BY rowid DESC LIMIT 1"))
                {
                    row.BindInt64(1, world.Id);
                    if (row.Read())
                    {
                        byte[] raw = row.GetBlob(0);
                        ScriptPayload payload = legacy ? null : LuaStorage.ParseScriptData(raw);
                        var data = legacy ? OfflineLegacyStorage.Terrain(raw, world.Id) :
                            payload.WorldId != world.Id ? null : payload.Value as LuaTable;
                        if (data == null) throw new InvalidDataException("Mismatched world layout.");
                        layout.Populate(data, catalog, token);
                    }
                    else layout.Warnings.Add("The saved world has no supported terrain layout. Showing its saved records.");
                }
            }
            return layout;
        }
    }
}
