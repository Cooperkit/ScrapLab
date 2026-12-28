using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ScrapLab.WorldMap
{
    // Permanent effect projectors have no independent animation. Expand them
    // once beside their owner so the regular decal system can clip and refresh
    // them on the actual receiving meshes without another render pass.
    internal sealed class OfflineEffectDecals
    {
        private readonly Dictionary<string, List<Dictionary<string, object>>> byEffect =
            new Dictionary<string, List<Dictionary<string, object>>>(StringComparer.Ordinal);

        internal OfflineEffectDecals(string root)
        {
            foreach (var family in new[] { "Data", "Survival" })
                foreach (var file in WorldMapEffectCatalog.EffectFiles(root, family))
                {
                    if (new FileInfo(file).Length > 8 * 1024 * 1024 ||
                        File.ReadAllText(file).IndexOf("\"decal\"", StringComparison.Ordinal) < 0) continue;
                    Dictionary<string, object> set;
                    try { set = WorldMapEffectCatalog.Read(file); }
                    catch (ArgumentException) { continue; }
                    foreach (var pair in set)
                    {
                        var fx = pair.Value as Dictionary<string, object>;
                        if (fx == null || fx.ContainsKey("parameterCurves")) continue;
                        var layers = WorldAssetCatalog.Objects(fx, "effectList").Where(StaticChild).Take(64).ToList();
                        if (layers.Count > 0) byEffect[pair.Key] = layers;
                    }
                }
        }

        internal static bool StaticChild(Dictionary<string, object> value)
        {
            if (WorldAssetCatalog.Text(value, "type") != "decal" || value.ContainsKey("tracknodes") ||
                value.ContainsKey("parameters") || WorldMapEffectCatalog.Number(value, "delay", 0) != 0) return false;
            var ids = WorldAssetCatalog.Strings(value, "decal");
            Guid id;
            return ids.Count == 1 && Guid.TryParse(ids[0], out id) && id != Guid.Empty;
        }

        internal List<Dictionary<string, object>> Children(string name)
        {
            List<Dictionary<string, object>> result;
            return byEffect.TryGetValue(name, out result) ? result : null;
        }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private static MapVector3 DecalVector(Dictionary<string, object> source, string key, double fallback)
        {
            var values = WorldAssetCatalog.Vector(source, key);
            return values.Length != 3 ? new MapVector3 { X = fallback, Y = fallback, Z = fallback } :
                new MapVector3 { X = values[0], Y = values[1], Z = values[2] };
        }

        private static MapQuaternion DecalRotation(MapVector3 degrees)
        {
            // The installed decal offsets use XYZ Euler rotations in degrees.
            return Euler(degrees.X, degrees.Y, degrees.Z);
        }

        private static string DecalTint(double[] color)
        {
            string result = "#";
            for (int i = 0; i < 4; i++)
            {
                double v = color.Length > i ? Math.Max(0, Math.Min(1, color[i])) : 1;
                // The shared decal vertex format accepts an sRGB swatch and linear opacity.
                if (i < 3) v = v <= .0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - .055;
                result += ((int)Math.Round(255 * v)).ToString("x2", CultureInfo.InvariantCulture);
            }
            return result;
        }

        private static void AddEffectDecals(WorldAssetCatalog catalog, MapWorldAssetScene scene,
            MapWorldAssetTemplateCell cell, MapEffectNode node, ISet<string> used)
        {
            if (node.Fire || node.Inactive || node.AutoPlay == false || node.TimeOfDay != null ||
                String.IsNullOrEmpty(node.Effect)) return;
            var children = catalog.EffectDecals.Value.Children(node.Effect);
            if (children == null) return;
            var owner = node.Local;
            var host = new Transform { Position = owner.Position, Rotation = owner.Rotation, Scale = owner.Scale };
            int index = 0;
            foreach (var child in children)
            {
                index++;
                var uuid = NormalizeUuid(WorldAssetCatalog.Strings(child, "decal")[0]);
                var definition = catalog.Find(uuid);
                if (definition == null || definition.SourceKind != "DECAL" || !definition.Visible) continue;
                var t = host.Combine(new Transform {
                    Position = DecalVector(child, "offset", 0), Scale = DecalVector(child, "offsetScale", 1),
                    Rotation = DecalRotation(DecalVector(child, "rotation", 0))
                });
                if (!Finite(t.Position) || !Finite(t.Scale)) continue;
                cell.Placements.Add(new MapWorldAssetTemplatePlacement {
                    SourceId = owner.SourceId + ":projector:" + index.ToString(CultureInfo.InvariantCulture),
                    Conditions = owner.Conditions, Uuid = uuid, DefinitionId = definition.DefinitionId,
                    SourceKind = "DECAL", Name = definition.Name, ContextName = node.Effect, Family = definition.Family,
                    Source = "Installed effect", Position = t.Position, Rotation = t.Rotation, Scale = t.Scale,
                    ElevationAnchor = owner.ElevationAnchor ?? owner.Position, VisualOffset = new MapVector3(),
                    Color = DecalTint(WorldAssetCatalog.Vector(child, "color")), DecalLayer = ReadDecalLayer(child)
                });
                used.Add(uuid);
                scene.TemplatePlacementCount++;
            }
        }
    }
}
