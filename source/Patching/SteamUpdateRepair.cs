using System;
using System.Collections.Generic;
using System.IO;

namespace RaidRescue
{
    // A Steam delta can leave a mixture of native files and still-patched
    // files. Never infer ownership just from a timestamp, marker or build ID.
    // Every survivor must unpatch structurally AND have a recorded checksum.
    internal sealed class SteamUpdateRepair
    {
        internal const string VerifiedBuildId = "27478613";

        private readonly bool eligible;
        private readonly AdaptivePatchReceipt receipt;
        private readonly SteamBuildInfo build;
        private readonly List<AdaptivePatchReceipt> siblings =
            new List<AdaptivePatchReceipt>();
        private bool rejected, sawClean, sawInstalled;

        internal SteamUpdateRepair(string key, SteamBuildInfo current)
        {
            build = current;
            receipt = AdaptivePatchSupport.LoadReceipt(key);
            eligible = build != null && build.Valid && receipt != null &&
                receipt.Files != null && !String.IsNullOrEmpty(receipt.SteamBuildId) &&
                receipt.SteamBuildId != build.BuildId;
            if (!eligible) return;
            foreach (string other in new[] { "FullSpeedCarrying", "BetterPlasmaDrills",
                "RaidDetector", "TreeSaplings", "WirelessVacuumPipe", "NetworkStorageChest", "AerodynamicWings", "PortableProduction", "BetterCrafting" })
            {
                if (other == key) continue;
                AdaptivePatchReceipt peer = AdaptivePatchSupport.LoadReceipt(other);
                if (peer != null && peer.Files != null &&
                    (peer.SteamBuildId == receipt.SteamBuildId || peer.SteamBuildId == build.BuildId))
                    siblings.Add(peer);
            }
        }

        internal void Check(string path, string hash, bool clean, bool installed)
        {
            if (!eligible || rejected) return;
            AdaptivePatchReceiptFile file = AdaptivePatchSupport.FindReceiptFile(receipt, path);
            if (file == null || clean == installed) { rejected = true; return; }
            sawClean |= clean;
            sawInstalled |= installed;
            if (HashEquals(hash, installed ? file.OutputHash : file.SourceHash) ||
                (clean && IsVerifiedNative(path, hash))) return;
            // Shared catalogs/scripts can be the exact output of a later
            // patch, including one applied earlier in this same batch.
            foreach (AdaptivePatchReceipt peer in siblings)
            {
                AdaptivePatchReceiptFile other = AdaptivePatchSupport.FindReceiptFile(peer, path);
                if (other != null && HashEquals(other.OutputHash, hash)) return;
            }
            if (path.EndsWith(".shapeset", StringComparison.OrdinalIgnoreCase) &&
                (StackSizeModifierPatchService.IsTrustedInstalledShape(path, hash, build) ||
                 StackSizeModifierPatchService.IsTrustedInstalledShape(path, hash,
                    new SteamBuildInfo { Valid = true, BuildId = receipt.SteamBuildId }))) return;
            rejected = true;
        }

        internal bool Ready { get { return eligible && !rejected && sawClean && sawInstalled; } }

        internal static GamePatchResult Available(GamePatchResult result, SteamBuildInfo build)
        {
            result.Success = true;
            result.Installed = false;
            result.NeedsUpdate = true;
            AdaptivePatchSupport.FillResult(result, build,
                "REINSTALL REQUIRED - VERIFIED GAME UPDATE", true, true,
                "Steam replaced some files. Reapply this mod to restore its missing registrations before loading an affected save.");
            return result;
        }

        private static bool HashEquals(string a, string b)
        {
            return !String.IsNullOrEmpty(a) && String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsVerifiedNative(string relative, string hash)
        {
            string expected;
            return Native.TryGetValue(relative.Replace('/', '\\'), out expected) && HashEquals(hash, expected);
        }

        // Removing a mod writes today's timestamp on the restored native file.
        // Require the same relative path and byte identity before accepting it.
        internal static bool IsVerifiedRestoration(string path)
        {
            string full = Path.GetFullPath(path);
            foreach (KeyValuePair<string, string> entry in Native)
            {
                if (!full.EndsWith("\\" + entry.Key, StringComparison.OrdinalIgnoreCase)) continue;
                if (HashEquals(entry.Value, AdaptivePatchSupport.Sha256(full))) return true;
                if (entry.Key == @"Survival\Scripts\game\SurvivalGame.lua")
                    return WorldMapLinkPatchService.MatchesNativeWithLoader(full, entry.Value);
                if (full.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ||
                    full.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                    entry.Key == @"Survival\Gui\IconMapSurvival.xml")
                    return IsVerifiedSharedPartText(entry.Key, AdaptivePatchSupport.ReadLua(full));
                return false;
            }
            return false;
        }

        // A removal can produce an exact combination of remaining ScrapLab
        // changes that was never a complete file in any earlier receipt.
        // Undo only the known fragments in memory and verify every other
        // byte. Never update sibling uninstall baselines to the mixed file.
        internal static bool IsVerifiedSharedPartText(string relative, LuaTextDocument document)
        {
            if (document.MixedNewlines || !Native.ContainsKey(relative)) return false;
            string language = relative.EndsWith(@"\inventoryDescriptions.json",
                StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(Path.GetDirectoryName(relative)) : null;
            string text = document.NormalizedText;
            try
            {
                text = PortableProductionPatchService.RemoveSharedContribution(relative, text);
                if (relative == @"Survival\Scripts\game\tools\CarryTool.lua")
                {
                    if (BetterPlasmaDrillsPatchService.HasIntactCarryPatch(text))
                        text = BetterPlasmaDrillsPatchService.UnpatchCarryText(text);
                    if (CarrySprintPatchService.HasIntactCarryPatch(text))
                        text = CarrySprintPatchService.UnpatchCarryText(text);
                }
                text = AerodynamicWingsPatchService.RemoveSharedContribution(relative, text, language);
                text = BetterCraftingPatchService.RemoveSharedContribution(relative, text);
                text = WirelessVacuumPipePatchService.RemoveSharedContribution(relative, text, language);
                text = NetworkStorageChestPatchService.RemoveSharedContribution(relative, text, language);
                text = TreeSaplingsPatchService.RemoveSharedContribution(relative, text, language);
                text = RaidDetectorPatchService.RemoveSharedContribution(relative, text, language);
                // A drill receipt may itself contain the other additions.
                // Undo the exact drill block last to recover the Steam file.
                if (text.Contains(BetterPlasmaDrillsPatchService.Level4Uuid))
                {
                    if (language != null)
                        text = BetterPlasmaDrillsPatchService.UnpatchLanguageText(text);
                    else if (relative == @"Survival\Scripts\game\survival_items.lua")
                        text = BetterPlasmaDrillsPatchService.UnpatchItemsText(text);
                    else if (relative == @"Survival\Gui\IconMapSurvival.xml" &&
                        BetterPlasmaDrillsPatchService.HasIntactIconsPatch(text))
                        text = BetterPlasmaDrillsPatchService.UnpatchIconsText(text);
                }
            }
            catch (InvalidDataException) { return false; }
            if (text == document.NormalizedText) return false;
            return IsVerifiedNative(relative, AdaptivePatchSupport.Sha256(document.Render(text)));
        }

        // SHA-256 of unmodified targets checked against the Steam depots for
        // build 27478613 (1.1.0.917). Path and whole-file bytes must match.
        private static readonly Dictionary<string, string> Native =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { @"ChallengeData\Objects\Database\ShapeSets\override.shapeset", "323BE794386E35A47C0FDA08E95BFF4599D0939A4E85694CE0BB1809F517B920" },
            { @"Data\Objects\Database\ShapeSets\blocks.shapeset", "EDDF585A4EAAF3C9906BDB665F0C3F7F03FE88924235C240EFD1BC3D0C5A4A13" },
            { @"Data\Objects\Database\ShapeSets\characterobject.shapeset", "2B374DEF69DDB13226C7951A6E65CDA7A619D54037C23077D3AE8A408EDDC693" },
            { @"Data\Objects\Database\ShapeSets\containers.shapeset", "BE148E33437C11DAD995A5AA62E510DA7DD38708C8B62605487F8CA63C43FFD1" },
            { @"Data\Objects\Database\ShapeSets\decor.shapeset", "81F1FE6C615C7765C025E7498A48A826D9BFF8098081BFFD04317A9CD0DAFE21" },
            { @"Data\Objects\Database\ShapeSets\fittings.shapeset", "8AA5EB8614896ED3EC385A5A068D00C9769B63E2EAABABE2AEF75307EC86AA16" },
            { @"Data\Objects\Database\ShapeSets\industrial.shapeset", "23D2BD6C047CA2DC0F404670936564507D255B351F72516651B0110BE78401F2" },
            { @"Data\Objects\Database\ShapeSets\interactive.shapeset", "ED4CCF1FF8AF3EE092373E7385B43F761FF29167F453F35375B8C0CC762218DE" },
            { @"Data\Objects\Database\ShapeSets\lights.shapeset", "DD411C8C8BFB709BE1F935942BEE2EBBFB2A819A8D82B5095DF86D887AF3C58B" },
            { @"Data\Objects\Database\ShapeSets\plants.shapeset", "F295C50B66680188FEE2052493017C0110ECB13402AB7B0B3B2E72A7F61D18CF" },
            { @"Data\Objects\Database\ShapeSets\vehicle.shapeset", "0342C8235CB5D816024CDECA3E6EDD3031C4F22290B86E8E7BDB3CD0D67299FA" },
            { @"Survival\CraftingRecipes\craftbot\craftbot_core.json", "4D97B5B8337F83F14628BBDB07920C05372294409A3A4C6A5BF2A4437F47F445" },
            { @"Survival\CraftingRecipes\hideout.json", "727AC87263E6CD1D8639EC0C2500A7A92BF2BFC4B37473716BF7DD88A9B4697F" },
            { BetterCraftingPatchService.Rewards, "5F21FAB19DCDBDFC597746E98FF02C97BB79BEB6808552EDA1F17450FF7A3017" },
            { @"Survival\Gui\IconMapSurvival.png", "4288CAA081C8674E8D69640C717802C3883E1AA53181C6A9ABA86BBCFE7D9146" },
            { @"Survival\Gui\IconMapSurvival.xml", "5DA34EF427C912BDF64BD1993834A78DBD86F11DFF16FD63B61F3FA9C1ECDDDB" },
            { @"Survival\Gui\Language\Brazilian\inventoryDescriptions.json", "3C6EAC82C2B49E9215196883FCB8B74AD749CBE82EFEA151D01D734A98592440" },
            { @"Survival\Gui\Language\Chinese\inventoryDescriptions.json", "03C675DF2720E7148E94140226A62BA3F7F96AA266851D5DA3B793CBC90D636D" },
            { @"Survival\Gui\Language\English\inventoryDescriptions.json", "BA935E110D8B0A5FC4AEFAAB0E76A7AA4A26ACEE6B6AD093F0F7E801B05AF3EE" },
            { @"Survival\Gui\Language\French\inventoryDescriptions.json", "4A56BC8A64C378DED64A40EEDC05FDA35DC9EB3F837E1F6850EEA05E0EEC2F4F" },
            { @"Survival\Gui\Language\German\inventoryDescriptions.json", "7D48F80C66A21F555003EB287D2E3E35031F05528305825498906D783DB286F8" },
            { @"Survival\Gui\Language\Italian\inventoryDescriptions.json", "C8DE862CFB7F8A2B6833B0BAA92195C4D4A09B1BB16D959B0344DDB6D19D836B" },
            { @"Survival\Gui\Language\Japanese\inventoryDescriptions.json", "98D81E337E4EC87B2BE2D5B5DE0209BEDFC54096AC153FB0F1BBE23D85E1B7C0" },
            { @"Survival\Gui\Language\Korean\inventoryDescriptions.json", "579693B35D7D9F95A997944667CDE15ECAB9C4740C55375ED3087FCA5C719BDD" },
            { @"Survival\Gui\Language\Polish\inventoryDescriptions.json", "B45802E61196CECEAB7BC51A0075F3051ED069EB4D1571010A8999CB79C544E9" },
            { @"Survival\Gui\Language\Russian\inventoryDescriptions.json", "8DC2C7D60D2E7756D18123588596F7108F1C657FFF99C9924B089DA8EA3BE855" },
            { @"Survival\Gui\Language\Spanish\inventoryDescriptions.json", "ECA2E0850CC3DC56AE811B2EB4043B0C657D407D9E8F813F9CBC7E3BF7EB6704" },
            { @"Survival\Harvestables\Database\harvestablesets.json", "1B229630C5ED4563C8573F53118B00B178356818AB44C3B47BB083EE46A72F4A" },
            { @"Survival\Objects\Database\ShapeSets\artifact_creative.shapeset", "95812B0A7C2572144CA6A3ED15635453F4E7AEFB3A465887864AD39F20EA772F" },
            { @"Survival\Objects\Database\ShapeSets\beacon.shapeset", "B1A9A4EDD981E8DEC7522B5B7A5A7520491525E266607C11EB2127AEF02BFE3D" },
            { @"Survival\Objects\Database\ShapeSets\blocks.shapeset", "E410427ADC1DBF91E5519390C9B9C43D804F8E48BC40CD6ED5EF9D0E167C8796" },
            { @"Survival\Objects\Database\ShapeSets\blocks_blueprint.shapeset", "B61BD17624ED4C2BD7DB6B8DF9B216B954CD22CB702DD896EBBDBA4714432E08" },
            { @"Survival\Objects\Database\ShapeSets\blocks_survivalobject.shapeset", "FCE997EF37AC12AF61747FA811A9501E2D3E420F47613671F6C0056B46BB85CC" },
            { @"Survival\Objects\Database\ShapeSets\building.shapeset", "C3ED2CEF2A33CE703F94ED8E149B7B141AFE6E6B6BC99E33B581D752C58799FC" },
            { @"Survival\Objects\Database\ShapeSets\castedpart.shapeset", "47D6047B2D3278C49ED3593089818C7AD851D87E946C1B61612199DA275C9361" },
            { @"Survival\Objects\Database\ShapeSets\characterobject.shapeset", "6A2228DEA8575EA236DB3C0D7777707B3869F728ABAA2763C433DF625F6A331E" },
            { @"Survival\Objects\Database\ShapeSets\component.shapeset", "3496D74F87E57BE10702CCF261AA604F5F394ECFF91FF6796AA24229BE520AFC" },
            { @"Survival\Objects\Database\ShapeSets\construction.shapeset", "950DABF35E76C66D8BCB4928B959EAC76625125A145FEC59C2B4F8ADEC40BF08" },
            { @"Survival\Objects\Database\ShapeSets\consumable.shapeset", "EC40772D3C29A3A07D9DB08C83E1D3F3D14694613F0E9075EC683B758C1D4C8D" },
            { @"Survival\Objects\Database\ShapeSets\consumable_creative.shapeset", "0C0C3BCBDAB0A588097F6C37B0B6E4D463DE5CAC11A59334D3F35E24C22AFE35" },
            { @"Survival\Objects\Database\ShapeSets\consumable_shared.shapeset", "74F3F8ADC8D4AB90904D130F7FD2805D4659AD09C028B56F914DEDD907D2CECE" },
            { @"Survival\Objects\Database\ShapeSets\containers.shapeset", "8A9912FC368BF60F7364C4435F19F9273F07FE64B4C4BDCAC5F87355AE2816EA" },
            { @"Survival\Objects\Database\ShapeSets\cookbot.shapeset", "309E3906FCD7D93171D5039FDDA1D2AA34FA777155F80188063538B86B5F5C47" },
            { @"Survival\Objects\Database\ShapeSets\decor.shapeset", "40DB3449AD28EB8FFDD25B42CB7E968F114CB721D663B1342A8DD0118C0B5DFC" },
            { @"Survival\Objects\Database\ShapeSets\dekotora.shapeset", "871722AEF379624FCDA570D6F77B7C16C04F538F5F42D90D6935A7B99DEE49E1" },
            { @"Survival\Objects\Database\ShapeSets\fittings.shapeset", "F0C5088B77BF5FB44EB8AF5367E576CEA7714A37A72DFC9296F18BC8105FBF7F" },
            { @"Survival\Objects\Database\ShapeSets\harvests.shapeset", "8DD8A14C8A41758910B35C4441FF13A51A7F9BAB4466E1B649E63719292E1EB0" },
            { @"Survival\Objects\Database\ShapeSets\industrial.shapeset", "1FC1FB5FB11C89361AD956FAD4822AAE176B6CA4742FF1EC30A4D538A6FCDB7D" },
            { @"Survival\Objects\Database\ShapeSets\interactive_containers.shapeset", "8AF87A5695325685887ECCA0E0D66777EE3AAD516F88C517D7902BC5C54FDA76" },
            { @"Survival\Objects\Database\ShapeSets\interactive_containers_shared.shapeset", "5AA0E2480246DA382B5B04A516C9614343308E6294459947F66C24EFD3278720" },
            { @"Survival\Objects\Database\ShapeSets\interactive_creative.shapeset", "E0A8032C082EB6DE6AA4B6ECCBB7361BA9D184C90EF5768253C4044F5ADCAD7A" },
            { @"Survival\Objects\Database\ShapeSets\interactive_scrap.shapeset", "953E4CD0AA707B620B04190829DCBF0D25571D75094EAEB92951FA91174F63A0" },
            { @"Survival\Objects\Database\ShapeSets\interactive_scrap_creative.shapeset", "953E4CD0AA707B620B04190829DCBF0D25571D75094EAEB92951FA91174F63A0" },
            { @"Survival\Objects\Database\ShapeSets\interactive_shared.shapeset", "9A999395BE976BE3DF0B97EF3BFC0663093ED27D929D7B2A3E3055B925525902" },
            { @"Survival\Objects\Database\ShapeSets\interactive_upgradeable.shapeset", "2B894543C4EC1F421C41B113B998469E9F7993A7C97F2A002C1A4ED0D227404F" },
            { @"Survival\Objects\Database\ShapeSets\jewel.shapeset", "9E12700AB1219DAB0D55B037E391E4314DDD1A35A9316CBCC99929D33709DCF0" },
            { @"Survival\Objects\Database\ShapeSets\jewel_creative.shapeset", "D675017C759451A632C165E719CE445E5449F75CF60855E242E8572185C620A1" },
            { @"Survival\Objects\Database\ShapeSets\lights.shapeset", "6824D7FB9578881636E2CF3DF51FC926730F707A3F827416493011AB258EC26A" },
            { @"Survival\Objects\Database\ShapeSets\manmade.shapeset", "AAB599B11A2C399F74B320E85F04920A33A965575C8842EA0786FB99A3961373" },
            { @"Survival\Objects\Database\ShapeSets\moltenorb.shapeset", "3F75ED320F67D99DC9A410E86D4984DA929877095BDF1746BF8515BF01915378" },
            { @"Survival\Objects\Database\ShapeSets\outfitpackage.shapeset", "A63EDA7489BDF51516917A19A46E7B4032E5191D8996F65B98BD5CEB1B28F45A" },
            { @"Survival\Objects\Database\ShapeSets\packingcrates.shapeset", "BACC84DAF795A4F9CD03EB856037DA944E2ABA430F3954CA7E48A7D8F32CB51A" },
            { @"Survival\Objects\Database\ShapeSets\plantables.shapeset", "678AAB80DB9408303E93BBB4731303B8EA0E8B0435540CC9725900960B97C634" },
            { @"Survival\Objects\Database\ShapeSets\plantables_creative.shapeset", "AC47EBA256B40D785EA0BCCBDBDE208121BAF5A86363E2E812DEE3455CCC6D54" },
            { @"Survival\Objects\Database\ShapeSets\powertools.shapeset", "BC03D84C625D2573C1A2371AB2EF5FEA7D6D91B93514E624A768C1A7972CE4D0" },
            { @"Survival\Objects\Database\ShapeSets\quest_items.shapeset", "D533CFB7A97AEC4ADF48567FEDA44C2A0F371587A44ECF087079F5F528AF9ED9" },
            { @"Survival\Objects\Database\ShapeSets\resource.shapeset", "0D1F18D27C7A43B2CF550B52F526FA1658F28873E76F39915F60795EFC6FE663" },
            { @"Survival\Objects\Database\ShapeSets\resource_creative.shapeset", "7860993C06BD1BE5A965BE3FD82F9051AA552B1B53DEE3362FA26B7F5B7B14BF" },
            { @"Survival\Objects\Database\ShapeSets\rewards.shapeset", "8D7B49469876EB1CFC4649E367C389049429EE5B1D63E7FDF49260331CB49230" },
            { @"Survival\Objects\Database\ShapeSets\shootingrange.shapeset", "097E5A8E50746E94572B29BB9A85747EE7085F898A613E1A38758B36ADF86157" },
            { @"Survival\Objects\Database\ShapeSets\spaceship.shapeset", "42CDFE82D1AA8953A7674BB988A2F7735ED4132EDE607679E729221E57FBD5BC" },
            { @"Survival\Objects\Database\ShapeSets\spaceship_survivalobject.shapeset", "C10FCD93D43BCD33580B4632DB8654AA7F7D659403176203C0491269F0128056" },
            { @"Survival\Objects\Database\ShapeSets\structure.shapeset", "111727563F84F99F105032997F3B29209B7CC6729B014CD0F751160F06BCC16F" },
            { @"Survival\Objects\Database\ShapeSets\survivalobject.shapeset", "1E7B8FD9723862197F52A6D0F98487F3270E9F69D86A8DD04BA55D4AEF333261" },
            { @"Survival\Objects\Database\ShapeSets\vacumpipe.shapeset", "139DFFE47D4DC655C39C73CBAEC381AE2F33FD09066E11476830B1920E8E122F" },
            { @"Survival\Objects\Database\ShapeSets\vehicle.shapeset", "C86A1E9F8C5DC4D9B441A29D0DE0336D258F8041FC71F9A3B5D8DE9666072BA6" },
            { @"Survival\Objects\Database\ShapeSets\warehouse.shapeset", "5AFB5697998EDA466B4B15C33F54CC1356BD10A8E2BDA885CBFC0864C77850C8" },
            { @"Survival\Objects\Database\ShapeSets\wedges.shapeset", "225A7361501D46753550B46BDB36B2C53887C8C9AD1F18BF21F0727BDFA51E9E" },
            { @"Survival\Objects\Database\ShapeSets\wedges_survivalobject.shapeset", "3FC20D620A2EBC140CC0F64E998EC04EADBEA64D290534BE0DD54C9973323587" },
            { @"Survival\Objects\Database\rotationsets.json", "37F3EFEC0D30660231EEB2CE4E67AAC4B68C35753E114524F864E21A4145820E" },
            { @"Survival\Objects\Database\shapesets.json", "FF30F988FCDF775604AA54E1AF3E97CBCC4AE45F7EDCAB7B528694933D7E2511" },
            { @"Survival\ScriptableObjects\scriptableObjectSets\sob_managers.sobset", "2CFF5DF5D86ACD101914E0C3D3B1A2A25EB715A37A33AE5AE5F90E72B84C2B04" },
            { @"Survival\Scripts\game\harvestable\TreeTrunk.lua", "1B8F388A568C30E77A5C5C16D3309CC8085CEC94AA3CE01D0C83305A772A6ED8" },
            { @"Survival\Scripts\game\interactables\Crafter.lua", "66C658BE391631177FAC33728271697139F77E5DE1B7E85C2BFD01B7D2296102" },
            { @"Survival\Scripts\game\interactables\ElectricEngine.lua", "C307B6D0B3C4842E304842017D1B1F8C813CDEBA5832D61AE7982F6076B89BE2" },
            { @"Survival\Scripts\game\interactables\FlatVacuum.lua", "70E674AE4DB6247C23327DFB826DA87BFC72DD87378A09160D338D1CE2638F2D" },
            { @"Survival\Scripts\game\interactables\Freezer.lua", "14D96208EAD93AB241D42F5EE8D952926093ADD44CA98556793960A496DAEE74" },
            { @"Survival\Scripts\game\interactables\GarageChest.lua", "D868B7C9D06D776DBF4A037F067C232EE951317C1761D40FD873EC42B4D5C722" },
            { @"Survival\Scripts\game\interactables\GasEngine.lua", "7DE4711F3107F22A82C0F30D42E15C44F20CD9C70CA8E48D48D33428BC9FB5B3" },
            { @"Survival\Scripts\game\interactables\HideoutTrader.lua", "B3A1A1B1B3E0759582EB518453DFC8388388C1B4D3DFEF13FB544B3EB42CC311" },
            { @"Survival\Scripts\game\interactables\InteractableBeehive.lua", "BDDD2B8C375140455B3946118C2E2862A3C9ADC74A006C3BFDC2AE8A71F223C0" },
            { @"Survival\Scripts\game\interactables\OreCrusher.lua", "D57CB831090861193211D0D95C00B3760961B1A21ECCB5C148C6B62A2BA4AA6C" },
            { @"Survival\Scripts\game\interactables\PlasmaDrill.lua", "607DE2D8C4609D06174D6AD8B37CB08BC43394158AE673089FD9FE95D40D3BD8" },
            { @"Survival\Scripts\game\interactables\Prospector.lua", "2D79BEB1EC784D72EEDEF99CF05AF93823B4F96250683DEFAA629D5812CD8BE9" },
            { @"Survival\Scripts\game\interactables\Refinery.lua", "18249E2E361017F23E066FAEF76C01336B145407F38DE23B90EB8E07C4EB7A30" },
            { @"Survival\Scripts\game\interactables\Vacuum.lua", "A36B98BC329115B7E64F156DEE5B77DB777FA1B71895E4E543B4475B322F5950" },
            { @"Survival\Scripts\game\managers\RecipeManager.lua", "4290B7B0FF9370B5C6E4D3E98DD3AC62B3934A80DAB36A6EA7EE18D2C62400B5" },
            { @"Survival\Scripts\game\survival_collections.lua", "E3128D58619EFABB9E0A1927E249A5300E42BCB5C9ACEC01FB4A67AB6112F1C0" },
            { @"Survival\Scripts\game\survival_harvestable.lua", "8CA93F638341CC49C3B853BB0BDBFD77A004D98BDA88A5772E2EEC5B543F1295" },
            { @"Survival\Scripts\game\survival_items.lua", "A1DAEBD5E0935930226D5A17CAF6DDB43A402683A2BFB4840F3DD4797B8FE367" },
            { @"Survival\Scripts\game\tools\CarryTool.lua", "04AF344B9377C17E92D8A4B8248591CAF826C3BB9D39ADBB48B6D977A8AF7F22" },
            { @"Survival\Scripts\game\tools\SurvivalLift.lua", "1DFD50CF6B82238793F5BBFD01A00ABD891BC7342D66CA941ED15E68926B767E" },
            { @"Survival\Scripts\game\util\pipes.lua", "9E494D72BE3CDB8E666F4B1B2AFD34C2105CA2E653468251ABE8D302180F8146" },
            { @"Survival\Scripts\util.lua", "BC8BCA780A3C3D975EDF2FD7A61BB65FB8E44590CD89FE987E62CF2B394BD939" },
            { @"Survival\Tools\toolsets.json", "681162D0E66527ADC866545A531B069F5DF631B7DD73360D48A8D87736AD4BA4" },
            { @"Survival\Scripts\game\SurvivalGame.lua", "FB64E113DF6A33BC38CF627D8D9F4A2EB3AF24C77580B913877029DFA85CC0F5" },
            { @"Survival\Scripts\game\SurvivalPlayer.lua", "D1370F9DDA036CE0AE346D03E4C06CBB2C75BFED4451AD8C2E28600BF8F2B95A" },
            { @"Survival\Scripts\game\harvestable\GrowingHarvestable.lua", "027039716BE0CE39F438FF793731674A5C5799DF66F2DF3147A0DA87F3A4052A" },
            { @"Survival\Scripts\game\harvestable\HarvestableSoil.lua", "A1512401A15CE54379E22731E15057D22E6AE08785FC8C476BDC29C7ECB3C98A" },
            { @"Survival\Scripts\game\interactables\Growbed.lua", "9C46A2CCF7748D8F461BD26D31DE83E8903631089B68309BD0B2E2460CEC61C9" },
            { @"Survival\Scripts\game\interactables\MountedWaterGun.lua", "71B3D021B9AF1B7A48440E36718326BE5488FFB9FBB945EE1F9DA8027C4A48A5" },
            { @"Survival\Scripts\game\worlds\BaseWorld.lua", "3C003392D623E8BD0A05B09977D10838BAF798B4F5C4D83D86C97782CB99A2A5" },
            { @"Survival\Tools\ToolSets\tools.json", "7ED6C6B0D604AAB91CB73D77FC237AAAF32C481892832A9DF8A0FD586D706A3B" },
            { @"Survival\Objects\Database\ShapeSets\craftbot.shapeset", "14F735A815A0AD07BD65B8D8E0FE3E0660B133C3A9388E3295074E09E8D845A9" },
            { @"Survival\Objects\Database\ShapeSets\craftbot_creative.shapeset", "5322DF4E32071D59319C146ECE86DA1C7B242A860C583BFE757875115CE45918" },
            { @"Survival\Objects\Database\ShapeSets\interactive.shapeset", "BAEEAB292E3F08CD57BC04847BCBC84EBEDF4F4DD827ACFFBD2D6BF8E9D45F45" },
            { @"Survival\Objects\Database\ShapeSets\mounted_guns.shapeset", "0FE0E885235BE26A9C1F6AE4E2E415699D57ED9A16CAEE77B2BAD5FAF8DC9001" },
            { @"Survival\Objects\Database\ShapeSets\shoprewards.shapeset", "087FD64F1D1B34F70CAB625461C6124AAC89071C4922287636740837544C37E0" },
        };
    }
}

