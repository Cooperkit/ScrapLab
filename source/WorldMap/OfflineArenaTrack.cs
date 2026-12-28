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
    // The train stays in a small physical world. Its tunnel moves in the
    // opposite direction along a separate sequence of installed effect pieces.
    // Keep the two coordinate ranges and their ownership distinct.
    internal sealed class SavedArenaTrack
    {
        public double Seconds { get; set; }
        public bool Active { get; set; }
        public List<ArenaSection> Sections { get; set; }
        internal readonly List<MapEffectPlacement> Effects = new List<MapEffectPlacement>();
    }

    internal sealed class ArenaSection
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Shell { get; set; }
        public MapVector3 Point { get; set; }
        public double Length { get; set; }
        public MapVector3 Low { get; set; }
        public MapVector3 High { get; set; }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private static bool Finite(MapQuaternion value)
        {
            return value != null && WorldMapUtilities.IsFinite(value.X) &&
                WorldMapUtilities.IsFinite(value.Y) && WorldMapUtilities.IsFinite(value.Z) &&
                WorldMapUtilities.IsFinite(value.W);
        }

        // Local declarations in survival_constants.lua, terrain_drillbot.lua
        // and DrillbotWorld.lua. The portion after the save's last instance is
        // deliberately left unknown. It would require playing the encounter.
        private static class ArenaPath
        {
            private const double BaseSpeed = 330;
            private const int Samples = 32;
            private static readonly string[] Families = { "Combat", "Enter", "Rollercoaster",
                "Down", "End", "Cinematic", "DownTransition", "EndTransition", "Intro" };
            private static readonly string[] Labels = { "Combat", "Entry", "Coaster",
                "Descent", "Exit", "Cinematic", "Descent transition", "Exit transition", "Intro" };

            private sealed class Key
            {
                internal Transform Pose;
                internal double Speed;
                internal bool EaseIn;
                internal MapVector3[] Tangents;
            }

            private sealed class Piece
            {
                internal string Name;
                internal int Id;
                internal Transform Root;
                internal readonly List<Segment> Segments = new List<Segment>();
                internal readonly List<Dictionary<string, object>> Nodes = new List<Dictionary<string, object>>();
            }

            private static MapVector3 Lerp(MapVector3 a, MapVector3 b, double t)
            {
                return new MapVector3 { X = a.X + (b.X-a.X)*t, Y = a.Y + (b.Y-a.Y)*t, Z = a.Z + (b.Z-a.Z)*t };
            }

            private static double Distance(MapVector3 a, MapVector3 b)
            {
                double x = a.X-b.X, y = a.Y-b.Y, z = a.Z-b.Z;
                return Math.Sqrt(x*x + y*y + z*z);
            }

            private static MapQuaternion Slerp(MapQuaternion a, MapQuaternion b, double t)
            {
                double dot = a.X*b.X + a.Y*b.Y + a.Z*b.Z + a.W*b.W;
                double angle = Math.Acos(Math.Min(1, Math.Abs(dot)));
                double left = 1-t, right = t;
                if (angle > .00001)
                {
                    left = Math.Sin(angle*left) / Math.Sin(angle);
                    right = Math.Sin(angle*right) / Math.Sin(angle);
                }
                if (dot < 0) right = -right;
                return Normalize(new MapQuaternion { X = left*a.X+right*b.X, Y = left*a.Y+right*b.Y,
                    Z = left*a.Z+right*b.Z, W = left*a.W+right*b.W });
            }

            // Position follows a Bezier curve at distance-based progress.
            // Orientation follows the distance fraction, not the curve parameter.
            private sealed class Segment
            {
                internal readonly Key A, B;
                internal readonly MapVector3[] Points;
                private readonly double[] arc;
                internal readonly double Length;
                internal double Duration { get { return 2 * Length / (A.Speed + B.Speed); } }

                internal Segment(Key a, Key b)
                {
                    A = a; B = b;
                    Points = new[] { a.Pose.Position }.Concat(a.Tangents).Concat(new[] { b.Pose.Position }).ToArray();
                    if (Points.Length == 2) Length = Distance(Points[0], Points[1]);
                    else
                    {
                        arc = new double[Samples];
                        var previous = Points[0];
                        for (int i = 1; i < Samples; i++)
                        {
                            var p = Position((double)i / (Samples - 1));
                            arc[i] = arc[i-1] + Distance(previous, p);
                            previous = p;
                        }
                        Length = arc[Samples - 1];
                    }
                    if (!(Length > 0 && Length <= 65536)) throw new InvalidDataException("Invalid track segment length.");
                }

                private MapVector3 Position(double u)
                {
                    if (Points.Length == 2) return Lerp(Points[0], Points[1], u);
                    var p = (MapVector3[])Points.Clone();
                    for (int n = p.Length - 1; n > 0; n--)
                        for (int i = 0; i < n; i++) p[i] = Lerp(p[i], p[i+1], u);
                    return p[0];
                }

                internal Transform AtDistance(double t)
                {
                    t = Math.Max(0, Math.Min(1, t));
                    double u = t;
                    if (arc != null && t > 0 && t < 1)
                    {
                        int i = 1;
                        double d = t * Length;
                        while (i < Samples - 1 && arc[i] < d) i++;
                        double span = arc[i] - arc[i-1];
                        u = (i-1 + (span > 0 ? (d - arc[i-1]) / span : 0)) / (Samples-1);
                    }
                    return new Transform { Position = Position(u), Rotation = Slerp(A.Pose.Rotation, B.Pose.Rotation, t),
                        Scale = UnitScale() };
                }

                internal Transform AtTime(double seconds)
                {
                    double v = A.Speed + (B.Speed-A.Speed) * .5 * seconds / Duration;
                    double t = Math.Max(0, Math.Min(1, seconds * v / Length));
                    return AtDistance(A.EaseIn ? t*t : t);
                }
            }

            private static LuaTable Channel(SqliteDatabase db, int world, byte id)
            {
                var key = new byte[] { 76, 85, 65, 0, 0, 0, 1, 8, id };
                using (var row = db.Prepare("SELECT data FROM ScriptData WHERE worldId=?1 " +
                    "AND uid=X'2C3699B2FD9C503EA405CF73434E2E88' AND key=?2 AND length(data)<=4194304"))
                {
                    row.BindInt64(1, world); row.BindBlob(2, key);
                    if (!row.Read()) return null;
                    var payload = LuaStorage.ParseScriptData(row.GetBlob(0));
                    if (payload.WorldId != world || !key.SequenceEqual(payload.Key) || row.Read())
                        throw new InvalidDataException("Ambiguous saved track identity.");
                    return payload.Value as LuaTable;
                }
            }

            // The registry order is meaningful. For example Enter 5 is the
            // sixth named file. Never evaluate Lua or accept a path from a save.
            private static Dictionary<string, string[]> Index(string root)
            {
                string script = Path.Combine(root, "Survival", "Scripts", "terrain", "terrain_drillbot.lua");
                if (new FileInfo(script).Length > 262144) throw new InvalidDataException("Invalid track registry size.");
                var text = Regex.Replace(File.ReadAllText(script), @"--[^\r\n]*", "");
                var index = new Dictionary<string, string[]>();
                foreach (Match group in Regex.Matches(text,
                    @"(?m)^[ \t]*local\s+([A-Za-z]+)TrackPrefabs\s*=\s*\{([\s\S]*?)^[ \t]*\}"))
                {
                    var body = group.Groups[2].Value;
                    var files = Regex.Matches(body, @"\bprefabPath\s*=\s*""\$SURVIVAL_DATA/LocalPrefabs/EffectPrefabs/Lavatrack/(lavatrack_[a-zA-Z0-9_]+)\.prefab""")
                        .Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
                    if (files.Length > 0 && files.Length == Regex.Matches(body, @"\bprefabPath\b").Count)
                        index.Add(group.Groups[1].Value, files);
                }
                return index;
            }

            private static int Number(LuaTable t, string key, int minimum = 1)
            {
                object raw = t == null ? null : t.Get(key);
                if (!(raw is int || raw is long || raw is double)) throw new InvalidDataException("Missing track index.");
                double n = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                if (!(n >= minimum && n <= Int32.MaxValue && n == Math.Floor(n)))
                    throw new InvalidDataException("Invalid track index.");
                return (int)n;
            }

            private static MapVector3 Point(Dictionary<string, object> data, MapVector3 scale)
            {
                var v = WorldAssetCatalog.Vector(data, "position");
                if (v.Length != 3 || v.Any(x => Math.Abs(x) > 65536)) throw new InvalidDataException("Invalid track point.");
                return new MapVector3 { X = v[0]*scale.X, Y = v[1]*scale.Y, Z = v[2]*scale.Z };
            }

            private static void ReadKeys(Piece piece, Dictionary<string,object> node, List<Key> keys)
            {
                var scale = ReadTransform(node).Scale;
                var param = WorldAssetCatalog.Objects(node,"params").Single(p => WorldAssetCatalog.Text(p,"descName") == "track");
                var json = WorldAssetCatalog.Object(param, "jsonRoot");
                var frames = WorldAssetCatalog.Objects(WorldAssetCatalog.Object(json, "track"), "track");
                if (frames.Count < 2 || frames.Count > 128) throw new InvalidDataException("Unsupported track length.");
                foreach (var entry in frames)
                {
                    var position = Point(entry, scale);
                    var r = WorldAssetCatalog.Vector(entry, "rotation");
                    var ease = WorldAssetCatalog.Text(entry, "easing");
                    var tangents = WorldAssetCatalog.Objects(entry, "tangents");
                    double speed = BaseSpeed * WorldMapEffectCatalog.Number(entry, "speed", 1);
                    if (r.Length != 3 || tangents.Count > 8 || !(speed > 0 && speed < 8192) ||
                        !(ease == "" || ease == "linear" || ease == "easeInQuad"))
                        throw new InvalidDataException("Unsupported track interpolation.");
                    if (entry == frames[0] && keys.Count > 0)
                    {
                        // Append at the previous endpoint, retaining its pose,
                        // handles and easing. The incoming piece replaces speed.
                        keys[keys.Count-1].Speed = speed;
                        continue;
                    }
                    var key = new Key {
                        Pose = piece.Root.Combine(new Transform { Position = position,
                            Rotation = Euler(r[0],r[1],r[2]), Scale = UnitScale() }),
                        Speed = speed, EaseIn = ease == "easeInQuad",
                        Tangents = tangents.Select(v => piece.Root.Combine(new Transform {
                            Position = Point(v, scale), Rotation = IdentityRotation(), Scale = UnitScale()
                        }).Position).ToArray()
                    };
                    if (keys.Count > 0) piece.Segments.Add(new Segment(keys[keys.Count-1], key));
                    keys.Add(key);
                }
            }

            private static Piece Append(string root, int type, int index, int id,
                Dictionary<string, string[]> registry, List<Key> keys)
            {
                string[] paths;
                if (type < 1 || type > Families.Length || !registry.TryGetValue(Families[type-1], out paths) ||
                    index < 1 || index > paths.Length) throw new InvalidDataException("Unknown saved track piece.");
                var piece = new Piece { Id = id, Name = Labels[type-1] + " " + index.ToString(CultureInfo.InvariantCulture),
                    Root = keys.Count == 0 ? Transform.Identity : keys[keys.Count-1].Pose };
                string file = Path.Combine(root, "Survival", "LocalPrefabs", "EffectPrefabs", "Lavatrack", paths[index-1] + ".prefabson");
                var data = WorldMapEffectCatalog.Read(file);
                var nodes = WorldAssetCatalog.Objects(WorldAssetCatalog.Object(data, "entities"), "nodes");
                if (nodes.Count > 512) throw new InvalidDataException("Too many track nodes.");
                foreach (var node in nodes)
                {
                    if (WorldAssetCatalog.Boolean(node, "exclude", false)) continue;
                    var tags = WorldAssetCatalog.Strings(node,"tags");
                    if (tags.Contains("EFFECT")) piece.Nodes.Add(node);
                    else if (tags.Contains("TRACK") || tags.Contains("BOSSTRAINTRACK"))
                    {
                        if (piece.Segments.Count > 0) throw new InvalidDataException("Duplicate track data.");
                        ReadKeys(piece, node, keys);
                    }
                }
                if (piece.Segments.Count == 0) throw new InvalidDataException("No installed track path.");
                return piece;
            }

            private static ArenaSection Place(Piece piece, Transform offset, SavedArenaTrack result)
            {
                var section = new ArenaSection { Name = piece.Name, Id = piece.Id,
                    Length = piece.Segments.Sum(s => s.Length) };
                double remaining = section.Length * .5;
                foreach (var segment in piece.Segments)
                {
                    if (remaining <= segment.Length)
                    {
                        section.Point = offset.Combine(segment.AtDistance(remaining / segment.Length)).Position;
                        break;
                    }
                    remaining -= segment.Length;
                }
                // The convex hull of the control points contains the entire
                // curve. It is also a useful region for inspecting long pieces.
                var hull = piece.Segments.SelectMany(s => s.Points).Select(p => offset.Combine(
                    new Transform { Position = p, Rotation = IdentityRotation(), Scale = UnitScale() }).Position).ToList();
                section.Low = new MapVector3 { X = hull.Min(p => p.X), Y = hull.Min(p => p.Y), Z = hull.Min(p => p.Z) };
                section.High = new MapVector3 { X = hull.Max(p => p.X), Y = hull.Max(p => p.Y), Z = hull.Max(p => p.Z) };
                var placement = offset.Combine(piece.Root);
                int n = 0;
                foreach (var node in piece.Nodes)
                {
                    var effect = WorldMapEffectScene.ReadNode(node);
                    if (effect == null) continue;
                    var local = ReadTransform(node);
                    var p = placement.Combine(local);
                    if (!Finite(p.Position) || !Finite(p.Scale) || !Finite(p.Rotation) ||
                        Distance(Transform.Identity.Position, p.Position) > 131072)
                        throw new InvalidDataException("Invalid saved arena transform.");
                    string id = "track:" + piece.Id.ToString(CultureInfo.InvariantCulture) + ":" +
                        (++n).ToString(CultureInfo.InvariantCulture);
                    // The tunnel mesh sits at the piece origin, often several
                    // kilometres from its visible faces. Other emitters use
                    // ordinary spatial paging at their transformed positions.
                    // The authored exit anchor is shifted one metre along -Y.
                    bool shell = Distance(local.Position, Transform.Identity.Position) <= 1 &&
                        effect.Effect.StartsWith("eff_lavatrack_", StringComparison.Ordinal);
                    if (shell)
                    {
                        if (section.Shell != null) throw new InvalidDataException("Ambiguous track scenery.");
                        section.Shell = id;
                    }
                    result.Effects.Add(new MapEffectPlacement { Id = id, Effect = effect.Effect, Name = piece.Name,
                        Source = shell ? "SAVED TRACK SHELL" : "SAVED TRACK EFFECT", Parameters = effect.Parameters,
                        Position = p.Position, Rotation = p.Rotation, Scale = p.Scale, Health = effect.Health });
                }
                if (section.Shell == null || !Finite(section.Point)) throw new InvalidDataException("Missing track scenery in " + piece.Name + ".");
                return section;
            }

            internal static SavedArenaTrack Reconstruct(string root, LuaTable manager, LuaTable world, CancellationToken token)
            {
                var instances = world.Get("instances") as LuaTable;
                if (instances == null || instances.Count == 0) return null;
                var center = SavedPoint(manager.Get("fightCenter"));
                object time = world.Get("time");
                if (instances.Count > 32 || center == null || !(time is double || time is int || time is long))
                    throw new InvalidDataException("Invalid saved track state.");
                var result = new SavedArenaTrack { Seconds = Convert.ToDouble(time, CultureInfo.InvariantCulture),
                    Active = true.Equals(world.Get("activated")), Sections = new List<ArenaSection>() };
                var registry = Index(root);
                var pieces = new List<Piece>();
                var keys = new List<Key>();
                var ids = new HashSet<int>();
                for (int i = 1; i <= instances.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    var instance = instances.Get(i) as LuaTable;
                    int id = Number(instance, "id", 0);
                    if (!ids.Add(id) || Number(instance,"trackIndex") != Math.Max(1, keys.Count))
                        throw new InvalidDataException("Invalid saved track sequence.");
                    var record = instance.Get("piece") as LuaTable;
                    pieces.Add(Append(root, Number(record,"pieceType"), Number(record,"id"), id, registry, keys));
                }
                // A shared node's speed is finalized only once the following
                // piece has been appended. Do not evaluate durations earlier.
                double left = result.Seconds;
                Transform pose = null;
                if (left >= 0)
                    foreach (var segment in pieces.SelectMany(p => p.Segments))
                    {
                        if (left <= segment.Duration + .000001)
                        {
                            pose = segment.AtTime(Math.Min(left, segment.Duration));
                            break;
                        }
                        left -= segment.Duration;
                    }
                if (pose == null) throw new InvalidDataException("Saved time falls outside the known track.");
                var q = pose.Rotation;
                var inverse = new MapQuaternion { X = -q.X, Y = -q.Y, Z = -q.Z, W = q.W };
                var d = Rotate(inverse, pose.Position);
                var offset = new Transform { Rotation = inverse, Scale = UnitScale(),
                    Position = new MapVector3 { X = center.X-d.X, Y = center.Y-d.Y, Z = center.Z-d.Z } };
                foreach (var piece in pieces) result.Sections.Add(Place(piece, offset, result));
                if (result.Effects.Count > 4096) throw new InvalidDataException("Too many track effects.");
                return result;
            }

            internal static void Load(string path, string root, int world, MapWorldAssetScene scene, CancellationToken token)
            {
                try
                {
                    using (var db = SqliteDatabase.OpenReadOnly(path))
                    {
                        var manager = Channel(db, world, 81);
                        var state = Channel(db, world, 82);
                        if (manager != null && state != null)
                            scene.Track = Reconstruct(root, manager, state, token);
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception error)
                {
                    if (error is OutOfMemoryException) throw;
                    scene.Warnings.Add("Saved track scenery could not be verified. The saved train is still available.");
                }
            }
        }

        internal static void AddArenaTrack(string path, string root, int world, MapWorldAssetScene scene, CancellationToken token)
        {
            ArenaPath.Load(path, root, world, scene, token);
        }
    }
}
