using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    public sealed class MapEffectNode
    {
        internal MapEffectNode Copy() { return (MapEffectNode)MemberwiseClone(); }
        public MapWorldAssetTemplatePlacement Local { get; set; }
        public string Effect { get; set; }
        public string Name { get; set; }
        public bool Fire { get; set; }
        public bool? AutoPlay { get; set; }
        public bool Inactive { get; set; }
        public double Health { get; set; }
        public double[] TimeOfDay { get; set; }
        public bool InverseTimeOfDay { get; set; }
        public Dictionary<string, object> Parameters { get; set; }
    }
    public sealed class MapEffectPlacement
    {
        public string Id { get; set; }
        public string Effect { get; set; }
        public string Source { get; set; }
        public string Name { get; set; }
        public bool Inactive { get; set; }
        public double Health { get; set; }
        public double[] TimeOfDay { get; set; }
        public bool InverseTimeOfDay { get; set; }
        public Dictionary<string, object> Parameters { get; set; }
        public MapVector3 Position { get; set; }
        public MapQuaternion Rotation { get; set; }
        public MapVector3 Scale { get; set; }
    }
    public sealed class MapSavedFireState
    {
        public Dictionary<string, List<MapEffectPlacement>> Cells { get; set; }
        public List<string> Activated { get; set; }
        public List<string> Doused { get; set; }
    }

    // Immutable per scan generation. Ambient nodes and saved FIRE records are
    // intentionally separate: an empty saved cell must never revive tile fires.
    internal sealed class WorldMapEffectScene
    {
        internal string Generation;
        internal readonly Dictionary<string, List<MapEffectPlacement>> Cells =
            new Dictionary<string, List<MapEffectPlacement>>(StringComparer.Ordinal);
        internal IEnumerable<string> Names { get { return Cells.Values.SelectMany(x => x).Select(x => x.Effect).Distinct(); } }

        internal static MapEffectNode ReadNode(Dictionary<string, object> raw)
        {
            object tags; if (!raw.TryGetValue("tags", out tags)) return null;
            var names = tags as object[]; if (names == null) return null;
            bool fire = names.Contains("FIRE");
            if (!fire && !names.Contains("EFFECT")) return null;
            var parameters = WorldAssetCatalog.Objects(raw, "params");
            var effect = parameters.FirstOrDefault(x => WorldAssetCatalog.Text(x, "descName") == "effect");
            if (effect == null) return null;
            string name = WorldAssetCatalog.Text(effect, "name");
            if (!WorldMapEffectCatalog.InScope(name)) return null;
            var inactive = parameters.FirstOrDefault(x => WorldAssetCatalog.Text(x, "descName") == "inactive");
            var named = parameters.FirstOrDefault(x => WorldAssetCatalog.Text(x, "descName") == "name");
            var health = WorldAssetCatalog.Objects(effect, "params").FirstOrDefault(x =>
                WorldAssetCatalog.Text(x, "name") == "health" || WorldAssetCatalog.Text(x, "descName") == "health");
            object timeRange;
            var time = effect.TryGetValue("timeOfDayMinMax", out timeRange) ? timeRange as object[] : null;
            return new MapEffectNode { Effect = name, Fire = fire,
                Parameters = ReadParameters(effect),
                AutoPlay = WorldAssetCatalog.Boolean(effect, "autoPlay", true),
                TimeOfDay = time != null && time.Length == 2 ? time.Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToArray() : null,
                InverseTimeOfDay = WorldAssetCatalog.Boolean(effect, "inverseTimeOfDay", false),
                Name = named == null ? "" : WorldAssetCatalog.Text(named, "value"),
                Inactive = inactive != null && WorldAssetCatalog.Boolean(inactive, "value", false),
                Health = health == null ? 1 : WorldMapEffectCatalog.Number(health, "value", 1) };
        }

        internal static MapSavedFireState ReadFires(string path, CancellationToken cancellation, int selectedWorld = 1)
        {
            var result = new MapSavedFireState { Cells = new Dictionary<string, List<MapEffectPlacement>>(),
                Activated = new List<string>(), Doused = new List<string>() };
            using (var db = SqliteDatabase.OpenReadOnly(path))
                return ReadFireCells(db, result, selectedWorld, OfflineLegacyStorage.UsesChannels(db), cancellation);
        }

        private static MapSavedFireState ReadFireCells(SqliteDatabase db, MapSavedFireState result,
            int selectedWorld, bool legacy, CancellationToken cancellation)
        {
            using (var query = db.Prepare(legacy ?
                "SELECT key,0,data FROM ScriptDataUuid WHERE uid=X'" + OfflineLegacyStorage.StoreUid +
                "' AND length(key)<=4096 AND length(data)<=266264 ORDER BY rowid" :
                "SELECT key,worldId,data FROM ScriptData ORDER BY rowid"))
            while (query.Read())
            {
                cancellation.ThrowIfCancellationRequested();
                byte[] key = query.GetBlob(0);
                if (key == null || key.Length < 8 || key[0] != 76 || key[1] != 85 || key[2] != 65) continue;
                object parsed = LuaStorage.ParseStorageKey(key);
                var table = parsed as LuaTable;
                object first = table == null ? parsed : table.Entries.Count == 0 ? null : table.Entries[0].Value;
                if (!(first is long) && !(first is int) && !(first is double)) continue;
                int channel = Convert.ToInt32(first, CultureInfo.InvariantCulture);
                if (channel != 12 && channel != 43 && channel != 57) continue;
                if (channel == 12 && (table == null || table.Count != 3))
                    throw new InvalidDataException("Invalid saved fire cell key.");
                if (channel == 12 && Convert.ToInt64(table.Entries[1].Value) != selectedWorld) continue;
                byte[] raw = query.GetBlob(2);
                var payload = legacy ? null : LuaStorage.ParseScriptData(raw);
                if (!legacy && (!key.SequenceEqual(payload.Key) || payload.WorldId != query.GetInt64(1)))
                    throw new InvalidDataException("Saved fire storage identity mismatch.");
                var values = (legacy ? OfflineLegacyStorage.Keyed(raw, key) : payload.Value) as LuaTable;
                if (values == null || values.Count > 100000) throw new InvalidDataException("Invalid saved fire table.");
                if (channel != 12)
                {
                    var target = channel == 43 ? result.Doused : result.Activated;
                    foreach (var entry in values.Entries)
                        if (entry.Key is string && entry.Value is bool && (bool)entry.Value) target.Add((string)entry.Key);
                    continue;
                }
                long packed = Convert.ToInt64(table.Entries[2].Value, CultureInfo.InvariantCulture);
                if (packed < 0 || packed >= 2048L * 2048) throw new InvalidDataException("Invalid fire cell coordinates.");
                int cx = (int)(packed % 2048) - 1024, cy = (int)(packed / 2048) - 1024;
                string cell = cx + ":" + cy;
                var fires = new List<MapEffectPlacement>();
                foreach (var entry in values.Entries)
                {
                    var fire = entry.Value as LuaTable;
                    if (fire == null || (!legacy && Convert.ToInt64(fire.Get("cellKey"), CultureInfo.InvariantCulture) != packed)) throw new InvalidDataException("Invalid fire cell payload.");
                    var p = fire.Get("position") as LuaUserData;
                    var q = fire.Get("rotation") as LuaUserData;
                    if (p == null || q == null || !Finite(p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W)) throw new InvalidDataException("Invalid saved fire transform.");
                    if (legacy && (Math.Floor(p.X / 64) != cx || Math.Floor(p.Y / 64) != cy))
                        throw new InvalidDataException("Mismatched legacy fire cell.");
                    double length = Math.Sqrt(q.X*q.X + q.Y*q.Y + q.Z*q.Z + q.W*q.W);
                    if (length < .00001) throw new InvalidDataException("Invalid saved fire quaternion.");
                    double hp = Convert.ToDouble(fire.Get("hp"), CultureInfo.InvariantCulture);
                    if (!Finite(hp)) throw new InvalidDataException("Invalid saved fire health.");
                    fires.Add(new MapEffectPlacement { Id = "fire:" + cell + ":" + Convert.ToString(entry.Key, CultureInfo.InvariantCulture),
                        Effect = Convert.ToString(fire.Get("effect")), Source = "SAVED_FIRE", Name = Convert.ToString(fire.Get("name")),
                        Inactive = fire.Get("inactive") is bool && (bool)fire.Get("inactive"), Health = hp,
                        Position = new MapVector3 { X = p.X, Y = p.Y, Z = p.Z },
                        Rotation = new MapQuaternion { X = q.X / length, Y = q.Y / length, Z = q.Z / length, W = q.W / length },
                        // Native cl_addFire sets health, not the server trigger's scale.
                        Scale = new MapVector3 { X = 1, Y = 1, Z = 1 } });
                }
                result.Cells.Add(cell, fires);
            }
            return result;
        }

        internal static bool Active(MapEffectPlacement fire, MapSavedFireState state)
        {
            return fire.Health > 0 && !(state.Doused ?? new List<string>()).Contains(fire.Name ?? "") &&
                (!fire.Inactive || (state.Activated ?? new List<string>()).Contains(fire.Name ?? ""));
        }
        internal static WorldMapEffectScene Build(MapWorldAssetScene scene, MapBaseSnapshot snapshot)
        {
            if (scene.Fires == null) throw new InvalidDataException("Saved fire verification is not ready.");
            var result = new WorldMapEffectScene { Generation = scene.SceneFingerprint };
            var resolve = WorldAssetSceneBuilder.DiscoveryResolver(snapshot);
            foreach (var cell in snapshot.TerrainCells ?? new List<MapTerrainCell>())
            {
                string key = cell.X + ":" + cell.Y;
                List<MapEffectPlacement> saved; bool stored = scene.Fires.Cells.TryGetValue(key, out saved);
                var placements = new List<MapEffectPlacement>();
                MapWorldAssetTemplateCell template;
                if (scene.Templates.TryGetValue(scene.TemplateKey(cell), out template))
                    foreach (var node in template.Effects ?? new List<MapEffectNode>())
                    {
                        if (node.Fire && stored) continue;
                        var p = resolve(cell, node.Local);
                        var effect = new MapEffectPlacement { Id = p.StableId, Effect = node.Effect,
                            Source = node.Fire ? "FIRST_LOAD_FIRE" : "AUTHORED_EFFECT", Name = node.Name,
                            Inactive = node.Inactive, Health = node.Health, TimeOfDay = node.TimeOfDay, InverseTimeOfDay = node.InverseTimeOfDay, Parameters = node.Parameters, Position = p.Position, Rotation = p.Rotation,
                            Scale = node.Fire ? new MapVector3 { X = 1, Y = 1, Z = 1 } : p.Scale };
                        if (node.Fire ? Active(effect, scene.Fires) : !node.Inactive && node.AutoPlay != false) placements.Add(effect);
                    }
                if (stored) placements.AddRange(saved.Where(x => Active(x, scene.Fires) && WorldMapEffectCatalog.InScope(x.Effect)));
                if (placements.Count > 0) result.Cells.Add(key, placements.OrderBy(x => x.Id, StringComparer.Ordinal).ToList());
            }
            // Template ownership and draw ownership differ for nested nodes
            // extending beyond a tile edge. Stream by the resolved world point.
            var indexed = new WorldMapEffectScene { Generation = result.Generation };
            var emitted = result.Cells.Values.SelectMany(x => x);
            if (scene.Track != null) emitted = emitted.Concat(scene.Track.Effects);
            foreach (var group in emitted.GroupBy(x =>
                (int)Math.Floor(x.Position.X / 64) + ":" + (int)Math.Floor(x.Position.Y / 64)))
                indexed.Cells.Add(group.Key, group.OrderBy(x => x.Id, StringComparer.Ordinal).ToList());
            return indexed;
        }
        internal object Page(string generation, string key, int page)
        {
            if (generation != Generation) throw new InvalidDataException("Particle generation changed. Refresh the map.");
            List<MapEffectPlacement> values;
            if (!Cells.TryGetValue(key, out values)) values = new List<MapEffectPlacement>();
            return new { Success = true, Generation = Generation, Cell = key, Page = page,
                Count = values.Count, Placements = values.Skip(page * 128).Take(128).ToArray() };
        }
        private static bool Finite(params double[] values) { return values.All(WorldMapUtilities.IsFinite); }
        private static Dictionary<string, object> ReadParameters(Dictionary<string, object> effect)
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var p in WorldAssetCatalog.Objects(effect, "params").Take(32))
            {
                string name = WorldAssetCatalog.Text(p, "name"); object value;
                if (name.Length == 0 || name.Length > 64 || !p.TryGetValue("value", out value)) continue;
                var array = value as object[];
                if (array != null && array.Length >= 2 && array.Length <= 4)
                { double[] numbers = array.Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToArray(); if (Finite(numbers)) result[name] = numbers; }
                else if (value is bool || value is string && ((string)value).Length <= 128) result[name] = value;
                else if (value is int || value is long || value is double || value is decimal)
                { double number = Convert.ToDouble(value, CultureInfo.InvariantCulture); if (Finite(number)) result[name] = number; }
            }
            return result;
        }
    }
}
