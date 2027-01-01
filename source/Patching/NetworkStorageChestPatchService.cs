using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    internal static class NetworkStorageChestPatchService
    {
        internal static string RemoveSharedContribution(string relative, string text, string language)
        {
            if (relative == IconXmlRelative)
            {
                int x, y;
                return ScrapLabIconAtlasCoordinator.TryGetEntry(text, PartUuid, out x, out y)
                    ? UnpatchIconXml(text, x, y) : text;
            }
            if (relative == ShapesIndexRelative && text.Contains(ShapeSetPath)) return UnpatchShapes(text);
            if (relative == ItemsRelative && text.Contains(PartUuid)) return UnpatchItems(text);
            if (relative == RecipesRelative && text.Contains(PartUuid)) return UnpatchRecipe(text);
            if (relative == RecipeManagerRelative && text.Contains("Network Storage Chest default unlock"))
                return UnpatchRecipeManager(text);
            if (relative == PipesRelative && text.Contains("Network Storage Chest pipe container"))
                return UnpatchPipes(text);
            if (language != null && text.Contains(PartUuid))
                return UnpatchLanguage(text, LoadLocalization()[language]);
            return text;
        }

        private const string ModKey = "NetworkStorageChest";
        private const string DefinitionVersion = "24";
        private const string LegacyV1RuntimeHash = "453BB866D4B4D564C79BFF9F4A2997131BF9826496608DBEA7709BE2730FC596";
        private const string LegacyV1IndexHash = "F036925AFA22A028CFED0A82E89A691442FC77DEB851D0876F3DD92ED535D4EC";
        private const string LegacyV2RuntimeHash = "B42F99CA53E5D36188F8BFC352DCB0F560A649BD6783E31DAE38BC22ECC3FB49";
        private const string LegacyV2GuiHash = "999B00353C31FBCA9EE94BF9B816132C8F773890BBC489B155236F028D6D5A37";
        private const string LegacyV2LocalizationHash = "4FF131F150F0FF472786CA49A701AFD05D3E04375A89C710A9412417A80A010F";
        private const string LegacyV3RuntimeHash = "10995F436F9126BCE80A990DB5449B92AD4443CCF4097F067238A3097562ED8B";
        private const string LegacyV4RuntimeHash = "90AAAA8A3D19F5D5CF301853166983FCFFA8EF4F9CBD3B3BDED4C4A28CA6CC13";
        private const string LegacyV4GuiHash = "2F37A3843B1FFE4BF4E2CE77DE486BE23276BBEB1EDC3DCE18E01E85FE429989";
        private const string LegacyV4ItemGuiHash = "22298C1EA57814283B9DA43CF358B127D0EB6B7A54EC1319334E342BB574EC08";
        private const string LegacyV4LocalizationHash = "7911651F5754AAE34D1F31A79497521EF60F2034105080DA1A38D9A165EDE281";
        private const string LegacyV5RuntimeHash = "2664371FB39424A7447DF8D2EB792C196DD946F34863D1D350D4DD608D142159";
        private const string LegacyV5GuiHash = "39878EA7472D42E899538279A46C5F114091F2FBBE2B1C5E14EA28BA888638A8";
        private const string LegacyV5ItemGuiHash = "88959FCB37EAABAD341558811FC95A016D5E6308495236B3CF840F700C7E9A2F";
        private const string LegacyV5LocalizationHash = "29E54DE45BC6F727FF5B5245670BE812064A4B5024C977B66D110EF31FDDBC68";
        private const string LegacyV6RuntimeHash = "95F9A18C4B6DD668EED84FEB4D8F8CF2A5377C68D8B6082AA3A99A9CE9CE3BE5";
        private const string LegacyV6GuiHash = "9AB2D9C0F0134CF3D7615E53DC67B0BCB8A0B9E3A236AB85283D9ECF7805E0E5";
        private const string LegacyV7RuntimeHash = "FFCF050028A72F09C0CEB10FBEEB73F5EE8C383EE3B0A20A54239E18E0C6B39E";
        private const string LegacyV8RuntimeHash = "3F034EA042DC6A1F4BBA1A1C0202BD7166EC71BDD3D8C29BCBF4FF24F19D5F10";
        private const string LegacyV8LocalizationHash = "B26B15812FDE24CB983F4509FDC2898D9CD248474F3FA9DFD2FC979D75A3DDCB";
        private const string LegacyV9RuntimeHash = "ED1B1D0C8B03C98A32129784680229DD09E5192668EBB8AEEE49C4E2F99DD31B";
        private const string LegacyV9IndexHash = "B8FC29D4E85319FE64D9E706A9ACB5F4BACE9CD37EAC684539DFDD85007B91E8";
        private const string LegacyV10RuntimeHash = "CC84F11BCE9756B6F18D668DDC99A4B82D71882BB2CD09AF1CF35DBABE57B707";
        private const string LegacyV11RuntimeHash = "F74C3FBDFEC348B453909F8ED3BF1D2F58C7CEA1A56A849A2EEA1421CD8FFF3C";
        private const string LegacyV11GuiHash = "8EC93E553AAF7A61A1F72818FD264FDA3F0C665A57031D0225EE6DCC026C89E4";
        private const string LegacyV11LocalizationHash = "9997B78FC93B22DF3E544E637A42ED39178C43A22CB44E1A17A5F44A0C44879F";
        private const string LegacyV12RuntimeHash = "D3FF2C3E8BE0952A395D5DE8DA2D18AE3D39C0EB320BA72993FDA9C80A265A86";
        private const string LegacyV12LocalizationHash = "30D9A86FC8CEFCEF719720AC95EAE464080EFD2D93FE88224FCF4D6B548A47A8";
        private const string LegacyV13RuntimeHash = "29062962D526C00AC7FF6EB2CC887AA29A74451AA57796A3BB6A27CB179DACA7";
        private const string LegacyV14RuntimeHash = "0C35897C9739952C9611E116B38C057621C4A2BDD61097C935D904ED5C848644";
        private const string LegacyV15RuntimeHash = "A700B15E9853BD0220C0ED69C85D4610E4916A1BE18AFC7B40234FB03F1064EF";
        private const string LegacyV15LocalizationHash = "3C9BF7BA9DE4607FA1DE39F698409A138E18C4C4C61DBCEC2624614A643CC345";
        private const string LegacyV16RuntimeHash = "6349A9D259EF9E64ED470BD07B872E437746FBBDF5E5E01935A6ED99192B26D9";
        private const string LegacyV16GuiHash = "674D22709832C1266AB91A00CFB6FD101F76772C69D054F3902AD541F2C15C3A";
        private const string LegacyV16LocalizationHash = "712EC0B28CF58B94DAF77FC33E337090369A86DF988001C8B3C13615B4BD11FE";
        private const string LegacyV17RuntimeHash = "FBABA802E2B82085D5B845580E21A1D3ACBC3003598CA505E8569F4805DFD452";
        private const string LegacyV18RuntimeHash = "FF516D656B8D9EA8EFE2AF18F1F642E1B52B3471B09DF28BD909091E9E89F088";
        private const string LegacyV19RuntimeHash = "53A4E919F9206198F58A57B4226BA4923CD8DC47014E7CF10F0CCBBA561F3F37";
        private const string LegacyV19GuiHash = "D184762572ABD58C8A9AC6658A668D9472E16BDF589B1E4980B7911A02ED9823";
        private const string LegacyV19LocalizationHash = "0911771BEBACB9EBCC4E01E17F8552169D5DA183C8F7ACB3F4C692B0F686BA55";
        private const string LegacyV23RuntimeHash = "EC1535FD868520D7C15F4B2FA6EB275274CF631DBAE994BB2EE663D68A8B2126";
        internal const string PartUuid = "bc7576a7-f226-459a-883c-e8460e955d63";
        internal const string VerifiedSteamBuildId = "24529696";
        internal const string VerifiedGameVersion = "1.0.5.876";
        private const string ShapeSetPath = "$SURVIVAL_DATA/Objects/Database/ShapeSets/ScrapLab/Parts/NetworkStorageChest.shapeset";
        private const string ResourcePrefix = "RaidRescue.Parts.NetworkStorageChest.";

        private static readonly string ShapesIndexRelative = Path.Combine("Survival", "Objects", "Database", "shapesets.json");
        private static readonly string ItemsRelative = Path.Combine("Survival", "Scripts", "game", "survival_items.lua");
        private static readonly string PipesRelative = Path.Combine("Survival", "Scripts", "game", "util", "pipes.lua");
        private static readonly string RecipesRelative = Path.Combine("Survival", "CraftingRecipes", "craftbot", "craftbot_core.json");
        private static readonly string RecipeManagerRelative = Path.Combine("Survival", "Scripts", "game", "managers", "RecipeManager.lua");
        private static readonly string IconXmlRelative = Path.Combine("Survival", "Gui", "IconMapSurvival.xml");
        private static readonly string IconPngRelative = Path.Combine("Survival", "Gui", "IconMapSurvival.png");

        private static readonly string[,] Languages = new string[,]
        {
            { "Brazilian", "3C6EAC82C2B49E9215196883FCB8B74AD749CBE82EFEA151D01D734A98592440" },
            { "Chinese", "03C675DF2720E7148E94140226A62BA3F7F96AA266851D5DA3B793CBC90D636D" },
            { "English", "BA935E110D8B0A5FC4AEFAAB0E76A7AA4A26ACEE6B6AD093F0F7E801B05AF3EE" },
            { "French", "4A56BC8A64C378DED64A40EEDC05FDA35DC9EB3F837E1F6850EEA05E0EEC2F4F" },
            { "German", "7D48F80C66A21F555003EB287D2E3E35031F05528305825498906D783DB286F8" },
            { "Italian", "C8DE862CFB7F8A2B6833B0BAA92195C4D4A09B1BB16D959B0344DDB6D19D836B" },
            { "Japanese", "98D81E337E4EC87B2BE2D5B5DE0209BEDFC54096AC153FB0F1BBE23D85E1B7C0" },
            { "Korean", "579693B35D7D9F95A997944667CDE15ECAB9C4740C55375ED3087FCA5C719BDD" },
            { "Polish", "B45802E61196CECEAB7BC51A0075F3051ED069EB4D1571010A8999CB79C544E9" },
            { "Russian", "8DC2C7D60D2E7756D18123588596F7108F1C657FFF99C9924B089DA8EA3BE855" },
            { "Spanish", "ECA2E0850CC3DC56AE811B2EB4043B0C657D407D9E8F813F9CBC7E3BF7EB6704" }
        };

        private sealed class LocalizedEntry
        {
            public string inventoryTitle { get; set; }
            public string inventoryUpper { get; set; }
            public string inventoryDescription { get; set; }
        }

        private sealed class TextState
        {
            public string RelativePath, DisplayName, KnownHash, Path, PatchedText, CleanText;
            public LuaTextDocument Document;
            public bool Clean, Installed, Known, IsIconXml, NeedsDefinitionUpdate;
        }

        private sealed class OwnedAsset
        {
            public string RelativePath, DisplayName, ResourceName, Path, CurrentHash;
            public byte[] Bytes;
            public bool Missing, Exact, LegacyExact;
        }

        private sealed class ProbeState
        {
            public readonly List<TextState> Texts = new List<TextState>();
            public readonly List<OwnedAsset> Owned = new List<OwnedAsset>();
            public byte[] AtlasBytes;
            public string AtlasPath, AtlasHash;
            public List<ScrapLabIconAtlasCoordinator.IconAsset> IconCatalog;
            public ScrapLabIconAtlasCoordinator.CatalogPlan CatalogPlan;
            public ScrapLabIconAtlasCoordinator.SharedAtlasReceipt AtlasReceipt;
            public bool AtlasClean, AtlasInstalled, AtlasKnown;
            public bool OwnedClean, OwnedInstalled, DefinitionUpdateAvailable;
            public bool RegistrationsClean, OrphanedOwnedAssets;
            public bool AllClean, AllInstalled, AllKnownClean;
        }

        public static GamePatchResult GetStatus()
        {
            try
            {
                string gamePath = GamePatchService.FindGameInstall();
                if (String.IsNullOrEmpty(gamePath)) return Failure("Scrap Mechanic was not found.");
                return GetStatusAt(gamePath);
            }
            catch (Exception exception) { return Failure(exception.Message); }
        }

        internal static GamePatchResult GetStatusAt(string gamePath)
        {
            GamePatchResult result = NewResult(gamePath, false);
            try
            {
                SteamBuildInfo build = ReadBuild(gamePath, result);
                ProbeState state = Probe(gamePath);
                if (CanRepair(state, build)) return SteamUpdateRepair.Available(result, build);
                result.Success = true;
                if (state.AllInstalled)
                {
                    result.Installed = true;
                    result.AlreadyPatched = true;
                    result.NeedsUpdate = state.DefinitionUpdateAvailable;
                    AdaptivePatchSupport.FillResult(result, build,
                        state.DefinitionUpdateAvailable ? PatchCompatibilityState.DefinitionUpdate :
                        state.AllKnownClean ? PatchCompatibilityState.KnownInstalled : PatchCompatibilityState.AdaptiveInstalled,
                        !state.AllKnownClean, true,
                        state.DefinitionUpdateAvailable
                            ? "Update the Network Storage Chest to withdraw finished items from connected Mini Refinebots."
                            : "The Network Storage Chest part, recipe, runtime, localization, and icon are intact.");
                    return result;
                }
                if (state.AllClean)
                {
                    string reason;
                    bool canApply = CanApplyClean(state, build, out reason);
                    if (AdaptivePatchSupport.
                        HasReceiptOrSupersededState(ModKey) &&
                        canApply)
                        AdaptivePatchSupport.FillResult(result, build, "REINSTALL REQUIRED - SAVE PART AT RISK", true, true,
                            "Steam removed the Network Storage Chest registrations. Reinstall before loading a world that may contain the part.");
                    else
                        AdaptivePatchSupport.FillResult(result, build,
                            state.AllKnownClean ? PatchCompatibilityState.KnownClean : canApply ? PatchCompatibilityState.CompatibleUpdate : PatchCompatibilityState.OtherModification,
                            !state.AllKnownClean, canApply, reason);
                    return result;
                }
                AdaptivePatchSupport.FillResult(result, build, PatchCompatibilityState.PartialConflict, false, false,
                    "A Network Storage Chest registration, owned file, recipe, language entry, or icon is missing, duplicated, or edited.");
                return result;
            }
            catch (Exception exception) { result.Error = exception.Message; return result; }
        }

        public static GamePatchResult SetEnabled(bool enabled)
        {
            if (GamePatchService.IsGameRunning()) return Failure("Scrap Mechanic is running. Close the game completely before changing Network Storage Chest.");
            string gamePath = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(gamePath)) return Failure("Scrap Mechanic was not found.");
            GamePatchResult result = SetEnabledAt(gamePath,
                ProductPaths.LocalDataPath("Game Backups", "Scrap Mechanic", "Secret Mods"), enabled);
            return GameScriptCacheInvalidator.DeleteAfterChanges(gamePath, result);
        }

        internal static GamePatchResult SetEnabledAt(string gamePath, string backupRoot, bool enabled)
        {
            GamePatchResult result = NewResult(gamePath, enabled);
            try
            {
                SteamBuildInfo build = ReadBuild(gamePath, result);
                ProbeState state = Probe(gamePath);
                if (enabled && state.AllInstalled && state.DefinitionUpdateAvailable)
                {
                    AtomicCustomPartPatchSupport.PrepareSharedAtlasState(
                        gamePath, backupRoot, state.IconCatalog);
                    List<AtomicCustomPartFilePlan> updatePlans = BuildDefinitionUpdatePlans(state);
                    ApplyDefinitionUpdate(updatePlans, result, gamePath, backupRoot, build);
                    result.Success = true;
                    result.Installed = true;
                    result.NeedsUpdate = false;
                    result.Changes.Add("Connected Mini Refinebots now supply finished items to storage terminals. Deposits still go to storage containers.");
                    AdaptivePatchSupport.FillResult(result, build, PatchCompatibilityState.AdaptiveInstalled,
                        !state.AllKnownClean, true, "Network Storage Chest was updated and verified. Mini Refinebot outputs are available for withdrawal.");
                    SecretModBackupRetention.Prune(backupRoot, ModKey, result.BackupPath, result);
                    return result;
                }
                if (enabled && state.AllInstalled)
                {
                    AtomicCustomPartPatchSupport.PrepareSharedAtlasState(
                        gamePath, backupRoot, state.IconCatalog);
                    result.Success = true; result.Installed = true; result.AlreadyPatched = true;
                    AdaptivePatchSupport.FillResult(result, build, PatchCompatibilityState.AdaptiveInstalled,
                        !state.AllKnownClean, true, "Network Storage Chest is already installed.");
                    return result;
                }
                if (!enabled && state.AllClean)
                {
                    CustomPartModels.CleanOrphans(gamePath, ModKey, result);
                    foreach (OwnedAsset owned in state.Owned)
                        if (owned.Exact || owned.LegacyExact)
                            CustomPartModels.DeleteVerifiedOrphan(owned.Path, owned.CurrentHash, result);
                    AdaptivePatchSupport.DeleteReceipt(ModKey);
                    AdaptivePatchSupport.DeleteBuildActivation(ModKey);
                    result.Success = true; result.Installed = false; result.AlreadyPatched = true;
                    AdaptivePatchSupport.FillResult(result, build,
                        state.AllKnownClean ? PatchCompatibilityState.KnownClean : PatchCompatibilityState.CompatibleUpdate,
                        !state.AllKnownClean, true, "Network Storage Chest is already removed.");
                    return result;
                }
                bool retiredSupersededState = false;
                if (enabled)
                {
                    bool repair = CanRepair(state, build);
                    if (repair) state.OrphanedOwnedAssets = true;
                    if (!repair && !state.AllClean) throw new InvalidOperationException("Network Storage Chest cannot be installed because its protected state is partial or conflicting.");
                    string reason;
                    if (!repair && !CanApplyClean(state, build, out reason)) throw new InvalidOperationException("Network Storage Chest cannot be installed: " + reason);
                    retiredSupersededState =
                        !repair && AdaptivePatchSupport.RetireVerifiedSupersededReceipt(
                            ModKey,
                            "Steam Verify removed the Network Storage Chest registrations while leaving its old install receipt behind.");
                    AtomicCustomPartPatchSupport.PrepareSharedAtlasState(
                        gamePath, backupRoot, state.IconCatalog);
                }
                else if (!state.AllInstalled)
                    throw new InvalidOperationException("Network Storage Chest cannot be removed because a protected registration, file, or icon was edited.");
                else
                    AtomicCustomPartPatchSupport.PrepareSharedAtlasState(
                        gamePath, backupRoot, state.IconCatalog);

                List<AtomicCustomPartFilePlan> plans = enabled ? BuildInstallPlans(state) : BuildRemovePlans(state, backupRoot);
                AtomicCustomPartPatchSupport.Apply(ModKey, "Network Storage Chest", DefinitionVersion,
                    plans, result, gamePath, backupRoot, build, enabled, state.IconCatalog);
                result.Success = true; result.Installed = enabled;
                result.Changes.Add(enabled
                    ? "Installed the Network Storage Chest, three-slot deposit tray, routing-mode control, catalog, and server-authoritative transfers."
                    : "Removed the Network Storage Chest registrations, recipe, runtime, localization, and icon entry.");
                result.Changes.Add(enabled
                    ? "Added the default-unlocked Craftbot recipe and optional Wireless Vacuum Pipe integration."
                    : "Preserved Wireless Vacuum Pipe and every other shared ScrapLab icon and patch.");
                if (retiredSupersededState)
                    result.Changes.Add(
                        "Automatically retired the Steam-overwritten Network Storage Chest receipt before creating a fresh uninstall state.");
                AdaptivePatchSupport.FillResult(result, build,
                    enabled ? (state.AllKnownClean ? PatchCompatibilityState.KnownInstalled : PatchCompatibilityState.AdaptiveInstalled)
                            : (state.AllKnownClean ? PatchCompatibilityState.KnownClean : PatchCompatibilityState.CompatibleUpdate),
                    !state.AllKnownClean, true, enabled ? "Network Storage Chest was installed and verified." : "Network Storage Chest was removed and verified.");
                AdaptivePatchSupport.QueueBuildActivation(result, ModKey, enabled);
                SecretModBackupRetention.Prune(backupRoot, ModKey, result.BackupPath, result);
                return result;
            }
            catch (Exception exception) { result.Success = false; result.Error = exception.Message; return result; }
        }

        private static ProbeState Probe(string gamePath)
        {
            ProbeState state = new ProbeState();
            state.Texts.Add(ReadText(gamePath, ShapesIndexRelative, "shapesets.json", "FF30F988FCDF775604AA54E1AF3E97CBCC4AE45F7EDCAB7B528694933D7E2511", ShapeSetPath, PatchShapes, UnpatchShapes, false));
            state.Texts.Add(ReadText(gamePath, ItemsRelative, "survival_items.lua", "ACDAD2CF9163655F87796D996A58DDE381AC1221B1337AEF049E38066B199789", PartUuid, PatchItems, UnpatchItems, false));
            state.Texts.Add(ReadText(gamePath, PipesRelative, "pipes.lua", "9E494D72BE3CDB8E666F4B1B2AFD34C2105CA2E653468251ABE8D302180F8146", "obj_container_network_storage_chest", PatchPipes, UnpatchPipes, false));
            state.Texts.Add(ReadRecipe(gamePath));
            state.Texts.Add(ReadText(gamePath, RecipeManagerRelative, "RecipeManager.lua", "4290B7B0FF9370B5C6E4D3E98DD3AC62B3934A80DAB36A6EA7EE18D2C62400B5", "Network Storage Chest default unlock", PatchRecipeManager, UnpatchRecipeManager, false));
            state.Texts.Add(ReadText(gamePath, IconXmlRelative, "IconMapSurvival.xml", "5DA34EF427C912BDF64BD1993834A78DBD86F11DFF16FD63B61F3FA9C1ECDDDB", PartUuid, delegate(string text) { return text; }, delegate(string text) { return text; }, true));

            Dictionary<string, LocalizedEntry> localization = LoadLocalization();
            for (int index = 0; index < Languages.GetLength(0); index++)
            {
                string language = Languages[index, 0];
                LocalizedEntry entry = localization[language];
                state.Texts.Add(ReadLanguage(gamePath, language, Languages[index, 1], entry));
            }

            TextState iconXml = FindText(state, IconXmlRelative);
            state.AtlasPath = Path.Combine(gamePath, IconPngRelative);
            if (!File.Exists(state.AtlasPath)) throw new FileNotFoundException("IconMapSurvival.png was not found.", state.AtlasPath);
            state.AtlasBytes = File.ReadAllBytes(state.AtlasPath);
            state.AtlasHash = AdaptivePatchSupport.Sha256(state.AtlasBytes);
            state.IconCatalog = ScrapLabIconAtlasCoordinator.LoadGameCatalog(gamePath);
            state.CatalogPlan = ScrapLabIconAtlasCoordinator.EnsureCatalog(
                iconXml.Document.NormalizedText, state.AtlasBytes, state.IconCatalog, iconXml.Document.OriginalHash);
            state.AtlasInstalled = state.CatalogPlan.Registered.Contains(PartUuid);
            state.AtlasClean = !state.AtlasInstalled;
            state.AtlasReceipt = ScrapLabIconAtlasCoordinator.LoadReceipt(AdaptivePatchSupport.GetSharedStatePath("ScrapLab-Icon-Pack.json"));
            state.AtlasKnown = (String.Equals(state.AtlasHash, "4288CAA081C8674E8D69640C717802C3883E1AA53181C6A9ABA86BBCFE7D9146", StringComparison.OrdinalIgnoreCase)
                || String.Equals(state.AtlasHash, "C33A5A5DE6E7B11B7F9319BA928383E5DDF02E78C35BBCF25CA789AEF627A4D5", StringComparison.OrdinalIgnoreCase))
                || ScrapLabIconAtlasCoordinator.IsTrustedReceipt(state.AtlasReceipt, state.AtlasHash, state.IconCatalog);
            if (state.AtlasReceipt != null && String.Equals(state.AtlasReceipt.IconXmlHash, iconXml.Document.OriginalHash, StringComparison.OrdinalIgnoreCase)) iconXml.Known = true;

            AddOwned(state, gamePath, Path.Combine("Survival", "Scripts", "ScrapLab", "Parts", "NetworkStorageChest", "NetworkStorageChest.lua"), "Network Storage Chest script", ResourcePrefix + "NetworkStorageChest.lua");
            AddOwned(state, gamePath, Path.Combine("Survival", "Scripts", "ScrapLab", "Storage", "NetworkInventoryIndex.lua"), "Network inventory index", ResourcePrefix + "NetworkInventoryIndex.lua");
            AddOwned(state, gamePath, Path.Combine("Survival", "Gui", "JsonGuis", "ScrapLab", "Parts", "NetworkStorageChest.gui"), "Network Storage Chest GUI", ResourcePrefix + "NetworkStorageChest.gui");
            AddOwned(state, gamePath, Path.Combine("Survival", "Gui", "JsonGuis", "ScrapLab", "Parts", "NetworkStorageChestItem.gui"), "Network Storage Chest item card", ResourcePrefix + "NetworkStorageChestItem.gui");
            AddOwned(state, gamePath, Path.Combine("Survival", "Objects", "Database", "ShapeSets", "ScrapLab", "Parts", "NetworkStorageChest.shapeset"), "Network Storage Chest shape set", ResourcePrefix + "NetworkStorageChest.shapeset");
            AddOwned(state, gamePath, Path.Combine("Survival", "Scripts", "ScrapLab", "Parts", "NetworkStorageChest", "NetworkStorageChest.localization.json"), "Network Storage Chest localization", ResourcePrefix + "NetworkStorageChest.localization.json");

            state.OwnedClean = true; state.OwnedInstalled = true;
            bool anyLegacyOwned = false;
            foreach (OwnedAsset owned in state.Owned)
            {
                state.OwnedClean &= owned.Missing;
                state.OwnedInstalled &= owned.Exact || owned.LegacyExact;
                anyLegacyOwned |= owned.LegacyExact;
            }
            bool anyTextUpdate = false;
            foreach (TextState text in state.Texts) anyTextUpdate |= text.NeedsDefinitionUpdate;
            state.DefinitionUpdateAvailable = state.OwnedInstalled && (anyLegacyOwned || anyTextUpdate);
            bool textsClean = true, textsInstalled = true, known = state.AtlasKnown;
            foreach (TextState text in state.Texts)
            {
                if (text.IsIconXml) { textsClean &= state.AtlasClean; textsInstalled &= state.AtlasInstalled; }
                else { textsClean &= text.Clean; textsInstalled &= text.Installed; }
                known &= text.Known;
            }
            state.RegistrationsClean = textsClean;
            state.OrphanedOwnedAssets = state.RegistrationsClean &&
                state.OwnedInstalled;
            state.AllClean = state.RegistrationsClean &&
                (state.OwnedClean || state.OwnedInstalled);
            bool modelUpdate = CustomPartModels.NeedsUpdate(gamePath, ModKey);
            state.DefinitionUpdateAvailable |= state.OwnedInstalled &&
                (modelUpdate || (state.AtlasInstalled && state.CatalogPlan.IconUpdates.Contains(ModKey)));
            state.AllInstalled = textsInstalled && state.OwnedInstalled && state.AtlasInstalled;
            state.AllKnownClean = known;
            return state;
        }

        private static TextState ReadText(string gamePath, string relative, string display, string knownHash, string marker,
            Func<string, string> patch, Func<string, string> unpatch, bool iconXml)
        {
            string path = Path.Combine(gamePath, relative);
            if (!File.Exists(path)) throw new FileNotFoundException(display + " was not found.", path);
            LuaTextDocument document = AdaptivePatchSupport.ReadLua(path);
            AdaptivePatchSupport.RequireAdaptiveFormat(document, display);
            int count = AdaptivePatchSupport.Count(document.NormalizedText, marker);
            TextState state = new TextState { RelativePath = relative, DisplayName = display, KnownHash = knownHash, Path = path, Document = document, IsIconXml = iconXml,
                Known = String.Equals(document.OriginalHash, knownHash, StringComparison.OrdinalIgnoreCase) || IsTrustedExistingOutput(relative, document.OriginalHash) ||
                    (relative == RecipeManagerRelative && SteamUpdateRepair.IsVerifiedSharedPartText(relative, document)) ||
                    TreeSaplingsPatchService.HasIntactSharedPatch(relative, document.NormalizedText) };
            if (iconXml) { state.Clean = count == 0; state.Installed = count == 1; return state; }
            if (count == 0) { state.PatchedText = patch(document.NormalizedText); state.Clean = true; }
            else if (count == 1)
            {
                state.CleanText = unpatch(document.NormalizedText);
                state.PatchedText = patch(state.CleanText);
                // Verify this exact protected block independently of later
                // ScrapLab blocks appended to the same shared file.
                state.Installed = AdaptivePatchSupport.Count(
                    state.CleanText, marker) == 0;
            }
            return state;
        }

        private static TextState ReadLanguage(string gamePath, string language, string knownHash, LocalizedEntry entry)
        {
            string relative = Path.Combine("Survival", "Gui", "Language", language, "inventoryDescriptions.json");
            return ReadText(gamePath, relative, language + " inventory descriptions", knownHash, PartUuid,
                delegate(string text) { return PatchLanguage(text, entry); }, delegate(string text) { return UnpatchLanguage(text, entry); }, false);
        }

        private static TextState ReadRecipe(string gamePath)
        {
            string path = Path.Combine(gamePath, RecipesRelative);
            if (!File.Exists(path)) throw new FileNotFoundException("craftbot_core.json was not found.", path);
            LuaTextDocument document = AdaptivePatchSupport.ReadLua(path);
            AdaptivePatchSupport.RequireAdaptiveFormat(document, "craftbot_core.json");
            string text = document.NormalizedText;
            int markerCount = AdaptivePatchSupport.Count(text, PartUuid);
            TextState state = new TextState
            {
                RelativePath = RecipesRelative,
                DisplayName = "craftbot_core.json",
                KnownHash = "7AE14EA8224965276835A3E1C7FCFA7366EC91810F8FEE339C7E584A0022157E",
                Path = path,
                Document = document,
                Known = String.Equals(document.OriginalHash, "7AE14EA8224965276835A3E1C7FCFA7366EC91810F8FEE339C7E584A0022157E", StringComparison.OrdinalIgnoreCase) ||
                    IsTrustedExistingOutput(RecipesRelative, document.OriginalHash)
            };
            if (markerCount == 0)
            {
                state.PatchedText = PatchRecipe(text);
                state.Clean = true;
            }
            else if (markerCount == 1 && AdaptivePatchSupport.Count(text, RecipeEntry) == 1)
            {
                state.CleanText = UnpatchRecipe(text);
                state.PatchedText = PatchRecipe(state.CleanText);
                state.Installed = AdaptivePatchSupport.Count(state.CleanText, PartUuid) == 0;
                state.NeedsDefinitionUpdate = state.Installed &&
                    !String.Equals(state.PatchedText, text, StringComparison.Ordinal);
            }
            return state;
        }

        private static bool CanRepair(ProbeState state, SteamBuildInfo build)
        {
            if (state.AllClean || state.AllInstalled || !state.OwnedInstalled ||
                !state.AtlasKnown || (!state.AtlasClean && !state.AtlasInstalled)) return false;
            SteamUpdateRepair repair = new SteamUpdateRepair(ModKey, build);
            foreach (TextState text in state.Texts)
            {
                bool icon = String.Equals(text.RelativePath, IconXmlRelative,
                    StringComparison.OrdinalIgnoreCase);
                repair.Check(text.RelativePath, text.Document.OriginalHash,
                    icon ? state.AtlasClean : text.Clean,
                    icon ? state.AtlasInstalled : text.Installed);
            }
            return repair.Ready;
        }

        private static bool CanApplyClean(ProbeState state, SteamBuildInfo build, out string reason)
        {
            if (state.AllKnownClean) { reason = "Verified Steam build 24529696 Network Storage Chest targets."; return true; }
            if (build != null && build.Valid && String.Equals(build.BuildId, VerifiedSteamBuildId, StringComparison.Ordinal)
                && String.Equals(build.GameVersion, VerifiedGameVersion, StringComparison.Ordinal))
            { reason = "A protected Network Storage Chest target differs from the verified current Steam build."; return false; }
            List<string> unknown = new List<string>();
            foreach (TextState text in state.Texts) if (!text.Known) unknown.Add(text.Path);
            if (!state.AtlasKnown) unknown.Add(state.AtlasPath);
            return AdaptivePatchSupport.CanAdaptCleanFiles(build, unknown, out reason);
        }

        private static List<AtomicCustomPartFilePlan> BuildInstallPlans(ProbeState state)
        {
            List<AtomicCustomPartFilePlan> plans = new List<AtomicCustomPartFilePlan>();
            foreach (TextState text in state.Texts) if (!text.IsIconXml) AddTextPlan(plans, text, text.PatchedText);
            TextState xml = FindText(state, IconXmlRelative);
            ScrapLabIconAtlasCoordinator.CatalogPlan catalog = state.CatalogPlan ?? ScrapLabIconAtlasCoordinator.EnsureCatalog(xml.Document.NormalizedText, state.AtlasBytes, state.IconCatalog);
            ScrapLabIconAtlasCoordinator.IconPlacement placement = catalog.Placements[PartUuid];
            string xmlOutput = xml.Document.NormalizedText;
            if (state.AtlasInstalled)
                xml.CleanText = UnpatchIconXml(xmlOutput, placement.X, placement.Y);
            else xmlOutput = PatchIconXml(xmlOutput, placement.X, placement.Y);
            AddTextPlan(plans, xml, xmlOutput);
            if (catalog.AtlasChanged) AddBinaryPlan(plans, IconPngRelative, "IconMapSurvival.png", state.AtlasPath, state.AtlasBytes, catalog.AtlasBytes, true, false);
            foreach (OwnedAsset owned in state.Owned)
                AddOwnedPlan(plans, owned, owned.Bytes,
                    state.OrphanedOwnedAssets);
            return plans;
        }

        private static List<AtomicCustomPartFilePlan> BuildRemovePlans(ProbeState state, string backupRoot)
        {
            List<AtomicCustomPartFilePlan> plans = new List<AtomicCustomPartFilePlan>();
            foreach (TextState text in state.Texts) if (!text.IsIconXml) AddTextPlan(plans, text, text.CleanText);
            TextState xml = FindText(state, IconXmlRelative);
            int x, y;
            if (!ScrapLabIconAtlasCoordinator.TryGetEntry(xml.Document.NormalizedText, PartUuid, out x, out y)) throw new InvalidDataException("The Network Storage Chest icon entry is missing.");
            string xmlOutput = UnpatchIconXml(xml.Document.NormalizedText, x, y);
            AddTextPlan(plans, xml, xmlOutput);
            byte[] baseline =
                AtomicCustomPartPatchSupport.ReadActiveAtlasBaseline();
            byte[] atlasOutput = ScrapLabIconAtlasCoordinator.RemoveCatalogWhenUnused(xmlOutput, state.AtlasBytes, state.IconCatalog, baseline);
            if (!BytesEqual(atlasOutput, state.AtlasBytes)) AddBinaryPlan(plans, IconPngRelative, "IconMapSurvival.png", state.AtlasPath, state.AtlasBytes, atlasOutput, true, false);
            foreach (OwnedAsset owned in state.Owned)
                AddOwnedPlan(plans, owned, null, false);
            return plans;
        }

        private static void AddOwned(ProbeState state, string gamePath, string relative, string display, string resource)
        {
            byte[] cleanBytes = GetResource(resource);
            byte[] bytes = cleanBytes;
            bytes = StackSizeModifierPatchService.ComposeOwnedShapeBytes(
                relative, bytes);
            string path = Path.Combine(gamePath, relative); bool missing = !File.Exists(path);
            byte[] current = missing ? null : File.ReadAllBytes(path);
            string currentHash = missing ? null : AdaptivePatchSupport.Sha256(current);
            bool exact = !missing &&
                StackSizeModifierPatchService.IsKnownOwnedShapeVariant(
                    relative, cleanBytes, current);
            state.Owned.Add(new OwnedAsset { RelativePath = relative, DisplayName = display, ResourceName = resource, Path = path, Bytes = bytes,
                Missing = missing, Exact = exact, CurrentHash = currentHash,
                LegacyExact = !missing && !exact && (CustomPartModels.IsPreviousShape(relative, current) ||
                    IsLegacyOwnedHash(relative, currentHash)) });
        }

        private static bool IsLegacyOwnedHash(string relative, string hash)
        {
            if (CustomPartModels.IsPreviousFile(relative, hash)) return true;
            string file = Path.GetFileName(relative);
            if (String.Equals(file, "NetworkStorageChest.lua", StringComparison.OrdinalIgnoreCase))
                return String.Equals(hash, LegacyV1RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV2RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV3RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV4RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV5RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV6RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV7RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV8RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV9RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV10RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV11RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV12RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV13RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV14RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV15RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV16RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV17RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV18RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV19RuntimeHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV23RuntimeHash, StringComparison.OrdinalIgnoreCase);
            if (String.Equals(file, "NetworkInventoryIndex.lua", StringComparison.OrdinalIgnoreCase))
                return String.Equals(hash, LegacyV1IndexHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV9IndexHash, StringComparison.OrdinalIgnoreCase);
            if (String.Equals(file, "NetworkStorageChest.gui", StringComparison.OrdinalIgnoreCase))
                return String.Equals(hash, LegacyV2GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV4GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV5GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV6GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV11GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV16GuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV19GuiHash, StringComparison.OrdinalIgnoreCase);
            if (String.Equals(file, "NetworkStorageChestItem.gui", StringComparison.OrdinalIgnoreCase))
                return String.Equals(hash, LegacyV4ItemGuiHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV5ItemGuiHash, StringComparison.OrdinalIgnoreCase);
            if (String.Equals(file, "NetworkStorageChest.localization.json", StringComparison.OrdinalIgnoreCase))
                return String.Equals(hash, LegacyV2LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV4LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV5LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV8LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV11LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV12LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV15LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV16LocalizationHash, StringComparison.OrdinalIgnoreCase) ||
                    String.Equals(hash, LegacyV19LocalizationHash, StringComparison.OrdinalIgnoreCase);
            return false;
        }

        private static List<AtomicCustomPartFilePlan> BuildDefinitionUpdatePlans(ProbeState state)
        {
            if (state == null || !state.DefinitionUpdateAvailable)
                throw new InvalidOperationException("The Network Storage Chest definition update is not available.");
            List<AtomicCustomPartFilePlan> plans = new List<AtomicCustomPartFilePlan>();
            foreach (OwnedAsset owned in state.Owned)
                if (owned.LegacyExact) AddOwnedPlan(plans, owned, owned.Bytes, false);
            foreach (TextState text in state.Texts)
                if (text.NeedsDefinitionUpdate) AddTextPlan(plans, text, text.PatchedText);
            if (state.CatalogPlan.AtlasChanged)
                AddBinaryPlan(plans, IconPngRelative, "IconMapSurvival.png", state.AtlasPath,
                    state.AtlasBytes, state.CatalogPlan.AtlasBytes, true, false);
            return plans;
        }

        private static void ApplyDefinitionUpdate(List<AtomicCustomPartFilePlan> plans,
            GamePatchResult result, string gamePath, string backupRoot, SteamBuildInfo build)
        {
            AdaptivePatchReceipt receipt = AdaptivePatchSupport.LoadReceipt(ModKey);
            if (receipt == null || receipt.Files == null)
                throw new InvalidOperationException("The original Network Storage Chest receipt is missing, so its runtime cannot be updated safely.");
            foreach (AtomicCustomPartFilePlan plan in plans)
            {
                // The shared image belongs to the verified catalog. The
                // original per-mod receipt may only contain the XML entry.
                if (plan.IsAtlas) continue;
                AdaptivePatchReceiptFile file = AdaptivePatchSupport.FindReceiptFile(receipt, plan.RelativePath);
                bool receiptMatch = file != null && String.Equals(file.OutputHash, plan.SourceHash, StringComparison.OrdinalIgnoreCase);
                bool trustedSharedRecipe = String.Equals(plan.RelativePath, RecipesRelative, StringComparison.OrdinalIgnoreCase) &&
                    IsTrustedExistingOutput(plan.RelativePath, plan.SourceHash);
                if (!receiptMatch && !trustedSharedRecipe &&
                    !StackSizeModifierPatchService.IsTrustedInstalledShape(plan.RelativePath, plan.SourceHash, build))
                    throw new InvalidOperationException(plan.DisplayName + " no longer matches its verified install receipt.");
            }

            AtomicCustomPartPatchSupport.Upgrade(ModKey, "Network Storage Chest", DefinitionVersion,
                plans, result, gamePath, backupRoot, build, ScrapLabIconAtlasCoordinator.LoadGameCatalog(gamePath));
        }

        private static void AddTextPlan(List<AtomicCustomPartFilePlan> plans, TextState state, string output)
        {
            if (output == null) throw new InvalidDataException(state.DisplayName + " has no verified output.");
            AddBinaryPlan(plans, state.RelativePath, state.DisplayName, state.Path, state.Document.OriginalBytes, state.Document.Render(output), false, false);
            if (state.CleanText != null)
                plans[plans.Count - 1].UninstallBytes = state.Document.Render(state.CleanText);
        }

        private static void AddOwnedPlan(List<AtomicCustomPartFilePlan> plans,
            OwnedAsset owned, byte[] output,
            bool restoreAsMissing)
        {
            bool exists = File.Exists(owned.Path); byte[] source = exists ? File.ReadAllBytes(owned.Path) : null;
            AtomicCustomPartFilePlan plan = AddBinaryPlan(plans,
                owned.RelativePath, owned.DisplayName, owned.Path,
                source, output, false, output == null);
            plan.ReceiptSourceMissing = restoreAsMissing;
        }

        private static AtomicCustomPartFilePlan AddBinaryPlan(
            List<AtomicCustomPartFilePlan> plans, string relative,
            string display, string path, byte[] source, byte[] output,
            bool atlas, bool forceDelete)
        {
            bool exists = source != null;
            AtomicCustomPartFilePlan plan = new AtomicCustomPartFilePlan { RelativePath = relative, DisplayName = display, Path = path, SourceExists = exists,
                SourceBytes = source, OutputBytes = output, SourceHash = exists ? AdaptivePatchSupport.Sha256(source) : "MISSING",
                OutputHash = output == null ? "MISSING" : AdaptivePatchSupport.Sha256(output), IsAtlas = atlas, ForceDeleteOnRemove = forceDelete };
            plans.Add(plan);
            return plan;
        }

        private static string PatchShapes(string text) { return InsertAfterUnique(text, "\t\t\"$SURVIVAL_DATA/Objects/Database/ShapeSets/interactive_shared.shapeset\",", "\n\t\t\"" + ShapeSetPath + "\","); }
        private static string UnpatchShapes(string text) { return RemoveUnique(text, "\n\t\t\"" + ShapeSetPath + "\","); }
        private static string PatchItems(string text) { return InsertAfterUnique(text, "\tobj_container_smallchest_pipe = sm.uuid.new( \"4c474cff-3f6a-4306-93d1-c4c74578afd2\" ),", "\n\t-- SCRAPLAB PART: Network Storage Chest UUID.\n\tobj_container_network_storage_chest = sm.uuid.new( \"" + PartUuid + "\" ),"); }
        private static string UnpatchItems(string text) { return RemoveUnique(text, "\n\t-- SCRAPLAB PART: Network Storage Chest UUID.\n\tobj_container_network_storage_chest = sm.uuid.new( \"" + PartUuid + "\" ),"); }
        private static string PatchPipes(string text) { return ReplaceUnique(text, "\tobj_container_smallchest_pipe\n}", "\tobj_container_smallchest_pipe,\n\t-- SCRAPLAB PART: Network Storage Chest pipe container.\n\tobj_container_network_storage_chest\n}"); }
        private static string UnpatchPipes(string text) { return ReplaceUnique(text, "\tobj_container_smallchest_pipe,\n\t-- SCRAPLAB PART: Network Storage Chest pipe container.\n\tobj_container_network_storage_chest\n}", "\tobj_container_smallchest_pipe\n}"); }

        private static string RecipeEntry { get { return ScrapLabCraftbotRecipeOrder.NetworkStorageChestRecipe; } }
        private static string PatchRecipe(string text) { return ScrapLabCraftbotRecipeOrder.PlaceRecipe(text, PartUuid); }
        private static string UnpatchRecipe(string text) { return ScrapLabCraftbotRecipeOrder.RemoveRecipe(text, PartUuid); }
        private static string PatchRecipeManager(string text) { return InsertAfterUnique(text, "\tITEMS.obj_container_smallchest_pipe,", "\n\t-- SCRAPLAB PART: Network Storage Chest default unlock.\n\tITEMS.obj_container_network_storage_chest,"); }
        private static string UnpatchRecipeManager(string text) { return RemoveUnique(text, "\n\t-- SCRAPLAB PART: Network Storage Chest default unlock.\n\tITEMS.obj_container_network_storage_chest,"); }

        private static string PatchIconXml(string text, int x, int y)
        {
            string entry = "            <!-- SCRAPLAB PART: Network Storage Chest icon. -->\n            <Index name=\"" + PartUuid + "\">\n                <Frame point=\"" + x + " " + y + "\"/>\n            </Index>\n";
            return InsertBeforeUnique(text, "        </Group>", entry);
        }
        private static string UnpatchIconXml(string text, int x, int y) { return RemoveUnique(text, "            <!-- SCRAPLAB PART: Network Storage Chest icon. -->\n            <Index name=\"" + PartUuid + "\">\n                <Frame point=\"" + x + " " + y + "\"/>\n            </Index>\n"); }

        private static string LanguageEntry(LocalizedEntry entry)
        {
            return "\t\"" + PartUuid + "\": {\n\t\t\"description\": \"" + JsonEscape(entry.inventoryDescription) + "\",\n\t\t\"title\": \"" + JsonEscape(entry.inventoryTitle) + "\",\n\t\t\"upperCaseTitle\": \"" + JsonEscape(entry.inventoryUpper) + "\"\n\t}";
        }
        private static string PatchLanguage(string text, LocalizedEntry entry) { int end = text.LastIndexOf("\n}", StringComparison.Ordinal); if (end < 0) throw new InvalidDataException("Inventory descriptions ending changed."); return text.Substring(0, end) + ",\n" + LanguageEntry(entry) + text.Substring(end); }
        private static string UnpatchLanguage(string text, LocalizedEntry entry) { return RemoveUnique(text, ",\n" + LanguageEntry(entry)); }

        private static string InsertAfterUnique(string text, string anchor, string addition) { RequireCount(text, anchor, 1); return text.Replace(anchor, anchor + addition); }
        private static string InsertBeforeUnique(string text, string anchor, string addition) { RequireCount(text, anchor, 1); return text.Replace(anchor, addition + anchor); }
        private static string ReplaceUnique(string text, string from, string to) { RequireCount(text, from, 1); return text.Replace(from, to); }
        private static string RemoveUnique(string text, string value) { RequireCount(text, value, 1); return text.Replace(value, ""); }
        private static void RequireCount(string text, string value, int expected) { int count = AdaptivePatchSupport.Count(text, value); if (count != expected) throw new InvalidDataException("A protected Network Storage Chest snippet changed or appears " + count + " times."); }
        private static string JsonEscape(string value) { return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n"); }

        private static Dictionary<string, LocalizedEntry> LoadLocalization()
        {
            string json = Encoding.UTF8.GetString(GetResource(ResourcePrefix + "NetworkStorageChest.localization.json"));
            Dictionary<string, LocalizedEntry> result = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.Deserialize<Dictionary<string, LocalizedEntry>>(json);
            if (result == null || result.Count != 11) throw new InvalidDataException("The embedded Network Storage Chest localization catalog is incomplete.");
            return result;
        }
        private static TextState FindText(ProbeState state, string relative) { foreach (TextState text in state.Texts) if (String.Equals(text.RelativePath, relative, StringComparison.OrdinalIgnoreCase)) return text; throw new InvalidOperationException("A prepared Network Storage Chest target is missing: " + relative); }
        private static byte[] GetResource(string name) { using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) { if (stream == null) throw new InvalidOperationException("The embedded Network Storage Chest asset is missing: " + name); using (MemoryStream output = new MemoryStream()) { stream.CopyTo(output); return output.ToArray(); } } }
        private static bool IsTrustedExistingOutput(string relative, string hash)
        {
            string[] keys = { "AerodynamicWings", "PortableProduction", "BetterCrafting", "RaidDetector", "WirelessVacuumPipe", "TreeSaplings", "BetterPlasmaDrills", "FullSpeedCarrying", "BetterFreezerBeehive", "BetterEngines", "ResourceLocator", "ChemicalFertilizerSplash", "DualFluidCannon", "DeveloperCommands", "RevivalBuffRecovery" };
            foreach (string key in keys) { AdaptivePatchReceiptFile file = AdaptivePatchSupport.FindReceiptFile(AdaptivePatchSupport.LoadReceipt(key), relative); if (file != null && String.Equals(file.OutputHash, hash, StringComparison.OrdinalIgnoreCase)) return true; }
            return false;
        }
        private static SteamBuildInfo ReadBuild(string gamePath, GamePatchResult result) { string executable = Path.Combine(gamePath, "Release", "ScrapMechanic.exe"); if (!File.Exists(executable)) throw new FileNotFoundException("ScrapMechanic.exe was not found.", executable); result.GameVersion = FileVersionInfo.GetVersionInfo(executable).FileVersion; return AdaptivePatchSupport.GetSteamBuild(gamePath, result.GameVersion); }
        private static bool BytesEqual(byte[] left, byte[] right) { if (left == null || right == null || left.Length != right.Length) return false; int difference = 0; for (int index = 0; index < left.Length; index++) difference |= left[index] ^ right[index]; return difference == 0; }
        private static GamePatchResult NewResult(string gamePath, bool installed) { return new GamePatchResult { GamePath = gamePath, Installed = installed, Changes = new List<string>() }; }
        private static GamePatchResult Failure(string error) { return new GamePatchResult { Success = false, Error = error, Changes = new List<string>() }; }
    }
}
