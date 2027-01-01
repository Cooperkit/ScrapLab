$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $root "source"
$output = Join-Path $root "dist"
$version = "2.17.1"

function Get-SourcePath([string]$RelativePath) {
    $path = Join-Path $source $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "A required source file is missing: $RelativePath"
    }
    return $path
}

$manifest = Get-SourcePath "Assets\app.manifest"
$icon = Get-SourcePath "Assets\ScrapLab.ico"
$webViewRoot = Join-Path $source "ToolForge\Vendor\WebView2"
$webViewCore = Join-Path $webViewRoot "Microsoft.Web.WebView2.Core.dll"
$webViewForms = Join-Path $webViewRoot "Microsoft.Web.WebView2.WinForms.dll"
$webViewLoader = Join-Path $webViewRoot "WebView2Loader.dll"
$webViewLicense = Join-Path $webViewRoot "WEBVIEW2-LICENSE.txt"
$webViewNotice = Join-Path $webViewRoot "WEBVIEW2-NOTICE.txt"
foreach ($webViewFile in @($webViewCore, $webViewForms, $webViewLoader)) {
    if (-not (Test-Path -LiteralPath $webViewFile -PathType Leaf)) {
        throw "A required World Map WebView2 file is missing: $webViewFile"
    }
}
foreach ($noticeFile in @($webViewLicense, $webViewNotice)) {
    if (-not (Test-Path -LiteralPath $noticeFile -PathType Leaf)) {
        throw "A required WebView2 notice file is missing: $noticeFile"
    }
}

$compilerCandidates = @(
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe")
)

$compiler = $compilerCandidates |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1

if (-not $compiler) {
    throw "The .NET Framework C# compiler was not found."
}

$frameworkWpf = Join-Path (Split-Path -Parent $compiler) 'WPF'
$presentationCore = Join-Path $frameworkWpf 'PresentationCore.dll'
$windowsBase = Join-Path $frameworkWpf 'WindowsBase.dll'
if (-not (Test-Path -LiteralPath $presentationCore) -or
    -not (Test-Path -LiteralPath $windowsBase)) {
    throw "The Windows PNG codec assemblies were not found."
}

New-Item -ItemType Directory -Path $output -Force | Out-Null

$mainSources = @(
    "App\Program.cs",
    "App\UiHtml.cs",
    "App\AppUpdateService.cs",
    "App\PatchHelperClient.cs",
    "App\AssemblyInfo.cs",
    "Shared\ProductPaths.cs",
    "Shared\Models.cs",
    "Shared\StackSizeModifierSettings.cs",
    "Shared\GameInstallLocator.cs",
    "Shared\PatchHelperProtocol.cs",
    "Shared\CompanionSecurity.cs",
    "Shared\AtomicFileReplacement.cs",
    "Shared\BundleUpdate.cs",
    "World\LuaStorage.cs",
    "World\WorldStorage.cs",
    "World\SqliteNative.cs",
    "World\ItemCatalog.cs",
    "World\RaidService.cs",
    "World\PhysicalCreationTransforms.cs",
    "World\CreationCleaner.cs",
    "World\CreationOperationManager.cs",
    "Performance\PerformanceScanner.cs",
    "Performance\PerformanceHotspotRanker.cs",
    "Performance\PerformanceScanOperationManager.cs",
    "Performance\PerformanceReportExporter.cs",
    "WorldMap\WorldMapContracts.cs",
    "WorldMap\WorldMapDiscoveryRecords.cs",
    "WorldMap\WorldMapDiscoveryIndex.cs",
    "WorldMap\WorldMapCoordinates.cs",
    "WorldMap\WorldMapUtilities.cs",
    "WorldMap\WorldMapSnapshotJson.cs",
    "WorldMap\WorldMapMaintenance.cs",
    "WorldMap\WorldMapOfflineTerrainReader.cs",
    "WorldMap\TerrainTileSurfaceDecoder.cs",
    "WorldMap\TerrainTileCatalog.cs",
    "WorldMap\TerrainMaterialCatalog.cs",
    "WorldMap\TerrainWaterCatalog.cs",
    "WorldMap\TerrainWaterMaterialCatalog.cs",
    "WorldMap\TerrainBasemapBuilder.cs",
    "WorldMap\WorldMapUnitCatalog.cs",
    "WorldMap\WorldMapBeaconCatalog.cs",
    "WorldMap\WorldAssetCatalog.cs",
    "WorldMap\WorldAssetScene.cs",
    "WorldMap\WorldMapEffectCatalog.cs",
    "WorldMap\WorldMapEffectComponents.cs",
    "WorldMap\WorldMapCharacterCatalog.cs",
    "WorldMap\WorldMapCharacterPose.cs",
    "WorldMap\WorldMapCharacterTexture.cs",
    "WorldMap\WorldMapEffectScene.cs",
    "WorldMap\WorldAssetChunks.cs",
    "WorldMap\WorldMapSegmentCache.cs",
    "WorldMap\WorldMapInstalledSourceCache.cs",
    "WorldMap\WorldMapExchangeValidator.cs",
    "WorldMap\WorldVoxelCodec.cs",
    "WorldMap\OfflineWorldRegistry.cs",
    "WorldMap\OfflineWorldLayout.cs",
    "WorldMap\OfflineWorldScene.cs",
    "WorldMap\OfflineWorldScanner.cs",
    "WorldMap\OfflineWorldObjects.cs",
    "WorldMap\WorldVoxelField.cs",
    "WorldMap\WorldVoxelVeins.cs",
    "WorldMap\OfflineWorldSession.cs",
    "WorldMap\WorldPlacementPage.cs",
    "WorldMap\WorldVoxelTexture.cs",
    "WorldMap\WorldVoxelMaterials.cs",
    "WorldMap\WorldCharacterCache.cs",
    "WorldMap\WorldCharacterSkin.cs",
    "WorldMap\WorldCharacterTextureBlocks.cs",
    "WorldMap\WorldCharacterMotion.cs",
    "WorldMap\OfflineEnvironment.cs",
    "WorldMap\OfflineTileState.cs",
    "WorldMap\OfflineEffectDecals.cs",
    "WorldMap\TerrainElevation.cs",
    "WorldMap\OfflineMechanisms.cs",
    "WorldMap\WorldVeinHull.cs",
    "WorldMap\WorldVoxelNoise.cs",
    "WorldMap\WorldVoxelPacking.cs",
    "WorldMap\OfflineArenaTrack.cs",
    "WorldMap\WorldVoxelWater.cs",
    "WorldMap\OfflineLegacyStorage.cs",
    "WorldMap\OfflineLegacyTiles.cs",
    "WorldMap\OfflineModelBounds.cs",
    "WorldMap\OfflineTileInventory.cs",
    "WorldMap\OfflineRooms.cs",
    "WorldMap\OfflinePrefabBounds.cs",
    "WorldMap\OfflineTemplateJson.cs",
    "WorldMap\OfflineHeightGuide.cs",
    "WorldMap\WorldMapOfflineScanner.cs",
    "WorldMap\WorldMapOperationManager.cs",
    "WorldMap\WorldMapLoopbackServer.cs",
    "WorldMap\WorldMapLinkManager.cs",
    "WorldMap\WorldMapForm.cs"
) | ForEach-Object { Get-SourcePath $_ }

& $compiler `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/out:$output\ScrapLab.exe" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.Runtime.Serialization.dll `
    /reference:System.Core.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.IO.Compression.FileSystem.dll `
    "/reference:$webViewCore" `
    "/reference:$webViewForms" `
    $mainSources

if ($LASTEXITCODE -ne 0) {
    throw "ScrapLab did not compile."
}

foreach ($webViewFile in @($webViewCore, $webViewForms, $webViewLoader)) {
    Copy-Item -LiteralPath $webViewFile -Destination $output -Force
}
Copy-Item -LiteralPath $webViewLicense -Destination $output -Force
Copy-Item -LiteralPath $webViewNotice -Destination $output -Force
$mapOutput = Join-Path $output "WorldMap\Web"
if (Test-Path -LiteralPath $mapOutput) {
    if ([IO.Path]::GetFullPath($mapOutput) -ne [IO.Path]::GetFullPath((Join-Path $root 'dist\WorldMap\Web'))) { throw 'Unexpected map output path.' }
    Remove-Item -LiteralPath $mapOutput -Recurse -Force
}
New-Item -ItemType Directory -Path (Join-Path $mapOutput "vendor\loaders") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $mapOutput "vendor\loaders\collada") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $mapOutput "vendor\curves") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $mapOutput "vendor\libs") -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\index.html") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\styles.css") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\host.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\app.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\view.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\camera.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\session.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\discovery.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\terrain.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\water.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particles.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\placement-page.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-worker.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-material.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-surface.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\indoor.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\world-switcher.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\placement-rays.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\tga-source.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\unit-surfaces.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\unit-idle-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\unit-idles.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\unit-portrait.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\wedge-frame.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-survey.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\surface-lights.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\atmosphere.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\scene-lighting.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\scene-film.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\sun-depth.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\effect-surface.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\asset-flow.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particle-path.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particle-spawn.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particle-contact.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\water-occlusion.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\terrain-elevation.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\room-lights.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\arena-track.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\voxel-water.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\world-recall.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\block-section.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particle-bloom.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\particle-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\character-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\unit-models.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\effect-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\effect-mesh.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\world-effects.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\scene-capture.js") -Destination $mapOutput -Force

Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\assets.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\asset-decode.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\texture-readiness.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\asset-decode-worker.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\ogre-mesh.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\asset-batching.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\asset-render-batching.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\decals.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\decal-projection-data.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\decal-projection-pool.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\decal-projection-worker.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\decal-group-coalescing.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\drops.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\units.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\markers.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\raids.js") -Destination $mapOutput -Force
Copy-Item -LiteralPath (Join-Path $source "WorldMap\Web\fixture.json") -Destination $mapOutput -Force
& (Get-SourcePath "WorldMap\Renderer\BuildMapRenderer.ps1") -Destination (Join-Path $mapOutput "vendor\three.module.min.js")
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\three.core.min.js") -Destination (Join-Path $mapOutput "vendor\three.core.min.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\THREE-LICENSE.txt") -Destination (Join-Path $mapOutput "vendor\THREE-LICENSE.txt") -Force
& (Get-SourcePath "WorldMap\Renderer\BuildMapFbx.ps1") -Destination (Join-Path $mapOutput "vendor\loaders\FBXLoader.js")
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\loaders\ColladaLoader.js") -Destination (Join-Path $mapOutput "vendor\loaders\ColladaLoader.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\loaders\collada\ColladaParser.js") -Destination (Join-Path $mapOutput "vendor\loaders\collada\ColladaParser.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\loaders\collada\ColladaComposer.js") -Destination (Join-Path $mapOutput "vendor\loaders\collada\ColladaComposer.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\loaders\TGALoader.js") -Destination (Join-Path $mapOutput "vendor\loaders\TGALoader.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\curves\NURBSCurve.js") -Destination (Join-Path $mapOutput "vendor\curves\NURBSCurve.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\curves\NURBSUtils.js") -Destination (Join-Path $mapOutput "vendor\curves\NURBSUtils.js") -Force
Copy-Item -LiteralPath (Join-Path $source "ToolForge\Web\vendor\libs\fflate.module.js") -Destination (Join-Path $mapOutput "vendor\libs\fflate.module.js") -Force

$patchSources = @(
    "Companions\PatchHelper\PatchHelperProgram.cs",
    "Companions\PatchHelper\PatchHelperAssemblyInfo.cs",
    "Shared\ProductPaths.cs",
    "Shared\PatchHelperProtocol.cs",
    "Shared\CompanionSecurity.cs",
    "Shared\AtomicFileReplacement.cs",
    "Shared\Models.cs",
    "Shared\StackSizeModifierSettings.cs",
    "Patching\GamePatchService.cs",
    "Patching\NoclipAssetSupport.cs",
    "Patching\RevivalBuffPatchService.cs",
    "Patching\CarrySprintPatchService.cs",
    "Patching\AdaptiveMultiFileModService.cs",
    "Patching\BetterEnginesPatchService.cs",
    "Patching\BetterFreezerBeehivePatchService.cs",
    "Patching\BetterPlasmaDrillsPatchService.cs",
    "Patching\AtomicCustomPartPatchSupport.cs",
    "Patching\ScrapLabIconAtlasCoordinator.cs",
    "Patching\RaidDetectorPatchService.cs",
    "Patching\ScrapLabCraftbotRecipeOrder.cs",
    "Patching\WirelessVacuumPipePatchService.cs",
    "Patching\NetworkStorageChestPatchService.cs",
    "Patching\AerodynamicWingsCatalog.cs",
    "Patching\AerodynamicWingsPatchService.cs",
    "Patching\PortableProductionCatalog.cs",
    "Patching\PortableConnectorTextures.cs",
    "Patching\PortableProductionPatchService.cs",
    "Patching\BetterCraftingPatchService.cs",
    "Patching\BetterCraftingRecycling.cs",
    "Patching\TreeSaplingsPatchService.cs",
    "Patching\StackSizeModifierPatchService.cs",
    "Patching\WorldMapLinkPatchService.cs",
    "Patching\GameplayModsBatchCoordinator.cs",
    "Patching\AdaptivePatchSupport.cs",
    "Patching\SteamUpdateRepair.cs",
    "Patching\CustomPartModels.cs"
) | ForEach-Object { Get-SourcePath $_ }

$noclipModule = Get-SourcePath "Patching\Scripts\ScrapLabNoclip.lua"
$worldMapLink = Get-SourcePath "WorldMap\Game\WorldMapLink.lua"
$worldMapTerrainSampler = Get-SourcePath "WorldMap\Game\WorldMapTerrainSampler.lua"
$noclipInputTool = Get-SourcePath "Patching\Scripts\ScrapLabNoclipInputTool.lua"
$raidDetectorScript = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetector.lua"
$raidDetectorLegacyScript = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetectorLegacyV1.lua"
$raidDetectorPreviousScript = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetectorLegacyV2.lua"
$raidDetectorShape = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetector.shapeset"
$raidDetectorIcon = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetectorIcon.png"
$raidDetectorLegacyIcon = Get-SourcePath "Patching\Parts\RaidDetector\RaidDetectorIconLegacyOpaque.png"
$wirelessPipeManager = Get-SourcePath "Patching\Scripts\ScrapLab\PipeSystem\WirelessPipeManager.lua"
$wirelessPipeGraph = Get-SourcePath "Patching\Scripts\ScrapLab\PipeSystem\ScrapLabPipeGraph.lua"
$wirelessPipeTransfer = Get-SourcePath "Patching\Scripts\ScrapLab\PipeSystem\WirelessPipeTransfer.lua"
$wirelessPipeScript = Get-SourcePath "Patching\Parts\WirelessVacuumPipe\WirelessVacuumPipe.lua"
$wirelessPipeShape = Get-SourcePath "Patching\Parts\WirelessVacuumPipe\WirelessVacuumPipe.shapeset"
$wirelessPipeLayout = Get-SourcePath "Patching\Parts\WirelessVacuumPipe\WirelessVacuumPipe.layout"
$wirelessPipeIcon = Get-SourcePath "Patching\Parts\WirelessVacuumPipe\WirelessVacuumPipeIcon.png"
$networkStorageChestIcon = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChestIcon.png"
$networkStorageChestScript = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChest.lua"
$networkStorageChestIndex = Get-SourcePath "Patching\Scripts\ScrapLab\Storage\NetworkInventoryIndex.lua"
$networkStorageChestGui = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChest.gui"
$networkStorageChestItemGui = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChestItem.gui"
$networkStorageChestShape = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChest.shapeset"
$networkStorageChestLocalization = Get-SourcePath "Patching\Parts\NetworkStorageChest\NetworkStorageChest.localization.json"
$treeSaplingTool = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplingTool.lua"
# Keep editable Blender scenes outside the runtime. Each mod owns its
# meshes, texture pack and renderables; prior shape definitions are used
# only to recognize existing installations with a stack-size profile.
$modelResources = @()
$recipeCatalog = Get-SourcePath "Patching\Parts\BetterCrafting\DecorationRecipes.json"
$modelResources += "/resource:$recipeCatalog,RaidRescue.Parts.BetterCrafting.DecorationRecipes.json"
$recycling = Get-SourcePath "Patching\Parts\BetterCrafting\TotebotRecycling.lua"
$modelResources += "/resource:$recycling,RaidRescue.Parts.BetterCrafting.TotebotRecycling.lua"
$recyclingV2 = Get-SourcePath "Patching\Parts\BetterCrafting\TotebotRecyclingV2.lua"
$modelResources += "/resource:$recyclingV2,RaidRescue.Parts.BetterCrafting.TotebotRecyclingV2.lua"
$wingFolder = Join-Path $source "Patching\Parts\AerodynamicWings"
$wingFiles = @(Get-ChildItem -LiteralPath $wingFolder -File | Where-Object {
    $_.Extension -in '.lua', '.json', '.shapeset', '.png'
} | Sort-Object Name)
if ($wingFiles.Count -ne 22) { throw "Incomplete wing catalog, rotations, prior definitions, script, languages or icons." }
foreach ($file in $wingFiles) {
    $modelResources += "/resource:$($file.FullName),RaidRescue.Parts.AerodynamicWings.$($file.Name)"
}
foreach ($name in @('PortableProduction.shapeset','PortableProduction.localization.json',
                   'SidePort.shapeset','SidePort.localization.json','SidePortMiniResourceCollector.png','SidePortMiniRefinebot.png',
    'MiniResourceCollector.lua','MiniRefinebot.lua','PortablePort.lua',
    'MiniResourceCollector.png','MiniRefinebot.png')) {
    $path = Get-SourcePath "Patching\Parts\PortableProduction\$name"
    $modelResources += "/resource:$path,RaidRescue.Parts.PortableProduction.$name"
}
$priorIcons = @(Get-ChildItem -LiteralPath (Join-Path $source "Patching\Parts\Previous\Icons") -File -Filter '*Icon.png' | Sort-Object Name)
if ($priorIcons.Count -ne 11) { throw "Incomplete prior inventory icon set." }
foreach ($file in $priorIcons) {
    $modelResources += "/resource:$($file.FullName),RaidRescue.Parts.Previous.$($file.Name)"
}
foreach ($family in @('Radar', 'Grove', 'Aero', 'Portable', 'Previous')) {
    $relative = if ($family -eq 'Previous') { 'Previous' } else { "Models\$family" }
    $folder = Join-Path $source "Patching\Parts\$relative"
    $modelFiles = @(Get-ChildItem -LiteralPath $folder -File | Where-Object {
        $_.Extension -in '.rend', '.fbx', '.tga', '.dae', '.shapeset'
    } | Sort-Object Name)
    $expected = @{ Radar = 10; Grove = 43; Aero = 48; Portable = 15; Previous = 6 }
    if ($modelFiles.Count -ne $expected[$family]) { throw "Incomplete model package: $family" }
    foreach ($file in $modelFiles) {
        $modelResources += "/resource:$($file.FullName),RaidRescue.Models.$family.$($file.Name)"
    }
}
$treeSaplingHeldVisual = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplingVisual.generated.lua"
$treeSaplingHarvestable = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplingHarvestable.lua"
$treeSaplingShape = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplings.shapeset"
$treeSaplingTools = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplings.tools.json"
$treeSaplingHarvestables = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplings.harvestableset"
$treeSaplingPotCollision = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplingPotCollision.obj"
$treeSaplingLocalization = Get-SourcePath "Patching\Parts\TreeSaplings\TreeSaplings.localization.json"
$treeSaplingSmallIcon = Get-SourcePath "Patching\Parts\TreeSaplings\SmallTreeSaplingIcon.png"
$treeSaplingMediumIcon = Get-SourcePath "Patching\Parts\TreeSaplings\MediumTreeSaplingIcon.png"
$treeSaplingPineIcon = Get-SourcePath "Patching\Parts\TreeSaplings\PineTreeSaplingIcon.png"
$treeSaplingLargeIcon = Get-SourcePath "Patching\Parts\TreeSaplings\LargeTreeSaplingIcon.png"

# Keep the embedded asset paths off the Windows process command line.
$modelResponse = Join-Path $output ("models-" + [Guid]::NewGuid().ToString("N") + ".rsp")
try {
    [IO.File]::WriteAllLines($modelResponse, [string[]]@($modelResources | ForEach-Object { '"' + $_ + '"' }), [Text.UTF8Encoding]::new($true))
& $compiler `
    /nologo `
    /target:exe `
    /platform:anycpu `
    /optimize+ `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/resource:$noclipModule,RaidRescue.ScrapLabNoclip.lua" `
    "/resource:$noclipInputTool,RaidRescue.ScrapLabNoclipInputTool.lua" `
    "/resource:$worldMapLink,RaidRescue.WorldMap.WorldMapLink.lua" `
    "/resource:$worldMapTerrainSampler,RaidRescue.WorldMap.WorldMapTerrainSampler.lua" `
    "/resource:$raidDetectorScript,RaidRescue.Parts.RaidDetector.RaidDetector.lua" `
    "/resource:$raidDetectorLegacyScript,RaidRescue.Parts.RaidDetector.RaidDetectorLegacyV1.lua" `
    "/resource:$raidDetectorPreviousScript,RaidRescue.Parts.RaidDetector.RaidDetectorLegacyV2.lua" `
    "/resource:$raidDetectorShape,RaidRescue.Parts.RaidDetector.RaidDetector.shapeset" `
    "/resource:$raidDetectorIcon,RaidRescue.Parts.RaidDetector.RaidDetectorIcon.png" `
    "/resource:$raidDetectorLegacyIcon,RaidRescue.Parts.RaidDetector.RaidDetectorIconLegacyOpaque.png" `
    "/resource:$wirelessPipeManager,RaidRescue.Parts.WirelessVacuumPipe.WirelessPipeManager.lua" `
    "/resource:$wirelessPipeGraph,RaidRescue.Parts.WirelessVacuumPipe.ScrapLabPipeGraph.lua" `
    "/resource:$wirelessPipeTransfer,RaidRescue.Parts.WirelessVacuumPipe.WirelessPipeTransfer.lua" `
    "/resource:$wirelessPipeScript,RaidRescue.Parts.WirelessVacuumPipe.WirelessVacuumPipe.lua" `
    "/resource:$wirelessPipeShape,RaidRescue.Parts.WirelessVacuumPipe.WirelessVacuumPipe.shapeset" `
    "/resource:$wirelessPipeLayout,RaidRescue.Parts.WirelessVacuumPipe.WirelessVacuumPipe.layout" `
    "/resource:$wirelessPipeIcon,RaidRescue.Parts.WirelessVacuumPipe.WirelessVacuumPipeIcon.png" `
    "/resource:$networkStorageChestIcon,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChestIcon.png" `
    "/resource:$networkStorageChestScript,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChest.lua" `
    "/resource:$networkStorageChestIndex,RaidRescue.Parts.NetworkStorageChest.NetworkInventoryIndex.lua" `
    "/resource:$networkStorageChestGui,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChest.gui" `
    "/resource:$networkStorageChestItemGui,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChestItem.gui" `
    "/resource:$networkStorageChestShape,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChest.shapeset" `
    "/resource:$networkStorageChestLocalization,RaidRescue.Parts.NetworkStorageChest.NetworkStorageChest.localization.json" `
    "@$modelResponse" `
    "/resource:$treeSaplingHeldVisual,RaidRescue.Parts.TreeSaplings.TreeSaplingVisual.generated.lua" `
    "/resource:$treeSaplingTool,RaidRescue.Parts.TreeSaplings.TreeSaplingTool.lua" `
    "/resource:$treeSaplingHarvestable,RaidRescue.Parts.TreeSaplings.TreeSaplingHarvestable.lua" `
    "/resource:$treeSaplingShape,RaidRescue.Parts.TreeSaplings.TreeSaplings.shapeset" `
    "/resource:$treeSaplingTools,RaidRescue.Parts.TreeSaplings.TreeSaplings.tools.json" `
    "/resource:$treeSaplingHarvestables,RaidRescue.Parts.TreeSaplings.TreeSaplings.harvestableset" `
    "/resource:$treeSaplingPotCollision,RaidRescue.Parts.TreeSaplings.TreeSaplingPotCollision.obj" `
    "/resource:$treeSaplingLocalization,RaidRescue.Parts.TreeSaplings.TreeSaplings.localization.json" `
    "/resource:$treeSaplingSmallIcon,RaidRescue.Parts.TreeSaplings.SmallTreeSaplingIcon.png" `
    "/resource:$treeSaplingMediumIcon,RaidRescue.Parts.TreeSaplings.MediumTreeSaplingIcon.png" `
    "/resource:$treeSaplingPineIcon,RaidRescue.Parts.TreeSaplings.PineTreeSaplingIcon.png" `
    "/resource:$treeSaplingLargeIcon,RaidRescue.Parts.TreeSaplings.LargeTreeSaplingIcon.png" `
    "/out:$output\ScrapLab.PatchHelper.exe" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    "/reference:$presentationCore" `
    "/reference:$windowsBase" `
    /reference:System.Xaml.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.Core.dll `
    $patchSources
} finally {
    if (Test-Path -LiteralPath $modelResponse) { Remove-Item -LiteralPath $modelResponse -Force }
}

if ($LASTEXITCODE -ne 0) {
    throw "The ScrapLab patch helper did not compile."
}

$updaterSources = @(
    "Companions\Updater\UpdaterProgram.cs",
    "Companions\Updater\UpdaterAssemblyInfo.cs",
    "Shared\ProductPaths.cs",
    "Shared\AtomicFileReplacement.cs",
    "Shared\BundleUpdate.cs",
    "Shared\CompanionSecurity.cs"
) | ForEach-Object { Get-SourcePath $_ }

& $compiler `
    /nologo `
    /target:winexe `
    /platform:anycpu `
    /optimize+ `
    "/win32manifest:$manifest" `
    "/win32icon:$icon" `
    "/out:$output\ScrapLab.Updater.exe" `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.IO.Compression.FileSystem.dll `
    /reference:System.Core.dll `
    $updaterSources

if ($LASTEXITCODE -ne 0) {
    throw "The fixed ScrapLab updater did not compile."
}

$builtFiles = @(
    "ScrapLab.exe",
    "ScrapLab.PatchHelper.exe",
    "ScrapLab.Updater.exe"
)

$expectedFileVersion = [Version]("$version.0")
foreach ($name in $builtFiles) {
    $builtPath = Join-Path $output $name
    $reportedVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo(
        $builtPath).FileVersion
    $parsedVersion = $null
    if (-not [Version]::TryParse($reportedVersion, [ref]$parsedVersion) -or
        $parsedVersion.Major -ne $expectedFileVersion.Major -or
        $parsedVersion.Minor -ne $expectedFileVersion.Minor -or
        $parsedVersion.Build -ne $expectedFileVersion.Build) {
        throw "$name reports version '$reportedVersion'; expected '$version'. " +
            "All release companions must use the same version."
    }
}
$signingThumbprint = $env:SCRAPLAB_SIGN_CERT_SHA1
if ([string]::IsNullOrWhiteSpace($signingThumbprint)) {
    $signingThumbprint = $env:RAID_RESCUE_SIGN_CERT_SHA1
}
if (-not [string]::IsNullOrWhiteSpace($signingThumbprint)) {
    $signTool = Get-Command "signtool.exe" -ErrorAction SilentlyContinue
    if (-not $signTool) {
        throw "A ScrapLab signing certificate is configured, but signtool.exe was not found."
    }
    foreach ($name in $builtFiles) {
        & $signTool.Source sign `
            /sha1 $signingThumbprint `
            /fd SHA256 `
            /tr "http://timestamp.digicert.com" `
            /td SHA256 `
            (Join-Path $output $name)
        if ($LASTEXITCODE -ne 0) {
            throw "Authenticode signing failed for $name."
        }
    }
}

foreach ($name in $builtFiles) {
    $file = Get-Item -LiteralPath (Join-Path $output $name)
    Write-Host "Built $($file.FullName) ($($file.Length) bytes)"
}

$releaseRoot = Join-Path $root "release"
$bundle = Join-Path $releaseRoot "ScrapLab-$version"
if (Test-Path -LiteralPath $bundle) {
    if ([IO.Path]::GetFullPath($bundle) -ne [IO.Path]::GetFullPath((Join-Path $root "release\ScrapLab-$version"))) { throw 'Unexpected release output path.' }
    Remove-Item -LiteralPath $bundle -Recurse -Force
}
New-Item -ItemType Directory -Path $bundle -Force | Out-Null
foreach ($name in $builtFiles) {
    Copy-Item `
        -LiteralPath (Join-Path $output $name) `
        -Destination (Join-Path $bundle $name) `
        -Force
}
foreach ($name in @(
    "Microsoft.Web.WebView2.Core.dll",
    "Microsoft.Web.WebView2.WinForms.dll",
    "WebView2Loader.dll"
)) {
    Copy-Item -LiteralPath (Join-Path $output $name) -Destination (Join-Path $bundle $name) -Force
}
foreach ($name in @("WEBVIEW2-LICENSE.txt", "WEBVIEW2-NOTICE.txt")) {
    Copy-Item -LiteralPath (Join-Path $output $name) -Destination (Join-Path $bundle $name) -Force
}
$bundleMap = Join-Path $bundle "WorldMap"
if (Test-Path -LiteralPath $bundleMap) {
    if ([IO.Path]::GetFullPath($bundleMap) -ne [IO.Path]::GetFullPath((Join-Path $bundle 'WorldMap'))) { throw 'Unexpected release map path.' }
    Remove-Item -LiteralPath $bundleMap -Recurse -Force
}
Copy-Item -LiteralPath (Join-Path $output "WorldMap") -Destination $bundleMap -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'docs\PORTABLE-README.txt') -Destination (Join-Path $output 'README.txt') -Force
Copy-Item -LiteralPath (Join-Path $output 'README.txt') -Destination $bundle -Force
$inventory = @(Get-ChildItem -LiteralPath $bundle -File -Recurse | Sort-Object FullName | ForEach-Object {
    [ordered]@{
        Path = $_.FullName.Substring($bundle.Length + 1).Replace('\', '/')
        Size = $_.Length
        Sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
    }
})
$bundleManifest = [ordered]@{ Schema = 1; Version = $version; Files = $inventory } | ConvertTo-Json -Depth 6
[IO.File]::WriteAllText((Join-Path $bundle 'ScrapLab.bundle.json'), $bundleManifest, (New-Object Text.UTF8Encoding $false))
Copy-Item -LiteralPath (Join-Path $bundle 'ScrapLab.bundle.json') -Destination $output -Force
$archive = Join-Path $releaseRoot "ScrapLab-$version.zip"
# Windows PowerShell Compress-Archive writes backslashes into entry names.
# Emit canonical portable ZIP paths, identical to the manifest inventory.
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
if (Test-Path -LiteralPath $archive) { Remove-Item -LiteralPath $archive -Force }
$zip = [IO.Compression.ZipFile]::Open($archive, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $bundle -File -Recurse | Sort-Object FullName) {
        $entry = $file.FullName.Substring($bundle.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally { $zip.Dispose() }
Write-Host "Packaged $archive"
$zipHash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
[IO.File]::WriteAllText(($archive + '.sha256'), ($zipHash + '  ' + [IO.Path]::GetFileName($archive) + [Environment]::NewLine))
