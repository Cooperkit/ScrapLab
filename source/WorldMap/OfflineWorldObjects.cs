using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal static partial class WorldAssetSceneBuilder
    {
        private const string BuriedItemContainer = "6905ab4d-1349-4ca2-bd8f-5eb69abb11a0";

        private static double Fraction(double value) { return value - Math.Floor(value); }

        // CrudeOre uses the contents' ShapeRenderable, not the invisible container.
        private static void ResolveBuriedItems(SqliteDatabase db, int world, WorldAssetCatalog assets,
            MapWorldAssetScene scene, HashSet<string> used, CancellationToken token)
        {
            var pending = scene.PersistentCells.Values.SelectMany(a => a).Where(p =>
                p.Uuid == BuriedItemContainer && p.SourceKind == "HARVESTABLE").ToDictionary(p => p.SourceEntityId);
            if (pending.Count == 0) return;
            using (var row = db.Prepare("SELECT key,data FROM ScriptData WHERE worldId=? " +
                "AND uid=X'2A3EEC65A45954B7BF5F4242D2310893' AND length(key)=4 AND length(data)<=65536"))
            {
                row.BindInt64(1, world);
                while (row.Read())
                {
                    token.ThrowIfCancellationRequested();
                    byte[] key = row.GetBlob(0);
                    long id = BitConverter.ToUInt32(key, 0);
                    MapWorldAssetPlacement p;
                    if (!pending.TryGetValue(id, out p)) continue;
                    ScriptPayload script;
                    try { script = LuaStorage.ParseScriptData(row.GetBlob(1)); }
                    catch (InvalidDataException) { continue; }
                    var item = script.Value as LuaTable;
                    if (item == null || script.WorldId != world || !key.SequenceEqual(script.Key)) continue;
                    var uuid = item.Get("uuid") as LuaUserData;
                    if (uuid == null || String.IsNullOrEmpty(uuid.Uuid)) continue;
                    var def = assets.Find(uuid.Uuid);
                    if (def == null || !def.Visible) continue;
                    bool block = def.SourceKind == "SHAPE_BLOCK" && !String.IsNullOrEmpty(def.DiffuseRoute);
                    if (!block && !def.MeshSupported) continue;
                    if (block) p.VisualWidth = p.VisualDepth = p.VisualHeight = .25;
                    p.Uuid = def.Uuid; p.DefinitionId = def.DefinitionId; p.Name = def.Name;
                    p.Source = "SAVED BURIED ITEM"; p.Family = "rocks"; p.Proxy = false;
                    p.ContextName = "Buried salvage";
                    p.ColorMap = def.DefaultColorMap ?? new Dictionary<string, string>();
                    p.Color = def.ColorPalette == null ? "" : def.ColorPalette.FirstOrDefault() ?? "";
                    // Shape definitions already convert quarter-metre units in the renderer.
                    p.Scale = UnitScale();
                    var a = p.Position;
                    double roll = Math.PI * Fraction((a.X + a.Y * 57 + a.Z * 113) / 27);
                    double yaw = Math.PI * 2 * Fraction((a.Y + a.Z * 29 + a.X * 137) / 41);
                    p.Rotation = Multiply(RotationZ(yaw), new MapQuaternion {
                        X = Math.Sin(roll / 2), W = Math.Cos(roll / 2)
                    });
                    used.Add(p.Uuid);
                    pending.Remove(id);
                }
            }
            if (pending.Count > 0) scene.Warnings.Add(pending.Count + " buried items have no supported saved model.");
        }

        private sealed class SavedCart
        {
            internal string Name, Parent;
            internal MapVector3 Origin;
            internal MapQuaternion Basis;
            internal MapWorldAssetPlacement Placement;
        }

        internal static MapVector3 SavedPoint(object value)
        {
            var v = value as LuaUserData;
            if (v == null || v.Type != "Vec3" || !(Math.Abs(v.X) < 32768 &&
                Math.Abs(v.Y) < 32768 && Math.Abs(v.Z) < 32768)) return null;
            return new MapVector3 { X = v.X, Y = v.Y, Z = v.Z };
        }

        internal static MapQuaternion SavedRotation(object value)
        {
            var v = value as LuaUserData;
            if (v == null || v.Type != "Quat") return null;
            double m = v.X*v.X + v.Y*v.Y + v.Z*v.Z + v.W*v.W;
            if (!(m > .99 && m < 1.01)) return null;
            return Normalize(new MapQuaternion { X = v.X, Y = v.Y, Z = v.Z, W = v.W });
        }

        private static void ReadCart(LuaTable parts, LuaTable states, WorldAssetCatalog assets,
            Dictionary<string, SavedCart> result, int world)
        {
            if (parts == null || states == null) return;
            var scale = new MapVector3 { X = .25, Y = .25, Z = .25 };
            foreach (var entry in parts.Entries)
            {
                var part = entry.Value as LuaTable;
                var config = part == null ? null : part.Get("params") as LuaTable;
                string tag = config == null ? null : config.Get("storageTag") as string;
                if (String.IsNullOrEmpty(tag) || tag.Length > 96 || result.Count >= 4096) continue;
                var stored = states.Get(tag) as LuaTable;
                if (stored == null) continue;
                var uid = part.Get("uuid") as LuaUserData;
                var def = uid == null || String.IsNullOrEmpty(uid.Uuid) ? null : assets.Find(uid.Uuid);
                if (def == null || !def.Visible) continue;
                var original = SavedPoint(part.Get("createdPos"));
                var basis = SavedRotation(part.Get("createdRot"));
                if (original == null || basis == null) continue;
                var parent = config.Get("parentedKinematic") as LuaTable;
                result[tag] = new SavedCart {
                    Parent = parent == null ? null : parent.Get("rootName") as string,
                    Name = config.Get("name") as string, Origin = original, Basis = basis,
                    Placement = new MapWorldAssetPlacement {
                        StableId = "world-asset:arena:" + world + ":" + tag,
                        Family = "structures", Uuid = def.Uuid, DefinitionId = def.DefinitionId,
                        SourceKind = "KINEMATIC", Source = "SAVED DRILLBOT CART",
                        Name = def.Name, ContextName = "Drillbot train",
                        Position = SavedPoint(stored.Get("position")) ?? original,
                        Rotation = SavedRotation(stored.Get("rotation")) ?? basis,
                        Scale = scale, Color = "", ColorMap = def.DefaultColorMap,
                        Proxy = !def.MeshSupported
                    }
                };
            }
        }

        private static void ReadArena(SqliteDatabase db, int world, WorldAssetCatalog assets,
            MapWorldAssetScene scene, HashSet<string> used)
        {
            // Indoor storage is indexed by the string key. The owning ScriptData
            // world may be the Overworld, independently of the target arena.
            byte[] text = Encoding.UTF8.GetBytes("ts_" + world.ToString(CultureInfo.InvariantCulture) + ":(0,0)");
            byte[] key = new byte[] { 76, 85, 65, 0, 0, 0, 1, 4, 0, 0, 0, (byte)text.Length }.Concat(text).ToArray();
            var result = new Dictionary<string, SavedCart>(StringComparer.Ordinal);
            using (var row = db.Prepare("SELECT worldId,data FROM ScriptData WHERE " +
                "uid=X'2C3699B2FD9C503EA405CF73434E2E88' AND key=? AND length(data)<=4194304"))
            {
                row.BindBlob(1, key);
                while (row.Read())
                {
                    var payload = LuaStorage.ParseScriptData(row.GetBlob(1));
                    var root = payload.Value as LuaTable;
                    if (payload.WorldId != row.GetInt64(0) || !payload.Key.SequenceEqual(key) || root == null) continue;
                    var states = root.Get("kinematicStorage") as LuaTable;
                    var live = root.Get("drillbotKinematicsStorage") as LuaTable;
                    if (live == null || states == null || states.Count > 16384) continue;
                    ReadCart(live.Get("leftSideCart") as LuaTable, states, assets, result, world);
                    ReadCart(live.Get("rightSideCart") as LuaTable, states, assets, result, world);
                    var carts = live.Get("carts") as LuaTable;
                    if (carts != null)
                        foreach (var cart in carts.Entries) ReadCart(cart.Value as LuaTable, states, assets, result, world);
                }
            }
            var roots = result.Values.Where(v => String.IsNullOrEmpty(v.Parent) && !String.IsNullOrEmpty(v.Name))
                .GroupBy(v => v.Name).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
            foreach (var item in result.Values)
            {
                var p = item.Placement;
                SavedCart parent;
                if (!String.IsNullOrEmpty(item.Parent) && roots.TryGetValue(item.Parent, out parent))
                {
                    var q = parent.Basis;
                    var delta = Multiply(parent.Placement.Rotation,
                        new MapQuaternion { X = -q.X, Y = -q.Y, Z = -q.Z, W = q.W });
                    var offset = Rotate(delta, new MapVector3 {
                        X = p.Position.X - parent.Origin.X, Y = p.Position.Y - parent.Origin.Y,
                        Z = p.Position.Z - parent.Origin.Z
                    });
                    var pivot = parent.Placement.Position;
                    p.Position = new MapVector3 { X = pivot.X + offset.X, Y = pivot.Y + offset.Y, Z = pivot.Z + offset.Z };
                    p.Rotation = Multiply(delta, p.Rotation);
                }
                p.CellX = WorldMapCoordinates.WorldToCell(p.Position.X);
                p.CellY = WorldMapCoordinates.WorldToCell(p.Position.Y);
                used.Add(p.Uuid);
                AddPersistent(scene, p);
            }
        }

        internal static void AddStoredObjects(string path, OfflineDestination world, WorldAssetCatalog assets,
            MapWorldAssetScene scene, CancellationToken token)
        {
            var used = new HashSet<string>(scene.UsedUuids, StringComparer.OrdinalIgnoreCase);
            using (var db = SqliteDatabase.OpenReadOnly(path))
            {
                if (OfflineLegacyStorage.UsesChannels(db)) return;
                ResolveBuriedItems(db, world.Id, assets, scene, used, token);
                if (world.Kind == "arena") ReadArena(db, world.Id, assets, scene, used);
            }
            scene.UsedUuids = used.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
