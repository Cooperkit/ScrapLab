using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ScrapLab.WorldMap
{
    // terrain_overworld.lua evaluates from cell centre to cell centre.
    // Compiling the three horizontal Beziers once keeps each pixel and
    // placement free of neighbour lookups and temporary allocations.
    internal sealed class TerrainElevation
    {
        private struct Curve
        {
            private readonly double a, b, c, d;
            internal Curve(double p0, double p1, double p2, double p3)
            {
                a = p0; b = 3 * (p1 - p0); c = 3 * (p0 - 2 * p1 + p2);
                d = p3 - p0 + 3 * (p1 - p2);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal double At(double x) { return a + x * (b + x * (c + x * d)); }
        }

        private struct Patch
        {
            internal Curve South, Edge, North;
            internal double South0, SouthStep, North0, NorthStep;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal double At(double x, double y)
            {
                double a = South.At(x), mid = Edge.At(x), d = North.At(x);
                double b = mid + (a - mid) * (South0 + SouthStep * x);
                double c = mid + (d - mid) * (North0 + NorthStep * x);
                double other = 1 - y;
                return other * other * (other * a + 3 * y * b) + y * y * (3 * other * c + y * d);
            }
        }

        private static readonly ConditionalWeakTable<List<MapTerrainCell>, TerrainElevation> Fields =
            new ConditionalWeakTable<List<MapTerrainCell>, TerrainElevation>();
        private static readonly TerrainElevation Empty = new TerrainElevation(null);
        private readonly int x0, y0, width, height;
        private readonly Patch[] patches;
        private readonly MapTerrainCell[] cells;

        internal static TerrainElevation For(List<MapTerrainCell> source)
        {
            if (source == null || source.Count == 0 || (source[0] != null && source[0].ProjectedKey != null)) return Empty;
            return Fields.GetValue(source, list => new TerrainElevation(list));
        }

        internal TerrainElevation(List<MapTerrainCell> source)
        {
            if (source == null || source.Count == 0) return;
            foreach (var cell in source)
            {
                if (cell == null || !Valid(cell.SouthWest) || !Valid(cell.SouthEast) ||
                    !Valid(cell.NorthWest) || !Valid(cell.NorthEast))
                    throw new InvalidDataException("Missing or non-finite terrain elevation.");
            }
            x0 = source.Min(t => t.X);
            y0 = source.Min(t => t.Y);
            width = checked(source.Max(t => t.X) - x0 + 1);
            height = checked(source.Max(t => t.Y) - y0 + 1);
            if (width > 2048 || height > 2048 || (long)width * height > 262144)
                throw new InvalidDataException("Terrain elevation field is too large.");
            cells = new MapTerrainCell[width * height];
            foreach (var cell in source) cells[(cell.Y-y0)*width + cell.X-x0] = cell;
            patches = new Patch[(width+1) * (height+1)];
            for (int y = 0; y <= height; y++)
            for (int x = 0; x <= width; x++)
            {
                int left = Math.Max(0,x-1), right = Math.Min(width-1,x);
                int below = Math.Max(0,y-1)*width, above = Math.Min(height-1,y)*width;
                var a = cells[below+left]; var b = cells[below+right];
                var c = cells[above+left]; var d = cells[above+right];
                var fallback = a ?? b ?? c ?? d;
                if (fallback == null) continue;
                a = a ?? fallback; b = b ?? fallback; c = c ?? fallback; d = d ?? fallback;
                // The north edge of the south row is also the south edge
                // of the north row. Average road flatness at both ends.
                double l = (a.NorthWest.Elevation + a.NorthEast.Elevation) * .5;
                double r = (b.NorthWest.Elevation + b.NorthEast.Elevation) * .5;
                double centre = a.NorthEast.Elevation;
                patches[y*(width+1)+x] = new Patch {
                    South = Mid(a,b), North = Mid(c,d),
                    Edge = new Curve(l, centre + (l-centre) * (FlatX(a)+FlatX(c)) * .5,
                        centre + (r-centre) * (FlatX(b)+FlatX(d)) * .5, r),
                    South0 = FlatY(a), SouthStep = FlatY(b)-FlatY(a),
                    North0 = FlatY(c), NorthStep = FlatY(d)-FlatY(c)
                };
            }
        }

        private static bool Valid(MapCornerSample corner)
        {
            return corner != null && !Double.IsNaN(corner.Elevation) && !Double.IsInfinity(corner.Elevation);
        }

        private static int FlatX(MapTerrainCell c) { return (c.Flags & 0x0a00) != 0 ? 1 : 0; }
        private static int FlatY(MapTerrainCell c) { return (c.Flags & 0x0500) != 0 ? 1 : 0; }

        private static double Centre(MapTerrainCell c)
        {
            return (c.SouthWest.Elevation + c.NorthWest.Elevation +
                c.SouthEast.Elevation + c.NorthEast.Elevation) * .25;
        }

        private static Curve Mid(MapTerrainCell left, MapTerrainCell right)
        {
            double a = Centre(left), d = Centre(right);
            double edge = (left.SouthEast.Elevation + left.NorthEast.Elevation) * .5;
            return new Curve(a, FlatX(left) == 1 ? a : edge, FlatX(right) == 1 ? d : edge, d);
        }

        internal MapTerrainCell CellAt(int x, int y, MapTerrainCell fallback)
        {
            return (uint)(x-x0) < (uint)width && (uint)(y-y0) < (uint)height ?
                cells[(y-y0)*width+x-x0] ?? fallback : fallback;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal double At(MapTerrainCell cell, double fx, double fy)
        {
            if (patches == null) return 0;
            int x = cell.X-x0, y = cell.Y-y0;
            if (fx >= .5) { x++; fx -= .5; } else fx += .5;
            if (fy >= .5) { y++; fy -= .5; } else fy += .5;
            return patches[y*(width+1)+x].At(fx,fy);
        }
    }
}
