using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Synced game storage is addressed by the source tile's origin. One UUID
    // can be used by multiple instances and a cell can contain several caves.
    internal sealed partial class OfflineTileState
    {
        internal readonly Dictionary<string, Dictionary<string, bool>> ByKey =
            new Dictionary<string, Dictionary<string, bool>>(StringComparer.Ordinal);

        internal static OfflineTileState Read(string path, int world, CancellationToken token)
        {
            var state = new OfflineTileState();
            string prefix = "ts_" + world.ToString(CultureInfo.InvariantCulture) + ":";
            using (var db = SqliteDatabase.OpenReadOnly(path))
            {
                if (OfflineLegacyStorage.UsesChannels(db)) return state;
                using (var rows = db.Prepare("SELECT key,worldId,data FROM ScriptData WHERE " +
                    "uid=X'2C3699B2FD9C503EA405CF73434E2E88' AND length(key) BETWEEN 21 AND 160 " +
                    "AND substr(key,13,3)=X'74735f' AND (substr(key,-4)=X'73796e63' OR substr(key,-1)=X'29') " +
                    "AND length(data)<=4194304"))
                while (rows.Read())
                {
                    token.ThrowIfCancellationRequested();
                    byte[] key = rows.GetBlob(0);
                    string name = LuaStorage.ParseStorageKey(key) as string;
                    if (name == null || !name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    bool sync = name.EndsWith(")sync", StringComparison.Ordinal);
                    if (!sync && !name.EndsWith(")", StringComparison.Ordinal)) continue;
                    // The row may be owned by the Overworld even for an interior.
                    var payload = LuaStorage.ParseScriptData(rows.GetBlob(2));
                    if (payload.WorldId != rows.GetInt64(1) || !key.SequenceEqual(payload.Key))
                        throw new InvalidDataException("Saved tile state identity mismatch.");
                    var data = payload.Value as LuaTable;
                    if (!sync) { state.ReadPoses(name, data); continue; }
                    var tags = data == null ? null : data.Get("tilestorageTagFlags") as LuaTable;
                    if (tags == null || tags.Count == 0) continue;
                    if (tags.Count > 4096 || state.ByKey.Count >= 65536)
                        throw new InvalidDataException("Saved tile flag limit exceeded.");
                    var flags = new Dictionary<string, bool>(StringComparer.Ordinal);
                    foreach (var pair in tags.Entries)
                        if (pair.Key is string && pair.Value != null)
                            flags[(string)pair.Key] = pair.Value is bool && (bool)pair.Value;
                    state.ByKey.Add(name, flags);
                }
            }
            return state;
        }

        private static void RotateOffset(int rotation, ref int x, ref int y)
        {
            int u = x, v = y;
            switch (rotation)
            {
                case 1: x = -v; y = u; break;
                case 2: x = -u; y = -v; break;
                case 3: x = v; y = -u; break;
            }
        }

        internal static string Key(int world, int x, int y, int rotation, int ox, int oy, int? level = null)
        {
            RotateOffset(rotation, ref ox, ref oy);
            return level.HasValue ?
                String.Format(CultureInfo.InvariantCulture, "ts_{0}:cave({1},{2},{3})sync", world, x-ox, y-oy, level.Value) :
                String.Format(CultureInfo.InvariantCulture, "ts_{0}:({1},{2})sync", world, x-ox, y-oy);
        }

        internal static string Key(OfflineDestination world, OfflineTileSection section)
        {
            if (world.Kind == "warehouse" || world.Kind == "arena") return Key(world.Id, 0, 0, 0, 0, 0);
            if (!section.Pocket)
                return Key(world.Id, section.X, section.Y, section.Rotation, section.OffsetX, section.OffsetY,
                    section.Cave ? (int?)section.ToZ : null);
            // Pockets are indexed in 16 m chunks. Rotate the source origin
            // about the rectangle, including the discrete last chunk.
            double x, y;
            section.Rotate(0, 0, 1, 1, out x, out y);
            return String.Format(CultureInfo.InvariantCulture, "ts_{0}:pocket({1},{2},{3})sync",
                world.Id, section.X * 4 + (int)x, section.Y * 4 + (int)y, section.ToZ);
        }

        internal Dictionary<string, bool> At(string key)
        {
            Dictionary<string, bool> result;
            return ByKey.TryGetValue(key, out result) ? result : null;
        }

        // Match util.lua ShouldShow. Conditions are conjunctive and inherited
        // by nested prefab children. Store only signed, normalized flag names.
        internal static string[] Conditions(IDictionary<string, object> source, string[] inherited)
        {
            if (!source.ContainsKey("tags")) return inherited;
            List<string> rules = null;
            foreach (var tag in WorldAssetCatalog.Strings(source, "tags"))
            {
                if (!tag.StartsWith("ts:", StringComparison.Ordinal)) continue;
                var parts = tag.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3 || (parts[1] != "show" && parts[1] != "hide")) continue;
                string condition = (parts[1] == "show" ? "+" : "-") + String.Join(":", parts, 2, parts.Length-2);
                if (rules == null) rules = inherited == null ? new List<string>() : new List<string>(inherited);
                if (!rules.Contains(condition)) rules.Add(condition);
            }
            return rules == null ? inherited : rules.ToArray();
        }

        internal static bool Visible(string[] conditions, Dictionary<string, bool> flags)
        {
            if (conditions == null) return true;
            foreach (var rule in conditions)
            {
                bool active = false;
                bool present = flags != null && flags.TryGetValue(rule.Substring(1), out active);
                if (rule[0] == '+' ? !present : active) return false;
            }
            return true;
        }

        private static bool Tagged(MapWorldAssetTemplateCell cell)
        {
            return cell.Placements.Any(p => p.Conditions != null) ||
                cell.Effects != null && cell.Effects.Any(n => n.Local.Conditions != null);
        }

        internal static MapWorldAssetTemplateCell Filter(MapWorldAssetTemplateCell cell, string key, Dictionary<string, bool> flags)
        {
            return new MapWorldAssetTemplateCell
            {
                Key = key, TileUuid = cell.TileUuid, OffsetX = cell.OffsetX, OffsetY = cell.OffsetY,
                Clutter = cell.Clutter, ClutterCounts = cell.ClutterCounts,
                Placements = cell.Placements.Where(p => Visible(p.Conditions, flags)).ToList(),
                Effects = cell.Effects == null ? null : cell.Effects.Where(n => Visible(n.Local.Conditions, flags)).ToList()
            };
        }

        // Project once per save, so picking, streaming, counts, effects and
        // discovery all see the same owners. Never mutate the static segment.
        internal void BindOverworld(MapWorldAssetScene scene, IEnumerable<MapTerrainCell> cells)
        {
            var original = scene.Templates;
            var conditional = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var bound = new Dictionary<string, MapWorldAssetTemplateCell>(original, original.Comparer);
            foreach (var entry in original)
                if (Tagged(entry.Value))
                {
                    conditional.Add(entry.Key);
                    bound[entry.Key] = Filter(entry.Value, entry.Key, null);
                }
            var variants = new Dictionary<int, string>();
            if (ByKey.Count > 0 && conditional.Count > 0)
                foreach (var cell in cells)
                {
                    string key = WorldAssetSceneBuilder.CellTemplateKey(cell);
                    if (!conditional.Contains(key)) continue;
                    var flags = At(Key(1, cell.X, cell.Y, cell.Rotation, cell.OffsetX, cell.OffsetY));
                    if (flags == null) continue;
                    var variant = Filter(original[key], key + "@" + cell.X + ":" + cell.Y, flags);
                    bound.Add(variant.Key, variant);
                    variants.Add(OfflineWorldLayout.Key(cell.X, cell.Y), variant.Key);
                }
            scene.Templates = bound;
            scene.InstanceKeys = variants.Count == 0 ? null : variants;
        }
    }
}
