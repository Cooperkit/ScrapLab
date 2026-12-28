using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ScrapLab.WorldMap
{
    // Declarative persistent visuals only: billboards, liquid meshes,
    // renderables and bounded lights. No Lua or native audio is executed.
    internal sealed class WorldMapEffectCatalog
    {
        private readonly string root;
        private readonly Dictionary<string, Dictionary<string, object>> effects = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> particles = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, object> definitions = new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly Dictionary<string, object> components = new Dictionary<string, object>(StringComparer.Ordinal);
        private readonly WorldMapEffectComponents native;
        internal readonly Dictionary<string, string> Routes = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly List<string> Diagnostics = new List<string>();

        internal WorldMapEffectCatalog(string gameRoot)
        {
            root = Path.GetFullPath(gameRoot);
            native = new WorldMapEffectComponents(root, Routes);
            foreach (string family in new[] { "Data", "Survival" })
            {
                foreach (string file in EffectFiles(root, family))
                    foreach (var pair in ReadEffectSet(file))
                        if (pair.Value is Dictionary<string, object>) effects[pair.Key] = (Dictionary<string, object>)pair.Value;
                string folder = Path.Combine(root, family, "Particles");
                foreach (string registry in new[] { "particles.json", "particles_2d.json" })
                {
                    string path = Path.Combine(folder, registry); if (!File.Exists(path)) continue;
                    object list; if (!Read(path).TryGetValue("particleSystemList", out list)) continue;
                    foreach (var token in list as object[] ?? new object[0])
                    {
                        string resolved = Resolve(Convert.ToString(token), folder);
                        if (resolved != null && File.Exists(resolved)) particles[Path.GetFileNameWithoutExtension(resolved)] = resolved;
                    }
                }
            }
        }
        // The two installed indexes are read-only after construction. Every
        // world compiles into private sets of components, routes and diagnostics.
        private WorldMapEffectCatalog(WorldMapEffectCatalog library)
        {
            root = library.root;
            effects = library.effects;
            particles = library.particles;
            native = new WorldMapEffectComponents(root, Routes);
            Diagnostics.AddRange(library.Diagnostics);
        }
        internal WorldMapEffectCatalog ForScene()
        {
            return new WorldMapEffectCatalog(this);
        }

        internal static IEnumerable<string> EffectFiles(string root, string family)
        {
            string directory = Path.Combine(root, family, "Effects", "Database", "EffectSets");
            if (!Directory.Exists(directory)) yield break;
            // Preserve compatibility with older flat registries. Include nested
            // sets only when registered by the installed game.
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(directory, "*.effectset").OrderBy(x => x, StringComparer.Ordinal))
                if (visited.Add(file)) yield return file;
            string registry = Path.Combine(directory, "..", "effectsets.json");
            if (!File.Exists(registry)) yield break;
            foreach (var set in WorldAssetCatalog.Objects(Read(registry), "effectSetList"))
            {
                string path = Resolve(root, WorldAssetCatalog.Text(set, "path"), directory);
                if (path == null || !path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    !path.EndsWith(".effectset", StringComparison.OrdinalIgnoreCase) || !visited.Add(path)) continue;
                if (File.Exists(path)) yield return path;
            }
        }

        private Dictionary<string, object> ReadEffectSet(string path)
        {
            try { return Read(path); }
            catch (ArgumentException) { Diagnostics.Add(Path.GetFileName(path) + ": malformed installed effect set skipped"); return new Dictionary<string, object>(); }
        }
        internal static bool InScope(string name)
        {
            // Eligibility comes from authored placement and component capability,
            // never a guessed naming family. Dynamic event registries are not played.
            return !String.IsNullOrWhiteSpace(name) && name.Length <= 256;
        }
        internal object Describe(WorldMapEffectScene scene)
        {
            foreach (string name in scene.Names) if (!definitions.ContainsKey(name)) definitions.Add(name, Compile(name));
            // The largest ambient volumes extend well beyond the visible
            // particle cells. Send their small anchor list once per world,
            // separately from mesh and billboard streaming.
            var ambient = new HashSet<string>(StringComparer.Ordinal);
            var paged = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in scene.Names)
            {
                if (((List<object>)definitions[name]).Count > 0) paged.Add(name);
                foreach (var component in ((List<object>)components[name]).Cast<Dictionary<string,object>>())
                {
                    if (WorldAssetCatalog.Text(component,"kind") == "ambientLight") ambient.Add(name);
                    else paged.Add(name);
                }
            }
            var anchors = scene.Cells.Values.SelectMany(x => x).Where(p => ambient.Contains(p.Effect))
                .Take(1025).ToList();
            if (anchors.Count > 1024)
            {
                anchors.RemoveAt(1024);
                Diagnostics.Add("Ambient light anchor limit reached.");
            }
            return new { Success = true, Schema = 3, Generation = scene.Generation, AmbientAnchors = anchors,
                TrackShells = scene.Cells.Values.SelectMany(x => x).Where(p => p.Source == "SAVED TRACK SHELL").ToList(),
                NativeFingerprint = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(WorldMapUtilities.Serialize(new { Definitions = definitions, Components = components, Resources = native.Resources }))),
                Cells = scene.Cells.Where(x => x.Value.Any(p => paged.Contains(p.Effect)))
                    .Select(x => new { Key = x.Key, Count = x.Value.Count }).ToArray(),
                Coverage = scene.Cells.Values.SelectMany(x => x).GroupBy(x => x.Effect)
                    .Select(x => new { Effect = x.Key, Placements = x.Count(), Emitters = ((List<object>)definitions[x.Key]).Count }).ToArray(),
                Definitions = scene.Names.ToDictionary(x => x, x => definitions[x]), Components = components,
                Resources = native.Resources, ComponentCoverage = native.Coverage, Diagnostics = Diagnostics.ToArray() };
        }
        private object Compile(string name)
        {
            var emitters = new List<object>(); var children = new List<object>(); components[name] = children; Dictionary<string, object> effect;
            if (!effects.TryGetValue(name, out effect))
            {
                // A prefab can bind a registered particle system directly.
                // It is an opaque registry key, never a path to resolve.
                const string prefix = "particle:";
                if (name.StartsWith(prefix, StringComparison.Ordinal) && particles.ContainsKey(name.Substring(prefix.Length)))
                {
                    var child = new Dictionary<string, object> { { "type", "particle" }, { "name", name.Substring(prefix.Length) } };
                    effect = new Dictionary<string, object> { { "effectList", new object[] { child } } };
                }
                else
                {
                    bool audio = name.StartsWith("audio:", StringComparison.Ordinal);
                    Diagnostics.Add(name + (audio ? ": audio node not rendered" : ": installed effect missing"));
                    native.Record(name, "0", audio ? "audio" : "effect", audio ? "excluded" : "missing-resource",
                        audio ? "native audio middleware is not replayed" : "installed effect missing");
                    return emitters;
                }
            }
            int childIndex = 0;
            foreach (var child in WorldAssetCatalog.Objects(effect, "effectList").Take(128))
            {
                int ci = childIndex++;
                string type = WorldAssetCatalog.Text(child, "type");
                if (type != "particle") { native.CompileChild(name, ci, effect, child, children); continue; }
                var variants = WorldAssetCatalog.Objects(WorldAssetCatalog.Object(child, "parameters"), "health").ToList();
                if (variants.Any(x => WorldAssetCatalog.Text(x, "condition") != "equal"))
                { Diagnostics.Add(name + ": unsupported health condition"); native.Record(name, ci.ToString(), "particle", "conditional", "unverified health condition"); continue; }
                // FireManager passes hp to the effect. Gradual fires select a
                // different native system for health 1, 2 and 3; trigger scale
                // must not be used as a substitute for that selection.
                var choices = new List<Dictionary<string, object>> { child };
                choices.AddRange(variants);
                int variantIndex = 0;
                foreach (var choice in choices)
                {
                    int vi = variantIndex++;
                    string particle = WorldAssetCatalog.Text(choice, "name"), path;
                    if (!particles.TryGetValue(particle, out path)) { Diagnostics.Add(name + ": particle missing " + particle); native.Record(name, ci + ":" + vi, "particle", "missing-resource", "installed particle system missing"); continue; }
                    var system = WorldAssetCatalog.Object(Read(path), "system");
                    int index = 0;
                    foreach (var rootEmitter in WorldAssetCatalog.Objects(system, "emitters").Take(128))
                    {
                        string owner = ci + ":" + vi + ":" + (index++);
                        foreach (var source in Expand(name, owner, rootEmitter))
                        {
                            string id = WorldAssetCatalog.Text(source, "id");
                            string particleKind = WorldAssetCatalog.Text(source, "particle");
                            if (particleKind == "mesh" || particleKind == "debris")
                            {
                                if (vi > 0) source["health_equal"] = Number(choice, "value", -1);
                                else if (variants.Count > 0) source["health_excluded"] = variants.Select(x => Number(x, "value", -1)).ToArray();
                                source["system_quality"] = WorldAssetCatalog.Text(system, "min_quality");
                                source["clockRate"] = Math.Max(.01, Math.Min(10, Number(system, "scale_time", 1)));
                                native.CompileMesh(name, id, effect, child, source, children);
                                continue;
                            }
                            string reason = Unsupported(source);
                            if (reason != null) { Diagnostics.Add(name + "/" + particle + "/" + id + ": " + reason); native.Record(name, id, "billboard", reason == "hidden emitter" ? "excluded" : reason == "one-shot event" ? "conditional" : "unsupported", reason); continue; }
                            var normalized = new Dictionary<string, object>(source);
                            if (PersistentBurst(source)) normalized["persistent_burst"] = true;
                            string missing = native.EmissionMesh(normalized);
                            if (missing != null) { native.Record(name, id, "billboard", "missing-resource", missing); continue; }
                            string texture = Resolve(WorldAssetCatalog.Text(source, "diffuse"), Path.Combine(root, "Data", "Particles"));
                            if (texture == null || !File.Exists(texture) || !String.Equals(Path.GetExtension(texture), ".tga", StringComparison.OrdinalIgnoreCase))
                            { Diagnostics.Add(name + "/" + id + ": installed TGA missing"); native.Record(name, id, "billboard", "missing-resource", "installed TGA missing"); continue; }
                            int width, height;
                            using (var stream = File.OpenRead(texture))
                            {
                                var header = new byte[18]; if (stream.Read(header, 0, 18) != 18) throw new InvalidDataException("Truncated particle TGA.");
                                width = header[12] | header[13] << 8; height = header[14] | header[15] << 8;
                                if (width < 1 || height < 1 || width > 4096 || height > 4096 || (long)width * height * 4 > 32L * 1024 * 1024)
                                    throw new InvalidDataException("Particle texture exceeds the decode budget.");
                            }
                            var info = new FileInfo(texture);
                            string identity = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(texture + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks)).Substring(0, 24);
                            string route = "particle-textures/" + identity + ".tga"; Routes[route] = texture;
                            normalized["diffuse"] = route;
                            normalized["texture_bytes"] = width * height * 4;
                            normalized["texture_width"] = width; normalized["texture_height"] = height;
                            normalized["id"] = id;
                            if (vi > 0) normalized["health_equal"] = Number(choice, "value", -1);
                            else if (variants.Count > 0) normalized["health_excluded"] = variants.Select(x => Number(x, "value", -1)).ToArray();
                            normalized["effect_offset"] = Vector(child, "offset", new double[3]);
                            normalized["effect_rotation"] = Vector(child, "rotation", new double[3]);
                            normalized["effect_direction"] = Vector(child, "direction", new double[] { 0, 0, 1 });
                            normalized["effect_delay"] = Number(child, "delay", 0);
                            normalized["system_quality"] = WorldAssetCatalog.Text(system, "min_quality");
                            normalized["clockRate"] = Math.Max(.01, Math.Min(10, Number(system, "scale_time", 1)));
                            emitters.Add(normalized);
                            native.Record(name, id, "billboard", "supported", "");
                        }
                    }
                }
            }
            return emitters;
        }
        // Emitters use game XYZ for positions and forces. The editor's
        // Velocity graphs label height Y and the other horizontal axis Z.
        // Convert only that operator, once, before a parent donates its
        // path to children. Installed dictionaries can be used by more
        // than one effect, so never rewrite the original graphs in place.
        internal static Dictionary<string,object> CopyEmitter(Dictionary<string,object> raw)
        {
            var copy = new Dictionary<string,object>(raw);
            if (!copy.ContainsKey("effects")) return copy;
            var ops = WorldAssetCatalog.Objects(raw, "effects");
            for (int i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                if (WorldAssetCatalog.Text(op, "name") != "Velocity") continue;
                string axis = WorldAssetCatalog.Text(op, "axis");
                if (axis != "y" && axis != "z") continue;
                ops[i] = new Dictionary<string,object>(op);
                ops[i]["axis"] = axis == "y" ? "z" : "y";
            }
            copy["effects"] = ops;
            return copy;
        }

        private IEnumerable<Dictionary<string, object>> Expand(string name, string id, Dictionary<string, object> raw)
        {
            var rootEmitter = CopyEmitter(raw);
            rootEmitter.Remove("sub");
            rootEmitter["id"] = id;
            var branches = WorldAssetCatalog.Objects(raw, "sub");
            bool trigger = branches.Count > 0 && String.IsNullOrEmpty(WorldAssetCatalog.Text(raw, "diffuse")) &&
                String.IsNullOrEmpty(WorldAssetCatalog.Text(raw, "renderable")) && String.IsNullOrEmpty(WorldAssetCatalog.Text(raw, "mesh"));
            bool inactive = WorldAssetCatalog.Boolean(raw, "hidden", false) ||
                WorldAssetCatalog.Text(raw, "emission_mode") == "burst" && Number(raw, "repeat_delay", 0) <= 0;
            if (!trigger || inactive) yield return rootEmitter;
            else native.Record(name, id, "schedule", "supported", "invisible birth trigger");
            if (branches.Count == 0 || inactive) yield break;

            // Motion data only. The scheduler never loads a parent's resources
            // as part of a child. Keep the original root ID for the random seed.
            var motion = new Dictionary<string, object>();
            foreach (string key in new[] {
                "id", "type", "position", "direction", "direction_type", "angle", "rotation_axis", "particle",
                "shape_rotation", "surface", "spawn_chance",
                "box", "box_width", "box_height", "box_depth", "sphere_radius", "cone_radius", "cone_angle",
                "radius", "circle_angle", "cylinder_radius_start", "cylinder_radius_end", "cylinder_height",
                "force_vector", "effects", "duration", "emission_rate", "repeat_delay", "emission_mode",
                "visual_particle_quota", "max_particles", "delay", "random_flip", "start_color", "min_quality"
            }) if (rootEmitter.ContainsKey(key)) motion[key] = rootEmitter[key];
            foreach (string property in new[] { "time_to_live", "friction", "rotation", "rotation_speed", "velocity", "width", "height", "depth" })
                foreach (string suffix in new[] { "", "_val", "_delta" })
                    if (rootEmitter.ContainsKey(property + suffix)) motion[property + suffix] = rootEmitter[property + suffix];
            int j = 0;
            foreach (var entry in branches.Take(32))
            {
                string key = id + ":b" + (j++);
                if (WorldAssetCatalog.Text(entry, "sub_emit") != "birth" || WorldAssetCatalog.Objects(entry, "sub").Count > 0)
                {
                    native.Record(name, key, "schedule", "unsupported", "non-birth or recursive sub-emitter");
                    continue;
                }
                var copy = CopyEmitter(entry);
                copy.Remove("sub"); copy["id"] = key; copy["birth"] = motion;
                yield return copy;
            }
        }
        // A bounded, stationary decorative burst can outlive a map visit.
        // Require a repeating visual operator as positive evidence. Short
        // action bursts remain event-only, regardless of their texture loop.
        internal static bool PersistentBurst(Dictionary<string,object> e)
        {
            if (WorldAssetCatalog.Text(e,"emission_mode") != "burst" || e.ContainsKey("birth") ||
                Number(e,"repeat_delay",0)>0 || Number(e,"max_particles",0)<=0 ||
                Number(e,"max_particles",0)>128 || Number(e,"velocity",Double.NaN)!=0 ||
                Number(e,"velocity_delta",0)!=0 || e.ContainsKey("force_vector")) return false;
            var life = WorldAssetCatalog.Vector(e,"time_to_live");
            double minimum = life.Length==2 ? life[0]-Math.Abs(life[1]) : Number(e,"time_to_live",0);
            if (!(minimum>=60 && minimum<=900)) return false;
            return WorldAssetCatalog.Objects(e,"effects").Any(op => {
                string type=WorldAssetCatalog.Text(op,"name");
                return (type=="Cutoff" || type=="Color" || type=="Scale") &&
                    WorldAssetCatalog.Boolean(op,"toggle",true) && WorldAssetCatalog.Boolean(op,"enabled",true) &&
                    WorldAssetCatalog.Boolean(op,"repeat",false) && Number(op,"time",0)>0;
            });
        }
        private static string Unsupported(Dictionary<string, object> e)
        {
            if (WorldAssetCatalog.Boolean(e, "hidden", false)) return "hidden emitter";
            string particle = WorldAssetCatalog.Text(e, "particle");
            if (particle.Length > 0 && particle != "billboard") return "non-billboard emitter";
            if (!String.IsNullOrEmpty(WorldAssetCatalog.Text(e, "mesh"))) return "mesh particle";
            string collision = WorldAssetCatalog.Text(e, "collision");
            if (!new[] { "", "none", "die", "bounce" }.Contains(collision)) return "collision simulation";
            object sub; if (e.TryGetValue("sub", out sub) && sub != null) return "sub-emitter simulation";
            if (!e.ContainsKey("birth") && WorldAssetCatalog.Text(e, "emission_mode") == "burst" &&
                Number(e, "repeat_delay", 0) <= 0 && !PersistentBurst(e)) return "one-shot event";
            string shape = WorldAssetCatalog.Text(e, "type");
            if (!new[] { "", "point", "default", "cone", "sphere", "box", "circle", "cylinder", "mesh" }.Contains(shape)) return "unsupported spawn shape " + shape;
            string blend = WorldAssetCatalog.Text(e, "scene_blend");
            if (!new[] { "", "alpha_blend", "addative", "additive", "blend_add", "subtract" }.Contains(blend)) return "unsupported blend " + blend;
            foreach (var op in WorldAssetCatalog.Objects(e, "effects"))
                if (WorldAssetCatalog.Boolean(op, "toggle", true) && !new[] { "Color", "Scale", "Velocity", "Cutoff", "TextureAnimator", "CameraDistanceFade" }.Contains(WorldAssetCatalog.Text(op, "name")))
                    return "unsupported operation " + WorldAssetCatalog.Text(op, "name");
            return null;
        }
        private string Resolve(string token, string relative) { return Resolve(root, token, relative); }
        private static string Resolve(string root, string token, string relative)
        {
            if (String.IsNullOrWhiteSpace(token)) return null;
            string value = token.Replace("$GAME_DATA", Path.Combine(root, "Data")).Replace("$SURVIVAL_DATA", Path.Combine(root, "Survival")).Replace('/', Path.DirectorySeparatorChar);
            if (!Path.IsPathRooted(value)) value = Path.Combine(relative, value);
            value = Path.GetFullPath(value);
            return value.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? value : null;
        }
        internal static Dictionary<string, object> Read(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length <= 0 || info.Length > 8 * 1024 * 1024) throw new InvalidDataException("Invalid particle source size.");
            return WorldMapUtilities.CreateSerializer().DeserializeObject(NativeJson(WorldAssetCatalog.StripComments(File.ReadAllText(path)))) as Dictionary<string, object> ?? new Dictionary<string, object>();
        }
        // Installed effect sets permit a final comma. Remove only an unquoted
        // comma immediately before a closing container, never arbitrary tokens.
        internal static string NativeJson(string value)
        {
            var result = new StringBuilder(value.Length); bool quoted = false, escaped = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (quoted) { result.Append(c); if (escaped) escaped = false; else if (c == '\\') escaped = true; else if (c == '"') quoted = false; continue; }
                if (c == '"') quoted = true;
                if (c == ',') { int j = i + 1; while (j < value.Length && Char.IsWhiteSpace(value[j])) j++; if (j < value.Length && (value[j] == '}' || value[j] == ']')) continue; }
                result.Append(c);
            }
            return result.ToString();
        }
        internal static double Number(Dictionary<string, object> value, string key, double fallback)
        {
            object raw; double result;
            return value.TryGetValue(key, out raw) && Double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out result) && WorldMapUtilities.IsFinite(result) ? result : fallback;
        }
        private static double[] Vector(Dictionary<string, object> value, string key, double[] fallback)
        {
            object raw; if (!value.TryGetValue(key, out raw)) return fallback;
            var array = raw as object[];
            if (array != null && array.Length == 3) return array.Select(x => Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToArray();
            var fields = raw as Dictionary<string, object>;
            return fields == null ? fallback : new[] { Number(fields, "x", 0), Number(fields, "y", 0), Number(fields, "z", 0) };
        }
    }
}
