using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    internal static class StackSizeModifierPatchService
    {
        private const string ModKey = "StackSizeModifier";
        private const string DefinitionVersion = "1";
        private const int MaximumStackSize = 65535;
        private const string ReceiptFileName =
            "StackSizeModifier.active.json";

        private sealed class StackReceipt
        {
            public string DefinitionVersion { get; set; }
            public string SteamBuildId { get; set; }
            public string GameVersion { get; set; }
            public string CreatedUtc { get; set; }
            public StackSizeModifierSettings Settings { get; set; }
            public List<StackReceiptFile> Files { get; set; }
        }

        private sealed class StackReceiptFile
        {
            public string RelativePath { get; set; }
            public string SourceHash { get; set; }
            public string OutputHash { get; set; }
            public string BackupPath { get; set; }
            public List<StackReceiptEntry> Entries { get; set; }
        }

        private sealed class StackReceiptEntry
        {
            public string Uuid { get; set; }
            public string Category { get; set; }
            public bool OriginalHadStackSize { get; set; }
            public int OriginalStackSize { get; set; }
            public int InstalledStackSize { get; set; }
        }

        private sealed class ShapeFile
        {
            public string RelativePath;
            public string Path;
            public byte[] Bytes;
            public string Text;
            public Encoding Encoding;
            public bool HasBom;
            public string Newline;
            public List<ShapeEntry> Entries = new List<ShapeEntry>();
        }

        private sealed class ShapeEntry
        {
            public string Uuid;
            public string Name;
            public string Category;
            public int ObjectStart;
            public int ObjectEnd;
            public bool HasStackSize;
            public int StackSize;
            public int StackValueStart;
            public int StackValueLength;
            public int StackPropertyStart;
            public int StackPropertyEnd;
            public int StackLineStart;
            public int StackLineEnd;
            public int UuidKeyStart;
            public int UuidLineStart;
            public string UuidIndent;
        }

        private sealed class TextEdit
        {
            public int Start;
            public int Length;
            public string Value;
        }

        private sealed class JsonPropertyPosition
        {
            public int KeyStart;
            public int ValueStart;
            public int ValueLength;
        }

        private sealed class FilePlan
        {
            public ShapeFile File;
            public byte[] OutputBytes;
            public string OutputHash;
            public string SourceHash;
            public string BackupPath;
            public List<StackReceiptEntry> Entries;
        }

        private static readonly Dictionary<string, int> KnownCustomBases =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "a638a8aa-6f4f-41c2-9e31-702687066092", 5 },
                { "a34d9af0-4ba0-431d-b647-2d5435ecf138", 5 },
                { "bc7576a7-f226-459a-883c-e8460e955d63", 5 },
                { "02b5a169-d892-48cf-bdb3-c994347cbfa7", 5 },
                { "53dbc8c3-522d-4fa9-b50b-3af1c955b397", 5 },
                { "790d34b8-f006-47e4-9ebc-49a84a68ed16", 20 },
                { "33511c78-354b-4a60-af6b-778c427c47d5", 20 },
                { "5caa12e6-faf9-4311-91f2-b46ebb2c9ec2", 20 },
                { "c9413781-5a0e-4025-a2cb-bc2090803e50", 20 }
            };

        public static GamePatchResult GetStatus()
        {
            GamePatchResult result = NewResult();
            try
            {
                string gamePath = GamePatchService.FindGameInstall();
                if (String.IsNullOrEmpty(gamePath))
                    throw new InvalidOperationException(
                        "Scrap Mechanic was not found.");
                FillGameInfo(result, gamePath);
                StackReceipt receipt = LoadReceipt();
                if (receipt == null)
                {
                    result.Success = true;
                    result.Installed = false;
                    result.CanApply = true;
                    result.CompatibilityState = PatchCompatibilityState.KnownClean;
                    result.CompatibilityReason = String.Empty;
                    return result;
                }

                List<ShapeFile> files = Discover(gamePath);
                string problem;
                bool anyTracked;
                if (!ValidateInstalled(files, receipt,
                    out problem, out anyTracked))
                {
                    result.Success = true;
                    result.Installed = anyTracked;
                    result.CanApply = false;
                    result.CompatibilityState =
                        PatchCompatibilityState.PartialConflict;
                    result.CompatibilityReason = problem;
                    return result;
                }
                if (!anyTracked)
                {
                    DeleteReceipt();
                    result.Success = true;
                    result.Installed = false;
                    result.CanApply = true;
                    result.CompatibilityState =
                        PatchCompatibilityState.CompatibleUpdate;
                    result.CompatibilityReason =
                        "Steam restored the registered shape sets. Re-enable the modifier to apply it again.";
                    return result;
                }

                StackSizeModifierSettings desired = RequireSettings();
                bool needsUpdate =
                    !SettingsEqual(receipt.Settings, desired) ||
                    HasUntrackedEntries(files, receipt);
                result.Success = true;
                result.Installed = true;
                result.AlreadyPatched = !needsUpdate;
                result.NeedsUpdate = needsUpdate;
                result.CanApply = true;
                result.CompatibilityState = needsUpdate
                    ? PatchCompatibilityState.DefinitionUpdate
                    : PatchCompatibilityState.AdaptiveInstalled;
                result.CompatibilityReason = needsUpdate
                    ? "The saved multipliers or registered modded items changed. Apply the configuration update."
                    : ProfileDescription(receipt.Settings) +
                        " is active across registered Data, Survival, and ScrapLab items.";
                result.Mode = SettingsMode(receipt.Settings);
                return result;
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception.Message;
                return result;
            }
        }

        public static GamePatchResult SetEnabled(bool enabled)
        {
            if (GamePatchService.IsGameRunning())
                return Failure(
                    "Scrap Mechanic is running. Close the game completely before changing stack sizes.");
            string gamePath = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(gamePath))
                return Failure("Scrap Mechanic was not found.");
            GamePatchResult result = SetEnabledAt(
                gamePath,
                ProductPaths.LocalDataPath(
                    "Game Backups", "Scrap Mechanic", "Secret Mods"),
                enabled);
            return GameScriptCacheInvalidator.DeleteAfterChanges(
                gamePath, result);
        }

        internal static GamePatchResult SetEnabledAt(
            string gamePath, string backupRoot, bool enabled)
        {
            GamePatchResult result = NewResult();
            result.GamePath = gamePath;
            result.Installed = enabled;
            try
            {
                FillGameInfo(result, gamePath);
                SteamBuildInfo build = AdaptivePatchSupport.GetSteamBuild(
                    gamePath, result.GameVersion);
                if (!build.Valid)
                    throw new InvalidOperationException(
                        "The Steam installation could not be verified. " +
                        build.Error);

                List<ShapeFile> files = Discover(gamePath);
                if (files.Count == 0)
                    throw new InvalidDataException(
                        "No registered Data or Survival shape sets were found.");
                StackReceipt prior = LoadReceipt();
                if (prior != null)
                {
                    string issue;
                    bool anyTracked;
                    if (!ValidateInstalled(files, prior,
                        out issue, out anyTracked))
                        throw new InvalidDataException(issue);
                    if (!anyTracked)
                    {
                        DeleteReceipt();
                        prior = null;
                    }
                }

                List<FilePlan> plans = enabled
                    ? BuildInstallPlans(
                        files, RequireSettings(), prior, backupRoot)
                    : BuildRemovePlans(files, prior);
                if (!enabled && prior == null)
                {
                    result.Success = true;
                    result.Installed = false;
                    result.CanApply = true;
                    result.CompatibilityState =
                        PatchCompatibilityState.KnownClean;
                    result.CompatibilityReason =
                        "Stack Size Modifier is already removed.";
                    return result;
                }

                ApplyPlans(plans, enabled ? "install" : "remove");
                if (enabled)
                {
                    StackReceipt receipt = BuildReceipt(
                        plans, build, result.GameVersion,
                        RequireSettings());
                    try { SaveReceipt(receipt); }
                    catch
                    {
                        RollbackPlans(plans);
                        throw;
                    }
                }
                else
                    DeleteReceipt();

                result.Success = true;
                result.Installed = enabled;
                result.AlreadyPatched = enabled;
                result.NeedsUpdate = false;
                result.CanApply = true;
                result.FilesPatched = CountChanged(plans);
                result.CompatibilityState = enabled
                    ? PatchCompatibilityState.AdaptiveInstalled
                    : PatchCompatibilityState.KnownClean;
                result.CompatibilityReason = enabled
                    ? ProfileDescription(RequireSettings()) +
                        " applied to " + CountEntries(plans) +
                        " registered items."
                    : "Original stack tags and values were restored while unrelated shape-set changes were preserved.";
                result.Mode = enabled
                    ? SettingsMode(RequireSettings()) : String.Empty;
                result.Changes.Add(enabled
                    ? "Applied category stack multipliers across Data, Survival, and installed ScrapLab item shape sets."
                    : "Restored every managed stack size to its pre-install value or removed the added tag when vanilla omitted it.");
                result.Changes.Add(
                    "Processed both Data\\Objects\\Database\\shapesets.json and Survival\\Objects\\Database\\shapesets.json.");
                AdaptivePatchSupport.QueueBuildActivation(
                    result, ModKey, enabled);
                return result;
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception.Message;
                return result;
            }
        }

        internal static byte[] ComposeOwnedShapeBytes(
            string relativePath, byte[] originalBytes)
        {
            try
            {
                StackReceipt receipt = LoadReceipt();
                if (receipt == null ||
                    !StackSizeModifierPreferences.IsValid(receipt.Settings) ||
                    originalBytes == null ||
                    !relativePath.EndsWith(
                        ".shapeset", StringComparison.OrdinalIgnoreCase))
                    return originalBytes;
                ShapeFile file = ParseShapeFile(
                    relativePath, relativePath, originalBytes);
                List<StackReceiptEntry> ignored;
                string output = TransformInstall(
                    file, receipt.Settings, null, out ignored);
                return Render(file, output);
            }
            catch
            {
                return originalBytes;
            }
        }

        internal static int ScaleDeclaredStack(
            string category, int original)
        {
            try
            {
                StackReceipt receipt = LoadReceipt();
                if (receipt == null ||
                    !StackSizeModifierPreferences.IsValid(receipt.Settings))
                    return original;
                return Scale(original,
                    Multiplier(receipt.Settings, category));
            }
            catch { return original; }
        }

        private static List<FilePlan> BuildInstallPlans(
            List<ShapeFile> files,
            StackSizeModifierSettings settings,
            StackReceipt prior, string backupRoot)
        {
            Dictionary<string, StackReceiptEntry> bases =
                ReceiptEntryMap(prior);
            Dictionary<string, StackReceiptFile> priorFiles =
                ReceiptFileMap(prior);
            List<FilePlan> plans = new List<FilePlan>();
            foreach (ShapeFile file in files)
            {
                List<StackReceiptEntry> entries;
                string output = TransformInstall(
                    file, settings, bases, out entries);
                if (entries.Count == 0)
                    continue;
                byte[] outputBytes = Render(file, output);
                string sourceHash = AdaptivePatchSupport.Sha256(file.Bytes);
                StackReceiptFile priorFile;
                string backup = null;
                if (priorFiles.TryGetValue(file.RelativePath, out priorFile) &&
                    !String.IsNullOrEmpty(priorFile.BackupPath) &&
                    File.Exists(priorFile.BackupPath) &&
                    String.Equals(
                        AdaptivePatchSupport.Sha256(priorFile.BackupPath),
                        priorFile.SourceHash,
                        StringComparison.OrdinalIgnoreCase))
                    backup = priorFile.BackupPath;
                if (String.IsNullOrEmpty(backup))
                {
                    List<StackReceiptEntry> baselineEntries = entries;
                    bool sourceMayBeInstalled = false;
                    if (priorFile != null && priorFile.Entries != null)
                    {
                        baselineEntries = priorFile.Entries;
                        sourceMayBeInstalled = true;
                    }
                    backup = CaptureBaseBackup(
                        backupRoot, file, baselineEntries,
                        sourceMayBeInstalled);
                }
                plans.Add(new FilePlan
                {
                    File = file,
                    OutputBytes = outputBytes,
                    SourceHash = sourceHash,
                    OutputHash = AdaptivePatchSupport.Sha256(outputBytes),
                    BackupPath = backup,
                    Entries = entries
                });
            }
            return plans;
        }

        private static List<FilePlan> BuildRemovePlans(
            List<ShapeFile> files, StackReceipt receipt)
        {
            if (receipt == null)
                return new List<FilePlan>();
            Dictionary<string, ShapeFile> current =
                new Dictionary<string, ShapeFile>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
                current[file.RelativePath] = file;
            List<FilePlan> plans = new List<FilePlan>();
            foreach (StackReceiptFile tracked in receipt.Files)
            {
                ShapeFile file;
                if (!current.TryGetValue(tracked.RelativePath, out file))
                    continue;
                string output = TransformRemove(file, tracked.Entries);
                byte[] bytes = Render(file, output);
                plans.Add(new FilePlan
                {
                    File = file,
                    OutputBytes = bytes,
                    SourceHash = AdaptivePatchSupport.Sha256(file.Bytes),
                    OutputHash = AdaptivePatchSupport.Sha256(bytes),
                    BackupPath = tracked.BackupPath,
                    Entries = tracked.Entries
                });
            }
            return plans;
        }

        private static string TransformInstall(
            ShapeFile file, StackSizeModifierSettings settings,
            Dictionary<string, StackReceiptEntry> prior,
            out List<StackReceiptEntry> receiptEntries)
        {
            List<TextEdit> edits = new List<TextEdit>();
            receiptEntries = new List<StackReceiptEntry>();
            foreach (ShapeEntry entry in file.Entries)
            {
                StackReceiptEntry old = null;
                if (prior != null)
                    prior.TryGetValue(
                        EntryKey(file.RelativePath, entry.Uuid), out old);
                bool originalHad;
                int original;
                if (old != null)
                {
                    originalHad = old.OriginalHadStackSize;
                    original = old.OriginalStackSize;
                }
                else
                {
                    int known;
                    if (KnownCustomBases.TryGetValue(entry.Uuid, out known))
                    {
                        originalHad = true;
                        original = known;
                    }
                    else
                    {
                        originalHad = entry.HasStackSize;
                        original = entry.HasStackSize
                            ? entry.StackSize : 1;
                    }
                }
                int installed = Scale(
                    original, Multiplier(settings, entry.Category));
                if (entry.HasStackSize)
                {
                    if (entry.StackSize != installed)
                    {
                        edits.Add(new TextEdit
                        {
                            Start = entry.StackValueStart,
                            Length = entry.StackValueLength,
                            Value = installed.ToString()
                        });
                    }
                }
                else
                {
                    bool uuidOwnLine = IsWhitespaceOnly(
                        file.Text, entry.UuidLineStart,
                        entry.UuidKeyStart - entry.UuidLineStart);
                    edits.Add(new TextEdit
                    {
                        Start = uuidOwnLine
                            ? entry.UuidLineStart : entry.UuidKeyStart,
                        Length = 0,
                        Value = uuidOwnLine
                            ? entry.UuidIndent +
                                "\"stackSize\" : " + installed + "," +
                                file.Newline
                            : "\"stackSize\" : " + installed + ", "
                    });
                }
                receiptEntries.Add(new StackReceiptEntry
                {
                    Uuid = entry.Uuid,
                    Category = entry.Category,
                    OriginalHadStackSize = originalHad,
                    OriginalStackSize = original,
                    InstalledStackSize = installed
                });
            }
            return ApplyEdits(file.Text, edits);
        }

        private static string TransformRemove(
            ShapeFile file, List<StackReceiptEntry> tracked)
        {
            Dictionary<string, ShapeEntry> current =
                new Dictionary<string, ShapeEntry>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeEntry entry in file.Entries)
                current[entry.Uuid] = entry;
            List<TextEdit> edits = new List<TextEdit>();
            foreach (StackReceiptEntry original in tracked)
            {
                ShapeEntry entry;
                if (!current.TryGetValue(original.Uuid, out entry))
                    throw new InvalidDataException(
                        "The managed item " + original.Uuid +
                        " disappeared from " +
                        Path.GetFileName(file.RelativePath) + ".");
                if (!entry.HasStackSize ||
                    entry.StackSize != original.InstalledStackSize)
                    throw new InvalidDataException(
                        "A managed stack size in " +
                        Path.GetFileName(file.RelativePath) +
                        " was edited after installation.");
                if (original.OriginalHadStackSize)
                {
                    edits.Add(new TextEdit
                    {
                        Start = entry.StackValueStart,
                        Length = entry.StackValueLength,
                        Value = original.OriginalStackSize.ToString()
                    });
                }
                else
                {
                    int start;
                    int length;
                    GetInsertedPropertyRemoval(
                        file.Text, entry, out start, out length);
                    edits.Add(new TextEdit
                    {
                        Start = start,
                        Length = length,
                        Value = String.Empty
                    });
                }
            }
            return ApplyEdits(file.Text, edits);
        }

        private static bool ValidateInstalled(
            List<ShapeFile> files, StackReceipt receipt,
            out string problem, out bool anyTracked)
        {
            problem = String.Empty;
            anyTracked = false;
            bool foundInstalled = false;
            bool foundClean = false;
            Dictionary<string, ShapeEntry> current =
                new Dictionary<string, ShapeEntry>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
                foreach (ShapeEntry entry in file.Entries)
                    current[EntryKey(file.RelativePath, entry.Uuid)] = entry;
            foreach (StackReceiptFile file in receipt.Files)
            {
                if (file.Entries == null)
                    continue;
                foreach (StackReceiptEntry tracked in file.Entries)
                {
                    ShapeEntry entry;
                    if (!current.TryGetValue(
                        EntryKey(file.RelativePath, tracked.Uuid),
                        out entry))
                        continue;
                    bool installed = entry.HasStackSize &&
                        entry.StackSize == tracked.InstalledStackSize;
                    bool clean = tracked.OriginalHadStackSize
                        ? entry.HasStackSize &&
                            entry.StackSize == tracked.OriginalStackSize
                        : !entry.HasStackSize;
                    if (!installed && !clean)
                    {
                        problem = Path.GetFileName(file.RelativePath) +
                            " contains an edited, missing, or duplicated " +
                            "managed stack size for " + tracked.Uuid + ".";
                        return false;
                    }
                    // Values unchanged by a 1x category are neutral. An added
                    // field or a genuinely scaled value gives us an
                    // unambiguous installed/clean signal.
                    bool distinguishable =
                        !tracked.OriginalHadStackSize ||
                        tracked.OriginalStackSize !=
                            tracked.InstalledStackSize;
                    if (distinguishable)
                    {
                        if (installed) foundInstalled = true;
                        else foundClean = true;
                    }
                }
            }
            if (foundInstalled && foundClean)
            {
                problem = "Some managed stack sizes are installed while others " +
                    "were restored or edited. Verify the affected game files, " +
                    "then let ScrapLab re-probe them before applying again.";
                return false;
            }
            anyTracked = foundInstalled;
            return true;
        }

        private static bool HasUntrackedEntries(
            List<ShapeFile> files, StackReceipt receipt)
        {
            Dictionary<string, StackReceiptEntry> tracked =
                ReceiptEntryMap(receipt);
            foreach (ShapeFile file in files)
                foreach (ShapeEntry entry in file.Entries)
                    if (!tracked.ContainsKey(
                        EntryKey(file.RelativePath, entry.Uuid)))
                        return true;
            return false;
        }

        private static List<ShapeFile> Discover(string gamePath)
        {
            string[] registries =
            {
                Path.Combine(gamePath, "Data", "Objects", "Database",
                    "shapesets.json"),
                Path.Combine(gamePath, "Survival", "Objects", "Database",
                    "shapesets.json")
            };
            Dictionary<string, string> paths =
                new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
            Regex reference = new Regex(
                "\"(\\$[A-Z_]+/Objects/Database/ShapeSets/[^\"]+\\.shapeset)\"",
                RegexOptions.CultureInvariant);
            foreach (string registry in registries)
            {
                if (!File.Exists(registry))
                    throw new FileNotFoundException(
                        Path.GetFileName(Path.GetDirectoryName(registry)) +
                        " shapesets.json was not found.", registry);
                string text = File.ReadAllText(
                    registry, new UTF8Encoding(false, true));
                foreach (Match match in reference.Matches(text))
                {
                    string relative;
                    string full;
                    if (!ResolveReference(
                        gamePath, match.Groups[1].Value,
                        out relative, out full) ||
                        !File.Exists(full))
                        continue;
                    paths[relative] = full;
                }
            }

            List<ShapeFile> files = new List<ShapeFile>();
            foreach (KeyValuePair<string, string> pair in paths)
            {
                ShapeFile file = ParseShapeFile(
                    pair.Key, pair.Value,
                    File.ReadAllBytes(pair.Value));
                if (file.Entries.Count > 0)
                    files.Add(file);
            }
            files.Sort(delegate(ShapeFile left, ShapeFile right)
            {
                return StringComparer.OrdinalIgnoreCase.Compare(
                    left.RelativePath, right.RelativePath);
            });
            return files;
        }

        private static bool ResolveReference(
            string gamePath, string reference,
            out string relative, out string full)
        {
            const string game = "$GAME_DATA/";
            const string survival = "$SURVIVAL_DATA/";
            if (reference.StartsWith(game, StringComparison.Ordinal))
                relative = Path.Combine("Data",
                    reference.Substring(game.Length)
                        .Replace('/', Path.DirectorySeparatorChar));
            else if (reference.StartsWith(
                survival, StringComparison.Ordinal))
                relative = Path.Combine("Survival",
                    reference.Substring(survival.Length)
                        .Replace('/', Path.DirectorySeparatorChar));
            else
            {
                relative = null;
                full = null;
                return false;
            }
            full = Path.GetFullPath(Path.Combine(gamePath, relative));
            string root = Path.GetFullPath(gamePath)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (!full.StartsWith(root,
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(
                    "A shape-set registration escaped the game folder.");
            return true;
        }

        private static ShapeFile ParseShapeFile(
            string relative, string path, byte[] bytes)
        {
            bool bom = bytes.Length >= 3 &&
                bytes[0] == 0xEF && bytes[1] == 0xBB &&
                bytes[2] == 0xBF;
            int offset = bom ? 3 : 0;
            string text = new UTF8Encoding(false, true).GetString(
                bytes, offset, bytes.Length - offset);
            ShapeFile file = new ShapeFile
            {
                RelativePath = relative,
                Path = path,
                Bytes = bytes,
                Text = text,
                Encoding = new UTF8Encoding(false, true),
                HasBom = bom,
                Newline = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0
                    ? "\r\n" : "\n"
            };
            ParseList(file, "blockList", "blocks");
            ParseList(file, "partList", null);
            HashSet<string> unique = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (ShapeEntry entry in file.Entries)
                if (!unique.Add(entry.Uuid))
                    throw new InvalidDataException(
                        Path.GetFileName(relative) +
                        " contains duplicate inventory UUID " +
                        entry.Uuid + ".");
            return file;
        }

        private static void ParseList(
            ShapeFile file, string listName, string fixedCategory)
        {
            int key = file.Text.IndexOf(
                "\"" + listName + "\"", StringComparison.Ordinal);
            if (key < 0)
                return;
            int open = file.Text.IndexOf('[', key);
            if (open < 0)
                throw new InvalidDataException(
                    Path.GetFileName(file.RelativePath) +
                    " has an incomplete " + listName + ".");
            int close = FindMatching(file.Text, open, '[', ']');
            int index = open + 1;
            while (index < close)
            {
                SkipWhitespaceAndCommas(file.Text, ref index, close);
                if (index >= close)
                    break;
                if (file.Text[index] != '{')
                    throw new InvalidDataException(
                        Path.GetFileName(file.RelativePath) +
                        " contains an unsupported " + listName +
                        " entry.");
                int end = FindMatching(file.Text, index, '{', '}');
                string objectText = file.Text.Substring(
                    index, end - index + 1);
                Dictionary<string, object> data =
                    new JavaScriptSerializer().DeserializeObject(
                        objectText) as Dictionary<string, object>;
                if (data == null)
                    throw new InvalidDataException(
                        "A shape entry could not be decoded.");
                object uuidValue;
                string uuid = data.TryGetValue("uuid", out uuidValue)
                    ? Convert.ToString(uuidValue) : String.Empty;
                object shown;
                bool hidden = data.TryGetValue("showInInventory", out shown) &&
                    shown is bool && !(bool)shown;
                object nameValue;
                string name = data.TryGetValue("name", out nameValue)
                    ? Convert.ToString(nameValue) : String.Empty;
                if (!hidden && IsUuid(uuid) &&
                    !IsTool(file.RelativePath, name))
                {
                    string category = fixedCategory ??
                        Classify(file.RelativePath, data, name);
                    ShapeEntry entry = ReadShapeEntry(
                        file, index, end + 1, uuid, name, category);
                    file.Entries.Add(entry);
                }
                index = end + 1;
            }
        }

        private static ShapeEntry ReadShapeEntry(
            ShapeFile file, int start, int end,
            string uuid, string name, string category)
        {
            List<JsonPropertyPosition> stacks = FindTopLevelProperties(
                file.Text, start, end, "stackSize");
            if (stacks.Count > 1)
                throw new InvalidDataException(
                    name + " has duplicate stackSize fields.");
            List<JsonPropertyPosition> uuids = FindTopLevelProperties(
                file.Text, start, end, "uuid");
            if (uuids.Count != 1)
                throw new InvalidDataException(
                    name + " has an unreadable UUID field.");
            int uuidKey = uuids[0].KeyStart;
            int uuidLine = LineStart(file.Text, uuidKey);
            string indent = file.Text.Substring(
                uuidLine, uuidKey - uuidLine);
            ShapeEntry entry = new ShapeEntry
            {
                Uuid = uuid,
                Name = name,
                Category = category,
                ObjectStart = start,
                ObjectEnd = end,
                UuidKeyStart = uuidKey,
                UuidLineStart = uuidLine,
                UuidIndent = indent
            };
            if (stacks.Count == 1)
            {
                JsonPropertyPosition match = stacks[0];
                string number = file.Text.Substring(
                    match.ValueStart, match.ValueLength);
                int parsed;
                if (!Int32.TryParse(number, out parsed) || parsed < 1)
                    throw new InvalidDataException(
                        name + " has an invalid top-level stackSize value.");
                entry.HasStackSize = true;
                entry.StackSize = parsed;
                entry.StackValueStart = match.ValueStart;
                entry.StackValueLength = match.ValueLength;
                entry.StackPropertyStart = match.KeyStart;
                entry.StackPropertyEnd = match.ValueStart +
                    match.ValueLength;
                entry.StackLineStart = LineStart(
                    file.Text, match.KeyStart);
                entry.StackLineEnd = LineEndIncludingNewline(
                    file.Text, match.KeyStart);
            }
            return entry;
        }

        private static List<JsonPropertyPosition> FindTopLevelProperties(
            string text, int start, int end, string wanted)
        {
            List<JsonPropertyPosition> found =
                new List<JsonPropertyPosition>();
            int objectDepth = 0;
            int arrayDepth = 0;
            for (int index = start; index < end; index++)
            {
                char value = text[index];
                if (value == '{') { objectDepth++; continue; }
                if (value == '}') { objectDepth--; continue; }
                if (value == '[') { arrayDepth++; continue; }
                if (value == ']') { arrayDepth--; continue; }
                if (value != '"') continue;

                int stringStart = index;
                index++;
                StringBuilder decoded = new StringBuilder();
                bool escaped = false;
                for (; index < end; index++)
                {
                    char current = text[index];
                    if (escaped)
                    {
                        decoded.Append(current);
                        escaped = false;
                    }
                    else if (current == '\\') escaped = true;
                    else if (current == '"') break;
                    else decoded.Append(current);
                }
                if (index >= end)
                    throw new InvalidDataException(
                        "A shape-set JSON string is incomplete.");
                if (objectDepth != 1 || arrayDepth != 0 ||
                    !String.Equals(decoded.ToString(), wanted,
                        StringComparison.Ordinal))
                    continue;

                int cursor = index + 1;
                while (cursor < end && Char.IsWhiteSpace(text[cursor]))
                    cursor++;
                if (cursor >= end || text[cursor] != ':')
                    continue;
                cursor++;
                while (cursor < end && Char.IsWhiteSpace(text[cursor]))
                    cursor++;
                int valueStart = cursor;
                while (cursor < end && Char.IsDigit(text[cursor]))
                    cursor++;
                if (cursor == valueStart && wanted == "stackSize")
                    throw new InvalidDataException(
                        "A top-level stackSize is not a positive integer.");
                found.Add(new JsonPropertyPosition
                {
                    KeyStart = stringStart,
                    ValueStart = valueStart,
                    ValueLength = cursor - valueStart
                });
            }
            return found;
        }

        private static void GetInsertedPropertyRemoval(
            string text, ShapeEntry entry,
            out int start, out int length)
        {
            int lineEnd = entry.StackLineEnd;
            while (lineEnd > entry.StackLineStart &&
                (text[lineEnd - 1] == '\r' || text[lineEnd - 1] == '\n'))
                lineEnd--;
            string before = text.Substring(
                entry.StackLineStart,
                entry.StackPropertyStart - entry.StackLineStart);
            string after = text.Substring(
                entry.StackPropertyEnd,
                lineEnd - entry.StackPropertyEnd);
            if (String.IsNullOrWhiteSpace(before) &&
                String.Equals(after.Trim(), ",",
                    StringComparison.Ordinal))
            {
                start = entry.StackLineStart;
                length = entry.StackLineEnd - entry.StackLineStart;
                return;
            }

            start = entry.StackPropertyStart;
            int end = entry.StackPropertyEnd;
            while (end < text.Length &&
                (text[end] == ' ' || text[end] == '\t')) end++;
            if (end >= text.Length || text[end] != ',')
                throw new InvalidDataException(
                    "An inserted stackSize property no longer has its managed separator.");
            end++;
            while (end < text.Length &&
                (text[end] == ' ' || text[end] == '\t')) end++;
            length = end - start;
        }

        private static bool IsWhitespaceOnly(
            string text, int start, int length)
        {
            for (int index = start; index < start + length; index++)
                if (!Char.IsWhiteSpace(text[index])) return false;
            return true;
        }

        private static string Classify(
            string relative, Dictionary<string, object> data,
            string name)
        {
            object consumable;
            if (data.TryGetValue("consumable", out consumable) &&
                consumable is bool && (bool)consumable)
                return "consumables";
            string lower = relative.Replace('\\', '/').ToLowerInvariant();
            if (lower.IndexOf("treesaplings", StringComparison.Ordinal) >= 0)
                return "consumables";
            string file = Path.GetFileNameWithoutExtension(relative)
                .ToLowerInvariant();
            string[] interactiveFiles =
            {
                "interactive", "container", "cookbot", "craftbot",
                "mounted_guns", "beacon", "powertools", "lights",
                "survivalobject_lights", "interactive_upgradeable",
                "interactive_shared", "interactive_containers",
                "interactive_scrap", "networkstoragechest",
                "wirelessvacuumpipe", "raiddetector"
            };
            foreach (string value in interactiveFiles)
                if (file.IndexOf(value,
                    StringComparison.Ordinal) >= 0)
                    return "interactives";
            string[] interactiveProperties =
            {
                "scripted", "bearing", "controller", "spring",
                "steering", "seat", "piston", "logic"
            };
            foreach (string property in interactiveProperties)
                if (data.ContainsKey(property))
                    return "interactives";
            if (name.StartsWith(
                "obj_interactive_", StringComparison.OrdinalIgnoreCase))
                return "interactives";
            return "parts";
        }

        private static bool IsTool(string relative, string name)
        {
            string path = relative.Replace('\\', '/');
            return path.IndexOf("/tool_parts.shapeset",
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.StartsWith(
                    "obj_tool_", StringComparison.OrdinalIgnoreCase);
        }

        private static int FindMatching(
            string text, int start, char open, char close)
        {
            int depth = 0;
            bool quoted = false;
            bool escaped = false;
            for (int index = start; index < text.Length; index++)
            {
                char value = text[index];
                if (quoted)
                {
                    if (escaped) escaped = false;
                    else if (value == '\\') escaped = true;
                    else if (value == '"') quoted = false;
                    continue;
                }
                if (value == '"') quoted = true;
                else if (value == open) depth++;
                else if (value == close && --depth == 0) return index;
            }
            throw new InvalidDataException(
                "A JSON object or array is incomplete.");
        }

        private static void SkipWhitespaceAndCommas(
            string text, ref int index, int end)
        {
            while (index < end &&
                (Char.IsWhiteSpace(text[index]) || text[index] == ','))
                index++;
        }

        private static string ApplyEdits(
            string text, List<TextEdit> edits)
        {
            edits.Sort(delegate(TextEdit left, TextEdit right)
            {
                return right.Start.CompareTo(left.Start);
            });
            int previous = text.Length + 1;
            foreach (TextEdit edit in edits)
            {
                if (edit.Start < 0 || edit.Length < 0 ||
                    edit.Start + edit.Length > text.Length ||
                    edit.Start + edit.Length > previous)
                    throw new InvalidDataException(
                        "Generated stack-size edits overlapped.");
                text = text.Substring(0, edit.Start) + edit.Value +
                    text.Substring(edit.Start + edit.Length);
                previous = edit.Start;
            }
            return text;
        }

        private static byte[] Render(ShapeFile file, string text)
        {
            // Re-parse before any write. This proves that insertions and
            // removals left the complete shape-set JSON valid.
            new JavaScriptSerializer
            {
                MaxJsonLength = Int32.MaxValue
            }.DeserializeObject(text);
            byte[] body = file.Encoding.GetBytes(text);
            if (!file.HasBom)
                return body;
            byte[] output = new byte[body.Length + 3];
            output[0] = 0xEF;
            output[1] = 0xBB;
            output[2] = 0xBF;
            Buffer.BlockCopy(body, 0, output, 3, body.Length);
            return output;
        }

        private static void ApplyPlans(
            List<FilePlan> plans, string operation)
        {
            List<FilePlan> changed = new List<FilePlan>();
            try
            {
                foreach (FilePlan plan in plans)
                {
                    if (String.Equals(
                        plan.SourceHash, plan.OutputHash,
                        StringComparison.OrdinalIgnoreCase))
                        continue;
                    AdaptivePatchSupport.ReplaceFile(
                        plan.File.Path, plan.OutputBytes,
                        ModKey + "-" + operation);
                    changed.Add(plan);
                    if (!String.Equals(
                        AdaptivePatchSupport.Sha256(plan.File.Path),
                        plan.OutputHash,
                        StringComparison.OrdinalIgnoreCase))
                        throw new IOException(
                            Path.GetFileName(plan.File.Path) +
                            " failed final checksum verification.");
                }
            }
            catch
            {
                RollbackPlans(changed);
                throw;
            }
        }

        private static void RollbackPlans(List<FilePlan> plans)
        {
            for (int index = plans.Count - 1; index >= 0; index--)
            {
                FilePlan plan = plans[index];
                File.WriteAllBytes(plan.File.Path, plan.File.Bytes);
                if (!String.Equals(
                    AdaptivePatchSupport.Sha256(plan.File.Path),
                    plan.SourceHash,
                    StringComparison.OrdinalIgnoreCase))
                    throw new IOException(
                        "Stack Size Modifier rollback could not restore " +
                        Path.GetFileName(plan.File.Path) + ".");
            }
        }

        private static string CaptureBaseBackup(
            string backupRoot, ShapeFile file,
            List<StackReceiptEntry> entries, bool sourceMayBeInstalled)
        {
            byte[] baseline = file.Bytes;
            if (sourceMayBeInstalled)
            {
                try
                {
                    string restored = TransformRemove(file, entries);
                    baseline = Render(file, restored);
                }
                catch { baseline = file.Bytes; }
            }
            string hash = AdaptivePatchSupport.Sha256(baseline);
            string safe = file.RelativePath.Replace(':', '_')
                .Replace('\\', '_').Replace('/', '_');
            string directory = Path.Combine(
                backupRoot, ModKey, "Base");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(
                directory, safe + "." + hash + ".base");
            if (!File.Exists(path))
                File.WriteAllBytes(path, baseline);
            if (!String.Equals(
                AdaptivePatchSupport.Sha256(path), hash,
                StringComparison.OrdinalIgnoreCase))
                throw new IOException(
                    "The stack-size baseline backup failed checksum verification.");
            return path;
        }

        private static StackReceipt BuildReceipt(
            List<FilePlan> plans, SteamBuildInfo build,
            string gameVersion, StackSizeModifierSettings settings)
        {
            StackReceipt receipt = new StackReceipt
            {
                DefinitionVersion = DefinitionVersion,
                SteamBuildId = build.BuildId,
                GameVersion = gameVersion,
                CreatedUtc = DateTime.UtcNow.ToString("O"),
                Settings = CloneSettings(settings),
                Files = new List<StackReceiptFile>()
            };
            foreach (FilePlan plan in plans)
            {
                receipt.Files.Add(new StackReceiptFile
                {
                    RelativePath = plan.File.RelativePath,
                    SourceHash = AdaptivePatchSupport.Sha256(
                        plan.BackupPath),
                    OutputHash = plan.OutputHash,
                    BackupPath = plan.BackupPath,
                    Entries = plan.Entries
                });
            }
            return receipt;
        }

        private static StackReceipt LoadReceipt()
        {
            string path = ReceiptPath();
            if (!File.Exists(path))
                return null;
            try
            {
                StackReceipt receipt = new JavaScriptSerializer
                {
                    MaxJsonLength = Int32.MaxValue
                }.Deserialize<StackReceipt>(
                    File.ReadAllText(path,
                        new UTF8Encoding(false, true)));
                if (receipt == null || receipt.Files == null ||
                    !String.Equals(receipt.DefinitionVersion,
                        DefinitionVersion, StringComparison.Ordinal) ||
                    !StackSizeModifierPreferences.IsValid(receipt.Settings))
                    throw new InvalidDataException(
                        "The active Stack Size Modifier receipt is incomplete or unsupported.");
                return receipt;
            }
            catch (InvalidDataException) { throw; }
            catch (Exception exception)
            {
                throw new InvalidDataException(
                    "The active Stack Size Modifier receipt is unreadable. No game files were changed.",
                    exception);
            }
        }

        private static void SaveReceipt(StackReceipt receipt)
        {
            string path = ReceiptPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(
                    temporary,
                    new JavaScriptSerializer
                    {
                        MaxJsonLength = Int32.MaxValue
                    }.Serialize(receipt),
                    new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                try
                {
                    if (File.Exists(temporary))
                        File.Delete(temporary);
                }
                catch { }
            }
        }

        private static void DeleteReceipt()
        {
            string path = ReceiptPath();
            if (File.Exists(path))
                File.Delete(path);
        }

        private static string ReceiptPath()
        {
            return AdaptivePatchSupport.GetSharedStatePath(
                ReceiptFileName);
        }

        private static Dictionary<string, StackReceiptEntry>
            ReceiptEntryMap(StackReceipt receipt)
        {
            Dictionary<string, StackReceiptEntry> result =
                new Dictionary<string, StackReceiptEntry>(
                    StringComparer.OrdinalIgnoreCase);
            if (receipt == null || receipt.Files == null)
                return result;
            foreach (StackReceiptFile file in receipt.Files)
                if (file.Entries != null)
                    foreach (StackReceiptEntry entry in file.Entries)
                        result[EntryKey(file.RelativePath, entry.Uuid)] = entry;
            return result;
        }

        private static Dictionary<string, StackReceiptFile>
            ReceiptFileMap(StackReceipt receipt)
        {
            Dictionary<string, StackReceiptFile> result =
                new Dictionary<string, StackReceiptFile>(
                    StringComparer.OrdinalIgnoreCase);
            if (receipt != null && receipt.Files != null)
                foreach (StackReceiptFile file in receipt.Files)
                    result[file.RelativePath] = file;
            return result;
        }

        private static string EntryKey(string relative, string uuid)
        {
            return relative.Replace('/', '\\') + "|" + uuid;
        }

        private static StackSizeModifierSettings RequireSettings()
        {
            StackSizeModifierSettingsResult loaded =
                StackSizeModifierPreferences.Load();
            if (!loaded.Success ||
                !StackSizeModifierPreferences.IsValid(loaded.Settings))
                throw new InvalidDataException(
                    "The saved Stack Size Modifier profile is invalid.");
            return loaded.Settings;
        }

        private static int Multiplier(
            StackSizeModifierSettings settings, string category)
        {
            if (String.Equals(category, "blocks",
                StringComparison.OrdinalIgnoreCase)) return settings.Blocks;
            if (String.Equals(category, "interactives",
                StringComparison.OrdinalIgnoreCase)) return settings.Interactives;
            if (String.Equals(category, "consumables",
                StringComparison.OrdinalIgnoreCase)) return settings.Consumables;
            return settings.Parts;
        }

        private static int Scale(int original, int multiplier)
        {
            long value = (long)Math.Max(1, original) *
                Math.Max(1, multiplier);
            return (int)Math.Min(MaximumStackSize, value);
        }

        private static bool SettingsEqual(
            StackSizeModifierSettings left,
            StackSizeModifierSettings right)
        {
            return left != null && right != null &&
                left.Blocks == right.Blocks &&
                left.Interactives == right.Interactives &&
                left.Parts == right.Parts &&
                left.Consumables == right.Consumables;
        }

        private static StackSizeModifierSettings CloneSettings(
            StackSizeModifierSettings source)
        {
            return new StackSizeModifierSettings
            {
                SchemaVersion = source.SchemaVersion,
                GlobalPreset = source.GlobalPreset,
                Blocks = source.Blocks,
                Interactives = source.Interactives,
                Parts = source.Parts,
                Consumables = source.Consumables
            };
        }

        private static string ProfileDescription(
            StackSizeModifierSettings settings)
        {
            return String.Format(
                "Blocks {0}x, Interactives {1}x, Parts {2}x, Consumables {3}x",
                settings.Blocks, settings.Interactives,
                settings.Parts, settings.Consumables);
        }

        private static string SettingsMode(
            StackSizeModifierSettings settings)
        {
            return String.Format(
                "{0},{1},{2},{3}", settings.Blocks,
                settings.Interactives, settings.Parts,
                settings.Consumables);
        }

        private static void FillGameInfo(
            GamePatchResult result, string gamePath)
        {
            result.GamePath = gamePath;
            string executable = Path.Combine(
                gamePath, "Release", "ScrapMechanic.exe");
            if (!File.Exists(executable))
                throw new FileNotFoundException(
                    "ScrapMechanic.exe was not found.", executable);
            result.GameVersion = FileVersionInfo.GetVersionInfo(
                executable).FileVersion;
            SteamBuildInfo build = AdaptivePatchSupport.GetSteamBuild(
                gamePath, result.GameVersion);
            result.SteamBuildId = build.BuildId;
            result.Adaptive = true;
        }

        private static GamePatchResult NewResult()
        {
            return new GamePatchResult
            {
                Changes = new List<string>(),
                BatchItems = new List<GamePatchBatchItem>()
            };
        }

        private static GamePatchResult Failure(string message)
        {
            GamePatchResult result = NewResult();
            result.Success = false;
            result.Error = message;
            return result;
        }

        private static int LineStart(string text, int index)
        {
            int found = text.LastIndexOf('\n',
                Math.Max(0, index - 1));
            return found < 0 ? 0 : found + 1;
        }

        private static int LineEndIncludingNewline(
            string text, int index)
        {
            int found = text.IndexOf('\n', index);
            return found < 0 ? text.Length : found + 1;
        }

        private static bool IsUuid(string value)
        {
            Guid ignored;
            return Guid.TryParse(value, out ignored);
        }

        private static int CountChanged(List<FilePlan> plans)
        {
            int count = 0;
            foreach (FilePlan plan in plans)
                if (!String.Equals(
                    plan.SourceHash, plan.OutputHash,
                    StringComparison.OrdinalIgnoreCase)) count++;
            return count;
        }

        private static int CountEntries(List<FilePlan> plans)
        {
            int count = 0;
            foreach (FilePlan plan in plans)
                count += plan.Entries == null ? 0 : plan.Entries.Count;
            return count;
        }
    }
}
