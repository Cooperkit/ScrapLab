using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ScrapLab.WorldMap
{
    public sealed class MapSurfaceFlow
    {
        public string Kind { get; set; }
        public double[] Scroll { get; set; }
        public double Speed { get; set; }
        public string Map { get; set; }
        public string Mask { get; set; }
        public double[] Base { get; set; }
        public double[] Highlight { get; set; }
        public double Glow { get; set; }
        public double[] Translucent { get; set; }
        public double[] Parallax { get; set; }
    }

    public sealed class MapWorldAssetSubmeshDefinition
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string Material { get; set; }
        public string DiffuseRoute { get; set; }
        public string AsgRoute { get; set; }
        public string NormalRoute { get; set; }
        public int DiffuseUvChannel { get; set; }
        public int AsgUvChannel { get; set; }
        public int NormalUvChannel { get; set; }
        public int DetailNormalUvChannel { get; set; }
        public MapSurfaceFlow Flow { get; set; }
        public string DetailNormalRoute { get; set; }
        public bool TrimMaterial { get; set; }
        public bool VertexOcclusion { get; set; }
        public bool SurfaceLighting { get; set; }
        public bool FoliageLighting { get; set; }
        public string ColorChannel { get; set; }
        public string MetalProfile { get; set; }
        public bool AlphaCutout { get; set; }
        public string RenderMode { get; set; }
        public string VisualRole { get; set; }
        public List<double> TextureTiling { get; set; }
        public bool Hidden { get; set; }
    }

    public sealed class MapWorldAssetDefinition
    {
        public MapWorldAssetDefinition HighDetail { get; set; }
        public string DefinitionId { get; set; }
        public string Uuid { get; set; }
        public string Name { get; set; }
        public string Family { get; set; }
        public string SourceKind { get; set; }
        public string Source { get; set; }
        public string ModelRoute { get; set; }
        public string PoseModelRoute { get; set; }
        public string ModelFormat { get; set; }
        public string DiffuseRoute { get; set; }
        public string AsgRoute { get; set; }
        public string NormalRoute { get; set; }
        public string ParentBlockUuid { get; set; }
        public string WedgeBorderDiffuseRoute { get; set; }
        public string WedgeBorderAsgRoute { get; set; }
        public string WedgeBorderNormalRoute { get; set; }
        public double? WedgeFrameSize { get; set; }
        public string Material { get; set; }
        public bool AlphaCutout { get; set; }
        public double BlockTiling { get; set; }
        public bool MeshSupported { get; set; }
        public bool Visible { get; set; }
        public string VisualKind { get; set; }
        public string LiquidKind { get; set; }
        public string LiquidColor { get; set; }
        public double LiquidOpacity { get; set; }
        public List<int> LiquidDepthColors { get; set; }
        public List<int> LiquidDepthAlphas { get; set; }
        public List<int> AtlasRegion { get; set; }
        public int AtlasColumns { get; set; }
        public int AtlasRows { get; set; }
        public double Width { get; set; }
        public double Depth { get; set; }
        public double Height { get; set; }
        public double BoundsCenterX { get; set; }
        public double BoundsCenterY { get; set; }
        public double BoundsCenterZ { get; set; }
        public bool MetricBounds { get; set; }
        public string BoundsSource { get; set; }
        public string Coverage { get; set; }
        public Dictionary<string, string> DefaultColorMap { get; set; }
        public List<string> ColorPalette { get; set; }
        public List<MapWorldAssetSubmeshDefinition> Submeshes { get; set; }
    }

    public sealed class MapWorldAssetManifest
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public string CatalogFingerprint { get; set; }
        public int DefinitionCount { get; set; }
        public int MeshCount { get; set; }
        public int TexturedCount { get; set; }
        public int ProxyCount { get; set; }
        public List<MapWorldAssetDefinition> Definitions { get; set; }
        public Dictionary<string, string> ResourceIdentities { get; set; }
    }

    internal sealed class WorldAssetCatalog
    {
        private sealed class RenderableSubmesh
        {
            internal int Index = -1;
            internal string Name;
            internal string Material;
            internal string Diffuse;
            internal string Asg;
            internal string Normal;
            internal MapSurfaceFlow Flow;
            internal string DetailNormal;
            internal string ColorChannel;
            internal string MetalProfile;
            internal bool Alpha;
            internal string RenderMode;
            internal string VisualRole;
            internal List<double> TextureTiling;
            internal bool Hidden;
        }

        private sealed class TextureSwatch
        {
            internal string Color;
            internal double Opacity;
            internal List<int> DepthColors;
            internal List<int> DepthAlphas;
        }
        private const long MaximumJsonBytes = 32L * 1024L * 1024L;
        private readonly string gameRoot;
        internal readonly Lazy<OfflineEffectDecals> EffectDecals;
        internal string InstalledTextureCache { get { return Path.Combine(gameRoot, "Cache", "Textures"); } }
        private readonly Dictionary<string, MapWorldAssetDefinition> definitions;
        private readonly Dictionary<string, string> routes;
        private readonly List<string> fingerprintParts;
        private readonly List<MapWorldAssetDefinition> clutterDefinitions;
        private Dictionary<string, object> assetMaterials;
        private Dictionary<string, object> partMaterials;
        private Dictionary<string, object> blockMaterials;
        private Dictionary<string, object> wedgeMaterials;
        private BuildInputs buildInputs;

        // A catalog build touches the same model/texture metadata many times
        // through duplicate registrations, LODs and submesh routes. Capture it
        // once for this build, then revalidate every distinct dependency before
        // publishing. Nothing in this input cache survives the build.
        private sealed class BuildInputs
        {
            internal sealed class FileState
            {
                internal string Path;
                internal bool Exists;
                internal long Length;
                internal long Ticks;
                internal string Identity;
                internal string ContentHash;
                internal FileInfo Info;
            }

            internal IDictionary<string, FileInfo> Observed;

            private readonly Dictionary<string, FileState> files =
                new Dictionary<string, FileState>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, Dictionary<string, object>> Json =
                new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);

            internal FileState Observe(string path)
            {
                if (String.IsNullOrWhiteSpace(path)) return null;
                FileState value;
                if (files.TryGetValue(path, out value)) return value;
                // Missing paths must be checked too, including dependencies
                // outside the stamped folders. Validate reopens every file.
                FileInfo info;
                if (Observed == null || !Observed.TryGetValue(path, out info))
                    info = new FileInfo(path);
                value = new FileState { Path = info.FullName, Exists = info.Exists, Info = info };
                if (value.Exists)
                {
                    value.Length = info.Length; value.Ticks = info.LastWriteTimeUtc.Ticks;
                    value.Identity = info.FullName.ToUpperInvariant() + "|" +
                        value.Length.ToString(CultureInfo.InvariantCulture) + "|" +
                        value.Ticks.ToString(CultureInfo.InvariantCulture);
                }
                else value.Identity = "missing";
                files.Add(path, value);
                return value;
            }

            internal byte[] ReadBytes(string path)
            {
                FileState file = Observe(path);
                byte[] bytes = File.ReadAllBytes(path);
                string hash = WorldMapUtilities.Sha256(bytes);
                if (file.ContentHash != null && !String.Equals(file.ContentHash,
                        hash, StringComparison.Ordinal))
                    throw new InvalidDataException("An installed asset changed during catalog construction.");
                file.ContentHash = hash;
                return bytes;
            }

            private static void ValidateFile(FileState value)
            {
                FileInfo current = new FileInfo(value.Path);
                if (current.Exists != value.Exists || value.Exists &&
                    (current.Length != value.Length || current.LastWriteTimeUtc.Ticks != value.Ticks) ||
                    value.ContentHash != null && !String.Equals(value.ContentHash,
                        WorldMapUtilities.Sha256File(value.Path), StringComparison.Ordinal))
                    throw new InvalidDataException("An installed asset changed during catalog construction.");
            }

            internal void Validate(CancellationToken cancellation)
            {
                cancellation.ThrowIfCancellationRequested();
                int workers = Math.Min(4, Environment.ProcessorCount / 2);
                if (files.Count < 256 || workers < 2)
                {
                    foreach (FileState value in files.Values)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        ValidateFile(value);
                    }
                }
                else
                {
                    // All dependencies are frozen at this point. These reads
                    // have no shared stream or mutation of the registry.
                    var options = new ParallelOptions {
                        CancellationToken = cancellation, MaxDegreeOfParallelism = workers
                    };
                    try { Parallel.ForEach(files.Values, options, ValidateFile); }
                    catch (AggregateException failure)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        throw failure.Flatten().InnerExceptions[0];
                    }
                }
                cancellation.ThrowIfCancellationRequested();
            }
        }

        private WorldAssetCatalog(string root)
        {
            gameRoot = Path.GetFullPath(root).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            definitions = new Dictionary<string, MapWorldAssetDefinition>(
                StringComparer.OrdinalIgnoreCase);
            routes = new Dictionary<string, string>(StringComparer.Ordinal);
            fingerprintParts = new List<string>();
            EffectDecals = new Lazy<OfflineEffectDecals>(() => new OfflineEffectDecals(gameRoot));
            clutterDefinitions = new List<MapWorldAssetDefinition>();
        }

        internal string Fingerprint { get; private set; }
        internal IDictionary<string, string> ResourceRoutes { get { return routes; } }
        internal IDictionary<string, MapWorldAssetDefinition> Definitions
        {
            get { return definitions; }
        }
        internal IList<MapWorldAssetDefinition> ClutterDefinitions
        {
            get { return clutterDefinitions; }
        }

        internal static WorldAssetCatalog Build(string root,
            CancellationToken cancellation, IDictionary<string, FileInfo> observed = null)
        {
            if (String.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                throw new DirectoryNotFoundException(
                    "Scrap Mechanic is required to resolve installed world assets.");
            WorldAssetCatalog result = new WorldAssetCatalog(root);
            result.buildInputs = new BuildInputs { Observed = observed };
            try
            {
                cancellation.ThrowIfCancellationRequested();
                result.assetMaterials = result.ReadJson(Path.Combine(result.gameRoot,
                    "Data", "Render", "Materials", "asset_materials.json"));
                result.partMaterials = result.ReadJson(Path.Combine(result.gameRoot,
                    "Data", "Render", "Materials", "part_materials.json"));
                result.blockMaterials = result.ReadJson(Path.Combine(result.gameRoot,
                    "Data", "Render", "Materials", "block_materials.json"));
                result.wedgeMaterials = result.ReadJson(Path.Combine(result.gameRoot,
                    "Data", "Render", "Materials", "wedge_materials.json"));
                result.LoadRegistry("Data/Terrain/Database/assetsets.json",
                    "assetSetList", "assetSet", "assetListRenderable", "ASSET",
                    cancellation);
                result.LoadRegistry("Survival/Terrain/Database/assetsets.json",
                    "assetSetList", "assetSet", "assetListRenderable", "ASSET",
                    cancellation);
                result.LoadRegistry("Data/Harvestables/Database/harvestablesets.json",
                    "harvestableSetList", "name", "harvestableList", "HARVESTABLE",
                    cancellation);
                result.LoadRegistry("Survival/Harvestables/Database/harvestablesets.json",
                    "harvestableSetList", "name", "harvestableList", "HARVESTABLE",
                    cancellation);
                result.LoadRegistry("Survival/Kinematics/Database/kinematicsets.json",
                    "kinematicSetList", "name", "kinematicList", "KINEMATIC",
                    cancellation);
                result.LoadShapeRegistry("Data/Objects/Database/shapesets.json",
                    cancellation);
                result.LoadShapeRegistry("Survival/Objects/Database/shapesets.json",
                    cancellation);
                result.LoadDecals("Survival/Decals/decalsets.json", cancellation);
                result.LoadClutter("Data/Terrain/Database/clutter.json", cancellation);
                result.LoadClutter("Survival/Terrain/Database/clutter.json", cancellation);
                result.Fingerprint = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                    "NATIVE-MESH-MATERIALS-V14|" + String.Join("\n", result.fingerprintParts.OrderBy(
                        value => value, StringComparer.OrdinalIgnoreCase))));
                result.buildInputs.Validate(cancellation);
                return result;
            }
            finally { result.buildInputs = null; }
        }

        internal MapWorldAssetDefinition Find(string uuid)
        {
            MapWorldAssetDefinition value;
            return !String.IsNullOrWhiteSpace(uuid) &&
                definitions.TryGetValue(uuid, out value) ? value : null;
        }

        internal MapWorldAssetManifest Describe(IEnumerable<string> used)
        {
            HashSet<string> filter = new HashSet<string>(used ??
                Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            List<MapWorldAssetDefinition> items = definitions.Values
                .Where(item => filter.Count == 0 || filter.Contains(item.Uuid))
                .OrderBy(item => item.Family, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return new MapWorldAssetManifest
            {
                Success = true,
                Error = String.Empty,
                CatalogFingerprint = Fingerprint,
                DefinitionCount = items.Count,
                MeshCount = items.Count(item => item.MeshSupported),
                TexturedCount = items.Count(item =>
                    !String.IsNullOrWhiteSpace(item.DiffuseRoute)),
                ProxyCount = items.Count(item => !item.MeshSupported),
                Definitions = items,
                ResourceIdentities = DescribeResourceIdentities(items)
            };
        }

        private Dictionary<string, string> DescribeResourceIdentities(
            IEnumerable<MapWorldAssetDefinition> items)
        {
            HashSet<string> ids = new HashSet<string>(items.SelectMany(item =>
                item.HighDetail == null ? new[] { item.DefinitionId } : new[] { item.DefinitionId, item.HighDetail.DefinitionId }), StringComparer.Ordinal);
            Dictionary<string, string> files = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> result = new Dictionary<string, string>(
                StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in routes)
            {
                string[] parts = pair.Key.Split('/');
                if (parts.Length != 3 || !ids.Contains(parts[1])) continue;
                string identity;
                if (!files.TryGetValue(pair.Value, out identity))
                {
                    FileInfo file = new FileInfo(pair.Value);
                    // Identity is opaque; delivery still uses the existing
                    // per-definition allowlisted route. No local paths escape.
                    identity = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(
                        pair.Value.ToLowerInvariant() + "|" + file.Length + "|" +
                        file.LastWriteTimeUtc.Ticks));
                    files.Add(pair.Value, identity);
                }
                result.Add(pair.Key, identity);
            }
            return result;
        }

        internal IDictionary<string, string> ResourceRoutesFor(
            IEnumerable<string> used)
        {
            HashSet<string> selectedIds = new HashSet<string>((used ??
                Enumerable.Empty<string>()).Select(Find).Where(value =>
                    value != null).SelectMany(value => value.HighDetail == null ?
                    new[] { value.DefinitionId } : new[] { value.DefinitionId, value.HighDetail.DefinitionId }),
                StringComparer.Ordinal);
            return routes.Where(pair =>
            {
                string[] parts = pair.Key.Split('/');
                return parts.Length == 3 && selectedIds.Contains(parts[1]);
            }).ToDictionary(pair => pair.Key, pair => pair.Value,
                StringComparer.Ordinal);
        }

        private void LoadRegistry(string relative, string setList,
            string pathKey, string itemList, string kind,
            CancellationToken cancellation)
        {
            string registry = ResolveRelative(relative);
            if (!InputExists(registry)) return;
            Dictionary<string, object> root = ReadJson(registry);
            foreach (Dictionary<string, object> set in Objects(root, setList))
            {
                cancellation.ThrowIfCancellationRequested();
                string token = Text(set, pathKey);
                string path = ResolveToken(token);
                if (String.IsNullOrWhiteSpace(path) || !InputExists(path))
                    continue;
                string categories = String.Join("/", Strings(set, "categories"));
                Dictionary<string, object> source = ReadJson(path);
                foreach (Dictionary<string, object> item in Objects(source, itemList))
                    AddDefinition(item, kind, categories, path, null);
            }
        }

        private void LoadDecals(string relative, CancellationToken cancellation)
        {
            string registry = ResolveRelative(relative);
            if (!InputExists(registry)) return;
            Dictionary<string, object> root = ReadJson(registry);
            foreach (Dictionary<string, object> set in Objects(root, "decalSetList"))
            {
                cancellation.ThrowIfCancellationRequested();
                string path = ResolveToken(Text(set, "set"));
                if (String.IsNullOrWhiteSpace(path) || !InputExists(path)) continue;
                Dictionary<string, object> source = ReadJson(path);
                Dictionary<string, object> decalList = Object(source, "decalList");
                string diffuse = ResolveToken(Text(source, "difSheet"));
                foreach (KeyValuePair<string, object> pair in decalList)
                {
                    Dictionary<string, object> item = pair.Value as
                        Dictionary<string, object>;
                    if (item == null) continue;
                    if (!item.ContainsKey("name")) item["name"] = pair.Key;
                    if (!String.IsNullOrWhiteSpace(diffuse)) item["texture"] = diffuse;
                    AddDefinition(item, "DECAL", Text(set, "category"), path,
                        diffuse);
                }
            }
        }

        private void LoadShapeRegistry(string relative,
            CancellationToken cancellation)
        {
            string registry = ResolveRelative(relative);
            if (!InputExists(registry)) return;
            Dictionary<string, object> root = ReadJson(registry);
            List<KeyValuePair<string, Dictionary<string, object>>> shapeSets =
                new List<KeyValuePair<string, Dictionary<string, object>>>();
            foreach (string token in Strings(root, "shapeSetList"))
            {
                cancellation.ThrowIfCancellationRequested();
                string path = ResolveToken(token);
                if (String.IsNullOrWhiteSpace(path) || !InputExists(path))
                    continue;
                shapeSets.Add(new KeyValuePair<string,
                    Dictionary<string, object>>(path, ReadJson(path)));
            }
            // A wedge inherits its visible material and scalar tiling from its
            // blockUuid. Registry file order is not a dependency contract, so
            // load every parent block before resolving any wedge.
            foreach (KeyValuePair<string, Dictionary<string, object>> shapeSet
                in shapeSets)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = shapeSet.Key;
                Dictionary<string, object> source = shapeSet.Value;
                foreach (Dictionary<string, object> item in Objects(source,
                    "blockList"))
                    AddDefinition(item, "SHAPE_BLOCK", "BLUEPRINT BLOCK",
                        path, ResolveToken(Text(item, "dif")));
            }
            foreach (KeyValuePair<string, Dictionary<string, object>> shapeSet
                in shapeSets)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = shapeSet.Key;
                Dictionary<string, object> source = shapeSet.Value;
                foreach (Dictionary<string, object> item in Objects(source,
                    "wedgeList"))
                    AddDefinition(item, "SHAPE_WEDGE", "BLUEPRINT WEDGE",
                        path, null);
            }
            foreach (KeyValuePair<string, Dictionary<string, object>> shapeSet
                in shapeSets)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = shapeSet.Key;
                Dictionary<string, object> source = shapeSet.Value;
                foreach (Dictionary<string, object> item in Objects(source,
                    "partList"))
                    AddDefinition(item, "SHAPE_PART", "BLUEPRINT PART",
                        path, null);
            }
        }

        private void LoadClutter(string relative, CancellationToken cancellation)
        {
            string path = ResolveRelative(relative);
            if (!InputExists(path)) return;
            Dictionary<string, object> source = ReadJson(path);
            foreach (Dictionary<string, object> item in Objects(source, "clutterList"))
            {
                cancellation.ThrowIfCancellationRequested();
                AddDefinition(item, "CLUTTER", "GROUND DETAIL", path,
                    ResolveToken(Text(item, "texture")));
            }
        }

        private MapWorldAssetDefinition AddDefinition(Dictionary<string, object> item, string kind,
            string categories, string source, string directTexture, bool highDetail = false)
        {
            string uuid = NormalizeUuid(Text(item, "uuid"));
            if (String.IsNullOrEmpty(uuid)) return null;
            string name = Text(item, "name");
            string renderableToken = Text(item, "renderable");
            string renderable = ResolveToken(renderableToken);
            Dictionary<string, object> inlineRenderable = Object(item,
                "renderable");
            string model = ResolveToken(Text(item, "mesh"));
            string poseModel = String.Empty;
            string diffuse = directTexture;
            string asg = ResolveToken(Text(item, "asg")),
                normal = ResolveToken(Text(item, "nor")),
                material = Text(item, "material");
            string itemMaterial = (material ?? String.Empty).ToLowerInvariant();
            // Blocks select their engine material with flags, not a material
            // string. PhysicsMaterial describes collision, never rendering.
            if (kind == "SHAPE_BLOCK" && String.IsNullOrWhiteSpace(material))
                material = Boolean(item, "glass", false) ? "Glass" :
                    Boolean(item, "alpha", false) ? "DifAsgNorAlpha" : "DifAsgNor";
            bool alpha = Boolean(item, "alpha", false) || itemMaterial.Contains("alpha") ||
                itemMaterial.Contains("leaves") || itemMaterial.Contains("bush");
            double width = 0, depth = 0, height = 0;
            double centerX = 0, centerY = 0, centerZ = 0;
            bool hasBoundsCenter = false;
            string boundsSource = String.Empty;
            List<RenderableSubmesh> rawSubmeshes =
                new List<RenderableSubmesh>();
            Dictionary<string, string> defaultColors = DefaultColors(item);
            List<string> colorPalette = Colors(item, "color");
            bool blockDefinition = String.Equals(kind, "SHAPE_BLOCK",
                StringComparison.OrdinalIgnoreCase);
            bool wedgeDefinition = String.Equals(kind, "SHAPE_WEDGE",
                StringComparison.OrdinalIgnoreCase);
            string parentBlockUuid = wedgeDefinition ?
                NormalizeUuid(Text(item, "blockUuid")) : String.Empty;
            MapWorldAssetDefinition parentBlock = wedgeDefinition ?
                Find(parentBlockUuid) : null;
            List<string> wedgeTextures = wedgeDefinition ?
                Strings(item, "textureList").Select(ResolveToken).ToList() :
                new List<string>();
            double frameSize = wedgeDefinition ? Number(item, "frameSize", -1) : -1;
            double? wedgeFrame = frameSize >= 0 && frameSize <= .5 ? (double?)frameSize : null;
            string wedgeBorderDiffuse = wedgeTextures.Count > 0 ?
                wedgeTextures[0] : String.Empty;
            string wedgeBorderAsg = wedgeTextures.Count > 1 ?
                wedgeTextures[1] : String.Empty;
            string wedgeBorderNormal = wedgeTextures.Count > 2 ?
                wedgeTextures[2] : String.Empty;
            if (wedgeDefinition && parentBlock != null)
            {
                diffuse = RouteSource(parentBlock.DiffuseRoute);
                asg = RouteSource(parentBlock.AsgRoute);
                normal = RouteSource(parentBlock.NormalRoute);
            }
            // Keep an honest textured fallback for an unsupported/modded wedge,
            // while the installed-registry audit requires every vanilla parent
            // mapping to resolve.
            if (wedgeDefinition && String.IsNullOrWhiteSpace(diffuse))
                diffuse = wedgeBorderDiffuse;
            if (wedgeDefinition && String.IsNullOrWhiteSpace(asg))
                asg = wedgeBorderAsg;
            if (wedgeDefinition && String.IsNullOrWhiteSpace(normal))
                normal = wedgeBorderNormal;
            double blockTiling = blockDefinition ? Number(item, "tiling", 1) :
                wedgeDefinition && parentBlock != null ?
                    parentBlock.BlockTiling : 1;
            if (!WorldMapUtilities.IsFinite(blockTiling) || blockTiling <= 0 ||
                blockTiling > 1024) blockTiling = 1;
            if (!String.IsNullOrWhiteSpace(renderable) && InputExists(renderable))
                ReadRenderable(renderable, ref model, ref poseModel, ref diffuse, ref asg,
                    ref normal, ref material, ref alpha, ref width, ref depth,
                    ref height, ref centerX, ref centerY, ref centerZ,
                    ref hasBoundsCenter, rawSubmeshes, highDetail ? "ASSET_DETAIL" : kind);
            else if (inlineRenderable.Count > 0)
                ReadRenderable(inlineRenderable, ref model, ref poseModel, ref diffuse, ref asg,
                    ref normal, ref material, ref alpha, ref width, ref depth,
                    ref height, ref centerX, ref centerY, ref centerZ,
                    ref hasBoundsCenter, rawSubmeshes, highDetail ? "ASSET_DETAIL" : kind);
            if (width > 0 && depth > 0 && height > 0)
                boundsSource = "RENDERABLE_OCCLUDER";
            if (rawSubmeshes.Count == 0 && !String.IsNullOrWhiteSpace(diffuse))
            {
                string fallbackMode = RenderMode(material, kind);
                if (wedgeDefinition && parentBlock != null &&
                    parentBlock.Submeshes != null && parentBlock.Submeshes.Count > 0)
                    fallbackMode = parentBlock.Submeshes[0].RenderMode;
                rawSubmeshes.Add(new RenderableSubmesh
                {
                    Name = "default", Material = material, Diffuse = diffuse,
                    Asg = asg, Normal = normal, Alpha = fallbackMode == "CUTOUT",
                    ColorChannel = String.Empty, RenderMode = fallbackMode,
                    VisualRole = IsEffectOnlyMaterial(material) ? "EFFECT_ONLY" :
                        "SURFACE", TextureTiling = new List<double>()
                });
            }
            Dictionary<string, object> shapeBox = Object(item, "box");
            Dictionary<string, object> shapeHull = Object(item, "hull");
            Dictionary<string, object> shapeWedge = Object(item, "wedge");
            Dictionary<string, object> shapeCylinder = Object(item, "cylinder");
            Dictionary<string, object> shapeSphere = Object(item, "sphere");
            if (shapeBox.Count > 0)
            {
                width = Math.Abs(Number(shapeBox, "x", 1)) * .25;
                height = Math.Abs(Number(shapeBox, "y", 1)) * .25;
                depth = Math.Abs(Number(shapeBox, "z", 1)) * .25;
                boundsSource = "COLLISION_BOX";
            }
            else if (shapeHull.Count > 0)
            {
                width = Math.Abs(Number(shapeHull, "x", 1)) * .25;
                height = Math.Abs(Number(shapeHull, "y", 1)) * .25;
                depth = Math.Abs(Number(shapeHull, "z", 1)) * .25;
                boundsSource = "COLLISION_HULL";
            }
            else if (shapeWedge.Count > 0)
            {
                // Wedge collision extents use the same quarter-meter grid as
                // box and hull definitions. These occur inside partList (not
                // only wedgeList), and omitting them previously expanded small
                // player parts to the generic 8 m structure fallback.
                width = Math.Abs(Number(shapeWedge, "x", 1)) * .25;
                height = Math.Abs(Number(shapeWedge, "y", 1)) * .25;
                depth = Math.Abs(Number(shapeWedge, "z", 1)) * .25;
                boundsSource = "COLLISION_WEDGE";
            }
            else if (shapeCylinder.Count > 0)
            {
                double diameter = Math.Abs(Number(shapeCylinder,
                    "diameter", 1)) * .25;
                double cylinderDepth = Math.Abs(Number(shapeCylinder,
                    "depth", 1)) * .25;
                string axis = Text(shapeCylinder, "axis").ToUpperInvariant();
                width = axis == "X" ? cylinderDepth : diameter;
                height = axis == "Y" ? cylinderDepth : diameter;
                depth = axis == "Z" ? cylinderDepth : diameter;
                boundsSource = "COLLISION_CYLINDER";
            }
            else if (shapeSphere.Count > 0)
            {
                double diameter = Math.Abs(Number(shapeSphere,
                    "diameter", 1)) * .25;
                width = depth = height = diameter;
                boundsSource = "COLLISION_SPHERE";
            }
            else if (blockDefinition || wedgeDefinition)
            {
                width = depth = height = .25;
                boundsSource = wedgeDefinition ? "WEDGE_UNIT" : "BLOCK_UNIT";
            }
            bool invisibleRenderable = IsInvisibleRenderable(model,
                rawSubmeshes);
            bool nonVisual = invisibleRenderable || String.Equals(kind, "ASSET",
                    StringComparison.OrdinalIgnoreCase) &&
                (Text(item, "col").Length > 0 ||
                 name.StartsWith("Collider ", StringComparison.OrdinalIgnoreCase)) &&
                String.IsNullOrWhiteSpace(model) &&
                String.IsNullOrWhiteSpace(diffuse);
            bool liquid = IsLiquidDefinition(name, model, diffuse,
                inlineRenderable, rawSubmeshes);
            TextureSwatch liquidSwatch = liquid ? ReadTextureSwatch(
                rawSubmeshes.Select(value => value.Diffuse).FirstOrDefault(value =>
                    !String.IsNullOrWhiteSpace(value)) ?? diffuse) : null;
            double[] rawRegion = String.Equals(kind, "DECAL",
                StringComparison.OrdinalIgnoreCase) ? Vector(item, "region") :
                new double[0];
            List<int> atlasRegion = rawRegion.Length == 4 ? rawRegion.Select(value =>
                (int)Math.Round(value)).ToList() : new List<int>();
            bool validAtlasRegion = atlasRegion.Count == 4 &&
                atlasRegion.All(value => value >= 0 && value < 16) &&
                atlasRegion[1] >= atlasRegion[0] && atlasRegion[3] >= atlasRegion[2];
            if (String.Equals(kind, "DECAL", StringComparison.OrdinalIgnoreCase))
                alpha = true;
            bool mapSuppressedGrass = IsMapSuppressedGrass(kind, name,
                renderableToken, model);
            string family = Family(kind, categories, name);
            bool fallbackBounds = width <= 0 || depth <= 0 || height <= 0;
            Defaults(family, ref width, ref depth, ref height);
            if (fallbackBounds) boundsSource = "FAMILY_FALLBACK";
            // The renderer requests ground with terrain even when props
            // are hidden. Assign the surface after dimension fallbacks so
            // its original scale and origin are unchanged.
            string liquidKind = liquid ? LiquidName(name, rawSubmeshes) : String.Empty;
            family = liquid ? "ground" : DisplayFamily(kind, categories, name, source, item, family);
            if (!hasBoundsCenter && !String.Equals(kind, "DECAL",
                    StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(kind, "SHAPE_BLOCK",
                    StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(kind, "SHAPE_WEDGE",
                    StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(kind, "SHAPE_PART",
                    StringComparison.OrdinalIgnoreCase))
                centerY = height * .5;
            string signature = uuid + "|" + kind + "|" + name + "|" + family +
                "|" + Identity(source) + "|" + Identity(renderable) + "|" +
                Identity(model) + "|" + Identity(diffuse) + "|" +
                Identity(asg) + "|" + Identity(normal) + "|" +
                String.Join(",", rawSubmeshes.Select(value =>
                    (value.Name ?? String.Empty) + "=" +
                    (value.Flow == null ? "" : value.Flow.Kind + "@" + Identity(value.Flow.Map) + "@" + Identity(value.Flow.Mask)) +
                    (value.RenderMode ?? "OPAQUE") + "@" +
                    (value.VisualRole ?? "SURFACE") + "@" +
                    String.Join(":", (value.TextureTiling ??
                        new List<double>()).Select(number => number.ToString("R",
                            CultureInfo.InvariantCulture))) + "@" +
                    (value.Hidden ? "HIDDEN" : "VISIBLE"))) + "|" +
                (liquidSwatch == null ? String.Empty : liquidSwatch.Color + "@" +
                    liquidSwatch.Opacity.ToString("R",
                        CultureInfo.InvariantCulture) + "@" +
                    String.Join(",", liquidSwatch.DepthColors ??
                        new List<int>()) + "@" +
                    String.Join(",", liquidSwatch.DepthAlphas ??
                        new List<int>())) + "|" +
                String.Join(",", defaultColors.OrderBy(pair => pair.Key,
                    StringComparer.OrdinalIgnoreCase).Select(pair =>
                        pair.Key + "=" + pair.Value)) + "|" +
                String.Join(",", colorPalette) + "|" +
                (validAtlasRegion ? String.Join(",", atlasRegion) : "") + "|" +
                parentBlockUuid + "|" + Identity(wedgeBorderDiffuse) + "|" +
                Identity(wedgeBorderAsg) + "|" +
                Identity(wedgeBorderNormal) + "|" +
                width.ToString("R", CultureInfo.InvariantCulture) + "," +
                depth.ToString("R", CultureInfo.InvariantCulture) + "," +
                height.ToString("R", CultureInfo.InvariantCulture) + "|" +
                centerX.ToString("R", CultureInfo.InvariantCulture) + "," +
                centerY.ToString("R", CultureInfo.InvariantCulture) + "," +
                centerZ.ToString("R", CultureInfo.InvariantCulture) + "|" +
                (hasBoundsCenter ? "METRIC_BOUNDS" : "ESTIMATED_BOUNDS") + "|" +
                boundsSource + "|" + blockTiling.ToString("R",
                    CultureInfo.InvariantCulture) + "|" +
                (mapSuppressedGrass ? "MAP_SUPPRESSED_GRASS" :
                    nonVisual ? "NONVISUAL" : liquid ? "LIQUID" : kind);
            string id = WorldMapUtilities.Sha256(
                Encoding.UTF8.GetBytes(signature)).Substring(0, 16);
            List<MapWorldAssetSubmeshDefinition> submeshes = rawSubmeshes
                .Select((value, index) => new MapWorldAssetSubmeshDefinition
                {
                    Index = value.Index >= 0 ? value.Index : index,
                    Name = value.Name,
                    Material = value.Material,
                    Flow = value.Hidden || (liquid && (value.Flow == null || value.Flow.Kind != "POOL")) ?
                        null : FlowRoutes(id, index, value.Flow),
                    DiffuseUvChannel = MaterialUvChannel(kind, value.Material,
                        "PS_DIF_UV1"),
                    AsgUvChannel = MaterialUvChannel(kind, value.Material,
                        "PS_ASG_UV1"),
                    NormalUvChannel = MaterialUvChannel(kind, value.Material,
                        "PS_NOR_UV1"),
                    DetailNormalUvChannel = MaterialUvChannel(kind, value.Material,
                        "PS_NOR_D_UV1"),
                    TrimMaterial = MaterialUvChannel(kind, value.Material,
                        "PS_NOR_D_TEX") == 1,
                    VertexOcclusion = MaterialUvChannel(kind, value.Material,
                        "VS_OCCLUSION_CHANNEL_R") == 1,
                    SurfaceLighting = MaterialUsesSurfaceLighting(kind, value.Material),
                    // The scrolling chemical-waterfall shader reuses the
                    // foliage flag; it is not a thin botanical surface.
                    FoliageLighting = MaterialUvChannel(kind, value.Material,
                        "PS_MATERIAL_FOILAGED") == 1 && MaterialUvChannel(kind,
                        value.Material, "VS_UV0_SCROLL") == 0,
                    DetailNormalRoute = value.Hidden || String.Equals(value.VisualRole,
                        "EFFECT_ONLY", StringComparison.OrdinalIgnoreCase) ?
                        String.Empty : AddRoute(id, "detail-normal" + index,
                        value.DetailNormal, new[] { ".tga", ".png" }),
                    DiffuseRoute = value.Hidden || String.Equals(value.VisualRole,
                        "EFFECT_ONLY", StringComparison.OrdinalIgnoreCase) ?
                        String.Empty : AddRoute(id,
                        "diffuse" + index, value.Diffuse,
                        new[] { ".tga", ".png" }),
                    AsgRoute = value.Hidden || String.Equals(value.VisualRole,
                        "EFFECT_ONLY", StringComparison.OrdinalIgnoreCase) ?
                        String.Empty : AddRoute(id,
                        "asg" + index, value.Asg,
                        new[] { ".tga", ".png" }),
                    NormalRoute = value.Hidden || String.Equals(value.VisualRole,
                        "EFFECT_ONLY", StringComparison.OrdinalIgnoreCase) ?
                        String.Empty : AddRoute(id,
                        "normal" + index, value.Normal,
                        new[] { ".tga", ".png" }),
                    ColorChannel = value.ColorChannel,
                    MetalProfile = value.MetalProfile,
                    AlphaCutout = value.Alpha,
                    RenderMode = value.RenderMode,
                    VisualRole = value.VisualRole ?? "SURFACE",
                    TextureTiling = value.TextureTiling ?? new List<double>(),
                    Hidden = value.Hidden
                }).ToList();
            MapWorldAssetDefinition definition = new MapWorldAssetDefinition
            {
                DefinitionId = id,
                Uuid = uuid,
                Name = HumanName(name, kind),
                Family = family,
                SourceKind = kind,
                Source = RelativeToGame(source),
                ModelRoute = AddRoute(id, "model", model,
                    new[] { ".fbx", ".dae", ".mesh" }),
                PoseModelRoute = AddRoute(id, "pose0", poseModel, new[] { ".fbx", ".mesh" }),
                ModelFormat = String.IsNullOrWhiteSpace(model) ? String.Empty :
                    Path.GetExtension(model).TrimStart('.').ToUpperInvariant(),
                DiffuseRoute = submeshes.Select(value => value.DiffuseRoute)
                    .FirstOrDefault(value => !String.IsNullOrWhiteSpace(value)) ??
                    String.Empty,
                AsgRoute = submeshes.Select(value => value.AsgRoute)
                    .FirstOrDefault(value => !String.IsNullOrWhiteSpace(value)) ??
                    String.Empty,
                NormalRoute = submeshes.Select(value => value.NormalRoute)
                    .FirstOrDefault(value => !String.IsNullOrWhiteSpace(value)) ??
                    String.Empty,
                ParentBlockUuid = parentBlockUuid,
                WedgeFrameSize = wedgeFrame,
                WedgeBorderDiffuseRoute = AddRoute(id, "wedge-border-diffuse",
                    wedgeBorderDiffuse, new[] { ".tga", ".png" }),
                WedgeBorderAsgRoute = AddRoute(id, "wedge-border-asg",
                    wedgeBorderAsg, new[] { ".tga", ".png" }),
                WedgeBorderNormalRoute = AddRoute(id, "wedge-border-normal",
                    wedgeBorderNormal, new[] { ".tga", ".png" }),
                Material = material,
                AlphaCutout = alpha,
                BlockTiling = blockTiling,
                MeshSupported = !String.IsNullOrWhiteSpace(model) &&
                    (String.Equals(Path.GetExtension(model), ".fbx",
                        StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(Path.GetExtension(model), ".dae",
                        StringComparison.OrdinalIgnoreCase) ||
                     String.Equals(Path.GetExtension(model), ".mesh",
                        StringComparison.OrdinalIgnoreCase)) && InputExists(model),
                Visible = !mapSuppressedGrass && !nonVisual &&
                    (!String.Equals(kind, "DECAL",
                        StringComparison.OrdinalIgnoreCase) || validAtlasRegion),
                VisualKind = mapSuppressedGrass ? "MAP_SUPPRESSED_GRASS" :
                    nonVisual ? "NONVISUAL" :
                    String.Equals(kind, "DECAL", StringComparison.OrdinalIgnoreCase)
                        ? "DECAL" : liquid ? "LIQUID" :
                    wedgeDefinition ? "PARAMETRIC_WEDGE" : "MODEL_OR_PROXY",
                LiquidKind = liquidKind,
                LiquidColor = liquidSwatch == null ? String.Empty :
                    liquidSwatch.Color,
                LiquidOpacity = liquidSwatch == null ? 0 :
                    liquidSwatch.Opacity,
                LiquidDepthColors = liquidSwatch == null ? new List<int>() :
                    liquidSwatch.DepthColors ?? new List<int>(),
                LiquidDepthAlphas = liquidSwatch == null ? new List<int>() :
                    liquidSwatch.DepthAlphas ?? new List<int>(),
                AtlasRegion = validAtlasRegion ? atlasRegion : new List<int>(),
                AtlasColumns = validAtlasRegion ? 16 : 0,
                AtlasRows = validAtlasRegion ? 16 : 0,
                Width = Math.Round(width, 3),
                Depth = Math.Round(depth, 3),
                Height = Math.Round(height, 3),
                BoundsCenterX = Math.Round(centerX, 3),
                BoundsCenterY = Math.Round(centerY, 3),
                BoundsCenterZ = Math.Round(centerZ, 3),
                MetricBounds = hasBoundsCenter,
                BoundsSource = boundsSource,
                Coverage = mapSuppressedGrass ?
                    "MAP-SUPPRESSED GRASS · OMITTED" :
                    nonVisual ? "NONVISUAL ENGINE HELPER · OMITTED" :
                    String.Equals(kind, "DECAL", StringComparison.OrdinalIgnoreCase)
                        ? (validAtlasRegion ? "INSTALLED ALPHA-MASKED DECAL" :
                            "INVALID DECAL REGION · OMITTED") :
                    liquid ? "INSTALLED LIQUID SURFACE" :
                    wedgeDefinition && parentBlock != null &&
                        !String.IsNullOrWhiteSpace(diffuse)
                        ? "INSTALLED PARAMETRIC WEDGE + PARENT BLOCK MATERIAL" :
                    !String.IsNullOrWhiteSpace(model) && InputExists(model) &&
                        (String.Equals(Path.GetExtension(model), ".fbx",
                            StringComparison.OrdinalIgnoreCase) ||
                         String.Equals(Path.GetExtension(model), ".dae",
                            StringComparison.OrdinalIgnoreCase) ||
                         String.Equals(Path.GetExtension(model), ".mesh",
                            StringComparison.OrdinalIgnoreCase))
                        ? "INSTALLED STATIC MODEL" :
                    !String.IsNullOrWhiteSpace(model) && InputExists(model)
                        ? "OGRE MESH · INSTALLED-TEXTURE PROXY" :
                            "TEXTURED MAP PROXY",
                DefaultColorMap = defaultColors,
                ColorPalette = colorPalette,
                Submeshes = submeshes
            };
            // Each LOD owns its material table and resource identity. Do not pair
            // detailed geometry with the simplified exterior's submesh slots.
            if (highDetail) return definition;
            if (kind == "ASSET" && definition.Family == "structures" && definition.MeshSupported && definition.Visible)
            {
                var detail = AddDefinition(item, kind, categories, source, directTexture, true);
                if (detail != null && detail.MeshSupported && detail.DefinitionId != definition.DefinitionId)
                {
                    definition.HighDetail = detail;
                    fingerprintParts.Add("DETAIL:" + detail.DefinitionId);
                }
            }
            MapWorldAssetDefinition previous;
            if (definitions.TryGetValue(uuid, out previous))
            {
                // Data and Survival commonly register the same definition.
                // Keep the first only when the visual identity is equivalent.
                if (wedgeDefinition && (previous.WedgeFrameSize != definition.WedgeFrameSize ||
                        !String.Equals(previous.DefinitionId,
                            definition.DefinitionId, StringComparison.Ordinal) ||
                        !String.Equals(previous.ParentBlockUuid,
                            definition.ParentBlockUuid,
                            StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException(
                        "Conflicting registered wedge definition for " + uuid +
                        ".");
                if (!String.Equals(previous.Name, definition.Name,
                        StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(previous.SourceKind, definition.SourceKind,
                        StringComparison.OrdinalIgnoreCase))
                    previous.Coverage = "CONFLICTING REGISTRY · PROXY";
                return previous;
            }
            definitions.Add(uuid, definition);
            if (String.Equals(kind, "CLUTTER", StringComparison.Ordinal))
                clutterDefinitions.Add(definition);
            fingerprintParts.Add(signature);
            // Frame bands are presentation data. Invalidate the material
            // catalog independently of the saved placement and route IDs.
            if (wedgeFrame.HasValue) fingerprintParts.Add("FRAME:" + id + ":" +
                wedgeFrame.Value.ToString("R", CultureInfo.InvariantCulture));
            return definition;
        }

        private string RouteSource(string route)
        {
            string source;
            return !String.IsNullOrWhiteSpace(route) &&
                routes.TryGetValue(route, out source) ? source : String.Empty;
        }

        private static bool IsMapSuppressedGrass(string kind, string name,
            string renderable, string model)
        {
            // Keep the terrain material itself: it is part of the cartographic
            // basemap. Only world objects are suppressed here. In particular,
            // do not key off physics.material == "Grass" because Scrap
            // Mechanic also assigns that material to corn, cucumber, reeds,
            // sunflowers, and other useful non-grass vegetation.
            bool worldObject = String.Equals(kind, "ASSET",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(kind, "HARVESTABLE",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(kind, "KINEMATIC",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(kind, "CLUTTER",
                    StringComparison.OrdinalIgnoreCase);
            if (!worldObject) return false;
            return new[] { name, renderable, model }.Any(value =>
                !String.IsNullOrWhiteSpace(value) &&
                value.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string LiquidName(string name,
            IEnumerable<RenderableSubmesh> submeshes)
        {
            string value = ((name ?? String.Empty) + " " + String.Join(" ",
                (submeshes ?? Enumerable.Empty<RenderableSubmesh>()).Select(item =>
                    item.Material ?? String.Empty))).ToLowerInvariant();
            if (value.Contains("lava")) return "LAVA";
            if (value.Contains("chemical")) return "CHEMICAL";
            if (value.Contains("oil")) return "OIL";
            if (value.Contains("sewer")) return "SEWER WATER";
            return "WATER";
        }

        private static bool IsLiquidDefinition(string name, string model,
            string diffuse, IDictionary<string, object> inlineRenderable,
            IEnumerable<RenderableSubmesh> submeshes)
        {
            if (Boolean(inlineRenderable, "occluderIsWater", false)) return true;
            List<RenderableSubmesh> visuals = (submeshes ??
                Enumerable.Empty<RenderableSubmesh>()).ToList();
            // Mixed meshes can include a water channel in an entire building.
            // Never replace that geometry just because one face samples lava.
            bool planeMaterials = visuals.Count > 0 && visuals.All(value =>
                String.Equals(value.Material, "Water", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(value.Material, "Lava", StringComparison.OrdinalIgnoreCase));
            string routes = String.Join(" ", new[] { model, diffuse }.Concat(
                visuals.SelectMany(value => new[]
                {
                    value.Diffuse, value.Asg, value.Normal
                }))).ToLowerInvariant();
            string exactName = (name ?? String.Empty).Trim().ToLowerInvariant();
            bool registeredName = new[]
            {
                "water", "lava", "sewerwater", "undegroundwater",
                "undergroundwater", "chemicals", "oil"
            }.Contains(exactName, StringComparer.OrdinalIgnoreCase);
            return registeredName || routes.Contains("effects/meshes/water") ||
                routes.Contains("effects\\meshes\\water") ||
                planeMaterials && (routes.Contains("water_color_dif") ||
                    routes.Contains("chemical_color_dif") || routes.Contains("oil_color_dif") ||
                    routes.Contains("t_tiled_lava"));
        }

        private MapSurfaceFlow SurfaceFlow(string material, string kind, Dictionary<string, object> custom,
            Dictionary<string, object> textures, string diffuse)
        {
            if (kind != "ASSET" && kind != "ASSET_DETAIL") return null;
            string family = null, map = "", mask = "";
            switch (material)
            {
                case "Lavapuddle_Scroll_alpha":
                    family = "STREAM"; map = Text(textures, "lightCap"); break;
                case "Lava":
                    family = "POOL"; map = Text(textures, "flowMap"); mask = Text(textures, "translucent"); break;
                case "AsgTranslucent_scroll_adaptive":
                    if ((diffuse ?? "").IndexOf("t_tiled_lava", StringComparison.OrdinalIgnoreCase) < 0) return null;
                    family = "FLOOR"; map = Text(textures, "flowMap"); mask = Text(textures, "translucent"); break;
                case "DifAsgNorScroll":
                    if ((diffuse ?? "").IndexOf("t_tiled_lava", StringComparison.OrdinalIgnoreCase) < 0) return null;
                    family = "TILED"; break;
                case "LaserSuperSimple_lavafall":
                case "LaserSuperSimple":
                    family = "RIM"; map = Text(textures, "laser"); mask = Text(textures, "laserMask"); break;
                case "TranslucentDifAsgNor":
                    family = "TRANSLUCENT"; break;
                case "Glass":
                    // The legacy tinted pass supplies its color and coverage
                    // independently. The plain block sheet is entirely zero.
                    if (String.IsNullOrEmpty(Text(custom, "color")) ||
                        !String.Equals(Path.GetFileName(diffuse ?? ""), "blk_glass_dif.tga", StringComparison.OrdinalIgnoreCase))
                        return null;
                    family = "TINTED"; break;
                case "ChemicalWaterfall":
                    family = "CHEMICAL"; break;
                case "Water":
                    if ((diffuse ?? "").IndexOf("chemical_color_dif", StringComparison.OrdinalIgnoreCase) < 0) return null;
                    family = "RESERVOIR"; break;
                default: return null;
            }
            var laser = Object(custom, "laser");
            var medium = Object(custom, "translucent");
            var plane = Object(custom, "parallaxPlane");
            return new MapSurfaceFlow { Kind = family, Map = ResolveToken(map), Mask = ResolveToken(mask),
                Scroll = Vector(Object(custom, "scrollUv"), "speed"), Speed = Number(Object(custom, "flowMap"), "flowSpeed", 0),
                Translucent = family == "TRANSLUCENT" ? new[] { Number(medium, "push", 1),
                    Number(medium, "refraction", 0), Number(medium, "thickness", 1) } : null,
                Parallax = plane.Count > 0 ? new[] { Number(plane, "size", 1), Number(plane, "surface", 0),
                    Number(plane, "parallaxSpeed", 0), Number(plane, "scrollSpeed", 0) } : null,
                Base = Vector(laser, "baseColor"), Highlight = Vector(laser, "highlightColor"), Glow = Number(laser, "glowStrength", 0) };
        }

        private MapSurfaceFlow FlowRoutes(string id, int index, MapSurfaceFlow value)
        {
            if (value == null) return null;
            string[] formats = { ".tga", ".png" };
            value.Map = AddRoute(id, "flow" + index, value.Map, formats);
            value.Mask = AddRoute(id, "flow-mask" + index, value.Mask, formats);
            return value;
        }

        private string RenderMode(string material, string kind)
        {
            Dictionary<string, object> registry = MaterialRegistry(kind);
            Dictionary<string, object> declaration = registry == null ? null :
                registry.FirstOrDefault(pair => String.Equals(pair.Key, material,
                    StringComparison.OrdinalIgnoreCase)).Value as Dictionary<string, object>;
            string pass = Text(declaration, "pass").ToUpperInvariant();
            if (pass == "ALPHA") return "CUTOUT";
            if (pass.StartsWith("GLASS", StringComparison.Ordinal)) return "GLASS_BLEND";
            if (pass == "TRANSPARENT" || pass.StartsWith("TRANSLUCENT",
                StringComparison.Ordinal) || pass == "LIGHT_CONE") return "TRANSPARENT_BLEND";
            if (pass.StartsWith("MESH_DECAL", StringComparison.Ordinal)) return "DECAL_BLEND";
            string value = (material ?? String.Empty).ToLowerInvariant();
            if (value.Contains("meshdecal")) return "DECAL_BLEND";
            if (value.Contains("glass")) return "GLASS_BLEND";
            if (value.Contains("transparent") || value.Contains("lightcone"))
                return "TRANSPARENT_BLEND";
            if (value.Contains("alpha") || value.Contains("leaves") ||
                value.Contains("bush") || value.Contains("foliage") ||
                value.Contains("foilage")) return "CUTOUT";
            return "OPAQUE";
        }

        private TextureSwatch ReadTextureSwatch(string path)
        {
            try
            {
                if (String.IsNullOrWhiteSpace(path) || !InputExists(path) ||
                    !String.Equals(Path.GetExtension(path), ".tga",
                        StringComparison.OrdinalIgnoreCase)) return null;
                FileInfo file = InputInfo(path);
                if (file.Length < 21 || file.Length > 64L * 1024L * 1024L)
                    return null;
                byte[] bytes = ReadInputBytes(path);
                if (bytes[1] != 0 || (bytes[2] != 2 && bytes[2] != 10))
                    return null;
                int width = bytes[12] | bytes[13] << 8;
                int height = bytes[14] | bytes[15] << 8;
                int bytesPerPixel = bytes[16] / 8;
                long pixelTotal = (long)width * height;
                if (width <= 0 || height <= 0 || pixelTotal > 16777216L ||
                    (bytesPerPixel != 3 && bytesPerPixel != 4)) return null;
                int offset = 18 + bytes[0];
                if (offset < 18 || offset > bytes.Length) return null;
                int count = 0;
                long alphaSum = 0, red = 0, green = 0, blue = 0;
                long[] rowRed = new long[height];
                long[] rowGreen = new long[height];
                long[] rowBlue = new long[height];
                long[] rowAlpha = new long[height];
                int[] rowPixels = new int[height];
                bool topOrigin = (bytes[17] & 0x20) != 0;
                Action<int, int, int, int> add = (b, g, r, a) =>
                {
                    int fileRow = count / width;
                    // The shader lookup's shallow end is the displayed top
                    // row. TGA file order starts at the bottom unless bit 5
                    // declares a top origin, so normalize the stored rows to
                    // shallow-to-deep display order here.
                    int depthRow = topOrigin ? fileRow : height - 1 - fileRow;
                    count++;
                    alphaSum += a;
                    red += (long)r * a;
                    green += (long)g * a;
                    blue += (long)b * a;
                    rowRed[depthRow] += r;
                    rowGreen[depthRow] += g;
                    rowBlue[depthRow] += b;
                    rowAlpha[depthRow] += a;
                    rowPixels[depthRow]++;
                };
                while (count < pixelTotal && offset < bytes.Length)
                {
                    int repeat = 1;
                    bool run = false;
                    if (bytes[2] == 10)
                    {
                        int header = bytes[offset++];
                        repeat = (header & 0x7f) + 1;
                        run = (header & 0x80) != 0;
                    }
                    if (run)
                    {
                        if (offset + bytesPerPixel > bytes.Length) return null;
                        if ((long)count + repeat > pixelTotal) return null;
                        int b = bytes[offset], g = bytes[offset + 1],
                            r = bytes[offset + 2],
                            a = bytesPerPixel == 4 ? bytes[offset + 3] : 255;
                        offset += bytesPerPixel;
                        for (int index = 0; index < repeat; index++)
                            add(b, g, r, a);
                    }
                    else
                    {
                        if ((long)count + repeat > pixelTotal) return null;
                        for (int index = 0; index < repeat && count < pixelTotal;
                            index++)
                        {
                            if (offset + bytesPerPixel > bytes.Length) return null;
                            int b = bytes[offset], g = bytes[offset + 1],
                                r = bytes[offset + 2],
                                a = bytesPerPixel == 4 ? bytes[offset + 3] : 255;
                            offset += bytesPerPixel;
                            add(b, g, r, a);
                        }
                    }
                }
                if (count != pixelTotal || alphaSum <= 0) return null;
                int rr = (int)Math.Round((double)red / alphaSum);
                int gg = (int)Math.Round((double)green / alphaSum);
                int bb = (int)Math.Round((double)blue / alphaSum);
                List<int> depthColors = new List<int>();
                List<int> depthAlphas = new List<int>();
                // Scrap Mechanic water colors are narrow vertical lookup
                // textures. Preserve their shallow-to-deep displayed rows so the offline
                // compositor can sample the installed shallow/deep color and
                // alpha instead of collapsing the complete shader input into
                // one muddy average swatch.
                if (height >= 16 && height <= 4096 && width <= 64)
                {
                    for (int row = 0; row < height; row++)
                    {
                        if (rowPixels[row] != width) return null;
                        int rowR = (int)Math.Round((double)rowRed[row] / width);
                        int rowG = (int)Math.Round((double)rowGreen[row] / width);
                        int rowB = (int)Math.Round((double)rowBlue[row] / width);
                        int rowA = (int)Math.Round((double)rowAlpha[row] / width);
                        depthColors.Add(
                            Math.Max(0, Math.Min(255, rowR)) << 16 |
                            Math.Max(0, Math.Min(255, rowG)) << 8 |
                            Math.Max(0, Math.Min(255, rowB)));
                        depthAlphas.Add(Math.Max(0, Math.Min(255, rowA)));
                    }
                }
                return new TextureSwatch
                {
                    Color = String.Format(CultureInfo.InvariantCulture,
                        "#{0:x2}{1:x2}{2:x2}", Math.Max(0, Math.Min(255, rr)),
                        Math.Max(0, Math.Min(255, gg)),
                        Math.Max(0, Math.Min(255, bb))),
                    Opacity = Math.Round(Math.Max(.05, Math.Min(1,
                        (double)alphaSum / (pixelTotal * 255.0))), 4),
                    DepthColors = depthColors,
                    DepthAlphas = depthAlphas
                };
            }
            catch { return null; }
        }

        private static Dictionary<string, string> DefaultColors(
            IDictionary<string, object> item)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, object> pair in Object(item,
                "defaultColors"))
            {
                if (String.IsNullOrWhiteSpace(pair.Key)) continue;
                string color = FirstColor(pair.Value);
                if (!String.IsNullOrWhiteSpace(color)) result[pair.Key] = color;
            }
            return result;
        }

        private static string FirstColor(object value)
        {
            string scalar = value as string;
            if (scalar != null) return NormalizeColor(scalar);
            IEnumerable values = value as IEnumerable;
            if (values == null) return String.Empty;
            foreach (object candidate in values)
            {
                string color = NormalizeColor(Convert.ToString(candidate,
                    CultureInfo.InvariantCulture));
                if (!String.IsNullOrWhiteSpace(color)) return color;
            }
            return String.Empty;
        }

        private static List<string> Colors(IDictionary<string, object> item,
            string key)
        {
            object raw;
            if (item == null || !item.TryGetValue(key, out raw) || raw == null)
                return new List<string>();
            string scalar = raw as string;
            IEnumerable values = scalar == null ? raw as IEnumerable :
                new[] { scalar };
            if (values == null) return new List<string>();
            return values.Cast<object>().Select(value => NormalizeColor(
                    Convert.ToString(value, CultureInfo.InvariantCulture)))
                .Where(value => !String.IsNullOrWhiteSpace(value))
                .ToList();
        }

        private void ReadRenderable(string path, ref string model, ref string poseModel,
            ref string diffuse, ref string asg, ref string normal,
            ref string material, ref bool alpha, ref double width,
            ref double depth, ref double height, ref double centerX,
            ref double centerY, ref double centerZ, ref bool hasBoundsCenter,
            IList<RenderableSubmesh> output, string kind)
        {
            Dictionary<string, object> root = ReadJson(path);
            ReadRenderable(root, ref model, ref poseModel, ref diffuse, ref asg, ref normal,
                ref material, ref alpha, ref width, ref depth, ref height,
                ref centerX, ref centerY, ref centerZ, ref hasBoundsCenter,
                output, kind);
        }

        private void ReadRenderable(Dictionary<string, object> root,
            ref string model, ref string poseModel, ref string diffuse, ref string asg,
            ref string normal, ref string material, ref bool alpha,
            ref double width, ref double depth, ref double height,
            ref double centerX, ref double centerY, ref double centerZ,
            ref bool hasBoundsCenter,
            IList<RenderableSubmesh> output, string kind)
        {
            List<Dictionary<string, object>> lods = Objects(root, "lodList");
            // Native parts are shown only at close range. The last LOD can be
            // a four-triangle silhouette (e.g. scrap roofs), not the part's
            // inspectable geometry. High-quality structures request their detailed LOD.
            IEnumerable<Dictionary<string, object>> preferred = (kind == "SHAPE_PART" || kind == "ASSET_DETAIL")
                ? lods.AsEnumerable() : lods.AsEnumerable().Reverse();
            Dictionary<string, object> lod = preferred
                .FirstOrDefault(value => IsSupportedVisibleLod(value)) ??
                preferred.FirstOrDefault(value =>
                    IsSupportedLod(value)) ?? lods.LastOrDefault(value =>
                    !String.IsNullOrWhiteSpace(Text(value, "mesh")));
            if (lod != null)
            {
                model = ResolveToken(Text(lod, "mesh"));
                poseModel = ResolveToken(Text(lod, "pose0"));
                Dictionary<string, object> submeshes = Object(lod, "subMeshMap");
                foreach (KeyValuePair<string, object> pair in submeshes)
                {
                    Dictionary<string, object> entry = pair.Value as
                        Dictionary<string, object>;
                    if (entry == null) continue;
                    string candidateMaterial = Text(entry, "material");
                    List<string> textures = Strings(entry, "textureList");
                    Dictionary<string, object> textureMap = Object(entry, "textures");
                    string candidateDiffuse = textures.Count > 0
                        ? textures[0] : Text(textureMap, "diffuse");
                    string candidateAsg = textures.Count > 1
                        ? textures[1] : Text(textureMap, "asg");
                    string candidateNormal = textures.Count > 2
                        ? textures[2] : Text(textureMap, "normalMap");
                    if (String.IsNullOrWhiteSpace(diffuse))
                        diffuse = ResolveToken(candidateDiffuse);
                    if (String.IsNullOrWhiteSpace(asg))
                        asg = ResolveToken(candidateAsg);
                    if (String.IsNullOrWhiteSpace(normal))
                        normal = ResolveToken(candidateNormal);
                    if (String.IsNullOrWhiteSpace(material))
                        material = candidateMaterial;
                    string candidateMode = RenderMode(candidateMaterial, kind);
                    bool candidateAlpha = String.Equals(candidateMode, "CUTOUT",
                        StringComparison.Ordinal);
                    alpha |= candidateAlpha;
                    Dictionary<string, object> custom = Object(entry, "custom");
                    bool hidden = Boolean(entry, "hidden", false);
                    output.Add(new RenderableSubmesh
                    {
                        Name = pair.Key,
                        Material = candidateMaterial,
                        Flow = SurfaceFlow(candidateMaterial, kind, custom, textureMap, candidateDiffuse),
                        Diffuse = ResolveToken(candidateDiffuse),
                        Asg = ResolveToken(String.IsNullOrEmpty(candidateAsg) ? Text(textureMap, "ags") : candidateAsg),
                        Normal = ResolveToken(candidateNormal),
                        DetailNormal = ResolveToken(textures.Count > 3 ? textures[3] :
                            Text(textureMap, "normalDetail")),
                        ColorChannel = Text(custom, "color"),
                        MetalProfile = Text(custom, "metalProfile"),
                        Alpha = candidateAlpha,
                        RenderMode = candidateMode,
                        VisualRole = IsEffectOnlyMaterial(candidateMaterial) ?
                            "EFFECT_ONLY" : "SURFACE",
                        TextureTiling = (Vector(custom, "textureTiling").Length > 0 ?
                            Vector(custom, "textureTiling") : Vector(entry, "textureTiling")).ToList(),
                        Hidden = hidden
                    });
                }
                int orderedIndex = 0;
                foreach (Dictionary<string, object> entry in Objects(lod,
                    "subMeshList"))
                {
                    string candidateMaterial = Text(entry, "material");
                    List<string> textures = Strings(entry, "textureList");
                    Dictionary<string, object> textureMap = Object(entry,
                        "textures");
                    string candidateDiffuse = textures.Count > 0 ? textures[0] :
                        Text(textureMap, "diffuse");
                    string candidateAsg = textures.Count > 1 ? textures[1] :
                        Text(textureMap, "asg");
                    string candidateNormal = textures.Count > 2 ? textures[2] :
                        Text(textureMap, "normalMap");
                    if (String.IsNullOrWhiteSpace(diffuse))
                        diffuse = ResolveToken(candidateDiffuse);
                    if (String.IsNullOrWhiteSpace(asg))
                        asg = ResolveToken(candidateAsg);
                    if (String.IsNullOrWhiteSpace(normal))
                        normal = ResolveToken(candidateNormal);
                    if (String.IsNullOrWhiteSpace(material))
                        material = candidateMaterial;
                    string candidateMode = RenderMode(candidateMaterial, kind);
                    bool candidateAlpha = String.Equals(candidateMode, "CUTOUT",
                        StringComparison.Ordinal);
                    alpha |= candidateAlpha;
                    Dictionary<string, object> custom = Object(entry, "custom");
                    bool hidden = Boolean(entry, "hidden", false);
                    // idx names the model material slot; list order is not authoritative.
                    double declaredSlot = Number(entry, "idx", orderedIndex);
                    int slot = declaredSlot >= 0 && declaredSlot <= 65535 &&
                        declaredSlot == Math.Floor(declaredSlot) ? (int)declaredSlot : orderedIndex;
                    if (slot < 0 || slot > 65535) slot = orderedIndex;
                    output.Add(new RenderableSubmesh
                    {
                        Index = slot,
                        Name = "submesh-" + slot.ToString(
                            CultureInfo.InvariantCulture),
                        Material = candidateMaterial,
                        Flow = SurfaceFlow(candidateMaterial, kind, custom, textureMap, candidateDiffuse),
                        Diffuse = ResolveToken(candidateDiffuse),
                        Asg = ResolveToken(String.IsNullOrEmpty(candidateAsg) ? Text(textureMap, "ags") : candidateAsg),
                        Normal = ResolveToken(candidateNormal),
                        DetailNormal = ResolveToken(textures.Count > 3 ? textures[3] :
                            Text(textureMap, "normalDetail")),
                        ColorChannel = Text(custom, "color"),
                        MetalProfile = Text(custom, "metalProfile"),
                        Alpha = candidateAlpha,
                        RenderMode = candidateMode,
                        VisualRole = IsEffectOnlyMaterial(candidateMaterial) ?
                            "EFFECT_ONLY" : "SURFACE",
                        TextureTiling = (Vector(custom, "textureTiling").Length > 0 ?
                            Vector(custom, "textureTiling") : Vector(entry, "textureTiling")).ToList(),
                        Hidden = hidden
                    });
                    orderedIndex++;
                }
            }
            Dictionary<string, object> box = Object(root, "occluderBox");
            double[] size = Vector(box, "size");
            if (size.Length == 3)
            {
                width = Math.Abs(size[0]); height = Math.Abs(size[1]);
                depth = Math.Abs(size[2]);
                double[] center = Vector(box, "center");
                if (center.Length == 3)
                {
                    centerX = center[0]; centerY = center[1];
                    centerZ = center[2]; hasBoundsCenter = true;
                }
            }
            List<double[]> corners = Vectors(root, "occluderCorners");
            if (corners.Count > 1)
            {
                double minX = corners.Min(v => v[0]);
                double maxX = corners.Max(v => v[0]);
                double minY = corners.Min(v => v[1]);
                double maxY = corners.Max(v => v[1]);
                double minZ = corners.Min(v => v[2]);
                double maxZ = corners.Max(v => v[2]);
                width = maxX - minX; height = maxY - minY;
                depth = maxZ - minZ;
                centerX = (minX + maxX) * .5;
                centerY = (minY + maxY) * .5;
                centerZ = (minZ + maxZ) * .5;
                hasBoundsCenter = true;
            }
        }

        private bool IsSupportedLod(IDictionary<string, object> lod)
        {
            string candidate = ResolveToken(Text(lod, "mesh"));
            string extension = Path.GetExtension(candidate ?? String.Empty);
            return InputExists(candidate) &&
                (String.Equals(extension, ".fbx",
                    StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(extension, ".dae",
                    StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(extension, ".mesh",
                    StringComparison.OrdinalIgnoreCase));
        }

        private bool IsSupportedVisibleLod(IDictionary<string, object> lod)
        {
            if (!IsSupportedLod(lod)) return false;
            string candidate = ResolveToken(Text(lod, "mesh"));
            if (IsInvisibleModelPath(candidate)) return false;
            List<Dictionary<string, object>> entries = Object(lod,
                "subMeshMap").Values.OfType<Dictionary<string, object>>()
                .Concat(Objects(lod, "subMeshList")).ToList();
            return entries.Count == 0 || entries.Any(entry =>
                !Boolean(entry, "hidden", false) &&
                !IsEditorOnlyMaterial(Text(entry, "material")) &&
                !IsEffectOnlyMaterial(Text(entry, "material")));
        }

        private static bool IsInvisibleRenderable(string model,
            IList<RenderableSubmesh> submeshes)
        {
            if (IsInvisibleModelPath(model)) return true;
            return submeshes != null && submeshes.Count > 0 &&
                submeshes.All(value => value.Hidden ||
                    IsEditorOnlyMaterial(value.Material) ||
                    IsEffectOnlyMaterial(value.Material));
        }

        private static bool IsInvisibleModelPath(string path)
        {
            string normalized = (path ?? String.Empty).Replace('/', '\\')
                .ToLowerInvariant();
            string file = Path.GetFileNameWithoutExtension(normalized) ??
                String.Empty;
            return normalized.Contains("\\mesh\\invisible\\") ||
                normalized.Contains("\\renderable\\invisible\\") ||
                file.StartsWith("obj_invisible", StringComparison.Ordinal) ||
                file.StartsWith("env_invisible", StringComparison.Ordinal);
        }

        private static bool IsEditorOnlyMaterial(string material)
        {
            string normalized = (material ?? String.Empty).Replace("_", "")
                .Replace(" ", "").ToLowerInvariant();
            return normalized == "editorcollider" ||
                normalized.StartsWith("editortransformtool",
                    StringComparison.Ordinal);
        }

        internal static bool IsEffectOnlyMaterial(string material)
        {
            string normalized = (material ?? String.Empty).Replace("_", "")
                .Replace(" ", "").ToLowerInvariant();
            // These are translucent volumes/flares authored for the real-time
            // renderer. They are not physical structure surfaces and their
            // long cones can be hundreds of times larger than the lamp body.
            // Do not match LightCap: those are physical emissive surfaces.
            return normalized.Contains("lightcone") ||
                normalized.Contains("lightflare") ||
                normalized.StartsWith("laserlight", StringComparison.Ordinal) ||
                normalized.Contains("plasmadrillbeam");
        }

        private string AddRoute(string id, string slot, string path,
            string[] extensions)
        {
            if (String.IsNullOrWhiteSpace(path) || !InputExists(path))
                return String.Empty;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (!extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                return String.Empty;
            string route = "world-asset/" + id + "/" + slot + extension;
            if (!routes.ContainsKey(route)) routes.Add(route, Path.GetFullPath(path));
            return route;
        }

        private bool MaterialUsesSurfaceLighting(string kind, string material)
        {
            Dictionary<string, object> registry = MaterialRegistry(kind);
            if (registry == null) return true;
            Dictionary<string, object> entry = registry.FirstOrDefault(pair =>
                String.Equals(pair.Key, material, StringComparison.OrdinalIgnoreCase))
                .Value as Dictionary<string, object>;
            string pass = Text(entry, "pass");
            if (String.Equals(pass, "UNLIT", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(pass, "BACKGROUND", StringComparison.OrdinalIgnoreCase))
                return false;
            // These surfaces already encode light/mat-cap or glow response.
            // Preserve them instead of applying a second diffuse light pass.
            return !Strings(entry, "defines").Any(flag =>
                flag.StartsWith("PS_LIGHT_CAP", StringComparison.Ordinal) ||
                flag.StartsWith("PS_MAT_CAP", StringComparison.Ordinal) ||
                flag.StartsWith("PS_EMISSIVE", StringComparison.Ordinal));
        }

        // Effects use the same native material/submesh reader, but their mesh
        // units and animation belong to the effect runtime, not physical parts.
        internal static WorldAssetCatalog ForEffects(string root)
        {
            var catalog = new WorldAssetCatalog(root);
            catalog.assetMaterials = catalog.ReadJson(Path.Combine(root, "Data", "Render", "Materials", "asset_materials.json"));
            catalog.partMaterials = catalog.ReadJson(Path.Combine(root, "Data", "Render", "Materials", "part_materials.json"));
            return catalog;
        }
        internal MapWorldAssetDefinition EffectRenderable(string token)
        {
            string path = ResolveToken(token);
            if (String.IsNullOrEmpty(path) || !InputExists(path)) throw new InvalidDataException("Effect renderable is missing.");
            string hash = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(path)).Substring(0, 32);
            string uuid = new Guid(hash).ToString();
            var definition = AddDefinition(new Dictionary<string, object> {
                { "uuid", uuid }, { "name", Path.GetFileNameWithoutExtension(path) }, { "renderable", token }
            }, "SHAPE_PART", "WORLD EFFECT", path, null);
            if (definition == null || !definition.MeshSupported) throw new InvalidDataException("Effect renderable has no supported mesh.");
            definition.SourceKind = "EFFECT";
            return definition;
        }

        private int MaterialUvChannel(string kind, string material, string flag)
        {
            // Shader declarations select each texture's coordinates independently.
            // Do not infer this from names or overwrite the model's trim UVs.
            Dictionary<string, object> registry = MaterialRegistry(kind);
            if (registry == null || String.IsNullOrWhiteSpace(material)) return 0;
            KeyValuePair<string, object> entry = registry.FirstOrDefault(pair =>
                String.Equals(pair.Key, material, StringComparison.OrdinalIgnoreCase));
            return Strings(entry.Value as Dictionary<string, object>, "defines")
                .Contains(flag) ? 1 : 0;
        }

        private Dictionary<string, object> MaterialRegistry(string kind)
        {
            if (kind == "SHAPE_BLOCK") return blockMaterials;
            if (kind == "SHAPE_WEDGE") return wedgeMaterials;
            return (kind ?? String.Empty).StartsWith("SHAPE_", StringComparison.Ordinal)
                ? partMaterials : assetMaterials;
        }

        private Dictionary<string, object> ReadJson(string path)
        {
            Dictionary<string, object> cached;
            if (buildInputs != null && buildInputs.Json.TryGetValue(path, out cached))
            {
                // Fingerprint multiplicity/order is part of the existing
                // catalog contract even when parsing is shared.
                fingerprintParts.Add(Identity(path));
                return cached;
            }
            FileInfo info = InputInfo(path);
            if (!info.Exists || info.Length <= 0 || info.Length > MaximumJsonBytes)
                throw new InvalidDataException(
                    "An installed world-asset JSON file has an unsafe size: " + path);
            string content;
            using (MemoryStream stream = new MemoryStream(ReadInputBytes(path), false))
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, true))
                content = reader.ReadToEnd();
            Dictionary<string, object> value = OfflineTemplateJson.Read(StripComments(content));
            if (value == null)
                throw new InvalidDataException(
                    "An installed world-asset JSON file is malformed: " + path);
            fingerprintParts.Add(Identity(path));
            if (buildInputs != null) buildInputs.Json.Add(path, value);
            return value;
        }

        internal static string StripComments(string value)
        {
            StringBuilder result = new StringBuilder(value == null ? 0 : value.Length);
            bool quoted = false, escaped = false, line = false, block = false;
            for (int index = 0; index < (value ?? String.Empty).Length; index++)
            {
                char current = value[index];
                char next = index + 1 < value.Length ? value[index + 1] : '\0';
                if (line)
                {
                    if (current == '\r' || current == '\n')
                    { line = false; result.Append(current); }
                    continue;
                }
                if (block)
                {
                    if (current == '*' && next == '/') { block = false; index++; }
                    else if (current == '\r' || current == '\n') result.Append(current);
                    continue;
                }
                if (!quoted && current == '/' && next == '/')
                { line = true; index++; continue; }
                if (!quoted && current == '/' && next == '*')
                { block = true; index++; continue; }
                result.Append(current);
                if (quoted)
                {
                    if (escaped) escaped = false;
                    else if (current == '\\') escaped = true;
                    else if (current == '"') quoted = false;
                }
                else if (current == '"') quoted = true;
            }
            if (quoted || block)
                throw new InvalidDataException("An installed JSON comment/string is unterminated.");
            return result.ToString();
        }

        internal string ResolveToken(string token)
        {
            if (String.IsNullOrWhiteSpace(token)) return String.Empty;
            string normalized = token.Replace('/', Path.DirectorySeparatorChar);
            string candidate;
            const string game = "$GAME_DATA/";
            const string survival = "$SURVIVAL_DATA/";
            if (token.StartsWith(game, StringComparison.OrdinalIgnoreCase))
                candidate = Path.Combine(gameRoot, "Data",
                    normalized.Substring(game.Length));
            else if (token.StartsWith(survival, StringComparison.OrdinalIgnoreCase))
                candidate = Path.Combine(gameRoot, "Survival",
                    normalized.Substring(survival.Length));
            else if (Path.IsPathRooted(token)) candidate = token;
            else return String.Empty;
            string full;
            try { full = Path.GetFullPath(candidate); }
            catch { return String.Empty; }
            string prefix = gameRoot + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? full : String.Empty;
        }

        private string ResolveRelative(string relative)
        {
            return ResolveToken("$GAME_DATA/../" + relative);
        }

        private string RelativeToGame(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return String.Empty;
            string full = Path.GetFullPath(path);
            string prefix = gameRoot + Path.DirectorySeparatorChar;
            return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? full.Substring(prefix.Length).Replace('\\', '/') : String.Empty;
        }

        private bool InputExists(string path)
        {
            if (buildInputs == null) return File.Exists(path);
            BuildInputs.FileState file = buildInputs.Observe(path);
            return file != null && file.Exists;
        }

        private FileInfo InputInfo(string path)
        {
            return buildInputs == null ? new FileInfo(path) : buildInputs.Observe(path).Info;
        }

        private byte[] ReadInputBytes(string path)
        {
            return buildInputs == null ? File.ReadAllBytes(path) : buildInputs.ReadBytes(path);
        }

        private string Identity(string path)
        {
            if (buildInputs != null)
            {
                BuildInputs.FileState file = buildInputs.Observe(path);
                return file == null ? "missing" : file.Identity;
            }
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "missing";
            FileInfo info = new FileInfo(path);
            return info.FullName.ToUpperInvariant() + "|" +
                info.Length.ToString(CultureInfo.InvariantCulture) + "|" +
                info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
        }

        // The registry's editor categories can describe a whole tile set,
        // or how an item is collected, rather than what it represents.
        // Keep this separate from physical bounds and material selection.
        private static string DisplayFamily(string kind, string categories, string name,
            string source, Dictionary<string, object> item, string fallback)
        {
            if (kind == "ASSET" && String.Equals(Path.GetFileName(source),
                "Minidungeon.assetset", StringComparison.OrdinalIgnoreCase))
            {
                string key = name.Replace(' ', '_').ToLowerInvariant();
                if (key.StartsWith("env_minidungeon_root", StringComparison.Ordinal) &&
                    String.Equals(Text(Object(item, "physics"), "material"), "Wood",
                        StringComparison.OrdinalIgnoreCase)) return "vegetation";
                if ((key.StartsWith("minidungeon_", StringComparison.Ordinal) ||
                     key.StartsWith("modular_frame_", StringComparison.Ordinal)) &&
                    !key.Contains("rock") && !key.Contains("stone") && !key.Contains("cliff") &&
                    !key.Contains("nature") && !key.Contains("_root")) return "structures";
            }
            if (kind != "HARVESTABLE") return fallback;
            var script = Object(item, "script");
            string behavior = Text(script, "class");
            string material = Text(item, "material");
            if (behavior == "CrystalHarvestable" || behavior == "BlowupHarvestable" &&
                (material == "HVS_Matrixium" || material == "HVS_Disconite"))
                return "rocks";
            if (behavior == "GenericDropHarvestable")
            {
                var drop = Object(Object(script, "data"), "genericDropHarvestable");
                string loot = Text(drop, "lootSource"), product = Text(drop, "harvestShape");
                if (loot.StartsWith("lootsource_mineral_", StringComparison.Ordinal) ||
                    loot == "lootsource_tier2" || loot == "lootsource_mud" ||
                    product == "obj_harvest_quartz" || product == "obj_harvest_lemonium")
                    return "rocks";
            }
            if (String.Equals(categories, "HVS/GasPotato", StringComparison.OrdinalIgnoreCase) ||
                String.Equals(categories, "HVS/Fillers", StringComparison.OrdinalIgnoreCase) &&
                (String.Equals(material, "Foilage", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(material, "Foliage", StringComparison.OrdinalIgnoreCase)))
                return "vegetation";
            return fallback;
        }

        private static string Family(string kind, string categories, string name)
        {
            // The installed Minidungeon set is incorrectly tagged Type/Rocks.
            // Its manufactured pieces must follow Structures visibility.
            // Keep genuinely named rocks/nature in their normal layer.
            string assetName = (name ?? "").ToLowerInvariant();
            if (kind == "ASSET" && assetName.StartsWith("env_minidungeon_") &&
                !assetName.Contains("rock") && !assetName.Contains("stone") &&
                !assetName.Contains("cliff") && !assetName.Contains("nature") &&
                !assetName.Contains("_root"))
                return "structures";
            string value = ((categories ?? "") + "/" + (name ?? "") + "/" +
                (kind ?? "")).ToLowerInvariant();
            if (kind == "DECAL" || value.Contains("road") || value.Contains("decal"))
                return "roads";
            if (kind == "CLUTTER") return "ground";
            if (value.Contains("tree") || value.Contains("foliage") ||
                value.Contains("plant") || value.Contains("bush") ||
                value.Contains("farmable")) return "vegetation";
            if (value.Contains("rock") || value.Contains("stone") ||
                value.Contains("cliff") || value.Contains("mineral") ||
                value.Contains("amber")) return "rocks";
            return "structures";
        }

        private static void Defaults(string family, ref double width,
            ref double depth, ref double height)
        {
            if (width > 0 && depth > 0 && height > 0) return;
            if (family == "vegetation") { width = 9; depth = 9; height = 16; }
            else if (family == "rocks") { width = 8; depth = 8; height = 6; }
            else if (family == "roads") { width = 6; depth = 6; height = .2; }
            else if (family == "ground") { width = 1; depth = 1; height = 1; }
            else { width = 8; depth = 8; height = 8; }
        }

        private static string HumanName(string value, string fallback)
        {
            if (String.IsNullOrWhiteSpace(value)) return fallback + " OBJECT";
            string text = value.Replace('_', ' ').Trim();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant());
        }

        private static string NormalizeUuid(string value)
        {
            Guid uuid;
            return Guid.TryParse(value, out uuid)
                ? uuid.ToString("D").ToLowerInvariant() : String.Empty;
        }

        internal static Dictionary<string, object> Object(
            IDictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value)
                ? value as Dictionary<string, object> ??
                    new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        }

        internal static List<Dictionary<string, object>> Objects(
            IDictionary<string, object> source, string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return new List<Dictionary<string, object>>();
            IDictionary<string, object> dictionary = value as
                IDictionary<string, object>;
            if (dictionary != null)
                return dictionary.Values.OfType<Dictionary<string, object>>().ToList();
            IEnumerable enumerable = value as IEnumerable;
            return enumerable == null ? new List<Dictionary<string, object>>() :
                enumerable.Cast<object>().OfType<Dictionary<string, object>>().ToList();
        }

        internal static string Text(IDictionary<string, object> source, string key)
        {
            object value;
            return source != null && source.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture) : String.Empty;
        }

        internal static bool Boolean(IDictionary<string, object> source,
            string key, bool fallback)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return fallback;
            bool result;
            return bool.TryParse(Convert.ToString(value,
                CultureInfo.InvariantCulture), out result) ? result : fallback;
        }

        private static double Number(IDictionary<string, object> source,
            string key, double fallback)
        {
            object raw;
            if (source == null || !source.TryGetValue(key, out raw) || raw == null)
                return fallback;
            double value;
            return Double.TryParse(Convert.ToString(raw,
                CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) &&
                WorldMapUtilities.IsFinite(value) ? value : fallback;
        }

        internal static List<string> Strings(IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return new List<string>();
            IEnumerable enumerable = value as IEnumerable;
            return value is string || enumerable == null ? new List<string>() :
                enumerable.Cast<object>().Select(item => Convert.ToString(item,
                    CultureInfo.InvariantCulture)).Where(item =>
                        !String.IsNullOrWhiteSpace(item)).ToList();
        }

        internal static double[] Vector(IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return new double[0];
            string text = value as string;
            if (text != null)
            {
                string[] fields = text.Split(new[] { ' ', '\t', '\r', '\n', ',' },
                    StringSplitOptions.RemoveEmptyEntries);
                double[] parsed = new double[fields.Length];
                for (int index = 0; index < fields.Length; index++)
                    if (!Double.TryParse(fields[index], NumberStyles.Float,
                            CultureInfo.InvariantCulture, out parsed[index]) ||
                        !WorldMapUtilities.IsFinite(parsed[index]))
                        return new double[0];
                return parsed;
            }
            IEnumerable enumerable = value as IEnumerable;
            if (enumerable == null) return new double[0];
            try
            {
                double[] parsed = enumerable.Cast<object>().Select(item =>
                    Convert.ToDouble(item, CultureInfo.InvariantCulture)).ToArray();
                return parsed.All(WorldMapUtilities.IsFinite) ? parsed : new double[0];
            }
            catch { return new double[0]; }
        }

        private static string NormalizeColor(string value)
        {
            string text = (value ?? String.Empty).Trim().TrimStart('#');
            if (text.Length < 6 || !text.Take(6).All(Uri.IsHexDigit))
                return String.Empty;
            return "#" + text.Substring(0, 6).ToLowerInvariant();
        }

        private static List<double[]> Vectors(IDictionary<string, object> source,
            string key)
        {
            object value;
            if (source == null || !source.TryGetValue(key, out value) || value == null)
                return new List<double[]>();
            IEnumerable enumerable = value as IEnumerable;
            return enumerable == null ? new List<double[]>() : enumerable.Cast<object>()
                .Select(item => item as IEnumerable)
                .Where(item => item != null)
                .Select(item => item.Cast<object>().Select(field => Convert.ToDouble(
                    field, CultureInfo.InvariantCulture)).ToArray())
                .Where(item => item.Length == 3).ToList();
        }
    }
}
