using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;
using Atlas = RaidRescue.ScrapLabIconAtlasCoordinator;

namespace RaidRescue
{
    internal static partial class PortableProductionPatchService
    {
        private const string Key = "PortableProduction";
        private const string Title = "Portable Production";
        private const string Prefix = "RaidRescue.Parts.PortableProduction.";
        private const string ShapePath = "$SURVIVAL_DATA/Objects/Database/ShapeSets/ScrapLab/Parts/PortableProduction.shapeset";
        private const string Registry = @"Survival\Objects\Database\shapesets.json";
        private const string Items = @"Survival\Scripts\game\survival_items.lua";
        private const string Manager = @"Survival\Scripts\game\managers\RecipeManager.lua";
        private const string Core = @"Survival\CraftingRecipes\craftbot\craftbot_core.json";
        private const string Xml = @"Survival\Gui\IconMapSurvival.xml";
        private const string Png = @"Survival\Gui\IconMapSurvival.png";
        private const string Carry = @"Survival\Scripts\game\tools\CarryTool.lua";
        private const string Scripts = @"Survival\Scripts\ScrapLab\Parts\PortableProduction\";
        private const string Shapes = @"Survival\Objects\Database\ShapeSets\ScrapLab\Parts\PortableProduction.shapeset";
        private const string SmallChest = "4c474cff-3f6a-4306-93d1-c4c74578afd2";
        private const string Collector = "6eded9e1-8f2f-4482-855e-5b57392070cb";
        private const string Refiner = "d5a17982-28cf-4301-90d3-38dd02095e8d";
        private const string Marker = "SCRAPLAB PART: Portable Production";
        private const string Metal = "8aedf6c2-94e1-4506-89d4-a0227c552f1e";
        private const string Kit = "5530e6a0-4748-4926-b134-50ca9ecb9dcf";
        private const string Circuit = "f152e4df-bc40-44fb-8d20-3b3ff70cdfe3";

        private sealed class ShapeSet { public Part[] partList { get; set; } }
        private sealed class Part
        {
            public string uuid { get; set; }
            public string name { get; set; }
            public string renderable { get; set; }
            public bool showInInventory { get; set; }
            public int stackSize { get; set; }
            public string Model { get { return Path.GetFileNameWithoutExtension(renderable); } }
        }
        private sealed class Catalog
        {
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            public readonly Dictionary<string, string> Blocks =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly List<Part> Machines = new List<Part>();
            public readonly Dictionary<string, string> SideLabels =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly byte[] SideShapes = Resource("SidePort.shapeset");

            public Catalog()
            {
                Files.Add(Shapes, Resource("PortableProduction.shapeset"));
                var json = new JavaScriptSerializer();
                Part[] parts = json.Deserialize<ShapeSet>(Encoding.UTF8.GetString(Files[Shapes])).partList;
                var items = new StringBuilder("\n\t-- " + Marker + " UUIDs.");
                var unlock = new StringBuilder("\n\t-- " + Marker + " default unlocks.");
                foreach (Part part in parts)
                {
                    // The two connector visuals are ShapeRenderable targets, never inventory items.
                    if (!part.showInInventory) continue;
                    Machines.Add(part);
                    Files.Add(Scripts + part.Model + ".lua", Resource(part.Model + ".lua"));
                    items.Append("\n\t" + part.name + " = sm.uuid.new( \"" + part.uuid + "\" ),");
                    unlock.Append("\n\tITEMS." + part.name + ",");
                }
                if (parts.Length != 4 || Machines.Count != 2 || Machines[0].uuid != Collector ||
                    Machines[1].uuid != Refiner || Machines[0].Model != "MiniResourceCollector" ||
                    Machines[1].Model != "MiniRefinebot")
                    throw new InvalidDataException("Incomplete portable machine definitions.");
                Files.Add(Scripts + "PortablePort.lua", Resource("PortablePort.lua"));
                Blocks.Add(Registry, "\n\t\t\"" + ShapePath + "\",");
                Blocks.Add(Items, items.ToString());
                Blocks.Add(Manager, unlock.ToString());
                Blocks.Add(Core, Recipe(Collector, 15, Ingredient(Metal, 12)) +
                    Recipe(Refiner, 30, Ingredient(Metal, 24), Ingredient(Kit, 3), Ingredient(Circuit, 3)));
                // CarryTool reloads its override table when the tool refreshes. Reuse the
                // game's heavy-tool pose and exact harvest filters on every such reload.
                Blocks.Add(Carry, "\t-- " + Marker + " carrying and manual feeding.\n" +
                    CarryTarget(Collector, "obj_craftbot_resourcecontainer") + CarryTarget(Refiner, "obj_craftbot_refinery"));
                AddLabels(json, "PortableProduction.localization.json", Blocks);
                AddLabels(json, "SidePort.localization.json", SideLabels);
            }

            private void AddLabels(JavaScriptSerializer json, string file, Dictionary<string, string> destination)
            {
                var languages = json.Deserialize<Dictionary<string, Dictionary<string, string[]>>>(
                    Encoding.UTF8.GetString(Resource(file)));
                if (languages.Count != 11) throw new InvalidDataException("Incomplete portable machine translations.");
                foreach (var locale in languages)
                {
                    var entries = new List<string>();
                    foreach (Part part in Machines)
                    {
                        string[] label = locale.Value[part.Model];
                        entries.Add("\t\"" + part.uuid + "\": {\n\t\t\"description\": " + json.Serialize(label[1]) +
                            ",\n\t\t\"title\": " + json.Serialize(label[0]) +
                            ",\n\t\t\"upperCaseTitle\": " + json.Serialize(label[0].ToUpperInvariant()) + "\n\t}");
                    }
                    destination.Add(Path.Combine("Survival", "Gui", "Language", locale.Key, "inventoryDescriptions.json"),
                        ",\n" + String.Join(",\n", entries.ToArray()));
                }
            }
        }
        private static readonly Lazy<Catalog> Data = new Lazy<Catalog>(() => new Catalog());

        private static string CarryTarget(string id, string stock)
        {
            return "\titemOverrides[\"" + id + "\"] = itemOverrides[tostring(ITEMS." + stock + ")]\n" +
                "\tContainerInsertTargets[\"" + id + "\"] = ContainerInsertTargets[tostring(ITEMS." + stock + ")]\n";
        }

        private static string Recipe(string uuid, int seconds, params string[] inputs)
        {
            return ",\n\t{\n\t\t\"itemId\": \"" + uuid + "\",\n\t\t\"quantity\": 1,\n\t\t\"craftTime\": " +
                seconds + ",\n\t\t\"ingredientList\": [\n" + String.Join(",\n", inputs) + "\n\t\t]\n\t}";
        }

        private static string Ingredient(string id, int count)
        {
            return "\t\t\t{\n\t\t\t\t\"quantity\": " + count + ",\n\t\t\t\t\"itemId\": \"" + id + "\"\n\t\t\t}";
        }

        private static byte[] Resource(string file)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + file))
            {
                if (stream == null) throw new InvalidDataException("Missing portable machine resource " + file);
                using (MemoryStream bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    return bytes.ToArray();
                }
            }
        }

        internal static void AddStackBases(Dictionary<string, int> bases)
        {
            foreach (Part part in Data.Value.Machines) bases.Add(part.uuid, part.stackSize);
        }

        internal static void AddIcons(List<Atlas.IconAsset> catalog)
        {
            foreach (Part part in Data.Value.Machines)
                catalog.Add(new Atlas.IconAsset {
                    ModKey = Key, Uuid = part.uuid, ResourceName = Prefix + part.Model + ".png",
                    LegacyResourceNames = new[] { Prefix + "SidePort" + part.Model + ".png" }
                });
        }

        private static string IconBlock(string xml, Atlas.CatalogPlan plan, Catalog source)
        {
            var block = new StringBuilder("            <!-- SCRAPLAB PART: Portable Production icons. -->\n");
            foreach (Part part in source.Machines)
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


        internal static bool HasIcons(string text)
        {
            return text.Contains(Marker) || text.Contains(Collector) || text.Contains(Refiner);
        }

        private static int Unique(string text, string token)
        {
            int position = text.IndexOf(token, StringComparison.Ordinal);
            if (position < 0 || position != text.LastIndexOf(token, StringComparison.Ordinal))
                throw new InvalidDataException("A required Portable Production entry is missing, duplicated or edited.");
            return position;
        }

        internal static string RemoveSharedContribution(string relative, string text)
        {
            string block;
            if (relative == Xml)
            {
                if (!HasIcons(text)) return text;
                block = IconBlock(text, null, Data.Value);
            }
            else if (!Data.Value.Blocks.TryGetValue(relative, out block)) return text;
            string old;
            if (Data.Value.SideLabels.TryGetValue(relative, out old) && text.Contains(old)) block = old;
            if (text.Contains(block)) text = text.Remove(Unique(text, block), block.Length);
            if (HasIcons(text) || text.Contains(ShapePath) || text.Contains("obj_scraplab_mini_resource_collector") ||
                text.Contains("obj_scraplab_mini_refinebot"))
                throw new InvalidDataException("Partial or edited portable machine entries in " + Path.GetFileName(relative));
            return text;
        }

        private static string Insert(string relative, string clean, Atlas.CatalogPlan plan)
        {
            if (relative == Xml) return clean.Insert(Unique(clean, "        </Group>"), IconBlock(clean, plan, Data.Value));
            string anchor = null;
            switch (relative)
            {
                case Registry: anchor = "\t\t\"$SURVIVAL_DATA/Objects/Database/ShapeSets/interactive_shared.shapeset\","; break;
                case Manager: anchor = "\tITEMS.obj_craftbot_resourcecontainer,"; break;
                case Items: anchor = "\tobj_craftbot_resourcecontainer = sm.uuid.new( \"a930a42f-63ed-4fb0-933e-56ce8a889cc5\" ),"; break;
                case Carry:
                    Unique(clean, "local ContainerInsertTargets = {");
                    Unique(clean, "[tostring(ITEMS.obj_craftbot_resourcecontainer)]");
                    Unique(clean, "[tostring(ITEMS.obj_craftbot_refinery)]");
                    return clean.Insert(Unique(clean, "    return carryType, json.carryTypes, itemOverrides, json.carryTypePriority"),
                        Data.Value.Blocks[relative]);
            }
            int index = anchor != null ? Unique(clean, anchor) + anchor.Length :
                relative == Core ? ScrapLabCraftbotRecipeOrder.FindRecipeObjectEnd(clean, SmallChest) + 1 :
                clean.LastIndexOf("\n}", StringComparison.Ordinal);
            if (index < 0) throw new InvalidDataException("Unexpected inventory catalog layout.");
            return clean.Insert(index, Data.Value.Blocks[relative]);
        }
    }
}
