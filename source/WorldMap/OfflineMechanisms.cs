using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Only path geometry belongs in the installed scene. The active transform
    // belongs to a specific save generation and must never enter that cache.
    internal sealed class OfflineMechanism
    {
        internal string Tag, Name, Parent;
        internal MapVector3[] Offsets;
        internal MapQuaternion[] Rotations;
        internal const int NodeLimit = 2048;
    }

    internal sealed class OfflinePose
    {
        internal string Tag;
        internal MapVector3 Position;
        internal MapQuaternion Rotation;
        internal bool Moving, Attached, ParentOnly;
    }

    internal sealed partial class OfflineTileState
    {
        internal readonly Dictionary<string, List<OfflinePose>> Poses =
            new Dictionary<string, List<OfflinePose>>(StringComparer.Ordinal);
        internal int PosesRead, Unavailable;

        private void ReadPoses(string name, LuaTable data)
        {
            var storage = data == null ? null : data.Get("kinematicStorage") as LuaTable;
            if (storage == null || storage.Count == 0) return;
            if (storage.Count > 8192 || PosesRead + storage.Count > 131072)
                throw new InvalidDataException("Saved motion limit exceeded.");
            PosesRead += storage.Count;
            var result = new List<OfflinePose>();
            foreach (var entry in storage.Entries)
            {
                var state = entry.Value as LuaTable;
                var tag = entry.Key as string;
                if (state == null || tag != null && (tag.Length == 0 || tag.Length > 256)) continue;
                var position = WorldAssetSceneBuilder.SavedPoint(state.Get("position"));
                var rotation = WorldAssetSceneBuilder.SavedRotation(state.Get("rotation"));
                if (position == null || rotation == null) continue;
                var tracks = state.Get("tracks") as LuaTable;
                var track = tracks == null ? null : tracks.Get("track") as LuaTable;
                // A blended set of paths cannot be identified from a single
                // segment. It is safe to use a named object in that case.
                if (tag == null && tracks != null && (tracks.Count > 1 || tracks.Count == 1 && track == null)) continue;
                result.Add(new OfflinePose {
                    Tag = tag, Position = position, Rotation = rotation,
                    Moving = track != null && Object.Equals(track.Get("moving"), true)
                });
            }
            if (result.Count > 0) Poses.Add(name + "sync", result);
            Unavailable += storage.Count - result.Count;
        }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private const double PoseDistance2 = .01 * .01;
        private static readonly double PoseDot = Math.Cos(.05 * Math.PI / 360);

        private static OfflineMechanism ReadMechanism(Dictionary<string, object> raw)
        {
            string tag = null, name = null, parent = null;
            bool save = true;
            var path = new List<Dictionary<string,object>>();
            foreach (var param in WorldAssetCatalog.Objects(raw, "params"))
            {
                switch (WorldAssetCatalog.Text(param, "descName"))
                {
                    case "saved":
                        save = !String.Equals("false", WorldAssetCatalog.Text(param, "value"),
                            StringComparison.OrdinalIgnoreCase);
                        break;
                    case "name":
                        name = WorldAssetCatalog.Text(param, "value");
                        if (name.Length > 256) return null;
                        break;
                    case "parentedKinematic":
                        var relation = WorldAssetCatalog.Object(param, "jsonRoot");
                        parent = WorldAssetCatalog.Text(relation,"parentName");
                        if (String.IsNullOrEmpty(parent)) parent = WorldAssetCatalog.Text(relation,"rootName");
                        if (parent.Length > 256) return null;
                        break;
                    case "storageTag":
                        tag = WorldAssetCatalog.Text(param, "value");
                        if (tag.Length > 256) return null;
                        break;
                    case "track":
                        var root = WorldAssetCatalog.Object(param, "jsonRoot");
                        var track = WorldAssetCatalog.Object(root, "track");
                        if (root.Count == 1 && String.IsNullOrEmpty(WorldAssetCatalog.Text(track, "file")))
                            path = WorldAssetCatalog.Objects(track, "track");
                        break;
                }
            }
            if (String.IsNullOrEmpty(tag))
            {
                if (!save) return null;
                tag = null;
            }
            if (path.Count > OfflineMechanism.NodeLimit) return null;
            var record = new OfflineMechanism {
                Name = name, Parent = parent, Tag = tag, Offsets = new MapVector3[path.Count], Rotations = new MapQuaternion[path.Count]
            };
            for (int i = 0; i < path.Count; i++)
            {
                var p = WorldAssetCatalog.Vector(path[i], "position");
                var q = WorldAssetCatalog.Vector(path[i], "rotation");
                if (p.Length != 3 || q.Length != 3 || p.Any(v => !(Math.Abs(v) <= 131072)) ||
                    q.Any(v => !(Math.Abs(v) <= 360000))) return null;
                record.Offsets[i] = new MapVector3 { X = p[0], Y = p[1], Z = p[2] };
                record.Rotations[i] = Euler(q[0], q[1], q[2]);
            }
            return record;
        }

        private static double PoseDotProduct(MapQuaternion a, MapQuaternion b)
        {
            return a.X*b.X + a.Y*b.Y + a.Z*b.Z + a.W*b.W;
        }

        internal static bool SamePose(MapVector3 p, MapQuaternion q, OfflinePose saved)
        {
            double x=p.X-saved.Position.X, y=p.Y-saved.Position.Y, z=p.Z-saved.Position.Z;
            return x*x + y*y + z*z <= PoseDistance2 &&
                Math.Abs(PoseDotProduct(q,saved.Rotation)) >= PoseDot;
        }

        // Only test a partial segment for an explicitly moving object. The
        // game's stored lastSegmentData is the preceding event, so it can
        // still report progress 0 when a door is already halfway open.
        internal static bool OnSegment(MapVector3 a, MapQuaternion qa, MapVector3 b,
            MapQuaternion qb, OfflinePose saved)
        {
            if (!saved.Moving) return false;
            double dx=b.X-a.X, dy=b.Y-a.Y, dz=b.Z-a.Z;
            double px=saved.Position.X-a.X, py=saved.Position.Y-a.Y, pz=saved.Position.Z-a.Z;
            double length2=dx*dx+dy*dy+dz*dz;
            double dot=PoseDotProduct(qa,qb), sign=dot<0 ? -1 : 1;
            double angle=Math.Acos(Math.Min(1,Math.Abs(dot)));
            double t;
            if (length2 > 1e-10)
                t = (px*dx+py*dy+pz*dz)/length2;
            else if (angle > 1e-6)
                t = Math.Acos(Math.Min(1,Math.Abs(PoseDotProduct(qa,saved.Rotation))))/angle;
            else return false;
            if (!(t >= 0 && t <= 1)) return false;
            px-=dx*t; py-=dy*t; pz-=dz*t;
            if (px*px+py*py+pz*pz > PoseDistance2) return false;
            if (angle < 1e-6) return Math.Abs(PoseDotProduct(qa,saved.Rotation)) >= PoseDot;
            double compare=(Math.Sin((1-t)*angle)*PoseDotProduct(qa,saved.Rotation) +
                sign*Math.Sin(t*angle)*PoseDotProduct(qb,saved.Rotation))/Math.Sin(angle);
            return Math.Abs(compare) >= PoseDot;
        }

        private sealed class MotionCandidate
        {
            internal MapTerrainCell Cell;
            internal MapWorldAssetTemplatePlacement Template;
            internal MapWorldAssetPlacement Placed;
            internal MapVector3[] Points;
            internal MapQuaternion[] Rotations;

            internal void Evaluate()
            {
                var motion = Template.Motion;
                int n = motion.Offsets.Length;
                Points = new MapVector3[n];
                Rotations = new MapQuaternion[n];
                var scale = Placed.Scale;
                for (int i=0; i<n; i++)
                {
                    var p=motion.Offsets[i];
                    var r=Rotate(Placed.Rotation,new MapVector3 { X=p.X*scale.X, Y=p.Y*scale.Y, Z=p.Z*scale.Z });
                    r.X+=Placed.Position.X; r.Y+=Placed.Position.Y; r.Z+=Placed.Position.Z;
                    Points[i]=r;
                    Rotations[i]=Multiply(Placed.Rotation,motion.Rotations[i]);
                }
            }

            internal bool Fits(OfflinePose pose)
            {
                string tag = Template.Motion.Tag;
                if (pose.Tag != null || tag != null) return pose.Tag == tag;
                if (SamePose(Placed.Position,Placed.Rotation,pose)) return true;
                for (int i=0;i<Points.Length;i++)
                    if (SamePose(Points[i],Rotations[i],pose) ||
                        i>0 && OnSegment(Points[i-1],Rotations[i-1],Points[i],Rotations[i],pose))
                        return true;
                return false;
            }
        }

        // Solve within the exact tile storage address. A pose may match a
        // closed hatch and the end of another hatch's path. Only commit a
        // singleton with no rival singleton. Never break ties by list order.
        private static Dictionary<MotionCandidate, OfflinePose> ResolveMotion(
            List<MotionCandidate> objects, List<OfflinePose> poses, CancellationToken token)
        {
            var matched = new Dictionary<MotionCandidate,OfflinePose>();
            if (objects.Count == 0 || poses.Count == 0 ||
                (long)poses.Count * objects.Sum(x => (long)x.Template.Motion.Offsets.Length + 1) > 4000000)
                return matched;
            foreach (var item in objects) item.Evaluate();
            var remaining = new Dictionary<OfflinePose,List<MotionCandidate>>();
            int edges = 0;
            foreach (var pose in poses)
            {
                token.ThrowIfCancellationRequested();
                var options = objects.Where(item => item.Fits(pose)).ToList();
                if (options.Count == 0) continue;
                edges += options.Count;
                if (edges > 65536) return matched;
                remaining.Add(pose, options);
            }
            while (remaining.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                var solutions = remaining.Where(pair => pair.Value.Count == 1)
                    .GroupBy(pair => pair.Value[0]).Where(g => g.Count() == 1)
                    .Select(g => g.First()).ToList();
                if (solutions.Count == 0) break;
                foreach (var pair in solutions)
                {
                    matched.Add(pair.Value[0], pair.Key);
                    remaining.Remove(pair.Key);
                }
                foreach (var list in remaining.Values) list.RemoveAll(matched.ContainsKey);
            }
            return matched;
        }

        // ParentedKinematicRoot.lua stores the child's own track separately.
        // Rotate its initial offset with the parent, then add local movement
        // in the ORIGINAL world frame. Do not rotate that translation twice.
        internal static OfflinePose Carry(MapWorldAssetPlacement origin, OfflinePose parent,
            MapWorldAssetPlacement child, OfflinePose own)
        {
            var q = origin.Rotation;
            var delta = Multiply(parent.Rotation,new MapQuaternion { X=-q.X,Y=-q.Y,Z=-q.Z,W=q.W });
            var a = origin.Position;
            var b = child.Position;
            var p = Rotate(delta,new MapVector3 { X=b.X-a.X, Y=b.Y-a.Y, Z=b.Z-a.Z });
            p.X += parent.Position.X + own.Position.X-b.X;
            p.Y += parent.Position.Y + own.Position.Y-b.Y;
            p.Z += parent.Position.Z + own.Position.Z-b.Z;
            return new OfflinePose {
                Position=p, Rotation=Multiply(delta,own.Rotation), Tag=own.Tag,
                Moving=own.Moving, Attached=true, ParentOnly=own.ParentOnly
            };
        }

        private sealed class MotionHierarchy
        {
            private readonly Dictionary<MotionCandidate, OfflinePose> raw;
            private readonly Dictionary<string,List<MotionCandidate>> named;
            private readonly Dictionary<MotionCandidate,OfflinePose> resolved =
                new Dictionary<MotionCandidate,OfflinePose>();

            internal MotionHierarchy(List<MotionCandidate> items, Dictionary<MotionCandidate,OfflinePose> poses)
            {
                raw = poses;
                named = items.Where(p => !String.IsNullOrEmpty(p.Template.Motion.Name))
                    .GroupBy(p => p.Template.Motion.Name, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            }

            internal void Apply(List<MotionCandidate> items)
            {
                foreach (var p in items)
                    if (!String.IsNullOrEmpty(p.Template.Motion.Parent)) Resolve(p,0);
                // Replace only after every hierarchy has read the original poses.
                foreach (var pair in resolved)
                    if (pair.Value != null && pair.Value.Attached)
                        raw[pair.Key] = pair.Value;
            }

            private OfflinePose Resolve(MotionCandidate item, int depth)
            {
                if (depth >= 32) return null;
                OfflinePose result;
                if (resolved.TryGetValue(item,out result)) return result;
                resolved.Add(item,null); // also prevents recursion through a cycle
                OfflinePose own;
                raw.TryGetValue(item,out own);
                string name = item.Template.Motion.Parent;
                if (String.IsNullOrEmpty(name)) return resolved[item]=own;
                List<MotionCandidate> parents;
                if (!named.TryGetValue(name,out parents) || parents.Count > 16) return null;
                if (own == null) own = new OfflinePose {
                    Position=item.Placed.Position, Rotation=item.Placed.Rotation, ParentOnly=true
                };
                foreach (var parent in parents)
                {
                    var pose=Resolve(parent,depth+1);
                    if (pose == null) return null;
                    var option=Carry(parent.Placed,pose,item.Placed,own);
                    // Repeated names are usable only if every parent places
                    // this child in the same pose, as with paired lifts.
                    if (result != null && !SamePose(option.Position,option.Rotation,result)) return null;
                    if (result == null) result=option;
                }
                if (result == null || SamePose(result.Position,result.Rotation,own))
                    return resolved[item]=own.ParentOnly ? null : own;
                return resolved[item]=result;
            }
        }

        internal static void BindMotion(MapWorldAssetScene scene, List<MapTerrainCell> cells,
            MapTerrainBasemap basemap, OfflineTileState storage, OfflineWorldLayout layout, CancellationToken token)
        {
            if (storage == null || storage.Poses.Count == 0 || layout != null && layout.World.Kind == "arena") return;
            var keys = new HashSet<string>(scene.Templates.Where(t => t.Value.Placements.Any(p => p.Motion != null))
                .Select(t => t.Key),StringComparer.OrdinalIgnoreCase);
            var owners = new Dictionary<string,List<MotionCandidate>>(StringComparer.Ordinal);
            var resolver = DiscoveryResolver(new MapBaseSnapshot { TerrainBasemap = basemap, TerrainCells = cells });
            HashSet<int> valid = layout == null ? new HashSet<int>(cells.Select(c => OfflineWorldLayout.Key(c.X,c.Y))) : null;
            foreach (var cell in cells)
            {
                string key = scene.TemplateKey(cell);
                if (!keys.Contains(key)) continue;
                token.ThrowIfCancellationRequested();
                string address = layout == null ? OfflineTileState.Key(1,cell.X,cell.Y,
                    cell.Rotation,cell.OffsetX,cell.OffsetY) : null;
                if (address != null && !storage.Poses.ContainsKey(address)) continue;
                foreach (var local in scene.Templates[key].Placements)
                {
                    if (local.Motion == null) continue;
                    var owner = local.MotionOwner ?? address;
                    if (owner == null || !storage.Poses.ContainsKey(owner)) continue;
                    List<MotionCandidate> entries;
                    if (!owners.TryGetValue(owner,out entries)) owners.Add(owner,entries = new List<MotionCandidate>());
                    entries.Add(new MotionCandidate { Cell = cell, Template = local, Placed = resolver(cell,local) });
                }
            }

            var remove = new Dictionary<MapTerrainCell,HashSet<MapWorldAssetTemplatePlacement>>();
            scene.RecordedPoses = storage.PosesRead;
            foreach (var tile in owners)
            {
                var matches = ResolveMotion(tile.Value,storage.Poses[tile.Key],token);
                if (matches.Count > 0 && tile.Value.Any(item => !String.IsNullOrEmpty(item.Template.Motion.Parent)))
                    new MotionHierarchy(tile.Value,matches).Apply(tile.Value);
                foreach (var pair in matches)
                {
                    var candidate = pair.Key;
                    var placed = candidate.Placed;
                    var pose = pair.Value;
                    int x=WorldMapCoordinates.WorldToCell(pose.Position.X), y=WorldMapCoordinates.WorldToCell(pose.Position.Y);
                    if (layout != null) layout.EnsureCell(x,y);
                    else if (!valid.Contains(OfflineWorldLayout.Key(x,y))) continue;
                    if (!SamePose(placed.Position,placed.Rotation,pose)) scene.MovedPoses++;
                    if (pose.Attached) scene.AttachedPoses++;
                    if (pose.ParentOnly) scene.ParentPoses++;
                    else scene.ResolvedPoses++;
                    placed.Position = pose.Position;
                    placed.Rotation = pose.Rotation;
                    placed.CellX = x;
                    placed.CellY = y;
                    placed.Source = (pose.ParentOnly ? "SAVED PARENT · AUTHORED OFFSET · " :
                        pose.Attached ? "SAVED POSE · ATTACHED · " :
                        pose.Tag == null ? "SAVED POSE · PATH MATCH · " : "SAVED POSE · TAG MATCH · ") +
                        candidate.Template.Source;
                    AddPersistent(scene, placed);
                    HashSet<MapWorldAssetTemplatePlacement> moved;
                    if (!remove.TryGetValue(candidate.Cell,out moved))
                        remove.Add(candidate.Cell, moved = new HashSet<MapWorldAssetTemplatePlacement>());
                    moved.Add(candidate.Template);
                }
            }
            // Copy only affected ownership lists. A neighbouring instance of
            // the same tile, or an older scan, must keep its original poses.
            foreach (var pair in remove)
            {
                var cell = pair.Key;
                var from = scene.Templates[scene.TemplateKey(cell)];
                string target = layout == null ? from.Key + "#pose:" + cell.X + ":" + cell.Y : from.Key;
                scene.Templates[target] = new MapWorldAssetTemplateCell {
                    Key=target, TileUuid=from.TileUuid, OffsetX=from.OffsetX, OffsetY=from.OffsetY,
                    Clutter=from.Clutter, ClutterCounts=from.ClutterCounts, Effects=from.Effects,
                    Placements=from.Placements.Where(p => !pair.Value.Contains(p)).ToList()
                };
                if (layout != null) continue;
                if (scene.InstanceKeys == null) scene.InstanceKeys = new Dictionary<int,string>();
                scene.InstanceKeys[OfflineWorldLayout.Key(cell.X,cell.Y)] = target;
            }
        }
    }
}
