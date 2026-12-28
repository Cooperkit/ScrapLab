param([Parameter(Mandatory=$true)][string] $Destination)
$ErrorActionPreference = 'Stop'

# A map-only, version-pinned change to Three's WebGL binding cache.
# ToolForge uses unmodified upstream files. Retain the license in both bundles.
$upstream = Join-Path $PSScriptRoot '..\..\ToolForge\Web\vendor\three.module.min.js'
$encoding = [System.Text.UTF8Encoding]::new($false)
$module = [IO.File]::ReadAllText($upstream).Replace([string][char]13, '')
$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = [BitConverter]::ToString($sha.ComputeHash($encoding.GetBytes($module))).Replace('-', '') }
finally { $sha.Dispose() }
if ($digest -ne '99FDAC6BA0B8FC902F347CE39B37D2DA76A1C8F514CD0E886EDAAA27DD565667') {
    throw 'Three.js changed. Review the World Map binding cache against WebGLBindingStates before building.'
}

function Get-MapRendererOffset([string]$Pattern) {
    $offset = $module.IndexOf($Pattern, [StringComparison]::Ordinal)
    if ($offset -lt 0 -or $module.LastIndexOf($Pattern, [StringComparison]::Ordinal) -ne $offset) {
        throw "Cannot uniquely locate the Three.js binding operation $Pattern"
    }
    return $offset
}

$factory = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'binding-index.js')).Replace([string][char]13, '')
$start = Get-MapRendererOffset 'function Xn(e,t){const n=e.getParameter(e.MAX_VERTEX_ATTRIBS),i={},r=c(null);'
$init = Get-MapRendererOffset 'let a=r,o=!1;function s(t){return e.bindVertexArray(t)}'
$register = Get-MapRendererOffset 'd[r.id]=u);let f=u[o];'
$dispose = Get-MapRendererOffset 'dispose:function(){h();for(const e in i){const t=i[e];for(const e in t){const n=t[e];'
$end = Get-MapRendererOffset 'initAttributes:d,enableAttribute:u,disableUnusedAttributes:p'
if (-not ($start -lt $init -and $init -lt $register -and $register -lt $dispose -and $dispose -lt $end)) {
    throw 'Invalid Three.js binding cache offsets.'
}
$hooks = 'dispose:function(){h();mapBindings.clear()},releaseStatesOfGeometry:mapBindings.geometry,releaseStatesOfObject:mapBindings.object,releaseStatesOfProgram:mapBindings.program,'
$module = $module.Substring(0,$dispose) + $hooks + $module.Substring($end)
$module = $module.Insert($register + 'd[r.id]=u'.Length, ',mapBindings.track(n.id,l,r.id,d,u)')
$module = $module.Insert($init, 'const mapBindings=createMapBindingIndex(i,l);')
$module = $module.Insert($start, [char]10 + $factory + [char]10)
$world = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'identity-culling.js')).Replace([string][char]13, '')
$project = Get-MapRendererOffset 'function at(e,t,n,i){if(!1===e.visible)return;'
$module = $module.Insert($project, [char]10 + $world + [char]10)
function Set-MapRendererExpression([string]$Expected, [string]$Replacement) {
    $offset = Get-MapRendererOffset $Expected
    $script:module = $module.Remove($offset, $Expected.Length).Insert($offset, $Replacement)
}

# A surviving texture or mesh can have both pre-loss and post-restore
# listeners. Keep the same callback identity for add, has and remove.
$disposal = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'context-disposal.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function pi(e,t,n,i){const r={},a=new WeakMap;'), [char]10 + $disposal + [char]10)
Set-MapRendererExpression 'function pi(e,t,n,i){const r={},a=new WeakMap;' 'function pi(e,t,n,i){o=mapContextDisposal(e,o);const r={},a=new WeakMap;'
Set-MapRendererExpression 'function gi(e,t,n,i,r){let a=new WeakMap;' 'function gi(e,t,n,i,r){o=mapContextDisposal(e,o);let a=new WeakMap;'
Set-MapRendererExpression 'function va(e,n,i,r,a,o,s){const l=n.has("WEBGL_multisampled_render_to_texture")' 'function va(e,n,i,r,a,o,s){U=mapContextDisposal(e,U);w=mapContextDisposal(e,w);const l=n.has("WEBGL_multisampled_render_to_texture")'
Set-MapRendererExpression 'function Aa(e,t,n,i){let r={},a={},o=[];' 'function Aa(e,t,n,i){u=mapContextDisposal(e,u);let r={},a={},o=[];'
# Fn is WebGLAttributes. Resolve interleaved data first, leave the native
# GLBufferAttribute branch intact, and mark only successful updates.
$versions = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'attribute-version.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function Fn(e){const t=new WeakMap;return{get:'), [char]10 + $versions + [char]10)
Set-MapRendererExpression 'function Fn(e){const t=new WeakMap;return{get:' 'function Fn(e){const lifetime={},t=new WeakMap;return{get:'
Set-MapRendererExpression 'i&&(e.deleteBuffer(i.buffer),t.delete(n))},update:function(n,i){if(n.isInterleavedBufferAttribute' @'
if(i){
  const mark=n[mapUploadVersion];
  if(mark && mark.input===n && mark.owner===lifetime) mark.owner=null;
  e.deleteBuffer(i.buffer);
  t.delete(n);
}},update:function(n,i){if(n.isInterleavedBufferAttribute
'@
Set-MapRendererExpression '}))}const r=t.get(n);if(void 0===r)t.set(n,function(t,n){const i=t.array' @'
}))}
const mark=n[mapUploadVersion];
if(mark && mark.input===n && mark.owner===lifetime && mark.version===n.version) return;
const r=t.get(n);if(void 0===r)t.set(n,function(t,n){const i=t.array
'@
Set-MapRendererExpression '(r.buffer,n,i),r.version=n.version}}}}const Bn=' @'
(r.buffer,n,i),r.version=n.version}
rememberUpload(n,lifetime,t.get(n),mark);
}}}const Bn=
'@
# jr is r185 WebGLProgram. A exists after first use, C indicates a
# completed link or a driver without KHR_parallel_shader_compile.
$retirement = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'program-retirement.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function jr(e,t,n,i){const r=e.getContext(),a=n.defines;'), [char]10 + $retirement + [char]10)
Set-MapRendererExpression 'i.releaseStatesOfProgram(this),r.deleteProgram(h),this.program=void 0' 'i.releaseStatesOfProgram(this),(void 0===A?mapReleaseUnusedLink(r,h,T,x,C):r.deleteProgram(h)),this.program=void 0'

$surfaces = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'surface-uniforms.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function Ra(e,t){'), [char]10 + $surfaces + [char]10)
Set-MapRendererExpression 'function Ra(e,t){' 'function Ra(e,t){const mapFog={};'
Set-MapRendererExpression 'n.color.getRGB(t.fogColor.value,scrapLabUnlitColorSpace(e))' 'mapFogColor(mapFog,e.info.render.frame,n.color,t.fogColor.value,scrapLabUnlitColorSpace(e))'
Set-MapRendererExpression 'case 35665:return Oi;' 'case 35665:return mapSetVec3;'
$refresh = 'Ne.refreshMaterialUniforms(U,i,re,ie,w.state.transmissionRenderTarget[e.id])'
Set-MapRendererExpression $refresh ('(i.scraplabStaticUV&&mapRefreshSurface(S,i,U)||' + $refresh + ')')
Set-MapRendererExpression '(!e.frustumCulled||de.intersectsObject(e))' '(!e.frustumCulled||mapFrustumTest(de,e))&&(!e.scraplabFrustumTest||e.scraplabFrustumTest(de))&&(!e.scraplabWaterTest||!q||!q.scraplabWaterProjection||e.scraplabWaterTest(de))'
Set-MapRendererExpression '_e.applyMatrix4(e.matrixWorld).applyMatrix4(pe)' '(mapWorldSpace(e)?_e:_e.applyMatrix4(e.matrixWorld)).applyMatrix4(pe)'
Set-MapRendererExpression 'e.modelViewMatrix.multiplyMatrices(n.matrixWorldInverse,e.matrixWorld)' '(mapWorldSpace(e)?e.modelViewMatrix.copy(n.matrixWorldInverse):e.modelViewMatrix.multiplyMatrices(n.matrixWorldInverse,e.matrixWorld))'
# Water needs only the portion that its displaced samples can reach. Keep
# the original projection and sort depth and narrow only r185's cull planes.
Set-MapRendererExpression 'de.setFromProjectionMatrix(pe,Nn,t.reversedDepth)' 'de.setFromProjectionMatrix(q&&q.scraplabWaterProjection||pe,Nn,t.reversedDepth)'
# Let the map check the actual opaque draws before projecting its deferred
# batches. All objects still pass through Three's own projection and sort.
Set-MapRendererExpression 'this.sortObjects=!0,this.clippingPlanes=[]' 'this.sortObjects=!0,this.scraplabOrderedOpaque=null,this.scraplabDetailOrder=null,this.scraplabReceiverRanges=true,this.clippingPlanes=[]'
# Consecutive unmasked and cutout ranges share one sort object and depth.
# Keep separate buffers so only the cutout vertices need two receiver UVs.
Set-MapRendererExpression 's&&s.visible&&U.push(e,t,s,n,_e.z,o)' 's&&s.visible&&U.push(e,o.scraplabReceiverRange?we.update(o.scraplabReceiverRange):t,s,n,_e.z,o)'
Set-MapRendererExpression 'at(e,t,0,G.sortObjects),U.finish()' 'at(e,t,0,G.sortObjects),G.scraplabOrderedOpaque&&G.scraplabOrderedOpaque(U.opaque,e,t,at,G.sortObjects,null===ae),U.finish()'
Set-MapRendererExpression 'U.sort(ae,oe,t.reversedDepth),ve=' 'U.sort(ae,oe,t.reversedDepth),G.scraplabDetailOrder&&G.scraplabDetailOrder(U.transparent,e,t,we,null===oe),ve='
$upload = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'texture-rows.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function createMapBindingIndex('), [char]10 + $upload + [char]10)
Set-MapRendererExpression '0===o.length)i.texSubImage2D(e.TEXTURE_2D,0,0,0,n.width,n.height,r,a,n.data)' '0===o.length)mapUploadData(e,i,t,n,r,a)'
# Each in-flight texture uses a private GL handle. An ordinary binding sees
# only a completed upload, and Three takes ownership via its own source cache.
Set-MapRendererExpression 'this.setTexture2D=F,this.setTexture2DArray=' 'this.scraplabStageTexture=t=>mapStageTexture(e,i,t,o,C,L,a.maxTextureSize),this.setTexture2D=F,this.setTexture2DArray='
Set-MapRendererExpression 'this.initTexture=function(e){e.isCubeTexture?' 'this.scraplabStageTexture=t=>be.scraplabStageTexture(t),this.initTexture=function(e){e.isCubeTexture?'
Set-MapRendererExpression 'a[o]={texture:e.createTexture(),usedTimes:0},s.memory.textures++,i=!0' 'a[o]={texture:mapAllocateTexture(e,n),usedTimes:0},s.memory.textures++,i=!0'
Set-MapRendererExpression 'E?(S&&i.texStorage2D(e.TEXTURE_2D,b,_,t.width,t.height),M&&function' 'E?mapStagedHandles.get(n)?.taken?void 0:(S&&i.texStorage2D(e.TEXTURE_2D,b,_,t.width,t.height),M&&function'
# These named functions stay inside their existing renderer or VAO manager.
# r185 uses immediately invoked closures at all three sites. Their inputs are
# parameters and long-lived renderer state. Keep the version-pinned bodies.
function Move-MapDrawHelper([string]$StartToken, [string]$EndToken, [string]$Scope, [string]$Name) {
    $first = Get-MapRendererOffset $StartToken
    $after = (Get-MapRendererOffset $EndToken) + 1
    if ($first -ge $after -or $module[$after-1] -ne '}') { throw "Invalid draw helper $Name" }
    $helper = 'function ' + $Name + $module.Substring($first+8, $after-$first-8)
    $script:module = $module.Remove($first, $after-$first).Insert($first, $Name)
    $script:module = $module.Insert((Get-MapRendererOffset $Scope), $helper)
}
$setup = 'return{setup:function(n,r,l,h,_){let v=!1;'
Move-MapDrawHelper 'function(t,n,r,a){const o=!0===a.wireframe;let s=i[n.id];' '}(n,h,l,r);a!==E' $setup 'chooseState'
Move-MapDrawHelper 'function(e,t,n,i){const r=a.attributes,o=t.attributes;' '}(n,h,l,_),v&&function' $setup 'bindingsChanged'
Move-MapDrawHelper 'function(e,t,n,i,r){!0!==t.isScene' '}(e,t,n,i,r);xe.setMaterial(i,o);' 'function at(e,t,n,i){if(!1===e.visible)return;' 'mapDrawProgram'
# Remember one geometry/program lookup for a hot draw. An instanced object's
# VAO owns its instance attributes. Other geometries share the zero slot.
# The entry points at the wireframe variants that release() empties in place.
# This keeps invalidation identical for disposal, shader release and reset.
Set-MapRendererExpression 'function chooseState(t,n,r,a){const o=!0===a.wireframe;let s=i[n.id];' @'
const mapLastState=new WeakMap();
function chooseState(t,n,r,a){
  const o=!0===a.wireframe;
  const key=t.isInstancedMesh===true?t:n, last=mapLastState.get(key);
  if (last!==undefined && last.geometry===n.id && last.program===r.id) {
    const state=last.variants[o];
    if (state!==undefined) return state;
  }
  let s=i[n.id];
'@
Set-MapRendererExpression 'let f=u[o];void 0===f&&(f=c(e.createVertexArray()),u[o]=f);return f}' @'
  let f=u[o];void 0===f&&(f=c(e.createVertexArray()),u[o]=f);
  if (last===undefined) mapLastState.set(key,{geometry:n.id,program:r.id,variants:u});
  else {last.geometry=n.id; last.program=r.id; last.variants=u;}
  return f;
}
'@
# r185 compile() takes the clip count from the last draw. A hidden
# interior prepared while an unclipped overlay is visible would link the
# wrong program. Only private warmup carriers opt in. Never change the
# active camera's uniform values or the next real draw's clip counts.
Set-MapRendererExpression 'function et(e,t,n){!0===e.transparent' @'
function et(e,t,n){
  const planes=n.scraplabCompilePlanes;
  if(planes===undefined)return mapCompileMaterial(e,t,n);
  const count=Fe.numPlanes,intersection=Fe.numIntersection;
  try{
    Fe.numPlanes=planes;Fe.numIntersection=0;
    return mapCompileMaterial(e,t,n);
  }finally{Fe.numPlanes=count;Fe.numIntersection=intersection}
}
function mapCompileMaterial(e,t,n){!0===e.transparent
'@
# Reuse the alternate color-space variant only after all original version,
# clipping, light, object and material checks. Leave the actual uniform
# upload, draw and release code in WebGLRenderer.
$variant = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'output-variant.js')).Replace([string][char]13, '')
$module = $module.Insert((Get-MapRendererOffset 'function mapDrawProgram(e,t,n,i,r){'), [char]10 + $variant + [char]10)
Set-MapRendererExpression 'function dt(e,t,n){!0!==t.isScene&&(t=ge);const i=Ae.get(e),r=w.state.lights' 'function dt(e,t,n){!0!==t.isScene&&(t=ge);const i=Ae.get(e);i.mapAlternate=null;const r=w.state.lights'
Set-MapRendererExpression 'M.state.version||S.outputColorSpace!==s||r.isBatchedMesh' 'M.state.version||r.isBatchedMesh'
Set-MapRendererExpression 'let x=S.currentProgram;!0===T&&(x=dt(i,t,r),V&&i.isNodeMaterial&&V.onUpdateProgram(i,x,S));' @'
let x=S.currentProgram;
if(T || S.outputColorSpace!==s){
  x=T?dt(i,t,r):mapChangeOutput(i,t,r,S,s,M.state);
  if(V&&i.isNodeMaterial)V.onUpdateProgram(i,x,S);
}
'@
[IO.File]::WriteAllText($Destination, $module, $encoding)
