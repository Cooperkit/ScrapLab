using System;
using System.Collections.Generic;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldVoxelField
    {
        // Quads in game XYZ. A surface edit may be visible at world scale,
        // where the ordinary scenery and water pages are not resident.
        internal double[][] Water;
        internal HashSet<int> SurfaceColumns()
        {
            var columns = new HashSet<int>();
            foreach (long k in chunks.Keys)
            {
                int x = X(k), y = Y(k);
                // Dual vertices can be emitted by the neighbouring chunk.
                for (int i = (x - 1) >> 2; i <= (x + 1) >> 2; i++)
                    for (int j = (y - 1) >> 2; j <= (y + 1) >> 2; j++)
                        columns.Add(OfflineWorldLayout.Key(i, j));
            }
            return columns;
        }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        internal static void BindVoxelWater(WorldMapScanData owner, CancellationToken token)
        {
            var field = owner.Voxels;
            if (field == null || field.World != 1 || field.Count == 0) return;
            var areas = field.SurfaceColumns();
            var water = new List<double[]>();
            var scene = owner.AssetScene;
            var resolve = DiscoveryResolver(owner.Snapshot);
            foreach (var cell in owner.Snapshot.TerrainCells)
            {
                token.ThrowIfCancellationRequested();
                MapWorldAssetTemplateCell template;
                if (!scene.Templates.TryGetValue(scene.TemplateKey(cell), out template) ||
                    template.Placements == null) continue;
                foreach (var source in template.Placements)
                {
                    if (source.SourceKind != "LIQUID") continue;
                    var def = owner.AssetCatalog.Find(source.Uuid);
                    if (def == null || (def.LiquidKind != "WATER" && def.LiquidKind != "SEWER WATER")) continue;
                    var p = resolve(cell, source);
                    var axis = Rotate(p.Rotation ?? IdentityRotation(), new MapVector3 { X = 1 });
                    double length = Math.Sqrt(axis.X * axis.X + axis.Y * axis.Y);
                    double x = p.Position.X, y = p.Position.Y;
                    double nx = length < .0001 ? 1 : axis.X / length;
                    double ny = length < .0001 ? 0 : axis.Y / length;
                    double w = SafeLiquidScale(p.Scale == null ? 1 : p.Scale.X) * .5;
                    double h = SafeLiquidScale(p.Scale == null ? 1 : p.Scale.Z) * .5;
                    double rx = Math.Abs(nx) * w + Math.Abs(ny) * h;
                    double ry = Math.Abs(ny) * w + Math.Abs(nx) * h;
                    bool near = false;
                    for (int i = (int)Math.Floor((x - rx) / 64); i <= (int)Math.Floor((x + rx) / 64) && !near; i++)
                        for (int j = (int)Math.Floor((y - ry) / 64); j <= (int)Math.Floor((y + ry) / 64); j++)
                            if (areas.Contains(OfflineWorldLayout.Key(i,j))) { near = true; break; }
                    if (!near) continue;
                    // Same offset as the baked-water surface. Local X/Z are
                    // its planar dimensions, and local Y is the thickness.
                    double level = p.Position.Z + (p.VisualOffset == null ? 0 : p.VisualOffset.Z) + .012;
                    if (water.Count >= 32768) { field.Unsupported++; return; }
                    water.Add(new[] { x, y, level, nx, ny, w, h });
                }
            }
            if (water.Count > 0) field.Water = water.ToArray();
        }
    }
}
