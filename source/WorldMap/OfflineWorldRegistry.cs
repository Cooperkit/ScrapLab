using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed class OfflineDestination
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public int Depth { get; set; }
        public int Building { get; set; }
        public int Floor { get; set; }
        public int Floors { get; set; }
        public bool Quest { get; set; }
        public int Lab { get; set; }
        internal int Seed;
        internal string WorldClass;
    }

    internal sealed class OfflineEndpoint
    {
        public string Id { get; set; }
        public int World { get; set; }
        public int Destination { get; set; }
        public MapVector3 Position { get; set; }
        public bool Exact { get; set; }
        public MapVector3 Arrival { get; set; }
        public bool ArrivalExact { get; set; }
        public string DestinationName { get; set; }
    }

    // Only the typed registry and position fields leave the scanner. In particular
    // no path supplied by a save is ever opened as a local file or browser URL.
    internal sealed class OfflineWorldRegistry
    {
        internal const string TerrainUid = "61AA13D7E7154153A2694D338C0C5BD4";
        private const string WorldUid = "5297769DF4514E5E9A388B0F95E2EDAD";
        internal bool Legacy;
        internal readonly Dictionary<int, OfflineDestination> Worlds =
            new Dictionary<int, OfflineDestination>();
        internal readonly List<OfflineEndpoint> Portals = new List<OfflineEndpoint>();

        [DataContract]
        private sealed class WorldArgs
        {
            [DataMember] public string path { get; set; }
            [DataMember] public double depth { get; set; }
            [DataMember] public double level { get; set; }
            [DataMember] public double maxLevels { get; set; }
            [DataMember] public double warehouseIndex { get; set; }
            [DataMember] public bool isQuestWarehouse { get; set; }
        }

        private static readonly Dictionary<string, string> Underground = new Dictionary<string, string>
        {
            { "UndergroundWorldMiningHub", "Mining Hub" },
            { "UndergroundWorldTutorial", "Mining Tutorial" },
            { "UndergroundWorldStation1", "Mining Station 1" },
            { "UndergroundWorldDrill1", "Drill Site 1" },
            { "UndergroundWorldScrapyard", "Scrapyard" },
            { "UndergroundWorldDrill2", "Drill Site 2" },
            { "UndergroundWorldStation2", "Mining Station 2" },
            { "UndergroundWorldFinalBossLobby", "Drillbot Lobby" }
        };

        private static string Field(byte[] bytes, ref int pos, int size)
        {
            if (pos + 2 > size) throw new InvalidDataException();
            int length = MapBlockReader.U16(bytes, pos);
            pos += 2;
            if (pos + length > size) throw new InvalidDataException();
            pos += length;
            return Encoding.UTF8.GetString(bytes, pos - length, length);
        }

        private static int Ordinal(double n)
        {
            return n >= 1 && n <= 65533 && Math.Truncate(n) == n ? (int)n : 0;
        }

        private static OfflineDestination Default(int id)
        {
            return new OfflineDestination {
                Id = id, Name = id == 1 ? "Overworld" : "World " + id,
                Kind = id == 1 ? "overworld" : "other", WorldClass = String.Empty
            };
        }

        private static OfflineDestination Definition(int id, byte[] row)
        {
            if (row == null || row.Length < 30 || row.Length > 65536 ||
                MapBlockReader.U16(row, 16) != 4 || BitConverter.ToUInt32(row, 18) != id ||
                MapBlockReader.U16(row, 22) != id || MapBlockReader.I32(row, 25) != row.Length - 29)
                throw new InvalidDataException();
            byte[] block = new byte[65536], compressed = new byte[row.Length - 29];
            Buffer.BlockCopy(row, 29, compressed, 0, compressed.Length);
            int size = MapBlockReader.Unpack(compressed, block);
            return ParseDefinition(id, block, size);
        }

        private static OfflineDestination ParseDefinition(int id, byte[] block, int size)
        {
            int pos = 4;
            Field(block, ref pos, size);
            string type = Field(block, ref pos, size);
            string json = Field(block, ref pos, size);
            WorldArgs args = null;
            if (json.Length > 0 && json != "null")
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    args = (WorldArgs)new DataContractJsonSerializer(typeof(WorldArgs)).ReadObject(stream);
            }
            if (args == null) args = new WorldArgs();
            var result = Default(id);
            result.Seed = MapBlockReader.I32(block, 0);
            result.WorldClass = type;
            string name;
            if (Underground.TryGetValue(type, out name))
            {
                result.Kind = "underground";
                result.Depth = Ordinal(args.depth);
                result.Name = name;
            }
            else if (type == "WarehouseWorld")
            {
                result.Kind = "warehouse";
                result.Building = Ordinal(args.warehouseIndex);
                result.Floor = Ordinal(args.level);
                result.Floors = Ordinal(args.maxLevels);
                result.Quest = args.isQuestWarehouse;
                if (result.Floor > 0 && result.Building > 0)
                    result.Name = "Warehouse " + result.Building + " · Floor " + result.Floor;
                else result.Name = "Warehouse · World " + id;
            }
            else if (type == "DungeonWorld")
            {
                result.Kind = "dungeon";
                Match lab = Regex.Match(args.path ?? "", @"/growlab_(\d{1,4})\.world\z",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (lab.Success) result.Lab = Int32.Parse(lab.Groups[1].Value, CultureInfo.InvariantCulture);
                result.Name = result.Lab > 0 ? "Grow Lab " + result.Lab : "Dungeon " + id;
            }
            else if (type == "DrillbotWorld")
            {
                result.Kind = "arena";
                result.Name = "Drillbot Arena";
            }
            return result;
        }

        private static bool Valid(long id) { return id > 0 && id < 65534; }

        internal static OfflineWorldRegistry Read(SqliteDatabase db, CancellationToken cancel)
        {
            var registry = new OfflineWorldRegistry { Legacy = OfflineLegacyStorage.UsesChannels(db) };
            registry.Worlds.Add(1, Default(1));
            try
            {
                string selector = registry.Legacy ? "channel=11 AND id=worldId" : "uid=X'" + WorldUid + "'";
                using (var rows = db.Prepare("SELECT worldId,data FROM GenericData WHERE " +
                    selector + " AND worldId BETWEEN 1 AND 65533 AND length(data)<=65536 ORDER BY worldId LIMIT 4096"))
                {
                    while (rows.Read())
                    {
                        cancel.ThrowIfCancellationRequested();
                        int id = checked((int)rows.GetInt64(0));
                        try
                        {
                            if (registry.Legacy)
                            {
                                byte[] block = OfflineLegacyStorage.Channel(rows.GetBlob(1), 11, id, id, 65536);
                                registry.Worlds[id] = ParseDefinition(id, block, block.Length);
                            }
                            else registry.Worlds[id] = Definition(id, rows.GetBlob(1));
                        }
                        catch (Exception ex)
                        {
                            if (!(ex is InvalidDataException || ex is SerializationException ||
                                ex is FormatException || ex is System.Xml.XmlException ||
                                ex is ArgumentException || ex is OverflowException)) throw;
                            registry.Worlds[id] = Default(id);
                        }
                    }
                }
            }
            catch (SqliteException) { }
            foreach (string source in new[] { registry.Legacy ? "ScriptData WHERE channel=1 AND id=worldId" :
                "ScriptData WHERE uid=X'" + TerrainUid + "'",
                "RigidBody", "Unit", "Harvestable", "VoxelTerrain" })
            {
                try
                {
                    using (var rows = db.Prepare("SELECT DISTINCT worldId FROM " + source + " LIMIT 4096"))
                    {
                        while (rows.Read())
                        {
                            cancel.ThrowIfCancellationRequested();
                            long id = rows.GetInt64(0);
                            if (Valid(id) && !registry.Worlds.ContainsKey((int)id))
                                registry.Worlds[(int)id] = Default((int)id);
                        }
                    }
                }
                catch (SqliteException) { }
            }
            try
            {
                using (var rows = db.Prepare("SELECT id,worldIdA,xA,yA,worldIdB,xB,yB," +
                    "CASE WHEN length(data) IN (72,96,102,126) THEN data END FROM Portal ORDER BY id LIMIT 16384"))
                {
                    while (rows.Read())
                    {
                        cancel.ThrowIfCancellationRequested();
                        long id = rows.GetInt64(0);
                        byte[] bytes = rows.GetBlob(7);
                        OfflineEndpoint a = registry.Endpoint(rows, id, 1, bytes);
                        OfflineEndpoint b = registry.Endpoint(rows, id, 4, bytes);
                        registry.Connect(a, b);
                        registry.Connect(b, a);
                    }
                }
            }
            catch (SqliteException) { }
            return registry;
        }

        private void Connect(OfflineEndpoint here, OfflineEndpoint there)
        {
            if (here == null) return;
            if (there != null)
            {
                here.Destination = there.World;
                here.DestinationName = Worlds[there.World].Name;
                here.Arrival = there.Position;
                here.ArrivalExact = there.Exact;
            }
            Portals.Add(here);
        }

        private OfflineEndpoint Endpoint(SqliteDatabase.SqliteStatement row, long id,
            int col, byte[] bytes)
        {
            long world = row.GetInt64(col), x = row.GetInt64(col + 1), y = row.GetInt64(col + 2);
            if (!Valid(world) || !Worlds.ContainsKey((int)world) ||
                x < -8192 || x > 8191 || y < -8192 || y > 8191) return null;
            var result = new OfflineEndpoint
            {
                Id = "map:portal:" + id + (col == 1 ? ":A" : ":B"),
                World = (int)world,
                Position = new MapVector3 { X = x * 64 + 32, Y = y * 64 + 32 }
            };
            int info = col == 1 ? 8 : 19;
            if (bytes == null || bytes.Length < 72 || bytes[0] != 9 || MapBlockReader.U16(bytes, 1) != 1 ||
                (uint)MapBlockReader.I32(bytes, 3) != id || MapBlockReader.I32(bytes, info) != y ||
                MapBlockReader.I32(bytes, info + 4) != x || MapBlockReader.U16(bytes, info + 8) != world)
                return result;
            // Each endpoint has one presence bit, followed only when set by
            // 241 pose bits. B can be the only saved side of a one-way lift.
            bool hasA = (bytes[41] & 128) != 0;
            int bBit = 329 + (hasA ? 241 : 0);
            bool hasB = (bytes[bBit / 8] & (128 >> (bBit % 8))) != 0;
            if ((col == 1 ? !hasA : !hasB) ||
                bytes.Length != (Legacy ? 72 : 96) + (hasA && hasB ? 30 : 0)) return result;
            var reader = new BitReader(bytes);
            int bit = col == 1 ? 346 : bBit + 18;
            while (bit > 0) { int n = Math.Min(64, bit); reader.ReadUnsigned(n); bit -= n; }
            var pos = new MapVector3 { X = Coordinate(reader), Y = Coordinate(reader), Z = Coordinate(reader) };
            if (Math.Floor(pos.X / 64) == x && Math.Floor(pos.Y / 64) == y && Math.Abs(pos.Z) < 65536)
            {
                result.Position = pos;
                result.Exact = true;
            }
            return result;
        }

        private static float Coordinate(BitReader reader)
        {
            return BitConverter.ToSingle(BitConverter.GetBytes((uint)reader.ReadUnsigned(32)), 0);
        }
    }
}
