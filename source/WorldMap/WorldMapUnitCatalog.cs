using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace ScrapLab.WorldMap
{
    internal sealed class WorldMapUnitDefinition
    {
        internal string Uuid;
        internal string CatalogKey;
        internal string Name;
        internal string Disposition;
        internal int ThreatRank;
        internal string Color;
        internal double MarkerScale;
        internal string IconRoute;
        internal string CatalogSource;
    }

    internal sealed class WorldMapUnitCatalog
    {
        private static readonly Regex UnitAssignment = new Regex(
            @"(?m)^\s*(unit_[A-Za-z0-9_]+)\s*=\s*sm\.uuid\.new\(\s*""([0-9a-fA-F-]{36})""\s*\)",
            RegexOptions.CultureInvariant);

        private readonly Dictionary<string, WorldMapUnitDefinition> byUuid;
        private readonly Dictionary<string, string> iconRoutes;
        private readonly string source;

        private WorldMapUnitCatalog(string catalogSource)
        {
            source = catalogSource ?? String.Empty;
            byUuid = new Dictionary<string, WorldMapUnitDefinition>(
                StringComparer.OrdinalIgnoreCase);
            iconRoutes = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        private void Register(WorldMapUnitDefinition definition, string icon, string root)
        {
            if (!String.IsNullOrEmpty(icon))
            {
                string path = Path.Combine(root, "Survival", "Gui", "NodeIcons", icon);
                if (File.Exists(path))
                {
                    definition.IconRoute = "unit-icon/" + icon;
                    iconRoutes[definition.IconRoute] = path;
                }
            }
            byUuid.Add(definition.Uuid, definition);
        }

        internal static WorldMapUnitCatalog Build(string gameRoot)
        {
            string root = String.IsNullOrWhiteSpace(gameRoot) ? String.Empty :
                Path.GetFullPath(gameRoot);
            string registry = String.IsNullOrEmpty(root) ? String.Empty :
                Path.Combine(root, "Survival", "Scripts", "game", "survival_units.lua");
            var result = new WorldMapUnitCatalog(File.Exists(registry) ? "survival_units.lua" : "");
            if (String.IsNullOrEmpty(root)) return result;
            if (File.Exists(registry))
            {
                foreach (Match match in UnitAssignment.Matches(File.ReadAllText(registry)))
                {
                    string key = match.Groups[1].Value;
                    string uuid = NormalizeUuid(match.Groups[2].Value);
                    if (uuid.Length == 0 || result.byUuid.ContainsKey(uuid)) continue;
                    result.Register(Describe(key, uuid, result.source), IconFor(key), root);
                }
            }

            // The installed character lists can put a name before or after
            // the UUID. Never search for the next name across object boundaries.
            foreach (string family in new[] { "Survival", "Data" })
            {
                string folder = Path.Combine(root, family, "Character", "CharacterSets");
                if (!Directory.Exists(folder)) continue;
                string[] files = Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    Dictionary<string, object> data;
                    try { data = WorldMapEffectCatalog.Read(file); }
                    catch (ArgumentException) { continue; }
                    catch (InvalidOperationException) { continue; }
                    catch (InvalidDataException) { continue; }
                    catch (IOException) { continue; }
                    catch (UnauthorizedAccessException) { continue; }
                    if (data == null) continue;
                    string label = family + "/Character/CharacterSets/" + Path.GetFileName(file);
                    foreach (var entry in WorldAssetCatalog.Objects(data, "characters"))
                    {
                        string uuid = NormalizeUuid(WorldAssetCatalog.Text(entry, "uuid"));
                        string name = WorldAssetCatalog.Text(entry, "name").Trim();
                        if (uuid.Length == 0 || name.Length == 0 || name.Length > 128 || result.byUuid.ContainsKey(uuid)) continue;
                        result.Register(DescribeCharacter(name, uuid, label), CharacterIconFor(name), root);
                    }
                }
            }
            return result;
        }

        internal WorldMapUnitDefinition Find(string uuid)
        {
            WorldMapUnitDefinition result;
            if (!String.IsNullOrWhiteSpace(uuid) &&
                byUuid.TryGetValue(NormalizeUuid(uuid), out result)) return result;
            return new WorldMapUnitDefinition
            {
                Uuid = NormalizeUuid(uuid),
                CatalogKey = "unit_unknown",
                Name = "Unknown Saved Unit",
                Disposition = "UNKNOWN",
                ThreatRank = 0,
                Color = "#9AA6AC",
                MarkerScale = .92,
                IconRoute = String.Empty,
                CatalogSource = String.IsNullOrEmpty(source) ?
                    "UNIT TABLE · INSTALLED CATALOG UNAVAILABLE" :
                    "UNIT TABLE · UUID NOT IN INSTALLED CATALOG"
            };
        }

        internal IDictionary<string, string> IconRoutes
        {
            get { return new Dictionary<string, string>(iconRoutes,
                StringComparer.Ordinal); }
        }

        internal int Count { get { return byUuid.Count; } }

        private static WorldMapUnitDefinition Describe(string key, string uuid,
            string registry)
        {
            string lower = key.ToLowerInvariant();
            bool passive = lower.Contains("woc") || lower.Contains("worm") ||
                lower.Contains("seedbot");
            bool friendly = lower.Contains("builderguide") ||
                lower.Contains("builerguide") || lower.Contains("questnpc") ||
                lower.Contains("shipmechanic");
            bool neutral = lower.Contains("trashball");
            string disposition = friendly ? "FRIENDLY" : passive ? "PASSIVE" :
                neutral ? "NEUTRAL" : lower == "unit_mechanic" ? "FRIENDLY" :
                "HOSTILE";
            int threat = disposition != "HOSTILE" ? 0 :
                (lower.Contains("farmbot") || lower.Contains("drillbot") ||
                 lower.Contains("trashbot") ? 4 :
                 lower.Contains("tapebot") || lower.Contains("lootbot") ? 3 :
                 lower.Contains("haybot") || lower.Contains("minerbot") ||
                 lower.Contains("cablebot") || lower.Contains("scannerbot") ? 2 : 1);
            double scale = lower.Contains("farmbot") || lower.Contains("drillbot") ||
                lower.Contains("trashbot") ? 1.24 :
                lower.Contains("worm") || lower.Contains("baby_woc") ||
                lower.Contains("trashball") ? .78 : passive ? .9 : 1.0;
            return new WorldMapUnitDefinition
            {
                Uuid = uuid,
                CatalogKey = key,
                Name = FriendlyName(key),
                Disposition = disposition,
                ThreatRank = threat,
                Color = ColorFor(lower, disposition),
                MarkerScale = scale,
                IconRoute = String.Empty,
                CatalogSource = registry
            };
        }

        // Actor variants keep the exact character UUID for models, selection
        // and search, even when their friendly names and map art are shared.
        private static string QuestRole(string lower)
        {
            switch (lower)
            {
                case "lorenzo": case "lorenzo_clone": return "unit_questnpclorenzo";
                case "hubert": case "hubert_clone": return "unit_questnpchubert";
                case "phe": case "phe_clone": return "unit_questnpcphe";
                default: return "";
            }
        }

        private static WorldMapUnitDefinition DescribeCharacter(string rawName,
            string uuid, string source)
        {
            string lower = rawName.ToLowerInvariant();
            string role = QuestRole(lower);
            string key = "character_" + Regex.Replace(lower, "[^a-z0-9]+", "_");
            if (role.Length != 0)
            {
                var actor = Describe(role, uuid, source);
                actor.CatalogKey = key;
                return actor;
            }
            bool friendly = lower.Contains("mechanic") || lower.Contains("farmer");
            string name;
            if (lower == "farmerbasic") name = "Basic Farmer";
            else if (Regex.IsMatch(lower, @"^mechanic(fe)?male[0-9]+$"))
                name = (lower.StartsWith("mechanicfemale", StringComparison.Ordinal)
                    ? "Female Mechanic " : "Male Mechanic ") + Regex.Match(lower, "[0-9]+$").Value;
            else
            {
                name = Regex.Replace(rawName.Replace('_', ' '), "([a-z])([A-Z0-9])", "$1 $2");
                name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
            }
            return new WorldMapUnitDefinition
            {
                Uuid = uuid, CatalogKey = key, Name = name,
                Disposition = friendly ? "FRIENDLY" : "UNKNOWN",
                ThreatRank = 0, Color = friendly ? "#4FD2A0" : "#9AA6AC",
                MarkerScale = friendly ? .96 : .92,
                IconRoute = String.Empty, CatalogSource = source
            };
        }

        private static string FriendlyName(string key)
        {
            Dictionary<string, string> names = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                { "unit_baby_woc", "Baby Woc" },
                { "unit_builderguideFarmer", "Builder Guide Farmer" },
                { "unit_builderguideFarmerko", "Injured Builder Guide Farmer" },
                { "unit_builderguideFarmersleepy", "Sleepy Builder Guide Farmer" },
                { "unit_builderguideScrapper", "Builder Guide Scrapper" },
                { "unit_builderguideWoc", "Builder Guide Woc" },
                { "unit_builerguideTotebot", "Builder Guide Totebot" },
                { "unit_builerguideWorm", "Builder Guide Glowbug" },
                { "unit_cablebot", "Cablebot" },
                { "unit_cinematicdrillbot", "Cinematic Drillbot" },
                { "unit_drillbot", "Drillbot" },
                { "unit_drillbotLegs", "Drillbot Legs" },
                { "unit_farmbot", "Farmbot" },
                { "unit_haybot", "Haybot" },
                { "unit_lootbot", "Lootbot" },
                { "unit_mechanic", "Mechanic" },
                { "unit_minerbot", "Minerbot" },
                { "unit_questnpchubert", "Hubert" },
                { "unit_questnpclorenzo", "Lorenzo" },
                { "unit_questnpcphe", "Phe" },
                { "unit_scannerbot", "Scannerbot" },
                { "unit_seedbot", "Seedbot" },
                { "unit_shipMechanic", "Ship Mechanic" },
                { "unit_tapebot", "Tapebot" },
                { "unit_tapebot_green_1", "Green Tapebot" },
                { "unit_tapebot_green_2", "Green Tapebot" },
                { "unit_tapebot_green_3", "Green Tapebot" },
                { "unit_tapebot_red", "Red Tapebot" },
                { "unit_tapebot_taped_1", "Taped Tapebot" },
                { "unit_tapebot_taped_2", "Taped Tapebot" },
                { "unit_tapebot_taped_3", "Taped Tapebot" },
                { "unit_tapebot_yellow", "Yellow Tapebot" },
                { "unit_totebot_blue", "Blue Totebot" },
                { "unit_totebot_green", "Green Totebot" },
                { "unit_totebot_leaf", "Leaf Totebot" },
                { "unit_totebot_red", "Red Totebot" },
                { "unit_totebot_yellow", "Yellow Totebot" },
                { "unit_trashball_green", "Green Trashball" },
                { "unit_trashball_purple", "Purple Trashball" },
                { "unit_trashbot", "Trashbot" },
                { "unit_trashbot2", "Trashbot Mk II" },
                { "unit_woc", "Woc" },
                { "unit_worm", "Glowbug" }
            };
            string name;
            if (names.TryGetValue(key, out name)) return name;
            string raw = key.StartsWith("unit_", StringComparison.OrdinalIgnoreCase)
                ? key.Substring(5) : key;
            raw = Regex.Replace(raw.Replace('_', ' '), "([a-z])([A-Z])", "$1 $2");
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                raw.ToLowerInvariant());
        }

        private static string IconFor(string key)
        {
            string lower = key.ToLowerInvariant();
            if (lower.Contains("farmbot")) return "FarmbotIcon.png";
            if (lower.Contains("haybot")) return "HaybotIcon.png";
            if (lower.Contains("tapebot_red")) return "TapebotRedIcon.png";
            if (lower.Contains("tapebot")) return "TapebotIcon.png";
            if (lower.Contains("totebot_blue")) return "TotebotBlueIcon.png";
            if (lower.Contains("totebot_red")) return "TotebotRedIcon.png";
            if (lower.Contains("totebot_yellow")) return "TotebotYellowIcon.png";
            if (lower.Contains("totebot")) return "TotebotGreenIcon.png";
            if (lower.Contains("woc")) return "WocIcon.png";
            if (lower.Contains("worm")) return "GlowgorpIcon.png";
            if (lower.Contains("scannerbot")) return "ScannerbotIcon.png";
            if (lower.Contains("trashbot")) return "TrashbotIcon.png";
            if (lower.Contains("questnpclorenzo")) return "StaticQuestLorenzoIcon.png";
            if (lower.Contains("questnpc") || lower.Contains("builderguidefarmer"))
                return "QuestFarmerIcon.png";
            if (lower.Contains("shipmechanic")) return "ShipMechanicIcon.png";
            return String.Empty;
        }

        private static string CharacterIconFor(string name)
        {
            string lower = name.ToLowerInvariant();
            string role = QuestRole(lower);
            if (role.Length != 0) return IconFor(role);
            if (lower.Contains("mechanic")) return "ShipMechanicIcon.png";
            if (lower.Contains("farmer")) return "QuestFarmerIcon.png";
            return String.Empty;
        }

        private static string ColorFor(string lower, string disposition)
        {
            if (disposition == "FRIENDLY") return "#4FD2A0";
            if (disposition == "PASSIVE") return "#76C7D9";
            if (disposition == "NEUTRAL") return "#A6AEB4";
            if (lower.Contains("farmbot") || lower.Contains("trashbot") ||
                lower.Contains("drillbot")) return "#E25743";
            if (lower.Contains("haybot")) return "#E4A72C";
            if (lower.Contains("tapebot_red") || lower.Contains("totebot_red"))
                return "#F05B61";
            if (lower.Contains("tapebot_yellow") || lower.Contains("totebot_yellow"))
                return "#E5CC3E";
            if (lower.Contains("tapebot_green") || lower.Contains("totebot_green") ||
                lower.Contains("totebot_leaf")) return "#62BE62";
            if (lower.Contains("totebot_blue") || lower.Contains("tapebot"))
                return "#4B9BE8";
            return "#EF7A42";
        }

        private static string NormalizeUuid(string value)
        {
            Guid parsed;
            return Guid.TryParse(value, out parsed) ?
                parsed.ToString("D").ToLowerInvariant() : String.Empty;
        }
    }
}
