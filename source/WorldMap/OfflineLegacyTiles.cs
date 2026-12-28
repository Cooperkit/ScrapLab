using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using RaidRescue;

namespace ScrapLab.WorldMap
{
    // Reproduce the literal registrations used by UpgradeCellData. No Lua is
    // evaluated. Every path from a registration is a lookup key into the TILE
    // headers already enumerated under the installed Survival terrain folder.
    internal sealed class OfflineLegacyTiles
    {
        private readonly Dictionary<int, string> tiles = new Dictionary<int, string>();
        internal readonly SortedDictionary<int, string> Used = new SortedDictionary<int, string>();
        private int inferred;
        private int missing;

        private static readonly Regex PoiType = Pattern(@"(?m)^\s*(POI_\w+)\s*=\s*(\d{1,6})\b");
        private static readonly Regex Register = Pattern(
            @"\bAddTile\s*\(\s*(\d{1,9})\s*,\s*""([^""\r\n]{1,512})""");
        private static readonly Regex Poi = Pattern(
            @"\baddPoiTile(?:Legacy|Retired)\s*\(\s*(POI_\w+)\s*,\s*(\d{1,2})\s*,\s*""([^""\r\n]{1,512})""");
        private static readonly Regex Explicit = Pattern(
            @"\bAddLegacyUpgrade\s*\(\s*(POI_\w+)\s*\*\s*100\s*\+\s*(\d{1,2})\s*,\s*sm\.uuid\.new\s*\(\s*""([0-9a-fA-F-]{36})""");

        private static Regex Pattern(string pattern)
        {
            return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
        }

        private static string Text(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 8 * 1024 * 1024)
                throw new InvalidDataException("The installed legacy terrain registry is unavailable.");
            return Regex.Replace(File.ReadAllText(path), @"--[^\r\n]*", String.Empty);
        }

        private static int Number(Match m, int group)
        {
            return Int32.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);
        }

        internal static OfflineLegacyTiles Load(CancellationToken token)
        {
            var index = new OfflineLegacyTiles();
            string game = GameInstallLocator.Find();
            if (String.IsNullOrWhiteSpace(game))
                throw new DirectoryNotFoundException("Scrap Mechanic is required to identify the saved legacy tiles.");
            var catalog = TerrainTileSurfaceDecoder.Index(game, token);
            string survival = Path.Combine(game, "Survival") + Path.DirectorySeparatorChar;
            string root = Path.Combine(survival, "Scripts", "terrain", "overworld");
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in catalog.Sources.Values)
            {
                if (!source.Path.StartsWith(survival, StringComparison.OrdinalIgnoreCase)) continue;
                string key = "$SURVIVAL_DATA/" + source.Path.Substring(survival.Length).Replace('\\', '/');
                names[key] = source.Uuid;
            }
            var codes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in PoiType.Matches(Text(Path.Combine(root, "poi_types.lua"))))
                codes[m.Groups[1].Value] = Number(m, 2);
            foreach (string path in Directory.EnumerateFiles(root, "*.lua"))
            {
                token.ThrowIfCancellationRequested();
                string file = Path.GetFileName(path);
                if (!file.StartsWith("type_", StringComparison.OrdinalIgnoreCase) &&
                    !file.Equals("biome_roads.lua", StringComparison.OrdinalIgnoreCase) &&
                    !file.Equals("roads_and_cliffs.lua", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (Match m in Register.Matches(Text(path)))
                {
                    string uuid;
                    if (names.TryGetValue(m.Groups[2].Value, out uuid)) index.tiles[Number(m, 1)] = uuid;
                }
            }
            string poi = Text(Path.Combine(root, "poi.lua"));
            foreach (Match m in Poi.Matches(poi))
            {
                int code;
                string uuid;
                if (codes.TryGetValue(m.Groups[1].Value, out code) && names.TryGetValue(m.Groups[3].Value, out uuid))
                    index.tiles[code * 100 + Number(m, 2)] = uuid;
            }
            foreach (Match m in Explicit.Matches(poi))
            {
                int code;
                string uuid = m.Groups[3].Value;
                if (codes.TryGetValue(m.Groups[1].Value, out code) && catalog.Sources.ContainsKey(uuid))
                    index.tiles[code * 100 + Number(m, 2)] = uuid;
            }
            // The old four-floor exterior remains installed under the three-
            // floor type's second index. The 4x4 layout and lift match the sole
            // retired four-floor tile. Prefer a direct mapping whenever present.
            int four;
            string retired;
            if (codes.TryGetValue("POI_WAREHOUSE4_LARGE", out four) && !index.tiles.ContainsKey(four * 100 + 1) &&
                names.TryGetValue("$SURVIVAL_DATA/Terrain/Tiles/poi/Warehouse_Exterior_4Floors_256_01.tile", out retired) &&
                catalog.Sources[retired].Width == 4 && catalog.Sources[retired].Height == 4)
            {
                index.inferred = four * 100 + 1;
                index.tiles[index.inferred] = retired;
            }
            if (index.tiles.Count == 0)
                throw new InvalidDataException("No supported legacy tile registrations were found.");
            return index;
        }

        internal string Resolve(int id)
        {
            string uuid;
            if (!tiles.TryGetValue(id, out uuid))
            {
                missing++;
                uuid = Guid.Empty.ToString("D");
            }
            Used[id] = uuid;
            return uuid;
        }

        internal void Report(List<string> warnings)
        {
            if (inferred != 0 && Used.ContainsKey(inferred))
                warnings.Add("The old four-floor warehouse exterior is inferred from the installed retired tile.");
            if (missing != 0)
                warnings.Add(missing + " legacy terrain cells lack a supported tile mapping.");
        }
    }
}
