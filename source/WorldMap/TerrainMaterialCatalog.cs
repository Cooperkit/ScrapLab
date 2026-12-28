using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScrapLab.WorldMap
{
    public sealed class MapTerrainMaterialLayer
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string DiffuseRoute { get; set; }
        public string DiffuseHash { get; set; }
        public string NormalRoute { get; set; }
        public string NormalHash { get; set; }
        public string AsgRoute { get; set; }
        public string AsgHash { get; set; }
        public bool Available { get; set; }
        public bool BaseLayer { get; set; }
        public int AverageColor { get; set; }
        public string PaletteSource { get; set; }
    }

    public sealed class MapTerrainMaterialCatalog
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string MaterialSetHash { get; set; }
        public int LayerCount { get; set; }
        public string PaletteSource { get; set; }
        public List<MapTerrainMaterialLayer> Layers { get; set; }
    }

    internal sealed class TerrainMaterialCatalog
    {
        private readonly Dictionary<string, string> routes =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<MapTerrainMaterialLayer> layers =
            new List<MapTerrainMaterialLayer>();
        private string error;
        private string materialSetHash;
        private string paletteSource = "INSTALLED GAME TEXTURE AVERAGES";

        // Installed-game-derived fallback averages. They keep the offline map
        // readable if a future TGA encoding cannot be decoded, while the
        // catalog reports the reduced fidelity instead of failing silently.
        private static readonly int[] FallbackColors =
        {
            0x727b6c, 0xd29544, 0x6f796c, 0x6f5b33, 0x696711,
            0x5f675f, 0xc08425, 0x757e00, 0x628600
        };

        internal TerrainMaterialCatalog(string gameRoot)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(gameRoot) || !Directory.Exists(gameRoot))
                    throw new DirectoryNotFoundException("Scrap Mechanic was not found.");
                string materialSet = Path.Combine(gameRoot, "Data", "Terrain",
                    "Materials", "gnd_standard_materialset.json");
                if (!File.Exists(materialSet))
                    throw new FileNotFoundException(
                        "Scrap Mechanic's standard ground material set is missing.", materialSet);
                MaterialSetRoot root = WorldMapUtilities.CreateSerializer()
                    .Deserialize<MaterialSetRoot>(File.ReadAllText(materialSet));
                if (root == null || root.groundMaterials == null ||
                    root.groundMaterials.textures == null ||
                    root.groundMaterials.textures.Count < 9)
                    throw new InvalidDataException(
                        "Scrap Mechanic's ground material set has an unsupported layout.");
                materialSetHash = WorldMapUtilities.Sha256(File.ReadAllBytes(materialSet));
                for (int index = 0; index < 9; index++)
                {
                    MaterialTexture source = root.groundMaterials.textures[index];
                    string path = ResolveAsset(gameRoot, source == null ? null : source.diffuse);
                    string normalPath = ResolveAsset(gameRoot, source == null ? null : source.normalMap);
                    string asgPath = ResolveAsset(gameRoot, source == null ? null : source.asgMap);
                    bool available = !String.IsNullOrEmpty(path) && File.Exists(path);
                    string route = "terrain-material/" + index.ToString() + "-dif.tga";
                    bool normalAvailable = !String.IsNullOrEmpty(normalPath) && File.Exists(normalPath);
                    bool asgAvailable = !String.IsNullOrEmpty(asgPath) && File.Exists(asgPath);
                    string normalRoute = "terrain-material/" + index.ToString() + "-nor.tga";
                    string asgRoute = "terrain-material/" + index.ToString() + "-asg.tga";
                    if (available) routes.Add(route, path);
                    if (normalAvailable) routes.Add(normalRoute, normalPath);
                    if (asgAvailable) routes.Add(asgRoute, asgPath);
                    int average = FallbackColors[index];
                    string sourceLabel = "DOCUMENTED GAME-TEXTURE FALLBACK";
                    if (available)
                    {
                        try
                        {
                            average = ReadTgaAverage(path);
                            sourceLabel = "INSTALLED GAME TEXTURE";
                        }
                        catch (Exception textureError)
                        {
                            paletteSource = "MIXED INSTALLED + DOCUMENTED FALLBACK";
                            if (String.IsNullOrEmpty(error))
                                error = "Ground texture " + index.ToString() +
                                    " used its safe palette fallback: " +
                                    textureError.Message;
                        }
                    }
                    else paletteSource =
                        "MIXED INSTALLED + DOCUMENTED FALLBACK";
                    layers.Add(new MapTerrainMaterialLayer
                    {
                        Index = index,
                        Name = source == null || String.IsNullOrWhiteSpace(source.name)
                            ? "GROUND " + index.ToString() : source.name,
                        DiffuseRoute = available ? route : String.Empty,
                        DiffuseHash = available
                            ? WorldMapUtilities.Sha256(File.ReadAllBytes(path)) : String.Empty,
                        NormalRoute = normalAvailable ? normalRoute : String.Empty,
                        NormalHash = normalAvailable
                            ? WorldMapUtilities.Sha256(File.ReadAllBytes(normalPath)) : String.Empty,
                        AsgRoute = asgAvailable ? asgRoute : String.Empty,
                        AsgHash = asgAvailable
                            ? WorldMapUtilities.Sha256(File.ReadAllBytes(asgPath)) : String.Empty,
                        Available = available,
                        BaseLayer = index == 8,
                        AverageColor = average,
                        PaletteSource = sourceLabel
                    });
                }
                string paletteSignature = String.Join("|", layers.Select(layer =>
                    layer.Index.ToString() + ":" + layer.DiffuseHash + ":" +
                    layer.AverageColor.ToString("x6")));
                materialSetHash = WorldMapUtilities.Sha256(
                    System.Text.Encoding.UTF8.GetBytes(materialSetHash + "|" +
                    paletteSignature));
            }
            catch (Exception ex)
            {
                error = ex.Message;
                routes.Clear();
                layers.Clear();
                for (int index = 0; index < FallbackColors.Length; index++)
                    layers.Add(new MapTerrainMaterialLayer
                    {
                        Index = index,
                        Name = "GROUND " + index.ToString(),
                        DiffuseRoute = String.Empty,
                        DiffuseHash = String.Empty,
                        NormalRoute = String.Empty,
                        NormalHash = String.Empty,
                        AsgRoute = String.Empty,
                        AsgHash = String.Empty,
                        Available = false,
                        BaseLayer = index == 8,
                        AverageColor = FallbackColors[index],
                        PaletteSource = "DOCUMENTED GAME-TEXTURE FALLBACK"
                    });
                paletteSource = "DOCUMENTED GAME-TEXTURE FALLBACK";
                materialSetHash = WorldMapUtilities.Sha256(
                    System.Text.Encoding.UTF8.GetBytes(String.Join("|",
                    FallbackColors.Select(value => value.ToString("x6")))));
            }
        }

        internal string BasemapFingerprint
        {
            get { return materialSetHash ?? String.Empty; }
        }

        internal int[] AverageColors
        {
            get { return layers.OrderBy(layer => layer.Index)
                .Select(layer => layer.AverageColor).ToArray(); }
        }

        internal string PaletteSource
        {
            get { return paletteSource; }
        }

        internal IDictionary<string, string> TextureRoutes
        {
            get { return routes; }
        }

        internal MapTerrainMaterialCatalog Describe()
        {
            return new MapTerrainMaterialCatalog
            {
                Success = layers.Count == 9,
                Error = error ?? String.Empty,
                MaterialSetHash = materialSetHash ?? String.Empty,
                LayerCount = layers.Count,
                PaletteSource = paletteSource,
                Layers = layers.Select(layer => new MapTerrainMaterialLayer
                {
                    Index = layer.Index,
                    Name = layer.Name,
                    DiffuseRoute = layer.DiffuseRoute,
                    DiffuseHash = layer.DiffuseHash,
                    NormalRoute = layer.NormalRoute,
                    NormalHash = layer.NormalHash,
                    AsgRoute = layer.AsgRoute,
                    AsgHash = layer.AsgHash,
                    Available = layer.Available,
                    BaseLayer = layer.BaseLayer,
                    AverageColor = layer.AverageColor,
                    PaletteSource = layer.PaletteSource
                }).ToList()
            };
        }

        private static int ReadTgaAverage(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length < 18 || bytes[1] != 0 ||
                (bytes[2] != 2 && bytes[2] != 10))
                throw new InvalidDataException("unsupported TGA header");
            int width = bytes[12] | bytes[13] << 8;
            int height = bytes[14] | bytes[15] << 8;
            int bytesPerPixel = bytes[16] / 8;
            if (width < 1 || height < 1 || (bytesPerPixel != 3 && bytesPerPixel != 4))
                throw new InvalidDataException("unsupported TGA dimensions or depth");
            int cursor = 18 + bytes[0];
            long red = 0, green = 0, blue = 0;
            int pixels = checked(width * height);
            int decoded = 0;
            while (decoded < pixels)
            {
                int count = 1;
                bool repeated = false;
                if (bytes[2] == 10)
                {
                    if (cursor >= bytes.Length)
                        throw new EndOfStreamException("truncated TGA packet");
                    int header = bytes[cursor++];
                    repeated = (header & 0x80) != 0;
                    count = (header & 0x7f) + 1;
                }
                if (decoded + count > pixels)
                    throw new InvalidDataException("TGA packet exceeds its image");
                if (repeated)
                {
                    RequirePixel(bytes, cursor, bytesPerPixel);
                    blue += (long)bytes[cursor] * count;
                    green += (long)bytes[cursor + 1] * count;
                    red += (long)bytes[cursor + 2] * count;
                    cursor += bytesPerPixel;
                }
                else
                {
                    for (int index = 0; index < count; index++)
                    {
                        RequirePixel(bytes, cursor, bytesPerPixel);
                        blue += bytes[cursor];
                        green += bytes[cursor + 1];
                        red += bytes[cursor + 2];
                        cursor += bytesPerPixel;
                    }
                }
                decoded += count;
            }
            return ((int)(red / pixels) << 16) |
                ((int)(green / pixels) << 8) | (int)(blue / pixels);
        }

        private static void RequirePixel(byte[] bytes, int offset, int length)
        {
            if (offset < 0 || offset + length > bytes.Length)
                throw new EndOfStreamException("truncated TGA pixel data");
        }

        private static string ResolveAsset(string gameRoot, string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return String.Empty;
            const string game = "$GAME_DATA/";
            const string survival = "$SURVIVAL_DATA/";
            string relative;
            string root;
            if (value.StartsWith(game, StringComparison.OrdinalIgnoreCase))
            {
                root = Path.Combine(gameRoot, "Data");
                relative = value.Substring(game.Length);
            }
            else if (value.StartsWith(survival, StringComparison.OrdinalIgnoreCase))
            {
                root = Path.Combine(gameRoot, "Survival");
                relative = value.Substring(survival.Length);
            }
            else return String.Empty;
            string full = Path.GetFullPath(Path.Combine(root,
                relative.Replace('/', Path.DirectorySeparatorChar)));
            string expected = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            return full.StartsWith(expected, StringComparison.OrdinalIgnoreCase)
                ? full : String.Empty;
        }

        private sealed class MaterialSetRoot
        {
            public MaterialSetContents groundMaterials { get; set; }
        }

        private sealed class MaterialSetContents
        {
            public List<MaterialTexture> textures { get; set; }
        }

        private sealed class MaterialTexture
        {
            public string name { get; set; }
            public string diffuse { get; set; }
            public string normalMap { get; set; }
            public string asgMap { get; set; }
        }
    }
}
