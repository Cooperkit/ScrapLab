using System;
using System.IO;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldVoxelField
    {
        // A carved segment consists of two octagons and two axial end points.
        // Use a small incremental hull so curved joins and taper are shared
        // exactly between neighbouring segments. No allocations per segment.
        private sealed class VeinHull
        {
            private const int Capacity = 18;
            private const double Epsilon = 1e-8;
            private struct Face
            {
                internal int I, J, K;
                internal double X, Y, Z, W;
                internal double Distance(Point p) { return X*p.X+Y*p.Y+Z*p.Z-W; }
            }
            private readonly Point[] points = new Point[Capacity];
            private readonly Face[] faces = new Face[64];
            private readonly int[] edges = new int[Capacity];
            // The installed roughness is 0.25 m on rock and rich ore.
            // Keep a conservative rejection band around the boundary.
            private const double Band = .31;
            private double margin;
            private Point middle;
            private int count, planes;
            internal int MinX, MinY, MaxX, MaxY;
            private int minZ, maxZ;

            internal void Clear() { count = planes = 0; }
            internal void Add(Point p)
            {
                if (count == Capacity) throw new InvalidDataException("Too many vein corners.");
                points[count++] = p;
                if (count == 1)
                {
                    MinX = MinY = minZ = int.MaxValue;
                    MaxX = MaxY = maxZ = int.MinValue;
                }
                MinX = Math.Min(MinX,(int)Math.Floor(p.X)); MaxX = Math.Max(MaxX,(int)Math.Ceiling(p.X));
                MinY = Math.Min(MinY,(int)Math.Floor(p.Y)); MaxY = Math.Max(MaxY,(int)Math.Ceiling(p.Y));
                minZ = Math.Min(minZ,(int)Math.Floor(p.Z)); maxZ = Math.Max(maxZ,(int)Math.Ceiling(p.Z));
            }
            private void AddFace(int i, int j, int k)
            {
                Point p=points[i],n=points[j].Delta(p).Cross(points[k].Delta(p));
                double length=n.Length;
                if (length<Epsilon) return;
                double scale=(n.Dot(middle.Delta(p))>0?-1:1)/length;
                if (planes>=faces.Length) throw new InvalidDataException("Degenerate vein shape.");
                faces[planes++]=new Face { I=i, J=j, K=k, X=n.X*scale, Y=n.Y*scale, Z=n.Z*scale, W=n.Dot(p)*scale };
            }
            // Shared edges occur twice. Only the horizon survives.
            private void Toggle(int i,int j)
            {
                if (i<j) edges[i]^=1<<j;
                else edges[j]^=1<<i;
            }
            internal bool Build(bool rough=false)
            {
                if (count<4) return false;
                Point origin=points[0];
                int b=0,c=0,d=0;
                double best=Epsilon;
                for(int i=1;i<count;i++){
                    double size=points[i].Delta(origin).Length;
                    if(size>best){b=i;best=size;}
                }
                if (b==0) return false;
                Point tangent=points[b].Delta(origin).Unit();
                best=Epsilon;
                for(int i=1;i<count;i++){
                    double size=points[i].Delta(origin).Cross(tangent).Length;
                    if(size>best){c=i;best=size;}
                }
                if (c==0) return false;
                Point normal=tangent.Cross(points[c].Delta(origin)).Unit();
                best=Epsilon;
                for(int i=1;i<count;i++){
                    double size=Math.Abs(points[i].Delta(origin).Dot(normal));
                    if(size>best){d=i;best=size;}
                }
                if (d==0) return false;
                middle=Point.Half(Point.Half(origin,points[b]),Point.Half(points[c],points[d]));
                planes=0;
                AddFace(0,b,c);AddFace(0,b,d);AddFace(0,c,d);AddFace(b,c,d);
                for(int i=1;i<count;i++)
                {
                    if(i==b || i==c || i==d) continue;
                    int before=planes;
                    for(int f=planes-1;f>=0;f--)
                    {
                        Face face=faces[f];
                        if(face.Distance(points[i])<=Epsilon) continue;
                        Toggle(face.I,face.J);Toggle(face.J,face.K);Toggle(face.K,face.I);
                        faces[f]=faces[--planes];
                    }
                    if (before==planes) continue;
                    for(int j=0;j<count;j++)
                    {
                        int mask=edges[j];
                        if (mask==0) continue;
                        edges[j]=0;
                        for(int k=j+1;k<count;k++)
                            if((mask&(1<<k))!=0) AddFace(j,k,i);
                    }
                }
                // Coplanar triangles impose exactly the same half-space.
                int n=0;
                for(int i=0;i<planes;i++)
                {
                    Face face=faces[i];
                    bool same=false;
                    for(int j=0;j<n;j++)
                    {
                        if(Math.Abs(faces[j].X-face.X)<Epsilon && Math.Abs(faces[j].Y-face.Y)<Epsilon &&
                            Math.Abs(faces[j].Z-face.Z)<Epsilon && Math.Abs(faces[j].W-face.W)<Epsilon)
                        { same=true;break; }
                    }
                    if(!same) faces[n++]=face;
                }
                planes=n;
                margin=rough?Band:0;
                if (rough){MinX--;MinY--;minZ--;MaxX++;MaxY++;maxZ++;}
                return planes>=4;
            }

            internal double LateralDistance(double x,double y)
            {
                double d=Double.MinValue;
                for(int i=0;i<planes;i++)
                    if(faces[i].Z==0)d=Math.Max(d,faces[i].X*x+faces[i].Y*y-faces[i].W);
                return d;
            }

            internal bool InsideBoundary(int x,int y,int z)
            {
                // Noise uses the integer lattice. Plane tests use the physical
                // sample centre. Substituting one for the other shifts a vein.
                double threshold=-.25*BoundaryNoise(x*.2,y*.2,z*.2)+Epsilon;
                var p=new Point(x+.5,y+.5,z+.5);
                for(int i=0;i<planes;i++)if(faces[i].Distance(p)>threshold)return false;
                return true;
            }

            // Clip a vertical line against the hull. Only the band between
            // the inner and outer clips can be affected by surface noise.
            internal bool Column(int x,int y,out int low,out int high,out int insideBottom,out int insideTop)
            {
                double a=minZ,b=maxZ,px=x+.5,py=y+.5,c=a,d=b;
                low=high=insideTop=insideBottom=0;
                for(int i=0;i<planes;i++)
                {
                    double side=faces[i].W+Epsilon-faces[i].X*px-faces[i].Y*py;
                    double z=faces[i].Z;
                    if(z>1e-12)
                    {
                        double bound=(side+margin)/z;
                        if(bound<b)b=bound;
                        if(margin>0){double inner=(side-margin)/z;if(inner<d)d=inner;}
                    }
                    else if(z< -1e-12)
                    {
                        double bound=(side+margin)/z;
                        if(bound>a)a=bound;
                        if(margin>0){double inner=(side-margin)/z;if(inner>c)c=inner;}
                    }
                    else if(side< -margin)return false;
                    else if(side<margin)c=maxZ+1;
                    if(a>b)return false;
                }
                low=(int)Math.Ceiling(a-.5);high=(int)Math.Floor(b-.5);
                insideBottom=(int)Math.Ceiling(Math.Min(maxZ+1,c)-.5);
                insideTop=(int)Math.Floor(Math.Max(minZ-1,d)-.5);
                return low<=high;
            }
        }
    }
}
