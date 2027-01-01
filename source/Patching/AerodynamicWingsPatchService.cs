using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Atlas = RaidRescue.ScrapLabIconAtlasCoordinator;
using Patch = RaidRescue.AdaptivePatchSupport;
using Transaction = RaidRescue.AtomicCustomPartPatchSupport;

namespace RaidRescue
{
    internal static partial class AerodynamicWingsPatchService
    {
        private const string Version = "5";
        // Published 2.16.1 script bytes. The previous script need not ship
        // in this app, but both modes must remain upgradable after Steam Verify.
        private const string PreviousFlying = "D3007027BAE52AAA914E3E3D896D3AAF508D9890E7920B46B9CF2379506469DB";
        private const string PreviousParked = "8EE74049F11F4E5142B697B1ED63E53D60DE5474D795FB1F25B4CD02D7A66641";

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
            internal Registration Index, RecipeMove;
            internal byte[] AtlasBytes, CurrentScript, CurrentShapes;
            internal SteamBuildInfo Build;
            internal bool Installed, Repair, NeedsUpdate, Paused, CanApply, Refresh, Verified, UpgradeMounts;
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
            return SetEnabled(enabled, "");
        }

        public static GamePatchResult SetEnabled(bool enabled, string mode)
        {
            if (GamePatchService.IsGameRunning()) return Fail("Close Scrap Mechanic completely before changing Aerodynamic Wings.");
            string game = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(game)) return Fail("Scrap Mechanic was not found.");
            GamePatchResult result = Change(game, ProductPaths.LocalDataPath(
                "Game Backups", "Scrap Mechanic", "Secret Mods"), enabled, mode);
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
            return Change(gamePath, backupRoot, enabled, "");
        }

        internal static GamePatchResult Change(string game, string backupRoot, bool enabled, string mode)
        {
            var result = NewResult(game);
            try
            {
                State state = Probe(result);
                if (!state.CanApply) throw new InvalidOperationException(state.Reason);
                bool switchFlight = !String.IsNullOrEmpty(mode);
                if (switchFlight && (!enabled || !state.Installed || state.NeedsUpdate ||
                    (mode != "paused" && mode != "active")))
                    throw new InvalidOperationException("Install or repair the wings before changing flight mode.");
                if (!enabled && state.Repair)
                    throw new InvalidOperationException("Repair Aerodynamic Wings before removing it.");

                bool paused = switchFlight ? mode == "paused" : state.Paused;
                bool modeChange = switchFlight && paused != state.Paused;
                if (enabled == state.Installed && !modeChange && !state.NeedsUpdate && !state.Repair && !state.Refresh)
                {
                    Result(result, state, enabled, state.Reason);
                    result.AlreadyPatched = true;
                    return result;
                }
                if (state.Refresh && !state.NeedsUpdate && enabled && state.Installed && !modeChange)
                {
                    Patch.PrepareBuildRefresh(result, Key, state.Build, "Refreshed Aerodynamic Wings for this Steam build.");
                    result.Mode = state.Paused ? "paused" : "active";
                    return result;
                }

                var plans = new List<AtomicCustomPartFilePlan>();
                if (modeChange)
                {
                    // Upgrade only our script. Never replace the original shared
                    // file baselines with another part pack's later registrations.
                    Add(plans, game, Script, state.CurrentScript, paused ? Data.Value.Parked : Data.Value.Flying, true);
                    Transaction.Upgrade(Key, Title, Version, plans, result, game, backupRoot, state.Build, state.Icons);
                    state.Paused = paused;
                }
                else if (enabled && state.RecipeMove != null)
                {
                    // A healthy definition 4 needs only a recipe move. Leave
                    // the flight script, stack settings and other registrations alone.
                    Registration item = state.RecipeMove;
                    Add(plans, game, Core, item.Document.OriginalBytes, item.Document.Render(item.Enabled), false);
                    Transaction.Upgrade(Key, Title, Version, plans, result, game, backupRoot, state.Build, state.Icons);
                }
                else
                {
                    Transaction.PrepareSharedAtlasState(game, backupRoot, state.Icons);
                    if (enabled && !state.Installed && !state.Repair)
                        Patch.RetireVerifiedSupersededReceipt(Key, "Steam restored the original wing registrations.");
                    List<Atlas.IconAsset> remaining = Plan(state, game, enabled, plans);
                    if (enabled && state.Installed && state.UpgradeMounts)
                    {
                        // Keep the original uninstall baselines for all shared
                        // catalogs and recipes when adding the new rotation set.
                        plans.RemoveAll(plan => plan.SourceHash == plan.OutputHash);
                        Transaction.Upgrade(Key, Title, Version, plans, result, game, backupRoot, state.Build, remaining);
                    }
                    else
                        Transaction.Apply(Key, Title, Version, plans, result, game, backupRoot, state.Build, enabled, remaining);
                }
                state.NeedsUpdate = false;
                state.Refresh = false;
                string message = !enabled ? "Removed the wings, their recipes and flight simulation." :
                    state.RecipeMove != null ? "Moved all 15 wing recipes after Range Light Large." +
                        (paused ? " Flight stays paused." : "") :
                    state.UpgradeMounts && state.Installed ? "Updated all 15 wing hulls and side mounts. Recipes follow Range Light Large." +
                        (paused ? " Flight stays paused." : "") :
                    paused ? "Flight paused. All 15 wing parts and Craftbot recipes remain installed." :
                    modeChange ? "Resumed lift and drag on installed wing panels." :
                    "Installed all 15 wings and their Craftbot recipes. Point the markings forward.";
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
            AdaptivePatchReceipt prior = Patch.LoadReceipt(Key);
            var paths = new List<string>(Data.Value.Blocks.Keys) { Xml };
            int installed = 0;
            bool upgrade = false;
            bool legacyRotations = false;
            Registration misplacedRecipes = null;
            foreach (string relative in paths)
            {
                string path = Path.Combine(game, relative);
                LuaTextDocument doc = relative == Xml ? xml : Patch.ReadLua(path);
                Patch.RequireAdaptiveFormat(doc, Path.GetFileName(relative));
                bool previous;
                string clean = StripRegistration(relative, doc.NormalizedText, out previous);
                upgrade |= previous;
                bool present = clean != doc.NormalizedText;
                string on = Insert(relative, clean, state.Pack);
                if (relative == Rotations && present && on != doc.NormalizedText)
                    throw new InvalidDataException("The installed wing rotations were edited.");
                // Definitions 3 and 4 used the same 15 recipes after the thruster.
                // StripRegistration only accepts the complete, unedited block.
                var shared = new Registration { Path = relative, Document = doc,
                    Installed = present, Clean = clean, Enabled = present && !previous && relative != Core ? doc.NormalizedText : on };
                if (relative == Core && present && !previous && on != doc.NormalizedText)
                    misplacedRecipes = shared;
                state.Shared.Add(shared);
                if (relative == Xml) state.Index = shared;
                if (present) installed++;
                // Definitions 2 and 3 never touched Survival's rotation
                // registry. Its verified absence is an update, not a
                // partial Steam restore or an extra file we already own.
                if (relative == Rotations && !present && prior != null && prior.Files != null &&
                    (prior.DefinitionVersion == "2" || prior.DefinitionVersion == "3") &&
                    Patch.FindReceiptFile(prior, Rotations) == null &&
                    SteamUpdateRepair.IsVerifiedNative(Rotations, doc.OriginalHash))
                {
                    legacyRotations = true;
                    continue;
                }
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

            state.CurrentScript = ReadOwned(game, Script);
            state.CurrentShapes = ReadOwned(game, Shapes);
            if (state.CurrentScript != null)
            {
                string hash = Patch.Sha256(state.CurrentScript);
                bool previous = hash == PreviousFlying || hash == PreviousParked;
                upgrade |= previous;
                state.Paused = hash == PreviousParked || hash == Patch.Sha256(Data.Value.Parked);
                if (!state.Paused && !previous && hash != Patch.Sha256(Data.Value.Flying))
                    throw new InvalidDataException("ScrapLabWing.lua was edited. The file has been left intact.");
            }
            if (state.CurrentShapes != null && !StackSizeModifierPatchService.IsKnownOwnedShapeVariant(
                Shapes, Data.Value.ShapeBytes, state.CurrentShapes))
            {
                // Old box shapes can be either the twelve- or fifteen-part
                // release. Accept only byte-exact stock or stack-scaled forms.
                if (!StackSizeModifierPatchService.IsKnownOwnedShapeVariant(Shapes, BoxShapes.Value, state.CurrentShapes) &&
                    !StackSizeModifierPatchService.IsKnownOwnedShapeVariant(Shapes, Previous.Value.ShapeBytes, state.CurrentShapes))
                    throw new InvalidDataException("The installed wing shapes differ from the protected catalog.");
                upgrade = true;
            }
            bool missingModel = CustomPartModels.NeedsUpdate(game, Key);
            bool hasOwned = state.CurrentScript != null && state.CurrentShapes != null;
            bool recorded = Patch.HasReceiptOrSupersededState(Key);
            if (recorded && state.CurrentScript == null)
            {
                if (prior != null && prior.Files != null)
                {
                    AdaptivePatchReceiptFile file = Patch.FindReceiptFile(prior, Script);
                    state.Paused = file != null &&
                        (String.Equals(file.OutputHash, PreviousParked, StringComparison.OrdinalIgnoreCase) ||
                         String.Equals(file.OutputHash, Patch.Sha256(Data.Value.Parked), StringComparison.OrdinalIgnoreCase));
                }
            }
            bool complete = installed == state.Shared.Count - (legacyRotations ? 1 : 0);
            state.Installed = complete && hasOwned;
            state.UpgradeMounts = legacyRotations && prior.DefinitionVersion == "3";
            state.NeedsUpdate = state.Installed && (legacyRotations || upgrade || missingModel || state.Pack.IconUpdates.Contains(Key));
            if (state.Installed && !state.NeedsUpdate && misplacedRecipes != null)
            {
                state.RecipeMove = misplacedRecipes;
                state.NeedsUpdate = true;
            }
            state.Refresh = state.Installed && Patch.RequiresBuildRefresh(Key, state.Build);
            // An unrecognized partial block never reaches here. Every supplied
            // fragment was matched exactly and every missing one must have a
            // verified clean baseline or a receipt for a supported Steam update.
            state.Repair = installed > 0 && !state.Installed;
            if (state.Repair && (!recorded || (!repair.Ready && unknown.Count > 0)))
            {
                state.Reason = "Incomplete wing registration without a verified restoration. No files were changed.";
                return state;
            }
            if (installed == 0 && unknown.Count != 0 && !Patch.CanAdaptCleanFiles(state.Build, unknown, out state.Reason))
                return state;
            state.Verified = unknown.Count == 0;
            state.CanApply = true;
            state.Reason = state.Installed && (legacyRotations || upgrade) ?
                "Update wing hitboxes and side mounting. Recipes follow Range Light Large. Existing wings keep their IDs and grid sizes." +
                    (state.Paused ? " Flight stays paused." : "") :
                state.RecipeMove != null ? "Move all 15 wing recipes after Range Light Large." +
                    (state.Paused ? " Flight stays paused." : "") :
                state.Refresh ? "Refresh the wing scripts for this Steam build." : state.NeedsUpdate ? "Restore missing wing assets." :
                state.Installed ? (state.Paused ? "Flight is paused. All 15 parts stay registered." :
                "All 15 wings are installed. Lift and drag are active.") :
                recorded ? "Reinstall the wings before loading saves that contain them." :
                "Craft 12 straight and 3 pre-angled wings after Range Light Large.";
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
            Add(plans, game, Shapes, state.CurrentShapes,
                enabled ? StackSizeModifierPatchService.ComposeOwnedShapeBytes(Shapes, Data.Value.ShapeBytes) : null, true);
            Add(plans, game, Script, state.CurrentScript,
                enabled ? (state.Paused ? Data.Value.Parked : Data.Value.Flying) : null, true);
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
            result.Mode = installed ? (state.Paused ? "paused" : "active") : "";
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
