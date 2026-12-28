using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Json = System.Collections.Generic.Dictionary<string, object>;
using A = ScrapLab.WorldMap.WorldAssetCatalog;

namespace ScrapLab.WorldMap
{
    // Only these named installed sets can be requested. The host never
    // accepts a material path, texture token or file name from a client.
    internal sealed class WorldVoxelMaterials
    {
        private const int Side = WorldVoxelTexture.Width;
        private readonly A catalog;
        private readonly Dictionary<string, Deck> sets = new Dictionary<string, Deck>();
        private readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
        private readonly LinkedList<Layer> recency = new LinkedList<Layer>();
        private readonly SemaphoreSlim decoding = new SemaphoreSlim(3);
        private readonly object sync = new object();

        private sealed class Deck
        {
            internal object Description;
            internal List<Layer> Layers = new List<Layer>();
        }

        private sealed class Layer
        {
            internal string Id, Color, Normal, Height;
            internal double[] Scale;
            internal double[][] Ramp, Properties;
            internal double Mid, MaterialMid;
            internal byte[] Pixels;
        }

        internal WorldVoxelMaterials(A assets) { catalog = assets; }

        internal static string Name(OfflineDestination world)
        {
            switch (world.WorldClass)
            {
                case "UndergroundWorldMiningHub": return "mininghub";
                case "UndergroundWorldTutorial": return "onboarding";
                case "UndergroundWorldStation1":
                case "UndergroundWorldStation2": return "controlstation";
                case "UndergroundWorldDrill1":
                case "UndergroundWorldFinalBossLobby": return "drill1";
                case "UndergroundWorldDrill2": return "drill2";
                case "UndergroundWorldScrapyard": return "scrapyard";
                default: return "outdoor";
            }
        }

        private Json Installed(string token, string extension)
        {
            string path = catalog.ResolveToken(token);
            if (String.IsNullOrEmpty(path) || !String.Equals(Path.GetExtension(path),
                extension, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid voxel surface.");
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 1024 * 1024)
                throw new InvalidDataException("Missing installed voxel definition.");
            var data = WorldMapUtilities.CreateSerializer().DeserializeObject(
                A.StripComments(File.ReadAllText(path))) as Json;
            if (data == null) throw new InvalidDataException("Invalid installed surface.");
            return data;
        }

        private static double Number(Json obj, string key, double fallback)
        {
            double num;
            return Double.TryParse(A.Text(obj, key), NumberStyles.Float, CultureInfo.InvariantCulture,
                out num) && !Double.IsNaN(num) && !Double.IsInfinity(num) ? num : fallback;
        }

        private int Add(Deck deck, string token)
        {
            Layer layer;
            if (!layers.TryGetValue(token, out layer))
            {
                var def = Installed(token, ".surface");
                var pack = A.Object(def, "valuePack");
                var height = A.Object(def, "parallaxOcclution");
                layer = new Layer {
                    Id = Path.GetFileNameWithoutExtension(token).Trim(),
                    Color = catalog.ResolveToken(pack.Count > 0 ? A.Text(pack, "valuePackMap") : A.Text(def, "diffuseMap")),
                    Normal = catalog.ResolveToken(A.Text(def, "normalMap")),
                    Height = catalog.ResolveToken(A.Text(height, "heightMap")),
                    Scale = A.Vector(A.Object(def, "uv"), "scale"),
                    Mid = Number(pack, "diffuseMidPoint", .5),
                    MaterialMid = Number(pack, "materialMidPoint", .5)
                };
                if (layer.Scale.Length != 2) throw new InvalidDataException("Invalid voxel texture scale.");
                if (pack.Count > 0)
                {
                    layer.Ramp = ((IEnumerable)pack["diffuse"]).Cast<IEnumerable>()
                        .Select(v => v.Cast<object>().Take(3).Select(c =>
                            Convert.ToDouble(c, CultureInfo.InvariantCulture)).ToArray()).ToArray();
                    layer.Properties = A.Objects(pack, "material").Select(m => new[] {
                        Number(m, "glow", 0), Number(m, "gloss", .2), Number(m, "reflect", .05)
                    }.Concat(A.Vector(m, "overlay")).ToArray()).ToArray();
                    if (layer.Ramp.Length < 2 || layer.Ramp.Length > 4 ||
                        layer.Ramp.Any(l => l.Length != 3) || layer.Properties.Length < 2 ||
                        layer.Properties.Length > 4)
                        throw new InvalidDataException("Unsupported voxel palette.");
                }
                layers.Add(token, layer);
            }
            int i = deck.Layers.IndexOf(layer);
            if (i >= 0) return i;
            if (deck.Layers.Count >= 32) throw new InvalidDataException("Too many voxel surfaces.");
            deck.Layers.Add(layer);
            return deck.Layers.Count - 1;
        }

        private double[] Rule(Deck deck, Json rule)
        {
            if (rule.Count == 0 || A.Boolean(rule, "disable", false) ||
                String.IsNullOrWhiteSpace(A.Text(rule, "surface"))) return new double[] { -1, 0, 0 };
            return new[] { (double)Add(deck, A.Text(rule, "surface")),
                Number(rule, "threshold", .5), Number(rule, "activation", .03) };
        }

        private Deck For(OfflineDestination world)
        {
            string name = Name(world);
            lock (sync)
            {
                Deck d;
                if (sets.TryGetValue(name, out d)) return d;
                var root = Installed("$SURVIVAL_DATA/Terrain/Materials/voxel_materialset_" +
                    name + ".voxelmaterialset", ".voxelmaterialset");
                var list = A.Objects(A.Object(root, "voxelMaterials"), "materials");
                if (list.Count != 8) throw new InvalidDataException("Unexpected voxel material count.");
                d = new Deck();
                var materials = new List<object>();
                foreach (var item in list)
                {
                    var s = A.Object(item, "surfaces");
                    var floor = A.Object(s, "floor");
                    var ceiling = A.Object(s, "ceiling");
                    materials.Add(new {
                        Name = A.Text(item, "name"), Hard = A.Boolean(item, "indestructible", false),
                        Side = Add(d, A.Text(s, "side")), Noise = Rule(d, A.Object(s, "noise")),
                        Floor = Rule(d, floor), Ceiling = Rule(d, ceiling),
                        FloorAlt = Rule(d, A.Object(floor, "alternative")),
                        CeilingAlt = Rule(d, A.Object(ceiling, "alternative")), Edge = Rule(d, A.Object(s, "edge"))
                    });
                }
                d.Description = new { Success = true, Name = name, Width = Side, Materials = materials,
                    Layers = d.Layers.Select(l => new { l.Id, l.Scale,
                        Tint = l.Ramp == null ? new [] { .48, .46, .44 } : l.Ramp[l.Ramp.Length / 2] }).ToArray()
                };
                sets.Add(name, d);
                return d;
            }
        }

        internal object Describe(OfflineDestination world) { return For(world).Description; }

        internal byte[] Get(OfflineDestination world, int index)
        {
            var deck = For(world);
            if (index < 0 || index >= deck.Layers.Count) throw new InvalidDataException("Invalid voxel texture index.");
            var layer = deck.Layers[index];
            lock (layer)
            {
                lock (sync)
                {
                    if (layer.Pixels != null)
                    {
                        recency.Remove(layer); recency.AddLast(layer);
                        return layer.Pixels;
                    }
                }
                byte[] packed;
                decoding.Wait();
                try { packed = Prepare(layer); }
                finally { decoding.Release(); }
                lock (sync)
                {
                    layer.Pixels = packed;
                    recency.AddLast(layer);
                    while (recency.Count > 24)
                    {
                        recency.First.Value.Pixels = null;
                        recency.RemoveFirst();
                    }
                }
                return packed;
            }
        }

        private static double[][] Lookup(double[][] stops, double mid)
        {
            var values = new double[256][];
            for (int i = 0; i < 256; i++)
            {
                double t = i / 255.0;
                mid = Math.Max(.001, Math.Min(.999, mid));
                double f = stops.Length == 3 ? (t < mid ? t / mid : 1 + (t - mid) / (1 - mid)) :
                    t * (stops.Length - 1);
                int k = Math.Min((int)f, stops.Length - 2);
                double a = f - k;
                values[i] = stops[k].Zip(stops[k + 1], (x, y) => x + a * (y - x)).ToArray();
            }
            return values;
        }

        private static byte Pack(double value)
        { return (byte)Math.Min(255, Math.Max(0, value * 255 + .5)); }

        private static byte[] Prepare(Layer layer)
        {
            var sums = new ulong[Side * Side];
            var color = WorldVoxelTexture.Read(layer.Color, sums);
            var normal = WorldVoxelTexture.Read(layer.Normal, sums);
            var height = WorldVoxelTexture.Read(layer.Height, sums);
            var tint = layer.Ramp == null ? null : Lookup(layer.Ramp, layer.Mid);
            var props = layer.Properties == null ? null : Lookup(layer.Properties, layer.MaterialMid);
            var data = new byte[Side * Side * 8];
            for (int i = 0; i < Side * Side; i++)
            {
                int p = i * 3, c = i * 4, n = c + Side * Side * 4;
                if (tint != null)
                {
                    double[] rgb = tint[color[p]], mat = props[color[p + 1]];
                    double overlay = mat.Length >= 7 ? mat[6] : 0;
                    for (int k = 0; k < 3; k++)
                        data[c + k] = Pack(overlay > 0 ? rgb[k] * (1 - overlay) + mat[3 + k] * overlay : rgb[k]);
                    data[c + 3] = Pack(mat[0]);
                    data[n + 3] = Pack(mat[1]);
                }
                else
                {
                    data[c] = color[p]; data[c + 1] = color[p + 1]; data[c + 2] = color[p + 2];
                    data[n + 3] = 48;
                }
                data[n] = normal[p]; data[n + 1] = normal[p + 1]; data[n + 2] = height[p];
            }
            return data;
        }
    }
}
