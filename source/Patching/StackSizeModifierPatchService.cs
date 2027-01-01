using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    internal static class StackSizeModifierPatchService
    {
        private const string ModKey = "StackSizeModifier";
        private const string DefinitionVersion = "4";
        private const string PreviousDefinitionVersion = "3";
        private const string CoverageDefinitionVersion = "2";
        private const string LegacyDefinitionVersion = "1";
        private const int ImplicitShapeStackSize = 5;
        private const int MaximumStackSize = 65535;
        private const string ReceiptFileName =
            "StackSizeModifier.active.json";
        private const string SurvivalGameRelative =
            @"Survival\Scripts\game\SurvivalGame.lua";
        private const string LegacyAuditLoader =
            "\n-- SCRAPLAB STACK SIZE AUDIT v1\n" +
            "dofile( \"$SURVIVAL_DATA/Scripts/ScrapLab/Diagnostics/StackSizeAudit.lua\" )\n" +
            "-- END SCRAPLAB STACK SIZE AUDIT v1\n";

        private sealed class StackReceipt
        {
            public string DefinitionVersion { get; set; }
            public string SteamBuildId { get; set; }
            public string GameVersion { get; set; }
            public string CreatedUtc { get; set; }
            public StackSizeModifierSettings Settings { get; set; }
            public List<StackReceiptFile> Files { get; set; }
            public int RequiredCount { get; set; }
            public int ExemptCount { get; set; }
            public int DuplicateSourceCount { get; set; }
            public string CatalogHash { get; set; }
            public string AuditFormatVersion { get; set; }
            public List<StackRuntimeFile> RuntimeFiles { get; set; }
        }

        private sealed class StackRuntimeFile
        {
            public string RelativePath { get; set; }
            public string SourceHash { get; set; }
            public string OutputHash { get; set; }
            public bool SourceExisted { get; set; }
            public string BackupPath { get; set; }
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
            public string ExemptReason { get; set; }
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
            public List<ShapeExemption> Exemptions =
                new List<ShapeExemption>();
            public int ExemptCount;
        }

        private sealed class ShapeExemption
        {
            public string Uuid;
            public string Name;
            public string ListName;
            public string Reason;
            public int StackSize;
        }

        private sealed class ShapeEntry
        {
            public string Uuid;
            public string Name;
            public string Category;
            public string ExemptReason;
            public string ListName;
            public int ObjectStart;
            public int ObjectEnd;
            public bool HasStackSize;
            public int StackSize;
            public int CanonicalBase = -1;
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

        private sealed class RuntimePlan
        {
            public string RelativePath;
            public string Path;
            public bool SourceExisted;
            public byte[] SourceBytes;
            public byte[] OutputBytes;
            public string SourceHash;
            public string OutputHash;
        }

        private static readonly Dictionary<string, int> KnownCustomBases =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "a638a8aa-6f4f-41c2-9e31-702687066092", 5 },
                { "a34d9af0-4ba0-431d-b647-2d5435ecf138", 5 },
                { "bc7576a7-f226-459a-883c-e8460e955d63", 5 },
                { BetterPlasmaDrillsPatchService.Level4Uuid, 5 },
                { BetterPlasmaDrillsPatchService.Level5Uuid, 5 },
                { "790d34b8-f006-47e4-9ebc-49a84a68ed16", 20 },
                { "33511c78-354b-4a60-af6b-778c427c47d5", 20 },
                { "5caa12e6-faf9-4311-91f2-b46ebb2c9ec2", 20 },
                { "c9413781-5a0e-4025-a2cb-bc2090803e50", 20 }
            };

        static StackSizeModifierPatchService()
        {
            AerodynamicWingsPatchService.AddStackBases(KnownCustomBases);
            PortableProductionPatchService.AddStackBases(KnownCustomBases);
        }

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
                CanonicalizeCatalog(files);
                string problem;
                bool anyTracked;
                SteamBuildInfo currentBuild = AdaptivePatchSupport.GetSteamBuild(gamePath, result.GameVersion);
                bool gameUpdated = IsNewReceiptBuild(receipt, currentBuild);
                if (gameUpdated) RebaseVerifiedCatalogs(files, receipt);
                if (!ValidateInstalledForBuild(files, receipt,
                    out problem, out anyTracked, gameUpdated))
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
                    bool orphanedCatalogEntries =
                        HasUntrackedEntries(files, receipt);
                    if (HasLegacyRuntimeState(receipt))
                    {
                        result.Success = true;
                        result.Installed = false;
                        result.NeedsUpdate = true;
                        result.CanApply = true;
                        result.CompatibilityState =
                            PatchCompatibilityState.DefinitionUpdate;
                        result.CompatibilityReason =
                            "The stack profile was restored, but retired diagnostic files remain. Re-enable Stack Size Modifier to remove them while applying the current profile.";
                        return result;
                    }
                    if (orphanedCatalogEntries)
                    {
                        result.Success = true;
                        result.Installed = false;
                        result.NeedsUpdate = true;
                        result.CanApply = true;
                        result.CompatibilityState =
                            PatchCompatibilityState.DefinitionUpdate;
                        result.CompatibilityReason =
                            "Steam restored the previously tracked shape sets, but newly registered ScrapLab items still need to be reconciled. Apply UPDATE before disabling the modifier.";
                        return result;
                    }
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
                string catalogHash = CatalogHash(files, receipt);
                bool definitionChanged = !String.Equals(
                    receipt.DefinitionVersion, DefinitionVersion,
                    StringComparison.Ordinal);
                bool settingsChanged = !SettingsEqual(
                    receipt.Settings, desired);
                bool untracked = HasUntrackedEntries(files, receipt);
                bool catalogChanged = !String.Equals(
                    receipt.CatalogHash, catalogHash,
                    StringComparison.OrdinalIgnoreCase);
                bool needsUpdate = gameUpdated || definitionChanged || settingsChanged ||
                    untracked || catalogChanged;
                result.Success = true;
                result.Installed = true;
                result.AlreadyPatched = !needsUpdate;
                result.NeedsUpdate = needsUpdate;
                result.CanApply = true;
                result.CompatibilityState = needsUpdate
                    ? PatchCompatibilityState.DefinitionUpdate
                    : PatchCompatibilityState.AdaptiveInstalled;
                result.CompatibilityReason = gameUpdated
                    ? "Steam updated the game. Apply UPDATE to reconcile verified original and installed stack values while preserving the existing profile."
                    : definitionChanged
                    ? "Stack Size Modifier definition 4 is available. Apply UPDATE to remove the retired in-game stack test commands and their runtime files."
                    : untracked || catalogChanged
                    ? "The registered item catalog changed. Apply UPDATE so every visible item is covered before disabling the mod."
                    : settingsChanged
                    ? "The saved multiplier profile changed. Apply UPDATE to use the new limits."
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
                CanonicalizeCatalog(files);
                if (files.Count == 0)
                    throw new InvalidDataException(
                        "No registered Data or Survival shape sets were found.");
                StackReceipt prior = LoadReceipt();
                if (prior != null)
                {
                    if (IsNewReceiptBuild(prior, build)) RebaseVerifiedCatalogs(files, prior);
                    string issue;
                    bool anyTracked;
                    if (!ValidateInstalledForBuild(files, prior,
                        out issue, out anyTracked, IsNewReceiptBuild(prior, build)))
                        throw new InvalidDataException(issue);
                    if (!anyTracked)
                    {
                        if (!HasLegacyRuntimeState(prior) &&
                            !HasUntrackedEntries(files, prior))
                        {
                            DeleteReceipt();
                            prior = null;
                        }
                    }
                }
                if (!enabled && prior != null &&
                    HasUntrackedEntries(files, prior))
                    throw new InvalidDataException(
                        "The registered item catalog changed after Stack Size " +
                        "Modifier was installed. Apply its UPDATE first so " +
                        "every new item is recorded before disabling it.");

                List<FilePlan> plans = enabled
                    ? BuildInstallPlans(
                        files, RequireSettings(), prior, backupRoot)
                    : BuildRemovePlans(files, prior, build);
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

                // Definition 4 deliberately has no in-game diagnostic. Updating
                // an older installation removes its loader and owned files in
                // the same atomic transaction as the stack profile migration.
                List<RuntimePlan> runtimePlans =
                    BuildRuntimeRemovePlans(gamePath, prior);
                ApplyTransaction(plans, runtimePlans,
                    enabled ? "install" : "remove");
                if (enabled)
                {
                    StackReceipt receipt = BuildReceipt(
                        plans, build, result.GameVersion,
                        RequireSettings(), files, runtimePlans);
                    try { SaveReceipt(receipt); }
                    catch
                    {
                        RollbackTransaction(plans, runtimePlans);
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
                result.FilesPatched = CountChanged(plans) +
                    CountChanged(runtimePlans);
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

        // A matching timestamp is not required for our own recorded output.
        // A different build's receipt alone is never sufficient. Reconstruct
        // the entire current native catalog below for the cross-build case.
        internal static bool IsTrustedInstalledShape(
            string relativePath, string currentHash, SteamBuildInfo build)
        {
            if (build == null || !build.Valid ||
                String.IsNullOrEmpty(relativePath) ||
                String.IsNullOrEmpty(currentHash) ||
                !relativePath.EndsWith(".shapeset", StringComparison.OrdinalIgnoreCase))
                return false;
            try
            {
                StackReceipt receipt = LoadReceipt();
                if (receipt == null || receipt.Files == null ||
                    !StackSizeModifierPreferences.IsValid(receipt.Settings))
                    return false;
                bool sameBuild = String.Equals(receipt.SteamBuildId, build.BuildId,
                    StringComparison.Ordinal);
                bool powerTools = String.Equals(relativePath,
                    @"Survival\Objects\Database\ShapeSets\powertools.shapeset",
                    StringComparison.OrdinalIgnoreCase);
                long originalBuild;
                if (!sameBuild && (!powerTools || build.BuildId != SteamUpdateRepair.VerifiedBuildId ||
                    !Int64.TryParse(receipt.SteamBuildId, out originalBuild) || originalBuild <= 0 ||
                    originalBuild >= Int64.Parse(build.BuildId))) return false;
                foreach (StackReceiptFile file in receipt.Files)
                {
                    if (!String.Equals(file.RelativePath, relativePath,
                            StringComparison.OrdinalIgnoreCase)) continue;
                    if (sameBuild && String.Equals(file.OutputHash, currentHash,
                            StringComparison.OrdinalIgnoreCase)) return true;
                    // Removing an additive part mod can return this file to
                    // the stacked baseline after coverage was refreshed.
                    // Accept only the complete output regenerated from our
                    // checksum-verified baseline, never just matching values.
                    if (String.IsNullOrEmpty(file.BackupPath) ||
                        !File.Exists(file.BackupPath)) return false;
                    byte[] baseline = File.ReadAllBytes(file.BackupPath);
                    if (!String.Equals(AdaptivePatchSupport.Sha256(baseline),
                            file.SourceHash, StringComparison.OrdinalIgnoreCase))
                        return false;
                    ShapeFile source = ParseShapeFile(
                        relativePath, relativePath, baseline);
                    List<StackReceiptEntry> entries;
                    byte[] output = Render(source, TransformInstall(
                        source, receipt.Settings, null, out entries));
                    if (sameBuild && String.Equals(AdaptivePatchSupport.Sha256(output),
                            currentHash, StringComparison.OrdinalIgnoreCase))
                        return true;
                    if (!powerTools) return false;
                    // The retained baseline may itself contain advanced drills
                    // from before a Steam update. Their exact reversible shape
                    // definition is the only additional variant accepted here.
                    if (source.Entries.Exists(e => IsAdvancedDrill(e.Uuid)))
                    {
                        ShapeFile generated = ParseShapeFile(
                            relativePath, relativePath, output);
                        string clean = BetterPlasmaDrillsPatchService.UnpatchShapesText(
                            generated.Text.Replace("\r\n", "\n"));
                        output = Render(generated,
                            clean.Replace("\n", generated.Newline));
                        entries.RemoveAll(e => IsAdvancedDrill(e.Uuid));
                    }
                    if (!String.Equals(AdaptivePatchSupport.Sha256(output), currentHash,
                            StringComparison.OrdinalIgnoreCase)) return false;
                    if (sameBuild) return true;
                    // All Mods can remove the drills while the user keeps a
                    // separate stack profile from before the Steam update.
                    // Undo that profile in memory and verify every native byte.
                    ShapeFile stripped = ParseShapeFile(relativePath, relativePath, output);
                    byte[] native = Render(stripped, TransformRemove(stripped, entries));
                    return SteamUpdateRepair.IsVerifiedNative(relativePath,
                        AdaptivePatchSupport.Sha256(native));
                }
            }
            catch { }
            return false;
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

        // Owned ScrapLab shape sets may outlive the active stack receipt when
        // Steam Verify restores the official registries. Recognize only the
        // byte-exact outputs that this patcher can generate from the trusted
        // embedded asset. This keeps safe stack-only composition from being
        // mistaken for a third-party edit without accepting arbitrary JSON.
        internal static bool IsKnownOwnedShapeVariant(
            string relativePath, byte[] originalBytes, byte[] candidateBytes)
        {
            if (originalBytes == null || candidateBytes == null)
                return false;
            if (String.IsNullOrEmpty(relativePath) ||
                !relativePath.EndsWith(
                    ".shapeset", StringComparison.OrdinalIgnoreCase))
                return BytesEqual(originalBytes, candidateBytes);
            try
            {
                StackReceipt active = LoadReceipt();
                if (active != null &&
                    StackSizeModifierPreferences.IsValid(active.Settings))
                    return BytesEqual(
                        ComposeOwnedShapeBytes(
                            relativePath, originalBytes),
                        candidateBytes);
                if (BytesEqual(originalBytes, candidateBytes))
                    return true;
                for (int multiplier =
                        StackSizeModifierPreferences.MinimumMultiplier;
                    multiplier <=
                        StackSizeModifierPreferences.MaximumMultiplier;
                    multiplier++)
                {
                    ShapeFile file = ParseShapeFile(
                        relativePath, relativePath, originalBytes);
                    StackSizeModifierSettings settings =
                        new StackSizeModifierSettings
                        {
                            SchemaVersion =
                                StackSizeModifierPreferences.CurrentSchemaVersion,
                            GlobalPreset = multiplier,
                            Blocks = multiplier,
                            Interactives = multiplier,
                            Parts = multiplier,
                            Consumables = multiplier
                        };
                    List<StackReceiptEntry> ignored;
                    byte[] generated = Render(
                        file, TransformInstall(
                            file, settings, null, out ignored));
                    if (BytesEqual(generated, candidateBytes))
                        return true;
                }
            }
            catch { }
            return false;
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
            ValidateDuplicateBases(files, bases);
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

        private static void CanonicalizeCatalog(List<ShapeFile> files)
        {
            Dictionary<string, List<ShapeEntry>> groups =
                new Dictionary<string, List<ShapeEntry>>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
            {
                foreach (ShapeEntry entry in file.Entries)
                {
                    List<ShapeEntry> group;
                    if (!groups.TryGetValue(entry.Uuid, out group))
                    {
                        group = new List<ShapeEntry>();
                        groups[entry.Uuid] = group;
                    }
                    group.Add(entry);
                }
            }
            foreach (KeyValuePair<string, List<ShapeEntry>> pair in groups)
            {
                bool blocks = false;
                bool consumables = false;
                bool interactives = false;
                foreach (ShapeEntry entry in pair.Value)
                {
                    blocks |= String.Equals(entry.Category, "blocks",
                        StringComparison.OrdinalIgnoreCase);
                    consumables |= String.Equals(entry.Category, "consumables",
                        StringComparison.OrdinalIgnoreCase);
                    interactives |= String.Equals(entry.Category, "interactives",
                        StringComparison.OrdinalIgnoreCase);
                }
                if (blocks && pair.Value.Exists(delegate(ShapeEntry value)
                    { return !String.Equals(value.Category, "blocks",
                        StringComparison.OrdinalIgnoreCase); }))
                    throw new InvalidDataException(
                        "Registered UUID " + pair.Key +
                        " conflicts between block and part catalogs.");
                string category = blocks ? "blocks" :
                    (consumables ? "consumables" :
                    (interactives ? "interactives" : "parts"));
                foreach (ShapeEntry entry in pair.Value)
                    entry.Category = category;
            }
        }

        private static void ValidateDuplicateBases(
            List<ShapeFile> files,
            Dictionary<string, StackReceiptEntry> prior)
        {
            Dictionary<string, int> explicitBases =
                new Dictionary<string, int>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
                foreach (ShapeEntry entry in file.Entries)
                {
                    StackReceiptEntry old;
                    int value = 0;
                    bool hasExplicitBase = false;
                    if (prior != null && prior.TryGetValue(
                            EntryKey(file.RelativePath, entry.Uuid), out old))
                    {
                        // Definitions 1 and 2 recorded a synthetic base of one
                        // when vanilla omitted stackSize. Scrap Mechanic only
                        // returns one for unknown UUIDs and tools; a registered
                        // shape without the property uses the engine default of
                        // five. Reconstruct that real baseline while preserving
                        // OriginalHadStackSize for byte-exact removal.
                        // An implicit default is not an explicit declaration.
                        // New catalogs may register the same UUID with its real
                        // stack size; keep per-file absence for exact removal.
                        hasExplicitBase = old.OriginalHadStackSize;
                        value = OriginalBase(old);
                    }
                    else if (KnownCustomBases.TryGetValue(entry.Uuid,
                            out value))
                        hasExplicitBase = true;
                    else if (entry.HasStackSize)
                    {
                        hasExplicitBase = true;
                        value = entry.StackSize;
                    }
                    if (!hasExplicitBase)
                        continue;
                    int existing;
                    if (explicitBases.TryGetValue(entry.Uuid, out existing) &&
                        existing != value)
                        throw new InvalidDataException(
                            "Registered UUID " + entry.Uuid +
                            " has conflicting explicit vanilla stack sizes (" +
                            existing + " and " + value + ").");
                    explicitBases[entry.Uuid] = value;
                }
            foreach (ShapeFile file in files)
                foreach (ShapeEntry entry in file.Entries)
                {
                    int value;
                    entry.CanonicalBase = explicitBases.TryGetValue(
                        entry.Uuid, out value) ? value :
                        ImplicitShapeStackSize;
                }
        }

        private static bool IsAdvancedDrill(string uuid)
        {
            return String.Equals(uuid, BetterPlasmaDrillsPatchService.Level4Uuid,
                       StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(uuid, BetterPlasmaDrillsPatchService.Level5Uuid,
                       StringComparison.OrdinalIgnoreCase);
        }

        private static List<FilePlan> BuildRemovePlans(
            List<ShapeFile> files, StackReceipt receipt, SteamBuildInfo build)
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
                List<StackReceiptEntry> entries = tracked.Entries;
                // The stack profile may have been refreshed with both optional
                // drills installed, then outlived their removal. Only omit the
                // pair after verifying the entire regenerated stacked file.
                if (String.Equals(file.RelativePath,
                        @"Survival\Objects\Database\ShapeSets\powertools.shapeset",
                        StringComparison.OrdinalIgnoreCase) &&
                    !file.Entries.Exists(e => IsAdvancedDrill(e.Uuid)) &&
                    entries.FindAll(e => IsAdvancedDrill(e.Uuid)).Count == 2 &&
                    IsTrustedInstalledShape(file.RelativePath,
                        AdaptivePatchSupport.Sha256(file.Bytes), build))
                    entries = entries.FindAll(e => !IsAdvancedDrill(e.Uuid));
                string output = TransformRemove(file, entries);
                byte[] bytes = Render(file, output);
                plans.Add(new FilePlan
                {
                    File = file,
                    OutputBytes = bytes,
                    SourceHash = AdaptivePatchSupport.Sha256(file.Bytes),
                    OutputHash = AdaptivePatchSupport.Sha256(bytes),
                    BackupPath = tracked.BackupPath,
                    Entries = entries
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
                    original = OriginalBase(old);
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
                            ? entry.StackSize : ImplicitShapeStackSize;
                    }
                }
                int installed = !String.IsNullOrEmpty(entry.ExemptReason)
                    ? original
                    : Scale(
                        entry.CanonicalBase >= 0
                            ? entry.CanonicalBase : original,
                        Multiplier(settings, entry.Category));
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
                    InstalledStackSize = installed,
                    ExemptReason = entry.ExemptReason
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
            return ValidateInstalledForBuild(files, receipt,
                out problem, out anyTracked, false);
        }

        private static bool ValidateInstalledForBuild(
            List<ShapeFile> files, StackReceipt receipt,
            out string problem, out bool anyTracked, bool allowRestoredTargets)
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
            if (foundInstalled && foundClean && !allowRestoredTargets)
            {
                problem = "Some managed stack sizes are installed while others " +
                    "were restored or edited. Verify the affected game files, " +
                    "then let ScrapLab re-probe them before applying again.";
                return false;
            }
            anyTracked = foundInstalled;
            return true;
        }

        // Steam can change a default or remove the stackSize field entirely.
        // Re-learn only whole, checksum-verified native catalogs after a build
        // change. Unknown values and edits in other files still fail closed.
        // This changes the in-memory plan only, never the receipt on disk.
        private static void RebaseVerifiedCatalogs(List<ShapeFile> files, StackReceipt receipt)
        {
            HashSet<string> reset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
                if (SteamUpdateRepair.IsVerifiedNative(file.RelativePath,
                    AdaptivePatchSupport.Sha256(file.Bytes)))
                    reset.Add(file.RelativePath);
            receipt.Files.RemoveAll(delegate(StackReceiptFile tracked)
            {
                return reset.Contains(tracked.RelativePath);
            });
        }

        private static bool IsNewReceiptBuild(StackReceipt receipt, SteamBuildInfo build)
        {
            // Updates replace vanilla catalogs but leave owned parts behind.
            // The remaining tracked entries must still match their receipts.
            return receipt != null && build != null && build.Valid &&
                !String.IsNullOrEmpty(receipt.SteamBuildId) &&
                !String.Equals(receipt.SteamBuildId, build.BuildId,
                    StringComparison.Ordinal);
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
            foreach (string registry in registries)
            {
                if (!File.Exists(registry))
                    throw new FileNotFoundException(
                        Path.GetFileName(Path.GetDirectoryName(registry)) +
                        " shapesets.json was not found.", registry);
                Dictionary<string, object> root =
                    new JavaScriptSerializer().DeserializeObject(
                        File.ReadAllText(registry,
                            new UTF8Encoding(false, true)))
                    as Dictionary<string, object>;
                object listValue;
                object[] references;
                if (root == null ||
                    !root.TryGetValue("shapeSetList", out listValue) ||
                    (references = listValue as object[]) == null)
                    throw new InvalidDataException(
                        registry + " has an unreadable shapeSetList.");
                foreach (object item in references)
                {
                    string registered = item as string;
                    if (String.IsNullOrWhiteSpace(registered))
                        throw new InvalidDataException(
                            registry + " contains an unreadable shape-set registration.");
                    string relative;
                    string full;
                    if (!ResolveReference(
                        gamePath, registered,
                        out relative, out full))
                        throw new InvalidDataException(
                            "Unsupported registered shape set: " + registered + ".");
                    if (!File.Exists(full))
                        throw new FileNotFoundException(
                            "A registered shape set is missing: " + registered + ".",
                            full);
                    paths[relative] = full;
                }
            }

            List<ShapeFile> files = new List<ShapeFile>();
            foreach (KeyValuePair<string, string> pair in paths)
            {
                ShapeFile file = ParseShapeFile(
                    pair.Key, pair.Value,
                    File.ReadAllBytes(pair.Value));
                if (file.Entries.Count > 0 || file.ExemptCount > 0)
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
            const string challenge = "$CHALLENGE_DATA/";
            if (reference.StartsWith(game, StringComparison.Ordinal))
                relative = Path.Combine("Data",
                    reference.Substring(game.Length)
                        .Replace('/', Path.DirectorySeparatorChar));
            else if (reference.StartsWith(
                survival, StringComparison.Ordinal))
                relative = Path.Combine("Survival",
                    reference.Substring(survival.Length)
                        .Replace('/', Path.DirectorySeparatorChar));
            else if (reference.StartsWith(
                challenge, StringComparison.Ordinal))
                relative = Path.Combine("ChallengeData",
                    reference.Substring(challenge.Length)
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
            ParseList(file, "wedgeList", "blocks");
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
                bool tool = IsTool(file.RelativePath, name);
                bool engineFixed = IsEngineFixedStack(data);
                if (hidden || tool)
                {
                    file.ExemptCount++;
                    if (IsUuid(uuid))
                    {
                        object stack;
                        int stackSize = tool ? 1 : ImplicitShapeStackSize;
                        if (data.TryGetValue("stackSize", out stack))
                            stackSize = Convert.ToInt32(stack);
                        file.Exemptions.Add(new ShapeExemption
                        {
                            Uuid = uuid,
                            Name = name,
                            ListName = listName,
                            Reason = hidden ? "hidden" : "tool",
                            StackSize = stackSize
                        });
                    }
                }
                if (!IsUuid(uuid))
                    throw new InvalidDataException(
                        Path.GetFileName(file.RelativePath) +
                        " contains a registered " + listName +
                        " entry with a missing or invalid UUID.");
                if (!hidden && IsUuid(uuid) && !tool)
                {
                    string category = fixedCategory ??
                        Classify(file.RelativePath, data, name);
                    ShapeEntry entry = ReadShapeEntry(
                        file, index, end + 1, uuid, name, category);
                    entry.ListName = listName;
                    if (engineFixed)
                    {
                        entry.ExemptReason = "engine-fixed-character-package";
                        file.ExemptCount++;
                    }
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

        private static bool IsEngineFixedStack(
            Dictionary<string, object> data)
        {
            object scriptedValue;
            Dictionary<string, object> scripted;
            object classValue;
            return data != null &&
                data.TryGetValue("scripted", out scriptedValue) &&
                (scripted = scriptedValue as Dictionary<string, object>) != null &&
                scripted.TryGetValue("classname", out classValue) &&
                String.Equals(Convert.ToString(classValue), "Package",
                    StringComparison.OrdinalIgnoreCase);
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

        private static List<RuntimePlan> BuildRuntimeRemovePlans(
            string gamePath, StackReceipt receipt)
        {
            List<RuntimePlan> plans = new List<RuntimePlan>();
            if (receipt == null || receipt.RuntimeFiles == null)
                return plans;
            foreach (StackRuntimeFile tracked in receipt.RuntimeFiles)
            {
                string path = Path.Combine(gamePath, tracked.RelativePath);
                bool exists = File.Exists(path);
                byte[] source = exists ? File.ReadAllBytes(path) : null;
                if (String.Equals(tracked.RelativePath,
                    SurvivalGameRelative,
                    StringComparison.OrdinalIgnoreCase))
                {
                    if (!exists)
                        throw new FileNotFoundException(
                            "SurvivalGame.lua disappeared.", path);
                    TextDocument document = ReadTextDocument(source,
                        "SurvivalGame.lua");
                    string marker = LegacyAuditLoader.TrimStart('\n');
                    int markerCount = AdaptivePatchSupport.Count(
                        document.Text, marker);
                    if (markerCount > 1)
                        throw new InvalidDataException(
                            "The retired Stack Size Audit loader is duplicated or edited.");
                    if (markerCount == 0)
                        continue; // Steam already restored SurvivalGame.lua.
                    string outputText = document.Text.Replace(marker, "");
                    outputText = outputText.Replace(
                        document.Newline + document.Newline +
                        "-- SCRAPLAB STACK SIZE AUDIT v1",
                        document.Newline +
                        "-- SCRAPLAB STACK SIZE AUDIT v1");
                    plans.Add(NewRuntimePlan(tracked.RelativePath,
                        path, true, source,
                        RenderTextDocument(document, outputText)));
                }
                else
                {
                    if (!exists)
                        continue; // The owned diagnostic was already removed.
                    if (!String.Equals(
                        AdaptivePatchSupport.Sha256(source),
                        tracked.OutputHash,
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            Path.GetFileName(path) +
                            " is missing or was edited after installation.");
                    plans.Add(NewRuntimePlan(tracked.RelativePath,
                        path, true, source, null));
                }
            }
            return plans;
        }

        private static bool HasLegacyRuntimeState(StackReceipt receipt)
        {
            return receipt != null && receipt.RuntimeFiles != null &&
                receipt.RuntimeFiles.Count > 0;
        }

        private static RuntimePlan NewRuntimePlan(
            string relative, string path, bool sourceExisted,
            byte[] source, byte[] output)
        {
            return new RuntimePlan
            {
                RelativePath = relative,
                Path = path,
                SourceExisted = sourceExisted,
                SourceBytes = source,
                OutputBytes = output,
                SourceHash = sourceExisted
                    ? AdaptivePatchSupport.Sha256(source) : String.Empty,
                OutputHash = output == null
                    ? String.Empty : AdaptivePatchSupport.Sha256(output)
            };
        }

        private sealed class TextDocument
        {
            public string Text;
            public bool Bom;
            public string Newline;
        }

        private static TextDocument ReadTextDocument(
            byte[] bytes, string name)
        {
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF &&
                bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = new UTF8Encoding(false, true).GetString(
                bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
            bool crlf = text.IndexOf("\r\n",
                StringComparison.Ordinal) >= 0;
            string withoutCrlf = text.Replace("\r\n", "");
            if (withoutCrlf.IndexOf('\r') >= 0 ||
                (crlf && withoutCrlf.IndexOf('\n') >= 0))
                throw new InvalidDataException(
                    name + " uses mixed newline styles.");
            return new TextDocument
            {
                Text = text,
                Bom = bom,
                Newline = crlf ? "\r\n" : "\n"
            };
        }

        private static byte[] RenderTextDocument(
            TextDocument document, string text)
        {
            byte[] body = new UTF8Encoding(false).GetBytes(text);
            if (!document.Bom) return body;
            byte[] output = new byte[body.Length + 3];
            output[0] = 0xEF; output[1] = 0xBB; output[2] = 0xBF;
            Buffer.BlockCopy(body, 0, output, 3, body.Length);
            return output;
        }

        private static void ApplyTransaction(
            List<FilePlan> plans, List<RuntimePlan> runtimePlans,
            string operation)
        {
            List<FilePlan> changed = new List<FilePlan>();
            List<RuntimePlan> runtimeChanged = new List<RuntimePlan>();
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
                foreach (RuntimePlan plan in runtimePlans)
                {
                    if (String.Equals(plan.SourceHash, plan.OutputHash,
                        StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (plan.OutputBytes == null)
                    {
                        if (File.Exists(plan.Path)) File.Delete(plan.Path);
                    }
                    else
                    {
                        Directory.CreateDirectory(
                            Path.GetDirectoryName(plan.Path));
                        ReplaceRuntimeFile(
                            plan.Path, plan.OutputBytes,
                            ModKey + "-" + operation);
                    }
                    runtimeChanged.Add(plan);
                    string actual = File.Exists(plan.Path)
                        ? AdaptivePatchSupport.Sha256(plan.Path)
                        : String.Empty;
                    if (!String.Equals(actual, plan.OutputHash,
                        StringComparison.OrdinalIgnoreCase))
                        throw new IOException(
                            Path.GetFileName(plan.Path) +
                            " failed final checksum verification.");
                }
            }
            catch
            {
                RollbackRuntimePlans(runtimeChanged);
                RollbackPlans(changed);
                throw;
            }
        }

        private static void ReplaceRuntimeFile(
            string path, byte[] bytes, string operation)
        {
            if (File.Exists(path))
            {
                AdaptivePatchSupport.ReplaceFile(path, bytes, operation);
                return;
            }
            string temporary = path + ".scraplab-" + operation + "-" +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, path);
            }
            finally
            {
                try
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
                catch { }
            }
        }

        private static void RollbackTransaction(
            List<FilePlan> plans, List<RuntimePlan> runtimePlans)
        {
            RollbackRuntimePlans(runtimePlans);
            RollbackPlans(plans);
        }

        private static void RollbackRuntimePlans(
            List<RuntimePlan> plans)
        {
            for (int index = plans.Count - 1; index >= 0; index--)
            {
                RuntimePlan plan = plans[index];
                if (plan.SourceExisted)
                {
                    Directory.CreateDirectory(
                        Path.GetDirectoryName(plan.Path));
                    File.WriteAllBytes(plan.Path, plan.SourceBytes);
                }
                else if (File.Exists(plan.Path)) File.Delete(plan.Path);
                string actual = File.Exists(plan.Path)
                    ? AdaptivePatchSupport.Sha256(plan.Path)
                    : String.Empty;
                if (!String.Equals(actual, plan.SourceHash,
                    StringComparison.OrdinalIgnoreCase))
                    throw new IOException(
                        "Stack Size Modifier rollback could not restore " +
                        Path.GetFileName(plan.Path) + ".");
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
            string gameVersion, StackSizeModifierSettings settings,
            List<ShapeFile> files, List<RuntimePlan> runtimePlans)
        {
            StackReceipt receipt = new StackReceipt
            {
                DefinitionVersion = DefinitionVersion,
                SteamBuildId = build.BuildId,
                GameVersion = gameVersion,
                CreatedUtc = DateTime.UtcNow.ToString("O"),
                Settings = CloneSettings(settings),
                Files = new List<StackReceiptFile>(),
                RuntimeFiles = new List<StackRuntimeFile>()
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
            receipt.RequiredCount = UniqueEntryCount(files);
            receipt.ExemptCount = ExemptCount(files);
            receipt.DuplicateSourceCount = DuplicateSourceCount(files);
            receipt.CatalogHash = CatalogHash(files, receipt);
            return receipt;
        }

        private static int UniqueEntryCount(List<ShapeFile> files)
        {
            HashSet<string> values = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
                foreach (ShapeEntry entry in file.Entries)
                    if (String.IsNullOrEmpty(entry.ExemptReason))
                        values.Add(entry.Uuid);
            return values.Count;
        }

        private static int ExemptCount(List<ShapeFile> files)
        {
            int count = 0;
            foreach (ShapeFile file in files) count += file.ExemptCount;
            return count;
        }

        private static int DuplicateSourceCount(List<ShapeFile> files)
        {
            int total = 0;
            Dictionary<string, int> values =
                new Dictionary<string, int>(
                    StringComparer.OrdinalIgnoreCase);
            foreach (ShapeFile file in files)
            {
                foreach (ShapeEntry entry in file.Entries)
                {
                    int count;
                    values.TryGetValue(entry.Uuid, out count);
                    values[entry.Uuid] = count + 1;
                }
                foreach (ShapeExemption exemption in file.Exemptions)
                {
                    int count;
                    values.TryGetValue(exemption.Uuid, out count);
                    values[exemption.Uuid] = count + 1;
                }
            }
            foreach (int count in values.Values)
                if (count > 1) total += count - 1;
            return total;
        }

        private static string CatalogHash(
            List<ShapeFile> files, StackReceipt receipt)
        {
            Dictionary<string, StackReceiptEntry> prior =
                ReceiptEntryMap(receipt);
            List<string> lines = new List<string>();
            foreach (ShapeFile file in files)
            {
                foreach (ShapeEntry entry in file.Entries)
                {
                    StackReceiptEntry old;
                    int original;
                    if (prior.TryGetValue(
                            EntryKey(file.RelativePath, entry.Uuid), out old))
                        original = OriginalBase(old);
                    else if (!KnownCustomBases.TryGetValue(
                            entry.Uuid, out original))
                        original = entry.HasStackSize
                            ? entry.StackSize : ImplicitShapeStackSize;
                    lines.Add(file.RelativePath.Replace('\\', '/') + "|" +
                        entry.Uuid.ToLowerInvariant() + "|" +
                        entry.Category.ToLowerInvariant() + "|" + original);
                }
                foreach (ShapeExemption exemption in file.Exemptions)
                    lines.Add(file.RelativePath.Replace('\\', '/') + "|" +
                        exemption.Uuid.ToLowerInvariant() + "|exempt:" +
                        exemption.Reason.ToLowerInvariant() + "|" +
                        exemption.StackSize);
            }
            lines.Sort(StringComparer.OrdinalIgnoreCase);
            return AdaptivePatchSupport.Sha256(
                new UTF8Encoding(false).GetBytes(
                    String.Join("\n", lines.ToArray())));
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
                    (!String.Equals(receipt.DefinitionVersion,
                        DefinitionVersion, StringComparison.Ordinal) &&
                     !String.Equals(receipt.DefinitionVersion,
                        PreviousDefinitionVersion, StringComparison.Ordinal) &&
                     !String.Equals(receipt.DefinitionVersion,
                        CoverageDefinitionVersion, StringComparison.Ordinal) &&
                     !String.Equals(receipt.DefinitionVersion,
                        LegacyDefinitionVersion, StringComparison.Ordinal)) ||
                    !StackSizeModifierPreferences.IsValid(receipt.Settings))
                    throw new InvalidDataException(
                        "The active Stack Size Modifier receipt is incomplete or unsupported.");
                return receipt;
            }
            catch (InvalidDataException) { throw; }
            catch (Exception exception)
            {
                throw new InvalidDataException(
                    "The active Stack Size Modifier receipt is unreadable. " +
                    exception.Message + " No game files were changed.",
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

        private static int OriginalBase(StackReceiptEntry entry)
        {
            if (entry == null)
                return ImplicitShapeStackSize;
            return entry.OriginalHadStackSize
                ? Math.Max(1, entry.OriginalStackSize)
                : ImplicitShapeStackSize;
        }

        private static int Scale(int original, int multiplier)
        {
            long value = (long)Math.Max(1, original) *
                Math.Max(1, multiplier);
            return (int)Math.Min(MaximumStackSize, value);
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (left == null || right == null ||
                left.Length != right.Length)
                return false;
            int difference = 0;
            for (int index = 0; index < left.Length; index++)
                difference |= left[index] ^ right[index];
            return difference == 0;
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

        private static int CountChanged(List<RuntimePlan> plans)
        {
            int count = 0;
            foreach (RuntimePlan plan in plans)
                if (!String.Equals(plan.SourceHash, plan.OutputHash,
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
