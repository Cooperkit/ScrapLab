using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Survival format 26 predates the current script namespaces. Only the map
    // uses these readers. No write key or removal permission is constructed.
    internal static class OfflineLegacyStorage
    {
        internal const string StoreUid = "855F536446BE4BBCA5334B7AE0A07F1F";

        internal static bool UsesChannels(SqliteDatabase db)
        {
            if (db.HasColumn("ScriptData", "key") || !db.HasColumn("ScriptData", "channel")) return false;
            long version, tick;
            db.ReadGameInfo(out version, out tick);
            return version == 26;
        }

        private static byte[] Expand(byte[] row, int start, int limit)
        {
            if (row == null || start >= row.Length || row.Length - start > limit ||
                MapBlockReader.I32(row, start - 4) != row.Length - start)
                throw new InvalidDataException("Invalid storage length.");
            byte[] input = new byte[row.Length - start];
            Buffer.BlockCopy(row, start, input, 0, input.Length);
            var output = new byte[limit];
            int size = MapBlockReader.Unpack(input, output);
            Array.Resize(ref output, size);
            return output;
        }

        internal static byte[] Channel(byte[] row, int channel, long id, int world, int limit)
        {
            if (row == null || row.Length < 13 || (uint)MapBlockReader.I32(row, 0) != id ||
                MapBlockReader.U16(row, 4) != world || row[6] != channel)
                throw new InvalidDataException("Mismatched channel record.");
            return Expand(row, 12, limit);
        }

        internal static LuaTable Terrain(byte[] row, int world)
        {
            return LuaStorage.ParseSerializedValue(Channel(row, 1, world, world, 8388608), true) as LuaTable;
        }

        internal static object Keyed(byte[] row, byte[] key)
        {
            if (key == null || key.Length < 8 || key.Length > 4096 || row == null ||
                row.Length <= 22 + key.Length || MapBlockReader.U16(row, 16) != key.Length)
                throw new InvalidDataException("Invalid keyed storage record.");
            for (int i = 0; i < 16; i++)
                if (row[i] != StoreBytes[i]) throw new InvalidDataException("Storage namespace mismatch.");
            for (int i = 0; i < key.Length; i++)
                if (row[i + 18] != key[i]) throw new InvalidDataException("Storage key mismatch.");
            return LuaStorage.ParseSerializedValue(Expand(row, 22 + key.Length, 262144), true);
        }

        private static readonly byte[] StoreBytes = {
            0x1f,0x7f,0xa0,0xe0,0x7a,0x4b,0x33,0xa5,0xbc,0x4b,0xbe,0x46,0x64,0x53,0x5f,0x85
        };

        private static long Counter(object value)
        {
            if (!(value is long || value is int || value is double || value is float))
                throw new InvalidDataException("Invalid pickup counter.");
            double number = Convert.ToDouble(value);
            if (number < 0 || number > UInt32.MaxValue || Math.Truncate(number) != number)
                throw new InvalidDataException("Invalid pickup counter.");
            return (long)number;
        }

        private static void AddDrop(SqliteDatabase.SqliteStatement rows, AnalysisResult result)
        {
            long id = rows.GetInt64(0);
            int world = checked((int)rows.GetInt64(1));
            int x = checked((int)rows.GetInt64(2)), y = checked((int)rows.GetInt64(3));
            byte[] data = rows.GetBlob(4);
            string type;
            PositionInfo point;
            if (!RaidService.TryReadHarvestableData(data, out type, out point) ||
                !RaidService.IsLooseLootType(type)) return;
            if (data[0] != 5 || MapBlockReader.U16(data, 1) != 1 || (uint)MapBlockReader.I32(data, 3) != id ||
                MapBlockReader.I32(data, 8) != y || MapBlockReader.I32(data, 12) != x ||
                MapBlockReader.U16(data, 16) != world || MapBlockReader.U16(data, 18) != world ||
                Math.Floor(point.X / 64) != x || Math.Floor(point.Y / 64) != y ||
                Math.Abs(point.X) >= 524288 || Math.Abs(point.Y) >= 524288 || !(Math.Abs(point.Z) < 65536))
                throw new InvalidDataException("Mismatched pickup transform.");
            var drop = LuaStorage.ParseSerializedValue(Channel(rows.GetBlob(5), 46, id, world, 16384), true) as LuaTable;
            var item = drop == null ? null : drop.Get("uuid") as LuaUserData;
            Guid uuid;
            if (item == null || item.Type != "Uuid" || !Guid.TryParse(item.Uuid, out uuid) || uuid == Guid.Empty)
                throw new InvalidDataException("Missing pickup id.");
            long quantity = Counter(drop.Get("quantity")), ticks = Counter(drop.Get("ticksLeftInWorld"));
            if (quantity == 0) throw new InvalidDataException("Empty pickup.");
            string name = uuid.ToString("D");
            var meta = ItemCatalog.Find(name);
            result.DroppedItemIcons[name] = meta.IconDataUrl ?? String.Empty;
            result.DroppedItems.Add(new DroppedItemInfo {
                EntityId = id, WorldId = world, CellX = x, CellY = y, Position = point,
                Uuid = name, Name = meta.Name, Description = meta.Description ?? String.Empty,
                Quantity = quantity, ValueScore = meta.RecoveryValue, ValueTier = ItemCatalog.RecoveryTier(meta.RecoveryValue),
                RemainingTicks = ticks, RemainingSeconds = (ticks + 39) / 40,
                DropType = RaidService.LootTypeName(type)
            });
        }

        internal static AnalysisResult Drops(string path, bool interiors, CancellationToken token)
        {
            if (RaidService.IsGameRunning())
                throw new InvalidOperationException("Close Scrap Mechanic before scanning a save.");
            var result = new AnalysisResult {
                Path = path, Raids = new List<RaidInfo>(), Warnings = new List<string>(),
                DroppedItems = new List<DroppedItemInfo>(), DroppedItemIcons = new Dictionary<string, string>()
            };
            using (var db = SqliteDatabase.OpenReadOnly(path))
            {
                long version, tick;
                db.ReadGameInfo(out version, out tick);
                if (version != 26 || !UsesChannels(db))
                    throw new InvalidDataException("The legacy save format changed during the scan.");
                result.GameTick = tick;
                result.SaveVersion = version;
                using (var rows = db.Prepare(
                    "SELECT h.id,h.worldId,h.x,h.y,h.data,s.data FROM ScriptData s JOIN Harvestable h " +
                    "ON s.id=h.id AND s.worldId=h.worldId WHERE s.channel=46 AND length(s.data)<=16400 " +
                    "AND length(h.data)=72 AND h.worldId " + (interiors ? "BETWEEN 2 AND 65533" : "=1")))
                while (rows.Read())
                {
                    token.ThrowIfCancellationRequested();
                    try { AddDrop(rows, result); }
                    catch (Exception e)
                    {
                        if (!(e is InvalidDataException || e is OverflowException || e is NotSupportedException)) throw;
                        result.UnreadableDroppedItemCount++;
                    }
                }
            }
            if (result.UnreadableDroppedItemCount != 0)
                result.Warnings.Add("Some legacy pickup records could not be verified.");
            result.DroppedItemCount = result.DroppedItems.Count;
            result.DroppedItemsScanned = result.Success = true;
            return result;
        }
    }
}
