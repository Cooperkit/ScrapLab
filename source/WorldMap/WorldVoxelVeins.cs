using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldVoxelField
    {
        // Tutorial mining volumes are aligned on chunk boundaries. Drill levels
        // use a displaced envelope around two intersecting boxes. Their 3 m
        // inset includes the two-metre displacement and a solid outside layer.
        private void Foundation(CancellationToken token, int parallelism = 4)
        {
            if (depth != 2 && depth != 4 && depth != 6) return;
            int left=bounds.XMin*4, right=(bounds.XMax+1)*4;
            int bottom=bounds.YMin*4, top=(bounds.YMax+1)*4;
            if (depth == 2)
            {
                for(int cy=Math.Max(bottom,-48);cy<Math.Min(top,4);cy++)
                for(int cx=Math.Max(left,-4);cx<Math.Min(right,cy<-16 && cy>=-24?12:8);cx++)
                for(int z=cy<-16?2:4;z<6;z++) Set(Key(cx,cy,z),Uniform[95]);
                return;
            }
            var hull=new VeinHull();
            MiningBox(hull,left,-24,right,-4);
            MiningBox(hull,-4,bottom,8,top-4);
            if(!hull.Build()){Unsupported++;return;}
            // Eight 16 m chunks per column. Keep at most 8 MiB of new
            // samples in flight regardless of the size of the saved layout.
            const int batchSize = 256, stripe = 8;
            int width = right - left, columns = width * (top - 4 - bottom);
            var results = new byte[batchSize * 8][];
            var options = new ParallelOptions
            {
                CancellationToken = token,
                MaxDegreeOfParallelism = Math.Max(1, Math.Min(parallelism, Environment.ProcessorCount / 2))
            };
            for (int start = 0; start < columns; start += batchSize)
            {
                int first = start, count = Math.Min(columns - start, batchSize);
                Parallel.For(0, (count + stripe - 1) / stripe, options, i =>
                {
                    var lateral = new double[256];
                    var floor = new int[256];
                    for (int j = i * stripe; j < Math.Min(count, (i + 1) * stripe); j++)
                    {
                        token.ThrowIfCancellationRequested();
                        int column = first + j;
                        DrillColumn(hull, left + column % width, bottom + column / width,
                            lateral, floor, results, j * 8);
                    }
                });

                // Set and chunk accounting are single-writer. Preserve Y,X,Z
                // order for overlays, packing and reproducible binary pages.
                for (int i = 0; i < count; i++)
                {
                    int x = left + (first + i) % width, y = bottom + (first + i) / width;
                    for (int z = 0; z < 8; z++)
                    {
                        int slot = i * 8 + z;
                        if (results[slot] == null) continue;
                        Set(Key(x, y, z), results[slot]);
                        results[slot] = null;
                    }
                }
            }
        }

        private static void DrillColumn(VeinHull hull, int cx, int cy, double[] lateral,
            int[] floor, byte[][] results, int first)
        {
            double minDistance = Double.MaxValue, maxDistance = Double.MinValue;
            int low = 64, high = 0;
            for (int xy = 0; xy < 256; xy++)
            {
                double x = cx * 16 + (xy >> 4) + .5, y = cy * 16 + (xy & 15) + .5;
                double d = lateral[xy] = hull.LateralDistance(x, y);
                minDistance = Math.Min(minDistance, d);
                maxDistance = Math.Max(maxDistance, d);
                // The lift's protected frustum spans -1 to 63 metres and narrows
                // from 256 to 128 metres. A point on its plane is unprotected.
                double edge = Math.Max(Math.Abs(x - 32), Math.Abs(y - 32));
                int baseZ = floor[xy] = Math.Max(0, Math.Min(63, (int)Math.Ceiling(126.5 - edge)));
                low = Math.Min(low, baseZ);
                high = Math.Max(high, baseZ);
            }
            if (minDistance > 2.4) return;
            for (int cz = 0; cz < 8; cz++)
            {
                int start = cz * 16;
                if (low >= start + 16) continue;
                if (cz > 0 && cz < 7 && high <= start && maxDistance < -2.4)
                {
                    results[first + cz] = Uniform[95];
                    continue;
                }
                var data = new byte[4096];
                for (int xy = 0; xy < 256; xy++)
                {
                    double side = lateral[xy];
                    double x = (cx * 16 + (xy >> 4)) * .1, y = (cy * 16 + (xy & 15)) * .1;
                    for (int dz = 0; dz < 16; dz++)
                    {
                        int z = start + dz;
                        double dist = Math.Max(side, Math.Max(2.5 - z, z - 124.5));
                        bool rock = z >= floor[xy] && (dist < -2.4 ||
                            dist <= 2.4 && dist <= -2 * BoundaryNoise(x, y, z * .1));
                        data[xy * 16 + dz] = rock ? (byte)95 : (byte)255;
                    }
                }
                results[first + cz] = Compact(data);
            }
        }

        private static void MiningBox(VeinHull hull,int x0,int y0,int x1,int y1)
        {
            for(int i=0;i<8;i++)hull.Add(new Point((i&1)==0?x0*16+3:x1*16-3,
                (i&2)==0?y0*16+3:y1*16-3,(i&4)==0?3:125));
        }

        private struct Point
        {
            internal double X, Y, Z;
            internal Point(double x, double y, double z) { X = x; Y = y; Z = z; }
            internal double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
            internal Point Delta(Point p) { return new Point(X - p.X, Y - p.Y, Z - p.Z); }
            internal Point Unit() { double m = Math.Max(1e-10, Length); return new Point(X / m, Y / m, Z / m); }
            internal Point Cross(Point p) { return new Point(Y*p.Z - Z*p.Y, Z*p.X - X*p.Z, X*p.Y - Y*p.X); }
            internal double Dot(Point p) { return X*p.X + Y*p.Y + Z*p.Z; }
            internal static Point Half(Point a, Point b) { return Mix(a,b,.5,0,1); }
            internal static Point Mix(Point a, Point b, double u, double start, double end)
            {
                double t = end == start ? 0 : (u - start) / (end - start);
                return new Point(a.X + (b.X-a.X)*t, a.Y + (b.Y-a.Y)*t, a.Z + (b.Z-a.Z)*t);
            }
        }

        // Nonuniform cubic spline parameterized by accumulated distance between
        // successive saved positions. End knots are clamped to the saved ends.
        private static Point[] Spline(List<Point> path, int detail)
        {
            int last = path.Count - 1;
            double[] s = new double[last + 1];
            for (int i = 1; i <= last; i++) s[i] = s[i-1] + path[i].Delta(path[i-1]).Length;
            var points = new Point[last * detail + 1];
            for (int j = 0; j < points.Length; j++)
            {
                int i = Math.Min(last - 1, j / detail);
                double u = s[i] + (s[i+1] - s[i]) * (j - i * detail) / detail;
                int a = Math.Max(0, i-1), d = Math.Min(last, i+2);
                double left = s[Math.Max(0, i-2)], right = s[Math.Min(last, i+3)];
                var ab = Point.Mix(path[a], path[i], u, left, s[i+1]);
                var bc = Point.Mix(path[i], path[i+1], u, s[a], s[d]);
                var cd = Point.Mix(path[i+1], path[d], u, s[i], right);
                points[j] = Point.Mix(Point.Mix(ab, bc, u, s[a], s[i+1]),
                    Point.Mix(bc, cd, u, s[i], s[d]), u, s[i], s[i+1]);
            }
            return points;
        }

        private static double Sqrt01(double n) { return Math.Sqrt(Math.Min(1, Math.Max(0, n))); }

        private static double Radius(int tunnel, int type, int layer, int i, int count)
        {
            double step = (i+1)/1.7;
            double wave = Math.Sin(Math.PI * ((i+1)/(type == 4 ? 6.0 : 3.0) - .5));
            double r;
            if (type == 0) r = Math.Min(4,Math.Max(2,5*Noise(2672+2*tunnel+step)+1));
            else if (layer == 0) r = Sqrt01(wave)*(type == 4 ? 4.5 : 3);
            else if (type == 4) r = layer == 1 ? 2 : Sqrt01((wave-.5)*2)*3;
            else
            {
                double n = 4*Math.Abs(Noise(2791+131*tunnel+step));
                r = layer == 1 ? Math.Max(Math.Min(5,n+2),Sqrt01((wave+.5)/1.5)*4.5) : Math.Min(2,n+1);
            }
            double end = type == 0 ? 1 : type == 1 && layer > 0 ? (layer == 1 ? 2 : 0) : r;
            int distance = Math.Min(i, count-1-i);
            return distance < 1 ? end : distance == 1 ? (r + end) * .5 : r;
        }

        private struct Section
        {
            internal Point Position, Right, Up;
            internal double Width;

            internal Section(Point[] line, int index, Point previousUp, double width)
            {
                int last = line.Length-1;
                Position = line[index]; Width = width;
                Point axis = line[Math.Min(index+1,last)].Delta(line[Math.Max(0,index-1)]).Unit();
                Point guide = new Point(0,0,1);
                if (Math.Abs(axis.Z)>.99995)
                {
                    guide = previousUp;
                    if (guide.Length<.5 || Math.Abs(guide.Dot(axis))>.99995) guide = new Point(1,0,0);
                }
                Right = axis.Cross(guide).Unit();
                Up = Right.Cross(axis).Unit();
            }

            internal void Append(VeinHull hull)
            {
                if (Width < 1e-7) { hull.Add(Position); return; }
                for(int j=0;j<8;j++)
                {
                    double x=(j<4?-Width:Width)*(j%4<2?1:.5);
                    double y=(j%2==0?-Width:Width)*(j%4<2?.5:1);
                    hull.Add(new Point(Position.X+x*Right.X+y*Up.X, Position.Y+x*Right.Y+y*Up.Y,
                        Position.Z+x*Right.Z+y*Up.Z));
                }
            }
        }

        private void Stroke(VeinHull hull, int tunnel, Point[] line, int type, int layer)
        {
            int required = layer == 2 ? (type == 4 ? 5 : 1) : 2;
            int fill = (type == 0 ? 4 : layer == 0 ? 5 : 1) * 32 + 31;
            var a = new Section(line,0,new Point(),Radius(tunnel,type,layer,0,line.Length));
            for (int i = 1; i < line.Length; i++)
            {
                var b = new Section(line,i,a.Up,Radius(tunnel,type,layer,i,line.Length));
                var left = a;
                a = b;
                if (Math.Max(left.Width,b.Width) < 1e-7) continue;
                hull.Clear();
                left.Append(hull); b.Append(hull);
                hull.Add(i>1 ? Point.Half(left.Position,line[i-2]) :
                    Point.Mix(left.Position,b.Position,-.5,0,1));
                hull.Add(i+1<line.Length ? Point.Half(b.Position,line[i+1]) :
                    Point.Mix(left.Position,b.Position,1.5,0,1));
                bool noise=type==0 || layer==1;
                if (!hull.Build(noise)) continue;
                for (int x=hull.MinX; x<hull.MaxX; x++)
                for (int y=hull.MinY; y<hull.MaxY; y++)
                {
                    int low,high,insideBottom,insideTop;
                    if(!hull.Column(x,y,out low,out high,out insideBottom,out insideTop))continue;
                    int xy=((x&15)<<8)|((y&15)<<4);
                    for (int z=low;z<=high;)
                    {
                        long key=Key(x>>4,y>>4,z>>4);
                        int stop=Math.Min(high+1,(z|15)+1);
                        byte[] data;
                        if (!chunks.TryGetValue(key,out data)) {z=stop;continue;}
                        if(data.Length==1)
                        {
                            if((data[0]>>5)!=required){z=stop;continue;}
                            data=Mutable(key); Set(key,data);
                        }
                        for(;z<stop;z++)
                        {
                            int index=xy|(z&15);
                            byte before=data[index];
                            if((before>>5)!=required) continue;
                            if(noise && (z<insideBottom || z>insideTop) && !hull.InsideBoundary(x,y,z))continue;
                            data[index]=layer==2?(byte)(before&224):(byte)fill;
                        }
                    }
                }
            }
        }

        private void ResourcePaths(LuaTable tunnels, CancellationToken token)
        {
            if (tunnels == null || tunnels.Count == 0) return;
            var hull = new VeinHull();
            int remaining = 32768;
            foreach (var entry in tunnels.Entries)
            {
                token.ThrowIfCancellationRequested();
                int tunnel = entry.Key is long && (long)entry.Key>0 && (long)entry.Key<=32768 ?
                    (int)(long)entry.Key : entry.Key is int ? (int)entry.Key : 0;
                if (tunnel<1 || tunnel>32768) { Unsupported++; continue; }
                var record = entry.Value as LuaTable;
                if (record == null) { Unsupported++; continue; }
                string name = record.Get("tunnelType") as string;
                // Sparkstone has no voxel operation. Its models are saved harvestables.
                if (name == "TtVeinSparkstone") continue;
                int type = name == "TtVeinRich" ? 0 : name == "TtVeinT1" ? 1 : name == "TtVeinT4" ? 4 : -1;
                var positions = record.Get("positions") as LuaTable;
                if (type < 0 || positions == null || positions.Count < 2 || positions.Count > 1024 ||
                    (remaining -= positions.Count) < 0) { Unsupported++; continue; }
                var path = new List<Point>();
                foreach (var sample in positions.Entries)
                {
                    var p = sample.Value as LuaUserData;
                    if (p == null || p.Type != "Vec3" || !(Math.Abs(p.X) < 16384 &&
                        Math.Abs(p.Y) < 16384 && Math.Abs(p.Z) < 1024)) break;
                    var point = new Point(p.X, p.Y, p.Z);
                    if (path.Count > 0 && point.Delta(path[path.Count-1]).Length > 24) break;
                    path.Add(point);
                }
                if (path.Count != positions.Count) { Unsupported++; continue; }
                if (type == 0) Stroke(hull, tunnel, Spline(path, 1), 0, 0);
                else
                {
                    var line = Spline(path, 3);
                    Stroke(hull, tunnel, line, type, 0);
                    Stroke(hull, tunnel, type == 4 ? Spline(path, 1) : line, type, 1);
                    Stroke(hull, tunnel, line, type, 2);
                }
                Veins++;
            }
        }
    }
}
