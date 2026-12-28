param([Parameter(Mandatory=$true)][string] $Destination)
$ErrorActionPreference = 'Stop'

# Only the map worker and fallback share this generated module. Keep the
# Tool Forge loader intact, including its texture import and license notice.
$path = Join-Path $PSScriptRoot '..\..\ToolForge\Web\vendor\loaders\FBXLoader.js'
$encoding = [System.Text.UTF8Encoding]::new($false)
$module = [IO.File]::ReadAllText($path).Replace([string][char]13, '')
$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = [BitConverter]::ToString($sha.ComputeHash($encoding.GetBytes($module))).Replace('-', '') }
finally { $sha.Dispose() }
if ($digest -ne '09C8919FD7F5DC654E195C3D7012B2432170F5FFCF65A299207A34DE05CFD015') {
    throw 'FBXLoader.js changed. Verify the map geometry fast path before rebuilding.'
}
function Set-MapFbxSource([string] $Pattern, [string] $Replacement) {
    $at = $script:module.IndexOf($Pattern, [StringComparison]::Ordinal)
    if ($at -lt 0 -or $at -ne $script:module.LastIndexOf($Pattern, [StringComparison]::Ordinal)) {
        throw "Cannot uniquely locate the FBX reader operation $Pattern"
    }
    $script:module = $script:module.Replace($Pattern, $Replacement.Replace([string][char]13, ''))
}
$buffers = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fbx-buffers.js'))
Set-MapFbxSource 'class GeometryParser {' ($buffers + [char]10 + 'class GeometryParser {')
Set-MapFbxSource 'this.parseProperty( reader )' 'this.parseProperty( reader, numProperties === 1 ? name : null, endOffset )'
Set-MapFbxSource 'parseProperty( reader ) {' 'parseProperty( reader, fieldName, nodeEnd ) {'
Set-MapFbxSource 'const compressedLength = reader.getUint32();' @'
const compressedLength = reader.getUint32();
                const decoded = mapReadFbxArray( reader, type, arrayLength, encoding, compressedLength, fieldName, nodeEnd );
                if ( decoded !== null ) return decoded;
'@
Set-MapFbxSource 'if ( Array.isArray( value ) ) {' 'if ( Array.isArray( value ) || ArrayBuffer.isView( value ) ) {'
Set-MapFbxSource 'genBuffers( geoInfo ) {' @'
genBuffers( geoInfo ) {
        const direct = mapTriangleBuffers(geoInfo);
        if (direct) return direct;
'@
[IO.File]::WriteAllText($Destination, $module, $encoding)
