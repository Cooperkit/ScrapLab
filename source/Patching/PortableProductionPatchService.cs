using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Atlas = RaidRescue.ScrapLabIconAtlasCoordinator;
using Patch = RaidRescue.AdaptivePatchSupport;
using Transaction = RaidRescue.AtomicCustomPartPatchSupport;

namespace RaidRescue
{
    internal static partial class PortableProductionPatchService
    {
        private const string Version = "4";

        // Exact scripts shipped with the first Portable Production build.
        // Never treat an arbitrary edited Lua file as an upgrade candidate.
        private static readonly Dictionary<string, string> FirstScripts = new Dictionary<string, string>
        {
            { Scripts + "MiniRefinebot.lua", "47DFEE06B5AC06C43644C5AC2B6B7B82FCD6DE7F75E129A572C495A414A5E091" },
            { Scripts + "PortablePort.lua", "3E4B67AA9D2004E1F6DD0BECB9D0B7261FB80F5BC777C179CB94541A37CCB644" }
        };

        private sealed class Registration
        {
            internal string Path, Clean, Enabled;
            internal LuaTextDocument Document;
            internal bool Installed;
        }

        private sealed class State
        {
            internal readonly List<Registration> Shared = new List<Registration>();
            internal List<Atlas.IconAsset> Icons;
            internal Atlas.CatalogPlan Pack;
            internal Registration Index;
            internal byte[] AtlasBytes;
            internal readonly Dictionary<string, byte[]> Current = new Dictionary<string, byte[]>();
            internal SteamBuildInfo Build;
            internal bool Installed, Repair, NeedsUpdate, CanApply, Refresh, Verified, SidePort, PreviousFinish;
            internal string Reason;
        }

        public static GamePatchResult GetStatus()
        {
            return GetStatusAt(GamePatchService.FindGameInstall());
        }

        internal static bool HasPendingRegistration(string game)
        {
            return File.Exists(Path.Combine(game, Shapes)) && Patch.LoadReceipt(Key) != null;
        }

        public static GamePatchResult SetEnabled(bool enabled)
        {
            if (GamePatchService.IsGameRunning()) return Fail("Close Scrap Mechanic completely before changing Portable Production.");
            string game = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(game)) return Fail("Scrap Mechanic was not found.");
            GamePatchResult result = SetEnabledAt(game, ProductPaths.LocalDataPath(
                "Game Backups", "Scrap Mechanic", "Secret Mods"), enabled);
            return GameScriptCacheInvalidator.DeleteAfterChanges(game, result);
        }

        internal static GamePatchResult GetStatusAt(string gamePath)
        {
            var result = NewResult(gamePath);
            try
            {
                State state = Probe(result);
                if (state.Repair && state.CanApply) return SteamUpdateRepair.Available(result, state.Build);
                Result(result, state, state.Installed, state.Reason);
                result.AlreadyPatched = state.Installed;
                result.NeedsUpdate = state.NeedsUpdate || state.Refresh;
                return result;
            }
            catch (Exception e) { return Fail(e.Message); }
        }

        internal static GamePatchResult SetEnabledAt(string gamePath, string backupRoot, bool enabled)
        {
            var result = NewResult(gamePath);
            try
            {
                State state = Probe(result);
                if (!state.CanApply) throw new InvalidOperationException(state.Reason);
                if (!enabled && state.Repair)
                    throw new InvalidOperationException("Repair Portable Production before removing it.");
                if (enabled == state.Installed && !state.NeedsUpdate && !state.Repair && !state.Refresh)
                {
                    Result(result, state, enabled, state.Reason);
                    result.AlreadyPatched = true;
                    return result;
                }
                if (enabled && state.Refresh && !state.NeedsUpdate)
                {
                    Patch.PrepareBuildRefresh(result, Key, state.Build, "Refreshed Portable Production for this Steam build.");
                    return result;
                }

                var plans = new List<AtomicCustomPartFilePlan>();
                Transaction.PrepareSharedAtlasState(gamePath, backupRoot, state.Icons);
                if (enabled && !state.Installed && !state.Repair)
                    Patch.RetireVerifiedSupersededReceipt(Key, "Steam restored the original machine registrations.");
                bool upgrade = enabled && state.Installed && (state.SidePort || state.PreviousFinish);
                // A healthy v3 installation already has the correct registrations, icons
                // and stack overrides. Let the transaction stage the model assets alone.
                bool materialsOnly = upgrade && !state.SidePort && !state.Current.ContainsValue(null) &&
                    !state.Pack.IconUpdates.Contains(Key);
                List<Atlas.IconAsset> remaining = materialsOnly ? state.Icons : Plan(state, gamePath, enabled, plans);
                if (upgrade)
                {
                    // Preserve the original uninstall baselines, including shared registrations.
                    plans.RemoveAll(plan => plan.SourceHash == plan.OutputHash);
                    Transaction.Upgrade(Key, Title, Version, plans, result, gamePath, backupRoot, state.Build, remaining);
                }
                else
                    Transaction.Apply(Key, Title, Version, plans, result, gamePath, backupRoot, state.Build, enabled, remaining);
                state.NeedsUpdate = false;
                state.Refresh = false;
                string message = upgrade && !state.SidePort ?
                    "Updated the Mini Resource Collector and Mini Refinebot textures." : upgrade ?
                    "Updated both machines. Reconnect old side pipes or chests to the Mini Refinebot's rear outlet." : enabled ?
                    "Installed the Mini Resource Collector and Mini Refinebot. Craft both after the Small Chest." :
                    "Removed both portable machines and their Craftbot recipes.";
                Result(result, state, enabled, message);
                result.Changes.Add(message);
                Patch.QueueBuildActivation(result, Key, enabled);
                SecretModBackupRetention.Prune(backupRoot, Key, result.BackupPath, result);
            }
            catch (Exception e) { result.Success = false; result.Error = e.Message; }
            return result;
        }

        private static State Probe(GamePatchResult result)
        {
            string game = result.GamePath;
            if (String.IsNullOrEmpty(game)) throw new IOException("Scrap Mechanic was not found.");
            string executable = Path.Combine(game, "Release", "ScrapMechanic.exe");
            result.GameVersion = FileVersionInfo.GetVersionInfo(executable).FileVersion;
            State state = new State { Build = Patch.GetSteamBuild(game, result.GameVersion) };
            if (state.Build == null || !state.Build.Valid)
                throw new InvalidDataException("Could not identify the installed Steam build.");
            string xmlPath = Path.Combine(game, Xml);
            string atlasPath = Path.Combine(game, Png);
            LuaTextDocument xml = Patch.ReadLua(xmlPath);
            state.AtlasBytes = File.ReadAllBytes(atlasPath);
            state.Icons = Atlas.GameCatalog(game, xml.NormalizedText, Key);
            state.Pack = Atlas.EnsureCatalog(xml.NormalizedText, state.AtlasBytes, state.Icons, xml.OriginalHash);

            List<string> unknown = new List<string>();
            SteamUpdateRepair repair = new SteamUpdateRepair(Key, state.Build);
            var paths = new List<string>(Data.Value.Blocks.Keys) { Xml };
            int installed = 0;
            foreach (string relative in paths)
            {
                string path = Path.Combine(game, relative);
                LuaTextDocument doc = relative == Xml ? xml : Patch.ReadLua(path);
                Patch.RequireAdaptiveFormat(doc, Path.GetFileName(relative));
                string clean = RemoveSharedContribution(relative, doc.NormalizedText);
                bool present = clean != doc.NormalizedText;
                string on = Insert(relative, clean, state.Pack);
                // Keep the exact order of other mods in shared language files.
                string oldLabel;
                if (present && Data.Value.SideLabels.TryGetValue(relative, out oldLabel) &&
                    doc.NormalizedText.Contains(oldLabel))
                {
                    state.SidePort = true;
                    on = doc.NormalizedText.Replace(oldLabel, Data.Value.Blocks[relative]);
                }
                else if (present) on = doc.NormalizedText;
                var item = new Registration { Path = relative, Document = doc, Installed = present,
                    Clean = clean, Enabled = on };
                state.Shared.Add(item);
                if (relative == Xml) state.Index = item;
                if (present) installed++;
                repair.Check(relative, doc.OriginalHash, !present, present);
                if (!present && !SteamUpdateRepair.IsVerifiedNative(relative, doc.OriginalHash) &&
                    !Patch.IsTrustedSharedPartOutput(relative, doc.OriginalHash, state.Build) &&
                    !SteamUpdateRepair.IsVerifiedSharedPartText(relative, doc))
                    unknown.Add(path);
            }
            string atlasHash = Patch.Sha256(state.AtlasBytes);
            if (!SteamUpdateRepair.IsVerifiedNative(Png, atlasHash) && !Atlas.IsTrustedReceipt(
                Atlas.LoadReceipt(Patch.GetSharedStatePath("ScrapLab-Icon-Pack.json")), atlasHash, state.Icons))
                unknown.Add(atlasPath);

            bool missing = CustomPartModels.NeedsUpdate(game, Key);
            AdaptivePatchReceipt prior = Patch.LoadReceipt(Key);
            if (prior != null && (prior.DefinitionVersion == "1" || prior.DefinitionVersion == "2"))
                state.SidePort = true;
            state.PreviousFinish = prior != null && prior.DefinitionVersion == "3";
            foreach (var file in Data.Value.Files)
            {
                byte[] current = ReadOwned(game, file.Key);
                state.Current.Add(file.Key, current);
                if (current == null) { missing = true; continue; }
                string digest = Patch.Sha256(current);
                string first;
                if ((FirstScripts.TryGetValue(file.Key, out first) && digest == first) ||
                    (file.Key == Scripts + "PortablePort.lua" &&
                        digest == "151BF1268FF3358546EA7F17C61E65DC2D89509BA063E6DDE913872426B1C221"))
                {
                    if (prior != null)
                    {
                        AdaptivePatchReceiptFile entry = Patch.FindReceiptFile(prior, file.Key);
                        if (entry == null || !String.Equals(entry.OutputHash, digest, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException(Path.GetFileName(file.Key) +
                                " no longer matches its verified install receipt.");
                    }
                    state.SidePort = true;
                    continue;
                }
                if (file.Key == Shapes &&
                    StackSizeModifierPatchService.IsKnownOwnedShapeVariant(Shapes, Data.Value.SideShapes, current))
                {
                    state.SidePort = true;
                    continue;
                }
                bool known = file.Key == Shapes ?
                    StackSizeModifierPatchService.IsKnownOwnedShapeVariant(Shapes, file.Value, current) :
                    digest == Patch.Sha256(file.Value);
                if (!known) throw new InvalidDataException(Path.GetFileName(file.Key) +
                    " differs from the portable machine catalog. No files were changed.");
            }

            bool recorded = Patch.HasReceiptOrSupersededState(Key);
            state.Installed = installed == state.Shared.Count;
            if (state.Installed && (state.SidePort || state.PreviousFinish) && (prior == null || prior.Files == null))
                throw new InvalidDataException("The original Portable Production installation receipt is missing. No files were changed.");
            state.NeedsUpdate = state.Installed && (state.SidePort || state.PreviousFinish || missing || state.Pack.IconUpdates.Contains(Key));
            state.Refresh = state.Installed && Patch.RequiresBuildRefresh(Key, state.Build);
            state.Repair = installed > 0 && !state.Installed;
            if (state.Repair && (!recorded || (!repair.Ready && unknown.Count > 0)))
            {
                state.Reason = "Incomplete portable machine registration without a verified restoration. No files were changed.";
                return state;
            }
            if (installed == 0 && unknown.Count != 0 && !Patch.CanAdaptCleanFiles(state.Build, unknown, out state.Reason))
                return state;
            state.Verified = unknown.Count == 0;
            state.CanApply = true;
            state.Reason = state.Installed && state.SidePort ?
                "Update in place. Move existing side pipes or chests to the rear of the Mini Refinebot after updating." :
                state.Installed && state.PreviousFinish ? "Update both portable machine textures in place." :
                state.NeedsUpdate ? "Restore missing portable machine assets." :
                state.Refresh ? "Refresh Portable Production for this Steam build." :
                state.Installed ? "Both portable machines are available in the Craftbot." :
                recorded ? "Reinstall the portable machines before loading saves containing them." :
                "Adds a nine-stick collector and a five-slot refiner after the Small Chest.";
            return state;
        }

        private static List<Atlas.IconAsset> Plan(State state, string game, bool enabled,
            List<AtomicCustomPartFilePlan> plans)
        {
            foreach (Registration item in state.Shared)
            {
                AtomicCustomPartFilePlan plan = Add(plans, game, item.Path, item.Document.OriginalBytes,
                    item.Document.Render(enabled ? item.Enabled : item.Clean), false);
                if (item.Installed) plan.UninstallBytes = item.Document.Render(item.Clean);
            }
            List<Atlas.IconAsset> catalog = state.Icons;
            byte[] output = state.Pack.AtlasBytes;
            if (!enabled)
                output = Atlas.RemoveOptionalPack(Key, state.Index.Clean, state.AtlasBytes, ref catalog);
            if (Patch.Sha256(output) != Patch.Sha256(state.AtlasBytes))
                Add(plans, game, Png, state.AtlasBytes, output, false).IsAtlas = true;
            foreach (var file in Data.Value.Files)
            {
                byte[] bytes = file.Key == Shapes && enabled ?
                    StackSizeModifierPatchService.ComposeOwnedShapeBytes(Shapes, file.Value) : file.Value;
                Add(plans, game, file.Key, state.Current[file.Key], enabled ? bytes : null, true);
            }
            return catalog;
        }

        private static AtomicCustomPartFilePlan Add(List<AtomicCustomPartFilePlan> plans, string root,
            string relative, byte[] before, byte[] after, bool owned)
        {
            var plan = new AtomicCustomPartFilePlan {
                Path = Path.Combine(root, relative), RelativePath = relative, DisplayName = Path.GetFileName(relative),
                SourceExists = before != null, SourceBytes = before, OutputBytes = after,
                SourceHash = before == null ? "MISSING" : Patch.Sha256(before),
                OutputHash = after == null ? "MISSING" : Patch.Sha256(after),
                ReceiptSourceMissing = owned, ForceDeleteOnRemove = owned
            };
            plans.Add(plan);
            return plan;
        }

        private static byte[] ReadOwned(string game, string relative)
        {
            string path = Path.Combine(game, relative);
            return File.Exists(path) ? File.ReadAllBytes(path) : null;
        }

        private static void Result(GamePatchResult result, State state, bool installed, string reason)
        {
            result.Success = true;
            result.Installed = installed;

            string status = !state.CanApply ? PatchCompatibilityState.PartialConflict :
                installed ? (state.NeedsUpdate || state.Refresh ? PatchCompatibilityState.DefinitionUpdate :
                    PatchCompatibilityState.AdaptiveInstalled) :
                Patch.HasReceiptOrSupersededState(Key) ? "REINSTALL REQUIRED - SAVE PART AT RISK" :
                state.Verified ? PatchCompatibilityState.KnownClean : PatchCompatibilityState.CompatibleUpdate;
            Patch.FillResult(result, state.Build, status, true, state.CanApply, reason);
        }

        private static GamePatchResult NewResult(string game)
        {
            return new GamePatchResult { GamePath = game, Changes = new List<string>() };
        }

        private static GamePatchResult Fail(string message)
        {
            return new GamePatchResult { Success = false, Error = message, Changes = new List<string>() };
        }
    }
}
