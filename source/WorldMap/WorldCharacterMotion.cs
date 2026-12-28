using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldMapCharacterPose
    {
        // Captured only while preparing a requested cosmetic idle. A model
        // remains independently available if this optional step fails.
        internal sealed class SkinWeights
        {
            internal readonly ushort[] Joint = new ushort[6];
            internal readonly double[] Weight = new double[6];
            private int filled;

            internal void Add(int id, double value)
            {
                if (value == 0) return;
                if (id < 0 || id > 511 || filled == Joint.Length || value < 0 || value > 1.001 || !Finite(value))
                    throw new InvalidDataException("Unsupported idle influence.");
                Joint[filled] = (ushort)id;
                Weight[filled++] = value;
            }
        }

        internal sealed class RestPoint
        {
            internal double[] Position, Normal;
            internal SkinWeights Weights;
        }

        internal sealed class IdleBake
        {
            private sealed class Track
            {
                internal double[] Seconds;
                internal double[][] Data;
                internal double[] Sample(double phase)
                {
                    if (Data.Length == 1 || phase == 0) return Data[0];
                    double at = Seconds[0] + phase * (Seconds[Seconds.Length - 1] - Seconds[0]);
                    int j = Array.BinarySearch(Seconds,at);
                    if (j >= 0) return Data[j];
                    j = ~j;
                    if (j <= 0 || j == Seconds.Length) return Data[j == 0 ? 0 : j - 1];
                    double f = (at - Seconds[j-1]) / (Seconds[j] - Seconds[j-1]);
                    var m = new double[Data[0].Length];
                    for (int i = 0; i < m.Length; i++) m[i] = Data[j-1][i]*(1-f) + Data[j][i]*f;
                    return m;
                }
            }

            private sealed class Step
            {
                internal string Type;
                internal double[] Initial;
                internal Track[] Tracks = new Track[4];

                internal double[] At(double phase)
                {
                    var v=(double[])Initial.Clone();
                    for (int i=0;i<v.Length;i++) if(Tracks[i]!=null)v[i]=Tracks[i].Sample(phase)[0];
                    if (Type=="rotate") return Rotation(v);
                    var m=Identity();
                    for(int k=0;k<3;k++)m[Type=="translate"?4*k+3:5*k]=v[k];
                    return m;
                }
            }

            private sealed class Node
            {
                internal int Parent;
                internal double[] Local, Global;
                internal Track Clip;
                internal List<Step> Components;
            }

            private sealed class Binding
            {
                internal int Joint;
                internal double[] Inverse;
            }

            private readonly Dictionary<string,Track> tracks = new Dictionary<string,Track>(StringComparer.Ordinal);
            private readonly List<Node> nodes = new List<Node>();
            private readonly Dictionary<string,int> names = new Dictionary<string,int>(StringComparer.Ordinal);
            private readonly List<Binding> bindings = new List<Binding>();
            private readonly List<RestPoint> vertices = new List<RestPoint>();
            private readonly List<float> reference = new List<float>();
            private double duration;
            internal const int MaxBytes = 12 * 1024 * 1024;
            internal const int MaxPoints = 100000;

            internal void TrackChannel(string target, double[] times, double[][] matrices, bool primary)
            {
                if (times.Length < 1 || times.Length > 720 || tracks.Count >= 512)
                    throw new InvalidDataException("Idle sample budget exceeded.");
                for (int i = 0; i < times.Length; i++)
                    if (!Finite(times[i]) || (i > 0 && times[i] <= times[i-1]) || (matrices[i].Length != 16 && matrices[i].Length != 1))
                        throw new InvalidDataException("Invalid idle timestamps.");
                if (primary) duration = Math.Max(duration, times[times.Length-1]-times[0]);
                tracks[target]=new Track { Seconds=times, Data=matrices };
            }

            internal int Joint(IEnumerable<string> aliases, int parent, double[] local, string sid = "matrix", XmlElement element = null)
            {
                foreach (string key in aliases)
                {
                    int found;
                    if (key.Length>0 && names.TryGetValue(key, out found)) return found;
                }
                if (nodes.Count >= 1024) throw new InvalidDataException("Too many idle joints.");
                var node = new Node { Parent=parent, Local=local };
                int index = nodes.Count;
                foreach (string key in aliases)
                {
                    if (key.Length == 0) continue;
                    names[key]=index;
                    Track clip;
                    if (tracks.TryGetValue(key+"/"+sid, out clip) || tracks.TryGetValue(key+"/transform", out clip))
                        node.Clip=clip;
                }
                // Older roaming clips animate separate local Euler and translation
                // components. Preserve the order of the source node transforms.
                if (element != null && node.Clip == null)
                {
                    var steps=new List<Step>();
                    bool sampled=false;
                    foreach (XmlElement part in element.ChildNodes.OfType<XmlElement>())
                    {
                        string type=part.LocalName;
                        if(type!="rotate" && type!="translate" && type!="scale") continue;
                        string key=part.GetAttribute("sid");
                        var step=new Step { Type=type, Initial=Numbers(part.InnerText,4) };
                        if (step.Initial.Length!=(type=="rotate"?4:3)) throw new InvalidDataException("Unknown idle component width.");
                        foreach (string alias in aliases)
                            for(int i=0;i<step.Initial.Length;i++)
                            {
                                string target=alias+"/"+(key==""?type:key)+"."+(i==3?"ANGLE":"XYZ"[i].ToString());
                                Track curve;
                                if(tracks.TryGetValue(target,out curve)) { step.Tracks[i]=curve; sampled=true; }
                            }
                        steps.Add(step);
                    }
                    if (sampled) node.Components=steps;
                }
                nodes.Add(node);
                return index;
            }

            internal int Bind(string joint, double[] inverse)
            {
                int index;
                if (!names.TryGetValue(joint,out index)) throw new InvalidDataException("Unknown idle bind joint.");
                for (int i=0;i<bindings.Count;i++)
                    if (bindings[i].Joint==index && bindings[i].Inverse.SequenceEqual(inverse)) return i;
                if (bindings.Count>=512) throw new InvalidDataException("Excessive idle palette.");
                bindings.Add(new Binding { Joint=index, Inverse=inverse });
                return bindings.Count-1;
            }

            internal void Include(Part part)
            {
                if (part.Rest == null || part.Rest.Count*8!=part.Data.Count ||
                    vertices.Count+part.Rest.Count>MaxPoints) throw new InvalidDataException("Unsupported idle vertex count.");
                vertices.AddRange(part.Rest);
                reference.AddRange(part.Data);
            }

            private float[] Palette(int samples, CancellationToken token)
            {
                if (bindings.Count==0 || duration < .15 || duration>24)
                    throw new InvalidDataException("No suitable idle tracks.");
                var result=new float[samples*bindings.Count*12];
                double movement=0;
                int at=0, root;
                double[] origin=null;
                if(!names.TryGetValue("root_jnt",out root))root=-1;
                for (int f=0;f<samples;f++)
                {
                    token.ThrowIfCancellationRequested();
                    double phase=(double)f/(samples-1);
                    foreach (var node in nodes)
                    {
                        double[] local=node.Clip == null ? node.Local : node.Clip.Sample(phase);
                        if(node.Components!=null)
                        {
                            local=Identity();
                            foreach(var step in node.Components)local=Multiply(local,step.At(phase));
                        }
                        node.Global=node.Parent<0 ? local : Multiply(nodes[node.Parent].Global, local);
                    }
                    if (root>=0)
                    {
                        if (origin==null) origin=nodes[root].Global;
                        // The Totebot sways up to 8.5 cm around its origin and
                        // returns to it. Disallow travel and non-closing roots.
                        double drift=0;
                        for (int i=3;i<12;i+=4)
                        {
                            double delta=(origin[i]-nodes[root].Global[i])*.25;
                            drift+=delta*delta;
                        }
                        double limit=f==samples-1 ? .002 : .12;
                        if (drift>limit*limit) throw new InvalidDataException("Global travel in idle clip.");
                    }
                    for (int j=0;j<bindings.Count;j++)
                    {
                        var binding=bindings[j];
                        double[] m=Multiply(nodes[binding.Joint].Global,binding.Inverse);
                        for (int k=0;k<12;k++)
                        {
                            double value=k%4==3 ? m[k]*.25 : m[k];
                            if (!Finite(value) || Math.Abs(value)>512) throw new InvalidDataException("Invalid animated joint.");
                            if (f>0)
                            {
                                double diff=Math.Abs(result[12*j+k]-value);
                                if (f==samples-1 && diff>.24)
                                    throw new InvalidDataException("The pose does not loop continuously.");
                                movement=Math.Max(movement,diff);
                            }
                            result[at++]=(float)value;
                        }
                    }
                }
                if (movement<.0001) throw new InvalidDataException("Stationary clip.");
                // Small loop endpoint differences in e.g. a Haybot's torso
                // are eased back over the last four native samples.
                int stride=bindings.Count*12,tail=Math.Min(4,(samples-1)/3);
                for(int i=0;i<stride;i++)
                {
                    float difference=result[i]-result[result.Length-stride+i];
                    for(int j=1;j<tail;j++)
                    {
                        float t=(float)j/tail;
                        result[result.Length-(tail+1-j)*stride+i]+=difference*t*t*(3-2*t);
                    }
                    result[result.Length-stride+i]=result[i];
                }
                return result;
            }

            private static ushort Quantize(double n)
            {
                if (!Finite(n) || n<-.001 || n>1.001) throw new InvalidDataException("Invalid idle attribute.");
                return (ushort)Math.Round(Math.Max(0, Math.Min(1, n))*65535);
            }

            // SLIDLE01, little endian. All vertices remain in the same order as
            // the validated static pose. Matrices are three affine rows in metres.
            internal byte[] Finish(string modelId, string attachment, CancellationToken token)
            {
                if (vertices.Count == 0 || vertices.Count > MaxPoints) throw new InvalidDataException("Missing idle vertices.");
                int follow=String.IsNullOrEmpty(attachment)?-1:Bind(attachment,Identity());
                int frames=Math.Max(3,Math.Min(361,1+(int)Math.Round(duration*30)));
                if (frames*bindings.Count*48>4*1024*1024)
                    frames=4*1024*1024/(bindings.Count*48);
                if (frames < Math.Min(20,Math.Round(duration*12))) throw new InvalidDataException("Pose resolution exceeds the budget.");
                float[] matrices=Palette(frames,token);
                // Verify that the animated recipe is attached to exactly the
                // same body as the static point, including supplementary bones.
                for (int i=0; i<vertices.Count; i++)
                {
                    var v=vertices[i];
                    double sum=v.Weights.Weight.Sum();
                    for (int axis=0;axis<3;axis++)
                    {
                        double value=0;
                        for (int j=0;j<6;j++)
                        {
                            if (v.Weights.Weight[j]==0) continue;
                            int at=12*v.Weights.Joint[j]+axis*4;
                            double component=matrices[at+3];
                            for (int k=0;k<3;k++) component+=matrices[at+k]*v.Position[k]*.25;
                            value+=component*(v.Weights.Weight[j]/sum);
                        }
                        if (!Finite(value) || Math.Abs(value-reference[i*8+axis])>.0001)
                            throw new InvalidDataException("The idle differs from its reference body.");
                    }
                }
                using (var output=new MemoryStream())
                using (var writer=new BinaryWriter(output))
                {
                    writer.Write(Encoding.ASCII.GetBytes("SLIDLE01"));
                    writer.Write(Encoding.ASCII.GetBytes(modelId));
                    writer.Write(vertices.Count);writer.Write(bindings.Count);writer.Write(frames);
                    writer.Write((float)duration);writer.Write(follow);writer.Write(0);
                    foreach (float value in matrices) writer.Write(value);
                    foreach (var vertex in vertices)
                        for (int k=0;k<3;k++) writer.Write((float)(vertex.Position[k]*.25));
                    foreach (var v in vertices)
                    {
                        double length=Math.Sqrt(v.Normal.Sum(a=>a*a)),sum=v.Weights.Weight.Sum();
                        if (Math.Abs(sum-1)>.01 || length<1e-8) throw new InvalidDataException("Invalid idle skin data.");
                        for (int j=0;j<3;j++) writer.Write(Quantize(.5+.5*v.Normal[j]/length));
                        writer.Write((ushort)0);
                        for (int j=0;j<4;j++) writer.Write(v.Weights.Joint[j]);
                        for (int j=0;j<4;j++) writer.Write(Quantize(v.Weights.Weight[j]/sum));
                        for (int j=4;j<6;j++) writer.Write(v.Weights.Joint[j]);
                        for (int j=4;j<6;j++) writer.Write(Quantize(v.Weights.Weight[j]/sum));
                    }
                    if (output.Length>MaxBytes || output.Length!=64+matrices.Length*4+vertices.Count*44)
                        throw new InvalidDataException("Invalid generated idle buffer.");
                    return output.ToArray();
                }
            }
        }
    }
}
