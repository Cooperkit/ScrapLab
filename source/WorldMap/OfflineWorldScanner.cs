using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed class OfflinePlacementRegion
    {
        public int X { get; set; }
        public int Y { get; set; }
        public Dictionary<string, int> Counts { get; set; }
        public Dictionary<string, double[]> Reach { get; set; }
    }

    // A map framing hint. Never replace the physical endpoint with the
    // visible opening, or change the saved route in the shared directory.
    internal sealed class OfflinePortalLanding
    {
        public string Id { get; set; }
        public MapVector3 Position { get; set; }
        public string Kind { get; set; }
        public double Height { get; set; }
    }

    internal sealed class OfflineWorldView
    {
        public double XMin { get; set; }
        public double XMax { get; set; }
        public double YMin { get; set; }
        public double YMax { get; set; }
        public double ZMin { get; set; }
        public double ZMax { get; set; }
        public double FocusZ { get; set; }
        public MapVector3 Entrance { get; set; }
        public MapVector3 Overview { get; set; }
        public object Environment { get; set; }
        public List<OfflineRoomBox> Rooms { get; set; }
        public List<MapVector3> Levels { get; set; }
        public Dictionary<string, string> LevelNames { get; set; }
        public List<OfflineMapPlace> Places { get; set; }
        public List<OfflinePortalLanding> Landings { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public int Sections { get; set; }
        public int Missing { get; set; }
        // A cell summary is one marker even if it represents hundreds of
        // objects. Keep placement totals separate from entity/assembly counts.
        public Dictionary<string, int> Placements { get; set; }
        public List<OfflinePlacementRegion> Regions { get; set; }
        public Dictionary<string, double[]> LoadingBounds { get; set; }
        public string Coverage { get; set; }
        public string Note { get; set; }
        public SavedArenaTrack Track { get; set; }

        private static bool SameShaft(MapVector3 point, MapVector3 anchor)
        {
            double dx = point.X - anchor.X, dy = point.Y - anchor.Y;
            return dx * dx + dy * dy < 1;
        }

        // The gate and the installed Exit surround are mounted on the
        // same side of the transfer point. Test in the placed frame so a
        // rotated building and a different floor use the same check.
        private static MapVector3 EmergencyGate(MapVector3 p, List<MapVector3> surrounds,
            List<MapVector3> gates)
        {
            if (surrounds == null || gates == null) return null;
            MapVector3 match = null;
            foreach (var gate in gates)
            {
                double dx = gate.X - p.X, dy = gate.Y - p.Y;
                double radius = dx * dx + dy * dy;
                if (radius < 6.25 || radius > 12.25 || gate.Z - p.Z < .5 || gate.Z - p.Z > 1.5)
                    continue;
                foreach (var door in surrounds)
                {
                    if (p.Z - door.Z < 1 || p.Z - door.Z > 2.5 ||
                        Math.Abs(door.X - p.X - dx * 2 / 3) > .35 ||
                        Math.Abs(door.Y - p.Y - dy * 2 / 3) > .35) continue;
                    if (match != null) return null;
                    match = gate;
                }
            }
            return match;
        }

        internal static List<OfflinePortalLanding> MatchLandings(
            IEnumerable<OfflineEndpoint> endpoints, List<MapVector3> chutes,
            List<MapVector3> exits, List<MapVector3> ceilings,
            List<MapVector3> surrounds = null, List<MapVector3> gates = null)
        {
            var found = new List<OfflinePortalLanding>();
            foreach (var endpoint in endpoints)
            {
                var p = endpoint.Position;
                if (!endpoint.Exact || p == null) continue;
                var roof = ceilings.Where(c => SameShaft(p,c) && c.Z - p.Z > 1 &&
                    c.Z - p.Z < 3).Take(2).ToList();
                var mouth = chutes.Where(c => SameShaft(p,c) && c.Z - p.Z > 6 &&
                    c.Z - p.Z < 24).Take(2).ToList();
                var emergency = endpoint.Destination == 1 ? EmergencyGate(p, surrounds, gates) : null;
                if (roof.Count + mouth.Count + (emergency == null ? 0 : 1) != 1) continue;
                if (mouth.Count == 1 && !exits.Any(e => SameShaft(p,e) &&
                    p.Z - e.Z > 4 && p.Z - e.Z < 16)) continue;
                found.Add(new OfflinePortalLanding {
                    Id = endpoint.Id, Position = p,
                    Kind = emergency != null ? "emergency" : roof.Count == 1 ? "lift" : "chute",
                    Height = emergency != null ? emergency.Z : roof.Count == 1 ? roof[0].Z : mouth[0].Z
                });
            }
            return found;
        }

        internal static OfflineWorldView Measure(OfflineWorldLayout layout, MapWorldAssetScene scene,
            OfflineWorldSources sources, List<MapLayerSnapshot> layers, WorldVoxelField field, CancellationToken token)
        {
            var guide = new OfflineHeightGuide(layout.World.Kind, field);
            var registry = sources.Registry;
            var points = new List<MapVector3>();
            var structure = new List<MapVector3>();
            var chutes = new List<MapVector3>();
            var exits = new List<MapVector3>();
            var ceilings = new List<MapVector3>();
            var surrounds = new List<MapVector3>();
            var gates = new List<MapVector3>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var occupied = new Dictionary<long, OfflinePlacementRegion>();
            const int step = WorldAssetChunkService.ChunkSize;
            // Projected cells already store the rotated local offsets. Index
            // only actual placements, never an uninstantiated blueprint.
            bool indexed = true;
            Func<string, MapVector3, OfflinePlacementRegion> count = (family, point) => {
                if (String.IsNullOrEmpty(family)) { indexed = false; return null; }
                int total;
                counts.TryGetValue(family, out total);
                counts[family] = total + 1;
                if (!indexed) return null;
                int x = (int)Math.Floor(point.X / step) * step;
                int y = (int)Math.Floor(point.Y / step) * step;
                long key = ((long)x << 32) | (uint)y;
                OfflinePlacementRegion region;
                if (!occupied.TryGetValue(key, out region))
                {
                    if (occupied.Count >= 4096) { indexed = false; return null; }
                    occupied[key] = region = new OfflinePlacementRegion {
                        X = x, Y = y, Counts = new Dictionary<string, int>(StringComparer.Ordinal) };
                }
                region.Counts.TryGetValue(family, out total);
                region.Counts[family] = total + 1;
                return region;
            };
            foreach (var cell in layout.Cells.Values)
            {
                MapWorldAssetTemplateCell template;
                if (!scene.Templates.TryGetValue(scene.TemplateKey(cell), out template)) continue;
                foreach (var item in template.Placements)
                {
                    if (WorldAssetSceneBuilder.IsAuthoredBlueprint(item.SourceKind)) continue;
                    if (cell.ProjectedKey == null && cell.Rotation != 0) indexed = false;
                    var p = new MapVector3 { X = cell.X * 64 + item.Position.X,
                        Y = cell.Y * 64 + item.Position.Y, Z = item.Position.Z };
                    WorldAssetSceneBuilder.IncludeFootprint(sources, count(item.Family, p),
                        item.Uuid, item.Family, p, item.Rotation, item.Scale, token);
                    points.Add(p);
                    if (item.Family == "structures")
                    {
                        structure.Add(p);
                        guide.Consider(item.Name, item.SourceKind, p, item.Proxy, sources, item.Uuid, item.Rotation, item.Scale);
                    }
                    if (layout.World.Kind == "dungeon" && item.Name == "Env Minidungeon Garbagechute")
                        chutes.Add(p);
                    if (layout.World.Kind == "warehouse")
                    {
                        if (item.SourceKind == "ASSET" && item.Name == "Exit") surrounds.Add(p);
                        if (item.SourceKind == "KINEMATIC" && item.Name == "Kin Door Exitgate") gates.Add(p);
                    }
                }
            }
            foreach (var item in scene.PersistentCells.Values.SelectMany(c => c))
            {
                WorldAssetSceneBuilder.IncludeFootprint(sources, count(item.Family, item.Position),
                    item.Uuid, item.Family, item.Position, item.Rotation, item.Scale, token);
                points.Add(item.Position);
                // Stored poses replace template kinematics. Check both
                // collections so the gate is recognized in either state.
                if (layout.World.Kind == "warehouse" && item.SourceKind == "KINEMATIC" &&
                    item.Name == "Kin Door Exitgate") gates.Add(item.Position);
                if (item.SourceKind == "CREATION_PART")
                {
                    if (item.Name == "Obj Survivalobject Elevatorceiling") ceilings.Add(item.Position);
                    if (item.Name == "Minidungeon Exit Portal") exits.Add(item.Position);
                }
                if (layout.World.Kind != "warehouse" && (item.Family == "structures" ||
                    (item.Family == "creations" && layout.World.Kind != "arena")))
                {
                    structure.Add(item.Position);
                    guide.Consider(item.Name, item.SourceKind, item.Position, item.Proxy, sources, item.Uuid, item.Rotation, item.Scale);
                }
            }
            points.AddRange(layers.SelectMany(l => l.Entities).Where(o => o.Subtype != "CELL SUMMARY")
                .Select(o => o.Position));
            var endpoints = registry.Portals.Where(p => p.World == layout.World.Id && p.Exact)
                .OrderBy(p => p.Destination == 0 ? 1 : 0).ToList();
            if (points.Count == 0) points.Add(new MapVector3());
            var entrance = endpoints.Count > 0 ? endpoints[0].Position : null;
            var orderedZ = points.Select(p => p.Z).OrderBy(z => z).ToList();
            var result = new OfflineWorldView {
                XMin = points.Min(p => p.X) - 24, XMax = points.Max(p => p.X) + 24,
                YMin = points.Min(p => p.Y) - 24, YMax = points.Max(p => p.Y) + 24,
                ZMin = Math.Floor(orderedZ.First()) - 16, ZMax = Math.Ceiling(orderedZ.Last()) + 20,
                FocusZ = entrance == null ? orderedZ[orderedZ.Count / 2] : entrance.Z,
                Entrance = entrance, Sections = layout.Sections.Count, Missing = layout.Unresolved,
                Landings = MatchLandings(endpoints, chutes, exits, ceilings, surrounds, gates),
                Placements = counts,
                LoadingBounds = WorldAssetSceneBuilder.LoadingBounds(sources, scene.UsedUuids),
                Regions = indexed ? occupied.Values.OrderBy(r => r.Y).ThenBy(r => r.X).ToList() : null,
                Coverage = "INSTALLED INTERIOR + SAVE", Note = ""
            };
            result.Rooms = OfflineEnvironment.Rooms(sources, layout, scene.InteriorRooms, structure, token);
            if (layout.Sections.Count == 0)
            {
                result.Coverage = layout.World.Kind == "arena" ? "SAVED ARENA POSE" : "SAVED OBJECTS";
                result.Note = layout.World.Kind == "arena" ?
                    "Saved carts, units and parts are shown at rest. No verified tunnel sequence is available." :
                    layout.World.Kind == "warehouse" && layout.Unresolved > 0 ?
                    "The installed game lacks this floor tile. Saved builds, objects and lifts remain visible." :
                    "No supported installed terrain layout is available for this world.";
            }
            else if (layout.Unresolved != 0 || scene.Warnings.Count > 0)
            {
                result.Coverage = "PARTIAL INTERIOR";
                result.Note = "Some installed terrain sections or assets could not be reconstructed.";
            }
            if (layout.World.Kind != "warehouse" && structure.Count >= 8)
                result.ChooseOverview(structure, layout.World.Kind, guide);
            if (scene.Track != null)
            {
                result.Track = scene.Track;
                result.Coverage = "SAVED TRAIN + TRACK";
                result.Note = String.Format(CultureInfo.InvariantCulture,
                    "Saved cars and {0} track sections at {1:F2} s. The encounter was {2}. " +
                    "Use the section menu to visit the last track positions. Scenery is a reconstruction at rest.",
                    scene.Track.Sections.Count, scene.Track.Seconds, scene.Track.Active ? "active" : "inactive");
                // Preserve the car overview. Extend inspection only, never the
                // physical world grid, portal coordinates or saved object index.
                foreach (var section in scene.Track.Sections)
                {
                    result.XMin = Math.Min(result.XMin, section.Low.X - 256);
                    result.XMax = Math.Max(result.XMax, section.High.X + 256);
                    result.YMin = Math.Min(result.YMin, section.Low.Y - 256);
                    result.YMax = Math.Max(result.YMax, section.High.Y + 256);
                    result.ZMin = Math.Min(result.ZMin, section.Low.Z - 64);
                    result.ZMax = Math.Max(result.ZMax, section.High.Z + 64);
                }
            }
            return result;
        }

        // The nearest placement can be a lone cable in a gap between rooms.
        // Consider only starts with a sparse centre. Reuse the chosen height
        // and frame, keeping links, Home and session cameras independent.
        internal void CenterDungeonRoom(List<MapVector3> band)
        {
            double high = Overview.Z + 3.75; // dungeon Cutaway in indoor.js
            var visible = band.Where(p => p.Z <= high).ToList();
            if (visible.Count < 12 || visible.Where(p =>
                (p.X - Overview.X) * (p.X - Overview.X) +
                (p.Y - Overview.Y) * (p.Y - Overview.Y) <= 24 * 24).Take(6).Count() == 6) return;

            var rooms = visible.GroupBy(p => new {
                X = Math.Floor(p.X / 16), Y = Math.Floor(p.Y / 16)
            }).Select(g => new {
                X = g.Average(p => p.X), Y = g.Average(p => p.Y), Count = g.Count()
            }).OrderByDescending(g => g.Count).ThenBy(g => g.X).ThenBy(g => g.Y)
                .Take(1024).ToList();
            double best = 0;
            foreach (var room in rooms.Take(128))
            {
                if (room.Count < 6) break;
                double score = 0;
                foreach (var other in rooms)
                {
                    double dx = 2 * Math.Abs(other.X - room.X) / Width;
                    double dy = 2 * Math.Abs(other.Y - room.Y) / Height;
                    if (dx < 1 && dy < 1)
                        score += other.Count * (.45 + (1 - dx) * (1 - dy));
                }
                if (score <= best) continue;
                best = score;
                Overview.X = room.X;
                Overview.Y = room.Y;
            }
        }

        private void ChooseOverview(List<MapVector3> points, string kind, OfflineHeightGuide guide)
        {
            // A portal can be at the bottom of a remote lift shaft. Start on
            // a populated level without changing the true linked destination.
            var scores = new Dictionary<int, double>();
            foreach (var p in points)
            {
                int h = (int)Math.Floor(p.Z);
                for (int i = h - 3; i <= h + 4; i++)
                {
                    double value;
                    scores.TryGetValue(i, out value);
                    scores[i] = value + Math.Max(0, 4 - Math.Abs(i - p.Z));
                }
            }
            int z = scores.OrderByDescending(k => k.Value).ThenBy(k => Math.Abs(k.Key - FocusZ))
                .ThenBy(k => k.Key).First().Key;
            var band = kind == "arena" ? points : points.Where(p => Math.Abs(p.Z - z) <= 6).ToList();
            var xs = band.Select(p => p.X).OrderBy(v => v).ToList();
            var ys = band.Select(p => p.Y).OrderBy(v => v).ToList();
            int lo = band.Count / 12, hi = band.Count - 1 - lo;
            double x = (xs[lo] + xs[hi]) * .5, y = (ys[lo] + ys[hi]) * .5;
            // Disconnected outposts can have only solid rock at their mean.
            // Snap the framing to the nearest occupied area in that case.
            var nearest = band.OrderBy(p => (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y)).First();
            if (kind != "arena" && (Math.Abs(nearest.X - x) > 28 || Math.Abs(nearest.Y - y) > 28))
            { x = nearest.X; y = nearest.Y; }
            Overview = new MapVector3 { X = x, Y = y, Z = z };
            double padding = kind == "arena" ? 30 : 48;
            Width = Math.Min(348, xs[hi] - xs[lo] + padding);
            Height = Math.Min(296, ys[hi] - ys[lo] + padding);

            // Separate local maxima only. These are useful inspection bands,
            // never a claim about the game's official floor numbering.
            if (kind == "arena") return;
            if (kind == "dungeon") CenterDungeonRoom(band);
            Places = guide.Places();
            LevelNames = new Dictionary<string, string>();
            Levels = new List<MapVector3>();
            foreach (var peak in scores.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key))
            {
                if (Levels.Count >= 6 || peak.Value < Math.Max(22, scores[z] * .055)) break;
                int level = peak.Key;
                if (Math.Abs(level - z) < 8 || Levels.Any(p => Math.Abs(p.Z - level) < 8)) continue;
                double adjacent;
                if ((scores.TryGetValue(level - 1, out adjacent) && adjacent > peak.Value) ||
                    (scores.TryGetValue(level + 1, out adjacent) && adjacent > peak.Value)) continue;
                var local = points.Where(p => Math.Abs(p.Z - level) <= 3).ToList();
                if (local.Count < 8) continue;
                var target = guide.Level(local, level);
                if (target == null) continue;
                Levels.Add(target.Point);
                if (target.Name != null)
                    LevelNames.Add(level.ToString(CultureInfo.InvariantCulture), target.Name);
            }
            Levels.Sort((a, b) => b.Z.CompareTo(a.Z));
        }
    }

    internal static partial class WorldMapOfflineScanner
    {
        private static void AddMotionCoverage(List<MapCoverage> coverage, MapWorldAssetScene scene)
        {
            if (scene.RecordedPoses <= 0) return;
            coverage.Add(new MapCoverage {
                Key = "mechanisms", State = "SAVED MOTION",
                AvailableCount = scene.RecordedPoses, MappedCount = scene.ResolvedPoses,
                Explanation = String.Format(CultureInfo.InvariantCulture,
                    "{0:N0} matched saved poses, including {1:N0} displaced mechanisms. " +
                    "Other objects keep their authored position. Unmatched records can be temporary or removed objects.",
                    scene.ResolvedPoses, scene.MovedPoses)
            });
        }

        internal static WorldMapScanData Interior(WorldMapScanData owner, OfflineWorldSources sources,
            OfflineDestination world, CancellationToken token)
        {
            var timer = Stopwatch.StartNew();
            var timings = new Dictionary<string, long>();
            long last = 0;
            Action<string> step = key =>
            {
                long elapsed = timer.ElapsedMilliseconds;
                timings.Add(key, elapsed - last);
                last = elapsed;
            };
            int id = world.Id;
            if (id <= 1 || id >= 65534) throw new ArgumentException("Invalid interior world.");
            string path = owner.SourcePath;
            var layout = OfflineWorldLayout.Read(path, world, sources.Catalog, token);
            string fingerprint = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                "INTERIOR-4|" + owner.Fingerprint + "|" + id.ToString(CultureInfo.InvariantCulture)));
            step("layout");
            // A single request owns the builder. Only the template task may
            // add projected display cells. The field reads the original
            // immutable sections, tunnel records and bounds. Physical records
            // have a separate database handle. Join before combining anything.
            var workers = Math.Max(1, Math.Min(8, Environment.ProcessorCount - 1));
            int fieldWorkers = world.Depth == 4 || world.Depth == 6 ? Math.Max(1, (workers - 1) / 2) : 1;
            int templateWorkers = Math.Max(1, Math.Min(4, workers - 1 - fieldWorkers));
            MapWorldAssetScene scene = null;
            CreationScanSnapshot creations = null;
            WorldVoxelField voxels = null;
            long templateTime = 0, physicalTime = 0, fieldTime = 0;
            try
            {
                Parallel.Invoke(new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = workers },
                    () =>
                    {
                        long start = timer.ElapsedMilliseconds;
                        creations = sources.Physical.Read(path, id, token);
                        physicalTime = timer.ElapsedMilliseconds - start;
                    },
                    () =>
                    {
                        long start = timer.ElapsedMilliseconds;
                        scene = WorldAssetSceneBuilder.BuildInterior(sources.GameRoot, sources.Assets,
                            sources.Catalog, layout, fingerprint, token, OfflineTileState.Read(path, id, token),
                            templateWorkers);
                        WorldAssetSceneBuilder.PrimeFootprints(sources, scene.UsedUuids, templateWorkers, token);
                        templateTime = timer.ElapsedMilliseconds - start;
                    },
                    () =>
                    {
                        long start = timer.ElapsedMilliseconds;
                        voxels = WorldVoxelField.Build(path, world, layout, sources.Catalog, null,
                            token, fieldWorkers);
                        fieldTime = timer.ElapsedMilliseconds - start;
                    });
            }
            catch (AggregateException error)
            {
                token.ThrowIfCancellationRequested();
                throw error.Flatten().InnerExceptions.FirstOrDefault() ?? error;
            }
            // Individual elapsed times can overlap. DurationMilliseconds is wall time.
            timings.Add("physical", physicalTime);
            timings.Add("templates", templateTime);
            timings.Add("voxels", fieldTime);
            last = timer.ElapsedMilliseconds;
            if (creations.Fingerprint != owner.Snapshot.DatabaseFingerprint)
                throw new InvalidOperationException("Save identity changed during world reconstruction.");
            long tick = sources.Activity.GameTick;
            var dropped = new HashSet<long>(sources.Activity.DroppedItems.Where(item => item.WorldId == id)
                .Select(item => item.EntityId));
            WorldAssetSceneBuilder.AddPersistentHarvestables(scene, sources.Assets,
                creations, dropped, token, id);
            WorldAssetSceneBuilder.AddPhysicalCreations(scene, sources.Assets, creations, token);
            WorldAssetSceneBuilder.AddStoredObjects(path, world, sources.Assets, scene, token);
            if (world.Kind == "arena")
                WorldAssetSceneBuilder.AddArenaTrack(path, sources.GameRoot, id, scene, token);
            foreach (var bucket in scene.PersistentCells.Values)
                if (bucket.Count > 0) layout.EnsureCell(bucket[0].CellX, bucket[0].CellY);
            scene.Fires = WorldMapEffectScene.ReadFires(path, token, id);
            step("instances");
            var layers = NewLayers();
            var byKey = layers.ToDictionary(l => l.Key, StringComparer.OrdinalIgnoreCase);
            var details = new Dictionary<string, MapEntityDetail>(StringComparer.OrdinalIgnoreCase);
            var icons = new Dictionary<string, string>(StringComparer.Ordinal);
            int omitted = 0;
            foreach (var item in creations.Creations)
            {
                if (String.Equals(item.EntityKind, "HARVESTABLE", StringComparison.OrdinalIgnoreCase)) continue;
                if (!Finite(item.Position)) { omitted++; continue; }
                string layer = IsLoose(item) ? "loose" : "creations";
                MapEntity entity = CreationEntity(item, layer, tick);
                byKey[layer].Entities.Add(entity);
                details[entity.StableId] = CreationDetail(item, entity);
            }
            ReadAdditionalRecords(path, tick, byKey, details, icons, token, id, sources.Registry, sources.Units);
            AddActivity(sources.Activity, tick, byKey, details, id);
            foreach (var item in layers.SelectMany(l => l.Entities)) layout.EnsureCell(item.CellX, item.CellY);
            if (layout.Cells.Count == 0) layout.EnsureCell(0, 0);
            var cells = layout.Cells.Values.OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
            var bounds = new MapCellBounds {
                XMin = cells.Min(c => c.X), XMax = cells.Max(c => c.X),
                YMin = cells.Min(c => c.Y), YMax = cells.Max(c => c.Y)
            };
            step("objects");
            WorldMapDiscoveryRecords.Add(path, sources.GameRoot, sources.Catalog,
                cells, scene, byKey, details, token, id);
            var view = OfflineWorldView.Measure(layout, scene, sources, layers, voxels, token);
            view.Environment = OfflineEnvironment.Interior(sources.Assets, layout);
            foreach (var entity in WorldAssetSceneBuilder.BuildSummaries(scene, cells, tick))
            {
                entity.WorldId = id;
                byKey[entity.Layer].Entities.Add(entity);
            }
            step("discovery");
            voxels.IncludeIn(view);
            if (voxels.Veins > 0)
                view.Note = (view.Note + " Ore seams use saved paths. Their procedural edges are approximate.").Trim();
            if (voxels.Unsupported > 0)
            {
                view.Coverage = "PARTIAL INTERIOR";
                view.Note = (view.Note + " Some voxel data could not be reconstructed.").Trim();
            }
            var coverage = BuildCoverage(layers, creations, sources.Activity, omitted, 0);
            AddMotionCoverage(coverage, scene);
            coverage.Add(new MapCoverage { Key = "interior", State = view.Coverage,
                AvailableCount = layout.Sections.Count + layout.Unresolved, MappedCount = layout.Sections.Count,
                Explanation = view.Note });
            var snapshot = new MapBaseSnapshot
            {
                SchemaVersion = WorldMapContract.SchemaVersion,
                SnapshotId = "offline-" + ShortHash(fingerprint),
                SourceMode = owner.Snapshot.SourceMode, SaveFingerprint = fingerprint,
                DatabaseFingerprint = owner.Snapshot.DatabaseFingerprint, GameVersion = owner.Snapshot.GameVersion,
                LegacyMapOnly = sources.Registry.Legacy,
                SteamBuildId = owner.Snapshot.SteamBuildId, CreatedUtc = owner.Snapshot.CreatedUtc,
                TerrainFidelity = view.Coverage, TerrainCells = cells, UnitSeedIcons = icons,
                TerrainSurfaceProfiles = new List<MapTerrainSurfaceProfile>(), Layers = layers,
                Coverage = coverage, Warnings = layout.Warnings.Concat(scene.Warnings).ToList(),
                World = new MapWorldDefinition {
                    Id = id, Name = world.Name, Kind = world.Kind, Seed = world.Seed,
                    CellSize = 64, Bounds = bounds, Origin = new MapVector3(),
                    CoordinateSystem = owner.Snapshot.World.CoordinateSystem
                }
            };
            if (view.Note.Length != 0) snapshot.Warnings.Add(view.Note);
            token.ThrowIfCancellationRequested();
            var data = BuildData(path, fingerprint, fingerprint, owner.InstallationFingerprint,
                false, timer.ElapsedMilliseconds, snapshot, details, scene);
            data.AssetCatalog = sources.Assets;
            data.Generation = owner.Generation;
            data.Interior = view;
            data.Layout = layout;
            data.TerrainCatalog = sources.Catalog;
            data.Voxels = voxels;
            step("index");
            AttachTelemetry(data, timings, null);
            data.DurationMilliseconds = timer.ElapsedMilliseconds;
            return data;
        }
    }
}
