using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using Atlas = RaidRescue.ScrapLabIconAtlasCoordinator;

namespace RaidRescue
{
    internal static partial class AerodynamicWingsPatchService
    {
        private const string Key = "AerodynamicWings";
        private const string Title = "Aerodynamic Wings";
        private const string Prefix = "RaidRescue.Parts.AerodynamicWings.";
        private const string ShapePath = "$SURVIVAL_DATA/Objects/Database/ShapeSets/ScrapLab/Parts/AerodynamicWings.shapeset";
        private const string Registry = @"Survival\Objects\Database\shapesets.json";
        internal const string Rotations = @"Survival\Objects\Database\rotationsets.json";
        private const string SideRotation = "ScrapLabWingSides";
        private const string Items = @"Survival\Scripts\game\survival_items.lua";
        private const string Manager = @"Survival\Scripts\game\managers\RecipeManager.lua";
        internal const string Core = @"Survival\CraftingRecipes\craftbot\craftbot_core.json";
        private const string Xml = @"Survival\Gui\IconMapSurvival.xml";
        private const string Png = @"Survival\Gui\IconMapSurvival.png";
        internal const string Script = @"Survival\Scripts\ScrapLab\Parts\AerodynamicWings\ScrapLabWing.lua";
        private const string Shapes = @"Survival\Objects\Database\ShapeSets\ScrapLab\Parts\AerodynamicWings.shapeset";
        private const string Thruster = "df8528ed-15ad-4a39-a33a-698880684001";
        // In craftbot_core the Headlight is followed by two Range Lights.
        // The large one ends the interactive group, just before Glass Tile Block.
        private const string LargeRangeLight = "13ce3374-841a-4ad2-a6c3-ad0dabc1963d";

        private sealed class ShapeSet { public Part[] partList { get; set; } }
        private sealed class Part
        {
            public string uuid { get; set; }
            public string name { get; set; }
            public string renderable { get; set; }
            public int stackSize { get; set; }
            public Dimensions box { get; set; }
            public Dimensions hull { get; set; }
            public string sticky { get; set; }
            public string rotationSet { get; set; }
            public Scripted scripted { get; set; }
            public string Model { get { return Path.GetFileNameWithoutExtension(renderable); } }
        }
        private sealed class Dimensions
        {
            public int x { get; set; }
            public int y { get; set; }
            public int z { get; set; }
            public double margin { get; set; }
            public HullPoint[] pointList { get; set; }
        }
        private sealed class HullPoint
        {
            public double x { get; set; }
            public double y { get; set; }
            public double z { get; set; }
        }
        private sealed class Scripted { public Panel data { get; set; } }
        private sealed class Panel
        {
            public string profile { get; set; }
            public int length { get; set; }
            public int angle { get; set; }
        }
        private sealed class Label
        {
            public string Title { get; set; }
            public string Description { get; set; }
        }

        private sealed class Catalog
        {
            public readonly byte[] ShapeBytes;
            public readonly byte[] Flying;
            public readonly byte[] Parked;
            public readonly Part[] Parts;
            public readonly Dictionary<string, Dictionary<string, Label>> Languages;
            public readonly Dictionary<string, string> Blocks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public Catalog(bool previous)
            {
                string files = previous ? "Legacy2161" : "AerodynamicWings";
                ShapeBytes = Resource(files + ".shapeset");
                JavaScriptSerializer json = new JavaScriptSerializer();
                Parts = json.Deserialize<ShapeSet>(Encoding.UTF8.GetString(ShapeBytes)).partList;
                Languages = json.Deserialize<Dictionary<string, Dictionary<string, Label>>>(
                    Encoding.UTF8.GetString(Resource(files + ".localization.json")));
                if (!previous)
                {
                    string set = Encoding.UTF8.GetString(Resource(SideRotation + ".json")).Trim().Replace("\r\n", "\n");
                    Blocks.Add(Rotations, "\n\t\t" + set.Replace("\n", "\n\t\t") + "\n\t");
                    Flying = Resource("ScrapLabWing.lua");
                    string lua = Encoding.UTF8.GetString(Flying);
                    const string on = "local FlightEnabled = true";
                    Unique(lua, on);
                    Parked = Encoding.UTF8.GetBytes(lua.Replace(on, "local FlightEnabled = false"));
                }
                HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> combos = new HashSet<string>();
                List<string> recipes = new List<string>();
                StringBuilder items = new StringBuilder("\n\t-- SCRAPLAB PART: Aerodynamic Wings UUIDs.");
                StringBuilder unlock = new StringBuilder("\n\t-- SCRAPLAB PART: Aerodynamic Wings default unlocks.");
                foreach (Part p in Parts)
                {
                    Guid id;
                    Panel panel = p.scripted.data;
                    Dimensions grid = previous ? p.box : p.hull;
                    bool pitched = panel.profile == "Angled";
                    int suffix = pitched ? panel.angle : panel.length;
                    if (!Guid.TryParse(p.uuid, out id) || !ids.Add(p.uuid) ||
                        !combos.Add(p.Model) || p.Model != "Wing" + panel.profile + suffix ||
                        p.name != "obj_scraplab_wing_" + panel.profile.ToLowerInvariant() + "_" + suffix ||
                        grid == null || grid.x != 1 || grid.y != panel.length || grid.z != 1 ||
                        (!previous && (p.box != null || p.sticky != "-X+X" || p.rotationSet != SideRotation ||
                            grid.margin != 0.001 || grid.pointList == null || grid.pointList.Length < 4 ||
                            Array.Exists(grid.pointList, v => v == null || Math.Abs(v.x) > 1 ||
                                Math.Abs(v.y) > 1 || Math.Abs(v.z) > 1))) ||
                        (pitched
                            ? previous || panel.length != 1 || Array.IndexOf(new[] { 15, 30, 45 }, panel.angle) < 0
                            : panel.angle != 0 || Array.IndexOf(new[] { 1, 2, 4, 6 }, panel.length) < 0 ||
                              Array.IndexOf(new[] { "Standard", "HighLift", "Symmetric" }, panel.profile) < 0))
                        throw new InvalidDataException("Invalid wing catalog entry.");
                    items.Append("\n\t" + p.name + " = sm.uuid.new( \"" + p.uuid + "\" ),");
                    unlock.Append("\n\tITEMS." + p.name + ",");
                    recipes.Add(Recipe(p));
                }
                if (ids.Count != (previous ? 12 : 15) || Languages.Count != 11)
                    throw new InvalidDataException("Incomplete wing catalog.");
                Blocks.Add(Registry, "\n\t\t\"" + ShapePath + "\",");
                Blocks.Add(Items, items.ToString());
                Blocks.Add(Manager, unlock.ToString());
                Blocks.Add(Core, ",\n" + String.Join(",\n", recipes.ToArray()));
                foreach (var locale in Languages)
                {
                    List<string> entries = new List<string>();
                    foreach (Part p in Parts)
                    {
                        Panel panel = p.scripted.data;
                        Label label = locale.Value[panel.profile];
                        string angle = panel.profile == "Angled" ? " " + panel.angle + "\u00b0" : "";
                        string name = label.Title + angle + " 1x" + panel.length + "x1";
                        entries.Add("\t\"" + p.uuid + "\": {\n\t\t\"description\": " + json.Serialize(label.Description) +
                            ",\n\t\t\"title\": " + json.Serialize(name) +
                            ",\n\t\t\"upperCaseTitle\": " + json.Serialize(name.ToUpperInvariant()) + "\n\t}");
                    }
                    Blocks.Add(Path.Combine("Survival", "Gui", "Language", locale.Key, "inventoryDescriptions.json"),
                        ",\n" + String.Join(",\n", entries.ToArray()));
                }
            }
        }
        private static readonly Lazy<Catalog> Data = new Lazy<Catalog>(delegate { return new Catalog(false); });
        // Generate the exact 2.16.1 fragments, including each former locale's
        // description. A UUID alone is insufficient evidence of ownership.
        private static readonly Lazy<Catalog> Previous = new Lazy<Catalog>(delegate { return new Catalog(true); });
        // The first fifteen-wing build shares today's registrations except
        // for the side rotation set. Its box collision file is different.
        private static readonly Lazy<byte[]> BoxShapes = new Lazy<byte[]>(() => Resource("Legacy2170.shapeset"));

        private static byte[] Resource(string file)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + file))
            {
                if (stream == null) throw new InvalidDataException("Missing wing resource " + file);
                using (MemoryStream bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    return bytes.ToArray();
                }
            }
        }

        internal static IEnumerable<string> Models()
        {
            foreach (Part part in Data.Value.Parts) yield return part.Model;
        }

        internal static void AddStackBases(Dictionary<string, int> bases)
        {
            foreach (Part part in Data.Value.Parts) bases.Add(part.uuid, part.stackSize);
        }

        internal static void AddIcons(List<Atlas.IconAsset> catalog, bool previous)
        {
            foreach (Part part in (previous ? Previous : Data).Value.Parts)
                catalog.Add(new Atlas.IconAsset {
                    ModKey = Key, Uuid = part.uuid, ResourceName = Prefix + part.Model + ".png"
                });
        }

        private static string Recipe(Part part)
        {
            Panel panel = part.scripted.data;
            // One glue binds four cells. Sixes come as a matched pair to
            // keep material and craft time per cell identical at every size.
            int packs = panel.length == 6 ? 3 : 1;
            var inputs = new List<string> {
                Ingredient("8aedf6c2-94e1-4506-89d4-a0227c552f1e", 4 * packs), // Metal 1
                Ingredient("df953d9c-234f-4ac2-af5e-f0490b223e71", 4 * packs), // Wood 1
                Ingredient("36335664-6e61-4d44-9876-54f9660a8565", packs)      // Glue
            };
            if (panel.profile == "HighLift")
                inputs.Add(Ingredient("628b2d61-5ceb-43e9-8334-a4135566df7a", 2 * packs)); // Plastic
            return "\t{\n\t\t\"itemId\": \"" + part.uuid + "\",\n\t\t\"quantity\": " + (4 * packs / panel.length) +
                ",\n\t\t\"craftTime\": " + (10 * packs) + ",\n\t\t\"ingredientList\": [\n" +
                String.Join(",\n", inputs.ToArray()) + "\n\t\t]\n\t}";
        }

        private static string Ingredient(string id, int count)
        {
            return "\t\t\t{\n\t\t\t\t\"quantity\": " + count + ",\n\t\t\t\t\"itemId\": \"" + id + "\"\n\t\t\t}";
        }

        private static string IconBlock(string xml, Atlas.CatalogPlan plan, Catalog source)
        {
            var block = new StringBuilder("            <!-- SCRAPLAB PART: Aerodynamic Wings icons. -->\n");
            foreach (Part part in source.Parts)
            {
                int x, y;
                if (plan != null)
                {
                    Atlas.IconPlacement cell = plan.Placements[part.uuid];
                    x = cell.X;
                    y = cell.Y;
                }
                else if (!Atlas.TryGetEntry(xml, part.uuid, out x, out y))
                    throw new InvalidDataException(part.Model + " icon registration is missing.");
                block.Append("            <Index name=\"" + part.uuid + "\">\n                <Frame point=\"" +
                    x + " " + y + "\"/>\n            </Index>\n");
            }
            return block.ToString();
        }

        // Never reinterpret a saved wide wing as a long wing or silently
        // orphan an old ID during a repair, even after Steam resets the XML.
        internal static void RequireCompatibleFootprint(string game, string xml)
        {
            AdaptivePatchReceipt receipt = AdaptivePatchSupport.LoadReceipt(Key);
            const string oldEight = "410fcdb4-fac8-4f15-96c7-583907f3460d";
            string shapePath = Path.Combine(game, Shapes);
            if ((receipt != null && receipt.DefinitionVersion == "1") || xml.Contains(oldEight) ||
                (File.Exists(shapePath) && File.ReadAllText(shapePath).Contains(oldEight)))
                throw new InvalidDataException("Wide wings from 2.16.0 detected. Back up your saves, clear the old wings in-game, then disable Wings with 2.16.0 before installing the longer parts.");
        }

        internal static bool HasIcons(string xml)
        {
            if (xml.Contains("SCRAPLAB PART: Aerodynamic Wings")) return true;
            foreach (Part part in Data.Value.Parts) if (xml.Contains(part.uuid)) return true;
            return false;
        }

        internal static bool IsPreviousWing(string uuid)
        {
            return Array.Exists(Previous.Value.Parts, part => part.uuid == uuid);
        }

        // Other mods sharing the image must keep a twelve-wing install at
        // its original size until the player actually updates Wings.
        internal static bool UsesPreviousIcons(string xml)
        {
            if (!HasIcons(xml))
            {
                AdaptivePatchReceipt receipt = AdaptivePatchSupport.LoadReceipt(Key);
                return receipt != null && receipt.DefinitionVersion == "2";
            }
            foreach (Part part in Data.Value.Parts)
                if (part.scripted.data.profile == "Angled" && xml.Contains(part.uuid)) return false;
            return true;
        }

        private static int Unique(string text, string token)
        {
            int position = text.IndexOf(token, StringComparison.Ordinal);
            if (position < 0 || position != text.LastIndexOf(token, StringComparison.Ordinal))
                throw new InvalidDataException("A required Aerodynamic Wings entry is missing, duplicated or edited.");
            return position;
        }

        private static void RequireClean(string relative, string text)
        {
            if (relative == Rotations && text.Contains(SideRotation))
                throw new InvalidDataException("The ScrapLab wing rotation set is duplicated or edited.");
            if (text.Contains("SCRAPLAB PART: Aerodynamic Wings") || text.Contains(ShapePath) ||
                text.Contains("obj_scraplab_wing_") || (relative != Registry && HasIcons(text)))
                throw new InvalidDataException("Partial or edited Aerodynamic Wings entries in " + Path.GetFileName(relative));
        }

        internal static string RemoveSharedContribution(string relative, string text, string language)
        {
            bool previous;
            return StripRegistration(relative, text, out previous);
        }

        private static string StripRegistration(string relative, string text, out bool previous)
        {
            previous = false;
            string block;
            if (relative == Xml)
            {
                if (!HasIcons(text)) return text;
                previous = UsesPreviousIcons(text);
                block = IconBlock(text, null, (previous ? Previous : Data).Value);
            }
            else
            {
                if (!Data.Value.Blocks.TryGetValue(relative, out block)) return text;
                if (!text.Contains(block))
                {
                    if (!Previous.Value.Blocks.TryGetValue(relative, out block) || !text.Contains(block))
                        return text;
                    previous = true;
                }
            }
            string clean = text.Remove(Unique(text, block), block.Length);
            RequireClean(relative, clean);
            return clean;
        }

        private static string Insert(string relative, string clean, Atlas.CatalogPlan plan)
        {
            RequireClean(relative, clean);
            if (relative == Xml) return clean.Insert(Unique(clean, "        </Group>"), IconBlock(clean, plan, Data.Value));
            if (relative == Rotations)
            {
                // Survival's registry is empty on this build. Do not alter
                // the global Data rotation sets or guess at a custom layout.
                const string property = "\"rotationSet\"";
                int nameEnd = Unique(clean, property) + property.Length;
                int open = clean.IndexOf('[', nameEnd);
                if (open < 0 || clean.Substring(nameEnd, open - nameEnd).Trim() != ":" ||
                    !clean.Substring(open + 1).TrimStart().StartsWith("]", StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected Survival wing rotation registry. No files were changed.");
                return clean.Insert(open + 1, Data.Value.Blocks[Rotations]);
            }
            string anchor = null;
            switch (relative)
            {
                case Registry: anchor = "\t\t\"$SURVIVAL_DATA/Objects/Database/ShapeSets/interactive_shared.shapeset\","; break;
                case Manager: anchor = "\tITEMS.obj_interactive_controller_01,"; break;
                case Items: anchor = "\tobj_interactive_thruster_01 = sm.uuid.new( \"" + Thruster + "\" ),"; break;
            }
            int index = anchor != null ? Unique(clean, anchor) + anchor.Length :
                relative == Core ? ScrapLabCraftbotRecipeOrder.FindRecipeObjectEnd(clean, LargeRangeLight) + 1 :
                clean.LastIndexOf("\n}", StringComparison.Ordinal);
            if (index < 0) throw new InvalidDataException("Unexpected inventory catalog layout.");
            return clean.Insert(index, Data.Value.Blocks[relative]);
        }
    }
}
