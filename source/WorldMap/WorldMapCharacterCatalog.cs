using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapCharacterCatalog : IDisposable
    {
        internal sealed class Definition
        {
            public string Uuid, Name, Id, Route, FallbackReason, Pose = "NATIVE IDLE · FIRST AUTHORED FRAME", Appearance = "INSTALLED DEFAULT";
            public bool Wardrobe;
            public string MotionRoute;
            internal string MotionFailure;
            internal object[] GradientStart, GradientEnd;
            public double Height, Radius;
            public long GeometryReservation = 12L * 1024 * 1024;
            public List<string> Textures = new List<string>();
            public List<object> Attachments = new List<object>();
            internal readonly List<Piece> Pieces = new List<Piece>();
            internal readonly HashSet<string> Dependencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            internal string Idle;
            internal string Prepared, Failure;
        }
        internal sealed class Piece
        {
            internal string Mesh, Idle, Color;
            internal Dictionary<string, object> Lod;
            internal readonly HashSet<string> Trim = new HashSet<string>(StringComparer.Ordinal);
            internal readonly Dictionary<string, object> Materials = new Dictionary<string, object>(StringComparer.Ordinal);
        }
        internal readonly Dictionary<string, string> Routes = new Dictionary<string, string>(StringComparer.Ordinal);
        internal readonly Dictionary<string, object> Resources = new Dictionary<string, object>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Definition> Definitions = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Definition> animations = new Dictionary<string,Definition>(StringComparer.Ordinal);
        private readonly Dictionary<string, Definition> recipes = new Dictionary<string, Definition>(StringComparer.Ordinal);
        private sealed class TextureRecipe { internal string Path; internal bool Color; internal int Maximum=1024; }
        private readonly Dictionary<string,TextureRecipe> textureRecipes=new Dictionary<string,TextureRecipe>(StringComparer.Ordinal);
        private readonly HashSet<string> alphaTextureViews=new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string,bool> occlusionTextures=new Dictionary<string,bool>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, object> materials;
        private readonly string root;
        private readonly WorldCharacterCache installed;
        private readonly WorldAssetCatalog attachments;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        // Requests already occupy the existing shared browser decode pool. A single
        // host gate bounds XML memory across map windows; no worker per character.
        private static readonly SemaphoreSlim PrepareGate = new SemaphoreSlim(1, 1);
        private readonly object sync = new object();
        internal WorldMapCharacterCatalog(string gameRoot, IEnumerable<string> wanted)
        {
            root = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar);
            installed = new WorldCharacterCache(root);
            string registry = Path.Combine(root, "Data", "Render", "Materials", "character_materials.json");
            materials = Read(registry); attachments = WorldAssetCatalog.ForEffects(root);
            var filter = new HashSet<string>(wanted ?? new string[0], StringComparer.OrdinalIgnoreCase);
            foreach (string folder in new[] { Path.Combine(root,"Data","Character","CharacterSets"), Path.Combine(root,"Survival","Character","CharacterSets") }) {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder,"*.json").OrderBy(x=>x,StringComparer.Ordinal)) foreach (var character in Array(Read(file),"characters").OfType<Dictionary<string,object>>()) {
                    string uuid = S(character,"uuid"); if (wanted!=null&&!filter.Contains(uuid)) continue;
                    var def = new Definition { Uuid=uuid,Name=S(character,"name"),Height=N(O(character,"capsule"),"height",1.8),Radius=N(O(character,"capsule"),"radius",.5),FallbackReason="" };
                    Definitions[uuid]=def;
                    try {
                        def.Dependencies.Add(file); def.Dependencies.Add(registry);
                        string paint=S(O(character,"paint"),"defaultColor");
                        var gradient = O(character, "hairGradient");
                        def.GradientStart = Array(gradient, "begin");
                        def.GradientEnd = Array(gradient, "end");
                        var rendFiles=Array(character,"renderables").Select(Convert.ToString).ToList();
                        var roaming=new List<string>(); FindRoaming(S(O(character,"character"),"scriptPath"),def.Dependencies,roaming,new HashSet<string>(),0);
                        string defaultIdle=null;
                        bool loop=false;
                        foreach(string token in rendFiles.Concat(roaming)) {
                            string path=Resolve(token); var render=Read(path); def.Dependencies.Add(path);
                            foreach(var lod in Array(render,"lodList").OfType<Dictionary<string,object>>()) {
                                if (S(lod,"mesh").StartsWith("$CUSTOMIZATION_DATA/", StringComparison.Ordinal)) def.Wardrobe = true;
                                string idle=Idle(lod);
                                if (defaultIdle==null && idle!=null && token.IndexOf("_head",StringComparison.OrdinalIgnoreCase)<0)
                                {
                                    defaultIdle=idle;
                                    loop=Array(lod,"animationList").OfType<Dictionary<string,object>>().Any(a =>
                                        S(a,"name")=="idle" && S(a,"file")==idle && a.ContainsKey("looping") && Object.Equals(a["looping"],true));
                                }
                            }
                        }
                        if(defaultIdle==null)throw new InvalidDataException("No declared neutral idle animation could be resolved.");
                        def.Idle=Resolve(defaultIdle); def.Dependencies.Add(def.Idle);
                        var meshes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach(string token in rendFiles) {
                            // Swim/pose-only declarations share the same mesh. The first
                            // authored surface/material declaration owns the static idle.
                            string path=Resolve(token); var render=Read(path);
                            var lod=Array(render,"lodList").OfType<Dictionary<string,object>>().FirstOrDefault(x=>!String.IsNullOrEmpty(S(x,"mesh")));
                            if(lod==null)continue;
                            string mesh=Resolve(S(lod,"mesh")); if(!meshes.Add(mesh))continue;
                            string idle=Idle(lod); var piece=new Piece { Mesh=mesh,Lod=lod,Color=String.IsNullOrEmpty(paint)?S(render,"color"):paint,Idle=idle==null?null:Resolve(idle) };
                            def.Dependencies.Add(mesh);if(piece.Idle!=null)def.Dependencies.Add(piece.Idle);
                            var named=O(lod,"subMeshMap");int index=0;
                            foreach(var pair in named)piece.Materials[pair.Key]=Material(pair.Value as Dictionary<string,object>,piece,def,!String.IsNullOrEmpty(paint),pair.Key);
                            foreach(var material in Array(lod,"subMeshList").OfType<Dictionary<string,object>>())
                            {
                                string key = "#" + index++;
                                piece.Materials[key] = Material(material, piece, def, !String.IsNullOrEmpty(paint), key);
                            }
                            // Skeleton-only animation references are not visible body parts.
                            if(piece.Materials.Count>0)def.Pieces.Add(piece);
                        }
                        if(def.Pieces.Count==0||def.Pieces.Count>24)throw new InvalidDataException("Character composition has no supported surfaces or exceeds the piece limit.");
                        def.Textures=def.Textures.Distinct(StringComparer.Ordinal).ToList();
                        if(def.Name.Equals("Seedbot",StringComparison.OrdinalIgnoreCase))AddSeedAttachments(def);
                        if(def.Name.Equals("cinematic_drillbot",StringComparison.OrdinalIgnoreCase))AddSpine(def);
                        string signature="CHARACTER-POSE-"+WorldMapCharacterPose.RecipeVersion+"|"+WorldMapUtilities.Serialize(def.Pieces.Select(p=>new { p.Mesh,p.Idle,p.Color,p.Materials }).ToArray())+"|"+def.Idle+"|"+String.Join("|",def.Dependencies.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).Select(Fingerprint));
                        def.Id=WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(signature)).Substring(0,32); def.Route="unit-model/"+def.Id+".bin"; recipes[def.Route]=def;
                        if (loop)
                        {
                            def.MotionRoute="unit-motion/"+def.Id+".bin";
                            animations[def.MotionRoute]=def;
                        }
                    } catch(Exception error) { def.FallbackReason=error.Message;def.Route=""; }
                }
            }
            foreach(string route in alphaTextureViews.ToArray()){
                var resource=WorldMapUtilities.CreateSerializer().DeserializeObject(WorldMapUtilities.Serialize(Resources[route])) as Dictionary<string,object>;
                string low=S(resource,"LowRoute");if(!String.IsNullOrEmpty(low))alphaTextureViews.Add(low);
            }
            foreach(string route in alphaTextureViews){var resource=WorldMapUtilities.CreateSerializer().DeserializeObject(WorldMapUtilities.Serialize(Resources[route])) as Dictionary<string,object>;resource["Bytes"]=Convert.ToInt64(resource["Bytes"])*2;Resources[route]=resource;}
            foreach (var entry in attachments.ResourceRoutes)
            {
                Routes[entry.Key] = entry.Value;
                var info = new FileInfo(entry.Value);
                long bytes = info.Length * 16;
                if (info.Extension.Equals(".tga", StringComparison.OrdinalIgnoreCase))
                    using (var stream = info.OpenRead()) using (var reader = new BinaryReader(stream))
                    {
                        stream.Position=12;
                        bytes=(long)reader.ReadUInt16()*reader.ReadUInt16()*4*7/3;
                    }
                Resources[entry.Key] = new { Identity=Fingerprint(entry.Value),Bytes=bytes };
            }
        }
        internal object Describe()
        { return new { Success=true,Version=WorldMapCharacterPose.Version,Definitions=Definitions,Resources=Resources,Placement="SAVED FOOT ORIGIN",Facing="PER UNIT · SAVED YAW WHEN VERIFIED" }; }
        private void FindRoaming(string token,HashSet<string> dependencies,List<string> result,HashSet<string> visited,int depth)
        {
            if(String.IsNullOrEmpty(token)||depth>6)return;string path=Resolve(token);if(!visited.Add(path))return;dependencies.Add(path);
            if(new FileInfo(path).Length>1024*1024)throw new InvalidDataException("Character script declaration limit exceeded.");
            string text=File.ReadAllText(path);
            foreach(Match match in Regex.Matches(text,"[\"'](\\$[A-Z_]+/[^\"'\\r\\n]+)[\"']")) {
                string value=match.Groups[1].Value;
                if(value.EndsWith("_roaming.rend",StringComparison.OrdinalIgnoreCase))result.Add(value);
            }
            foreach(Match match in Regex.Matches(text,"dofile\\s*[\"'](\\$[A-Z_]+/[^\"'\\r\\n]+\\.lua)[\"']"))FindRoaming(match.Groups[1].Value,dependencies,result,visited,depth+1);
        }
        private static string Idle(Dictionary<string,object> lod)
        {
            var clips = Array(lod, "animationList").OfType<Dictionary<string,object>>();
            var idle = clips.FirstOrDefault(x => S(x, "name") == "idle");
            // CinematicDrillbotCharacter.lua declares this loop as its idle.
            // The other animation has root motion and belongs to an event.
            if (idle == null) idle = clips.FirstOrDefault(x => S(x, "name") == "drillbot_logopose" &&
                Object.Equals(x.ContainsKey("looping") ? x["looping"] : null, true));
            return idle == null ? null : S(idle, "file");
        }
        private object Material(Dictionary<string,object> source,Piece piece,Definition def,bool characterPaint,string surface)
        {
            if(source==null)throw new InvalidDataException("Invalid character material slot.");string name=S(source,"material");object raw;
            if(source.TryGetValue("hidden",out raw)&&raw is bool&&(bool)raw)return new { hidden=true };
            if(!materials.TryGetValue(name,out raw))throw new InvalidDataException("Unknown native character shader: "+name);
            var shader=raw as Dictionary<string,object>;var flags=new HashSet<string>(Array(shader,"defines").Select(Convert.ToString));
            var slots=Array(source,"textureList").Select(Convert.ToString).ToArray();var named=O(source,"textures");
            Func<string,int,string> texture=(key,index)=>{string token=S(named,key);if(String.IsNullOrEmpty(token)&&index<slots.Length)token=slots[index];return String.IsNullOrEmpty(token)?"":Texture(token,def,key=="diffuse",key=="asg");};
            string diffuse=texture("diffuse",0),asg=flags.Contains("PS_ASG_TEX")?texture("asg",1):"",normal=flags.Contains("PS_NOR_TEX")?texture("normalMap",2):"";
            if(String.IsNullOrEmpty(diffuse))throw new InvalidDataException("Character surface has no declared diffuse/cap texture: "+name);
            bool trimMaterial = flags.Contains("PS_DIF_UV1") || flags.Contains("PS_ASG_UV1");
            string detailNormal = flags.Contains("PS_NOR_D_TEX") ? texture("detailNormal",3) : "";
            if (trimMaterial) { def.GeometryReservation = 14L * 1048576; piece.Trim.Add(surface); }
            string color=S(source,"color");if(String.IsNullOrEmpty(color))color=piece.Color;if(!Regex.IsMatch(color??"","^[0-9a-fA-F]{6}$"))color="ffffff";
            string profile=S(O(source,"custom"),"metalProfile"),pass=S(shader,"pass");
            string mode=pass.StartsWith("GLASS",StringComparison.Ordinal)?"GLASS_BLEND":flags.Contains("ALPHA")?"CUTOUT":"OPAQUE";
            if(mode=="CUTOUT"&&!String.IsNullOrEmpty(asg))alphaTextureViews.Add(asg);
            bool occlusion=false;
            if(name=="RobotAsg"&&!String.IsNullOrEmpty(normal)){
                if(!occlusionTextures.TryGetValue(normal,out occlusion)){TextureRecipe recipe;string file=textureRecipes.TryGetValue(normal,out recipe)?recipe.Path:Routes[normal];occlusion=WorldMapCharacterTexture.IsGrayscale(file);occlusionTextures[normal]=occlusion;}
            }
            return new { name, diffuse, asg, normal, detailNormal, trimMaterial,
                textureTiling=Array(O(source,"custom"),"textureTiling"),
                diffuseUvChannel=flags.Contains("PS_DIF_UV1")?1:0, asgUvChannel=flags.Contains("PS_ASG_UV1")?1:0,
                normalUvChannel=flags.Contains("PS_NOR_UV1")?1:0, detailNormalUvChannel=flags.Contains("PS_NOR_D_UV1")?1:0,
                vertexOcclusion=flags.Contains("VS_OCCLUSION_CHANNEL_R"), color="#"+color, renderMode=mode, metalProfile=profile,
                painted=mode!="GLASS_BLEND"&&(profile.IndexOf("paint",StringComparison.OrdinalIgnoreCase)>=0||characterPaint&&flags.Contains("PS_MATERIAL_METAL")),
                matcap=flags.Contains("PS_MAT_CAP_DIF"),lightcap=flags.Contains("PS_LIGHT_CAP"),hair=flags.Contains("PS_MATERIAL_HAIR"),skin=flags.Contains("PS_MATERIAL_SKIN"),
                gradientStart=def.GradientStart, gradientEnd=def.GradientEnd,
                gradient=flags.Contains("PS_GRADIENT_MAP"),occlusionInNormalSlot=occlusion,surfaceLighting=true,foliageLighting=flags.Contains("PS_MATERIAL_FOILAGED")||mode=="CUTOUT",
                doubleSided=flags.Contains("PS_FLIP_BACKFACE_NORMALS")||mode=="CUTOUT",flags=flags.ToArray() };
        }
        private string Texture(string token, Definition def, bool color, bool control = false)
        {
            string path = Resolve(token), extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension != ".tga" && extension != ".png" && extension != ".tco")
                throw new InvalidDataException("Unsupported native character texture format.");
            if (new FileInfo(path).Length > 32L*1024*1024)
                throw new InvalidDataException("Character texture exceeds the file limit.");
            int width, height;
            if (extension == ".tco")
            {
                var header = WorldCharacterCache.TextureInfo(path);
                width = header.Width; height = header.Height;
            }
            else using (var stream = File.OpenRead(path)) using (var reader = new BinaryReader(stream))
            {
                if (extension == ".tga")
                {
                    stream.Position = 12; width = reader.ReadUInt16(); height = reader.ReadUInt16();
                }
                else
                {
                    stream.Position = 16;
                    byte[] size = reader.ReadBytes(8);
                    if (size.Length != 8) throw new InvalidDataException("Truncated character PNG.");
                    width = MapBlockReader.I32(size, 0); height = MapBlockReader.I32(size, 4);
                }
            }
            if (width < 1 || height < 1 || width > 4096 || height > 4096)
                throw new InvalidDataException("Character texture dimensions exceed the limit.");
            def.Dependencies.Add(path);
            // A complete outfit can reference 40 maps. Keep face and clothing
            // color and normals one mip above the surface control maps.
            int high = def.Wardrobe ? (control ? 256 : 512) : 1024;
            string low = TextureLevel(path, width, height, high / 2, color, null);
            string route = TextureLevel(path, width, height, high, color, low);
            def.Textures.Add(route);
            return route;
        }

        private string TextureLevel(string path, int width, int height, int maximum, bool color, string low)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant(), id = Fingerprint(path);
            bool cached = extension == ".tco";
            bool mip = cached || extension == ".tga" && Math.Max(width, height) > maximum;
            if (mip)
            {
                while (Math.Max(width, height) > maximum) { width = Math.Max(1, width/2); height = Math.Max(1, height/2); }
                id = WorldMapUtilities.Sha256(Encoding.UTF8.GetBytes(id + (cached ? "|unit-bc-v1-" : "|unit-mip-v1-") +
                    Math.Max(width, height).ToString(CultureInfo.InvariantCulture) + "|" + color));
            }
            extension = cached ? ".tga" : extension;
            string route = "unit-texture/" + id.Substring(0, 24) + extension;
            // The same physical texture can be a high view for one character
            // and a compact view for another. Keep the shared identity.
            if (low == null && Resources.ContainsKey(route)) return route;
            if (mip) textureRecipes[route] = new TextureRecipe { Path=path, Color=color, Maximum=maximum };
            else Routes[route] = path;
            Resources[route] = new { Identity=id, Bytes=(long)width*height*4*7/3, Width=width, Height=height, LowRoute=low ?? route };
            return route;
        }
        private void AddSeedAttachments(Definition def)
        {
            string file=Path.Combine(root,"Survival","Effects","Database","EffectSets","totebot_seedbot.effectset");var effects=Read(file);
            foreach(var pair in effects.Where(x=>x.Key.StartsWith("Seedbot - Crate_",StringComparison.Ordinal)&&x.Key!="Seedbot - Crate_destruction")) {
                var effect=pair.Value as Dictionary<string,object>;string seed=pair.Key.Substring("Seedbot - Crate_".Length).Replace("pineapplecrate","pineapple").Replace("chilli","chili");
                foreach(var node in Array(effect,"effectList").OfType<Dictionary<string,object>>()) {
                    if(S(node,"type")!="renderable")continue;
                    foreach(string token in Array(node,"renderable").Select(Convert.ToString)) {
                        var asset = AttachmentAsset(def, file, token);
                        def.Attachments.Add(new { Seed=seed,Bone="jnt_head",Offset=new[]{0,.45,0},Scale=new[]{.25,.25,.25},Color=Array(node,"renderableColor"),Asset=asset });
                    }
                }
            }
        }

        private void AddSpine(Definition def)
        {
            string file = Path.Combine(root,"Survival","Effects","Database","EffectSets","drillbot.effectset");
            var effect = O(Read(file), "eff_drillbot_spherejoint");
            var node = Array(effect,"effectList").OfType<Dictionary<string,object>>()
                .FirstOrDefault(item => S(item, "type") == "renderable");
            if (node == null) throw new InvalidDataException("Missing Drillbot spine effect.");
            var asset = AttachmentAsset(def, file, S(node,"name"));
            def.Attachments.Add(new { Kind="SPINE", Bone="upperbody_append_jnt", End="spine01_jnt",
                Color=Array(node,"renderableColor"), Asset=asset });
        }

        private MapWorldAssetDefinition AttachmentAsset(Definition def, string file, string token)
        {
            var asset = attachments.EffectRenderable(token);
            var textureOwner = new Definition();
            Func<string,bool,string> convert = (route,color) =>
            {
                string source;
                return !String.IsNullOrEmpty(route) && attachments.ResourceRoutes.TryGetValue(route,out source)
                    ? Texture(source,textureOwner,color) : "";
            };
            foreach (var surface in asset.Submeshes)
            {
                surface.DiffuseRoute = convert(surface.DiffuseRoute, true);
                surface.AsgRoute = convert(surface.AsgRoute, false);
                surface.NormalRoute = convert(surface.NormalRoute, false);
                if (surface.RenderMode == "CUTOUT" && !String.IsNullOrEmpty(surface.AsgRoute))
                    alphaTextureViews.Add(surface.AsgRoute);
            }
            asset.DiffuseRoute = asset.AsgRoute = asset.NormalRoute = "";
            foreach (string dependency in textureOwner.Dependencies) def.Dependencies.Add(dependency);
            def.Dependencies.Add(file);
            def.Dependencies.Add(Resolve(token));
            return asset;
        }
        private string Fingerprint(string path)
        { string hash;if(!hashes.TryGetValue(path,out hash)){hash=WorldMapUtilities.Sha256File(path);hashes[path]=hash;}return hash; }
        internal string Resolve(string token)
        {
            if(String.IsNullOrWhiteSpace(token))throw new InvalidDataException("Empty character dependency.");
            if (token.StartsWith("$CUSTOMIZATION_DATA/", StringComparison.Ordinal)) return installed.Resolve(token);
            string path=Path.GetFullPath(token.Replace("$GAME_DATA",Path.Combine(root,"Data")).Replace("$SURVIVAL_DATA",Path.Combine(root,"Survival")).Replace("$CHALLENGE_DATA",Path.Combine(root,"ChallengeData")).Replace('/',Path.DirectorySeparatorChar));
            if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))throw new InvalidDataException("Installed character dependency is missing: "+Path.GetFileName(path));
            return path;
        }
        internal string Prepare(string route)
        {
            Definition animation;
            if (animations.TryGetValue(route,out animation)) return PrepareIdle(animation);
            TextureRecipe texture;if(textureRecipes.TryGetValue(route,out texture))return PrepareTexture(route,texture);
            Definition def;if(!recipes.TryGetValue(route,out def)||lifetime.IsCancellationRequested)return null;
            lock(sync){if(def.Prepared!=null&&File.Exists(def.Prepared))return def.Prepared;if(def.Failure!=null)return null;}
            PrepareGate.Wait(lifetime.Token);
            try {
                lock(sync){if(def.Prepared!=null&&File.Exists(def.Prepared))return def.Prepared;}
                string directory=Path.Combine(WorldMapSegmentCache.Root,"characters-v1");Directory.CreateDirectory(directory);string path=Path.Combine(directory,def.Id+".bin");
                if(!ValidateCache(path,def.Id)) {
                    var data=new List<float>();var trim=new List<float>();var parts=new List<object>();var minimum=new[]{Double.PositiveInfinity,Double.PositiveInfinity,Double.PositiveInfinity};var maximum=new[]{Double.NegativeInfinity,Double.NegativeInfinity,Double.NegativeInfinity};var bones=new Dictionary<string,double[]>();
                    var rig = WorldMapCharacterPose.Compose(def.Idle, def.Pieces.Select(p => p.Idle), lifetime.Token);
                    foreach(var piece in def.Pieces) {
                        lifetime.Token.ThrowIfCancellationRequested();
                        var decoded=WorldMapCharacterPose.DecodePiece(piece.Mesh,rig,lifetime.Token,piece.Trim);int index=0;
                        foreach(var part in decoded.Parts) {
                            object material;if(!piece.Materials.TryGetValue(part.Material,out material)&&!piece.Materials.TryGetValue("#"+index,out material))throw new InvalidDataException("Native character material binding is missing: "+part.Material);
                            if(material.GetType().GetProperty("hidden")!=null){index++;continue;}
                            int trimStart = -1;
                            if (piece.Trim.Contains(part.Material) || piece.Trim.Contains("#" + index))
                            {
                                if (part.Trim.Count != part.Data.Count / 8 * 3)
                                    throw new InvalidDataException("Character trim coordinates are missing.");
                                trimStart = trim.Count;
                                trim.AddRange(part.Trim);
                            }
                            if (data.Count + part.Data.Count > WorldMapCharacterPose.MaximumVertices * 8)
                                throw new InvalidDataException("Character composition exceeds the decoded budget.");
                            parts.Add(new { Name=part.Name,Material=material,Start=data.Count/8,Count=part.Data.Count/8,TrimStart=trimStart });data.AddRange(part.Data);index++;
                        }
                        foreach(var pair in decoded.Bones)if(!bones.ContainsKey(pair.Key))bones[pair.Key]=pair.Value;
                    }
                    if(data.Count==0||data.Count/8>WorldMapCharacterPose.MaximumVertices||parts.Count>96)throw new InvalidDataException("Character composition exceeds the decoded budget.");
                    for(int i=0;i<data.Count;i+=8)for(int a=0;a<3;a++){minimum[a]=Math.Min(minimum[a],data[i+a]);maximum[a]=Math.Max(maximum[a],data[i+a]);}
                    byte[] payload=new byte[(data.Count+trim.Count)*4];Buffer.BlockCopy(data.ToArray(),0,payload,0,data.Count*4);
                    if(trim.Count!=0)Buffer.BlockCopy(trim.ToArray(),0,payload,data.Count*4,trim.Count*4);
                    byte[] header=Encoding.UTF8.GetBytes(WorldMapUtilities.Serialize(new { Version=WorldMapCharacterPose.Version,Id=def.Id,VertexHash=WorldMapUtilities.Sha256(payload),Pose=def.Pose,Parts=parts,TrimFloats=trim.Count,Minimum=minimum,Maximum=maximum,Bones=bones,Height=def.Height,Convention="METRES_Y_UP_FOOT_ORIGIN",Forward="POSITIVE_Z" }));
                    int padding=(4-header.Length%4)%4;string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try { using(var stream=File.Create(temporary))using(var writer=new BinaryWriter(stream)) {
                        writer.Write(Encoding.ASCII.GetBytes("SLCHAR01"));writer.Write(header.Length);writer.Write(data.Count);writer.Write(header);writer.Write(new byte[padding]);writer.Write(payload);
                    } lifetime.Token.ThrowIfCancellationRequested();if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path); }
                    finally{if(File.Exists(temporary))File.Delete(temporary);}
                    if(!ValidateCache(path,def.Id))throw new InvalidDataException("Prepared character cache failed validation.");
                }
                lock(sync)def.Prepared=path;return path;
            } catch(OperationCanceledException){return null;}
            catch(Exception error){lock(sync)def.Failure=error.Message;return null;}
            finally{PrepareGate.Release();}
        }
        private string PrepareIdle(Definition def)
        {
            if (lifetime.IsCancellationRequested || def.MotionFailure != null) return null;
            // Share the gate with static models and mips. Motion is requested
            // only after a reference pose is available to the viewer.
            PrepareGate.Wait(lifetime.Token);
            try
            {
                string directory = Path.Combine(WorldMapSegmentCache.Root,"character-idles-v2");
                string path = Path.Combine(directory,def.Id+".bin");
                if (ValidIdle(path,def.Id)) return path;
                var bake = new WorldMapCharacterPose.IdleBake();
                var rig = WorldMapCharacterPose.Compose(def.Idle,def.Pieces.Select(p=>p.Idle),lifetime.Token,bake);
                foreach (var piece in def.Pieces)
                {
                    lifetime.Token.ThrowIfCancellationRequested();
                    var decoded=WorldMapCharacterPose.DecodePiece(piece.Mesh,rig,lifetime.Token,piece.Trim);
                    int index=0;
                    foreach (var part in decoded.Parts)
                    {
                        object material;
                        if (!piece.Materials.TryGetValue(part.Material,out material) &&
                            !piece.Materials.TryGetValue("#"+index,out material))
                            throw new InvalidDataException("Unknown idle material.");
                        if (material.GetType().GetProperty("hidden")==null) bake.Include(part);
                        index++;
                    }
                }
                var bytes = bake.Finish(def.Id,def.Name.Equals("Seedbot",StringComparison.OrdinalIgnoreCase)
                    ? "jnt_head" : null,lifetime.Token);
                Directory.CreateDirectory(directory);
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    using(var stream = File.Create(temp))
                    {
                        stream.Write(bytes,0,bytes.Length);
                        var digest=Encoding.ASCII.GetBytes(WorldMapUtilities.Sha256(bytes));
                        stream.Write(digest,0,digest.Length);
                    }
                    lifetime.Token.ThrowIfCancellationRequested();
                    if (File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
                return path;
            }
            catch (OperationCanceledException) { return null; }
            catch (Exception ex) { def.MotionFailure=ex.Message; return null; }
            finally { PrepareGate.Release(); }
        }

        internal static bool ValidIdle(string path, string id)
        {
            if (!File.Exists(path)) return false;
            using (var stream=File.OpenRead(path))
            using (var r=new BinaryReader(stream))
            {
                if (stream.Length<128 || stream.Length>WorldMapCharacterPose.IdleBake.MaxBytes+64) return false;
                byte[] data=r.ReadBytes((int)stream.Length-64);
                return data.Length>=64 && Encoding.ASCII.GetString(data,0,8)=="SLIDLE01" &&
                    Encoding.ASCII.GetString(data,8,32)==id &&
                    Encoding.ASCII.GetString(r.ReadBytes(64))==WorldMapUtilities.Sha256(data);
            }
        }

        private string PrepareTexture(string route,TextureRecipe recipe)
        {
            if(lifetime.IsCancellationRequested)return null;
            try{PrepareGate.Wait(lifetime.Token);}catch(OperationCanceledException){return null;}
            try{
                string folder=Path.Combine(WorldMapSegmentCache.Root,"character-textures-v1");Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,Path.GetFileName(route));
                if(File.Exists(path)&&new FileInfo(path).Length>=18){using(var s=File.OpenRead(path))using(var r=new BinaryReader(s)){s.Position=12;int w=r.ReadUInt16(),h=r.ReadUInt16();if(w>0&&h>0&&w<=1024&&h<=1024&&s.Length==18L+w*h*4)return path;}}
                byte[] output=WorldMapCharacterTexture.Mip(recipe.Path,recipe.Maximum,recipe.Color,lifetime.Token);
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{File.WriteAllBytes(temp,output);lifetime.Token.ThrowIfCancellationRequested();if(File.Exists(path))File.Delete(path);File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}return path;
            }catch(OperationCanceledException){return null;}catch{return null;}finally{PrepareGate.Release();}
        }
        internal static bool ValidateCache(string path,string expectedId=null)
        {
            try {var file=new FileInfo(path);if(!file.Exists||file.Length<32||file.Length>16*1024*1024)return false;using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream)) {
                if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="SLCHAR01")return false;int header=reader.ReadInt32(),count=reader.ReadInt32();
                if(header<2||header>1024*1024||count<24||count%8!=0||count>WorldMapCharacterPose.MaximumVertices*8)return false;
                var metadata=WorldMapUtilities.CreateSerializer().DeserializeObject(Encoding.UTF8.GetString(reader.ReadBytes(header))) as Dictionary<string,object>;
                if(metadata==null||N(metadata,"Version",0)!=WorldMapCharacterPose.Version||S(metadata,"Convention")!="METRES_Y_UP_FOOT_ORIGIN"||!Regex.IsMatch(S(metadata,"Id"),"^[0-9a-f]{32}$")||(expectedId!=null&&S(metadata,"Id")!=expectedId))return false;
                var minimum=Array(metadata,"Minimum").Select(Convert.ToDouble).ToArray();var maximum=Array(metadata,"Maximum").Select(Convert.ToDouble).ToArray();
                if(minimum.Length!=3||maximum.Length!=3||minimum.Concat(maximum).Any(x=>Double.IsNaN(x)||Double.IsInfinity(x)||Math.Abs(x)>128)||minimum.Where((x,i)=>x>maximum[i]).Any())return false;
                int trimCount=(int)N(metadata,"TrimFloats",0);
                if(trimCount<0||trimCount>count/8*3||file.Length!=16L+header+(4-header%4)%4+(count+trimCount)*4L)return false;
                int trimEnd=0,end=0;var parts=Array(metadata,"Parts");if(parts.Length<1||parts.Length>96)return false;
                foreach(var item in parts){var part=item as Dictionary<string,object>;int start=(int)N(part,"Start",-1),length=(int)N(part,"Count",-1);if(start!=end||length<3||length%3!=0||length>count/8-end||O(part,"Material").Count==0)return false;
                    int trimStart=(int)N(part,"TrimStart",-1);
                    if(trimStart!=-1){if(trimStart!=trimEnd)return false;trimEnd+=length*3;}
                    end+=length;}
                if(end!=count/8||trimEnd!=trimCount)return false;stream.Position+=(4-header%4)%4;byte[] payload=reader.ReadBytes((count+trimCount)*4);
                if(WorldMapUtilities.Sha256(payload)!=S(metadata,"VertexHash"))return false;var values=new float[count+trimCount];Buffer.BlockCopy(payload,0,values,0,payload.Length);
                for(int i=count;i<values.Length;i++)if(Single.IsNaN(values[i])||Single.IsInfinity(values[i])||Math.Abs(values[i])>65536)return false;
                for(int i=0;i<count;i++){float value=values[i];if(Single.IsNaN(value)||Single.IsInfinity(value))return false;if(i%8<3&&(value<minimum[i%8]-.0001||value>maximum[i%8]+.0001))return false;}
                for(int i=0;i<count;i+=8){double length=values[i+3]*values[i+3]+values[i+4]*values[i+4]+values[i+5]*values[i+5];if(length<.98||length>1.02)return false;}return true;
            }}catch{return false;}
        }
        public void Dispose(){lifetime.Cancel();}
        private static Dictionary<string,object> Read(string path){return WorldMapEffectCatalog.Read(path);}
        private static string S(Dictionary<string,object> d,string key){return WorldAssetCatalog.Text(d,key);}
        private static Dictionary<string,object> O(Dictionary<string,object> d,string key){return WorldAssetCatalog.Object(d,key)??new Dictionary<string,object>();}
        private static object[] Array(Dictionary<string,object> d,string key){object value;return d!=null&&d.TryGetValue(key,out value)?value as object[]??new object[0]:new object[0];}
        private static double N(Dictionary<string,object> d,string key,double fallback){return WorldMapEffectCatalog.Number(d,key,fallback);}
    }
}
