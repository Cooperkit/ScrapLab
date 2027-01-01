using System;
using System.Collections.Generic;
using System.IO;

namespace RaidRescue
{
    internal sealed class AtomicCustomPartFilePlan
    {
        public string RelativePath;
        public string DisplayName;
        public string Path;
        public byte[] SourceBytes;
        public byte[] UninstallBytes;
        public byte[] OutputBytes;
        public string SourceHash;
        public string OutputHash;
        public string BackupFile;
        public bool SourceExists;
        public bool ReceiptSourceMissing;
        public bool ForceDeleteOnRemove;
        public bool IsAtlas;
    }

    internal static class AtomicCustomPartPatchSupport
    {
        internal static Action<string, string> PlanWriteCompletedForTest;

        internal static void Apply(
            string modKey, string displayName, string definitionVersion,
            List<AtomicCustomPartFilePlan> plans, GamePatchResult result,
            string gamePath, string backupRoot, SteamBuildInfo build,
            bool enabled,
            IList<ScrapLabIconAtlasCoordinator.IconAsset> iconCatalog)
        {
            ApplyCore(modKey, displayName, definitionVersion, plans, result,
                gamePath, backupRoot, build, enabled, iconCatalog, false);
        }

        internal static void Upgrade(
            string modKey, string displayName, string definitionVersion,
            List<AtomicCustomPartFilePlan> plans, GamePatchResult result,
            string gamePath, string backupRoot, SteamBuildInfo build,
            IList<ScrapLabIconAtlasCoordinator.IconAsset> iconCatalog)
        {
            ApplyCore(modKey, displayName, definitionVersion, plans, result,
                gamePath, backupRoot, build, true, iconCatalog, true);
        }

        private static void ApplyCore(
            string modKey, string displayName, string definitionVersion,
            List<AtomicCustomPartFilePlan> plans, GamePatchResult result,
            string gamePath, string backupRoot, SteamBuildInfo build,
            bool enabled, IList<ScrapLabIconAtlasCoordinator.IconAsset> iconCatalog,
            bool upgrade)
        {
            AdaptivePatchReceipt prior =
                AdaptivePatchSupport.LoadReceipt(modKey);
            if (upgrade && (prior == null || prior.Files == null))
                throw new InvalidOperationException(displayName +
                    " needs its original installation receipt before upgrading.");
            // A flight toggle or recipe-only reorder already verified the full catalog in Probe.
            // Leave unrelated packs' pending legacy icons and receipts alone.
            bool wingDataOnly = upgrade && modKey == "AerodynamicWings" && plans.Count == 1 &&
                (plans[0].RelativePath == AerodynamicWingsPatchService.Script ||
                 plans[0].RelativePath == AerodynamicWingsPatchService.Core);
            if (!wingDataOnly) CustomPartModels.Plan(gamePath, modKey, plans, enabled, result);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            string backupPath = Path.Combine(backupRoot,
                (upgrade ? "Update-" : enabled ? "Install-" : "Remove-") + modKey + "-" + stamp);
            Directory.CreateDirectory(backupPath);
            result.BackupPath = backupPath;
            string atlasBaseline =
                AdaptivePatchSupport.GetActiveSharedAtlasBaselinePath();
            string sharedStatePath =
                AdaptivePatchSupport.GetSharedStatePath(
                    "ScrapLab-Icon-Pack.json");
            bool baselineExisted = File.Exists(atlasBaseline);
            byte[] baselineBytes = baselineExisted
                ? File.ReadAllBytes(atlasBaseline) : null;
            bool sharedStateExisted = File.Exists(sharedStatePath);
            byte[] sharedStateBytes = sharedStateExisted
                ? File.ReadAllBytes(sharedStatePath) : null;
            List<AdaptivePatchReceiptFile> manifest =
                new List<AdaptivePatchReceiptFile>();

            AtomicCustomPartFilePlan pendingBaseline = null;
            foreach (AtomicCustomPartFilePlan plan in plans)
            {
                plan.BackupFile = plan.IsAtlas
                    ? atlasBaseline
                    : Path.Combine(backupPath, plan.RelativePath);
                if (plan.SourceExists)
                {
                    Directory.CreateDirectory(
                        Path.GetDirectoryName(plan.BackupFile));
                    if (!plan.IsAtlas)
                    {
                        File.WriteAllBytes(plan.BackupFile, plan.SourceBytes);
                        RequireHash(plan.BackupFile, plan.SourceHash,
                            plan.DisplayName + " backup");
                    }
                    else if (enabled && !File.Exists(plan.BackupFile))
                    {
                        if (ScrapLabIconAtlasCoordinator.
                            ContainsAnyCatalogPixels(plan.SourceBytes,
                                iconCatalog))
                            throw new InvalidOperationException(
                                "The shared ScrapLab icon baseline is missing while managed icon pixels are already present.");
                        pendingBaseline = plan;
                    }
                }
                manifest.Add(new AdaptivePatchReceiptFile
                {
                    RelativePath = plan.RelativePath,
                    SourceHash = plan.SourceHash,
                    OutputHash = plan.OutputHash,
                    Newline = "PRESERVED",
                    HasBom = false
                });
            }

            AdaptivePatchSupport.WriteBackupManifest(backupPath,
                displayName, upgrade ? "Definition Update" : enabled ? "Install" : "Remove", gamePath,
                build, definitionVersion, manifest);

            bool exactRestore = !enabled &&
                CanExactRestore(plans, prior);
            List<AtomicCustomPartFilePlan> changed =
                new List<AtomicCustomPartFilePlan>();
            try
            {
                // Only publish a new baseline inside the rollback boundary.
                if (pendingBaseline != null)
                {
                    WriteAtomic(atlasBaseline, pendingBaseline.SourceBytes,
                        modKey + "-atlas-baseline");
                    RequireHash(atlasBaseline, pendingBaseline.SourceHash,
                        "Shared icon atlas baseline");
                }
                foreach (AtomicCustomPartFilePlan plan in plans)
                {
                    if (File.Exists(plan.Path) != plan.SourceExists ||
                        (plan.SourceExists && !String.Equals(
                            AdaptivePatchSupport.Sha256(plan.Path), plan.SourceHash,
                            StringComparison.OrdinalIgnoreCase)))
                        throw new IOException(plan.DisplayName + " changed during patching.");
                    byte[] output = plan.OutputBytes;
                    bool delete = output == null;
                    string expectedHash = plan.OutputHash;
                    if (exactRestore && !plan.IsAtlas &&
                        !plan.ForceDeleteOnRemove)
                    {
                        AdaptivePatchReceiptFile priorFile =
                            AdaptivePatchSupport.FindReceiptFile(
                                prior, plan.RelativePath);
                        if (String.Equals(priorFile.SourceHash, "MISSING",
                            StringComparison.Ordinal))
                        {
                            delete = true;
                            output = null;
                            expectedHash = "MISSING";
                        }
                        else
                        {
                            delete = false;
                            output = File.ReadAllBytes(priorFile.BackupPath);
                            expectedHash = priorFile.SourceHash;
                        }
                    }

                    bool noChange = !delete && plan.SourceExists &&
                        String.Equals(plan.SourceHash, expectedHash,
                            StringComparison.OrdinalIgnoreCase);
                    if (!noChange)
                    {
                        changed.Add(plan);
                        if (delete)
                        {
                            if (File.Exists(plan.Path)) File.Delete(plan.Path);
                        }
                        else
                        {
                            WriteAtomic(plan.Path, output,
                                modKey + (exactRestore
                                    ? "-exact-restore" : "-adaptive"));
                        }
                        Action<string, string> hook =
                            PlanWriteCompletedForTest;
                        if (hook != null)
                            hook(plan.Path, enabled ? "Install" : "Remove");
                    }
                    Verify(plan.Path, delete, expectedHash,
                        plan.DisplayName);
                }
                if (!wingDataOnly)
                    UpdateSharedAtlasState(gamePath, backupRoot, atlasBaseline, iconCatalog);
                if (upgrade)
                    SaveUpgradeReceipt(modKey, definitionVersion, plans, build, result);
                else if (enabled)
                    SaveInstallReceipt(modKey, definitionVersion,
                        plans, result, build);
                else
                {
                    AdaptivePatchSupport.DeleteReceipt(modKey);
                    AdaptivePatchSupport.DeleteBuildActivation(modKey);
                }
            }
            catch
            {
                for (int index = changed.Count - 1; index >= 0; index--)
                {
                    AtomicCustomPartFilePlan plan = changed[index];
                    RestoreSnapshot(plan.Path, plan.SourceExists, plan.SourceBytes,
                        modKey + "-rollback");
                }
                foreach (AtomicCustomPartFilePlan plan in changed)
                    Verify(plan.Path, !plan.SourceExists,
                        plan.SourceExists ? plan.SourceHash : "MISSING",
                        plan.DisplayName + " rollback");
                if (!wingDataOnly)
                {
                    RestoreSnapshot(sharedStatePath, sharedStateExisted,
                        sharedStateBytes, modKey + "-shared-state-rollback");
                    RestoreSnapshot(atlasBaseline, baselineExisted,
                        baselineBytes, modKey + "-atlas-baseline-rollback");
                }
                if (prior != null)
                {
                    AdaptivePatchSupport.SaveReceipt(modKey, prior);
                    AdaptivePatchSupport.PruneUnreferencedBaseBackups(
                        modKey, prior);
                }
                else AdaptivePatchSupport.
                    DeleteActiveReceiptPreservingSuperseded(modKey);
                throw;
            }

            result.FilesPatched = changed.Count;
        }

        // Upgrade targets share the install transaction and rollback. Keep
        // the original pre-mod baselines for all existing registrations.
        private static void SaveUpgradeReceipt(
            string modKey, string version, IList<AtomicCustomPartFilePlan> plans,
            SteamBuildInfo build, GamePatchResult result)
        {
            // Load a second copy so rollback always has the untouched receipt.
            AdaptivePatchReceipt receipt = AdaptivePatchSupport.LoadReceipt(modKey);
            if (receipt == null || receipt.Files == null)
                throw new IOException("The installation receipt is no longer available.");
            foreach (AtomicCustomPartFilePlan plan in plans)
            {
                AdaptivePatchReceiptFile entry = AdaptivePatchSupport.FindReceiptFile(receipt, plan.RelativePath);
                if (plan.OutputBytes == null)
                {
                    if (entry != null) receipt.Files.Remove(entry);
                    continue;
                }
                if (entry == null)
                {
                    if (plan.IsAtlas) continue; // shared baseline has its own receipt
                    // Wing definition 4 adds one shared, previously untouched
                    // registry. Record only its verified native baseline.
                    bool newRotationSet = modKey == "AerodynamicWings" && receipt.DefinitionVersion == "3" &&
                        (version == "4" || version == "5") && plan.RelativePath == AerodynamicWingsPatchService.Rotations &&
                        plan.SourceExists && plan.UninstallBytes == null &&
                        SteamUpdateRepair.IsVerifiedNative(plan.RelativePath, plan.SourceHash);
                    if (!plan.ReceiptSourceMissing && !newRotationSet)
                        throw new InvalidDataException(plan.DisplayName + " is missing from the original receipt.");
                    entry = new AdaptivePatchReceiptFile {
                        RelativePath = plan.RelativePath, SourceHash = newRotationSet ? plan.SourceHash : "MISSING",
                        BackupPath = newRotationSet ? AdaptivePatchSupport.CaptureBaseBackup(
                            modKey, plan.RelativePath, plan.BackupFile, plan.SourceHash) : "",
                        Newline = "PRESERVED"
                    };
                    receipt.Files.Add(entry);
                }
                entry.OutputHash = plan.OutputHash;
            }
            // Steam may already have removed part of a retired model. Its
            // missing files have no write plan, but must leave the receipt too.
            receipt.Files.RemoveAll(file => CustomPartModels.IsRetiredModel(modKey, file.RelativePath));
            receipt.SteamBuildId = build.BuildId;
            receipt.GameVersion = result.GameVersion;
            receipt.DefinitionVersion = version;
            AdaptivePatchSupport.SaveReceipt(modKey, receipt);
        }

        private static void SaveInstallReceipt(
            string modKey, string definitionVersion,
            IList<AtomicCustomPartFilePlan> plans,
            GamePatchResult result, SteamBuildInfo build)
        {
            AdaptivePatchReceipt receipt = new AdaptivePatchReceipt
            {
                ModKey = modKey,
                DefinitionVersion = definitionVersion,
                SteamBuildId = build == null ? "" : build.BuildId,
                GameVersion = result.GameVersion,
                CreatedUtc = DateTime.UtcNow.ToString("O"),
                Files = new List<AdaptivePatchReceiptFile>()
            };
            foreach (AtomicCustomPartFilePlan plan in plans)
            {
                if (plan.OutputBytes == null) continue;
                string basePath = "";
                string baseHash = plan.UninstallBytes == null ? plan.SourceHash :
                    AdaptivePatchSupport.Sha256(plan.UninstallBytes);
                if (plan.SourceExists && !plan.ReceiptSourceMissing)
                    basePath = plan.IsAtlas
                        ? plan.BackupFile
                        : AdaptivePatchSupport.CaptureCleanBase(
                            modKey, plan.RelativePath, plan.BackupFile,
                            baseHash, plan.UninstallBytes);
                receipt.Files.Add(new AdaptivePatchReceiptFile
                {
                    RelativePath = plan.RelativePath,
                    SourceHash = plan.ReceiptSourceMissing
                        ? "MISSING" : plan.SourceExists
                        ? baseHash : "MISSING",
                    OutputHash = plan.OutputHash,
                    BackupPath = plan.ReceiptSourceMissing ? "" : basePath,
                    Newline = "PRESERVED",
                    HasBom = false
                });
            }
            AdaptivePatchSupport.SaveReceipt(modKey, receipt);
            AdaptivePatchSupport.PruneUnreferencedBaseBackups(
                modKey, receipt);
        }

        private static bool CanExactRestore(
            IList<AtomicCustomPartFilePlan> plans,
            AdaptivePatchReceipt receipt)
        {
            if (receipt == null || receipt.Files == null) return false;
            foreach (AtomicCustomPartFilePlan plan in plans)
            {
                if (plan.IsAtlas) continue;
                AdaptivePatchReceiptFile file =
                    AdaptivePatchSupport.FindReceiptFile(
                        receipt, plan.RelativePath);
                if (file == null || !plan.SourceExists ||
                    !String.Equals(plan.SourceHash, file.OutputHash,
                        StringComparison.OrdinalIgnoreCase)) return false;
                // Updating a shared recipe file records the new output hash even
                // when another mod added rows after our original backup.
                if (plan.UninstallBytes != null && !String.Equals(
                    AdaptivePatchSupport.Sha256(plan.UninstallBytes), file.SourceHash,
                    StringComparison.OrdinalIgnoreCase)) return false;
                if (!String.Equals(file.SourceHash, "MISSING",
                    StringComparison.Ordinal) &&
                    (!File.Exists(file.BackupPath) ||
                     !String.Equals(AdaptivePatchSupport.Sha256(
                        file.BackupPath), file.SourceHash,
                        StringComparison.OrdinalIgnoreCase))) return false;
            }
            return true;
        }

        internal static void PrepareSharedAtlasState(
            string gamePath, string backupRoot,
            IList<ScrapLabIconAtlasCoordinator.IconAsset> catalog)
        {
            string xmlPath = Path.Combine(gamePath, "Survival", "Gui",
                "IconMapSurvival.xml");
            string atlasPath = Path.Combine(gamePath, "Survival", "Gui",
                "IconMapSurvival.png");
            LuaTextDocument xml = AdaptivePatchSupport.ReadLua(xmlPath);
            string statePath = AdaptivePatchSupport.GetSharedStatePath(
                "ScrapLab-Icon-Pack.json");
            string activeBaseline =
                AdaptivePatchSupport.GetActiveSharedAtlasBaselinePath();
            string legacyDirectory = Path.Combine(backupRoot,
                "ScrapLab-Shared-Icon-Atlas");
            string legacyBaseline = Path.Combine(legacyDirectory,
                "IconMapSurvival.baseline.png");
            string legacyMirror = Path.Combine(legacyDirectory,
                "atlas-receipt.json");

            if (!ScrapLabIconAtlasCoordinator.AnyCatalogRegistration(
                xml.NormalizedText, catalog))
            {
                // Steam can restore the XML independently of its PNG. If the
                // exact pack is still there, its verified baseline is needed
                // both to repair the index and to remove the last part later.
                if (File.Exists(activeBaseline) && File.Exists(atlasPath) &&
                    ScrapLabIconAtlasCoordinator.IsTrustedReceipt(
                        ScrapLabIconAtlasCoordinator.LoadReceipt(statePath),
                        AdaptivePatchSupport.Sha256(atlasPath), catalog))
                    return;
                TryDelete(statePath);
                TryDelete(activeBaseline);
                TryDelete(legacyMirror);
                TryDelete(legacyBaseline);
                TryDeleteEmptyDirectory(legacyDirectory);
                return;
            }

            if (!File.Exists(atlasPath))
                throw new FileNotFoundException(
                    "IconMapSurvival.png was not found.", atlasPath);
            byte[] atlas = File.ReadAllBytes(atlasPath);
            ScrapLabIconAtlasCoordinator.SharedAtlasReceipt receipt =
                ScrapLabIconAtlasCoordinator.LoadReceipt(statePath) ??
                ScrapLabIconAtlasCoordinator.LoadReceipt(legacyMirror);
            byte[] baseline = ReadVerifiedBaseline(
                activeBaseline, receipt);
            bool needsBaseline = baseline == null;
            if (baseline == null && receipt != null)
                baseline = ReadVerifiedBaseline(
                    receipt.BaselinePath, receipt);
            if (baseline == null)
                baseline = ReadVerifiedBaseline(
                    legacyBaseline, receipt);
            if (baseline == null)
            {
                // The live registrations and icon pixels are the authority.
                // Reconstruct only the managed transparent tiles instead of
                // making a stale or corrupt backup block every future mod.
                baseline = ScrapLabIconAtlasCoordinator.
                    RemoveCatalogWhenUnused("", atlas, catalog, null);
                if (ScrapLabIconAtlasCoordinator.ContainsAnyCatalogPixels(
                    baseline, catalog))
                    throw new InvalidDataException(
                        "The shared ScrapLab icon baseline could not be reconstructed safely.");
            }

            if (needsBaseline)
                WriteAtomic(activeBaseline, baseline,
                    "shared-atlas-active-baseline");
            ScrapLabIconAtlasCoordinator.CatalogPlan live =
                ScrapLabIconAtlasCoordinator.EnsureCatalog(
                    xml.NormalizedText, atlas, catalog, xml.OriginalHash);
            if (!live.AtlasChanged)
            {
                ScrapLabIconAtlasCoordinator.SharedAtlasReceipt rebuilt =
                    ScrapLabIconAtlasCoordinator.CreateReceipt(
                        xml.NormalizedText, atlas, baseline,
                        activeBaseline, xml.OriginalHash, catalog);
                WriteSharedReceiptIfChanged(statePath, rebuilt);
            }
            TryDelete(legacyMirror);
            TryDelete(legacyBaseline);
            TryDeleteEmptyDirectory(legacyDirectory);
        }

        internal static byte[] ReadActiveAtlasBaseline()
        {
            string path =
                AdaptivePatchSupport.GetActiveSharedAtlasBaselinePath();
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        internal static void UpdateSharedAtlasState(
            string gamePath, string backupRoot, string baselinePath,
            IList<ScrapLabIconAtlasCoordinator.IconAsset> catalog)
        {
            string xmlPath = Path.Combine(gamePath, "Survival", "Gui",
                "IconMapSurvival.xml");
            string atlasPath = Path.Combine(gamePath, "Survival", "Gui",
                "IconMapSurvival.png");
            LuaTextDocument xml = AdaptivePatchSupport.ReadLua(xmlPath);
            string statePath = AdaptivePatchSupport.GetSharedStatePath(
                "ScrapLab-Icon-Pack.json");
            string legacyDirectory = Path.Combine(backupRoot,
                "ScrapLab-Shared-Icon-Atlas");
            string legacyMirror = Path.Combine(
                legacyDirectory, "atlas-receipt.json");
            string legacyBaseline = Path.Combine(
                legacyDirectory, "IconMapSurvival.baseline.png");
            if (!ScrapLabIconAtlasCoordinator.AnyCatalogRegistration(
                xml.NormalizedText, catalog))
            {
                TryDelete(statePath);
                TryDelete(baselinePath);
                TryDelete(legacyMirror);
                TryDelete(legacyBaseline);
                TryDeleteEmptyDirectory(legacyDirectory);
                return;
            }
            if (!File.Exists(baselinePath))
                throw new FileNotFoundException(
                    "The shared ScrapLab icon baseline is missing.",
                    baselinePath);
            byte[] baseline = File.ReadAllBytes(baselinePath);
            byte[] atlas = File.ReadAllBytes(atlasPath);
            ScrapLabIconAtlasCoordinator.SharedAtlasReceipt receipt =
                ScrapLabIconAtlasCoordinator.CreateReceipt(
                    xml.NormalizedText, atlas, baseline, baselinePath,
                    xml.OriginalHash, catalog);
            WriteSharedReceiptIfChanged(statePath, receipt);
            TryDelete(legacyMirror);
            TryDelete(legacyBaseline);
            TryDeleteEmptyDirectory(legacyDirectory);
        }

        private static void WriteSharedReceiptIfChanged(string path,
            ScrapLabIconAtlasCoordinator.SharedAtlasReceipt next)
        {
            // Preparing an existing pack before a model-only update must
            // not modify its record. Compare every field except wall time.
            ScrapLabIconAtlasCoordinator.SharedAtlasReceipt previous =
                ScrapLabIconAtlasCoordinator.LoadReceipt(path);
            if (previous != null)
            {
                string timestamp = next.UpdatedUtc;
                next.UpdatedUtc = previous.UpdatedUtc;
                if (String.Equals(AdaptivePatchSupport.Sha256(
                        ScrapLabIconAtlasCoordinator.SerializeReceipt(previous)),
                    AdaptivePatchSupport.Sha256(
                        ScrapLabIconAtlasCoordinator.SerializeReceipt(next)),
                    StringComparison.OrdinalIgnoreCase)) return;
                next.UpdatedUtc = timestamp;
            }
            WriteAtomic(path, ScrapLabIconAtlasCoordinator.SerializeReceipt(next),
                "atlas-receipt");
        }

        private static byte[] ReadVerifiedBaseline(
            string path,
            ScrapLabIconAtlasCoordinator.SharedAtlasReceipt receipt)
        {
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;
            if (receipt == null ||
                String.IsNullOrEmpty(receipt.BaselineHash))
                return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (!String.Equals(
                        AdaptivePatchSupport.Sha256(bytes),
                        receipt.BaselineHash,
                        StringComparison.OrdinalIgnoreCase))
                    return null;
                return bytes;
            }
            catch { return null; }
        }

        internal static void WriteAtomic(
            string path, byte[] bytes, string operation)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path))
            {
                AdaptivePatchSupport.ReplaceFile(path, bytes, operation);
                return;
            }
            string temporary = path + ".scraplab-" +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, path);
            }
            finally { TryDelete(temporary); }
        }

        private static void RequireHash(
            string path, string hash, string display)
        {
            if (!File.Exists(path) || !String.Equals(
                AdaptivePatchSupport.Sha256(path), hash,
                StringComparison.OrdinalIgnoreCase))
                throw new IOException(
                    display + " failed checksum verification.");
        }

        private static void Verify(
            string path, bool deleted, string hash, string display)
        {
            if (deleted)
            {
                if (File.Exists(path))
                    throw new IOException(display + " could not be removed.");
                return;
            }
            RequireHash(path, hash, display);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch { }
        }

        private static void TryDeleteEmptyDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path) &&
                    Directory.GetFileSystemEntries(path).Length == 0)
                    Directory.Delete(path);
            }
            catch { }
        }

        private static void RestoreSnapshot(
            string path, bool existed, byte[] bytes, string operation)
        {
            if (existed)
            {
                // A failed replacement may have left the locked file intact.
                // Replacing it again would abort rollback of earlier writes.
                if (File.Exists(path) && String.Equals(AdaptivePatchSupport.Sha256(path),
                    AdaptivePatchSupport.Sha256(bytes), StringComparison.OrdinalIgnoreCase))
                    return;
                WriteAtomic(path, bytes, operation);
            }
            else if (File.Exists(path)) File.Delete(path);
        }
    }
}
