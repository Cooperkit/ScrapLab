using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace RaidRescue
{
    internal static partial class BetterCraftingPatchService
    {
        internal const string Rewards = @"Survival\CraftingRecipes\craftbot\craftbot_rewards.json";
        internal const string Manager = @"Survival\Scripts\game\managers\RecipeManager.lua";
        internal const string Crafter = @"Survival\Scripts\game\interactables\Crafter.lua";
        private const string Scrap = "1f7ac0bb-ad45-4246-9817-59bdf7f7ab39";
        private const string RecipeMarker = "-- SCRAPLAB BETTER CRAFTING: Totebot recycling";
        private const string UnlockMarker = "-- SCRAPLAB BETTER CRAFTING: Scrap Metal Block";
        private const string UnlockAnchor = "\tITEMS.blk_metal1,";
        private const string Unlock = "\n\t" + UnlockMarker + "\n\tITEMS.blk_scrapmetal,";
        private static readonly string[] Heads = {
            "161786c1-1290-4817-8f8b-7f80de755a06", // Bass
            "4c6e27a2-4c35-4df3-9794-5e206fef9012", // Percussion
            "a052e116-f273-4d73-872c-924a97b86720", // Synth Voice
            "1c04327f-1de4-4b06-92a8-2c9b40e491aa"  // Blip
        };

        private static void AddRecycling(List<AdaptiveModFileDefinition> files)
        {
            files.Add(new AdaptiveModFileDefinition {
                RelativePath = Rewards, DisplayName = "craftbot_rewards.json", MatchByValue = true,
                KnownCleanHash = "5F21FAB19DCDBDFC597746E98FF02C97BB79BEB6808552EDA1F17450FF7A3017",
                Guard = RequireContent, Patch = AddRecipes, Unpatch = RemoveRecipes
            });
            files.Add(new AdaptiveModFileDefinition {
                RelativePath = Manager, DisplayName = "RecipeManager.lua", Marker = UnlockMarker,
                KnownCleanHash = "4290B7B0FF9370B5C6E4D3E98DD3AC62B3934A80DAB36A6EA7EE18D2C62400B5",
                Guard = RequireContent, Patch = AddUnlock,
                Unpatch = delegate(string text) { return ReplaceOne(text, UnlockAnchor + Unlock, UnlockAnchor); }
            });
            files.Add(new AdaptiveModFileDefinition {
                RelativePath = Crafter, DisplayName = "Crafter.lua", Marker = RecipeMarker,
                KnownCleanHash = "66C658BE391631177FAC33728271697139F77E5DE1B7E85C2BFD01B7D2296102",
                Guard = RequireContent,
                Patch = delegate(string text) { return ChangeCrafter(text, true); },
                Unpatch = delegate(string text) { return ChangeCrafter(text, false); }
            });
        }

        private static void RequireContent(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) throw new InvalidDataException("Missing Craftbot data.");
        }

        private static string ReplaceOne(string text, string from, string to)
        {
            if (AdaptivePatchSupport.Count(text, from) != 1)
                throw new InvalidDataException("The Totebot recycling integration is missing, changed or duplicated.");
            return text.Replace(from, to);
        }

        // Keep the four conversions together immediately after the four statues.
        // The selector survives grids which copy only top-level row properties.
        private static string RecipeBlock(int yieldCount)
        {
            var rows = new StringBuilder();
            foreach (string id in Heads)
                rows.Append(",\n\t{\n\t\t\"itemId\": \"" + Scrap + "\",\n\t\t\"quantity\": " +
                    yieldCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," +
                    "\n\t\t\"craftTime\": 5,\n\t\t\"scrapLabHead\": \"" + id + "\"," +
                    "\n\t\t\"ingredientList\": [\n\t\t\t{\n\t\t\t\t\"quantity\": 1," +
                    "\n\t\t\t\t\"itemId\": \"" + id + "\"\n\t\t\t}\n\t\t]\n\t}");
            return rows.ToString();
        }

        private static string AddRecipes(string text)
        {
            const string greenStatue = "03ae13a9-65a9-4c2f-8640-8235a8d9ed05";
            foreach (var row in ScrapLabCraftbotRecipeOrder.ReadRows(text))
                if (row.itemId == Scrap)
                    throw new InvalidDataException("Another recipe already produces Scrap Metal Blocks.");
            if (text.Contains("\"scrapLabHead\"")) throw new InvalidDataException("Edited Totebot recipes.");
            int end = ScrapLabCraftbotRecipeOrder.FindRecipeObjectEnd(text, greenStatue);
            return text.Insert(end + 1, RecipeBlock(10));
        }

        private static string RemoveRecipes(string text)
        {
            // Accept only one complete, unedited block from either generation.
            string block = RecipeBlock(10);
            string clean = ReplaceOne(text, text.Contains(block) ? block : RecipeBlock(5), "");
            if (clean.Contains("\"scrapLabHead\"")) throw new InvalidDataException("Unexpected duplicate Totebot recipes.");
            return clean;
        }

        private static string AddUnlock(string text)
        {
            if (text.Contains("ITEMS.blk_scrapmetal,") || text.Contains(UnlockMarker))
                throw new InvalidDataException("A Scrap Metal Block unlock already exists.");
            return ReplaceOne(text, UnlockAnchor, UnlockAnchor + Unlock);
        }

        private static string LoadSelector(string file)
        {
            string name = "RaidRescue.Parts.BetterCrafting." + file;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (stream == null) throw new InvalidDataException("Missing Totebot recipe selector.");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd().Replace("\r\n", "\n").TrimEnd() + "\n\n";
            }
        }

        private static readonly Lazy<string> Selector = new Lazy<string>(() => LoadSelector("TotebotRecycling.lua"));
        private static readonly Lazy<string> SelectorV2 = new Lazy<string>(() => LoadSelector("TotebotRecyclingV2.lua"));

        private static string Edit(string text, string original, string replacement, bool install)
        {
            return install ? ReplaceOne(text, original, replacement) : ReplaceOne(text, replacement, original);
        }

        private static string ChangeCrafter(string text, bool install)
        {
            const string open = "self.cl.guiInterface:open()";
            const string click = "function Crafter.cl_onRecipeGridItemClickedNew( self, gridName, index, data )";
            const string craft = "function Crafter.cl_onCraft( self, buttonName, index, data )";
            const string server = "function Crafter.sv_n_craft( self, params, player )\n\tlocal recipe = self:getRecipeByUuid( params.itemId )";
            if (install && (text.Contains("scrapLabSelectedHead") || text.Contains("scrapLabRecycleRecipe") ||
                text.Contains("scrapLabChosenHead") || text.Contains("scrapLabRequestRecycling") || text.Contains(RecipeMarker)))
                throw new InvalidDataException("Partial Craftbot recycling controls.");
            if (!install && text.Contains(SelectorV2.Value))
                return RemoveCrafterV2(text, click, craft, server);
            // Marking a recipe seen refreshes the grid while the user still has it selected.
            text = Edit(text, open, "self.cl.scrapLabChosenHead = nil\n\t\t\t" + open, install);
            text = Edit(text, click, Selector.Value + click +
                "\n\tself.cl.scrapLabChosenHead = scrapLabSelectedHead( self, index, data )", install);
            text = Edit(text, craft, craft +
                "\n\tif scrapLabRequestRecycling( self, index, data ) then return end", install);
            return Edit(text, server, server +
                "\n\tif self.crafter.recipeSets == CraftbotRecipeSets and tostring( params.itemId ) == scrapLabMetal then" +
                "\n\t\trecipe = scrapLabRecycleRecipe( self, params, player )" +
                "\n\t\tif not recipe then return end" +
                "\n\tend", install);
        }

        // Exact v2 removal for installed 2.16.1 and 2.17.0 patches, including
        // when another mod needs to check the shared Crafter.lua baseline.
        private static string RemoveCrafterV2(string text, string click, string craft, string server)
        {
            const string refresh = "function Crafter.cl_updateRecipeGrid( self )";
            text = Edit(text, refresh, refresh + "\n\tself.cl.scrapLabChosenHead = nil", false);
            text = Edit(text, click, SelectorV2.Value + click +
                "\n\tself.cl.scrapLabChosenHead = scrapLabSelectedHead( self, index, data )", false);
            text = Edit(text, craft, craft +
                "\n\tif data.itemId == scrapLabMetal and self.crafter.recipeSets == CraftbotRecipeSets then" +
                "\n\t\tlocal head = scrapLabSelectedHead( self, index, data )" +
                "\n\t\tif not head and not data.ingredientList and not data.scrapLabHead then head = self.cl.scrapLabChosenHead end" +
                "\n\t\tif scrapLabHeads[head] and RecipeManager.Cl_IsUnlocked( data.itemId ) then" +
                "\n\t\t\tself.network:sendToServer( \"sv_n_craft\", { itemId = data.itemId, scrapLabHead = head } )" +
                "\n\t\tend" +
                "\n\t\treturn" +
                "\n\tend", false);
            return Edit(text, server, server +
                "\n\tif params.itemId == scrapLabMetal and self.crafter.recipeSets == CraftbotRecipeSets then" +
                "\n\t\trecipe = scrapLabRecycleRecipe( self, params.scrapLabHead )" +
                "\n\tend", false);
        }

        internal static string RemoveSharedContribution(string relative, string text)
        {
            if (relative == Manager && text.Contains(UnlockMarker))
                return ReplaceOne(text, UnlockAnchor + Unlock, UnlockAnchor);
            if (relative == Crafter && text.Contains(RecipeMarker)) return ChangeCrafter(text, false);
            return text;
        }
    }
}
