using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ScrapLab.WorldMap
{
    // A 128 m owner page is a transport unit. It is not necessarily the area
    // covered by the owner's model. Cache only conservative local extents.
    internal sealed class OfflineModelBounds
    {
        internal double X, Y, Z;
        private double minX = Double.PositiveInfinity, minY = Double.PositiveInfinity, minZ = Double.PositiveInfinity;
        private double maxX = Double.NegativeInfinity, maxY = Double.NegativeInfinity, maxZ = Double.NegativeInfinity;
        private double translations, pivots, scalePivots, scale = 1;
        private bool rotated, scaled;
        private int nodes, components;

        private struct Node
        {
            internal string Name;
            internal long End, Children;
        }

        private long Offset(BinaryReader reader, bool wide)
        {
            return wide ? reader.ReadInt64() : reader.ReadUInt32();
        }

        // FBX nodes store absolute end offsets. Skip faces, normals, UVs,
        // animation, embedded content and links without deserializing them.
        private IEnumerable<Node> Children(BinaryReader reader, long end, bool wide)
        {
            Stream s = reader.BaseStream;
            while (s.Position + (wide ? 25 : 13) <= end)
            {
                if (++nodes > 131072) throw new InvalidDataException();
                long next = Offset(reader, wide);
                if (next == 0) yield break;
                Offset(reader, wide);
                long length = Offset(reader, wide);
                string name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
                if (length < 0 || next > end || length > next - s.Position)
                    throw new InvalidDataException();
                yield return new Node { Name = name, End = next, Children = s.Position + length };
                s.Position = next;
            }
        }

        private void Positions(BinaryReader reader, long end, CancellationToken token)
        {
            byte kind = reader.ReadByte();
            if (kind != 'd' && kind != 'f') throw new InvalidDataException();
            int count = reader.ReadInt32(), codec = reader.ReadInt32(), bytes = reader.ReadInt32();
            if (count < 0 || count % 3 != 0 || count > 3000000 - components ||
                bytes < 0 || bytes > end - reader.BaseStream.Position || bytes > 24000000)
                throw new InvalidDataException();
            components += count;
            int stride = kind == 'd' ? 8 : 4;
            byte[] raw = new byte[count * stride];
            Stream input = reader.BaseStream;
            DeflateStream inflater = null;
            if (codec == 1 && bytes >= 6)
            {
                // Length-limited FBX arrays carry a zlib header and trailer.
                byte[] payload = reader.ReadBytes(bytes);
                if (payload.Length != bytes || (payload[0] & 15) != 8 || (payload[1] & 32) != 0)
                    throw new InvalidDataException();
                input = inflater = new DeflateStream(new MemoryStream(payload, 2, bytes - 6, false),
                    CompressionMode.Decompress);
            }
            else if (codec != 0 || bytes != raw.Length) throw new InvalidDataException();
            using (inflater)
            {
                for (int p = 0; p < raw.Length;)
                {
                    token.ThrowIfCancellationRequested();
                    int n = input.Read(raw, p, Math.Min(65536, raw.Length - p));
                    if (n == 0) throw new InvalidDataException();
                    p += n;
                }
            }
            for (int i = 0; i < raw.Length; i += stride * 3)
            {
                double x = stride == 8 ? BitConverter.ToDouble(raw, i) : BitConverter.ToSingle(raw, i);
                double y = stride == 8 ? BitConverter.ToDouble(raw, i + 8) : BitConverter.ToSingle(raw, i + 4);
                double z = stride == 8 ? BitConverter.ToDouble(raw, i + 16) : BitConverter.ToSingle(raw, i + 8);
                minX = Math.Min(x, minX); maxX = Math.Max(x, maxX);
                minY = Math.Min(y, minY); maxY = Math.Max(y, maxY);
                minZ = Math.Min(z, minZ); maxZ = Math.Max(z, maxZ);
            }
        }

        // Only use a measured centre for models with simple transforms.
        // Conservative padding is valid for streaming and unsuitable for aim.
        internal MapVector3 FocusSize(MapVector3 scale)
        {
            return new MapVector3 { X=(maxX-minX)*scale.X, Y=(maxY-minY)*scale.Y, Z=(maxZ-minZ)*scale.Z };
        }

        private static bool Consistent(double lo, double hi, double center, double size)
        {
            return hi-lo > 0 && size >= .04*(hi-lo) && size <= 25*(hi-lo) &&
                hi >= center-size*.5 && lo <= center+size*.5;
        }

        internal MapVector3 FocusOffset(MapVector3 scale, MapWorldAssetDefinition def)
        {
            if (rotated || scaled || translations > .0001 || components == 0) return null;
            if (def.MetricBounds && (!Consistent(minX,maxX,def.BoundsCenterX,def.Width) ||
                !Consistent(minY,maxY,def.BoundsCenterY,def.Height) ||
                !Consistent(minZ,maxZ,def.BoundsCenterZ,def.Depth))) return null;
            var size = FocusSize(scale);
            double span = Math.Max(Math.Abs(size.X), Math.Max(Math.Abs(size.Y), Math.Abs(size.Z)));
            if (span < 8 || span > 96) return null;
            double x = .5 * (maxX + minX) * scale.X;
            double y = .5 * (maxY + minY) * scale.Y;
            double z = .5 * (maxZ + minZ) * scale.Z;
            double length = x*x + y*y + z*z;
            if (length < 25 || length > 96*96 || !WorldMapUtilities.IsFinite(length)) return null;
            return new MapVector3 { X=x, Y=y, Z=z };
        }

        private void Transform(BinaryReader r, long end)
        {
            // Model and pivot properties only. With multiple or nested nodes,
            // unioning all local geometry and allowing summed travel avoids
            // assuming one transform chain or a particular connection order.
            if (end - r.BaseStream.Position < 32 || r.ReadByte() != 'S') return;
            int size = r.ReadInt32();
            if (size < 1 || size > 128 || end - r.BaseStream.Position < size + 27) return;
            string name = Encoding.ASCII.GetString(r.ReadBytes(size));
            r.BaseStream.Position = end - 27;
            if (r.ReadByte() != 'D') return;
            double x = r.ReadDouble();
            if (r.ReadByte() != 'D') return;
            double y = r.ReadDouble();
            if (r.ReadByte() != 'D') return;
            double z = r.ReadDouble();
            if (name == "Lcl Scaling" || name == "GeometricScaling")
            {
                scaled |= x != 1 || y != 1 || z != 1;
                scale *= Math.Max(1, Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))));
            }
            else if (name == "Lcl Rotation" || name == "PreRotation" || name == "PostRotation" || name == "GeometricRotation")
                rotated |= (x != 0 || y != 0 || z != 0);
            else if (name == "Lcl Translation" || name == "GeometricTranslation" ||
                name == "RotationOffset" || name == "ScalingOffset")
                translations += Math.Sqrt(x * x + y * y + z * z);
            else if (name == "ScalingPivot")
                scalePivots += 2 * Math.Sqrt(x * x + y * y + z * z);
            else if (name == "RotationPivot")
                pivots += 2 * Math.Sqrt(x * x + y * y + z * z);
        }

        internal static OfflineModelBounds Read(Stream s, CancellationToken token)
        {
            if (!s.CanSeek || s.Length < 40 || s.Length > 32 * 1024 * 1024) return null;
            var box = new OfflineModelBounds();
            using (var r = new BinaryReader(s, Encoding.ASCII, true))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(23)) != "Kaydara FBX Binary  \0\x1a\0") return null;
                uint revision = r.ReadUInt32();
                if (revision < 7000 || revision > 7999) return null;
                bool wide = revision >= 7500;
                foreach (var group in box.Children(r, s.Length, wide))
                {
                    if (group.Name != "Objects") continue;
                    s.Position = group.Children;
                    foreach (var part in box.Children(r, group.End, wide))
                    {
                        token.ThrowIfCancellationRequested();
                        if (part.Name != "Geometry" && part.Name != "Model") continue;
                        s.Position = part.Children;
                        foreach (var child in box.Children(r, part.End, wide))
                        {
                            if (part.Name == "Geometry" && child.Name == "Vertices")
                                box.Positions(r, child.Children, token);
                            if (part.Name != "Model" || child.Name != "Properties70") continue;
                            s.Position = child.Children;
                            foreach (var prop in box.Children(r, child.End, wide))
                                if (prop.Name == "P") box.Transform(r, prop.Children);
                        }
                    }
                }
            }
            if (box.components == 0) return null;
            box.X = Math.Max(-box.minX, box.maxX);
            box.Y = Math.Max(-box.minY, box.maxY);
            box.Z = Math.Max(-box.minZ, box.maxZ);
            if (box.scaled) box.translations += box.scalePivots;
            if (box.rotated) box.translations += box.pivots;
            if (box.rotated) box.X = box.Y = box.Z =
                Math.Sqrt(box.X * box.X + box.Y * box.Y + box.Z * box.Z);
            box.X = box.scale * (box.X + box.translations);
            box.Y = box.scale * (box.Y + box.translations);
            box.Z = box.scale * (box.Z + box.translations);
            return box.X + box.Y + box.Z <= 100000 ? box : null;
        }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private static string BoundsFile(OfflineWorldSources sources, MapWorldAssetDefinition def)
        {
            string path;
            string route = def.ModelRoute;
            return !String.IsNullOrEmpty(route) && route.EndsWith(".fbx", StringComparison.Ordinal) &&
                sources.Assets.ResourceRoutes.TryGetValue(route, out path) ? path : null;
        }

        private static OfflineModelBounds MeasureFile(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using (Stream input = File.OpenRead(path)) return OfflineModelBounds.Read(input, token);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (InvalidDataException) { return null; }
        }

        internal static void PrimeFootprints(OfflineWorldSources sources, IEnumerable<string> used,
            int workers, CancellationToken token)
        {
            // A single scene builder owns this cache. Workers read independent
            // streams and write distinct slots. Publish only after they join.
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string uuid in used)
            {
                var def = sources.Assets.Find(uuid);
                if (def == null || def.VisualKind == "LIQUID" ||
                    !(def.SourceKind == "ASSET" || def.SourceKind == "KINEMATIC" || def.SourceKind == "HARVESTABLE"))
                    continue;
                for (int lod = 0; lod < (def.HighDetail == null ? 1 : 2); lod++)
                {
                    var path = BoundsFile(sources, lod == 0 ? def : def.HighDetail);
                    if (path != null && !sources.Extents.ContainsKey(path) && sources.Extents.Count + paths.Count < 4096)
                        paths.Add(path);
                }
            }
            if (paths.Count == 0) return;
            var files = new string[paths.Count];
            paths.CopyTo(files);
            var results = new OfflineModelBounds[files.Length];
            Parallel.For(0, files.Length, new ParallelOptions {
                CancellationToken = token, MaxDegreeOfParallelism = workers
            }, i => results[i] = MeasureFile(files[i], token));
            for (int i = 0; i < files.Length; i++) sources.Extents.Add(files[i], results[i]);
        }

        private static OfflineModelBounds InteriorBounds(OfflineWorldSources sources,
            MapWorldAssetDefinition def, CancellationToken token)
        {
            string path = BoundsFile(sources, def);
            if (path == null) return null;
            OfflineModelBounds result;
            if (sources.Extents.TryGetValue(path, out result)) return result;
            if (sources.Extents.Count >= 4096) return null;
            result = MeasureFile(path, token);
            // A missing hint never changes the availability of the actual
            // mesh loader. Keep the occluder or original family bounds.
            sources.Extents.Add(path, result);
            return result;
        }

        // This uses the exact asset placement basis already used by
        // IncludeFootprint. Ignore missing and conflicting geometry hints.
        internal static MapVector3 InteriorFocus(OfflineWorldSources sources, string uuid,
            MapVector3 origin, MapQuaternion rotation, MapVector3 scale)
        {
            if (sources == null || String.IsNullOrEmpty(uuid)) return null;
            var def = sources.Assets.Find(uuid);
            if (def == null || def.SourceKind != "ASSET") return null;
            var path = BoundsFile(sources, def.HighDetail ?? def);
            OfflineModelBounds box;
            if (path == null || !sources.Extents.TryGetValue(path, out box) || box == null) return null;
            var s = scale ?? UnitScale();
            var offset = box.FocusOffset(s, def);
            if (offset == null) return null;
            var q = rotation != null ? Normalize(rotation) : IdentityRotation();
            var d = Rotate(q, offset);
            if (!WorldMapUtilities.IsFinite(d.X + d.Y + d.Z)) return null;
            var size = box.FocusSize(s);
            double height = Math.Abs(Rotate(q, new MapVector3 { X=size.X }).Z) +
                Math.Abs(Rotate(q, new MapVector3 { Y=size.Y }).Z) +
                Math.Abs(Rotate(q, new MapVector3 { Z=size.Z }).Z);
            // The normal underground cut is six metres above the focus.
            // Keep most of a tall machine in view without exposing its roof.
            return new MapVector3 { X=origin.X+d.X, Y=origin.Y+d.Y,
                Z=origin.Z+d.Z+Math.Max(0, Math.Min(12, .30*height-6)) };
        }

        // Optional queue priorities for a newly opened interior. Use only
        // measured hints already in this scanner's cache. Never open a second
        // stream, publish installed paths, or change the rendered transform.
        internal static Dictionary<string, double[]> LoadingBounds(OfflineWorldSources sources,
            IEnumerable<string> used)
        {
            var result = new Dictionary<string, double[]>(StringComparer.Ordinal);
            if (used == null || sources.Assets == null) return result;
            foreach (var uuid in used)
            {
                var def = sources.Assets.Find(uuid);
                if (def == null) continue;
                for (int i = 0; i < (def.HighDetail == null ? 1 : 2) && result.Count < 4096; i++)
                {
                    var lod = i == 0 ? def : def.HighDetail;
                    if (String.IsNullOrEmpty(lod.DefinitionId)) continue;
                    string path = BoundsFile(sources, lod);
                    OfflineModelBounds box;
                    if (path == null || !sources.Extents.TryGetValue(path, out box) || box == null) continue;
                    result[lod.DefinitionId] = new[] { box.X, box.Y, box.Z };
                }
            }
            return result;
        }

        // Overworlds have many repeated cells and small props. Resolve only
        // the subset whose installed dimensions can exceed the normal halo.
        // One list is shared by the tabs of this particular verified scan.
        internal static List<OfflinePlacementRegion> SurfaceRegions(WorldMapScanData data,
            CancellationToken token)
        {
            if (data.Snapshot == null || data.Snapshot.World == null || data.Snapshot.World.Id != 1 ||
                data.AssetScene == null || data.AssetCatalog == null || data.Snapshot.TerrainCells == null)
                return null;
            lock (data.SurfaceRegionLock)
            {
                if (data.SurfaceRegions != null) return data.SurfaceRegions;
                var sources = new OfflineWorldSources { Assets = data.AssetCatalog };
                var scene = data.AssetScene;
                var candidates = new Dictionary<MapWorldAssetTemplateCell, List<MapWorldAssetTemplatePlacement>>();
                var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var cell in data.Snapshot.TerrainCells)
                {
                    token.ThrowIfCancellationRequested();
                    MapWorldAssetTemplateCell template;
                    if (!scene.Templates.TryGetValue(scene.TemplateKey(cell), out template) || candidates.ContainsKey(template))
                        continue;
                    var items = new List<MapWorldAssetTemplatePlacement>();
                    candidates.Add(template, items);
                    foreach (var item in template.Placements ?? new List<MapWorldAssetTemplatePlacement>())
                    {
                        if (item.Position == null || item.SourceKind != "ASSET" && item.SourceKind != "KINEMATIC" &&
                            item.SourceKind != "LIQUID" && item.SourceKind != "HARVESTABLE") continue;
                        var d = sources.Assets.Find(item.Uuid);
                        if (d == null) continue;
                        var s = item.Scale ?? UnitScale();
                        if (d.VisualKind == "LIQUID")
                        {
                            if (Math.Abs(s.X) + Math.Abs(s.Z) < 250) continue;
                        }
                        else
                        {
                            double scale = Math.Max(Math.Abs(s.X), Math.Max(Math.Abs(s.Y), Math.Abs(s.Z)));
                            // The occluder can be smaller than the art. Test at
                            // twice the radius and include unmeasured shapes.
                            if (d.MetricBounds && scale * (Math.Abs(d.BoundsCenterX) + Math.Abs(d.BoundsCenterY) +
                                Math.Abs(d.BoundsCenterZ) + (d.Width + d.Height + d.Depth) * .5) < 63) continue;
                            selected.Add(item.Uuid);
                        }
                        items.Add(item);
                    }
                }
                PrimeFootprints(sources, selected, Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1)), token);
                var result = new Dictionary<long, OfflinePlacementRegion>();
                const int step = WorldAssetChunkService.ChunkSize;
                foreach (var cell in data.Snapshot.TerrainCells)
                {
                    token.ThrowIfCancellationRequested();
                    MapWorldAssetTemplateCell template;
                    List<MapWorldAssetTemplatePlacement> items;
                    if (!scene.Templates.TryGetValue(scene.TemplateKey(cell), out template) ||
                        !candidates.TryGetValue(template, out items) || items.Count == 0) continue;
                    var turn = RotationZ(cell.Rotation * Math.PI * .5);
                    foreach (var local in items)
                    {
                        double rx, ry;
                        RotateLocal(local.Position.X, local.Position.Y, cell.Rotation, out rx, out ry);
                        var p = new MapVector3 { X = cell.X * CellSize + rx, Y = cell.Y * CellSize + ry };
                        int x = (int)Math.Floor(p.X / step) * step;
                        int y = (int)Math.Floor(p.Y / step) * step;
                        long key = ((long)x << 32) | (uint)y;
                        OfflinePlacementRegion region;
                        if (!result.TryGetValue(key, out region))
                        {
                            if (result.Count >= 4096) continue;
                            region = new OfflinePlacementRegion { X = x, Y = y };
                        }
                        IncludeFootprint(sources, region, local.Uuid, local.Family, p,
                            Multiply(turn, local.Rotation ?? IdentityRotation()), local.Scale, token);
                        if (region.Reach != null) result[key] = region;
                    }
                }
                var list = new List<OfflinePlacementRegion>(result.Values);
                list.Sort((a, b) => a.Y == b.Y ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
                data.SurfaceRegions = list;
                return list;
            }
        }

        internal static void IncludeFootprint(OfflineWorldSources sources, OfflinePlacementRegion region,
            string uuid, string family, MapVector3 p, MapQuaternion rotation, MapVector3 scale,
            CancellationToken token)
        {
            if (region == null || String.IsNullOrEmpty(family) || family == "creations" ||
                family == "loose" || String.IsNullOrEmpty(uuid) || p == null) return;
            var def = sources.Assets.Find(uuid);
            if (def == null) return;
            var q = rotation ?? IdentityRotation();
            var s = scale ?? UnitScale();
            double x, y;
            if (def.VisualKind == "LIQUID")
            {
                // The liquid always stays level. Only its heading is retained.
                var axis = Rotate(q, new MapVector3 { X = 1 });
                double len = Math.Sqrt(axis.X * axis.X + axis.Y * axis.Y);
                double u = len < .0001 ? 1 : Math.Abs(axis.X) / len;
                double v = len < .0001 ? 0 : Math.Abs(axis.Y) / len;
                x = .5 * (u * SafeLiquidScale(s.X) + v * SafeLiquidScale(s.Z));
                y = .5 * (v * SafeLiquidScale(s.X) + u * SafeLiquidScale(s.Z));
            }
            else if (def.SourceKind == "ASSET" || def.SourceKind == "KINEMATIC" || def.SourceKind == "HARVESTABLE")
            {
                double a = Math.Abs(def.BoundsCenterX) + def.Width * .5;
                double b = Math.Abs(def.BoundsCenterY) + def.Height * .5;
                double c = Math.Abs(def.BoundsCenterZ) + def.Depth * .5;
                // Both renderer quality variants share the original owner.
                for (int lod = 0; lod < (def.HighDetail == null ? 1 : 2); lod++)
                {
                    var bounds = InteriorBounds(sources, lod == 0 ? def : def.HighDetail, token);
                    if (bounds == null) continue;
                    a = Math.Max(a, bounds.X); b = Math.Max(b, bounds.Y); c = Math.Max(c, bounds.Z);
                }
                a *= Math.Abs(s.X); b *= Math.Abs(s.Y); c *= Math.Abs(s.Z);
                if (a + b + c < WorldAssetChunkService.ChunkSize - 1) return;
                // In the renderer the FBX and map basis changes cancel. In
                // game coordinates the placement quaternion rotates XYZ as-is.
                var i = Rotate(q, new MapVector3 { X = a });
                var j = Rotate(q, new MapVector3 { Y = b });
                var k = Rotate(q, new MapVector3 { Z = c });
                x = Math.Abs(i.X) + Math.Abs(j.X) + Math.Abs(k.X);
                y = Math.Abs(i.Y) + Math.Abs(j.Y) + Math.Abs(k.Y);
            }
            else return;
            const int step = WorldAssetChunkService.ChunkSize;
            if (!WorldMapUtilities.IsFinite(x + y)) return;
            x = Math.Min(65536, x + .5);
            y = Math.Min(65536, y + .5);
            if (p.X - x >= region.X - step && p.X + x <= region.X + step * 2 &&
                p.Y - y >= region.Y - step && p.Y + y <= region.Y + step * 2) return;
            if (region.Reach == null) region.Reach = new Dictionary<string, double[]>(StringComparer.Ordinal);
            double[] box;
            if (!region.Reach.TryGetValue(family, out box))
                region.Reach[family] = box = new double[] { region.X, region.Y, region.X + step, region.Y + step };
            box[0] = Math.Min(box[0], Math.Floor(p.X - x));
            box[1] = Math.Min(box[1], Math.Floor(p.Y - y));
            box[2] = Math.Max(box[2], Math.Ceiling(p.X + x));
            box[3] = Math.Max(box[3], Math.Ceiling(p.Y + y));
        }
    }
}
