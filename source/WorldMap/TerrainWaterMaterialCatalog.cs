using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ScrapLab.WorldMap
{
    public sealed class MapTerrainWaterMaterial
    {
        public string Key { get; set; }
        public string Route { get; set; }
        public string Sha256 { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int BitsPerPixel { get; set; }
        public bool Required { get; set; }
        public bool Available { get; set; }
    }

    public sealed class MapTerrainWaterMaterialCatalog
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string Source { get; set; }
        public string MaterialSetHash { get; set; }
        public List<MapTerrainWaterMaterial> Textures { get; set; }
    }

    // The engine Water shader is compiled, but these are the installed inputs
    // referenced by Water.assetset and the game's underwater lighting setup.
    // Keep the route list exact so the local map server never becomes a
    // general installed-game file server.
    internal sealed class TerrainWaterMaterialCatalog
    {
        private sealed class Specification
        {
            internal string Key;
            internal string Route;
            internal string RelativePath;
            internal bool Required;
        }

        private static readonly Specification[] Specifications =
        {
            new Specification { Key = "color", Route = "water-material/water-color.tga", RelativePath = "Survival/Effects/Textures/Water/water_color_dif.tga", Required = true },
            new Specification { Key = "lowNormal", Route = "water-material/water-low-normal.tga", RelativePath = "Survival/Effects/Textures/Water/water_low_nor.tga", Required = true },
            new Specification { Key = "highNormal", Route = "water-material/water-high-normal.tga", RelativePath = "Survival/Effects/Textures/Water/water_high_nor.tga", Required = true },
            new Specification { Key = "caustics", Route = "water-material/water-caustics.tga", RelativePath = "Survival/Effects/Textures/Water/water_caustics_gra.tga", Required = true },
            new Specification { Key = "chemicalNormal", Route = "water-material/chemical-normal.tga", RelativePath = "Survival/Effects/Textures/Water/chemical_nor.tga", Required = false },
            new Specification { Key = "chemicalCaustics", Route = "water-material/chemical-caustics.tga", RelativePath = "Survival/Effects/Textures/Water/chemical_caustics_gra.tga", Required = false },
            new Specification { Key = "oilNormal", Route = "water-material/oil-normal.tga", RelativePath = "Survival/Effects/Textures/Water/oil_nor.tga", Required = false },
            new Specification { Key = "oilCaustics", Route = "water-material/oil-caustics.tga", RelativePath = "Survival/Effects/Textures/Water/oil_caustics_gra.tga", Required = false },
            new Specification { Key = "flow", Route = "water-material/underwater-flow.tga", RelativePath = "Survival/Lighting/Textures/flowmap_underwater.tga", Required = false },
            new Specification { Key = "underwaterColor", Route = "water-material/underwater-color.tga", RelativePath = "Survival/Lighting/Textures/underwater_colormap.tga", Required = false },
            new Specification { Key = "underwaterCaustics", Route = "water-material/underwater-caustics.tga", RelativePath = "Survival/Lighting/Textures/underwater_caustics_gra.tga", Required = false }
        };

        private readonly Dictionary<string, string> routes =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<MapTerrainWaterMaterial> textures =
            new List<MapTerrainWaterMaterial>();
        private string error = String.Empty;
        private string materialSetHash = String.Empty;

        internal TerrainWaterMaterialCatalog(string gameRoot)
        {
            List<string> signature = new List<string>();
            try
            {
                if (String.IsNullOrWhiteSpace(gameRoot) ||
                    !Directory.Exists(gameRoot))
                    throw new DirectoryNotFoundException(
                        "Scrap Mechanic was not found.");
                string root = Path.GetFullPath(gameRoot).TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
                foreach (Specification specification in Specifications)
                {
                    string path = Path.GetFullPath(Path.Combine(root,
                        specification.RelativePath.Replace('/',
                            Path.DirectorySeparatorChar)));
                    string prefix = root + Path.DirectorySeparatorChar;
                    if (!path.StartsWith(prefix,
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "A Water material path escaped the installed game.");
                    int width = 0, height = 0, bits = 0;
                    string hash = String.Empty;
                    bool available = File.Exists(path);
                    if (available)
                    {
                        try
                        {
                            if (new FileInfo(path).Length > 64L * 1024 * 1024)
                                throw new InvalidDataException("An installed Water texture exceeds the file limit.");
                            ReadTgaHeader(path, out width, out height, out bits);
                            hash = WorldMapUtilities.Sha256(File.ReadAllBytes(path));
                            routes.Add(specification.Route, path);
                        }
                        catch (Exception problem)
                        {
                            // Optional pond inputs must not disable lakes or other variants.
                            if (specification.Required || !(problem is InvalidDataException ||
                                problem is IOException || problem is UnauthorizedAccessException)) throw;
                            available = false;
                            width = height = bits = 0;
                        }
                    }
                    else if (specification.Required)
                    {
                        if (error.Length > 0) error += " ";
                        error += "Required installed Water texture is missing: " +
                            specification.RelativePath + ".";
                    }
                    textures.Add(new MapTerrainWaterMaterial
                    {
                        Key = specification.Key,
                        Route = available ? specification.Route : String.Empty,
                        Sha256 = hash,
                        Width = width,
                        Height = height,
                        BitsPerPixel = bits,
                        Required = specification.Required,
                        Available = available
                    });
                    signature.Add(specification.Key + ":" + hash + ":" +
                        width.ToString() + "x" + height.ToString() + ":" +
                        bits.ToString());
                }
                materialSetHash = WorldMapUtilities.Sha256(
                    Encoding.UTF8.GetBytes(String.Join("|", signature)));
            }
            catch (Exception exception)
            {
                error = exception.Message;
                routes.Clear();
                textures.Clear();
                foreach (Specification specification in Specifications)
                    textures.Add(new MapTerrainWaterMaterial
                    {
                        Key = specification.Key,
                        Route = String.Empty,
                        Sha256 = String.Empty,
                        Required = specification.Required,
                        Available = false
                    });
                materialSetHash = WorldMapUtilities.Sha256(
                    Encoding.UTF8.GetBytes("WATER-FALLBACK-V1"));
            }
        }

        internal IDictionary<string, string> TextureRoutes
        {
            get { return routes; }
        }

        internal MapTerrainWaterMaterialCatalog Describe()
        {
            bool success = textures.Where(value => value.Required)
                .All(value => value.Available);
            return new MapTerrainWaterMaterialCatalog
            {
                Success = success,
                Error = error,
                Source = success
                    ? "INSTALLED SCRAP MECHANIC WATER MATERIAL INPUTS"
                    : "NEUTRAL WATER FALLBACK",
                MaterialSetHash = materialSetHash,
                Textures = textures.Select(value =>
                    new MapTerrainWaterMaterial
                    {
                        Key = value.Key,
                        Route = value.Route,
                        Sha256 = value.Sha256,
                        Width = value.Width,
                        Height = value.Height,
                        BitsPerPixel = value.BitsPerPixel,
                        Required = value.Required,
                        Available = value.Available
                    }).ToList()
            };
        }

        private static void ReadTgaHeader(string path, out int width,
            out int height, out int bits)
        {
            byte[] header = new byte[18];
            using (FileStream stream = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Read(header, 0, header.Length) != header.Length)
                    throw new InvalidDataException(
                        "An installed Water TGA header is truncated.");
            }
            int imageType = header[2];
            width = header[12] | header[13] << 8;
            height = header[14] | header[15] << 8;
            bits = header[16];
            // Installed caustics can be palette-based RLE TGAs (type 9).
            // Match the bundled TGALoader's supported palette representation;
            // rejecting one valid input previously disabled the entire catalog.
            bool indexed = imageType == 1 || imageType == 9;
            int paletteLength = header[5] | header[6] << 8;
            bool supported = indexed
                ? bits == 8 && header[1] == 1 && header[7] == 24 &&
                    paletteLength > 0 && paletteLength <= 256 &&
                    header[3] == 0 && header[4] == 0
                : (imageType == 2 || imageType == 3 || imageType == 10 ||
                    imageType == 11) && header[1] == 0 &&
                    (bits == 8 || bits == 16 || bits == 24 || bits == 32);
            if (!supported || width <= 0 || height <= 0 ||
                width > 8192 || height > 8192)
                throw new InvalidDataException(
                    "An installed Water texture has an unsupported TGA header: " +
                    Path.GetFileName(path));
        }
    }
}
