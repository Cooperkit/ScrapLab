using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml;

namespace ScrapLab.WorldMap
{
    // Installed character Collada is baked once on the host. No XML, skeleton
    // evaluation, game scripts, animation events or per-unit mixers run in WebView.
    internal sealed partial class WorldMapCharacterPose
    {
        internal const int Version = 2;
        internal const int RecipeVersion = 6;
        internal const int MaximumVertices = 300000;
        internal sealed class Part
        {
            internal string Name;
            internal string Material;
            internal List<RestPoint> Rest;
            internal readonly List<float> Data = new List<float>(); // position, normal, UV
            internal readonly List<float> Trim = new List<float>(); // optional UV1, scalar vertex occlusion
        }
        internal sealed class Result
        {
            internal readonly List<Part> Parts = new List<Part>();
            internal readonly Dictionary<string, double[]> Bones = new Dictionary<string, double[]>(StringComparer.Ordinal);
            internal int Vertices;
            internal double[] Minimum = { Double.PositiveInfinity, Double.PositiveInfinity, Double.PositiveInfinity };
            internal double[] Maximum = { Double.NegativeInfinity, Double.NegativeInfinity, Double.NegativeInfinity };
        }
        private sealed class Source
        {
            internal double[] Numbers;
            internal string[] Names;
            internal int Stride, Offset, Count;
            internal double[] At(int index, int count)
            {
                if (Numbers == null || index < 0 || index >= Count || count > Stride || Offset + index * Stride + count > Numbers.Length)
                    throw new InvalidDataException("Invalid character source accessor.");
                var value = new double[count]; Array.Copy(Numbers, Offset + index * Stride, value, 0, count); return value;
            }
            internal string Name(int index)
            {
                if (Names == null || index < 0 || index >= Count || Offset + index * Stride >= Names.Length)
                    throw new InvalidDataException("Invalid character joint accessor.");
                return Names[Offset + index * Stride];
            }
        }
        private sealed class Document
        {
            internal XmlDocument Xml;
            internal XmlNamespaceManager Ns;
            internal XmlElement Visual;
            internal readonly Dictionary<string, XmlElement> Ids = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
            internal readonly Dictionary<string, Source> Sources = new Dictionary<string, Source>(StringComparer.Ordinal);
            internal readonly Dictionary<string, XmlElement> Joints = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
            internal readonly Dictionary<XmlElement, double[]> World = new Dictionary<XmlElement, double[]>();
            internal readonly Dictionary<string, double[]> Channels = new Dictionary<string, double[]>(StringComparer.Ordinal);
            internal Document(string path)
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length <= 0 || info.Length > 64L * 1024 * 1024) throw new InvalidDataException("Character XML exceeds the document limit.");
                Xml = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(path, new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64L * 1024 * 1024
                })) Xml.Load(reader);
                Ns = new XmlNamespaceManager(Xml.NameTable); Ns.AddNamespace("c", Xml.DocumentElement.NamespaceURI);
                string up = Text(Xml.DocumentElement.SelectSingleNode("c:asset/c:up_axis", Ns));
                if (up != "Y_UP") throw new InvalidDataException("Character coordinate convention is not verified: " + up);
                foreach (XmlElement element in Xml.SelectNodes("//*[@id]")) {
                    // Native exporters reuse a material name for a scene node.
                    // Neither is a source/controller reference; joint aliases are
                    // validated independently in the selected scene below.
                    if (!new[] { "visual_scene", "source", "float_array", "Name_array", "IDREF_array", "controller", "geometry", "vertices", "sampler" }.Contains(element.LocalName)) continue;
                    string id = element.GetAttribute("id"); if (Ids.ContainsKey(id)) throw new InvalidDataException("Duplicate character XML identity."); Ids.Add(id, element);
                }
                var scene = Xml.SelectSingleNode("/c:COLLADA/c:scene/c:instance_visual_scene", Ns) as XmlElement;
                XmlElement visual = scene == null ? null : Resolve(scene.GetAttribute("url"));
                if (visual == null || visual.LocalName != "visual_scene") throw new InvalidDataException("Character visual scene is missing.");
                Visual=visual;
                foreach (XmlElement joint in visual.SelectNodes(".//c:node[@type='JOINT']", Ns)) {
                    if (Joints.Count > 2048) throw new InvalidDataException("Character bone limit exceeded.");
                    foreach (string alias in new[] { joint.GetAttribute("id"), joint.GetAttribute("sid"), joint.GetAttribute("name") }.Distinct()) {
                        if (alias.Length == 0) continue; XmlElement existing;
                        if (Joints.TryGetValue(alias, out existing) && existing != joint) throw new InvalidDataException("Ambiguous character joint: " + alias);
                        Joints[alias] = joint;
                    }
                }
            }
            internal XmlElement Resolve(string reference)
            {
                XmlElement element; string id = reference.StartsWith("#", StringComparison.Ordinal) ? reference.Substring(1) : reference;
                if (!Ids.TryGetValue(id, out element)) throw new InvalidDataException("Missing character XML reference: " + id); return element;
            }
            internal Source Source(string reference)
            {
                var element = Resolve(reference); string id = element.GetAttribute("id"); Source result;
                if (Sources.TryGetValue(id, out result)) return result;
                var accessor = element.SelectSingleNode("c:technique_common/c:accessor", Ns) as XmlElement;
                if (accessor == null) throw new InvalidDataException("Character source has no accessor.");
                var array = Resolve(accessor.GetAttribute("source"));
                result = new Source { Stride = Int(accessor, "stride", 1), Offset = Int(accessor, "offset", 0), Count = Int(accessor, "count", 0) };
                if (result.Count < 0 || result.Stride < 1 || result.Stride > 64 || result.Offset < 0 || (long)result.Count * result.Stride > 8000000)
                    throw new InvalidDataException("Character source allocation limit exceeded.");
                if (array.LocalName == "float_array") result.Numbers = Numbers(array.InnerText, 8000000);
                else if (array.LocalName == "Name_array" || array.LocalName == "IDREF_array") result.Names = Words(array.InnerText);
                else throw new InvalidDataException("Unsupported character source array.");
                int length = result.Numbers == null ? result.Names.Length : result.Numbers.Length;
                if (length != Int(array, "count", -1) || result.Offset + (long)result.Count * result.Stride > length)
                    throw new InvalidDataException("Truncated character source.");
                Sources[id] = result; return result;
            }
            internal void RegisterIdle(IdleBake bake, IDictionary<string,double[]> channels)
            {
                if (bake == null) return;
                var visited = new Dictionary<XmlElement,int>();
                foreach (var joint in Joints.Values) RegisterNode(bake, channels, visited, joint, 0);
            }

            private int RegisterNode(IdleBake bake, IDictionary<string,double[]> channels,
                Dictionary<XmlElement,int> visited, XmlElement node, int depth)
            {
                if (depth > 128) throw new InvalidDataException("Idle joint depth exceeded.");
                int known;
                if (visited.TryGetValue(node, out known)) return known;
                var parent = node.ParentNode as XmlElement;
                int parentIndex = parent == null || parent.LocalName != "node" ? -1 :
                    RegisterNode(bake, channels, visited, parent, depth+1);
                var aliases = new[] { node.GetAttribute("id"),node.GetAttribute("sid"),node.GetAttribute("name") }.Distinct();
                var transform = node.SelectSingleNode("c:matrix", Ns) as XmlElement;
                string sid = transform == null ? "" : transform.GetAttribute("sid");
                return visited[node] = bake.Joint(aliases, parentIndex, Local(node,channels), sid.Length==0 ? "matrix" : sid, node);
            }

            internal void SampleFirstFrame(IdleBake bake = null, bool primary = false)
            {
                foreach (XmlElement channel in Xml.SelectNodes("//c:library_animations//c:channel", Ns)) {
                    string target = channel.GetAttribute("target");
                    XmlElement sampler = Resolve(channel.GetAttribute("source"));
                    var input = sampler.SelectSingleNode("c:input[@semantic='INPUT']", Ns) as XmlElement;
                    var output = sampler.SelectSingleNode("c:input[@semantic='OUTPUT']", Ns) as XmlElement;
                    if (input == null || output == null) throw new InvalidDataException("Incomplete character animation sampler.");
                    Source times = Source(input.GetAttribute("source")), values = Source(output.GetAttribute("source"));
                    if (times.Count != values.Count || times.Count == 0) throw new InvalidDataException("Character animation sample counts disagree.");
                    if (bake != null && (values.Stride == 16 || values.Stride == 1 && (target.EndsWith(".ANGLE",StringComparison.Ordinal) ||
                        target.EndsWith(".X",StringComparison.Ordinal) || target.EndsWith(".Y",StringComparison.Ordinal) || target.EndsWith(".Z",StringComparison.Ordinal))))
                    {
                        if (times.Count > 720) throw new InvalidDataException("Idle timeline too long.");
                        var seconds = new double[times.Count];
                        var frames = new double[values.Count][];
                        for (int i = 0; i < times.Count; i++)
                        {
                            seconds[i] = times.At(i,1)[0];
                            frames[i] = values.At(i,values.Stride);
                        }
                        bake.TrackChannel(target, seconds, frames, primary);
                    }
                    // Static reference for comparing every animated composition.
                    if (Channels.ContainsKey(target)) throw new InvalidDataException("Ambiguous character animation channel.");
                    Channels[target] = values.At(0, values.Stride);
                }
                if (Channels.Count == 0) throw new InvalidDataException("The declared idle has no skeletal channels.");
            }
            internal double[] Local(XmlElement node, IDictionary<string, double[]> extra = null)
            {
                var matrix = Identity();
                foreach (XmlElement transform in node.ChildNodes.OfType<XmlElement>()) {
                    string type = transform.LocalName;
                    if (type != "matrix" && type != "translate" && type != "rotate" && type != "scale") continue;
                    double[] value = Numbers(transform.InnerText, 16); string sid = transform.GetAttribute("sid");
                    foreach (var map in new[] { Channels, extra }) {
                        if (map == null) continue;
                        foreach (string alias in new[] { node.GetAttribute("id"), node.GetAttribute("sid"), node.GetAttribute("name") }.Distinct()) {
                            if (alias.Length == 0) continue; string key = alias + "/" + (sid.Length == 0 ? type : sid); double[] sampled;
                            if (map.TryGetValue(key, out sampled)) { if (sampled.Length != value.Length) throw new InvalidDataException("Character animation target width mismatch."); value = (double[])sampled.Clone(); }
                            for (int axis = 0; axis < Math.Min(3, value.Length); axis++) if (map.TryGetValue(key + "." + "XYZ"[axis], out sampled)) value[axis] = sampled[0];
                            if (type == "rotate" && map.TryGetValue(key + ".ANGLE", out sampled)) value[3] = sampled[0];
                        }
                    }
                    double[] next;
                    if (type == "matrix") { if (value.Length != 16) throw new InvalidDataException("Invalid character matrix."); next = value; }
                    else if (type == "translate") { next = Identity(); for (int a = 0; a < 3; a++) next[a * 4 + 3] = value[a]; }
                    else if (type == "scale") { next = Identity(); for (int a = 0; a < 3; a++) next[a * 5] = value[a]; }
                    else next = Rotation(value);
                    matrix = Multiply(matrix, next);
                }
                return matrix;
            }
            internal double[] Global(XmlElement node, IDictionary<string, double[]> extra = null, int depth = 0)
            {
                if (depth > 128) throw new InvalidDataException("Character hierarchy depth exceeded."); double[] value;
                if (extra == null && World.TryGetValue(node, out value)) return value;
                var parent = node.ParentNode as XmlElement; value = Local(node, extra);
                if (parent != null && parent.LocalName == "node") value = Multiply(Global(parent, extra, depth + 1), value);
                if (extra == null) World[node] = value; return value;
            }
        }

        internal static Result Decode(string meshPath, string idlePath, string extraIdlePath, CancellationToken cancellation)
        { return DecodeComposition(meshPath,idlePath,new[]{extraIdlePath},cancellation); }

        internal static Result DecodeComposition(string meshPath,string idlePath,IEnumerable<string> extraIdlePaths,CancellationToken cancellation)
        {
            return DecodePiece(meshPath, Compose(idlePath, extraIdlePaths, cancellation), cancellation);
        }

        internal sealed class Rig
        {
            internal IdleBake Bake;
            internal readonly Dictionary<string, double[]> Pose = new Dictionary<string, double[]>(StringComparer.Ordinal);
            internal IDictionary<string, double[]> Channels;
        }

        internal static Rig Compose(string idlePath, IEnumerable<string> extraIdlePaths, CancellationToken cancellation, IdleBake bake = null)
        {
            var idle = new Document(idlePath); idle.SampleFirstFrame(bake,true);
            // A head/clothing clip can animate shared bones too. Every mesh and
            // carried attachment must use the same composed pose for those bones.
            IDictionary<string,double[]> channels=new Dictionary<string,double[]>(idle.Channels,StringComparer.Ordinal);
            var clips=(extraIdlePaths??new string[0]).Where(p=>!String.IsNullOrEmpty(p)&&!String.Equals(p,idlePath,StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(clips.Length>24)throw new InvalidDataException("Character animation composition limit exceeded.");
            foreach(string path in clips){cancellation.ThrowIfCancellationRequested();var extra=new Document(path);extra.SampleFirstFrame(bake);channels=Merge(channels,extra.Channels);}
            idle.RegisterIdle(bake, channels);
            var rig = new Rig { Channels = channels, Bake=bake };
            foreach (var pair in idle.Joints) rig.Pose[pair.Key] = idle.Global(pair.Value, channels);
            return rig;
        }

        internal static Result DecodePiece(string meshPath, Rig rig, CancellationToken cancellation, ISet<string> trimMaterials = null)
        {
            if (meshPath.EndsWith(".mco", StringComparison.OrdinalIgnoreCase))
                return CachedSkin.Decode(meshPath, rig, cancellation);
            var mesh = new Document(meshPath);
            var result = new Result();
            var channels = rig.Channels;
            mesh.RegisterIdle(rig.Bake, channels);
            var pose = new Dictionary<string, double[]>(rig.Pose, StringComparer.Ordinal);
            foreach (var pair in mesh.Joints) if (!pose.ContainsKey(pair.Key)) pose[pair.Key] = AttachedGlobal(mesh,pair.Value,pose,channels,0);
            foreach (var pair in pose) { var scaled = (double[])pair.Value.Clone(); scaled[3] *= .25; scaled[7] *= .25; scaled[11] *= .25; result.Bones[pair.Key] = scaled; }
            var instanceNodes = mesh.Visual.SelectNodes(".//c:instance_controller | .//c:instance_geometry", mesh.Ns);
            foreach (XmlElement instance in instanceNodes) {
                cancellation.ThrowIfCancellationRequested();
                SkinWeights[] captured = null;
                XmlElement geometry; double[][] skinMatrices = null; double[][] influences = null;
                double[] rigid = mesh.Global((XmlElement)instance.ParentNode);
                if (instance.LocalName == "instance_controller") {
                    var controller = mesh.Resolve(instance.GetAttribute("url"));
                    var skin = controller.SelectSingleNode("c:skin", mesh.Ns) as XmlElement;
                    if (skin == null) throw new InvalidDataException("Unsupported character controller.");
                    geometry = mesh.Resolve(skin.GetAttribute("source"));
                    var jointInput = (XmlElement)skin.SelectSingleNode("c:joints/c:input[@semantic='JOINT']", mesh.Ns);
                    var inverseInput = (XmlElement)skin.SelectSingleNode("c:joints/c:input[@semantic='INV_BIND_MATRIX']", mesh.Ns);
                    if (jointInput == null || inverseInput == null) throw new InvalidDataException("Character skin binding is incomplete.");
                    var names = mesh.Source(jointInput.GetAttribute("source")); var inverses = mesh.Source(inverseInput.GetAttribute("source"));
                    if (names.Count > 256 || names.Count != inverses.Count) throw new InvalidDataException("Character skeleton exceeds the binding limits.");
                    double[] bind = Numbers(Text(skin.SelectSingleNode("c:bind_shape_matrix", mesh.Ns)), 16); if (bind.Length == 0) bind = Identity();
                    if (bind.Length != 16) throw new InvalidDataException("Invalid bind shape matrix.");
                    var palette = rig.Bake == null ? null : new int[names.Count];
                    skinMatrices = new double[names.Count][];
                    for (int j = 0; j < names.Count; j++) {
                        string name = names.Name(j); double[] global; XmlElement joint;
                        if (!mesh.Joints.TryGetValue(name, out joint) || !pose.TryGetValue(name, out global)) throw new InvalidDataException("Unresolved character joint: " + name);
                        double[] inverse = inverses.At(j,16);
                        skinMatrices[j] = Multiply(Multiply(global, inverse), bind);
                        if (palette != null) palette[j] = rig.Bake.Bind(name, Multiply(inverse,bind));
                    }
                    var weights = skin.SelectSingleNode("c:vertex_weights", mesh.Ns) as XmlElement;
                    if (weights == null) throw new InvalidDataException("Character weights are missing.");
                    var wi = (XmlElement)weights.SelectSingleNode("c:input[@semantic='WEIGHT']", mesh.Ns);
                    var ji = (XmlElement)weights.SelectSingleNode("c:input[@semantic='JOINT']", mesh.Ns);
                    if (wi == null || ji == null) throw new InvalidDataException("Character influence bindings are missing.");
                    var weightValues = mesh.Source(wi.GetAttribute("source")); var weightNames = mesh.Source(ji.GetAttribute("source"));
                    int width = weights.SelectNodes("c:input", mesh.Ns).Cast<XmlElement>().Max(e => Int(e, "offset", 0)) + 1;
                    int[] counts = Integers(Text(weights.SelectSingleNode("c:vcount", mesh.Ns))), indices = Integers(Text(weights.SelectSingleNode("c:v", mesh.Ns)));
                    if (counts.Length > MaximumVertices || counts.Length != Int(weights, "count", -1) || width > 16) throw new InvalidDataException("Character influence count limit exceeded.");
                    if (palette != null) captured = new SkinWeights[counts.Length];
                    influences = new double[counts.Length][]; int cursor = 0;
                    for (int v = 0; v < counts.Length; v++) {
                        if (counts[v] < 1 || counts[v] > 32) throw new InvalidDataException("Unsupported character influence count.");
                        if (captured != null) captured[v] = new SkinWeights();
                        double sum = 0; var blended = new double[16];
                        for (int k = 0; k < counts[v]; k++, cursor += width) {
                            if (cursor + width > indices.Length) throw new InvalidDataException("Truncated character influences.");
                            int index = indices[cursor + Int(ji, "offset", 0)];
                            if (index < 0 || index >= skinMatrices.Length || weightNames.Name(index) != names.Name(index)) throw new InvalidDataException("Invalid character influence joint.");
                            double weight = weightValues.At(indices[cursor + Int(wi, "offset", 0)], 1)[0];
                            if (weight < 0 || weight > 1.001) throw new InvalidDataException("Invalid character skin weight.");
                            if (captured != null) captured[v].Add(palette[index],weight);
                            sum += weight; for (int a = 0; a < 16; a++) blended[a] += weight * skinMatrices[index][a];
                        }
                        if (Math.Abs(sum - 1) > .025) throw new InvalidDataException("Character skin weights do not sum to one.");
                        for (int a = 0; a < 16; a++) blended[a] /= sum; influences[v] = blended;
                    }
                    if (cursor != indices.Length) throw new InvalidDataException("Unexpected character influence data.");
                } else geometry = mesh.Resolve(instance.GetAttribute("url"));
                var geometryMesh = geometry.SelectSingleNode("c:mesh", mesh.Ns) as XmlElement;
                if (geometryMesh == null) throw new InvalidDataException("Unsupported character geometry.");
                foreach (XmlElement primitive in geometryMesh.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == "triangles" || e.LocalName == "polylist")) {
                    cancellation.ThrowIfCancellationRequested();
                    if (result.Parts.Count >= 64) throw new InvalidDataException("Character submesh limit exceeded.");
                    var inputs = primitive.SelectNodes("c:input", mesh.Ns).Cast<XmlElement>().ToArray();
                    int width = inputs.Max(e => Int(e, "offset", 0)) + 1;
                    var vi = inputs.FirstOrDefault(e => e.GetAttribute("semantic") == "VERTEX");
                    var ni = inputs.FirstOrDefault(e => e.GetAttribute("semantic") == "NORMAL");
                    var ti = inputs.Where(e => e.GetAttribute("semantic") == "TEXCOORD").OrderBy(e => Int(e, "set", 0)).FirstOrDefault();
                    if (vi == null || width > 16) throw new InvalidDataException("Character geometry requires vertex inputs.");
                    var uv1 = inputs.FirstOrDefault(e => e.GetAttribute("semantic") == "TEXCOORD" && Int(e, "set", 0) == 1);
                    var color = inputs.FirstOrDefault(e => e.GetAttribute("semantic") == "COLOR" && Int(e, "set", 0) == 0);
                    // Exporters can list UV1 for every surface in a mesh yet
                    // emit -1 for every corner on materials that only use UV0.
                    bool trim = trimMaterials != null && (trimMaterials.Contains(primitive.GetAttribute("material")) ||
                        trimMaterials.Contains("#" + result.Parts.Count));
                    Source trimUv = uv1 == null || !trim ? null : mesh.Source(uv1.GetAttribute("source"));
                    Source occlusion = color == null || !trim ? null : mesh.Source(color.GetAttribute("source"));
                    var vertex = mesh.Resolve(vi.GetAttribute("source")); var positionInput = (XmlElement)vertex.SelectSingleNode("c:input[@semantic='POSITION']", mesh.Ns);
                    bool vertexNormal=ni==null,vertexUv=ti==null;
                    if(vertexNormal)ni=vertex.SelectSingleNode("c:input[@semantic='NORMAL']",mesh.Ns) as XmlElement;
                    if(vertexUv)ti=vertex.SelectSingleNode("c:input[@semantic='TEXCOORD']",mesh.Ns) as XmlElement;
                    if(ni==null||ti==null)throw new InvalidDataException("Character geometry requires normal and UV inputs.");
                    if (positionInput == null) throw new InvalidDataException("Character positions are missing.");
                    var positions = mesh.Source(positionInput.GetAttribute("source")); var normals = mesh.Source(ni.GetAttribute("source")); var uvs = mesh.Source(ti.GetAttribute("source"));
                    if (influences != null && influences.Length != positions.Count) throw new InvalidDataException("Character vertex and skin counts disagree.");
                    int[] indices = Integers(Text(primitive.SelectSingleNode("c:p", mesh.Ns)));
                    int faceCount=Int(primitive,"count",-1);
                    if(faceCount<1||faceCount>MaximumVertices)throw new InvalidDataException("Character face limit exceeded.");
                    int[] faces = primitive.LocalName == "triangles" ? Enumerable.Repeat(3, faceCount).ToArray() : Integers(Text(primitive.SelectSingleNode("c:vcount", mesh.Ns)));
                    if (faces.Length != Int(primitive, "count", -1) || faces.Length > MaximumVertices) throw new InvalidDataException("Character face limit exceeded.");
                    var part = new Part { Name = geometry.GetAttribute("name"), Material = primitive.GetAttribute("material") }; int cursor = 0;
                    if (captured != null) part.Rest = new List<RestPoint>(faceCount * 3);
                    foreach (int count in faces) {
                        if (count < 3 || count > 16 || cursor + count * width > indices.Length) throw new InvalidDataException("Invalid character polygon.");
                        for (int triangle = 1; triangle < count - 1; triangle++) foreach (int corner in new[] { 0, triangle, triangle + 1 }) {
                            if (++result.Vertices > MaximumVertices) throw new InvalidDataException("Character decoded vertex budget exceeded.");
                            int offset = cursor + corner * width, vertexIndex = indices[offset + Int(vi, "offset", 0)];
                            double[] p = positions.At(vertexIndex, 3), n = normals.At(vertexNormal?vertexIndex:indices[offset + Int(ni, "offset", 0)], 3), uv = uvs.At(vertexUv?vertexIndex:indices[offset + Int(ti, "offset", 0)], 2);
                            if (captured != null)
                                part.Rest.Add(new RestPoint { Position=p, Normal=n, Weights=captured[vertexIndex] });
                            double[] transform = influences == null ? rigid : influences[vertexIndex]; p = Point(transform, p); n = Normal(transform, n);
                            for (int a = 0; a < 3; a++) { p[a] *= .25; if (!Finite(p[a]) || Math.Abs(p[a]) > 128) throw new InvalidDataException("Character posed bounds are invalid."); part.Data.Add((float)p[a]); result.Minimum[a] = Math.Min(result.Minimum[a], p[a]); result.Maximum[a] = Math.Max(result.Maximum[a], p[a]); }
                            foreach (double a in n) part.Data.Add((float)a); foreach (double a in uv) part.Data.Add((float)a);
                            if (trimUv != null)
                            {
                                double[] second = trimUv.At(indices[offset + Int(uv1, "offset", 0)], 2);
                                double red = occlusion == null ? 1 : occlusion.At(indices[offset + Int(color,"offset",0)], 1)[0];
                                // The trim shader consumes linearized attributes from
                                // the FBX loader and converts vertex red back to scalar.
                                red = Math.Min(1, Math.Max(0, red));
                                part.Trim.Add((float)second[0]);
                                part.Trim.Add((float)second[1]);
                                part.Trim.Add((float)(red <= .04045 ? red / 12.92 : Math.Pow((red + .055) / 1.055, 2.4)));
                            }
                        }
                        cursor += count * width;
                    }
                    if (cursor != indices.Length) throw new InvalidDataException("Unexpected character polygon indices.");
                    if (part.Data.Count > 0) result.Parts.Add(part);
                }
            }
            return result;
        }

        private static IDictionary<string, double[]> Merge(IDictionary<string, double[]> a, IDictionary<string, double[]> b)
        { var result = new Dictionary<string, double[]>(a, StringComparer.Ordinal); foreach (var entry in b) result[entry.Key] = entry.Value; return result; }
        private static double[] AttachedGlobal(Document mesh,XmlElement node,IDictionary<string,double[]> pose,IDictionary<string,double[]> channels,int depth)
        {
            if(depth>128)throw new InvalidDataException("Character attachment hierarchy limit exceeded.");
            foreach(string alias in new[]{node.GetAttribute("id"),node.GetAttribute("sid"),node.GetAttribute("name")}){double[] value;if(alias.Length>0&&pose.TryGetValue(alias,out value))return value;}
            var local=mesh.Local(node,channels);var parent=node.ParentNode as XmlElement;
            return parent!=null&&parent.LocalName=="node"?Multiply(AttachedGlobal(mesh,parent,pose,channels,depth+1),local):local;
        }
        private static string Text(XmlNode n) { return n == null ? String.Empty : n.InnerText.Trim(); }
        private static string[] Words(string text) { return text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries); }
        private static int Int(XmlElement e, string name, int fallback) { int n; return Int32.TryParse(e.GetAttribute(name), out n) ? n : fallback; }
        private static bool Finite(double v) { return !Double.IsInfinity(v) && !Double.IsNaN(v); }
        private static double[] Numbers(string text, int maximum)
        { var words = Words(text); if (words.Length > maximum) throw new InvalidDataException("Character numeric array limit exceeded."); var a = new double[words.Length]; for (int i = 0; i < a.Length; i++) if (!Double.TryParse(words[i], NumberStyles.Float, CultureInfo.InvariantCulture, out a[i]) || !Finite(a[i])) throw new InvalidDataException("Non-finite character attribute."); return a; }
        private static int[] Integers(string text)
        { var words = Words(text); if (words.Length > 8000000) throw new InvalidDataException("Character index limit exceeded."); var a = new int[words.Length]; for (int i = 0; i < a.Length; i++) if (!Int32.TryParse(words[i], out a[i])) throw new InvalidDataException("Invalid character index."); return a; }
        internal static double[] Identity() { return new double[] { 1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1 }; }
        internal static double[] Multiply(double[] a, double[] b)
        { var c = new double[16]; for (int r = 0; r < 4; r++) for (int col = 0; col < 4; col++) for (int k = 0; k < 4; k++) c[r*4+col] += a[r*4+k]*b[k*4+col]; return c; }
        internal static double[] Point(double[] m, double[] p)
        { return new[] { m[0]*p[0]+m[1]*p[1]+m[2]*p[2]+m[3], m[4]*p[0]+m[5]*p[1]+m[6]*p[2]+m[7], m[8]*p[0]+m[9]*p[1]+m[10]*p[2]+m[11] }; }
        private static double[] Normal(double[] m, double[] n)
        {
            double a=m[0],b=m[1],c=m[2],d=m[4],e=m[5],f=m[6],g=m[8],h=m[9],i=m[10],det=a*(e*i-f*h)-b*(d*i-f*g)+c*(d*h-e*g);
            if (Math.Abs(det)<1e-10) throw new InvalidDataException("Singular character normal transform.");
            var v=new[] {((e*i-f*h)*n[0]+(f*g-d*i)*n[1]+(d*h-e*g)*n[2])/det,((c*h-b*i)*n[0]+(a*i-c*g)*n[1]+(b*g-a*h)*n[2])/det,((b*f-c*e)*n[0]+(c*d-a*f)*n[1]+(a*e-b*d)*n[2])/det};
            double length=Math.Sqrt(v.Sum(x=>x*x));if(length<1e-12)throw new InvalidDataException("Invalid character normal.");return v.Select(x=>x/length).ToArray();
        }
        private static double[] Rotation(double[] value)
        {
            if(value.Length!=4)throw new InvalidDataException("Invalid character rotation.");double x=value[0],y=value[1],z=value[2],length=Math.Sqrt(x*x+y*y+z*z);if(length<1e-9)throw new InvalidDataException("Invalid character rotation axis.");x/=length;y/=length;z/=length;double c=Math.Cos(value[3]*Math.PI/180),s=Math.Sin(value[3]*Math.PI/180),t=1-c;
            return new[]{t*x*x+c,t*x*y-s*z,t*x*z+s*y,0,t*x*y+s*z,t*y*y+c,t*y*z-s*x,0,t*x*z-s*y,t*y*z+s*x,t*z*z+c,0,0,0,0,1};
        }
    }
}
