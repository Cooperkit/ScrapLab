using System;
using System.Collections.Generic;
using System.Linq;

namespace ScrapLab.WorldMap
{
    internal sealed class OfflineMapPlace
    {
        public string Name { get; set; }
        public MapVector3 Point { get; set; }
        public MapVector3 Focus { get; set; }
        public string Layer { get; set; }
    }

    // One per interior build. Nothing here creates a portal, a saved entity
    // or an interaction. The menu can only focus positions in this scene.
    internal sealed class OfflineHeightGuide
    {
        private readonly WorldVoxelField field;
        private readonly string kind;
        private readonly Dictionary<MapVector3, string> anchors = new Dictionary<MapVector3, string>();
        private readonly Dictionary<MapVector3, MapVector3> framing = new Dictionary<MapVector3, MapVector3>();
        private readonly HashSet<MapVector3> physical = new HashSet<MapVector3>();
        private readonly Dictionary<string, List<MapVector3>> sites = new Dictionary<string, List<MapVector3>>();

        internal OfflineHeightGuide(string worldKind, WorldVoxelField voxels)
        {
            kind = worldKind;
            if (voxels != null && voxels.Count > 0 && voxels.Unsupported == 0) field = voxels;
        }

        private string Place(string name)
        {
            if (kind == "dungeon")
            {
                switch (name)
                {
                    case "Env Mechanical Controlbooth Open": return "Control booth";
                    case "Kin Minidungeon Waterpump": return "Water pump";
                    case "Env Minidungeon Sewerstructure": return "Sewer";
                    case "Env Minidungeon Plantvat01": return "Plant vats";
                    default: return null;
                }
            }
            if (kind != "underground") return null;
            switch (name)
            {
                case "Obj Smelter Deposit": return "Smelter intake";
                case "Env Minehub Casterbase": return "Caster";
                case "Obj Survivalobject Caster Output": return "Caster output";
                case "Env Minehub Vaultinterior": return "Vault";
                case "Obj Survivalobject Vendor": return "Vendor";
                case "Obj Survivalobject Partunlockstation": return "Part unlock station";
                case "Obj Survivalobject Mininghub Dispenserbot": return "Dispenser bot";
                case "Env Mechanical Controlbooth": return "Control booth";
                case "Kin Controlstation Spinconsole": return "Control console";
                case "Kin Door Gateexit": return "Exit gate";
                case "Kin Elevator Smalllift Parentable": return "Lift platform";
                case "Env Excavationsite Dirtconveyor": return "Dirt conveyor";
                case "Env Propanestation Generator Core": return "Generator core";
                case "Env Bosstrain Waitingroom": return "Waiting room";
                case "Bosstrain Frontplatform": return "Train platform";
                default: return null;
            }
        }

        internal void Consider(string name, string source, MapVector3 point, bool proxy,
            OfflineWorldSources sources = null, string uuid = null, MapQuaternion rotation = null, MapVector3 scale = null)
        {
            if (proxy || String.IsNullOrEmpty(name) || kind != "underground" && kind != "dungeon") return;
            if (source != "ASSET" && source != "KINEMATIC" && source != "CREATION_BLOCK" &&
                source != "CREATION_PART" && source != "CREATION_WEDGE") return;
            string label = Place(name);
            if (label != null)
            {
                List<MapVector3> group;
                if (!sites.TryGetValue(label, out group)) sites[label] = group = new List<MapVector3>();
                if (group.Count < 257)
                {
                    group.Add(point);
                    if (source == "CREATION_PART") physical.Add(point);
                    if (kind == "underground" && source == "ASSET")
                    {
                        var focus = WorldAssetSceneBuilder.InteriorFocus(sources, uuid, point, rotation, scale);
                        if (focus != null) framing[point] = focus;
                    }
                }
            }
            // A dropped item, harvestable or pile of supplies is a poor
            // substitute for the surrounding architecture, even when dense.
            if (source != "CREATION_PART" || label != null || name.StartsWith("Obj Structure ", StringComparison.Ordinal))
                anchors[point] = name;
        }

        private static double Distance(MapVector3 p, double x, double y)
        {
            return (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
        }

        internal List<OfflineMapPlace> Places()
        {
            var result = new List<OfflineMapPlace>();
            foreach (var pair in sites)
            {
                var group = pair.Value;
                if (group.Count > 256) continue;
                var place = group.First();
                if (group.Count > 1)
                {
                    // Use an actual point inside a cluster. Never average
                    // together two rooms or two floors of the same building.
                    int best = 0;
                    foreach (var p in group.OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z))
                    {
                        int count = group.Count(q => Distance(q, p.X, p.Y) <= 18 * 18 && Math.Abs(q.Z - p.Z) < 5);
                        if (count > best) { best = count; place = p; }
                    }
                    if (best < (pair.Key == "Plant vats" ? 3 : 2)) continue;
                }
                else if (pair.Key == "Plant vats") continue;
                MapVector3 focus;
                if (framing.TryGetValue(place, out focus) && !Exposed(focus, (int)Math.Round(focus.Z))) focus = null;
                if (focus == null && !Exposed(place, (int)Math.Round(place.Z))) continue;
                result.Add(new OfflineMapPlace {
                    Name = pair.Key, Point = place, Focus = focus,
                    Layer = physical.Contains(place) ? "creations" : "structures"
                });
            }
            return result.OrderByDescending(p => p.Point.Z).ThenBy(p => p.Name, StringComparer.Ordinal).Take(8).ToList();
        }

        // Reject a shortcut through a solid cap. Test several points so a
        // light fitting or a single voxel against a wall cannot hide a room.
        private bool Exposed(MapVector3 p, int level)
        {
            if (field == null) return true;
            int x = (int)Math.Floor(p.X), y = (int)Math.Floor(p.Y);
            int z = level + (kind == "dungeon" ? 3 : 5);
            int openings = 0;
            for (int dx = -4; dx <= 4; dx += 4)
                for (int dy = -4; dy <= 4; dy += 4)
                    if ((field.Sample(x + dx, y + dy, z) & 31) < 16 && ++openings >= 2) return true;
            return false;
        }

        private static string Cue(string name)
        {
            if (name.StartsWith("Env Ice Formation ", StringComparison.Ordinal)) return "Ice formations";
            if (name.StartsWith("Env Ruin Wall", StringComparison.Ordinal) ||
                name.StartsWith("Env Ruin Pillar", StringComparison.Ordinal)) return "Ruins";
            if (name.StartsWith("Env Undergroundstation Catwalk ", StringComparison.Ordinal)) return "Catwalks";
            if (name.StartsWith("Env Undergroundstation Scaffolding", StringComparison.Ordinal)) return "Scaffolding";
            if (name.StartsWith("Env Undergroundstation Ramp", StringComparison.Ordinal)) return "Ramps";
            if (name.StartsWith("Env Minidungeon Plantvat", StringComparison.Ordinal)) return "Plant vats";
            if (name.StartsWith("Env Minidungeon Corridor ", StringComparison.Ordinal)) return "Corridor";
            if (name.StartsWith("Env Bosstrain Lava", StringComparison.Ordinal)) return "Lava";
            if (name.StartsWith("Env Minehub Widestairs", StringComparison.Ordinal)) return "Stairs";
            if (name.StartsWith("Env Kinematicbase Rail", StringComparison.Ordinal)) return "Rails";
            if (name.StartsWith("Env Garbage ", StringComparison.Ordinal)) return "Scrap";
            return null;
        }

        // Some underground families use a second spelling in the game
        // catalogue. Keep the primary labels first. Secondary descriptions
        // need the same independent group of at least three nearby records.
        private static string SecondaryCue(string name)
        {
            if (name.StartsWith("Bosstrain Lavapuddle", StringComparison.Ordinal)) return "Lava";
            if (name.StartsWith("Bosstrain ", StringComparison.Ordinal) ||
                name.StartsWith("Kin Bosstrain ", StringComparison.Ordinal)) return "Train";
            if (name.StartsWith("Env Ruin ", StringComparison.Ordinal)) return "Ruins";
            if (name.StartsWith("Ice Formation ", StringComparison.Ordinal)) return "Ice formations";
            if (name == "Blk Ice" || name == "Wdg Ice") return "Ice blocks";
            if (name == "Blk Undergroundstation2x") return "Station blocks";
            if (name == "Blk Framework") return "Framework";
            if (name == "Blk Scrapmetal" || name == "Blk Scrapwood") return "Scrap blocks";
            if (name.StartsWith("Garbage Trashpile", StringComparison.Ordinal)) return "Scrap";
            if (name.StartsWith("Env Excavationsite Arm", StringComparison.Ordinal)) return "Mechanical arms";
            if (name.StartsWith("Env Excavation Concretesupport", StringComparison.Ordinal)) return "Supports";
            if (name.StartsWith("Kin Excavationelevator Gate", StringComparison.Ordinal)) return "Lift gates";
            if (name.StartsWith("Env Undergroundstation Pillar", StringComparison.Ordinal) ||
                name.StartsWith("Env Minidungeon Pillar", StringComparison.Ordinal)) return "Pillars";
            if (name.StartsWith("Env Undergroundstation Basicplatform", StringComparison.Ordinal) ||
                name.StartsWith("Genericscalable Platform", StringComparison.Ordinal)) return "Platforms";
            if (name.StartsWith("Env Building Pipesmall", StringComparison.Ordinal) ||
                name == "Env Verticalpipe Roundedbeams") return "Pipes";
            if (name.StartsWith("Env Warehouse Groundspotlight", StringComparison.Ordinal)) return "Spotlights";
            if (name.StartsWith("Env Minidungeon Vent", StringComparison.Ordinal)) return "Vents";
            if (name.StartsWith("Env Airducts Tubing", StringComparison.Ordinal)) return "Air ducts";
            return null;
        }

        // The nine samples in Exposed can find an opening beside a
        // support whose own centre is under several metres of rock.
        // Count one-metre samples above the target, below the active cut.
        private int Cover(MapVector3 point, int height)
        {
            int x = (int)Math.Floor(point.X), y = (int)Math.Floor(point.Y), count = 0;
            for (int offset = 1; offset < 6; offset++)
                if ((field.Sample(x, y, height + offset) & 31) >= 16) count++;
            return count;
        }

        internal OfflineMapPlace Level(List<MapVector3> local, int height)
        {
            var visible = local.Where(p => anchors.ContainsKey(p) && Exposed(p, height)).ToList();
            if (visible.Count == 0) return null;
            double x = visible.Select(p => p.X).OrderBy(v => v).ElementAt(visible.Count / 2);
            double y = visible.Select(p => p.Y).OrderBy(v => v).ElementAt(visible.Count / 2);
            var focus = visible.OrderBy(p => Distance(p, x, y)).First();
            Func<MapVector3, IEnumerable<MapVector3>> near = p =>
                visible.Where(q => Distance(q, p.X, p.Y) <= 24 * 24);
            // Bound the worst case even for thousands of placed blocks on
            // one floor. Keep a well populated median exactly where it was.
            int count = near(focus).Take(8).Count();
            if (count < 8)
            {
                var cells = visible.GroupBy(p => new { X = Math.Floor(p.X / 16), Y = Math.Floor(p.Y / 16) })
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.X).ThenBy(g => g.Key.Y).Take(32);
                foreach (var cell in cells)
                {
                    var p = cell.OrderBy(q => Distance(q, x, y)).First();
                    int size = near(p).Count();
                    if (size > count) { count = size; focus = p; }
                }
            }
            if (count < 3) return null;
            var group = near(focus).ToList();
            var names = group.Select(p => anchors[p]).ToList();
            Func<Func<string,string>,string> common = cue => names.Select(cue).Where(n => n != null)
                .GroupBy(n => n).Where(g => g.Count() >= 3)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => g.Key).FirstOrDefault();
            var label = common(Cue) ?? common(SecondaryCue);
            if (label != null && field != null && kind == "underground" && Cover(focus, height) >= 2)
            {
                // Only move to a real upper member of the same cluster.
                // Bound the search and preserve the original height and cue.
                var matches = group.Where(p => Cue(anchors[p]) == label ||
                    SecondaryCue(anchors[p]) == label).ToList();
                foreach (var p in matches.Where(q => q.Z >= height).OrderByDescending(q => q.Z)
                    .ThenBy(q => Distance(q, focus.X, focus.Y)).ThenBy(q => q.X).ThenBy(q => q.Y).Take(32))
                {
                    if (Cover(p, height) != 0 || matches.Where(q => Distance(q, p.X, p.Y) <= 24 * 24)
                        .Take(3).Count() < 3) continue;
                    focus = p;
                    break;
                }
            }
            return new OfflineMapPlace { Name = label, Point = new MapVector3 { X = focus.X, Y = focus.Y, Z = height } };
        }
    }
}
