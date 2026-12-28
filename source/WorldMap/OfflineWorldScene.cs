using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    internal static partial class WorldAssetSceneBuilder
    {
        // Interior tiles can overlap vertically. A warehouse may also place props
        // hundreds of metres from its one tile origin. Compose them once and bin
        // by actual world position so paging, selection, search and effects agree.
        internal static MapWorldAssetScene BuildInterior(string root, WorldAssetCatalog assets,
            CompiledTerrainTileCatalog catalog, OfflineWorldLayout layout, string key, CancellationToken token,
            OfflineTileState storage = null, int parallelism = 4)
        {
            var requested = layout.Sections.Select(s => new MapTerrainCell { TileUuid = s.Uuid });
            var scene = Build(root, assets, catalog, requested, null, token, null, verifiedScene: key,
                savedShapesOnly: true, parallelism: parallelism);
            var source = scene.Templates;
            scene.Templates = new Dictionary<string, MapWorldAssetTemplateCell>(StringComparer.Ordinal);
            scene.TemplatePlacementCount = 0;
            int index = 0;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in layout.Sections)
            {
                token.ThrowIfCancellationRequested();
                index++;
                MapWorldAssetTemplateCell template;
                if (!source.TryGetValue(TemplateKey(part.Uuid, part.OffsetX, part.OffsetY), out template)) continue;
                string address = OfflineTileState.Key(layout.World, part);
                var flags = storage == null ? null : storage.At(address);
                var rotation = RotationZ(part.Rotation * Math.PI * .5);
                foreach (var item in template.Placements)
                {
                    if (IsAuthoredBlueprint(item.SourceKind) || !OfflineTileState.Visible(item.Conditions, flags)) continue;
                    MapWorldAssetTemplatePlacement transformed;
                    var cell = ProjectInterior(layout, part, index, rotation, scene, item, out transformed);
                    if (cell == null) continue;
                    if (transformed.Motion != null) transformed.MotionOwner = address;
                    cell.Placements.Add(transformed);
                    if (!String.IsNullOrEmpty(item.Uuid)) used.Add(item.Uuid);
                }
                if (template.Rooms != null)
                    foreach (var room in template.Rooms)
                        if (OfflineTileState.Visible(room.Conditions, flags))
                            ProjectRoom(scene, part, rotation, room);
                if (template.Effects == null) continue;
                foreach (var item in template.Effects)
                {
                    if (!OfflineTileState.Visible(item.Local.Conditions, flags)) continue;
                    MapWorldAssetTemplatePlacement transformed;
                    var cell = ProjectInterior(layout, part, index, rotation, scene, item.Local, out transformed);
                    if (cell == null) continue;
                    var node = item.Copy();
                    node.Local = transformed;
                    if (cell.Effects == null) cell.Effects = new List<MapEffectNode>();
                    cell.Effects.Add(node);
                }
            }
            scene.UsedUuids = used.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList();
            BindMotion(scene, layout.Cells.Values.ToList(), null, storage, layout, token);
            scene.TemplateCount = scene.Templates.Count;
            return scene;
        }

        private static MapWorldAssetTemplateCell ProjectInterior(OfflineWorldLayout layout,
            OfflineTileSection part, int index, MapQuaternion rotation, MapWorldAssetScene scene,
            MapWorldAssetTemplatePlacement item, out MapWorldAssetTemplatePlacement result)
        {
            result = null;
            double x, y;
            part.Rotate(item.Position.X, item.Position.Y, 16, 0, out x, out y);
            if (part.Pocket && (x < 0 || x >= 64 || y < 0 || y >= 64)) return null;
            int dx = WorldMapCoordinates.WorldToCell(x), dy = WorldMapCoordinates.WorldToCell(y);
            var cell = layout.EnsureCell(part.X + dx, part.Y + dy);
            MapWorldAssetTemplateCell target;
            if (!scene.Templates.TryGetValue(cell.ProjectedKey, out target))
            {
                target = new MapWorldAssetTemplateCell
                {
                    Key = cell.ProjectedKey, TileUuid = part.Uuid,
                    OffsetX = cell.OffsetX, OffsetY = cell.OffsetY,
                    Placements = new List<MapWorldAssetTemplatePlacement>(),
                    ClutterCounts = new Dictionary<string, int>()
                };
                scene.Templates.Add(cell.ProjectedKey, target);
            }
            if (++scene.TemplatePlacementCount > MaximumTemplatePlacements)
                throw new InvalidDataException("This interior exceeds the installed asset placement budget.");
            result = item.Copy();
            result.Position = new MapVector3 { X = x - dx * 64, Y = y - dy * 64, Z = item.Position.Z + part.ToZ * 16 };
            result.Rotation = Multiply(rotation, item.Rotation);
            result.ElevationAnchor = null;
            result.SourceId = "w" + layout.World.Id + ":" + index + ":" + item.SourceId;
            return target;
        }
    }

    internal sealed class OfflineWorldSources
    {
        internal string GameRoot;
        internal OfflineWorldRegistry Registry;
        internal WorldMapUnitCatalog Units;
        internal CompiledTerrainTileCatalog Catalog;
        internal WorldAssetCatalog Assets;
        // Scene reconstruction is serialized per offline session.
        internal readonly Dictionary<string, OfflineModelBounds> Extents =
            new Dictionary<string, OfflineModelBounds>(StringComparer.OrdinalIgnoreCase);
        internal AnalysisResult Activity;
        internal int LitMiningHubZone = -1;
        internal readonly CreationCleaner.MapReader Physical = new CreationCleaner.MapReader();

        internal static OfflineWorldSources Read(string path, OfflineWorldRegistry registry,
            WorldAssetCatalog assets, CancellationToken token, CompiledTerrainTileCatalog existing = null)
        {
            string game = GameInstallLocator.Find();
            var result = new OfflineWorldSources
            {
                GameRoot = game, Registry = registry, Assets = assets,
                Units = WorldMapUnitCatalog.Build(game),
                Catalog = TerrainTileSurfaceDecoder.InteriorCatalog(game,
                    existing ?? TerrainTileSurfaceDecoder.Index(game, token), token)
            };
            token.ThrowIfCancellationRequested();
            if (registry.Worlds.Values.Any(w => w.WorldClass == "UndergroundWorldMiningHub"))
                using (var db = SqliteDatabase.OpenReadOnly(path))
                    result.LitMiningHubZone = OfflineEnvironment.MiningHubPower(db);
            result.Activity = registry.Legacy ? OfflineLegacyStorage.Drops(path, true, token) :
                RaidService.ReadInteriorDrops(path);
            if (!result.Activity.Success) throw new InvalidDataException(result.Activity.Error);
            return result;
        }
    }
}
