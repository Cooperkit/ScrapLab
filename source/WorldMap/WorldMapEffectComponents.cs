using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ScrapLab.WorldMap
{
    // Typed native compositions. Resources remain installed, session-allowlisted
    // files; descriptors contain no executable scripts or absolute paths.
    internal sealed class WorldMapEffectComponents
    {
        private readonly string root;
        private readonly Dictionary<string, string> routes;
        private readonly WorldAssetCatalog assets;
        internal readonly Dictionary<string, object> Resources = new Dictionary<string, object>();
        internal readonly List<object> Coverage = new List<object>();
        internal WorldMapEffectComponents(string gameRoot, Dictionary<string, string> files)
        { root = Path.GetFullPath(gameRoot); routes = files; assets = WorldAssetCatalog.ForEffects(root); }
        internal void Record(string effect, string id, string kind, string status, string reason)
        { Coverage.Add(new { Effect = effect, Id = id, Kind = kind, Status = status, Reason = reason }); }
        private static string S(Dictionary<string, object> d, string key) { return WorldAssetCatalog.Text(d, key); }
        private static Dictionary<string, object> O(Dictionary<string, object> d, string key) { return WorldAssetCatalog.Object(d, key); }
        private static object V(Dictionary<string, object> d, string key, object fallback)
        { object value; return d.TryGetValue(key, out value) ? value : fallback; }
        private string Resolve(string token)
        {
            if (String.IsNullOrWhiteSpace(token)) return null;
            string path = token.Replace("$GAME_DATA", Path.Combine(root, "Data")).Replace("$SURVIVAL_DATA", Path.Combine(root, "Survival")).Replace('/', Path.DirectorySeparatorChar);
            if (!Path.IsPathRooted(path)) path = Path.Combine(root, "Data", "Particles", path);
            path = Path.GetFullPath(path);
            return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
        }
        private string Resource(string token, bool texture)
        {
            string path = Resolve(token); if (path == null) throw new InvalidDataException("Missing installed effect resource: " + token);
            var file = new FileInfo(path); string ext = file.Extension.ToLowerInvariant();
            if (!(texture ? new[] { ".tga", ".png" } : new[] { ".fbx", ".mesh" }).Contains(ext) || file.Length > 32 * 1024 * 1024) throw new InvalidDataException("Unsupported effect resource format/size");
            string route = "world-effect/" + WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(path + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks)).Substring(0, 24) + ext;
            routes[route] = path; AddResource(route, path, texture); return route;
        }
        internal string EmissionMesh(Dictionary<string, object> emitter)
        {
            if (S(emitter, "type") != "mesh") return null;
            string token = S(emitter, "emission_mesh");
            string path = Resolve(token);
            if (path == null || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                new FileInfo(path).Length > 2 * 1024 * 1024)
                return "Missing or oversized emission surface";
            emitter["emission_mesh"] = Resource(token, false);
            return null;
        }
        private void AddResource(string route, string path, bool texture)
        {
            long bytes = new FileInfo(path).Length; int width = 0, height = 0;
            if (texture && String.Equals(Path.GetExtension(path), ".tga", StringComparison.OrdinalIgnoreCase))
            {
                using (var file = File.OpenRead(path)) { byte[] h = new byte[18]; if (file.Read(h, 0, 18) != 18) throw new InvalidDataException("Truncated effect texture"); width = h[12] | h[13] << 8; height = h[14] | h[15] << 8; }
            }
            else if (texture && String.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            {
                using (var file = File.OpenRead(path)) { byte[] h = new byte[24]; if (file.Read(h, 0, 24) != 24 || h[0] != 137 || h[1] != 80 || h[2] != 78 || h[3] != 71) throw new InvalidDataException("Invalid effect PNG"); width = h[16] << 24 | h[17] << 16 | h[18] << 8 | h[19]; height = h[20] << 24 | h[21] << 16 | h[22] << 8 | h[23]; }
            }
            if (texture) { if (width < 1 || height < 1 || width > 4096 || height > 4096) throw new InvalidDataException("Effect texture exceeds limit"); bytes = (long)width * height * 4; }
            // Geometry reserves a conservative decode expansion until measured.
            var info = new FileInfo(path);
            string identity = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(path.ToLowerInvariant() + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks));
            Resources[route] = new { Identity = identity, Bytes = bytes, Reservation = texture ? (bytes * 7 + 2) / 3 : Math.Max(65536, bytes * 16), Width = width, Height = height, Texture = texture };
        }
        private MapWorldAssetDefinition Renderable(string token)
        {
            string path = Resolve(token); if (path == null) throw new InvalidDataException("Missing effect renderable");
            var definition = assets.EffectRenderable(path);
            foreach (var entry in assets.ResourceRoutes)
            {
                if (Resources.ContainsKey(entry.Key)) continue;
                routes[entry.Key] = entry.Value;
                AddResource(entry.Key, entry.Value, new[] { ".tga", ".png" }.Contains(Path.GetExtension(entry.Value).ToLowerInvariant()));
            }
            return definition;
        }
        // Effect compositions use both name:"...rend" and renderable:["...rend"].
        // Do not interpret variant collections as simultaneous models.
        private static string SingleModel(Dictionary<string, object> child)
        {
            string name = S(child, "name");
            if (name.EndsWith(".rend", StringComparison.OrdinalIgnoreCase)) return name;
            var variants = WorldAssetCatalog.Strings(child, "renderable");
            if (variants.Count == 1 && variants[0].EndsWith(".rend", StringComparison.OrdinalIgnoreCase)) return variants[0];
            throw new InvalidDataException("No single installed renderable");
        }

        private string LaserFog(string token)
        {
            string source = Resolve(token);
            if (source == null || !WorldMapLoopbackServer.IsLaserVolume(source)) return null;
            var info = new FileInfo(source);
            string identity = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(source + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks));
            string route = "world-effect/" + identity.Substring(0, 24) + ".exr";
            routes[route] = source;
            Resources[route] = new { Identity = identity, Bytes = info.Length, Reservation = 2097152,
                Width = 64, Height = 64, Depth = 64, Texture = true };
            return route;
        }

        // Each submesh owns its own named textures. Preserve that association
        // even when the FBX materials are in a different order from the .rend.
        private object[] SurfaceSlots(string token)
        {
            var model = WorldMapEffectCatalog.Read(Resolve(token));
            var lod = WorldAssetCatalog.Objects(model, "lodList").FirstOrDefault();
            if (lod == null) return new object[0];
            var entries = O(lod, "subMeshMap").ToList();
            int index = 0;
            foreach (var item in WorldAssetCatalog.Objects(lod, "subMeshList"))
                entries.Add(new KeyValuePair<string, object>("submesh-" + (index++).ToString(CultureInfo.InvariantCulture), item));
            var result = new List<object>();
            foreach (var kv in entries.Take(64))
            {
                var entry = kv.Value as Dictionary<string, object>;
                if (entry == null) continue;
                var textures = O(entry, "textures");
                var slots = new Dictionary<string, string>();
                foreach (var key in new[] { "laser", "laserMask", "laserRefraction", "laserFog", "lightCap", "matCap", "mapCap", "mapCapMasked", "scrollMap", "flowMap", "translucent", "fbdrf", "ags", "dissolve" })
                {
                    if (key == "translucent" && S(entry, "material") != "AsgTranslucent_scroll") continue;
                    string path = S(textures, key);
                    if (String.IsNullOrEmpty(path)) continue;
                    string route = key == "laserFog" ? LaserFog(path) : Resource(path, true);
                    if (!String.IsNullOrEmpty(route)) slots[key] = route;
                }
                // The normal static-asset route intentionally excludes these
                // volumes. A confirmed effect owns the alpha profile instead.
                if (S(entry, "material") == "LightCone")
                {
                    var profile = WorldAssetCatalog.Strings(entry, "textureList").FirstOrDefault();
                    if (String.IsNullOrWhiteSpace(profile)) profile = S(textures, "diffuse");
                    if (!String.IsNullOrWhiteSpace(profile)) slots["cone"] = Resource(profile, true);
                }
                result.Add(new { name = kv.Key, material = S(entry, "material"), custom = O(entry, "custom"), textures = slots });
            }
            return result.ToArray();
        }
        private Dictionary<string, object> Common(string id, string kind, Dictionary<string, object> effect, Dictionary<string, object> child)
        {
            return new Dictionary<string, object> {
                { "id", id }, { "kind", kind }, { "defaults", O(effect, "parameterList") },
                { "curves", O(effect, "parameterCurves") }, { "offset", V(child, "offset", new double[3]) },
                { "rotation", V(child, "rotation", new double[3]) }, { "direction", V(child, "direction", new double[] { 0, 0, 1 }) },
                { "scale", V(child, "offsetScale", new double[] { 1, 1, 1 }) }, { "delay", V(child, "delay", 0) }
            };
        }
        internal void CompileChild(string name, int index, Dictionary<string, object> effect, Dictionary<string, object> child, List<object> output)
        {
            string kind = S(child, "type"), id = index.ToString(CultureInfo.InvariantCulture);
            try
            {
                var descriptor = Common(id, kind, effect, child);
                if (kind == "renderable")
                {
                    // Quest renderables inherit the saved tile's eligibility
                    // at placement time, including the parent prefab's flags.
                    string model = SingleModel(child);
                    descriptor["asset"] = Renderable(model);
                    descriptor["slots"] = SurfaceSlots(model);
                    descriptor["color"] = V(child, "renderableColor", new double[] { 1, 1, 1, 1 });
                    var track = O(O(child, "tracknodes"), "track");
                    if (WorldAssetCatalog.Objects(track, "track").Any()) descriptor["motion"] = track;
                }
                else if (kind == "pointLight" || kind == "spotLight" || kind == "ambientLight") descriptor["settings"] = child;
                else if (kind == "decal")
                {
                    bool supported = OfflineEffectDecals.StaticChild(child);
                    Record(name, id, kind, supported ? "supported" : "conditional", supported ?
                        "projected by the installed decal atlas on eligible static anchors" : "dynamic decal or variant");
                    return;
                }
                else { Record(name, id, kind, "excluded", kind == "audio" ? "native audio middleware is not replayed by the offline visual map" : "no persistent visual renderer"); return; }
                output.Add(descriptor); Record(name, id, kind, "supported", kind=="ambientLight" ?
                    "indexed in optional environment lighting" : kind.EndsWith("Light", StringComparison.Ordinal) ? "bounded surface light; optional local scattering" : "native renderable");
            }
            catch (Exception error) { if (!(error is IOException || error is ArgumentException || error is InvalidDataException)) throw; Record(name, id, kind, "missing-resource", error.Message); }
        }
        internal void CompileMesh(string name, string id, Dictionary<string, object> effect, Dictionary<string, object> child, Dictionary<string, object> source, List<object> output)
        {
            try
            {
                if (WorldAssetCatalog.Boolean(source, "hidden", false)) { Record(name, id, "mesh", "excluded", "hidden emitter"); return; }
                if (!source.ContainsKey("birth") && S(source, "emission_mode") == "burst" && WorldMapEffectCatalog.Number(source, "repeat_delay", 0) <= 0) { Record(name, id, "mesh", "conditional", "event-only emitter"); return; }
                string collision = S(source, "collision");
                if (!new[] { "", "none", "die", "bounce" }.Contains(collision))
                { Record(name, id, "mesh", "unsupported", "collision simulation: " + collision); return; }
                if (source.ContainsKey("sub")) { Record(name, id, "mesh", "unsupported", "sub-emitter simulation"); return; }
                foreach (var op in WorldAssetCatalog.Objects(source, "effects"))
                    if (WorldAssetCatalog.Boolean(op, "toggle", true) && !new[] { "Color", "Scale", "Velocity", "Cutoff", "TextureAnimator", "CameraDistanceFade", "Pose", "RotationOverTime" }.Contains(S(op, "name"))) throw new InvalidDataException("Unsupported mesh operation: " + S(op, "name"));
                var descriptor = Common(id, "mesh", effect, child); var emitter = new Dictionary<string, object>(source);
                emitter.Remove("collision_mesh");
                string missing = EmissionMesh(emitter);
                if (missing != null) throw new InvalidDataException(missing);
                MapWorldAssetDefinition asset = null; Dictionary<string, object> custom = new Dictionary<string, object>();
                if (!String.IsNullOrWhiteSpace(S(source, "renderable")))
                {
                    asset = Renderable(S(source, "renderable"));
                    var rend = WorldMapEffectCatalog.Read(Resolve(S(source, "renderable")));
                    var lod = WorldAssetCatalog.Objects(rend, "lodList").FirstOrDefault();
                    var sub = lod == null ? null : WorldAssetCatalog.Objects(lod, "subMeshList").FirstOrDefault();
                    if (sub != null) custom = O(sub, "custom");
                    descriptor["slots"] = SurfaceSlots(S(source, "renderable"));
                    // Some single-pose compositions label the only curve as slot 2.
                    // A multi-pose composition always uses the explicit slot number.
                    string[] poses = new string[3];
                    if (lod != null)
                    {
                        foreach (var op in WorldAssetCatalog.Objects(source, "effects"))
                        {
                            if (S(op, "name") != "Pose" || !WorldAssetCatalog.Boolean(op, "toggle", true)) continue;
                            // A particle preset may retain its editor curve after
                            // switching to an atlas-only mesh with no pose channels.
                            if (!lod.ContainsKey("pose0") && !lod.ContainsKey("pose1") && !lod.ContainsKey("pose2") &&
                                !asset.Submeshes.Any(s => (s.Material ?? "").IndexOf("pose", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                            int slot = (int)WorldMapEffectCatalog.Number(op, "index", 0);
                            if (slot < 0 || slot >= poses.Length) throw new InvalidDataException("Invalid mesh pose");
                            string posePath = S(lod, "pose" + slot.ToString(CultureInfo.InvariantCulture));
                            if (slot == 0 || (String.IsNullOrEmpty(posePath) && !lod.ContainsKey("pose1") && !lod.ContainsKey("pose2")))
                                poses[slot] = asset.PoseModelRoute;
                            else poses[slot] = Resource(posePath, false);
                            if (String.IsNullOrEmpty(poses[slot])) throw new InvalidDataException("Missing mesh pose");
                        }
                    }
                    descriptor["poses"] = poses;
                }
                else
                {
                    string material = S(source, "material_name"), model = Resource(S(source, "mesh"), false);
                    if (String.IsNullOrEmpty(material) && !String.IsNullOrWhiteSpace(S(source, "mesh_diffuse"))) material = "DifAsgNor";
                    var sub = new MapWorldAssetSubmeshDefinition { Index = 0, Name = "submesh-0", Material = material, RenderMode = "GLASS_BLEND", VisualRole = "SURFACE",
                        DiffuseRoute = String.IsNullOrWhiteSpace(S(source, "mesh_diffuse")) ? "" : Resource(S(source, "mesh_diffuse"), true),
                        AsgRoute = String.IsNullOrWhiteSpace(S(source, "ASG_map")) ? "" : Resource(S(source, "ASG_map"), true),
                        NormalRoute = String.IsNullOrWhiteSpace(S(source, "normal_map")) ? "" : Resource(S(source, "normal_map"), true) };
                    asset = new MapWorldAssetDefinition { DefinitionId = model, SourceKind = "EFFECT", ModelRoute = model, ModelFormat = Path.GetExtension(model).TrimStart('.').ToUpperInvariant(), MeshSupported = true, Visible = true, Submeshes = new List<MapWorldAssetSubmeshDefinition> { sub } };
                }
                foreach (var sub in asset.Submeshes)
                {
                    string type = sub.Material ?? "";
                    if (!(type.Contains("Liquid") || type.Contains("Glass") || new[] {
                        "MatCapAsg", "UvMaterial_Default", "3PoseAnimDifAsgNor", "2PoseAnimDifAsgNor", "Leaves",
                        "WaterAnimAphaPose2", "Laser", "3PoseLaser", "Laser_Pose1", "Lavapuddle_Scroll_alpha",
                        "Laser_SuperSimple", "MatCapUvAnimAlphaFlip", "Laser_Scyth_uvanim", "FbrdfUvAnimApha",
                        "2pose_LcapAsgLcapMasked_scroll_alpha", "Laser_Pose2_add", "Lavapuddle_Scroll_alpha_pose1",
                        "Laser_TrailAddPose1", "MatcapAnimAphaPose2_Dissolve", "FbrdfDifAsgNor",
                        "1pose_MatCapAsgNor_Uvanim", "Laser_pose1_Uvanim", "DifAsgNor", "LightCone" }.Contains(type))) throw new InvalidDataException("Unsupported mesh material " + type);
                }
                foreach (var key in new[] { "renderable", "mesh", "mesh_diffuse", "ASG_map", "normal_map", "diffuse" })
                    emitter.Remove(key);
                emitter["id"] = id; emitter["effect_offset"] = descriptor["offset"]; emitter["effect_rotation"] = descriptor["rotation"]; emitter["effect_direction"] = descriptor["direction"]; emitter["effect_delay"] = descriptor["delay"];
                descriptor["emitter"] = emitter; descriptor["asset"] = asset; descriptor["custom"] = custom;
                output.Add(descriptor); Record(name, id, "mesh", "supported", "installed mesh and material slots");
            }
            catch (Exception error) { if (!(error is IOException || error is ArgumentException || error is InvalidDataException)) throw; Record(name, id, "mesh", "unsupported", error.Message); }
        }
    }
}
