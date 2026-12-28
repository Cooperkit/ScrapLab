using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RaidRescue;
using Json = System.Collections.Generic.Dictionary<string, object>;
using A = ScrapLab.WorldMap.WorldAssetCatalog;

namespace ScrapLab.WorldMap
{
    // An optional presentation layer. Read individual known channels, never a
    // client-supplied path, a Lua expression, or a settings path from the save.
    internal static partial class OfflineEnvironment
    {
        private const string Render = "$GAME_DATA/Render/RenderSettings/";
        private const string Tod = Render + "Tod/tod_";
        private const string Suffix = ".rendersettings";

        private static LuaTable Channel(SqliteDatabase db, byte id)
        {
            var key = new byte[] { 76,85,65,0,0,0,1,8,id };
            try
            {
                using (var row = db.Prepare("SELECT data FROM ScriptData WHERE " +
                    "uid=X'2C3699B2FD9C503EA405CF73434E2E88' AND worldId=65534 " +
                    "AND key=? AND length(data) BETWEEN 16 AND 8192 LIMIT 1"))
                {
                    row.BindBlob(1, key);
                    if (!row.Read()) return null;
                    var payload = LuaStorage.ParseScriptData(row.GetBlob(0));
                    if (payload.WorldId == 65534 && key.SequenceEqual(payload.Key))
                        return payload.Value as LuaTable;
                }
            }
            catch (Exception ex)
            {
                if (!(ex is SqliteException || ex is IOException || ex is InvalidDataException ||
                    ex is OverflowException || ex is ArgumentException || ex is NotSupportedException)) throw;
            }
            return null;
        }

        private static Json Installed(A catalog, string name, int limit = 131072)
        {
            try
            {
                string path = catalog.ResolveToken(name);
                if (String.IsNullOrEmpty(path)) return null;
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > limit) return null;
                return WorldMapUtilities.CreateSerializer().DeserializeObject(
                    A.StripComments(File.ReadAllText(path))) as Json;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException ||
                    ex is ArgumentException || ex is InvalidOperationException ||
                    ex is FormatException || ex is OverflowException)) throw;
                return null;
            }
        }

        private static object Get(Json d, string name)
        {
            object value;
            return d != null && name != null && d.TryGetValue(name,out value) ? value : null;
        }

        private static double Number(object value, double lo, double hi, double fallback)
        {
            if (!(value is double || value is float || value is decimal || value is long || value is int))
                return fallback;
            double n = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return n >= lo && n <= hi ? n : fallback;
        }

        private static double[] Color(object value)
        {
            var array = value as IList;
            if (array == null || array.Count != 4) return null;
            double[] data = array.Cast<object>().Select(x => Number(x,0,16,-1)).ToArray();
            return data.Any(v => v < 0) ? null : data;
        }

        // The installed LUT cache is a 16^3 volume in RGBA UNORM16. Require
        // the exact variant, size and header before trusting the LZ4 payload.
        private static readonly string[] Names = { "Default","Tod_Dawn","Tod_Day","Tod_Dusk","Tod_Night" };
        internal static byte[] DecodeCube(byte[] input)
        {
            const int Size = 16*16*16*8;
            if (input == null || input.Length <= 48 || input.Length > 65536)
                throw new InvalidDataException("Invalid color volume size.");
            int[] required = { 4,0,0,24,input.Length-48,Size,2,64,64,21,1,3 };
            for (int i=0;i<required.Length;i++)
                if (i!=1 && i!=2 && BitConverter.ToInt32(input,4*i)!=required[i])
                    throw new InvalidDataException("Unsupported installed color volume.");
            var raw = new byte[Size];
            var data = new byte[input.Length-48];
            Buffer.BlockCopy(input,48,data,0,data.Length);
            if (MapBlockReader.Unpack(data,raw)!=Size)
                throw new InvalidDataException("Incomplete color volume.");
            return raw;
        }

        internal static byte[] ColorTables(A catalog)
        {
            using (var buffer = new MemoryStream())
            {
                foreach (string name in Names)
                {
                    string stem = "lut_" + name.ToLowerInvariant() + "_";
                    string[] files = Directory.EnumerateFiles(catalog.InstalledTextureCache,stem+"*.tco")
                        .Where(s=>Regex.IsMatch(Path.GetFileName(s),"^"+stem+"[0-9a-fA-F]{16}\\.tco$",
                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).Take(2).ToArray();
                    if (files.Length!=1) throw new InvalidDataException("Missing or ambiguous color profile.");
                    byte[] pixels;
                    using (var reader = new BinaryReader(File.OpenRead(files[0])))
                    {
                        long size = reader.BaseStream.Length;
                        if (size<49 || size>65536) throw new InvalidDataException("Unexpected color table size.");
                        pixels = DecodeCube(reader.ReadBytes((int)size));
                    }
                    buffer.Write(pixels,0,pixels.Length);
                }
                return buffer.ToArray();
            }
        }

        private static object Profile(A catalog, string file, double at)
        {
            return Profile(Get(Installed(catalog, Render + file + Suffix),"settings") as Json, at);
        }

        private static object Profile(Json data, double at)
        {
            var fog = Get(data,"fog") as Json;
            var volume = Get(data,"volumetric_fog") as Json;
            var height = Get(fog,"vertical_fog") as Json;
            var grade = Get(data,"LUT") as Json;
            var camera = Get(data,"camera_light") as Json;
            double[] color = Color(Get(fog,"end_color")), near = Color(Get(fog,"start_color"));
            double far = Number(Get(fog,"end"),1,100000,0);
            if (far == 0 || color == null || near == null) return null;
            return new {
                At = at, Far = far, Color = color, Near = near,
                Grade = A.Boolean(grade,"override",false) ? Math.Max(0,Array.IndexOf(Names,A.Text(grade,"LUT"))) : 0,
                Bottom = Number(Get(height,"start"),-4096,4096,0),
                Top = Number(Get(height,"end"),-4096,4096,140),
                Haze = Number(Get(height,"opacity"),0,1,0),
                Strength = A.Boolean(fog,"override",false) ? Number(Get(fog,"end_mul"),0,8,1) : 0,
                FogStart = Number(Get(fog,"start"),-500,far,0),
                Falloff = Number(Get(fog,"falloff"),0.05,10,1),
                Volume = A.Boolean(volume,"override",false) ? Number(Get(volume,"intensity"),0,4,0) : 0,
                Light = A.Boolean(camera,"override",false) ? Number(Get(camera,"intensity"),0,8,0) : 0,
                Range = Number(Get(camera,"range"),1,256,14)
            };
        }

        internal static string ProfileName(OfflineDestination world, bool dark)
        {
            switch (world.WorldClass)
            {
                case "WarehouseWorld": return dark ? "World/world_warehouse_darkfloor" : "World/world_warehouse_default";
                case "DrillbotWorld": return "World/world_drillbot";
                case "DungeonWorld":
                    switch (world.Lab)
                    {
                        case 3: case 4: case 6: case 7:
                            return "Override/override_growlab_0" + world.Lab + "_interior";
                        default: return "World/world_interior_default";
                    }
                case "UndergroundWorldMiningHub": return "World/world_mininghub";
                case "UndergroundWorldStation1":
                case "UndergroundWorldStation2": return "World/world_underground_controlstation01";
                case "UndergroundWorldTutorial": return "World/world_underground_onboarding";
                case "UndergroundWorldScrapyard": return "World/world_underground_scrapyard";
                case "UndergroundWorldDrill1": return "World/world_underground_drill01";
                case "UndergroundWorldDrill2": return "World/world_underground_drill02";
                case "UndergroundWorldFinalBossLobby": return "World/world_underground_drillbot";
                default: return null;
            }
        }

        internal static object Interior(A catalog, OfflineWorldLayout layout)
        {
            string name = ProfileName(layout.World, layout.DarkFloor);
            return name == null ? null : Profile(catalog,name,0);
        }

        private static List<object> Timeline(A catalog)
        {
            var settings = Installed(catalog,"$GAME_DATA/Render/Settings/time_of_day_default.todsettings");
            var list = A.Objects(settings,"timeline");
            var result = new List<object>();
            if (list.Count < 2 || list.Count > 24) return null;
            double last = -1;
            foreach (var item in list)
            {
                string path = A.Text(item,"settingsPath");
                string[] allowed = { "dawn","day","dusk","dusknight","night" };
                string suffix = Array.Find(allowed,id => Tod + id + Suffix == path);
                double at = Number(Get(item,"time"),0,1,-1);
                if (suffix == null || at <= last || (last == -1 && at != 0)) return null;
                object profile = Profile(catalog,"Tod/tod_" + suffix,at);
                if (profile == null) return null;
                result.Add(profile);
                last = at;
            }
            return last == 1 ? result : null;
        }

        // WeatherManager.getConditionsAndProgress uses absolute days (not a
        // wrapped clock) with two half-transitions around each 6-hour boundary.
        internal static object Weather(LuaTable weather, double days, Json conditions)
        {
            if (weather == null || conditions == null || !(days >= 0)) return null;
            var queue = weather.Get("conditionsQueue") as LuaTable;
            double epoch = Number(weather.Get("todOffset"),-10000000,10000000,double.NaN);
            double delta = days + .125 - epoch;
            if (queue == null || queue.Count > 64 || !(delta >= 0 && delta < .25*queue.Count)) return null;
            int index = 1 + (int)Math.Floor(delta * 4);
            double t = delta - (index-1)*.25;
            double fraction = t < .05 ? .5 + t*10 : Math.Max(0,(t-.20)*10);
            if (t < .05) index--;
            string a = queue.Get(index) as string;
            string b = fraction > 0 ? queue.Get(index+1) as string : a;
            Json left = Get(conditions,a) as Json, right = Get(conditions,b) as Json;
            if (left == null || right == null) return null;
            var values = new double[3];
            int slot = 0;
            foreach (string key in new[]{"cloudCoverage","lightMod","rainAmount"})
            {
                double x = Number(Get(left,key),0,2,-1), y = Number(Get(right,key),0,2,-1);
                if (x < 0 || y < 0) return null;
                values[slot++] = x + (y-x)*fraction;
            }
            return new { Cloud = values[0], Light = values[1], Rain = values[2] };
        }

        internal static object Read(SqliteDatabase db, A catalog)
        {
            LuaTable clock = Channel(db,16);
            double day = Number(clock == null ? null : clock.Get("timeOfDay"),0,10000000,-1);
            var weather = day < 0 ? null : Weather(Channel(db,63), day,
                Get(Installed(catalog,"$GAME_DATA/Weather/main.weather"),"conditions") as Json);
            var fogs = Get(Installed(catalog,"$GAME_DATA/Render/Settings/main.fogsettings"),"fogs") as Json;
            var water = Get(fogs,"water") as Json;
            return new { Time = day < 0 ? (double?)null : day - Math.Floor(day),
                Weather = weather, Timeline = Timeline(catalog), Water = Profile(catalog,"Tod/tod_day_water",0),
                Submerged = new {
                    Depth = Number(Get(water,"depth"),1,1000,150),
                    Distance = Number(Get(water,"distance"),5,2000,250),
                    Fade = Number(Get(water,"depth_fade"),0,8,2),
                    Shafts = Number(Get(water,"godray_intensity"),0,4,1)
                }
            };
        }
    }
}
