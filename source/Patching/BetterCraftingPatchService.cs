using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    // Count-only decoration adjustments stay separate from the additive
    // recycling recipes, which share the stock Scrap Metal Block output.
    internal static partial class BetterCraftingPatchService
    {
        private const string Resource = "RaidRescue.Parts.BetterCrafting.DecorationRecipes.json";
        private static readonly Regex Quantity = new Regex("\"quantity\"\\s*:\\s*([0-9]+)",
            RegexOptions.CultureInvariant);

        private sealed class Rule
        {
            public string Title { get; set; }
            public string Id { get; set; }
            public string[] Inputs { get; set; }
            // Output quantity first, then ingredient quantities in native order.
            public int[] Before { get; set; }
            public int[] After { get; set; }
        }

        private sealed class Group
        {
            public string File { get; set; }
            public string CleanHash { get; set; }
            public Rule[] Rules { get; set; }
        }

        private static readonly Lazy<AdaptiveMultiFileModDefinition> Definition =
            new Lazy<AdaptiveMultiFileModDefinition>(Load);

        public static GamePatchResult GetStatus()
        {
            return AdaptiveMultiFileModService.GetStatus(Definition.Value);
        }

        public static GamePatchResult SetEnabled(bool enabled)
        {
            return AdaptiveMultiFileModService.SetEnabled(Definition.Value, enabled);
        }

        internal static GamePatchResult GetStatusAt(string gamePath)
        {
            return AdaptiveMultiFileModService.GetStatusAt(Definition.Value, gamePath);
        }

        internal static GamePatchResult SetEnabledAt(string gamePath, string backupRoot, bool enabled)
        {
            return AdaptiveMultiFileModService.SetEnabledAt(Definition.Value, gamePath, backupRoot, enabled);
        }

        private static AdaptiveMultiFileModDefinition Load()
        {
            Group[] groups;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            {
                if (stream == null) throw new InvalidDataException("Missing Better Crafting catalog.");
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    groups = new JavaScriptSerializer().Deserialize<Group[]>(reader.ReadToEnd());
            }
            var files = new List<AdaptiveModFileDefinition>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Group group in groups)
            {
                if (!Regex.IsMatch(group.File, @"^craftbot_[a-z_]+\.json$") ||
                    group.File == "craftbot_core.json" || !seen.Add(group.File) || group.Rules.Length == 0)
                    throw new InvalidDataException("Invalid Better Crafting recipe file.");
                var rules = new Dictionary<string, Rule>(StringComparer.OrdinalIgnoreCase);
                foreach (Rule rule in group.Rules)
                {
                    if (!seen.Add(rule.Id) || rule.Inputs.Length + 1 != rule.Before.Length ||
                        rule.After.Length != rule.Before.Length || rule.After[0] < rule.Before[0])
                        throw new InvalidDataException("Invalid recipe for " + rule.Title);
                    bool changed = false;
                    for (int i = 0; i < rule.After.Length; i++)
                    {
                        if (rule.After[i] <= 0 || rule.Before[i] <= 0 || (i > 0 && rule.After[i] > rule.Before[i]))
                            throw new InvalidDataException("Invalid quantity for " + rule.Title);
                        changed |= rule.Before[i] != rule.After[i];
                    }
                    if (!changed) throw new InvalidDataException("Empty recipe adjustment for " + rule.Title);
                    rules.Add(rule.Id, rule);
                }
                files.Add(new AdaptiveModFileDefinition {
                    RelativePath = Path.Combine("Survival", "CraftingRecipes", "craftbot", group.File),
                    DisplayName = group.File, KnownCleanHash = group.CleanHash, MatchByValue = true,
                    Guard = delegate(string t) { if (String.IsNullOrWhiteSpace(t)) throw new InvalidDataException("Empty recipe file."); },
                    Patch = delegate(string t) { return Change(t, rules, true); },
                    Unpatch = delegate(string t) { return Change(t, rules, false); }
                });
            }
            int count = seen.Count - files.Count;
            if (count != 61 || files.Count != 8) throw new InvalidDataException("Incomplete Better Crafting catalog.");
            AddRecycling(files);
            string detail = "Adjusted " + count + " decorative recipes and added four Craftbot recipes that recycle one Totebot Head into five Scrap Metal Blocks.";
            return new AdaptiveMultiFileModDefinition {
                ModKey = "BetterCrafting", DisplayName = "Better Crafting", DefinitionVersion = "2",
                PreviousVersion = "1", PreviousFileCount = 8,
                Files = files, InstalledReason = detail, RemovedReason = "Original Craftbot recipes restored.",
                InstallChanges = new List<string> { detail },
                UpgradeChanges = new List<string> { detail },
                RemoveChanges = new List<string> { "Restored the original Craftbot recipes and controls." }
            };
        }

        private static string Change(string input, Dictionary<string, Rule> rules, bool enable)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var output = new StringBuilder(input.Length);
            int cursor = 0;
            foreach (ScrapLabCraftbotRecipeOrder.Row row in ScrapLabCraftbotRecipeOrder.ReadRows(input))
            {
                Rule rule;
                if (!rules.TryGetValue(row.itemId, out rule)) continue;
                int[] before = enable ? rule.Before : rule.After;
                int[] after = enable ? rule.After : rule.Before;
                if (!seen.Add(row.itemId) || row.quantity != before[0] ||
                    row.ingredientList == null || row.ingredientList.Length != rule.Inputs.Length)
                    throw new InvalidDataException(rule.Title + " has changed or is duplicated.");
                for (int i = 0; i < rule.Inputs.Length; i++)
                {
                    ScrapLabCraftbotRecipeOrder.Ingredient item = row.ingredientList[i];
                    if (item == null || item.itemId != rule.Inputs[i] || item.quantity != before[i + 1])
                        throw new InvalidDataException(rule.Title + " ingredients have changed.");
                }

                string raw = input.Substring(row.Start, row.End - row.Start + 1);
                MatchCollection matches = Quantity.Matches(raw);
                int list = raw.IndexOf("\"ingredientList\"", StringComparison.Ordinal);
                if (matches.Count != before.Length || list < 0 || matches[0].Index > list || matches[1].Index < list)
                    throw new InvalidDataException("Unknown recipe layout for " + rule.Title);
                for (int i = 0; i < before.Length; i++)
                {
                    Capture token = matches[i].Groups[1];
                    if (token.Value != before[i].ToString(CultureInfo.InvariantCulture))
                        throw new InvalidDataException("Ambiguous recipe count for " + rule.Title);
                    if (after[i] == before[i]) continue;
                    int offset = row.Start + token.Index;
                    output.Append(input, cursor, offset - cursor);
                    output.Append(after[i].ToString(CultureInfo.InvariantCulture));
                    cursor = offset + token.Length;
                }
            }
            if (seen.Count != rules.Count) throw new InvalidDataException("A decorative Craftbot recipe is missing.");
            return output.Append(input, cursor, input.Length - cursor).ToString();
        }
    }
}
