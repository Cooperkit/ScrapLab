# ScrapLab source layout

The project intentionally uses explicit compiler input lists in `build.ps1`.
Files are grouped by responsibility so adding a feature does not turn the
source root back into a flat collection.

| Folder | Responsibility |
| --- | --- |
| `App/` | Main desktop executable, WebView UI, update client, and patch-helper client. |
| `Shared/` | Models, paths, install discovery, protocol types, and companion security shared across executables. |
| `World/` | Save database access, Lua decoding, item metadata, and world maintenance operations. |
| `Performance/` | Read-only performance scanning, ranking, operation management, and report export. |
| `WorldMap/` | Offline Survival world scanners, voxel reconstruction, caches, loopback server, WebView2 host and browser renderer. |
| `Shared/BundleUpdate.cs` | Portable bundle validation, replacement, rollback and recovery. |
| `Patching/` | Game patch services, adaptive compatibility, backup safety, and patch-owned assets. |
| `Patching/Parts/<PartName>/` | Part scripts, shape sets and inventory icons. |
| `Patching/Parts/Models/` | Only the Raid Detector and saplings use custom renderables, meshes and texture maps. See the [exported models](Patching/Parts/Models/). |
| `Patching/Parts/Previous/` | Historical shape and icon samples for identifying exact installed versions during updates. |
| `Companions/PatchHelper/` | Restricted elevated game-patch executable. |
| `Companions/Updater/` | Fixed self-update executable. |
| `Assets/` | Windows manifest and application icon. |
| `ToolForge/` | Separate generate-only character-tool editor, preview, validators, and package generator. |

## Adding files

1. Put the file in the folder matching its responsibility.
2. Add its relative path to the correct explicit source list in `build.ps1`.
3. Keep shared patch-owned Lua files under `Patching/Scripts/`. Put every
   custom part under `Patching/Parts/<PartName>/` and embed its owned files
   with stable manifest-resource names. Never copy vanilla model or texture
   assets when a part can reference them in place.
4. Run `build.ps1` and check the portable bundle in a fresh folder.

Custom-part icons must be added to the catalog in
`Patching/ScrapLabIconAtlasCoordinator.cs`. The hidden shared icon pack installs
all catalog icons in one pass, allocates verified transparent cells from the
atlas bottom-right upward, and leaves per-mod enablement to XML registrations.
It recognizes the historical opaque Raid Detector tile and the previous
Blender icons. Updates replace verified legacy pixels in their existing cells
and preserve the original uninstall baseline. The chest, pipe and detector
use their original transparent PNGs. The four saplings use Blender renders.
Raid Detector definition migrations likewise keep the exact prior owned Lua as
an embedded compatibility asset, so only a byte-identical known legacy script
can receive the corrected interactable-body world lookup.
Do not add another `ItemIcons` group: Scrap Mechanic silently resolves only the
first group with that name.

Do not place generated binaries here. Build outputs belong in `dist/`, and
packaged portable releases belong in `release/`.

Tool Forge has its own `build-tool-forge.ps1`. Its editor UI is separate, while
ScrapLab's World Map also packages the vendored WebView2 libraries and selected
Three.js/loaders. The complete main bundle is enumerated and SHA-256 hashed in
`ScrapLab.bundle.json`; all three programs share one version. See the [upgrade and recovery guide](../docs/SCRAPLAB-2.15.0.md).
