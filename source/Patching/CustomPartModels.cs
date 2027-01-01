using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace RaidRescue
{
    // One allow-list drives staging, inspection, repair and removal. Never
    // enumerate the user's game directory to decide which files we own.
    internal static class CustomPartModels
    {
        private const string Resources = "RaidRescue.Models.";
        // Exact files from the first local Blender build. An installation
        // can be partial after Steam maintenance. Check each resource by
        // family and name so unrelated or user-edited files stay protected.
        private static readonly Dictionary<string, string> PreviousModels =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
                // 2.16.1 panels and the first 2.17.0 exports used the wrong FBX axes.
                { "Aero.WingAngled15_lod.fbx", "B0667521679422C58984CB8BB157D1B072DD63BBA2DFD0F112F7DC9484EC4CD2" },
                { "Aero.WingAngled15.fbx", "4AC46CE75D74C8688779D6158346892AB5925F04EFC459B2B87C5EE4B0EB1DCE" },
                { "Aero.WingAngled30_lod.fbx", "400171D852502ECD80408F8EC15D2BDF3F640465BBB9DFAC11788B5C8ABDF28F" },
                { "Aero.WingAngled30.fbx", "C059DC5C7C433A84FFF96D5BCE7B94E80E26CB21005F492B500E370A2E052784" },
                { "Aero.WingAngled45_lod.fbx", "16BCE104DABF131D691B776CF04ED7922505DB08DA397B1DA47ED77A2147A791" },
                { "Aero.WingAngled45.fbx", "C6FA1B26FC8C3897495BBB94F1DA0D47DF06908C950E6DA0D20E1930F269B524" },
                { "Aero.WingHighLift1_lod.fbx", "CDBEF7D01504BCE5A4ABEF27B87B92A4DA953232EB9F9B22A6861787C1868383" },
                { "Aero.WingHighLift1.fbx", "DF34D780C9FA0E586EAD16AB56C6BFD03166853D6E668E8D6B5962F1FA4476AA" },
                { "Aero.WingHighLift2_lod.fbx", "3ED66A8383F8CE21CCF66BC1B6894133080633BD5FC48B7E326FE3581BC315EE" },
                { "Aero.WingHighLift2.fbx", "1F190FA5969DA423976BE6C74E4120C1C7991BBE67785D77D6D02AA3F8944499" },
                { "Aero.WingHighLift4_lod.fbx", "E0B0915CC35C9E7EA0F967900D7A212DA4869EA6D57A147F541712330734E085" },
                { "Aero.WingHighLift4.fbx", "2F489987E9734E579B2EA364224DDFB3F36DBACB6AD957DF6CA0F55A0CC2174F" },
                { "Aero.WingHighLift6_lod.fbx", "BE9D075CD3FDFE4FB9AB51AD46E2DA63DE0D819B8831FA8EDBAFD929F1487E18" },
                { "Aero.WingHighLift6.fbx", "730A3D448A89553ABDC0A1A99D8EC560865E0840E927526C9E87B75950727C79" },
                { "Aero.WingStandard1_lod.fbx", "093CE3061CA7857116473E427880CE029E624F37617C8E638FF079E95CDD6F44" },
                { "Aero.WingStandard1.fbx", "3BF0359248A075866C47B56EC6F86E92A58F1021817E2B404E6EDAA88EB5A746" },
                { "Aero.WingStandard2_lod.fbx", "507782873BCD7F8A1ADF1A983AEA1259E1AEC9E70950EA19C016DFBAD7E76030" },
                { "Aero.WingStandard2.fbx", "B46AE8DE1F45E539153D9FACA78F219205142850DEBCD70678B9767FC2E8279C" },
                { "Aero.WingStandard4_lod.fbx", "08DBC711951FCE38E351228F36C087A6FE76E8E3FA79871F694ED7320BB29683" },
                { "Aero.WingStandard4.fbx", "E1A8A609F8E1DF26A427235E95709BBFD75621B654FAC9EEC157B0F040756BC8" },
                { "Aero.WingStandard6_lod.fbx", "2ABAD96F3046FF92FAC1F08ADFB6D92B23D1EED58A15DC19C99CDBD7C32A2223" },
                { "Aero.WingStandard6.fbx", "E0DFEE249C89F590F1785721EF48D3C4C63C1A45E3882213B2C2479553AF7A71" },
                { "Aero.WingSymmetric1_lod.fbx", "0A3D80B5453F261B4FF16CBCF1C4F56118E3C3C035084A0E78137EAF832C53D6" },
                { "Aero.WingSymmetric1.fbx", "C4AD5A9B01D9702EAAFD83189AD99D8D342BF1FF708FED6EFFBED6883FE5FAA9" },
                { "Aero.WingSymmetric2_lod.fbx", "655D3C91786F355680535774D8456C1455DC287292892E0365671DAD04CA0717" },
                { "Aero.WingSymmetric2.fbx", "E79A0D7FD101A4E96F38F01E5E1B0B84DE73C337E1DEA771CB213D30E2BDA6F1" },
                { "Aero.WingSymmetric4_lod.fbx", "93094E2CE2EA8774275FC10AF5193B7FB57621C970901B48CBFEE4F2285F6215" },
                { "Aero.WingSymmetric4.fbx", "2443DCAE4043DA4922ECB1DB2920B9FFFC6C280E42A7932BD3099DA08321DACD" },
                { "Aero.WingSymmetric6_lod.fbx", "7FA1FC2F687C68AA7F654D226D0486A2D40F51A79F76DBEF7AF2DEB1DE6B1ED2" },
                { "Aero.WingSymmetric6.fbx", "5CB822DD41DCE9DA8F643404847B30D88FD3B8F4BEDE588D526899E4BB5C77A9" },
                // Verified side-outlet machines, definitions 1 and 2.
                { "Portable.MiniPortExtended.rend", "B77AA56F0AC4F45E1B456E7A302DA7FA2940AC3589ECFD5181B2B538B94E4710" },
                { "Portable.MiniPortRetracted.rend", "CE90CDB49CF2B79E211B354B5AF7220CB8597BCB29C1A85D1DD75F893DF3D41C" },
                { "Portable.MiniRefinebot_finish.dae", "3B3FD14763F4065FC0C568306CE5FB51B8E3B39EF35B29B4B74B7D875C823515" },
                { "Portable.MiniRefinebot_lod.dae", "FA8A4B8039D13ED47FFF7A3DCDE61A060251C071BDD7FDD4138A16C14E795D36" },
                { "Portable.MiniRefinebot_start.dae", "9EFB17EC9E1FC2A88C1E2EA5D31DDB40416CB579C34BE537DB778F6784C9C166" },
                { "Portable.MiniRefinebot_unpack.dae", "5AEE68BCE189712DCABF784819E1FC1BC44C9E445F5A7B762ABC2ED142A62B83" },
                { "Portable.MiniRefinebot_use.dae", "BEE6EA917E5CAF293761EA29135490FA23B81555D34348C49322612E74E6DA08" },
                { "Portable.MiniRefinebot.dae", "F8062FBF225960819FE69EE55D65E3A4C57885CF1C3D20DEF20268D2506B0172" },
                { "Portable.MiniRefinebot.rend", "667EC086B1E450252BEF4EB9130E5B31D2F5412FA675429C8EF8DCCD31098B10" },
                { "Portable.MiniResourceCollector_lod.fbx", "DA28CC3BE7C764D0433D015887F35EA0B11A5B945CD807F4AAE902C6C73229AE" },
                { "Portable.MiniResourceCollector.fbx", "CBCEFB3DCB80F4CBE12E45F66524A3EE8C12E6E9DA4A39BF074F60D38E4FE402" },
                { "Portable.MiniResourceCollector.rend", "C87FB372F65D43819929E787FA9781AE7C10FB32D64E3FD9E541B1474B6149A0" },
                { "Portable.Portable_asg.tga", "0BE7FB40D9F38A106D8303AF8E011AFFAD7B5726445CABD8F4AB8276195308EE" },
                { "Portable.Portable_dif.tga", "4C30D488268C52C00CE67532330D49C9323D37F1FDF59EF74DF44E9E52433496" },
                { "Portable.Portable_nor.tga", "A59F08FC444C9364BCCC6050B33F32351DE13AB03666758E59AB25F513FA489C" },
            { "Grove.Grove_asg.tga", "5BD1055F9668B5EDC86A54C1FB3E9BB1A8AFE698FD559BC352B0261069C28674" },
            { "Grove.Grove_dif.tga", "B621ECA8FDFF4366C5AA639A3344E7D5F7FD49B766495A5E7754A13CA0B34D6C" },
            { "Grove.Grove_nor.tga", "4AA59D4FC1BA0C44306D8191BCBE02B028AA16CCEAD1607E14C238DF7378BA41" },
            { "Grove.Large_lod.fbx", "B1078FB129F2E37F07E7B66A7458BCA3333030FA356B7CB2B4024F9A9C4BB440" },
            { "Grove.Large.fbx", "A9E4DC1D44B40F9E5405C658FB627587E9E06F39F82A133BB7E36A6E449B2CFB" },
            { "Grove.Large.rend", "AD73AA06F1995E84161F652DCE2A723AFF74B8860AE57669DAA9543574720F11" },
            { "Grove.LargeFp.dae", "82ACDB2180D2E788A9B35CCD8FC209D8C3F29A964396A8D39A3A47AAF32C9350" },
            { "Grove.LargeFp.rend", "86B40179346D953C61A5405F9E35F72CC140ADC6F9151109840760BCEC6C4AF0" },
            { "Grove.LargeTp.dae", "E78B9C7F77B96FFF2FD91065875C3E1AF63645B4B578518109C0106D99D2062D" },
            { "Grove.LargeTp.rend", "2E6271AB3D3C90CF59C0DD8E4259DFA28B422EBEF3A01A29AE7D1FBF11B37958" },
            { "Grove.Medium_lod.fbx", "D702A6C7070E0ABD8B91EF9881650606C7B9A524E75A0FECA3212227BE080BFC" },
            { "Grove.Medium.fbx", "2364BE1ECC3C6092E2E01456648315B9F6238E6B9BCE4ED9AF1950F1A646EA3B" },
            { "Grove.Medium.rend", "659BBE8FA05B6F09FEA45110135164D03664439ECFD275976D5D8D6E4DE870E3" },
            { "Grove.MediumFp.dae", "B17488862FC5BA34B23C31591055DCB93DA4FB2EA647137F24E228C258318737" },
            { "Grove.MediumFp.rend", "B5CCCC0B47EB5FCC96C5671C9962DDAA8C73143F61364D49EFB1EEA26D8F39F5" },
            { "Grove.MediumTp.dae", "6C2DE33325828536679D9579D5044093D74615E45E49B7EBE5651B43A0F27D5A" },
            { "Grove.MediumTp.rend", "C78CDD0E4D9470113B58B9F67EB0FD2032119B8CC6950466D5E31D1389F1D79B" },
            { "Grove.Pine_lod.fbx", "CA3FB631A7CE1F24C21A0B52542062FA0DE8FBBB704D1FE8EED51C390E04E2A3" },
            { "Grove.Pine.fbx", "59ED884BA4C9171205D2EB2CC42897B496D637C61F3E3D61CFBAF4E1B074CE1A" },
            { "Grove.Pine.rend", "774FE507722C19AEC6AC5B5215103CC2BE1F3F022E222D4CC88726AEDE99D777" },
            { "Grove.PineFp.dae", "71E636FF7B7FCF96D2B4B3E7146C167FABCC22E13A3BC87121F31ABF4C334537" },
            { "Grove.PineFp.rend", "FAEFE557752D88F6A7DE61A79578CF39A8863D48DB96A49D8337C8CA419F138A" },
            { "Grove.PineTp.dae", "CDBC997A82B4962035BB04258B7B510F703050FAA033AC67E9988EA104A7DE42" },
            { "Grove.PineTp.rend", "72F1863BD7BFB486B28F43B2F86C72BCFBD1F60AFB6AB5146F5D8829EDEF6806" },
            { "Grove.Small_lod.fbx", "00E0C82E6D5003135AD7DB1E709CF1C45DBE38985CB600877079FFDE7332D4B5" },
            { "Grove.Small.fbx", "E91D9A09957A20C1534B05FE99C089C2125ECF46045C1289F6BDD512FD1CF09F" },
            { "Grove.Small.rend", "1486E6B9451FDBABDAFD6B2AF8693410AA1CC9457D5F90153B443DE48A9A2A81" },
            { "Grove.SmallFp.dae", "940A0B0B83D98757D6CC132284AEB27D016C637844CEB62E81CCDA7B788D5BDC" },
            { "Grove.SmallFp.rend", "DA2BCB88722138307A36E3DA40F66C03FE205FC48646E2FEB2C97A3BF967A466" },
            { "Grove.SmallTp.dae", "D5C399C73334E34DD504A400C00B55C83D76856F2DD6D15B18113E17335FAC80" },
            { "Grove.SmallTp.rend", "FA2CE8C240596EBE34FCC477C51755A9B8AD3BC7EC3D45A72A3793277166577D" },
            { "Network.Network_asg.tga", "039C88835DF72BFEFC56E67F14616EAC7E06F06585FE4E45F3C20C04DB154397" },
            { "Network.Network_dif.tga", "68FBADD73C840671562FA7549D67C762CD6093DDE80144A1DEE6BC747A1B29DA" },
            { "Network.Network_lod.fbx", "03B75CC8B9836EC64916B7B434805E5B27625D1117940B501D59C9D22E75F6AE" },
            { "Network.Network_nor.tga", "8E66BAB195AC84D3622E19F2F22BD10C69EBCC2D0C5D7FE151677A2AA6C7F5F3" },
            { "Network.Network.fbx", "12DDF5E3F105FD5BD2BEDBD4F75213922BDECF4D2FB88852C26986ABFDD0E8BB" },
            { "Network.Network.rend", "79B91D1B2DF801CCA9C74FB0ECE5E90F0727EE647B9AB01D595791CCE2532DFE" },
            { "Radar.Radar_asg.tga", "6749FDD0CBF1790B6D6823CE3745730FD8E954FD098069081A7D2DB4D0E46A57" },
            { "Radar.Radar_dif.tga", "8E93491C99BFA5D8CFBA241ADD5F90B9C90E5892651B1EAFFE17DCB7AA1A7D8D" },
            { "Radar.Radar_lod_pose0.fbx", "71387823D68EB475083BC06516D889E5324721C577B73AEF41F6C4F9E0045983" },
            { "Radar.Radar_lod.fbx", "EF7D709BBE1431EE5863D7872C2123C1194FA7A4FB46DD544084B7ED479816BA" },
            { "Radar.Radar_nor.tga", "22BDFBFAC419985692A470519D1BB5BE62A23696353571671350B2E5D63AC408" },
            { "Radar.Radar_pose0.fbx", "12A7B433429F3985F1586E902A68D8E6A1284496A2A122C9404F1A18A16A83B3" },
            { "Radar.Radar.fbx", "B9C8A4B4B95BEEFACD34278B81D51DAAD11FF5A6CACFB1032F5FA965FC2DC7CA" },
            { "Radar.Sweep_asg.tga", "D895B99B6A9E37AFCEF756B0B4AC36B369508FAD66FBE161BC89B43CE028D6AE" },
            { "Radar.Sweep_dif.tga", "96EE567EDA07FC99CBE5947642AB61926BC935AFFD7742780D27565ED29D2C2B" },
            { "Wireless.Wireless_asg.tga", "9C64D641CEFF0E712AE9E629A7870DBB4D4ED1D2D82CBF477A2935FA70B5C1A7" },
            { "Wireless.Wireless_dif.tga", "BE0385BB586BD8B7CF2A56248ED6A687AC0204CDB087E4E7DA9D1B262C75E2DF" },
            { "Wireless.Wireless_lod.fbx", "17AA6F3903B01BFAA5803C66EBB6D922E0782506AAC359907830057EE01EC0ED" },
            { "Wireless.Wireless_nor.tga", "78C953AD7B3F30BE00C50E03760B02AAFB5177C8B5ED2DC741A1CE39E5380D96" },
            { "Wireless.Wireless.fbx", "1688C919DD46B6BD082A9BA0A54A59CB43E74A8A269CC69FB42A09F0C4A32235" },
            { "Wireless.Wireless.rend", "BFC4EA4EC1316DE3F546C0766DF0C5A65AF02C0B0DE0D5FC74F18251424F80E7" },
        };

        // Definition 3 introduced the rear outlet. Only these three shared
        // body textures changed in definition 4. The connector has its own maps.
        private static readonly Dictionary<string, string> PortableV3 =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Portable.Portable_asg.tga", "058452219AEBDCC393C424FEE4C0E5B0B1DD0665A2C9BAFE69B445DA787FAA81" },
            { "Portable.Portable_dif.tga", "409C7DD2566A843DAB7969F2525C322337F7D535355F7EC1357C35B251D2F748" },
            { "Portable.Portable_nor.tga", "4EB2A5894391D86E5AA90F4AF17D457AED201C10229532E1C2CF67986DC91801" }
        };

        // The second build used a circular detector and two custom logistics
        // models. Keep only fingerprints for safe updates. Both logistics
        // parts now use the original installed game renderables.
        private static readonly Dictionary<string, string> SecondBuild =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Network.Network_asg.tga", "6F37589632B20770C4DD07B90112B9FF1685B60E2A5539CDFF85EB6F945D1588" },
            { "Network.Network_dif.tga", "C5016781D2EB3D112B0449D185607FBF47D5A4371F5B744565452FBF756E8241" },
            { "Network.Network_lod.fbx", "1FE0B96CDD0FFD8CE7FB89ABC2F96B859BD1285BFFFA9BD4584317FBF39B7FA0" },
            { "Network.Network_nor.tga", "AD3F0E792EA91443D5539CAF89E68410C4055AE10EA4D227C1E4D9C273A4EE45" },
            { "Network.Network.fbx", "849AF02545D9ECDF1F95B05BE3E1442F70E9FA67A1B8FB09FC0B70ED671AA79C" },
            { "Network.Network.rend", "3D366A77F6F36054361C9C00EB1485DC486C8E53AB24C1D8540CABF5E9E37E56" },
            { "Radar.Radar_asg.tga", "480B68307B6D2C8726BF6D4D4F3FB49AECDF3AF3B1E7ADB36276CD681B4C731D" },
            { "Radar.Radar_dif.tga", "743D77BAC1892FD5E7D61266D1F5D080D9C48830211DCD24949302C295E6CF5B" },
            { "Radar.Radar_lod_pose0.fbx", "C96526135AA6AEFEBFD28CC9615AA879FA14A37D0D88C58E7F70CBBC3A161506" },
            { "Radar.Radar_lod.fbx", "370F151B55D1AC8042C6C37F5BEDA31834084293DECB20D204913785DEE5663A" },
            { "Radar.Radar_nor.tga", "4D54B418AB827B95144DD151548793C5D350471D67199FFFF4A0B7AED2E9B13C" },
            { "Radar.Radar_pose0.fbx", "C758BF2D69D42291E4A9E78F6A3F4AA0AB517005717751D7EC6BEEB5AEA22AB5" },
            { "Radar.Radar.fbx", "F35FCE6AF3B28E7CEA52B80B601C8F235F13C2379060C3FB01BCD07BFA509AF3" },
            { "Radar.Sweep_asg.tga", "44123E3668DF3252CE8376690128C6C0FDAAA59A42D62DCDCAE3DC0657D0BBC7" },
            { "Radar.Sweep_dif.tga", "86B36C3B3D9927E229C2C1B963F087EB6D95FFDD1225E958B59EB2826317B528" },
            { "Wireless.Wireless_asg.tga", "2989F10E967B91907D3875B4BE00533BFE42D1A76685C0A9EA25547330F6A16A" },
            { "Wireless.Wireless_dif.tga", "E91D140EA3C5A4474A024EB4B6B4AFDC44CD52D4DB149040D8FDE20D5F8691B3" },
            { "Wireless.Wireless_lod.fbx", "24877EB300D0FB2CEA99CBB0DE34A1B70F6C5AFC0B72C8BA8507E6C47E2838D5" },
            { "Wireless.Wireless_nor.tga", "25F34327E339DED1007D871AE46F5A5C8BD5013646D2375DDAB1A6740A300CC1" },
            { "Wireless.Wireless.fbx", "5FEAB8531609C9CEBA0D1F55EA5B71AE3E922BF9C4B00C57ED40EDB75134688E" },
            { "Wireless.Wireless.rend", "B179EF08D64A77FB347B00DB382C8582310301AF9B9A0F692469D66E9660704B" },
        };

        // The first upright-fin preview was available in the local build
        // before the final casting and lens changes. Its .rend is unchanged.
        private static readonly Dictionary<string, string> DetectorPreview =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Radar.Radar_asg.tga", "E89F1FE1F810434CD6B911EBEE8EFA2D644647C201664183053D62BD65F3024F" },
            { "Radar.Radar_dif.tga", "93E22BBA28196252B1183D44E7B6B6036CA4E6C78EA383505B34E02214904C8A" },
            { "Radar.Radar_lod_pose0.fbx", "E159AF2E9FC11CD8A53DDFA004139EFB77879FA06B3A9C3B6D0F8BDF6EB26B6F" },
            { "Radar.Radar_lod.fbx", "F5B3AB52A8BE4B0B8298B3892833F4EFC92E81DAD8266CDE16E09C36A4DD8DCD" },
            { "Radar.Radar_nor.tga", "EB8FCA7072C95A8CFDFCE22908ACF1CBEA45FA875ABF68C4BC7EFDC09F02823A" },
            { "Radar.Radar_pose0.fbx", "7374B0D1CF46E03854521E30C1D8FB1D61EF87022D8BE54475513A1DDD31D2F1" },
            { "Radar.Radar.fbx", "A596B8C84425C90F2AABF97C7EEFBB1B307012F35DBC3908934357BD09D518F9" },
            { "Radar.Sweep_asg.tga", "8CE57DFA853BEB7C566E8405E4B58B66F2868A0E2C569CA2787B815F4653D786" },
            { "Radar.Sweep_dif.tga", "EAF9B87817436655FAA0F56EAF976757C76B931D7EF4D40FFF6C54B6825B1E57" },
        };

        // Definition 40 used the full-height plant in first person. Only these
        // four meshes changed. Keep accepting the exact earlier exports when
        // upgrading a complete installation or repairing a partial one.
        private static readonly Dictionary<string, string> FullHeightCarriers =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Grove.SmallFp.dae", "0E34E284DAA9B8F74FEB2624CBC39A7396864EA48F4CDB690050467D953B4501" },
            { "Grove.MediumFp.dae", "4CF55589739042F7112DFFF7979510346EA7A164D16FB80FB6F1D844A70BFDFD" },
            { "Grove.PineFp.dae", "CAD31CB955EF9B381B08AC0F675B3588CF762B3CDBB063203513948982BBD4C3" },
            { "Grove.LargeFp.dae", "4B3CAAB5D454BBE1C1E962C69C3824764D207B0C7B852D7E4FB3FF4F5DC14980" },
        };

        // v40 and v41 shared the planter, bucket-rig TP models and atlas.
        // FullHeightCarriers above covers the four pre-v41 FP meshes.
        private static readonly Dictionary<string, string> PottedSaplings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Grove.Grove_asg.tga", "96C6932EAA482700FEBBA5D62DD45BDAAB9F61A4647A13DBE93BAD5FFD91CECA" },
            { "Grove.Grove_dif.tga", "ABD1C6A87731C7213F3B3421B08517E25E02088BD77252806B2AE544D1FD33B6" },
            { "Grove.Grove_nor.tga", "8D5E3295C2196470EFCDCBB08BBB0851A9D0A508AB44668CF064D7A2B3BB675A" },
            { "Grove.Large_lod.fbx", "4F6A56E7920BAB7EA9DD918429420B14C06EC41D454EFF5593F780D6CED9D590" },
            { "Grove.Large.fbx", "097737ACCE11FDE7EA9594AB9C6F8E2BC8F671628C4BE3B7AA1BD3F0216A00F4" },
            { "Grove.LargeFp.dae", "FE04CFAEF4011C22D3F8205C74393DDF1379AD2C1D030CA42793335B57106152" },
            { "Grove.LargeTp.dae", "9DD7229B9072F0E79BC163A3956E6EB01BBB927FC881822F583196F453B936EC" },
            { "Grove.Medium_lod.fbx", "4750B79A151EBFC6D0AC01D378963799DF390BA179DF71E00FB57CBD4C6F2ABC" },
            { "Grove.Medium.fbx", "32B2B5EB83ABD58066DCF703CE7D3826B8053D85853468A08801F59F55C867C1" },
            { "Grove.MediumFp.dae", "35E287BFA7C86D3B975F6A11FABA27190FD94781CF92B30208C067A5484D5476" },
            { "Grove.MediumTp.dae", "B3D5543B9EB391531A365823DBA1F3793048A9FB09C73C6A312C058D160F782B" },
            { "Grove.Pine_lod.fbx", "B526896286E24780D97FB00E162837224634C4F45E000F67DAA7041C3733324E" },
            { "Grove.Pine.fbx", "E2055C27E2850C3A021155090A6C251969C226A8283C4D8DFA7C6F6DA5BA944E" },
            { "Grove.PineFp.dae", "D590E3C1357F8A5C6DE5720DB310B32B254E2F863CE7B141F87370E110D09043" },
            { "Grove.PineTp.dae", "0879534D46C07FCF6420F0E4BAEC3123117EC2C7EB5DB4BC167454EB88B0CBAE" },
            { "Grove.Small_lod.fbx", "FCEB3CC9D65FAA505A4D0B655F86CDBEC87AB2AE8F64736773FFA6640444D748" },
            { "Grove.Small.fbx", "83AF4948FFFCFF8D89FCAA57152E91293CA0D6B58E42767E8EC34FB9710C4938" },
            { "Grove.SmallFp.dae", "94C02B922FC8EB65760E03CB06747855C60375D6E1DB3AE51217B245CA6810E4" },
            { "Grove.SmallTp.dae", "AE107DD25348F0F072EA57F224F071E3CECFDC558038BC28885557B15AB3E326" },
        };

        // Before definition 8, the Sweep and Housing FBX materials differed
        // only by name. Trust only the exact four affected detector meshes.
        private static readonly Dictionary<string, string> MergedDisplay =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Radar.Radar.fbx", "2273548BD7E3EFCEB6E2A6D2CAFA96CD50B01533931784CB233713972FAA0F7B" },
            { "Radar.Radar_lod.fbx", "6FDE4BDFEF796E6AEE977E43115338588146E1A13944B48715587667B22B5758" },
            { "Radar.Radar_pose0.fbx", "52AF3E5D2409D012BF7F4045D54EFC476F2044C117ACEA5B45B1467FDAB0CC91" },
            { "Radar.Radar_lod_pose0.fbx", "00290043B6DA4A068576FFA63D08BE47D4DD51AC76FE82D9FCDB8D204A420772" },
        };

        // Definition 8 had an eight-block placement grid. Only these four
        // meshes need the origin shift when the detector is fitted to five.
        private static readonly Dictionary<string, string> DetectorV8 =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Radar.Radar_lod_pose0.fbx", "9827A190DAB0CC1DFB99AF5F787445362603972E752BC59671F31985A9FCE4CF" },
            { "Radar.Radar_lod.fbx", "66622F93F7D7B9ECC13AD3E7CC30BCF6EE51492EC612FA34B4B3182B6095FDCD" },
            { "Radar.Radar_pose0.fbx", "354DB51607AFE01A1A580DE4101ABD1EE459A793D46482E450B44E881EF490B1" },
            { "Radar.Radar.fbx", "F8642DCA2CC606C3E4AB9ED42726180B081A6899ABA3718AFDED30A22773055C" },
        };

        private static readonly Dictionary<string, string> SaplingScriptsV42 =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "TreeSaplingHarvestable.lua", "E0BBE9CA1C84954BE7AB3468C2B338067089B2986003F93119F47AA505066B59" },
            { "TreeSaplingTool.lua", "90337FECCB33AD1598274E03358E4A824EE80F53A6DE02960433DEA1A92AA12E" },
            { "TreeSaplingVisual.generated.lua", "FC94AF726C7FD6F682245E1580070CEB40391850228DB2648E3F5B8075B95418" },
        };

        private static readonly Dictionary<string, string> BucketToolScripts =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "TreeSaplingTool.lua", "7AAC00BC3BFBDA8E5FAD2F583A92CF08E3BBEA2C467398CA286707E715FEE9BA" },
            { "TreeSaplingVisual.generated.lua", "8B0D46A1DA255EBD35F17CB0BE49C5DD2E6132F0B6694B908EE5487E5992F8A9" },
        };

        private static readonly Dictionary<string, string> Previous =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "TreeSaplingHeld.dae", "723F760B5C531DF8B9F13572F9A66AAA381EAE593194465B7078F4FDE7CCBBDB" },
            { "TreeSaplingHeld.fbx", "01301A5403AAE4050008736FF4BECEDCCBD1AB9DCA96DC2C8D30FF2D38F5BE11" },
            { "TreeSaplingHeld.rend", "4DD4014DA58D0AD82316EE6897ADA74C21BEECFF3F855739C8CC1EB40266D7CA" },
            { "TreeSaplingHeldFp.dae", "3947F8E884AF0CA7E5253B2B5D4DE0836800DF87A7BC13561B3727D9C420F5F2" },
            { "TreeSaplingHeldFp.fbx", "0563793EBDD23153C2171AB6CC1898027EA9AABCF2A608F7FDCCE5FC23BC5EAE" },
            { "TreeSaplingHeldFp.rend", "099A629555EA02BF954DBC5959951AEDEB6643A71135A5BA95E06001AC100D66" },
            { "TreeSaplingHeldTp.dae", "2CDE58089A62F95DC125CB7767C2B92ADA1227BA26B6434DF96252316EE6B020" },
            { "TreeSaplingHeldTp.fbx", "5C5FAB1D77DAB1C044B9D7E036B1B2503E0F6991964DAFAAEB8FF5D6E31F5362" },
            { "TreeSaplingHeldTp.rend", "4265F1B1E9BC44204261831C838618F0D61682A0EEFF804922917252FD01AEC1" },
            { "TreeSaplingTool.lua", "497080710BB5EEF662F86338831B3495A44AE12EB6CB80919124CF3C812D4130" },
            { "TreeSaplingHarvestable.lua", "3191CA1A124B27831A4BE92A31BFB27132545AFF2E180FB5EE548C5F794E0B28" },
            { "TreeSaplingVisual.generated.lua", "D5FC46D311C1EABCD471E7D8FDC9A999D1A3912E45B94E37B21C8D36BE6D272A" },
            { "TreeSaplings.tools.json", "1ACAD7460802BA3A47999B9847576A59C0E9E422E889DC59EE695E3FC0D136A1" },
            { "WirelessPipeManager.lua", "182226F49F0CA3FBF8A268ABBF503D9936658844BDAF85DCEC219DB17678B43A" },
        };

        internal static bool IsPreviousFile(string relative, string hash)
        {
            string file = Path.GetFileName(relative);
            return Matches(Previous, file, hash) || Matches(BucketToolScripts, file, hash) ||
                Matches(SaplingScriptsV42, file, hash);
        }

        internal static bool IsPreviousShape(string relative, byte[] current)
        {
            if (current == null || !relative.EndsWith(".shapeset", StringComparison.OrdinalIgnoreCase))
                return false;
            string file = Path.GetFileName(relative);
            byte[] old = ReadResource(Resources + "Previous." + file);
            if (StackSizeModifierPatchService.IsKnownOwnedShapeVariant(relative, old, current))
                return true;
            if (file == "RaidDetector.shapeset")
                return StackSizeModifierPatchService.IsKnownOwnedShapeVariant(relative,
                    ReadResource(Resources + "Previous.RaidDetectorV8.shapeset"), current);
            // An existing Stack Size Modifier receipt can change the bytes
            // of a v42 shape. Validate the complete composed shape as well.
            return file == "TreeSaplings.shapeset" &&
                StackSizeModifierPatchService.IsKnownOwnedShapeVariant(relative,
                    ReadResource(Resources + "Previous.TreeSaplingsV42.shapeset"), current);
        }

        private static byte[] ReadResource(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null || stream.Length < 1)
                    throw new InvalidDataException("Missing built-in model asset " + resource + ".");
                using (MemoryStream buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    return buffer.ToArray();
                }
            }
        }

        private static string Family(string key)
        {
            switch (key)
            {
                case "NetworkStorageChest": return "Network";
                case "WirelessVacuumPipe": return "Wireless";
                case "RaidDetector": return "Radar";
                case "TreeSaplings": return "Grove";
                case "AerodynamicWings": return "Aero";
                case "PortableProduction": return "Portable";
                default: return null;
            }
        }

        private static IEnumerable<string> Files(string family)
        {
            yield return family + "_dif.tga";
            yield return family + "_asg.tga";
            yield return family + "_nor.tga";
            if (family == "Portable")
            {
                yield return "MiniResourceCollector.fbx";
                yield return "MiniResourceCollector_lod.fbx";
                yield return "MiniResourceCollector.rend";
                yield return "MiniPortExtended.rend";
                foreach (string channel in new[] { "dif", "asg", "nor" })
                    yield return "MiniPort_" + channel + ".tga";
                yield return "MiniPortRetracted.rend";
                yield return "MiniRefinebot.rend";
                foreach (string suffix in new[] { "", "_lod", "_unpack", "_start", "_use", "_finish" })
                    yield return "MiniRefinebot" + suffix + ".dae";
                yield break;
            }
            if (family == "Aero")
            {
                foreach (string name in AerodynamicWingsPatchService.Models())
                {
                    yield return name + ".fbx";
                    yield return name + "_lod.fbx";
                    yield return name + ".rend";
                }
                yield break;
            }
            if (family == "Radar")
            {
                yield return "Sweep_dif.tga";
                yield return "Sweep_asg.tga";
                yield return "Radar_pose0.fbx";
                yield return "Radar_lod_pose0.fbx";
            }
            foreach (string name in family == "Grove" ?
                new[] { "Small", "Medium", "Pine", "Large" } : new[] { family })
            {
                yield return name + ".fbx";
                yield return name + "_lod.fbx";
                yield return name + ".rend";
                if (family != "Grove") continue;
                yield return name + "Bag.fbx";
                yield return name + "Bag_lod.fbx";
                yield return name + "Bag.rend";
                foreach (string view in new[] { "Fp", "Tp" })
                {
                    yield return name + view + ".dae";
                    yield return name + view + ".rend";
                }
            }
        }

        private static string RelativePath(string file)
        {
            string ext = Path.GetExtension(file);
            if (ext == ".dae" && file.StartsWith("MiniRefinebot", StringComparison.Ordinal))
                return Path.Combine(@"Survival\Objects\Mesh\ScrapLab", "slab_" + file);
            if (ext == ".dae" || file.EndsWith("Fp.rend") || file.EndsWith("Tp.rend"))
                return Path.Combine(@"Survival\Character\Char_Tools\ScrapLab\Grove",
                    ext == ".dae" ? "slab_" + file : file);
            if (ext == ".rend") return Path.Combine(@"Survival\Objects\Renderable\ScrapLab", file);
            return Path.Combine(@"Survival\Objects", ext == ".fbx" ? "Mesh" : "Textures",
                "ScrapLab", "slab_" + file);
        }

        internal static bool NeedsUpdate(string game, string key)
        {
            return Plan(game, key, null, true, null);
        }

        internal static void CleanOrphans(string game, string key, GamePatchResult result)
        {
            List<AtomicCustomPartFilePlan> files = new List<AtomicCustomPartFilePlan>();
            Plan(game, key, files, false, result);
            foreach (AtomicCustomPartFilePlan plan in files)
                if (plan.SourceExists) DeleteVerifiedOrphan(plan.Path, plan.SourceHash, result);
        }

        // Steam can reset every registration while leaving older files behind.
        // Delete only the exact bytes identified as ours by the probe.
        internal static void DeleteVerifiedOrphan(string path, string verifiedHash, GamePatchResult result)
        {
            if (verifiedHash == null || !File.Exists(path)) return;
            if (!String.Equals(AdaptivePatchSupport.Sha256(path), verifiedHash,
                StringComparison.OrdinalIgnoreCase))
                throw new IOException(Path.GetFileName(path) + " changed during cleanup.");
            File.Delete(path);
            result.FilesPatched++;
        }

        internal static bool Plan(string game, string key, List<AtomicCustomPartFilePlan> plans,
            bool enabled, GamePatchResult result)
        {
            string family = Family(key);
            if (family == null) return false;
            bool retired = family == "Network" || family == "Wireless";
            bool update = false;
            foreach (string file in Files(family))
            {
                string relative = RelativePath(file);
                string path = Path.Combine(game, relative);
                bool exists = File.Exists(path);
                string asset = family + "." + file;
                if (retired)
                {
                    // A clean install has no model payload for these parts.
                    if (exists)
                    {
                        byte[] old = File.ReadAllBytes(path);
                        string digest = AdaptivePatchSupport.Sha256(old);
                        if (!Matches(PreviousModels, asset, digest) && !Matches(SecondBuild, asset, digest))
                            throw new InvalidDataException(file +
                                " differs from the verified ScrapLab model. No changes were made.");
                        update = true;
                        if (plans != null) Add(plans, game, relative, old, null, result);
                    }
                    continue;
                }
                if (!exists) update = true;
                if (!exists && (plans == null || !enabled)) continue;
                bool localFrame = family == "Portable" && file.StartsWith("MiniPort_", StringComparison.Ordinal);
                byte[] data = localFrame ? PortableConnectorTextures.ReadFrame(game, file) :
                    ReadResource(Resources + asset);
                string hash = AdaptivePatchSupport.Sha256(data);
                string current = exists ? AdaptivePatchSupport.Sha256(path) : null;
                bool previous = exists && !String.Equals(current, hash, StringComparison.OrdinalIgnoreCase);
                if (previous)
                {
                    if (!Matches(PreviousModels, asset, current) && !Matches(SecondBuild, asset, current)
                        && !Matches(DetectorPreview, asset, current) && !Matches(FullHeightCarriers, asset, current)
                        && !Matches(PottedSaplings, asset, current) && !Matches(MergedDisplay, asset, current)
                        && !Matches(DetectorV8, asset, current) && !Matches(PortableV3, asset, current)
                        && !(localFrame && PortableConnectorTextures.WasInstalled(relative, current)))
                        throw new InvalidDataException(file +
                            " differs from the verified ScrapLab model. No changes were made.");
                    update = true;
                }
                if (plans == null) continue;
                // A failed update must restore the version that was on disk.
                byte[] before = previous ? File.ReadAllBytes(path) : exists ? data : null;
                if (previous && !String.Equals(AdaptivePatchSupport.Sha256(before), current,
                    StringComparison.OrdinalIgnoreCase))
                    throw new IOException(file + " changed while preparing the model update.");
                Add(plans, game, relative, before, enabled ? data : null, result);
            }
            if (family != "Grove") return update;
            foreach (string file in Previous.Keys)
            {
                if (!file.StartsWith("TreeSaplingHeld", StringComparison.Ordinal)) continue;
                string relative = Path.Combine(@"Survival\Character\Char_Tools\ScrapLab\TreeSaplings", file);
                string path = Path.Combine(game, relative);
                if (!File.Exists(path)) continue;
                byte[] data = File.ReadAllBytes(path);
                string hash = AdaptivePatchSupport.Sha256(data);
                if (!IsPreviousFile(relative, hash) && !TreeSaplingsPatchService.IsLegacyOwnedHash(relative, hash))
                    throw new InvalidDataException("The retired " + file + " was edited. It cannot be removed safely.");
                update = true;
                if (plans != null) Add(plans, game, relative, data, null, result);
            }
            return update;
        }

        private static bool Matches(Dictionary<string, string> known, string name, string hash)
        {
            string expected;
            return known.TryGetValue(name, out expected) &&
                String.Equals(expected, hash, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsRetiredModel(string key, string relative)
        {
            string family = Family(key);
            if (family != "Network" && family != "Wireless") return false;
            foreach (string file in Files(family))
                if (String.Equals(RelativePath(file), relative, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static void Add(List<AtomicCustomPartFilePlan> plans, string game, string relative,
            byte[] before, byte[] after, GamePatchResult result)
        {
            string file = Path.GetFileName(relative);
            string sourceHash = before == null ? "MISSING" : AdaptivePatchSupport.Sha256(before);
            string outputHash = after == null ? "MISSING" : AdaptivePatchSupport.Sha256(after);
            if (result != null && !String.Equals(sourceHash, outputHash, StringComparison.OrdinalIgnoreCase) &&
                (file.EndsWith(".fbx") || file.EndsWith(".dae") || file.EndsWith(".tga")))
                GameScriptCacheInvalidator.QueueAssetCachePrefix(result,
                    Path.GetFileNameWithoutExtension(file), file.EndsWith(".tga"));
            plans.Add(new AtomicCustomPartFilePlan
            {
                RelativePath = relative, DisplayName = file, Path = Path.Combine(game, relative),
                SourceExists = before != null, SourceBytes = before, OutputBytes = after,
                SourceHash = sourceHash, OutputHash = outputHash,
                ReceiptSourceMissing = true, ForceDeleteOnRemove = true
            });
        }
    }
}

