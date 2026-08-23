using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace RaidRescue
{
    internal static class CustomStackSizesPatchService
    {
        private const string ModKey = "CustomStackSizes";
        private const string DisplayName = "Custom Stack Sizes";
        private const string DefinitionVersion = "4";
        private const string LegacyDefinitionVersion = "1";
        private const string LegacyDefinitionVersion2 = "2";
        private const string LegacyDefinitionVersion3 = "3";
        private const string VerifiedSteamBuildId = "24529696";
        private const string VerifiedGameVersion = "1.0.5.876";
        private const int MaximumStackSize = 65535;
        private const int DefaultBlockStackSize = 500;
        private const int DefaultPartStackSize = 5;
        private static readonly string[] RegistryRelativePaths =
        {
            Path.Combine(
                "Survival", "Objects", "Database", "shapesets.json"),
            Path.Combine(
                "Data", "Objects", "Database", "shapesets.json"),
            Path.Combine(
                "ChallengeData", "Objects", "Database", "shapesets.json")
        };

        private static readonly Dictionary<string, string>
            KnownCleanShapeSetHashes =
            new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                { "ChallengeData\\Objects\\Database\\ShapeSets\\blocks.shapeset", "30496E576ED3132AB0BE3B8BD43D226529761D924061735D94FB674E86A61E4D" },
                { "ChallengeData\\Objects\\Database\\ShapeSets\\challenge.shapeset", "D0262373ACBB331D3786541A6F90DAE7AE550C238018858DE54361C2D2BAAC15" },
                { "ChallengeData\\Objects\\Database\\ShapeSets\\interactive.shapeset", "2F083FEF428DA2261722D1BC31A9D610C9B76C8C00F61C1EDF4623EF182BBE2F" },
                { "ChallengeData\\Objects\\Database\\ShapeSets\\override.shapeset", "323BE794386E35A47C0FDA08E95BFF4599D0939A4E85694CE0BB1809F517B920" },
                { "ChallengeData\\Objects\\Database\\ShapeSets\\wedges.shapeset", "B013B311BD2A8FE1113C7F37BBBFCF714671872189DBCB01D491FDD31BD3A792" },
                { "Data\\Objects\\Database\\ShapeSets\\blocks.shapeset", "F78BAC8A0B9529F6F6606A26BD744832E5F97E1506B87E8150EC645C0249366B" },
                { "Data\\Objects\\Database\\ShapeSets\\characterobject.shapeset", "AF0A4812181AF5D70CBBECB270B0174D42795ACE1F7919EE6364029C6A9E18D8" },
                { "Data\\Objects\\Database\\ShapeSets\\containers.shapeset", "BE148E33437C11DAD995A5AA62E510DA7DD38708C8B62605487F8CA63C43FFD1" },
                { "Data\\Objects\\Database\\ShapeSets\\debug.shapeset", "5DC1FC2E33E5E408D6A7113542A03542D7651817FB64BC684D742FFAB79A7C26" },
                { "Data\\Objects\\Database\\ShapeSets\\decor.shapeset", "2C01C2FC3BAFF91F85945AD8B5502D6568D14D21F392A5C1D9AA40EDD7474D83" },
                { "Data\\Objects\\Database\\ShapeSets\\fittings.shapeset", "648ED9C9782C43A52DD4DC6F2308D782B4F91CFB01C01BABDED749643DAAA1EF" },
                { "Data\\Objects\\Database\\ShapeSets\\industrial.shapeset", "8B31F62B68FE0885661ECACD782436CBDFE7161E2BEB30FB52F34F7421566FB4" },
                { "Data\\Objects\\Database\\ShapeSets\\interactive.shapeset", "BFC3803608B82E4D96129C2E6459302F2BF3B4E824BDE4588045B14A56713759" },
                { "Data\\Objects\\Database\\ShapeSets\\lights.shapeset", "6963953D8B8A94E812E2CB3A7959B7319631CFF9D0041EA7C441607F92BAF360" },
                { "Data\\Objects\\Database\\ShapeSets\\plants.shapeset", "F295C50B66680188FEE2052493017C0110ECB13402AB7B0B3B2E72A7F61D18CF" },
                { "Data\\Objects\\Database\\ShapeSets\\vehicle.shapeset", "0342C8235CB5D816024CDECA3E6EDD3031C4F22290B86E8E7BDB3CD0D67299FA" },
                { "Survival\\Objects\\Database\\ShapeSets\\artifact_creative.shapeset", "95812B0A7C2572144CA6A3ED15635453F4E7AEFB3A465887864AD39F20EA772F" },
                { "Survival\\Objects\\Database\\ShapeSets\\artifact.shapeset", "803A15E70B32366AF03C583186A788CF503F12B7BA06DF7C1254836748F85CE1" },
                { "Survival\\Objects\\Database\\ShapeSets\\beacon.shapeset", "B1A9A4EDD981E8DEC7522B5B7A5A7520491525E266607C11EB2127AEF02BFE3D" },
                { "Survival\\Objects\\Database\\ShapeSets\\blocks_blueprint.shapeset", "B61BD17624ED4C2BD7DB6B8DF9B216B954CD22CB702DD896EBBDBA4714432E08" },
                { "Survival\\Objects\\Database\\ShapeSets\\blocks_survivalobject.shapeset", "FCE997EF37AC12AF61747FA811A9501E2D3E420F47613671F6C0056B46BB85CC" },
                { "Survival\\Objects\\Database\\ShapeSets\\blocks.shapeset", "2972FDBBAD0501EBB11FE1EF254C636F11CDD159BA0273061ECF916C25F0E9B2" },
                { "Survival\\Objects\\Database\\ShapeSets\\bucket.shapeset", "17A1A790761B13F9AB0554E82D1ED0DC30C84F3F98E4E98A937E37430E006E07" },
                { "Survival\\Objects\\Database\\ShapeSets\\builderguide.shapeset", "77CA9E662D9F5CCB22DF1CDE0A33E385C08D9EFA82CBA157069E2FE927DE75E8" },
                { "Survival\\Objects\\Database\\ShapeSets\\building.shapeset", "7CA71C2FF9D88FF4C540ED6312F1B560089E598F61C16D37BAE86E18D9A5C45E" },
                { "Survival\\Objects\\Database\\ShapeSets\\castedpart.shapeset", "47D6047B2D3278C49ED3593089818C7AD851D87E946C1B61612199DA275C9361" },
                { "Survival\\Objects\\Database\\ShapeSets\\challenge.shapeset", "EB33812752CFB373B0E91142615E72EE2D683C89707045FB467E2BDD844C3E89" },
                { "Survival\\Objects\\Database\\ShapeSets\\char_npc_scoutfarmer_stuff.shapeset", "0894212DB2123F74318AAE54CF00123A3D9725E3F419A8C391E515BC45C07526" },
                { "Survival\\Objects\\Database\\ShapeSets\\character_shape.shapeset", "A89F75287815BC2659D5E9D6ED747A15A3F634C7D594E128D21CD6916EC80D9B" },
                { "Survival\\Objects\\Database\\ShapeSets\\characterobject.shapeset", "6A2228DEA8575EA236DB3C0D7777707B3869F728ABAA2763C433DF625F6A331E" },
                { "Survival\\Objects\\Database\\ShapeSets\\component.shapeset", "AEB44417BFEC47967D2476C12E5C5B6E1505615B7C4F1473DC32670017FCB578" },
                { "Survival\\Objects\\Database\\ShapeSets\\construction.shapeset", "3CB4EDF3C8BD371D9681B812B9363208B78A8B579AFBF7C01D04B982442737AC" },
                { "Survival\\Objects\\Database\\ShapeSets\\consumable_challenge.shapeset", "0F5052FC78521A94296FB54AC88F50A92227E7B1721ADC21AC9D0E3C41E8BE63" },
                { "Survival\\Objects\\Database\\ShapeSets\\consumable_creative.shapeset", "0C0C3BCBDAB0A588097F6C37B0B6E4D463DE5CAC11A59334D3F35E24C22AFE35" },
                { "Survival\\Objects\\Database\\ShapeSets\\consumable_shared.shapeset", "74F3F8ADC8D4AB90904D130F7FD2805D4659AD09C028B56F914DEDD907D2CECE" },
                { "Survival\\Objects\\Database\\ShapeSets\\consumable.shapeset", "EC40772D3C29A3A07D9DB08C83E1D3F3D14694613F0E9075EC683B758C1D4C8D" },
                { "Survival\\Objects\\Database\\ShapeSets\\containers.shapeset", "6AC5D0FE42E3FC61E4427FC58D8385F322F94DED540C2E0C1F850E825CF73943" },
                { "Survival\\Objects\\Database\\ShapeSets\\cookbot.shapeset", "309E3906FCD7D93171D5039FDDA1D2AA34FA777155F80188063538B86B5F5C47" },
                { "Survival\\Objects\\Database\\ShapeSets\\craftbot_creative.shapeset", "AC7434312D3201CE900592424CD2FDE0FB3E832437F5782A6D2DE023BE899898" },
                { "Survival\\Objects\\Database\\ShapeSets\\craftbot.shapeset", "BB052CDE7AC1EDE3AA80833D3C7ECDB87745826A68DFE13E3C76E7F00FD7D14C" },
                { "Survival\\Objects\\Database\\ShapeSets\\decor.shapeset", "905FD7D5CCF77BAB9D643AFEC82401DC5E006994F002A378ED709EA983DAFE39" },
                { "Survival\\Objects\\Database\\ShapeSets\\dekotora.shapeset", "871722AEF379624FCDA570D6F77B7C16C04F538F5F42D90D6935A7B99DEE49E1" },
                { "Survival\\Objects\\Database\\ShapeSets\\destructable_tape.shapeset", "2CD4279B38434E199BD2D06D9D0857D44AA2D9DA65A7C9FD4B291F94E54B7B3D" },
                { "Survival\\Objects\\Database\\ShapeSets\\effect_proxies.shapeset", "BB99E5B6734C267213FF8C3537B1188EE27C1CAAE32E5E99E627DABE0B826D72" },
                { "Survival\\Objects\\Database\\ShapeSets\\fittings.shapeset", "62B45DFD445EE0E46160895184104001DC3513B7B5E0C841AB93597065ACA215" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests_crystal.shapeset", "C26EE676EB923153EEC9AA0862726B5FC7C8DB2AACFA798EF159C28F29651559" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests_nonepart.shapeset", "8E87CC241475D841BEA83F28EAF8CB9F7F87A7FE041CB303819D9016B1B98784" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests_shared.shapeset", "52E39A44B621991D393154CC630518AEDF68EC4E264D456807C644545572C9F1" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests_stones.shapeset", "03C563379AA56BAAF5C340666A0E8E6DA807D9E97B1FC56D2F078B7BBB02B021" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests_trees.shapeset", "9740EA661FDE1FA0DC5ACBC14CF11B67E1D126472FFF0E04473C83EAABCF45F9" },
                { "Survival\\Objects\\Database\\ShapeSets\\harvests.shapeset", "8DD8A14C8A41758910B35C4441FF13A51A7F9BAB4466E1B649E63719292E1EB0" },
                { "Survival\\Objects\\Database\\ShapeSets\\industrial.shapeset", "B539AC128C6CC98D90A2A7CFDFB83212F91A270E3AA3F08CB5353962E5E232E0" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_challenge.shapeset", "2FF26005A9BE4977BC93038E961DAFA26980B171EA182B69A623996941A9BCCF" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_containers_shared.shapeset", "5AA0E2480246DA382B5B04A516C9614343308E6294459947F66C24EFD3278720" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_containers.shapeset", "8AF87A5695325685887ECCA0E0D66777EE3AAD516F88C517D7902BC5C54FDA76" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_creative.shapeset", "E0A8032C082EB6DE6AA4B6ECCBB7361BA9D184C90EF5768253C4044F5ADCAD7A" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_scrap_challenge.shapeset", "8F0B3C4FE9445E80E07EB5DB84B6D6463543110F1628C18649B4F4E88F3A9967" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_scrap_creative.shapeset", "8F0B3C4FE9445E80E07EB5DB84B6D6463543110F1628C18649B4F4E88F3A9967" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_scrap.shapeset", "8F0B3C4FE9445E80E07EB5DB84B6D6463543110F1628C18649B4F4E88F3A9967" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_shared.shapeset", "E400F6532850C095FAFFF66B493BFF1C0DD9AF9783D731A29575108351BE8CB9" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive_upgradeable.shapeset", "915BF6EFFE7044F0D73B4B6ED8F94373C4EC8986EE90EB963CDCDDCDAA4DC203" },
                { "Survival\\Objects\\Database\\ShapeSets\\interactive.shapeset", "58EC5DBB4A46A6A79AC568DA7B2FBBFC210B524D3C76A91CC3961D597A713ED0" },
                { "Survival\\Objects\\Database\\ShapeSets\\jewel_creative.shapeset", "D675017C759451A632C165E719CE445E5449F75CF60855E242E8572185C620A1" },
                { "Survival\\Objects\\Database\\ShapeSets\\jewel.shapeset", "9E12700AB1219DAB0D55B037E391E4314DDD1A35A9316CBCC99929D33709DCF0" },
                { "Survival\\Objects\\Database\\ShapeSets\\lights.shapeset", "6824D7FB9578881636E2CF3DF51FC926730F707A3F827416493011AB258EC26A" },
                { "Survival\\Objects\\Database\\ShapeSets\\manmade.shapeset", "78508B08750D8B103A57DFA5E631384A5CC301A6FA5F6DB3623370448922A944" },
                { "Survival\\Objects\\Database\\ShapeSets\\moltenorb.shapeset", "3F75ED320F67D99DC9A410E86D4984DA929877095BDF1746BF8515BF01915378" },
                { "Survival\\Objects\\Database\\ShapeSets\\mounted_guns.shapeset", "0F1A715ED6AB7ABA09DE6E5D5D43333A625E7334C3422E0DCAF4A55951C35829" },
                { "Survival\\Objects\\Database\\ShapeSets\\outfitpackage.shapeset", "A63EDA7489BDF51516917A19A46E7B4032E5191D8996F65B98BD5CEB1B28F45A" },
                { "Survival\\Objects\\Database\\ShapeSets\\packingcrates.shapeset", "BACC84DAF795A4F9CD03EB856037DA944E2ABA430F3954CA7E48A7D8F32CB51A" },
                { "Survival\\Objects\\Database\\ShapeSets\\plantables_challenge.shapeset", "AC47EBA256B40D785EA0BCCBDBDE208121BAF5A86363E2E812DEE3455CCC6D54" },
                { "Survival\\Objects\\Database\\ShapeSets\\plantables_creative.shapeset", "AC47EBA256B40D785EA0BCCBDBDE208121BAF5A86363E2E812DEE3455CCC6D54" },
                { "Survival\\Objects\\Database\\ShapeSets\\plantables.shapeset", "678AAB80DB9408303E93BBB4731303B8EA0E8B0435540CC9725900960B97C634" },
                { "Survival\\Objects\\Database\\ShapeSets\\powertools_challenge.shapeset", "E003903319AD6A79EF0827A127D23A83757A0FC5AC52B6186590907E91C84852" },
                { "Survival\\Objects\\Database\\ShapeSets\\powertools.shapeset", "BC03D84C625D2573C1A2371AB2EF5FEA7D6D91B93514E624A768C1A7972CE4D0" },
                { "Survival\\Objects\\Database\\ShapeSets\\quest_items.shapeset", "5022FAE7B04DB4E6576C2929A05444E672B24E29EDA7450A3CBDE747DA9082FC" },
                { "Survival\\Objects\\Database\\ShapeSets\\resource_challenge.shapeset", "7860993C06BD1BE5A965BE3FD82F9051AA552B1B53DEE3362FA26B7F5B7B14BF" },
                { "Survival\\Objects\\Database\\ShapeSets\\resource_creative.shapeset", "7860993C06BD1BE5A965BE3FD82F9051AA552B1B53DEE3362FA26B7F5B7B14BF" },
                { "Survival\\Objects\\Database\\ShapeSets\\resource.shapeset", "0D1F18D27C7A43B2CF550B52F526FA1658F28873E76F39915F60795EFC6FE663" },
                { "Survival\\Objects\\Database\\ShapeSets\\rewards_challenge.shapeset", "0D13DC44AB07E842BDAF5C16592040F5E07EDF46BCEF6349F939FD6CBBC3257C" },
                { "Survival\\Objects\\Database\\ShapeSets\\rewards.shapeset", "4D644C45EB71B6F291D68997BB972D35B5F925BF5F74594F834A88C84D982DC4" },
                { "Survival\\Objects\\Database\\ShapeSets\\robotparts.shapeset", "BFA9546434DB68392EBD6AF0B9A9FC8D74022FF091A179B5FD5BE4A8F4C66B57" },
                { "Survival\\Objects\\Database\\ShapeSets\\shootingrange.shapeset", "EE6ECF1103088FC14CB15099F67EEB7C79A1E71F432BCF5EBBE8E6E68934489B" },
                { "Survival\\Objects\\Database\\ShapeSets\\shoprewards.shapeset", "576D8A00AA50B9EA70284FD8657B003D504EAED98631F49134A8D981B3FBCD0B" },
                { "Survival\\Objects\\Database\\ShapeSets\\spaceship_challenge.shapeset", "F31853E48449A7AB675CE94F3DD4C587C989DAD79F28CD1E2AAC1F847D0D9EE5" },
                { "Survival\\Objects\\Database\\ShapeSets\\spaceship_survivalobject.shapeset", "C10FCD93D43BCD33580B4632DB8654AA7F7D659403176203C0491269F0128056" },
                { "Survival\\Objects\\Database\\ShapeSets\\spaceship.shapeset", "C72359BD5DE95D7A606E949C90BCFC4412D239327D1615C39E1F0214060F75F2" },
                { "Survival\\Objects\\Database\\ShapeSets\\structure.shapeset", "111727563F84F99F105032997F3B29209B7CC6729B014CD0F751160F06BCC16F" },
                { "Survival\\Objects\\Database\\ShapeSets\\survivalobject_lights.shapeset", "A1EEC88A236ED91036A3B83E8F76FB9228A337A8CFEEEFBBAB8C7E800092237A" },
                { "Survival\\Objects\\Database\\ShapeSets\\survivalobject.shapeset", "08C55C387F1E0F9DF88E690C55BE0D2C590F3C889A7A6D17699D7F385BD064DD" },
                { "Survival\\Objects\\Database\\ShapeSets\\tool_parts.shapeset", "968885EE9EF350EF9DBBFBE255CEA260557304AA4F4C8DFD173942184F7F8E85" },
                { "Survival\\Objects\\Database\\ShapeSets\\vacumpipe.shapeset", "139DFFE47D4DC655C39C73CBAEC381AE2F33FD09066E11476830B1920E8E122F" },
                { "Survival\\Objects\\Database\\ShapeSets\\vehicle.shapeset", "A58DA7514BBB5697332F23C3318E26B0C06B46BE3D27CC9EF39CFC405A8DFAF7" },
                { "Survival\\Objects\\Database\\ShapeSets\\voxelmaterial.shapeset", "BEC70779984294DF7BDD46F6552029EC6A6B5F6B7074ED54027603C93D01AAB8" },
                { "Survival\\Objects\\Database\\ShapeSets\\voxelmaterialchunk.shapeset", "90180C44953799B5B1E185AA1A015804320CB59B8C744B41CB6FD40CABB8B914" },
                { "Survival\\Objects\\Database\\ShapeSets\\warehouse.shapeset", "E4C6DBDDD141240D4EFADCF85F5EA408C1369425A8592323352DF67F5D651AA4" },
                { "Survival\\Objects\\Database\\ShapeSets\\wedges_survivalobject.shapeset", "3FC20D620A2EBC140CC0F64E998EC04EADBEA64D290534BE0DD54C9973323587" },
                { "Survival\\Objects\\Database\\ShapeSets\\wedges.shapeset", "1C33659422EECC899449C16C5EF4B3BDD365BA618AB5DE66EC0C506FAF8F9F94" },
            };

        private static readonly HashSet<string> InteractiveFamilies =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "interactive", "beacon", "bucket", "containers",
                "cookbot", "craftbot", "fittings", "industrial",
                "lights", "mounted_guns", "powertools", "tool_parts",
                "vacumpipe", "vehicle"
            };

        private static readonly HashSet<string> ExcludedCustomUuids =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                BetterPlasmaDrillsPatchService.Level4Uuid,
                BetterPlasmaDrillsPatchService.Level5Uuid
            };

        private sealed class ShapeSetState
        {
            public string RelativePath;
            public string Path;
            public string Family;
            public LuaTextDocument Document;
            public bool LegacyV1Target;
        }

        private sealed class ShapeSetWrite
        {
            public ShapeSetState State;
            public byte[] CurrentBytes;
            public string CurrentHash;
            public byte[] BaseBytes;
            public string BaseHash;
            public LuaTextDocument BaseDocument;
            public byte[] OutputBytes;
            public string OutputHash;
            public string RollbackPath;
        }

        private sealed class StackBaselineCatalog
        {
            public readonly Dictionary<string, int> BlockStacks =
                new Dictionary<string, int>(
                    StringComparer.OrdinalIgnoreCase);
        }

        private sealed class TextReplacement
        {
            public int Start;
            public int Length;
            public string Value;
        }

        private sealed class PropertyLocation
        {
            public int NameStart;
            public int ValueStart;
        }

        private sealed class TransformSummary
        {
            public string Text;
            public int Blocks;
            public int Interactives;
            public int Parts;
            public int Consumables;

            public int Total
            {
                get { return Blocks + Interactives + Parts + Consumables; }
            }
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
                FillGameIdentity(result, gamePath);
                SteamBuildInfo build = AdaptivePatchSupport.GetSteamBuild(
                    gamePath, result.GameVersion);
                List<ShapeSetState> states = LoadVanillaShapeSets(gamePath);
                AdaptivePatchReceipt receipt =
                    AdaptivePatchSupport.LoadReceipt(ModKey);

                if (receipt == null)
                    return FillAvailableStatus(result, build, states);

                CustomStackSizeSettings settings;
                if (!TryReadSettings(receipt.Configuration, out settings))
                    return FillConflictStatus(
                        result, build, DefaultSettings(),
                        "The saved stack-size configuration is missing or invalid.");
                if (IsLegacyNoOpReceipt(receipt, settings))
                    return FillAvailableStatus(result, build, states);
                result.StackSettings = CloneSettings(settings);

                int matchingOutputs;
                string receiptReason;
                if (ValidateReceipt(
                    receipt, settings, states,
                    out matchingOutputs, out receiptReason))
                {
                    result.Success = true;
                    result.Installed = true;
                    result.AlreadyPatched = true;
                    result.NeedsUpdate = !String.Equals(
                        receipt.DefinitionVersion, DefinitionVersion,
                        StringComparison.Ordinal);
                    AdaptivePatchSupport.FillResult(
                        result, build,
                        result.NeedsUpdate
                            ? PatchCompatibilityState.DefinitionUpdate
                            : PatchCompatibilityState.AdaptiveInstalled,
                        true, true,
                        result.NeedsUpdate
                            ? "Custom Stack Sizes is installed, but its verified patch definition should be refreshed."
                            : "Verified Creative, Survival, and Challenge stack-size overlay and configuration.");
                    return result;
                }

                if (matchingOutputs == 0 && build != null && build.Valid)
                {
                    string cleanReason;
                    if (CanTrustReceiptSources(
                        build, receipt, states, out cleanReason))
                    {
                        result.Success = true;
                        result.Installed = false;
                        result.AlreadyPatched = false;
                        AdaptivePatchSupport.FillResult(
                            result, build,
                            PatchCompatibilityState.CompatibleUpdate,
                            true, true,
                            "Steam restored the protected stack-size files. The verified vanilla definitions are ready for the corrected multiplier overlay.");
                        return result;
                    }
                }

                return FillConflictStatus(
                    result, build, settings, receiptReason);
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception.Message;
                return result;
            }
        }

        public static GamePatchResult SetEnabled(
            bool enabled, CustomStackSizeSettings settings)
        {
            if (GamePatchService.IsGameRunning())
                return Failure(
                    "Scrap Mechanic is running. Close the game completely before changing Custom Stack Sizes.");

            string gamePath = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(gamePath))
                return Failure("Scrap Mechanic was not found.");
            string backupRoot = ProductPaths.LocalDataPath(
                "Game Backups", "Scrap Mechanic", "Secret Mods");
            GamePatchResult result = SetEnabledAt(
                gamePath, backupRoot, enabled,
                enabled ? ResolveSettings(settings) : null);
            return GameScriptCacheInvalidator.DeleteAfterChanges(
                gamePath, result);
        }

        public static GamePatchResult SetEnabled(bool enabled)
        {
            CustomStackSizeSettings settings = enabled
                ? ReadInstalledSettingsOrDefault()
                : null;
            return SetEnabled(enabled, settings);
        }

        internal static GamePatchResult RunWithOverlaySuspended(
            Func<GamePatchResult> operation)
        {
            if (operation == null)
                return Failure("The coordinated patch operation is missing.");

            AdaptivePatchReceipt receipt =
                AdaptivePatchSupport.LoadReceipt(ModKey);
            if (receipt == null)
                return operation();

            CustomStackSizeSettings settings;
            if (!TryReadSettings(receipt.Configuration, out settings))
                return Failure(
                    "Custom Stack Sizes could not be suspended because its saved configuration is invalid.");
            if (IsLegacyNoOpReceipt(receipt, settings))
                return operation();

            string gamePath = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(gamePath))
                return Failure("Scrap Mechanic was not found.");
            string backupRoot = ProductPaths.LocalDataPath(
                "Game Backups", "Scrap Mechanic", "Secret Mods");
            GamePatchResult suspended = SetEnabledAt(
                gamePath, backupRoot, false, null);
            if (!suspended.Success)
            {
                suspended.Error =
                    "Custom Stack Sizes could not be suspended safely. " +
                    (suspended.Error ?? "No sibling mod was changed.");
                return suspended;
            }

            GamePatchResult inner;
            try
            {
                inner = operation();
                if (inner == null)
                    inner = Failure(
                        "The coordinated patch operation returned no result.");
            }
            catch (Exception exception)
            {
                inner = Failure(exception.Message);
            }

            GamePatchResult resumed = SetEnabledAt(
                gamePath, backupRoot, true, settings);
            resumed = GameScriptCacheInvalidator.DeleteAfterChanges(
                gamePath, resumed);
            if (!resumed.Success)
            {
                return Failure(
                    "The requested mod operation completed, but Custom Stack Sizes could not be reapplied. " +
                    (resumed.Error ??
                        "Use the Custom Stack Sizes card to repair the overlay before launching the game."));
            }

            inner.FilesPatched += suspended.FilesPatched + resumed.FilesPatched;
            if (inner.Changes == null)
                inner.Changes = new List<string>();
            inner.Changes.Add(
                "Reapplied the verified Custom Stack Sizes overlay after the shared shape definitions changed.");
            return inner;
        }

        internal static bool IsTrustedOutput(
            string relativePath, string hash)
        {
            AdaptivePatchReceipt receipt =
                AdaptivePatchSupport.LoadReceipt(ModKey);
            AdaptivePatchReceiptFile file =
                AdaptivePatchSupport.FindReceiptFile(
                    receipt, relativePath);
            return file != null && String.Equals(
                file.OutputHash, hash,
                StringComparison.OrdinalIgnoreCase);
        }

        internal static string TransformForTest(
            string text, string family,
            CustomStackSizeSettings settings)
        {
            StackBaselineCatalog catalog =
                new StackBaselineCatalog();
            AddBlockBaselines(catalog, text, "test shape set");
            return TransformText(
                text, family, ResolveSettings(settings),
                true, true, true, catalog).Text;
        }

        internal static GamePatchResult SetEnabledAt(
            string gamePath, string backupRoot,
            bool enabled, CustomStackSizeSettings settings)
        {
            return enabled
                ? InstallOrConfigureAt(
                    gamePath, backupRoot, ResolveSettings(settings))
                : RemoveAt(gamePath, backupRoot);
        }

        private static GamePatchResult InstallOrConfigureAt(
            string gamePath, string backupRoot,
            CustomStackSizeSettings settings)
        {
            GamePatchResult result = NewResult();
            result.GamePath = gamePath;
            result.StackSettings = CloneSettings(settings);
            AdaptivePatchReceipt previous = null;
            try
            {
                FillGameIdentity(result, gamePath);
                SteamBuildInfo build = AdaptivePatchSupport.GetSteamBuild(
                    gamePath, result.GameVersion);
                List<ShapeSetState> states = LoadVanillaShapeSets(gamePath);
                previous = AdaptivePatchSupport.LoadReceipt(ModKey);
                if (previous != null)
                {
                    CustomStackSizeSettings previousSettings;
                    int matching = 0;
                    string reason =
                        "The active stack-size receipt is incomplete.";
                    bool validPrevious = TryReadSettings(
                            previous.Configuration, out previousSettings) &&
                        ValidateReceipt(
                            previous, previousSettings, states,
                            out matching, out reason);
                    if (!validPrevious)
                    {
                        string cleanReason;
                        if (matching == 0 && build != null && build.Valid &&
                            CanTrustReceiptSources(
                                build, previous, states,
                                out cleanReason))
                        {
                            previous = null;
                        }
                        else
                        {
                            throw new InvalidOperationException(
                                "Custom Stack Sizes cannot be changed because its protected files or backups no longer match. " +
                                reason);
                        }
                    }
                }

                List<ShapeSetWrite> all = new List<ShapeSetWrite>();
                List<string> trustPaths = new List<string>();
                foreach (ShapeSetState state in states)
                {
                    AdaptivePatchReceiptFile previousFile =
                        AdaptivePatchSupport.FindReceiptFile(
                            previous, state.RelativePath);
                    byte[] current = state.Document.OriginalBytes;
                    byte[] source = previousFile == null
                        ? current
                        : File.ReadAllBytes(previousFile.BackupPath);
                    LuaTextDocument sourceDocument =
                        ReadDocument(state.Path, source);
                    string sourceHash = AdaptivePatchSupport.Sha256(source);
                    string currentHash = state.Document.OriginalHash;

                    all.Add(new ShapeSetWrite
                    {
                        State = state,
                        CurrentBytes = current,
                        CurrentHash = currentHash,
                        BaseBytes = source,
                        BaseHash = sourceHash,
                        BaseDocument = sourceDocument
                    });
                }

                StackBaselineCatalog catalog = BuildBaselineCatalog(all);
                TransformSummary totals = new TransformSummary();
                foreach (ShapeSetWrite item in all)
                {
                    TransformSummary transformed = TransformText(
                        item.BaseDocument.NormalizedText,
                        item.State.Family, settings,
                        true, true, true, catalog);
                    item.OutputBytes = item.BaseDocument.Render(
                        transformed.Text);
                    item.OutputHash = AdaptivePatchSupport.Sha256(
                        item.OutputBytes);

                    totals.Blocks += transformed.Blocks;
                    totals.Interactives += transformed.Interactives;
                    totals.Parts += transformed.Parts;
                    totals.Consumables += transformed.Consumables;

                    AdaptivePatchReceiptFile previousFile =
                        AdaptivePatchSupport.FindReceiptFile(
                            previous, item.State.RelativePath);
                    if (previousFile == null &&
                        !BytesEqual(
                            item.BaseBytes, item.OutputBytes))
                        trustPaths.Add(item.State.Path);
                }

                string trustReason;
                if (!CanTrustPaths(build, trustPaths, out trustReason))
                    throw new InvalidOperationException(
                        "Custom Stack Sizes cannot safely modify the vanilla shape definitions. " +
                        trustReason);

                bool sameConfiguration = previous != null &&
                    String.Equals(
                        previous.Configuration, WriteSettings(settings),
                        StringComparison.Ordinal) &&
                    String.Equals(
                        previous.DefinitionVersion, DefinitionVersion,
                        StringComparison.Ordinal);
                List<ShapeSetWrite> writes = new List<ShapeSetWrite>();
                foreach (ShapeSetWrite item in all)
                    if (!BytesEqual(item.CurrentBytes, item.OutputBytes))
                        writes.Add(item);

                if (sameConfiguration && writes.Count == 0)
                {
                    result.Success = true;
                    result.Installed = true;
                    result.AlreadyPatched = true;
                    AdaptivePatchSupport.FillResult(
                        result, build,
                        PatchCompatibilityState.AdaptiveInstalled,
                        true, true,
                        "Custom Stack Sizes is already installed with these multipliers.");
                    result.Changes.Add(
                        "Custom Stack Sizes already matches the selected configuration.");
                    return result;
                }

                string stamp = DateTime.Now.ToString(
                    "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                string action = previous == null ? "Install" : "Configure";
                string backupPath = Path.Combine(
                    backupRoot, action + "-" + ModKey + "-" + stamp);
                Directory.CreateDirectory(backupPath);
                result.BackupPath = backupPath;

                foreach (ShapeSetWrite item in writes)
                {
                    item.RollbackPath = Path.Combine(
                        backupPath, item.State.RelativePath);
                    Directory.CreateDirectory(
                        Path.GetDirectoryName(item.RollbackPath));
                    File.WriteAllBytes(
                        item.RollbackPath, item.CurrentBytes);
                    if (!String.Equals(
                        AdaptivePatchSupport.Sha256(item.RollbackPath),
                        item.CurrentHash,
                        StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException(
                            Path.GetFileName(item.State.Path) +
                            " backup failed checksum verification.");
                    }
                }

                AdaptivePatchReceipt next = new AdaptivePatchReceipt
                {
                    ModKey = ModKey,
                    DefinitionVersion = DefinitionVersion,
                    SteamBuildId = build == null ? "" : build.BuildId,
                    GameVersion = result.GameVersion,
                    CreatedUtc = DateTime.UtcNow.ToString("O"),
                    Configuration = WriteSettings(settings),
                    Files = new List<AdaptivePatchReceiptFile>()
                };
                foreach (ShapeSetWrite item in all)
                {
                    if (BytesEqual(item.BaseBytes, item.OutputBytes))
                        continue;
                    string basePath =
                        AdaptivePatchSupport.CaptureVersionedBaseBackup(
                            ModKey, item.State.RelativePath,
                            item.BaseBytes, item.BaseHash);
                    next.Files.Add(new AdaptivePatchReceiptFile
                    {
                        RelativePath = item.State.RelativePath,
                        SourceHash = item.BaseHash,
                        OutputHash = item.OutputHash,
                        BackupPath = basePath,
                        Newline = item.State.Document.Newline == "\r\n"
                            ? "CRLF" : "LF",
                        HasBom = item.State.Document.HasBom
                    });
                }

                AdaptivePatchSupport.WriteBackupManifest(
                    backupPath, DisplayName, action,
                    gamePath, build, DefinitionVersion,
                    next.Files);

                List<ShapeSetWrite> replaced =
                    new List<ShapeSetWrite>();
                try
                {
                    foreach (ShapeSetWrite item in writes)
                    {
                        replaced.Add(item);
                        AdaptivePatchSupport.ReplaceFile(
                            item.State.Path, item.OutputBytes,
                            ModKey + "-" + action.ToLowerInvariant());
                        if (!String.Equals(
                            AdaptivePatchSupport.Sha256(item.State.Path),
                            item.OutputHash,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new IOException(
                                Path.GetFileName(item.State.Path) +
                                " failed final stack-size verification.");
                        }
                    }
                    AdaptivePatchSupport.SaveReceipt(ModKey, next);
                }
                catch
                {
                    for (int index = replaced.Count - 1;
                        index >= 0; index--)
                    {
                        ShapeSetWrite item = replaced[index];
                        AdaptivePatchSupport.ReplaceFile(
                            item.State.Path, item.CurrentBytes,
                            ModKey + "-rollback");
                    }
                    throw;
                }

                result.Success = true;
                result.Installed = true;
                result.FilesPatched = writes.Count;
                AdaptivePatchSupport.FillResult(
                    result, build,
                    PatchCompatibilityState.AdaptiveInstalled,
                    true, true,
                    "Applied verified multipliers to vanilla blocks, wedges, interactives, parts, and consumables across Creative, Survival, and Challenge. Tools were not changed.");
                result.Changes.Add(
                    String.Format(
                        CultureInfo.InvariantCulture,
                        "Applied stack multipliers to {0} vanilla definitions across every game registry ({1} blocks and wedges, {2} interactives, {3} parts, {4} consumables).",
                        totals.Total, totals.Blocks, totals.Interactives,
                        totals.Parts, totals.Consumables));
                result.Changes.Add(
                    "Left tool definitions and ScrapLab custom-item shape sets unchanged.");
                AdaptivePatchSupport.QueueBuildActivation(
                    result, ModKey, true);
                AdaptivePatchSupport.PruneUnreferencedBaseBackups(
                    ModKey, next);
                SecretModBackupRetention.Prune(
                    backupRoot, ModKey,
                    backupPath, result);
                return result;
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception.Message;
                return result;
            }
        }

        private static GamePatchResult RemoveAt(
            string gamePath, string backupRoot)
        {
            GamePatchResult result = NewResult();
            result.GamePath = gamePath;
            result.StackSettings = DefaultSettings();
            try
            {
                FillGameIdentity(result, gamePath);
                SteamBuildInfo build = AdaptivePatchSupport.GetSteamBuild(
                    gamePath, result.GameVersion);
                AdaptivePatchReceipt receipt =
                    AdaptivePatchSupport.LoadReceipt(ModKey);
                if (receipt == null)
                {
                    result.Success = true;
                    result.Installed = false;
                    result.AlreadyPatched = true;
                    AdaptivePatchSupport.FillResult(
                        result, build,
                        PatchCompatibilityState.CompatibleUpdate,
                        true, true,
                        "Custom Stack Sizes is already removed.");
                    result.Changes.Add(
                        "Custom Stack Sizes is already removed.");
                    return result;
                }

                CustomStackSizeSettings settings;
                if (!TryReadSettings(receipt.Configuration, out settings))
                    throw new InvalidOperationException(
                        "The saved Custom Stack Sizes configuration is invalid.");
                List<ShapeSetState> states = LoadVanillaShapeSets(gamePath);
                int matching;
                string reason;
                if (!ValidateReceipt(
                    receipt, settings, states,
                    out matching, out reason))
                {
                    throw new InvalidOperationException(
                        "Custom Stack Sizes cannot be removed safely. " + reason);
                }

                string stamp = DateTime.Now.ToString(
                    "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
                string backupPath = Path.Combine(
                    backupRoot, "Remove-" + ModKey + "-" + stamp);
                Directory.CreateDirectory(backupPath);
                result.BackupPath = backupPath;

                List<ShapeSetWrite> writes = new List<ShapeSetWrite>();
                foreach (AdaptivePatchReceiptFile file in receipt.Files)
                {
                    ShapeSetState state = FindState(
                        states, file.RelativePath);
                    byte[] current = File.ReadAllBytes(state.Path);
                    byte[] source = File.ReadAllBytes(file.BackupPath);
                    ShapeSetWrite item = new ShapeSetWrite
                    {
                        State = state,
                        CurrentBytes = current,
                        CurrentHash = file.OutputHash,
                        BaseBytes = source,
                        BaseHash = file.SourceHash,
                        OutputBytes = source,
                        OutputHash = file.SourceHash,
                        RollbackPath = Path.Combine(
                            backupPath, file.RelativePath)
                    };
                    Directory.CreateDirectory(
                        Path.GetDirectoryName(item.RollbackPath));
                    File.WriteAllBytes(item.RollbackPath, current);
                    writes.Add(item);
                }

                AdaptivePatchSupport.WriteBackupManifest(
                    backupPath, DisplayName, "Remove",
                    gamePath, build, DefinitionVersion,
                    receipt.Files);
                List<ShapeSetWrite> replaced =
                    new List<ShapeSetWrite>();
                try
                {
                    foreach (ShapeSetWrite item in writes)
                    {
                        replaced.Add(item);
                        AdaptivePatchSupport.ReplaceFile(
                            item.State.Path, item.BaseBytes,
                            ModKey + "-remove");
                        if (!String.Equals(
                            AdaptivePatchSupport.Sha256(item.State.Path),
                            item.BaseHash,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new IOException(
                                Path.GetFileName(item.State.Path) +
                                " failed restoration verification.");
                        }
                    }
                }
                catch
                {
                    for (int index = replaced.Count - 1;
                        index >= 0; index--)
                    {
                        ShapeSetWrite item = replaced[index];
                        AdaptivePatchSupport.ReplaceFile(
                            item.State.Path, item.CurrentBytes,
                            ModKey + "-remove-rollback");
                    }
                    throw;
                }

                AdaptivePatchSupport.DeleteReceipt(ModKey);
                AdaptivePatchSupport.DeleteBuildActivation(ModKey);
                result.Success = true;
                result.Installed = false;
                result.FilesPatched = writes.Count;
                AdaptivePatchSupport.FillResult(
                    result, build,
                    PatchCompatibilityState.CompatibleUpdate,
                    true, true,
                    "Restored the verified vanilla stack-size definitions.");
                result.Changes.Add(
                    "Restored every protected vanilla stack size. Tools and custom items were unchanged.");
                result.Changes.Add(
                    "Existing inventory slots above their restored limit may need to be moved or split in game.");
                AdaptivePatchSupport.QueueBuildActivation(
                    result, ModKey, false);
                SecretModBackupRetention.Prune(
                    backupRoot, ModKey,
                    backupPath, result);
                return result;
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception.Message;
                return result;
            }
        }

        private static bool ValidateReceipt(
            AdaptivePatchReceipt receipt,
            CustomStackSizeSettings settings,
            List<ShapeSetState> states,
            out int matchingOutputs,
            out string reason)
        {
            matchingOutputs = 0;
            reason = "";
            if (receipt == null || receipt.Files == null)
            {
                reason = "The active receipt is incomplete.";
                return false;
            }
            bool legacyV1 = String.Equals(
                receipt.DefinitionVersion, LegacyDefinitionVersion,
                StringComparison.Ordinal);
            bool legacyV2 = String.Equals(
                receipt.DefinitionVersion, LegacyDefinitionVersion2,
                StringComparison.Ordinal);
            bool legacyV3 = String.Equals(
                receipt.DefinitionVersion, LegacyDefinitionVersion3,
                StringComparison.Ordinal);
            bool currentVersion = String.Equals(
                receipt.DefinitionVersion, DefinitionVersion,
                StringComparison.Ordinal);
            if (!legacyV1 && !legacyV2 && !legacyV3 && !currentVersion)
            {
                reason = "The active receipt uses an unsupported patch definition version.";
                return false;
            }

            HashSet<string> seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ShapeSetWrite> baselinesByPath =
                new Dictionary<string, ShapeSetWrite>(
                    StringComparer.OrdinalIgnoreCase);
            bool outputsMatch = true;
            foreach (AdaptivePatchReceiptFile file in receipt.Files)
            {
                if (file == null ||
                    String.IsNullOrWhiteSpace(file.RelativePath) ||
                    !seen.Add(file.RelativePath))
                {
                    reason = "The active receipt contains an invalid or duplicated target.";
                    return false;
                }
                ShapeSetState state = FindState(states, file.RelativePath);
                if (state == null)
                {
                    reason = file.RelativePath +
                        " is no longer a registered vanilla shape set.";
                    return false;
                }
                if (!File.Exists(file.BackupPath) ||
                    !String.Equals(
                        AdaptivePatchSupport.Sha256(file.BackupPath),
                        file.SourceHash,
                        StringComparison.OrdinalIgnoreCase))
                {
                    reason = Path.GetFileName(file.RelativePath) +
                        " has a missing or changed baseline backup.";
                    return false;
                }
                string currentHash = AdaptivePatchSupport.Sha256(state.Path);
                if (String.Equals(
                    currentHash, file.OutputHash,
                    StringComparison.OrdinalIgnoreCase))
                    matchingOutputs++;
                else
                {
                    outputsMatch = false;
                    if (String.IsNullOrEmpty(reason))
                    {
                        reason = Path.GetFileName(file.RelativePath) +
                            " no longer matches the verified stack-size output.";
                    }
                }

                byte[] source = File.ReadAllBytes(file.BackupPath);
                LuaTextDocument sourceDocument =
                    ReadDocument(state.Path, source);
                baselinesByPath.Add(
                    file.RelativePath,
                    new ShapeSetWrite
                    {
                        State = state,
                        BaseBytes = source,
                        BaseHash = file.SourceHash,
                        BaseDocument = sourceDocument
                    });
            }

            if (!outputsMatch)
                return false;

            List<ShapeSetWrite> baselines =
                new List<ShapeSetWrite>();
            foreach (ShapeSetState state in states)
            {
                ShapeSetWrite baseline;
                if (!baselinesByPath.TryGetValue(
                        state.RelativePath, out baseline))
                {
                    baseline = new ShapeSetWrite
                    {
                        State = state,
                        BaseBytes = state.Document.OriginalBytes,
                        BaseHash = state.Document.OriginalHash,
                        BaseDocument = state.Document
                    };
                }
                baselines.Add(baseline);
            }
            bool useResolvedDefaults = legacyV3 || currentVersion;
            StackBaselineCatalog catalog = useResolvedDefaults
                ? BuildBaselineCatalog(baselines) : null;

            foreach (AdaptivePatchReceiptFile file in receipt.Files)
            {
                ShapeSetWrite baseline =
                    baselinesByPath[file.RelativePath];
                TransformSummary transformed = TransformText(
                    baseline.BaseDocument.NormalizedText,
                    baseline.State.Family, settings,
                    !legacyV1, useResolvedDefaults,
                    currentVersion, catalog);
                byte[] expected = baseline.BaseDocument.Render(
                    transformed.Text);
                if (!String.Equals(
                    AdaptivePatchSupport.Sha256(expected),
                    file.OutputHash,
                    StringComparison.OrdinalIgnoreCase))
                {
                    reason = Path.GetFileName(file.RelativePath) +
                        " does not match the saved multiplier configuration.";
                    return false;
                }
            }

            foreach (ShapeSetState state in states)
            {
                if (legacyV1 && !state.LegacyV1Target)
                    continue;
                AdaptivePatchReceiptFile file =
                    AdaptivePatchSupport.FindReceiptFile(
                        receipt, state.RelativePath);
                if (file != null)
                    continue;
                TransformSummary transformed = TransformText(
                    state.Document.NormalizedText,
                    state.Family, settings,
                    !legacyV1, useResolvedDefaults,
                    currentVersion, catalog);
                byte[] expected = state.Document.Render(transformed.Text);
                if (!BytesEqual(
                    state.Document.OriginalBytes, expected))
                {
                    reason = Path.GetFileName(state.RelativePath) +
                        " is not covered by the active stack-size receipt.";
                    return false;
                }
            }
            return true;
        }

        private static GamePatchResult FillAvailableStatus(
            GamePatchResult result, SteamBuildInfo build,
            List<ShapeSetState> states)
        {
            result.StackSettings = DefaultSettings();
            string reason;
            bool canApply = CanTrustSources(build, states, out reason);
            result.Success = true;
            result.Installed = false;
            AdaptivePatchSupport.FillResult(
                result, build,
                canApply
                    ? PatchCompatibilityState.CompatibleUpdate
                    : PatchCompatibilityState.OtherModification,
                true, canApply,
                canApply
                    ? "Verified Creative, Survival, and Challenge shape sets are ready for configurable stack multipliers."
                    : reason);
            return result;
        }

        private static GamePatchResult FillConflictStatus(
            GamePatchResult result, SteamBuildInfo build,
            CustomStackSizeSettings settings, string reason)
        {
            result.Success = true;
            result.Installed = false;
            result.StackSettings = CloneSettings(settings);
            AdaptivePatchSupport.FillResult(
                result, build,
                PatchCompatibilityState.PartialConflict,
                true, false,
                String.IsNullOrWhiteSpace(reason)
                    ? "A protected stack-size definition or backup changed."
                    : reason);
            return result;
        }

        private static bool CanTrustSources(
            SteamBuildInfo build, List<ShapeSetState> states,
            out string reason)
        {
            List<string> paths = new List<string>();
            foreach (ShapeSetState state in states)
            {
                if (!IsTrustedSiblingOutput(
                    state.RelativePath,
                    state.Document.OriginalHash))
                    paths.Add(state.Path);
            }
            return CanTrustPaths(build, paths, out reason);
        }

        private static bool CanTrustReceiptSources(
            SteamBuildInfo build, AdaptivePatchReceipt receipt,
            IList<ShapeSetState> states, out string reason)
        {
            List<string> paths = new List<string>();
            if (receipt == null || receipt.Files == null ||
                receipt.Files.Count == 0)
            {
                reason = "The previous stack-size receipt has no protected targets.";
                return false;
            }
            foreach (AdaptivePatchReceiptFile file in receipt.Files)
            {
                ShapeSetState state = file == null
                    ? null : FindState(states, file.RelativePath);
                if (state == null)
                {
                    reason = "A protected stack-size target is no longer registered.";
                    return false;
                }
                paths.Add(state.Path);
            }
            return CanTrustPaths(build, paths, out reason);
        }

        private static bool CanTrustPaths(
            SteamBuildInfo build, IList<string> paths,
            out string reason)
        {
            List<string> untrusted = new List<string>();
            foreach (string path in paths)
            {
                string relative = RelativeToGamePath(path);
                string hash = AdaptivePatchSupport.Sha256(path);
                if (!IsTrustedSiblingOutput(relative, hash) &&
                    !IsTrustedReceiptSource(relative, hash) &&
                    !IsKnownCleanShapeSet(build, relative, hash))
                    untrusted.Add(path);
            }
            if (untrusted.Count == 0)
            {
                reason = "Every changed source is a verified ScrapLab output.";
                return true;
            }
            return AdaptivePatchSupport.CanAdaptCleanFiles(
                build, untrusted, out reason);
        }

        private static bool IsKnownCleanShapeSet(
            SteamBuildInfo build, string relativePath, string hash)
        {
            if (build == null || !build.Valid ||
                !String.Equals(
                    build.BuildId, VerifiedSteamBuildId,
                    StringComparison.Ordinal) ||
                !String.Equals(
                    build.GameVersion, VerifiedGameVersion,
                    StringComparison.Ordinal))
                return false;

            string expectedHash;
            return KnownCleanShapeSetHashes.TryGetValue(
                    relativePath, out expectedHash) &&
                String.Equals(
                    hash, expectedHash,
                    StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTrustedSiblingOutput(
            string relativePath, string hash)
        {
            AdaptivePatchReceipt receipt =
                AdaptivePatchSupport.LoadReceipt("BetterPlasmaDrills");
            AdaptivePatchReceiptFile file =
                AdaptivePatchSupport.FindReceiptFile(
                    receipt, relativePath);
            return file != null && String.Equals(
                file.OutputHash, hash,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTrustedReceiptSource(
            string relativePath, string hash)
        {
            string[] receiptKeys =
            {
                ModKey, "BetterPlasmaDrills"
            };
            foreach (string receiptKey in receiptKeys)
            {
                AdaptivePatchReceipt receipt =
                    AdaptivePatchSupport.LoadReceipt(receiptKey);
                AdaptivePatchReceiptFile file =
                    AdaptivePatchSupport.FindReceiptFile(
                        receipt, relativePath);
                if (file == null ||
                    !String.Equals(
                        file.SourceHash, hash,
                        StringComparison.OrdinalIgnoreCase) ||
                    String.IsNullOrWhiteSpace(file.BackupPath) ||
                    !File.Exists(file.BackupPath) ||
                    !String.Equals(
                        AdaptivePatchSupport.Sha256(file.BackupPath),
                        file.SourceHash,
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                return true;
            }
            return false;
        }

        private static List<ShapeSetState> LoadVanillaShapeSets(
            string gamePath)
        {
            List<ShapeSetState> states = new List<ShapeSetState>();
            Dictionary<string, ShapeSetState> byRelative =
                new Dictionary<string, ShapeSetState>(
                    StringComparer.OrdinalIgnoreCase);
            for (int registryIndex = 0;
                registryIndex < RegistryRelativePaths.Length;
                registryIndex++)
            {
                string registryRelative =
                    RegistryRelativePaths[registryIndex];
                string registryPath = Path.Combine(
                    gamePath, registryRelative);
                if (!File.Exists(registryPath))
                    throw new FileNotFoundException(
                        Path.GetFileName(
                            Path.GetDirectoryName(
                                Path.GetDirectoryName(
                                    Path.GetDirectoryName(registryPath)))) +
                        " shape-set registry was not found.",
                        registryPath);

                object registryValue = new JavaScriptSerializer
                {
                    MaxJsonLength = Int32.MaxValue
                }.DeserializeObject(File.ReadAllText(
                    registryPath, new UTF8Encoding(false, true)));
                Dictionary<string, object> registry =
                    registryValue as Dictionary<string, object>;
                object listValue;
                object[] list;
                if (registry == null ||
                    !registry.TryGetValue(
                        "shapeSetList", out listValue) ||
                    (list = listValue as object[]) == null)
                {
                    throw new InvalidDataException(
                        registryRelative +
                        " is missing shapeSetList.");
                }

                bool legacyV1Registry = String.Equals(
                    registryRelative, RegistryRelativePaths[0],
                    StringComparison.OrdinalIgnoreCase);
                foreach (object value in list)
                {
                    string registered = value as string;
                    string relative;
                    if (!TryResolveVanillaShapeSet(
                        registered, out relative))
                        continue;

                    ShapeSetState existing;
                    if (byRelative.TryGetValue(relative, out existing))
                    {
                        existing.LegacyV1Target |= legacyV1Registry;
                        continue;
                    }

                    string path = Path.Combine(gamePath, relative);
                    if (!File.Exists(path))
                        throw new FileNotFoundException(
                            "A registered vanilla shape set was not found.",
                            path);
                    LuaTextDocument document =
                        AdaptivePatchSupport.ReadLua(path);
                    AdaptivePatchSupport.RequireAdaptiveFormat(
                        document, Path.GetFileName(path));
                    string family = ShapeSetFamily(path);
                    // Parsing with the identity configuration validates every
                    // target and every supported list before a write begins.
                    TransformText(
                        document.NormalizedText,
                        family, DefaultSettings());
                    ShapeSetState state = new ShapeSetState
                    {
                        RelativePath = relative,
                        Path = path,
                        Family = family,
                        Document = document,
                        LegacyV1Target = legacyV1Registry
                    };
                    states.Add(state);
                    byRelative.Add(relative, state);
                }
            }

            if (states.Count == 0)
                throw new InvalidDataException(
                    "No registered vanilla shape sets were found.");
            return states;
        }

        private static bool TryResolveVanillaShapeSet(
            string value, out string relative)
        {
            relative = null;
            if (String.IsNullOrWhiteSpace(value))
                return false;
            string normalized = value.Replace('\\', '/');
            string prefix;
            string root;
            if (normalized.StartsWith(
                "$GAME_DATA/Objects/Database/ShapeSets/",
                StringComparison.OrdinalIgnoreCase))
            {
                prefix = "$GAME_DATA/Objects/Database/ShapeSets/";
                root = "Data";
            }
            else if (normalized.StartsWith(
                "$SURVIVAL_DATA/Objects/Database/ShapeSets/",
                StringComparison.OrdinalIgnoreCase))
            {
                prefix = "$SURVIVAL_DATA/Objects/Database/ShapeSets/";
                root = "Survival";
            }
            else if (normalized.StartsWith(
                "$CHALLENGE_DATA/Objects/Database/ShapeSets/",
                StringComparison.OrdinalIgnoreCase))
            {
                prefix = "$CHALLENGE_DATA/Objects/Database/ShapeSets/";
                root = "ChallengeData";
            }
            else return false;

            string name = normalized.Substring(prefix.Length);
            if (String.IsNullOrWhiteSpace(name) ||
                name.IndexOf('/') >= 0 ||
                !name.EndsWith(
                    ".shapeset", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(
                    Path.GetFileName(name), name,
                    StringComparison.Ordinal))
                return false;
            relative = Path.Combine(
                root, "Objects", "Database", "ShapeSets", name);
            return true;
        }

        /*
         * Registries may contain ScrapLab or other mod-owned subdirectories.
         * TryResolveVanillaShapeSet deliberately accepts only a direct child
         * filename, so those entries never become stack-size targets.
         */

        private static TransformSummary TransformText(
            string text, string family,
            CustomStackSizeSettings settings)
        {
            return TransformText(
                text, family, settings, true, true, true, null);
        }

        private static TransformSummary TransformText(
            string text, string family,
            CustomStackSizeSettings settings, bool includeWedges)
        {
            return TransformText(
                text, family, settings,
                includeWedges, false, false, null);
        }

        private static TransformSummary TransformText(
            string text, string family,
            CustomStackSizeSettings settings, bool includeWedges,
            bool useResolvedDefaults, bool materializeImplicitStacks,
            StackBaselineCatalog catalog)
        {
            if (text == null)
                throw new ArgumentNullException("text");
            // JavaScriptSerializer provides strict JSON validation while the
            // bounded scanner below preserves the original formatting.
            new JavaScriptSerializer
            {
                MaxJsonLength = Int32.MaxValue
            }.DeserializeObject(text);

            TransformSummary summary = new TransformSummary
            {
                Text = text
            };
            summary.Text = TransformArray(
                summary.Text, family, "blockList",
                settings, summary, useResolvedDefaults,
                materializeImplicitStacks, catalog);
            summary.Text = TransformArray(
                summary.Text, family, "partList",
                settings, summary, useResolvedDefaults,
                materializeImplicitStacks, catalog);
            if (includeWedges)
            {
                summary.Text = TransformArray(
                    summary.Text, family, "wedgeList",
                    settings, summary, useResolvedDefaults,
                    materializeImplicitStacks, catalog);
            }
            new JavaScriptSerializer
            {
                MaxJsonLength = Int32.MaxValue
            }.DeserializeObject(summary.Text);
            return summary;
        }

        private static string TransformArray(
            string text, string family, string listName,
            CustomStackSizeSettings settings,
            TransformSummary summary, bool useResolvedDefaults,
            bool materializeImplicitStacks,
            StackBaselineCatalog catalog)
        {
            int rootStart = SkipWhitespace(text, 0);
            if (rootStart >= text.Length || text[rootStart] != '{')
                throw new InvalidDataException(
                    "A shape set must contain a JSON object.");
            int rootEnd = FindMatching(text, rootStart, '{', '}');
            PropertyLocation list = FindProperty(
                text, rootStart, rootEnd, listName);
            if (list == null)
                return text;
            if (list.ValueStart >= text.Length ||
                text[list.ValueStart] != '[')
                throw new InvalidDataException(
                    listName + " must be a JSON array.");

            int arrayEnd = FindMatching(
                text, list.ValueStart, '[', ']');
            List<TextReplacement> replacements =
                new List<TextReplacement>();
            int index = list.ValueStart + 1;
            while (index < arrayEnd)
            {
                index = SkipWhitespaceAndCommas(
                    text, index, arrayEnd);
                if (index >= arrayEnd)
                    break;
                if (text[index] != '{')
                    throw new InvalidDataException(
                        listName + " contains a non-object entry.");
                int objectEnd = FindMatching(
                    text, index, '{', '}');
                string entryText = text.Substring(
                    index, objectEnd - index + 1);
                object entryValue = new JavaScriptSerializer
                {
                    MaxJsonLength = Int32.MaxValue
                }.DeserializeObject(entryText);
                Dictionary<string, object> entry =
                    entryValue as Dictionary<string, object>;
                if (entry == null)
                    throw new InvalidDataException(
                        listName + " contains an invalid object entry.");

                object uuidValue;
                string uuid = entry.TryGetValue(
                    "uuid", out uuidValue)
                    ? Convert.ToString(
                        uuidValue, CultureInfo.InvariantCulture)
                    : "";
                if (!ExcludedCustomUuids.Contains(uuid))
                {
                    string category = CategoryFor(
                        family, listName, entry);
                    int multiplier = MultiplierFor(
                        settings, category);
                    object stackValue;
                    bool explicitStack = entry.TryGetValue(
                        "stackSize", out stackValue);
                    PropertyLocation stack = null;
                    int numberEnd = -1;
                    int baseStack = ResolveImplicitStackSize(
                        listName, entry,
                        useResolvedDefaults, catalog);
                    if (explicitStack)
                    {
                        stack = FindProperty(
                            text, index, objectEnd, "stackSize");
                        numberEnd = stack == null
                            ? -1
                            : ReadIntegerEnd(
                                text, stack.ValueStart, objectEnd);
                        if (stack == null || numberEnd < 0 ||
                            !Int32.TryParse(
                                text.Substring(
                                    stack.ValueStart,
                                    numberEnd - stack.ValueStart),
                                NumberStyles.None,
                                CultureInfo.InvariantCulture,
                                out baseStack) ||
                            baseStack < 1 ||
                            baseStack > MaximumStackSize)
                        {
                            throw new InvalidDataException(
                                "A stackSize value is not a plain integer from 1 to 65535.");
                        }
                    }
                    int desired = (int)Math.Min(
                        (long)baseStack * multiplier,
                        MaximumStackSize);

                    if (explicitStack && desired != baseStack)
                    {
                        replacements.Add(new TextReplacement
                        {
                            Start = stack.ValueStart,
                            Length = numberEnd - stack.ValueStart,
                            Value = desired.ToString(
                                CultureInfo.InvariantCulture)
                        });
                        CountCategory(summary, category);
                    }
                    else if (!explicitStack &&
                        (materializeImplicitStacks || multiplier != 1))
                    {
                        PropertyLocation uuidProperty = FindProperty(
                            text, index, objectEnd, "uuid");
                        if (uuidProperty == null)
                            throw new InvalidDataException(
                                "A shape entry without stackSize is missing uuid.");
                        int lineStart = text.LastIndexOf(
                            '\n', uuidProperty.NameStart);
                        lineStart = lineStart < index
                            ? index + 1 : lineStart + 1;
                        string indentation = text.Substring(
                            lineStart,
                            uuidProperty.NameStart - lineStart);
                        if (!Regex.IsMatch(
                            indentation, "^[\\t ]*$",
                            RegexOptions.CultureInvariant))
                        {
                            throw new InvalidDataException(
                                "A shape entry uses unsupported inline property formatting.");
                        }
                        replacements.Add(new TextReplacement
                        {
                            Start = lineStart,
                            Length = 0,
                            Value = indentation +
                                "\"stackSize\" : " +
                                desired.ToString(
                                    CultureInfo.InvariantCulture) +
                                ",\n"
                        });
                        CountCategory(summary, category);
                    }
                }
                index = objectEnd + 1;
            }

            replacements.Sort(delegate(
                TextReplacement left, TextReplacement right)
            {
                return right.Start.CompareTo(left.Start);
            });
            StringBuilder output = new StringBuilder(text);
            foreach (TextReplacement replacement in replacements)
            {
                output.Remove(replacement.Start, replacement.Length);
                output.Insert(replacement.Start, replacement.Value);
            }
            return output.ToString();
        }

        private static int ResolveImplicitStackSize(
            string listName, Dictionary<string, object> entry,
            bool useResolvedDefaults, StackBaselineCatalog catalog)
        {
            if (!useResolvedDefaults)
                return 1;
            if (String.Equals(
                listName, "partList",
                StringComparison.Ordinal))
                return DefaultPartStackSize;
            if (String.Equals(
                listName, "wedgeList",
                StringComparison.Ordinal))
            {
                object blockValue;
                int blockStack;
                string blockUuid = entry.TryGetValue(
                    "blockUuid", out blockValue)
                    ? Convert.ToString(
                        blockValue, CultureInfo.InvariantCulture)
                    : "";
                if (catalog != null &&
                    !String.IsNullOrWhiteSpace(blockUuid) &&
                    catalog.BlockStacks.TryGetValue(
                        blockUuid, out blockStack))
                    return blockStack;
            }
            return DefaultBlockStackSize;
        }

        private static StackBaselineCatalog BuildBaselineCatalog(
            IList<ShapeSetWrite> items)
        {
            StackBaselineCatalog catalog =
                new StackBaselineCatalog();
            foreach (ShapeSetWrite item in items)
            {
                if (item == null || item.BaseDocument == null)
                    throw new InvalidDataException(
                        "A stack-size baseline document is missing.");
                AddBlockBaselines(
                    catalog,
                    item.BaseDocument.NormalizedText,
                    item.State == null
                        ? "shape set" : item.State.RelativePath);
            }
            return catalog;
        }

        private static void AddBlockBaselines(
            StackBaselineCatalog catalog, string text,
            string relativePath)
        {
            object parsed = new JavaScriptSerializer
            {
                MaxJsonLength = Int32.MaxValue
            }.DeserializeObject(text);
            Dictionary<string, object> root =
                parsed as Dictionary<string, object>;
            object listValue;
            object[] blocks;
            if (root == null ||
                !root.TryGetValue("blockList", out listValue) ||
                (blocks = listValue as object[]) == null)
                return;

            foreach (object value in blocks)
            {
                Dictionary<string, object> block =
                    value as Dictionary<string, object>;
                object uuidValue;
                if (block == null ||
                    !block.TryGetValue("uuid", out uuidValue))
                    continue;
                string uuid = Convert.ToString(
                    uuidValue, CultureInfo.InvariantCulture);
                if (String.IsNullOrWhiteSpace(uuid) ||
                    ExcludedCustomUuids.Contains(uuid))
                    continue;

                int stack = DefaultBlockStackSize;
                object stackValue;
                if (block.TryGetValue("stackSize", out stackValue))
                {
                    string raw = Convert.ToString(
                        stackValue, CultureInfo.InvariantCulture);
                    if (!Int32.TryParse(
                            raw, NumberStyles.None,
                            CultureInfo.InvariantCulture, out stack) ||
                        stack < 1 || stack > MaximumStackSize)
                    {
                        throw new InvalidDataException(
                            relativePath +
                            " contains an invalid block stackSize.");
                    }
                }

                int existing;
                if (catalog.BlockStacks.TryGetValue(
                        uuid, out existing) && existing != stack)
                {
                    throw new InvalidDataException(
                        "Registered vanilla block " + uuid +
                        " has conflicting stack-size baselines.");
                }
                catalog.BlockStacks[uuid] = stack;
            }
        }

        private static string CategoryFor(
            string family, string listName,
            Dictionary<string, object> entry)
        {
            if (String.Equals(
                listName, "blockList",
                StringComparison.Ordinal) ||
                String.Equals(
                    listName, "wedgeList",
                    StringComparison.Ordinal) ||
                String.Equals(
                    family, "blocks",
                    StringComparison.OrdinalIgnoreCase))
                return "blocks";
            if (String.Equals(
                    family, "consumable",
                    StringComparison.OrdinalIgnoreCase) ||
                String.Equals(
                    family, "plantables",
                    StringComparison.OrdinalIgnoreCase) ||
                HasTruthyProperty(entry, "consumable") ||
                entry.ContainsKey("edible") ||
                entry.ContainsKey("plantable"))
                return "consumables";
            if (InteractiveFamilies.Contains(family))
                return "interactives";
            return "parts";
        }

        private static int MultiplierFor(
            CustomStackSizeSettings settings, string category)
        {
            if (!settings.SeparateCategories)
                return settings.GlobalMultiplier;
            if (category == "blocks")
                return settings.BlockMultiplier;
            if (category == "interactives")
                return settings.InteractiveMultiplier;
            if (category == "consumables")
                return settings.ConsumableMultiplier;
            return settings.PartMultiplier;
        }

        private static void CountCategory(
            TransformSummary summary, string category)
        {
            if (category == "blocks") summary.Blocks++;
            else if (category == "interactives") summary.Interactives++;
            else if (category == "consumables") summary.Consumables++;
            else summary.Parts++;
        }

        private static bool HasTruthyProperty(
            Dictionary<string, object> entry, string name)
        {
            object value;
            return entry.TryGetValue(name, out value) &&
                value is bool && (bool)value;
        }

        private static PropertyLocation FindProperty(
            string text, int objectStart, int objectEnd,
            string propertyName)
        {
            int depth = 0;
            int index = objectStart;
            while (index <= objectEnd)
            {
                char character = text[index];
                if (character == '"')
                {
                    int stringEnd = SkipString(text, index);
                    if (depth == 1)
                    {
                        string rawName = text.Substring(
                            index + 1, stringEnd - index - 1);
                        int colon = SkipWhitespace(
                            text, stringEnd + 1);
                        if (colon <= objectEnd && text[colon] == ':' &&
                            String.Equals(
                                rawName, propertyName,
                                StringComparison.Ordinal))
                        {
                            return new PropertyLocation
                            {
                                NameStart = index,
                                ValueStart = SkipWhitespace(
                                    text, colon + 1)
                            };
                        }
                    }
                    index = stringEnd + 1;
                    continue;
                }
                if (character == '{' || character == '[')
                    depth++;
                else if (character == '}' || character == ']')
                    depth--;
                index++;
            }
            return null;
        }

        private static int ReadIntegerEnd(
            string text, int start, int limit)
        {
            int index = start;
            if (index <= limit && text[index] == '-')
                index++;
            int digits = index;
            while (index <= limit && Char.IsDigit(text[index]))
                index++;
            if (index == digits)
                return -1;
            int tail = SkipWhitespace(text, index);
            if (tail <= limit &&
                text[tail] != ',' && text[tail] != '}')
                return -1;
            return index;
        }

        private static int FindMatching(
            string text, int start, char open, char close)
        {
            int depth = 0;
            for (int index = start; index < text.Length; index++)
            {
                char character = text[index];
                if (character == '"')
                {
                    index = SkipString(text, index);
                    continue;
                }
                if (character == open)
                    depth++;
                else if (character == close && --depth == 0)
                    return index;
            }
            throw new InvalidDataException(
                "A shape-set JSON container is incomplete.");
        }

        private static int SkipString(string text, int start)
        {
            bool escape = false;
            for (int index = start + 1;
                index < text.Length; index++)
            {
                char character = text[index];
                if (escape)
                    escape = false;
                else if (character == '\\')
                    escape = true;
                else if (character == '"')
                    return index;
            }
            throw new InvalidDataException(
                "A shape-set JSON string is incomplete.");
        }

        private static int SkipWhitespace(string text, int index)
        {
            while (index < text.Length &&
                Char.IsWhiteSpace(text[index]))
                index++;
            return index;
        }

        private static int SkipWhitespaceAndCommas(
            string text, int index, int limit)
        {
            while (index < limit &&
                (Char.IsWhiteSpace(text[index]) ||
                 text[index] == ','))
                index++;
            return index;
        }

        private static LuaTextDocument ReadDocument(
            string path, byte[] bytes)
        {
            bool hasBom = bytes.Length >= 3 &&
                bytes[0] == 0xEF && bytes[1] == 0xBB &&
                bytes[2] == 0xBF;
            int offset = hasBom ? 3 : 0;
            string text = new UTF8Encoding(false, true).GetString(
                bytes, offset, bytes.Length - offset);
            int crlf = Regex.Matches(text, "\r\n").Count;
            int loneLf = Regex.Matches(text, "(?<!\r)\n").Count;
            int loneCr = Regex.Matches(text, "\r(?!\n)").Count;
            bool mixed = loneCr > 0 ||
                crlf > 0 && loneLf > 0;
            string newline = crlf > 0 &&
                loneLf == 0 && loneCr == 0
                ? "\r\n" : "\n";
            string normalized = text.Replace("\r\n", "\n")
                .Replace("\r", "\n");
            LuaTextDocument document = new LuaTextDocument
            {
                Path = path,
                OriginalBytes = bytes,
                NormalizedText = normalized,
                Newline = newline,
                HasBom = hasBom,
                MixedNewlines = mixed,
                OriginalHash = AdaptivePatchSupport.Sha256(bytes)
            };
            AdaptivePatchSupport.RequireAdaptiveFormat(
                document, Path.GetFileName(path));
            return document;
        }

        private static string ShapeSetFamily(string path)
        {
            string stem = Path.GetFileNameWithoutExtension(path)
                .ToLowerInvariant();
            string[] suffixes =
            {
                "_survivalobject", "_challenge", "_creative",
                "_shared", "_blueprint", "_upgradeable"
            };
            foreach (string suffix in suffixes)
                if (stem.EndsWith(
                    suffix, StringComparison.Ordinal))
                    stem = stem.Substring(
                        0, stem.Length - suffix.Length);
            if (stem.StartsWith(
                "interactive", StringComparison.Ordinal))
                return "interactive";
            if (stem.StartsWith(
                    "blocks", StringComparison.Ordinal) ||
                stem.StartsWith(
                    "wedges", StringComparison.Ordinal))
                return "blocks";
            if (stem.StartsWith(
                "consumable", StringComparison.Ordinal))
                return "consumable";
            if (stem.StartsWith(
                "harvests", StringComparison.Ordinal))
                return "harvests";
            if (stem.StartsWith(
                "plantables", StringComparison.Ordinal))
                return "plantables";
            if (stem.StartsWith(
                "resource", StringComparison.Ordinal))
                return "resource";
            return stem;
        }

        private static CustomStackSizeSettings ResolveSettings(
            CustomStackSizeSettings settings)
        {
            if (!PatchHelperProtocol.IsValidStackSettings(
                PatchHelperProtocol.CustomStackSizes,
                true, settings))
                throw new ArgumentException(
                    "Stack multipliers must be whole numbers from 1 to 20.",
                    "settings");
            CustomStackSizeSettings value = CloneSettings(settings);
            if (!value.SeparateCategories)
            {
                value.BlockMultiplier = value.GlobalMultiplier;
                value.InteractiveMultiplier = value.GlobalMultiplier;
                value.PartMultiplier = value.GlobalMultiplier;
                value.ConsumableMultiplier = value.GlobalMultiplier;
            }
            return value;
        }

        private static CustomStackSizeSettings ReadInstalledSettingsOrDefault()
        {
            AdaptivePatchReceipt receipt =
                AdaptivePatchSupport.LoadReceipt(ModKey);
            CustomStackSizeSettings settings;
            return receipt != null && TryReadSettings(
                receipt.Configuration, out settings) &&
                !IsLegacyNoOpReceipt(receipt, settings)
                ? settings : DefaultSettings();
        }

        private static bool IsLegacyNoOpReceipt(
            AdaptivePatchReceipt receipt,
            CustomStackSizeSettings settings)
        {
            if (receipt == null || receipt.Files == null ||
                receipt.Files.Count != 0 || settings == null)
                return false;
            bool supportedLegacy = String.Equals(
                    receipt.DefinitionVersion, LegacyDefinitionVersion,
                    StringComparison.Ordinal) ||
                String.Equals(
                    receipt.DefinitionVersion, LegacyDefinitionVersion2,
                    StringComparison.Ordinal) ||
                String.Equals(
                    receipt.DefinitionVersion, LegacyDefinitionVersion3,
                    StringComparison.Ordinal);
            return supportedLegacy &&
                !settings.SeparateCategories &&
                settings.GlobalMultiplier == 1 &&
                settings.BlockMultiplier == 1 &&
                settings.InteractiveMultiplier == 1 &&
                settings.PartMultiplier == 1 &&
                settings.ConsumableMultiplier == 1;
        }

        private static CustomStackSizeSettings DefaultSettings()
        {
            return new CustomStackSizeSettings
            {
                SeparateCategories = false,
                GlobalMultiplier = 5,
                BlockMultiplier = 5,
                InteractiveMultiplier = 5,
                PartMultiplier = 5,
                ConsumableMultiplier = 5
            };
        }

        private static CustomStackSizeSettings CloneSettings(
            CustomStackSizeSettings settings)
        {
            if (settings == null)
                return DefaultSettings();
            return new CustomStackSizeSettings
            {
                SeparateCategories = settings.SeparateCategories,
                GlobalMultiplier = settings.GlobalMultiplier,
                BlockMultiplier = settings.BlockMultiplier,
                InteractiveMultiplier = settings.InteractiveMultiplier,
                PartMultiplier = settings.PartMultiplier,
                ConsumableMultiplier = settings.ConsumableMultiplier
            };
        }

        private static string WriteSettings(
            CustomStackSizeSettings settings)
        {
            return String.Join("|", new[]
            {
                settings.SeparateCategories ? "1" : "0",
                settings.GlobalMultiplier.ToString(
                    CultureInfo.InvariantCulture),
                settings.BlockMultiplier.ToString(
                    CultureInfo.InvariantCulture),
                settings.InteractiveMultiplier.ToString(
                    CultureInfo.InvariantCulture),
                settings.PartMultiplier.ToString(
                    CultureInfo.InvariantCulture),
                settings.ConsumableMultiplier.ToString(
                    CultureInfo.InvariantCulture)
            });
        }

        private static bool TryReadSettings(
            string value, out CustomStackSizeSettings settings)
        {
            settings = null;
            string[] pieces = (value ?? "").Split('|');
            int global;
            int blocks;
            int interactives;
            int parts;
            int consumables;
            if (pieces.Length != 6 ||
                pieces[0] != "0" && pieces[0] != "1" ||
                !Int32.TryParse(pieces[1],
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out global) ||
                !Int32.TryParse(pieces[2],
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out blocks) ||
                !Int32.TryParse(pieces[3],
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out interactives) ||
                !Int32.TryParse(pieces[4],
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out parts) ||
                !Int32.TryParse(pieces[5],
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out consumables))
                return false;
            CustomStackSizeSettings candidate =
                new CustomStackSizeSettings
                {
                    SeparateCategories = pieces[0] == "1",
                    GlobalMultiplier = global,
                    BlockMultiplier = blocks,
                    InteractiveMultiplier = interactives,
                    PartMultiplier = parts,
                    ConsumableMultiplier = consumables
                };
            if (!PatchHelperProtocol.IsValidStackSettings(
                PatchHelperProtocol.CustomStackSizes,
                true, candidate))
                return false;
            settings = ResolveSettings(candidate);
            return true;
        }

        private static ShapeSetState FindState(
            IList<ShapeSetState> states, string relativePath)
        {
            foreach (ShapeSetState state in states)
                if (String.Equals(
                    state.RelativePath, relativePath,
                    StringComparison.OrdinalIgnoreCase))
                    return state;
            return null;
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (Object.ReferenceEquals(left, right))
                return true;
            if (left == null || right == null ||
                left.Length != right.Length)
                return false;
            for (int index = 0; index < left.Length; index++)
                if (left[index] != right[index])
                    return false;
            return true;
        }

        private static void FillGameIdentity(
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
        }

        private static string RelativeToGamePath(string path)
        {
            string gamePath = GamePatchService.FindGameInstall();
            if (String.IsNullOrEmpty(gamePath))
                return path;
            string root = Path.GetFullPath(gamePath)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(path);
            return full.StartsWith(
                root, StringComparison.OrdinalIgnoreCase)
                ? full.Substring(root.Length)
                : path;
        }

        private static GamePatchResult NewResult()
        {
            return new GamePatchResult
            {
                StackSettings = DefaultSettings(),
                Changes = new List<string>()
            };
        }

        private static GamePatchResult Failure(string message)
        {
            return new GamePatchResult
            {
                Success = false,
                Error = message,
                StackSettings = DefaultSettings(),
                Changes = new List<string>()
            };
        }
    }
}
