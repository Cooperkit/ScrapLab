using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldMapCharacterPose
    {
        // Installed cache variant 5475. The table and matrices use network
        // order, vertices and indices use little endian. Render index ranges
        // precede a separate position-only shadow index range.
        private sealed class CachedSkin
        {
            private sealed class Surface
            {
                internal int Start, Count, Triangles;
                internal string Material;
            }

            private readonly byte[] data;
            private readonly Rig rig;
            private readonly Dictionary<string, double[]> joints = new Dictionary<string, double[]>(StringComparer.Ordinal);
            private int offset, remaining;
            private double[][] bindings;
            private int[] palette;

            private CachedSkin(byte[] bytes, Rig shared)
            {
                data = bytes;
                rig = shared;
            }

            internal static Result Decode(string path, Rig rig, CancellationToken token)
            {
                WorldCharacterCache.Header header;
                return new CachedSkin(WorldCharacterCache.Payload(path, true, out header), rig).Read(path, token);
            }

            private int Take(int length)
            {
                if (length < 0 || data.Length - offset < length)
                    throw new InvalidDataException("Truncated installed character mesh.");
                offset += length;
                return offset - length;
            }

            private int Count(int min, int max)
            {
                int n = MapBlockReader.I32(data, Take(4));
                if (n < min || n > max) throw new InvalidDataException("Invalid installed mesh count or layout.");
                return n;
            }

            private string Name()
            {
                int n = MapBlockReader.U16(data, Take(2));
                if (n < 1 || n > 256) throw new InvalidDataException("Invalid installed character name.");
                return new UTF8Encoding(false, true).GetString(data, Take(n), n);
            }

            private double Number()
            {
                float n = BitConverter.ToSingle(BitConverter.GetBytes(MapBlockReader.I32(data, Take(4))), 0);
                if (!Finite(n) || Math.Abs(n) > 65536) throw new InvalidDataException("Invalid installed character transform.");
                return n;
            }

            private double[] Matrix()
            {
                var values = new double[16];
                for (int col = 3; col >= 0; col--)
                    for (int row = 3; row >= 0; row--)
                        values[row * 4 + col] = Number();
                if (Math.Abs(values[12]) + Math.Abs(values[13]) + Math.Abs(values[14]) +
                    Math.Abs(values[15] - 1) > .0001) throw new InvalidDataException("Non-affine character joint.");
                return values;
            }

            private void Joint(double[] parent, int depth, int ancestor = -1)
            {
                if (--remaining < 0 || depth > 128) throw new InvalidDataException("Invalid cached joint hierarchy.");
                string name = Name();
                double[] local = Matrix(), world;
                if (!rig.Pose.TryGetValue(name, out world))
                {
                    double[] sampled;
                    if (rig.Channels.TryGetValue(name + "/matrix", out sampled) ||
                        rig.Channels.TryGetValue(name + "/transform", out sampled))
                    {
                        if (sampled.Length != 16) throw new InvalidDataException("Invalid cached animation channel.");
                        local = sampled;
                    }
                    world = Multiply(parent, local);
                }
                if (joints.ContainsKey(name)) throw new InvalidDataException("Ambiguous cached joint.");
                joints.Add(name, world);
                int children = Count(0, remaining);
                int node = rig.Bake == null ? -1 : rig.Bake.Joint(new[]{name},ancestor,local);
                for (int i = 0; i < children; i++) Joint(world, depth + 1, node);
            }

            private Result Read(string path, CancellationToken token)
            {
                Count(0, 0);
                int count = Count(1, 96);
                remaining = Count(1, 2048);
                int bones = Count(1, 256);
                Count(0, 0);
                var parts = new Surface[count];
                int total = 0;
                for (int i = 0; i < count; i++)
                {
                    var part = parts[i] = new Surface { Material = Name(), Count = Count(1, 65536), Triangles = Count(3, MaximumVertices - total) };
                    int shadow = Count(0, MaximumVertices);
                    if (part.Triangles % 3 != 0 || shadow % 3 != 0)
                        throw new InvalidDataException("Invalid cached character triangles.");
                    total += part.Triangles;
                    for (int j = 0; j < 3; j++) Count(0, 0);
                    for (int j = 0; j < 6; j++) Number();
                    part.Start = Take(32 * part.Count + 2 * (part.Triangles + shadow));
                }
                Joint(Identity(), 0);
                if (remaining != 0) throw new InvalidDataException("Incomplete cached character skeleton.");
                if (rig.Bake != null) palette = new int[bones];
                bindings = new double[bones][];
                for (int j = 0; j < bones; j++)
                {
                    string name = Name();
                    double[] global;
                    if (!joints.TryGetValue(name, out global)) throw new InvalidDataException("Unresolved cached body joint.");
                    double[] inverse = Matrix();
                    bindings[j] = Multiply(global, inverse);
                    if (palette != null) palette[j] = rig.Bake.Bind(name, inverse);
                }
                if (offset != data.Length) throw new InvalidDataException("Unexpected cached character data.");
                var result = new Result { Vertices = total };
                foreach (var pair in joints)
                {
                    var scaled = (double[])pair.Value.Clone();
                    scaled[3] *= .25; scaled[7] *= .25; scaled[11] *= .25;
                    result.Bones.Add(pair.Key, scaled);
                }
                foreach (var p in parts)
                {
                    var part = new Part { Material = p.Material, Name = Path.GetFileNameWithoutExtension(path) };
                    part.Data.Capacity = p.Triangles * 8;
                    var rest = palette == null ? null : new RestPoint[p.Count];
                    if (rest != null) part.Rest = new List<RestPoint>(p.Triangles);
                    float[] attributes = new float[8 * p.Count];
                    for (int i = 0; i < p.Count; i++)
                    {
                        if ((i & 511) == 0) token.ThrowIfCancellationRequested();
                        Vertex(p.Start + i * 32, attributes, i * 8, rest);
                    }
                    int cursor = p.Start + 32 * p.Count;
                    for (int i = 0; i < p.Triangles; i++, cursor += 2)
                    {
                        int index = data[cursor] | data[cursor + 1] << 8;
                        if (index >= p.Count) throw new InvalidDataException("Invalid cached character index.");
                        if (rest != null) part.Rest.Add(rest[index]);
                        for (int j = 0; j < 8; j++)
                        {
                            float v = attributes[index * 8 + j];
                            if (j < 3)
                            {
                                result.Minimum[j] = Math.Min(result.Minimum[j], v);
                                result.Maximum[j] = Math.Max(result.Maximum[j], v);
                            }
                            part.Data.Add(v);
                        }
                    }
                    result.Parts.Add(part);
                }
                return result;
            }

            private double Half(int i)
            {
                int v = data[i] | data[i + 1] << 8;
                int e = (v >> 10) & 31, m = v & 1023;
                if (e == 31) throw new InvalidDataException("Non-finite character attribute.");
                double n = e == 0 ? m / 16777216.0 : (m + 1024.0) * (1 << e) / 33554432.0;
                return v < 32768 ? n : -n;
            }

            private void Vertex(int i, float[] a, int start, RestPoint[] rest)
            {
                var weights = rest == null ? null : new SkinWeights();
                var transform = new double[16];
                double sum = 0;
                for (int j = 0; j < 4; j++)
                {
                    int bone = data[i + 20 + j];
                    double weight = Half(i + 24 + 2 * j);
                    if (weight == 0) continue;
                    if (weight < 0 || weight > 1.001 || bone >= bindings.Length)
                        throw new InvalidDataException("Invalid cached skin influence.");
                    for (int k = 0; k < transform.Length; k++) transform[k] += weight * bindings[bone][k];
                    if (weights != null) weights.Add(palette[bone], weight);
                    sum += weight;
                }
                if (Math.Abs(sum - 1) > .002 || Half(i + 6) != 1)
                    throw new InvalidDataException("Unverified cached skin weights.");
                for (int k = 0; k < transform.Length; k++) transform[k] /= sum;
                double[] position = new[] { Half(i), Half(i + 2), Half(i + 4) };
                double[] p = Point(transform, position);
                int packed = BitConverter.ToInt32(data, i + 12);
                var normal = new double[3];
                for (int j = 0; j < 3; j++) normal[j] = ((packed >> (j * 10)) & 1023) / 511.5 - 1;
                if (rest != null) rest[start/8] = new RestPoint { Position=position, Normal=normal, Weights=weights };
                double[] n = Normal(transform, normal);
                for (int j = 0; j < 3; j++)
                {
                    if (!Finite(p[j]) || !Finite(n[j]) || Math.Abs(p[j]) > 512) throw new InvalidDataException("Invalid cached pose.");
                    a[start + j] = (float)(p[j] * .25);
                    a[start + j + 3] = (float)n[j];
                }
                a[start + 6] = (float)Half(i + 8);
                a[start + 7] = (float)Half(i + 10);
            }
        }
    }
}
