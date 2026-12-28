using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using RaidRescue;
using Json = System.Collections.Generic.Dictionary<string, object>;
using A = ScrapLab.WorldMap.WorldAssetCatalog;

namespace ScrapLab.WorldMap
{
    // Camera presentation metadata only. No fake scene object, marker, portal
    // or collision surface. Installed names and paths never enter the response.
    internal sealed class OfflineRoomNode
    {
        internal MapVector3 Position, Size;
        internal MapQuaternion Rotation;
        internal string File;
        internal double Border;
        internal string[] Conditions;
    }

    internal sealed class OfflineRoomBox
    {
        internal string File;
        public MapVector3 Center { get; set; }
        public MapVector3 Half { get; set; }
        public MapVector3 Reach { get; set; }
        public double[] Axes { get; set; }
        public double Border { get; set; }
        public bool Zone { get; set; }
        public object Settings { get; set; }
        public string Name { get; set; }
        public MapVector3 Stop { get; set; }

        internal bool Contains(MapVector3 p)
        {
            double x = p.X-Center.X, y = p.Y-Center.Y, z = p.Z-Center.Z;
            if (Math.Abs(x)>Reach.X || Math.Abs(y)>Reach.Y || Math.Abs(z)>Reach.Z) return false;
            var a = Axes;
            return a == null || (Math.Abs(x*a[0]+y*a[1]+z*a[2])<=Half.X &&
                Math.Abs(x*a[3]+y*a[4]+z*a[5])<=Half.Y && Math.Abs(x*a[6]+y*a[7]+z*a[8])<=Half.Z);
        }
    }

    internal static partial class WorldAssetSceneBuilder
    {
        private static void AddRoom(MapWorldAssetScene scene, CompiledTerrainTileSource tile,
            Json raw, Transform parent, string[] inherited)
        {
            object tags;
            if (!raw.TryGetValue("tags",out tags) || !(tags is object[]) ||
                !((object[])tags).Contains("RENDERSETTINGS_VOLUME")) return;
            var row = A.Objects(raw,"params").FirstOrDefault(p => A.Text(p,"descName") == "settings");
            if (row == null) return;
            var settings = A.Object(A.Object(row,"jsonRoot"),"settings");
            string file = OfflineEnvironment.RoomFile(A.Text(settings,"renderSettings"));
            if (file == null) return;
            double border = WorldMapEffectCatalog.Number(settings,"border",0);
            var rawPose = A.Object(raw,"transform");
            if (!(border >= 0 && border <= 4096) || A.Vector(rawPose,"position").Length != 3 ||
                A.Vector(rawPose,"scale").Length != 3 || A.Vector(rawPose,"rotation").Length != 3) return;
            var pose = parent.Combine(ReadTransform(raw));
            if (!Finite(pose.Position) || !Finite(pose.Scale)) return;
            var size = pose.Scale;
            foreach (double edge in new[] {size.X,size.Y,size.Z})
                if (!(Math.Abs(edge) >= .01 && Math.Abs(edge) <= 8192)) return;
            int x = Math.Max(0,Math.Min(tile.Width-1,(int)Math.Floor(pose.Position.X/CellSize)));
            int y = Math.Max(0,Math.Min(tile.Height-1,(int)Math.Floor(pose.Position.Y/CellSize)));
            var cell = Template(scene,tile.Uuid,x,y);
            if (cell.Rooms == null) cell.Rooms = new List<OfflineRoomNode>();
            if (cell.Rooms.Count >= 64) return;
            cell.Rooms.Add(new OfflineRoomNode {
                File=file, Border=border, Conditions=OfflineTileState.Conditions(raw,inherited),
                Rotation=pose.Rotation, Size=size,
                Position=new MapVector3 { X=pose.Position.X-x*CellSize,
                    Y=pose.Position.Y-y*CellSize, Z=pose.Position.Z }
            });
        }

        private static void ProjectRoom(MapWorldAssetScene scene, OfflineTileSection section,
            MapQuaternion rotation, OfflineRoomNode node)
        {
            double x,y;
            section.Rotate(node.Position.X,node.Position.Y,16,0,out x,out y);
            if (section.Pocket && (x<0 || y<0 || x>=64 || y>=64)) return;
            var center = new MapVector3 { X=x+section.X*64, Y=y+section.Y*64, Z=node.Position.Z+section.ToZ*16 };
            var q = Multiply(rotation,node.Rotation);
            var i = Rotate(q,new MapVector3{ X=1 });
            var j = Rotate(q,new MapVector3{ Y=1 });
            var k = Rotate(q,new MapVector3{ Z=1 });
            if (!Finite(center) || !Finite(i) || !Finite(j) || !Finite(k)) return;
            var half = new MapVector3 { X=Math.Abs(node.Size.X)*.5, Y=Math.Abs(node.Size.Y)*.5, Z=Math.Abs(node.Size.Z)*.5 };
            // The trigger tests the oriented box. Its border interpolation
            // uses getWorldMin/getWorldMax, including on rotated cave tiles.
            var reach = new MapVector3 {
                X=Math.Abs(i.X)*half.X+Math.Abs(j.X)*half.Y+Math.Abs(k.X)*half.Z,
                Y=Math.Abs(i.Y)*half.X+Math.Abs(j.Y)*half.Y+Math.Abs(k.Y)*half.Z,
                Z=Math.Abs(i.Z)*half.X+Math.Abs(j.Z)*half.Y+Math.Abs(k.Z)*half.Z
            };
            if (scene.InteriorRooms == null) scene.InteriorRooms = new List<OfflineRoomBox>();
            if (scene.InteriorRooms.Count >= 256) return;
            scene.InteriorRooms.Add(new OfflineRoomBox {
                File=node.File, Center=center, Half=half, Reach=reach, Border=node.Border,
                Axes=new[] { i.X,i.Y,i.Z,j.X,j.Y,j.Z,k.X,k.Y,k.Z }
            });
        }
    }

    internal static partial class OfflineEnvironment
    {
        internal static string RoomFile(string token)
        {
            if (String.IsNullOrEmpty(token) || token.Length>180 ||
                !token.StartsWith(Render,StringComparison.Ordinal) ||
                !token.EndsWith(Suffix,StringComparison.Ordinal)) return null;
            string file = token.Substring(Render.Length, token.Length-Render.Length-Suffix.Length);
            if (file == "Gameplay/gameplay_lava" || file == "World/world_mininghub_off" ||
                file == "World/world_mininghub_on") return file;
            return Regex.IsMatch(file,@"\AOverride/override_[a-z0-9_]{1,88}\z",
                RegexOptions.CultureInvariant) ? file : null;
        }

        private static int Id(object value)
        {
            double n = Number(value,0,65535,-1);
            return n == Math.Truncate(n) ? (int)n : -1;
        }

        internal static int Power(LuaTable record)
        {
            if (record==null || !Object.Equals(record.Get("lit"),true)) return -1;
            return Id(record.Get("zoneId"));
        }

        internal static int MiningHubPower(SqliteDatabase db)
        { return Power(Channel(db,70)); }

        // Never open a world path supplied by a save. Require the registered
        // installed file to agree with the entire non-empty saved tile layout
        // before applying any absolute zone coordinates from it.
        private static bool Matching(Json world, OfflineWorldSources sources, OfflineWorldLayout layout)
        {
            if (layout.Sections.Count==0 || layout.Unresolved!=0) return false;
            var cells = new Dictionary<int,OfflineTileSection>();
            foreach (var part in layout.Sections)
            {
                int location = part.X + part.Y*1024;
                if (part.Cave || part.Pocket || cells.ContainsKey(location)) return false;
                cells.Add(location,part);
            }
            foreach (var cell in A.Objects(world,"cellData"))
            {
                string file = A.Text(cell,"path");
                if (file.Length==0) continue;
                double x = Number(Get(cell,"x"),-256,255,300), y = Number(Get(cell,"y"),-256,255,300);
                if (x>255 || y>255 || x!=Math.Floor(x) || y!=Math.Floor(y)) return false;
                int location = (int)x+1024*(int)y;
                OfflineTileSection part;
                CompiledTerrainTileSource source;
                if (!cells.TryGetValue(location,out part) ||
                    !sources.Catalog.Sources.TryGetValue(part.Uuid,out source) ||
                    Id(Get(cell,"offsetX"))!=part.OffsetX || Id(Get(cell,"offsetY"))!=part.OffsetY ||
                    Id(Get(cell,"rotation"))!=part.Rotation ||
                    !file.StartsWith("$SURVIVAL_DATA/",StringComparison.Ordinal) ||
                    !String.Equals(sources.Assets.ResolveToken(file),source.Path,StringComparison.OrdinalIgnoreCase))
                    return false;
                cells.Remove(location);
            }
            return cells.Count==0;
        }

        private static List<OfflineRoomBox> Zones(OfflineWorldSources sources, OfflineWorldLayout layout)
        {
            var result = new List<OfflineRoomBox>();
            var world = layout.World;
            bool hub = world.WorldClass=="UndergroundWorldMiningHub";
            bool lab = world.WorldClass=="DungeonWorld" && world.Lab>=1 && world.Lab<=7;
            // The Drillbot lobby's only zone repeats its default profile.
            if (!hub && !lab) return result;
            string name = hub ? "undergroundworld_mininghub" :
                "growlab_"+world.Lab.ToString("D2",CultureInfo.InvariantCulture);
            string path = "$SURVIVAL_DATA/Terrain/Worlds/"+name;
            var terrain = Installed(sources.Assets,path+".world",512*1024);
            if (A.Text(terrain,"zoneSettings")!=path+".zonesettings" ||
                !Matching(terrain,sources,layout)) return result;
            var settings = Installed(sources.Assets,path+".zonesettings");
            var bounds = A.Objects(terrain,"zoneData");
            var profiles = A.Objects(settings,"zoneData");
            if (profiles.Count>64 || bounds.Count>512) return result;
            foreach (var zone in profiles)
            {
                int id = Id(Get(zone,"id"));
                if (id<0 || profiles.Count(v=>Id(Get(v,"id"))==id)!=1) continue;
                string file = RoomFile(A.Text(zone,"settingsPath"));
                if (file==null || file==ProfileName(world,layout.DarkFloor)) continue;
                if (hub && file=="World/world_mininghub_off" && sources.LitMiningHubZone==id)
                    file="World/world_mininghub_on";
                var boxes = bounds.Where(b=>Id(Get(b,"id"))==id).ToList();
                if (boxes.Count!=1) continue;
                var box = boxes[0];
                double[] lo = new double[3], hi = new double[3];
                bool valid = true;
                for (int i=0;i<3;i++)
                {
                    lo[i] = Number(Get(box,"min"+"XYZ"[i]),-32768,32768,double.NaN);
                    hi[i] = Number(Get(box,"max"+"XYZ"[i]),-32768,32768,double.NaN);
                    valid &= hi[i]>lo[i];
                }
                if (!valid) continue;
                var half = new MapVector3 { X=(hi[0]-lo[0])*.5, Y=(hi[1]-lo[1])*.5, Z=(hi[2]-lo[2])*.5 };
                result.Add(new OfflineRoomBox {
                    File=file, Zone=true, Border=2, Half=half, Reach=half,
                    Center=new MapVector3 { X=lo[0]+half.X, Y=lo[1]+half.Y, Z=lo[2]+half.Z }
                });
            }
            return result;
        }

        private static object Override(A catalog, string file)
        {
            var data = Get(Installed(catalog,Render+file+Suffix),"settings") as Json;
            var value = Profile(data,0);
            if (value==null) return null;
            var fog = Get(data,"fog") as Json;
            var selective = Get(fog,"selective_override") as Json;
            bool mist = A.Boolean(fog,"override",false);
            bool volume = A.Boolean(Get(data,"volumetric_fog") as Json,"override",false);
            bool lamp = A.Boolean(Get(data,"camera_light") as Json,"override",false);
            bool startOnly = mist && selective!=null && A.Boolean(selective,"start",false);
            mist &= selective==null;
            if (!mist && !volume && !lamp && !startOnly) return null;
            return new { Value=value, Fog=mist, Start=startOnly, Volume=volume, Light=lamp };
        }

        private static string RoomName(string file)
        {
            if (Regex.IsMatch(file,@"\AOverride/override_growlab_0[1-7]_rewardroom\z"))
                return "Reward room";
            switch (file)
            {
                case "Override/override_growlab_03_combatroom": return "Combat room";
                case "Override/override_underground_controlroom01": return "Control room";
                case "Override/override_underground_t1station_interior": return "Station interior";
                case "Override/override_onboarding_combat": return "Combat cavern";
                case "Override/override_scrapyard_trashbot": return "Trashbot arena";
                case "World/world_mininghub_on": return "Mining Hub · Power on";
                case "World/world_mininghub_off": return "Mining Hub";
                default: return null;
            }
        }

        // A fog box may span several storeys. Aim at an occupied band inside
        // the box rather than assuming that its centre is a walkable surface.
        internal static MapVector3 RoomStop(OfflineRoomBox box, List<MapVector3> structure)
        {
            var points = structure.Where(box.Contains).Take(32768).ToList();
            if (points.Count<12) return null;
            // A dense group of door parts at the very edge should not
            // outweigh the contents around the middle of a large room.
            var candidates = points.GroupBy(p => Math.Round(p.Z))
                .OrderByDescending(g => g.Sum(p =>
                    Math.Abs(p.X-box.Center.X)<=.7*box.Reach.X &&
                    Math.Abs(p.Y-box.Center.Y)<=.7*box.Reach.Y ? 2 : 1))
                .ThenBy(g => Math.Abs(g.Key-box.Center.Z))
                .ThenBy(g => g.Key).Take(16);
            // A few central consoles can sit above the actual floor. If
            // their band is too sparse, keep testing populated levels.
            double height = 0;
            List<MapVector3> floor = null;
            foreach (var group in candidates)
            {
                height = group.Key;
                floor = points.Where(p => Math.Abs(p.Z-height)<=3).ToList();
                if (floor.Count>=8) break;
            }
            if (floor==null || floor.Count<8) return null;
            double x = floor.Select(p=>p.X).OrderBy(v=>v).ElementAt(floor.Count/2);
            double y = floor.Select(p=>p.Y).OrderBy(v=>v).ElementAt(floor.Count/2);
            var aim = new MapVector3 { X=x,Y=y,Z=height };
            if (!box.Contains(aim) || !floor.Any(p => Math.Abs(p.X-x)<=16 && Math.Abs(p.Y-y)<=16))
                return floor.OrderBy(p=>Math.Abs(p.X-x)+Math.Abs(p.Y-y)+Math.Abs(p.Z-height)).First();
            return aim;
        }

        internal static List<OfflineRoomBox> Rooms(OfflineWorldSources sources, OfflineWorldLayout layout,
            List<OfflineRoomBox> nodes, List<MapVector3> structure, CancellationToken token)
        {
            var rooms = Zones(sources,layout);
            if (nodes != null) rooms.AddRange(nodes);
            var profiles = new Dictionary<string,object>(StringComparer.Ordinal);
            int stops = 0;
            foreach (var room in rooms)
            {
                token.ThrowIfCancellationRequested();
                object settings;
                if (!profiles.TryGetValue(room.File,out settings) && profiles.Count<64)
                    profiles.Add(room.File,settings=Override(sources.Assets,room.File));
                room.Settings = settings;
                room.Name = RoomName(room.File);
                if (!room.Zone && room.Name!=null && stops<12 && settings!=null)
                {
                    room.Stop=RoomStop(room,structure);
                    if (room.Stop!=null) stops++;
                }
            }
            rooms.RemoveAll(r => r.Settings==null);
            return rooms.Count==0 ? null : rooms;
        }
    }
}
