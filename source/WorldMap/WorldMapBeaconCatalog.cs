using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

namespace ScrapLab.WorldMap
{
    // Read the same icon rectangles and palette as Beacon.lua/LogBook.lua.
    // Installed art stays local; only this explicitly registered sheet is served.
    internal sealed class WorldMapBeaconCatalog
    {
        internal readonly Dictionary<string, string> IconRoutes = new Dictionary<string, string>();
        internal readonly Dictionary<int, int[]> Frames = new Dictionary<int, int[]>();
        internal readonly List<string> Colors = new List<string>();
        internal string IconRoute = "";
        internal static string PalettePath(string root)
        { return Path.Combine(root, "Survival", "Scripts", "game", "managers", "BeaconManager.lua"); }
        internal static string ArtDirectory(string root)
        { return Path.Combine(root, "Data", "Gui", "Resolutions", "1920x1080", "Beacon"); }
        internal static string Stamp(string root)
        {
            if (String.IsNullOrEmpty(root)) return "unavailable";
            var stamps = new List<string>();
            foreach (string path in new[] { PalettePath(root), Path.Combine(ArtDirectory(root), "BeaconIconMap.xml"), Path.Combine(ArtDirectory(root), "BeaconIcons@1080.png") })
                stamps.Add(File.Exists(path) ? WorldMapUtilities.Sha256File(path) : "missing");
            return String.Join("|", stamps);
        }
        internal static WorldMapBeaconCatalog Build(string root)
        {
            var result = new WorldMapBeaconCatalog();
            if (String.IsNullOrEmpty(root)) return result;
            try
            {
                string text = Regex.Replace(File.ReadAllText(PalettePath(root)), @"--[^\r\n]*", "");
                var palette = Regex.Match(text, @"BEACON_COLORS\s*=\s*\{([^}]+)\}");
                const string expression = "sm\\.color\\.new\\(\\s*\"([0-9a-fA-F]{6})\"\\s*\\)";
                foreach (Match color in Regex.Matches(palette.Groups[1].Value, expression))
                    result.Colors.Add("#" + color.Groups[1].Value.ToUpperInvariant());
                // Skipping one unknown entry would shift every following saved
                // color index. Reject an unsupported palette instead.
                if (result.Colors.Count > 64 || Regex.Replace(Regex.Replace(palette.Groups[1].Value, expression, ""), @"[\s,]", "").Length > 0)
                    result.Colors.Clear();
            }
            catch { /* Missing or changed palette is explicitly unresolved. */ }
            try
            {
                string directory = ArtDirectory(root), path = Path.Combine(directory, "BeaconIcons@1080.png");
                var xml = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(Path.Combine(directory, "BeaconIconMap.xml"),
                    new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 131072 })) xml.Load(reader);
                var group = xml.SelectSingleNode("/MyGUI/Resource[@name='BeaconIconMap']/Group[@name='BeaconIconMap']");
                if (group == null || group.Attributes["texture"].Value != "BeaconIcons@1080.png" || !File.Exists(path)) return result;
                int[] size = Pair(group.Attributes["size"].Value);
                if (size == null || size[0] < 1 || size[1] < 1 || size[0] > 512 || size[1] > 512) return result;
                using (var bitmap = System.Drawing.Image.FromFile(path))
                foreach (XmlNode index in group.SelectNodes("Index"))
                {
                    int id; var frame = index.SelectSingleNode("Frame");
                    if (!Int32.TryParse(index.Attributes["name"].Value, out id) || id < 0 || id > 255 || frame == null) continue;
                    int[] point = Pair(frame.Attributes["point"].Value);
                    if (point == null || point[0] < 0 || point[1] < 0 || point[0] + size[0] > bitmap.Width || point[1] + size[1] > bitmap.Height) continue;
                    result.Frames[id] = new[] { point[0], point[1], size[0], size[1] };
                }
                if (result.Frames.Count > 0)
                {
                    result.IconRoute = "beacon-icon/" + WorldMapUtilities.Sha256File(path).Substring(0, 16) + ".png";
                    result.IconRoutes[result.IconRoute] = path;
                }
            }
            catch { result.Frames.Clear(); result.IconRoutes.Clear(); result.IconRoute = ""; }
            return result;
        }
        private static int[] Pair(string text)
        {
            var values = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); int x, y;
            return values.Length == 2 && Int32.TryParse(values[0], out x) && Int32.TryParse(values[1], out y) ? new[] { x, y } : null;
        }
        internal MapBeaconPresentation Describe(object icon, object color)
        {
            int i = Index(icon), c = Index(color); int[] frame;
            Frames.TryGetValue(i, out frame);
            return new MapBeaconPresentation { IconIndex = i, ColorIndex = c,
                Color = c > 0 && c <= Colors.Count ? Colors[c - 1] : "",
                IconAvailable = frame != null, IconX = frame == null ? 0 : frame[0], IconY = frame == null ? 0 : frame[1],
                IconWidth = frame == null ? 0 : frame[2], IconHeight = frame == null ? 0 : frame[3] };
        }
        private static int Index(object value)
        {
            // Do not round corrupt saved values or silently substitute icon zero.
            double n; return value != null && Double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out n) && n >= 0 && n <= 255 && n == Math.Floor(n) ? (int)n : -1;
        }
    }
}
