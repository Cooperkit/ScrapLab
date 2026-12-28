using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Semantic records use saved ownership and registered tile identities.
    // No model-name heuristics create landmarks or infer live connectivity.
    internal static class WorldMapDiscoveryRecords
    {
        internal const string BeaconUuid = "a5985971-1f95-4373-a5d9-4ce0a3e74851";
        internal static string PoiStamp()
        { string root = GameInstallLocator.Find(); string path = String.IsNullOrEmpty(root) ? "" : PoiPath(root); return (File.Exists(path) ? WorldMapUtilities.Sha256File(path) : "unavailable") + "|" + WorldMapBeaconCatalog.Stamp(root); }
        internal static string PoiPath(string root)
        { return Path.Combine(root, "Survival", "Scripts", "terrain", "overworld", "poi.lua"); }

        internal static void Add(string path, string gameRoot,
            CompiledTerrainTileCatalog catalog, List<MapTerrainCell> cells,
            MapWorldAssetScene scene, IDictionary<string, MapLayerSnapshot> layers,
            IDictionary<string, MapEntityDetail> details, CancellationToken cancellation, int selectedWorld = 1)
        {
            if (selectedWorld == 1) AddPlaces(gameRoot, catalog, cells, layers["landmarks"].Entities, details);
            var shapes = scene.PersistentCells.Values.SelectMany(x => x)
                .Where(x => x.SourceKind.StartsWith("CREATION_", StringComparison.Ordinal))
                .GroupBy(x => x.SourceEntityId).ToDictionary(x => x.Key, x => x.First());
            var beaconCatalog = WorldMapBeaconCatalog.Build(gameRoot);
            using (var db = SqliteDatabase.OpenReadOnly(path))
            {
                if (OfflineLegacyStorage.UsesChannels(db)) return;
                using (var st = db.Prepare("SELECT key,worldId,data FROM ScriptData WHERE key=X'4c5541000000010823' ORDER BY rowid"))
                {
                    int count = 0;
                    while (st.Read())
                    {
                        if ((count++ & 255) == 0) cancellation.ThrowIfCancellationRequested();
                        byte[] key = st.GetBlob(0); int world = checked((int)st.GetInt64(1));
                        // Serialized sm.storage channel 35, verified by the installed BeaconManager.
                        bool beacons = WorldMapUtilities.ToHex(key) == "4c5541000000010823";
                        if (!beacons) continue;
                        try
                        {
                            var blob = st.GetBlob(2); if (blob.Length > 2 * 1024 * 1024) continue;
                            var payload = LuaStorage.ParseScriptData(blob);
                            if (payload.WorldId != world || !payload.Key.SequenceEqual(key)) continue;
                            var root = payload.Value as LuaTable; if (root == null) continue;
                            if (beacons && Convert.ToString(root.Get("version"), CultureInfo.InvariantCulture) == "1")
                                AddBeacons(root.Get("beacons") as LuaTable, shapes, layers["beacons"].Entities, details, beaconCatalog, selectedWorld);
                        }
                        catch (OperationCanceledException) { throw; }
                        catch { /* Unsupported saved records stay explicitly unavailable. */ }
                    }
                }
            }
        }

        internal static void AddBeacons(LuaTable table, IDictionary<long, MapWorldAssetPlacement> shapes,
            List<MapEntity> entities, IDictionary<string, MapEntityDetail> details, WorldMapBeaconCatalog catalog = null, int selectedWorld = 1)
        {
            catalog = catalog ?? WorldMapBeaconCatalog.Build(null);
            if (table == null || table.Count > 10000) return;
            foreach (var entry in table.Entries)
            {
                var row = entry.Value as LuaTable; if (row == null) continue;
                var shapeRef = row.Get("shape") as LuaUserData; var world = row.Get("world") as LuaUserData;
                long id; MapWorldAssetPlacement shape;
                if (shapeRef == null || shapeRef.Type != "Shape" || world == null || world.Type != "World" || world.Id != selectedWorld ||
                    !Int64.TryParse(Convert.ToString(entry.Key), out id) || id != shapeRef.Id || !shapes.TryGetValue(id, out shape) ||
                    shape.Uuid != BeaconUuid) continue;
                var entity = FromShape(shape, "beacons", "beacon:", "Saved Beacon");
                entity.WorldId = selectedWorld;
                if (details.ContainsKey(entity.StableId)) continue;
                var fields = new Dictionary<string, string>(); var icon = row.Get("iconData") as LuaTable;
                entity.Beacon = catalog.Describe(icon == null ? null : icon.Get("iconIndex"), icon == null ? null : icon.Get("colorIndex"));
                entity.IconRef = entity.Beacon.IconAvailable ? catalog.IconRoute : "";
                fields["Saved icon index"] = entity.Beacon.IconIndex < 0 ? "Unavailable" : entity.Beacon.IconIndex.ToString(CultureInfo.InvariantCulture);
                fields["Saved color index"] = entity.Beacon.ColorIndex < 0 ? "Unavailable" : entity.Beacon.ColorIndex.ToString(CultureInfo.InvariantCulture);
                fields["Beacon color"] = entity.Beacon.Color.Length > 0 ? entity.Beacon.Color : "Unavailable";
                fields["Marker artwork"] = entity.Beacon.IconAvailable ? "Installed game beacon icon" : "Unavailable · fallback marker";
                var detail = Detail(entity, "Beacon registry resolved to its current saved physical shape. Position is offline saved state.", fields);
                detail.RelatedStableIds.Add(shape.StableId); detail.RelatedStableIds.Add(Parent(shape.StableId));
                entities.Add(entity); details[entity.StableId] = detail;
            }
        }

        internal static void AddPlaces(string gameRoot, CompiledTerrainTileCatalog catalog,
            IEnumerable<MapTerrainCell> cells, List<MapEntity> entities, IDictionary<string, MapEntityDetail> details)
        {
            string path = PoiPath(gameRoot); if (!File.Exists(path)) return;
            var registered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string source = Regex.Replace(File.ReadAllText(path), @"--[^\r\n]*", "");
            foreach (Match m in Regex.Matches(source, "addPoiTile(?:Legacy|Retired)?\\s*\\(\\s*(POI_[A-Z0-9_]+)\\s*,\\s*(?:[0-9]+\\s*,\\s*)?\"(\\$SURVIVAL_DATA/[^\"]+\\.tile)\""))
                registered[Path.GetFullPath(Path.Combine(gameRoot, "Survival", m.Groups[2].Value.Substring(15).Replace('/', Path.DirectorySeparatorChar)))] = m.Groups[1].Value;
            var groups = new Dictionary<string, List<MapTerrainCell>>(StringComparer.Ordinal);
            foreach (var cell in cells)
            {
                CompiledTerrainTileSource tile; string type;
                if (!catalog.Sources.TryGetValue(cell.TileUuid, out tile) || !registered.TryGetValue(tile.Path, out type) ||
                    type.Contains("RANDOM") || type.Contains("FARMINGPATCH") || type.Contains("TEST")) continue;
                int x = cell.OffsetX, y = cell.OffsetY, dx = x, dy = y;
                if (cell.Rotation == 1) { dx = tile.Height - 1 - y; dy = x; }
                else if (cell.Rotation == 2) { dx = tile.Width - 1 - x; dy = tile.Height - 1 - y; }
                else if (cell.Rotation == 3) { dx = y; dy = tile.Width - 1 - x; }
                string key = cell.TileUuid + ":" + (cell.X - dx) + ":" + (cell.Y - dy) + ":" + cell.Rotation;
                List<MapTerrainCell> group; if (!groups.TryGetValue(key, out group)) groups[key] = group = new List<MapTerrainCell>();
                group.Add(cell);
            }
            foreach (var pair in groups)
            {
                var group = pair.Value; var tile = catalog.Sources[group[0].TileUuid]; string type = registered[tile.Path];
                int x0 = group.Min(x => x.X), y0 = group.Min(x => x.Y), x1 = group.Max(x => x.X) + 1, y1 = group.Max(x => x.Y) + 1;
                var entity = new MapEntity { StableId = "place:" + pair.Key, Name = PlaceName(type), Layer = "landmarks", Family = "LANDMARK", Subtype = type,
                    Uuid = tile.Uuid, WorldId = 1, CellX = (int)Math.Floor((x0 + x1) * .5), CellY = (int)Math.Floor((y0 + y1) * .5),
                    Position = new MapVector3 { X = (x0 + x1) * 32.0, Y = (y0 + y1) * 32.0, Z = group.Average(x => x.SouthWest.Elevation) },
                    Bounds = new MapBounds3 { Minimum = new MapVector3 { X = x0 * 64, Y = y0 * 64 }, Maximum = new MapVector3 { X = x1 * 64, Y = y1 * 64, Z = 4 } },
                    Rotation = new MapQuaternion { W = 1 }, Scale = new MapVector3 { X = 1, Y = 1, Z = 1 }, Source = "SAVED TILE + INSTALLED POI REGISTRY", Confidence = "REGISTERED SITE · FOOTPRINT CENTRE", Lifecycle = "OFFLINE SITE" };
                var fields = new Dictionary<string, string> { { "Registered type", type }, { "Tile", Path.GetFileName(tile.Path) }, { "Saved footprint", group.Count + " cells" } };
                entities.Add(entity); details[entity.StableId] = Detail(entity, "Registered landmark in the saved terrain. The marker frames the site; it does not identify an exact entrance or confirm quest/loot state.", fields);
            }
        }

        internal static string PlaceName(string type)
        {
            string text = type.Substring(4).Replace("MECHANICSTATION", "MECHANIC STATION").Replace("PACKINGSTATIONVEG", "VEGETABLE PACKING STATION")
                .Replace("PACKINGSTATIONFRUIT", "FRUIT PACKING STATION").Replace("RUINCITY", "RUIN CITY").Replace("CRASHEDSHIP", "CRASHED SHIP")
                .Replace("GROWLAB", "GROW LAB").Replace("SILODISTRICT", "CHEMICAL SILO DISTRICT").Replace("HIDEOUT", "TRADER HIDEOUT")
                .Replace("CHEMLAKE", "CHEMICAL LAKE").Replace("CHEMPOOL", "CHEMICAL POOL")
                .Replace("CRASHSITE", "CRASH SITE").Replace("BURNTFOREST", "BURNT FOREST").Replace("AUTUMNFOREST", "AUTUMN FOREST")
                .Replace("BUILDERQUEST", "BUILDER QUEST").Replace("FARMBOTSCRAPYARD", "FARMBOT SCRAPYARD")
                .Replace("SCHEMATICSTATION", "SCHEMATIC STATION");
            text = Regex.Replace(text, @"_(XL|LARGE|MEDIUM)$", "").Replace('_', ' ');
            text = Regex.Replace(text, @"([A-Z])([0-9]+)", "$1 $2");
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
        }

        internal static string Parent(string id)
        {
            const string prefix = "world-asset:creation:";
            if (id == null || !id.StartsWith(prefix, StringComparison.Ordinal)) return null;
            int last = id.LastIndexOf(':'); return last > prefix.Length ? id.Substring(prefix.Length, last - prefix.Length) : null;
        }
        private static MapEntity FromShape(MapWorldAssetPlacement shape, string layer, string prefix, string name)
        { return new MapEntity { StableId = prefix + shape.SourceEntityId, Name = name, Layer = layer, Family = layer.ToUpperInvariant(), Subtype = "SAVED SHAPE", Uuid = shape.Uuid,
            WorldId = 1, CellX = shape.CellX, CellY = shape.CellY, Position = shape.Position, Rotation = shape.Rotation, Scale = shape.Scale,
            Bounds = new MapBounds3 { Minimum = shape.Position, Maximum = new MapVector3 { X = shape.Position.X + .5, Y = shape.Position.Y + .5, Z = shape.Position.Z + .5 } },
            Source = "SAVE RIGIDBODY + CHILDSHAPE", Confidence = "EXACT SAVED SHAPE", Lifecycle = "OFFLINE SAVED STATE" }; }
        private static MapEntityDetail Detail(MapEntity e, string summary, Dictionary<string, string> fields)
        { return new MapEntityDetail { SchemaVersion = 1, StableId = e.StableId, Title = e.Name, Summary = summary, Fields = fields, RelatedStableIds = new List<string>(), Warnings = new List<string>() }; }
    }
}
