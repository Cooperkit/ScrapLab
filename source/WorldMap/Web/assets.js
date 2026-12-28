import {mapJson} from './view.js';
import {flowMaterial} from './asset-flow.js';
import {frameWedge,wedgeMaps,installWedgeFrame} from './wedge-frame.js';
import {installNativeBacking,nativeBacking,bindNativeView,textureStorage,compactInteriorImage} from './tga-source.js';
import {PlacementRays,installPlacementCull} from './placement-rays.js';
import {canSectionBlock,installBlockSection,sectionBlockShader} from './block-section.js';
import {decodePlacementPage} from './placement-page.js';
import {AssetDecodePool,decodedTexture,decodedModel} from './asset-decode.js';
import {decodeOgreMesh} from './ogre-mesh.js';
import {batchModelParts,indexModelSurfaces} from './asset-batching.js';
import {AssetRenderBatcher} from './asset-render-batching.js';
import {TextureReadinessQueue,materialTextures,stagedMeshVisibility} from './texture-readiness.js';
import {FBXLoader} from './vendor/loaders/FBXLoader.js';
import {TGALoader} from './vendor/loaders/TGALoader.js';
import {ColladaLoader} from './vendor/loaders/ColladaLoader.js';
import {hasMapTooltip} from './view.js';
import {accelerateProjectedPicks} from './decal-projection-data.js';
import {PausedDecalStages,excludedReceiver,disposeProjectedPages,projectDecalGeometry,projectedDecalMaterials,warmProjectedDecals,retainDecalReceivers,DecalProjectionRefresh} from './decals.js';
import {coalesceProjectedDecalGroups} from './decal-group-coalescing.js';

// Keep all authored decal layers between ordinary transparent geometry and
// liquid surfaces. Explicit order is independent of atlas fetch/camera depth.
export function decalRenderOrder(layer){return 2+Math.atan(Number(layer)||0)/Math.PI}
export function decalTint(value){
 const raw=String(value||'');
 return {color:/^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(raw)?raw.slice(0,7):'#ffffff',
  alpha:/^#[0-9a-f]{8}$/i.test(raw)?parseInt(raw.slice(7,9),16)/255:1};
}
export function createDecalGeometry(THREE,items,definitions,heightScale=1){
 const positions=[],uvs=[],colors=[],indices=[],facePlacements=[];
 for(const item of [...items].sort((a,b)=>a.stableId.localeCompare(b.stableId))){
  const def=definitions.get(item.definitionId),region=def.atlasRegion,cols=def.atlasColumns,rows=def.atlasRows;
  const base=positions.length/3,q=sceneQuaternion(THREE,item.rotation),center=scenePosition(THREE,item.position,heightScale);
  const sx=signedScale(item.scale.x),sy=signedScale(item.scale.y);
  for(const corner of [[-.5,-.5],[.5,-.5],[.5,.5],[-.5,.5]]){
   const point=new THREE.Vector3(corner[0]*sx,0,-corner[1]*sy).applyQuaternion(q).add(center);
   point.y+=.035;positions.push(point.x,point.y,point.z);
  }
  const u0=region[0]/cols,u1=(region[1]+1)/cols,v0=1-(region[3]+1)/rows,v1=1-region[2]/rows;
  uvs.push(u0,v0,u1,v0,u1,v1,u0,v1);
  const paint=decalTint(item.color),tint=new THREE.Color(paint.color);
  for(let i=0;i<4;i++)colors.push(tint.r,tint.g,tint.b,paint.alpha);
  indices.push(base,base+1,base+2,base,base+2,base+3);facePlacements.push(item,item);
 }
 const geometry=new THREE.BufferGeometry();
 geometry.setAttribute('position',new THREE.Float32BufferAttribute(positions,3));
 geometry.setAttribute('uv',new THREE.Float32BufferAttribute(uvs,2));
 geometry.setAttribute('color',new THREE.Float32BufferAttribute(colors,4));
 geometry.setIndex(indices);geometry.computeBoundingSphere();geometry.userData.assetFacePlacements=facePlacements;
 return geometry;
}

export const ASSET_HIDE_ZOOM=2.3;
export const ASSET_SHOW_ZOOM=2.5;
export const ASSET_FADE_MS=200;

const FAMILY_COLORS={vegetation:0x8fcf58,rocks:0xb5bdb7,structures:0xe0a45a,roads:0xf0c45b,ground:0x9cca66,creations:0x55d8f2,loose:0xf28a45};
const ENVIRONMENT_FAMILIES=['vegetation','rocks','structures','roads','ground'];
const PHYSICAL_FAMILIES=['creations','loose'];
const FAMILY_ORDER=[...ENVIRONMENT_FAMILIES,...PHYSICAL_FAMILIES];
const LIQUID_COLORS={'WATER':0x2088b7,'SEWER WATER':0x527c58,'CHEMICAL':0xee148a,'OIL':0x09080e,'LAVA':0xf15a24};
const v=(o,a,b)=>o?.[a]??o?.[b];
const number=(n,f=0)=>Number.isFinite(+n)?+n:f;
const cssColor=value=>/^#[0-9a-f]{6}$/i.test(value||'')?value:null;
const channelKey=value=>String(value||'').toLowerCase().replace(/[^a-z0-9]/g,'');
function physicalPaintSource(value){const kind=String(value||'').toUpperCase();return kind.startsWith('CREATION_')||kind.startsWith('BLUEPRINT_')}
function paintedMaterialProfile(visual){return channelKey(visual?.metalProfile).includes('painted')}
function composePaintedTexel(paint,diffuse,alpha){const amount=Math.max(0,Math.min(1,number(alpha))),base=Array.from(paint||[1,1,1]),surface=Array.from(diffuse||[0,0,0]);return[0,1,2].map(index=>number(base[index],1)*(1-amount)+number(surface[index])*amount)}
const nextFrame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
const yieldTurn=()=>new Promise(resolve=>setTimeout(resolve,0));

function physicalCreationOwnerId(value){
 const stableId=String(value?.stableId??value??''),prefix='world-asset:creation:';
 if(!stableId.toLowerCase().startsWith(prefix))return'';
 const owner=stableId.slice(prefix.length).split(':',1)[0];
 return/^[0-9a-f]{24}$/i.test(owner)?owner.toLowerCase():''
}

function visiblePaint(value,fallback){
 const css=cssColor(value),base=cssColor(fallback)||'#9b704b';if(!css)return base;
 const source=[1,3,5].map(i=>parseInt(css.slice(i,i+2),16)),ground=[1,3,5].map(i=>parseInt(base.slice(i,i+2),16)),peak=Math.max(...source),weight=peak<96?.20:.58;
 const channels=source.map((channel,index)=>Math.round(channel*weight+ground[index]*(1-weight)));
 return`#${channels.map(channel=>channel.toString(16).padStart(2,'0')).join('')}`
}
function familyGeometry(THREE,family,quality){
 if(family==='vegetation')return new THREE.ConeGeometry(.5,1,quality==='LOW'?4:7);
 if(family==='rocks')return new THREE.DodecahedronGeometry(.5,0);
 if(family==='roads')return new THREE.BoxGeometry(1,.08,1);
 if(family==='ground')return new THREE.PlaneGeometry(1,1);
 return new THREE.BoxGeometry(1,1,1)
}
// Identical unit shapes can be shared across loading cells. Tint, placement
// matrices, definition swaps and selection remain independent for each mesh.
function sharedProxyShape(owner, family, quality) {
 const shape = family==='vegetation' ? (quality==='LOW'?'cone4':'cone7') :
  (family==='rocks'||family==='roads'||family==='ground') ? family : 'box';
 const cache = owner.proxyShapes ??= new Map();
 let geometry = cache.get(shape);
 if (!geometry) {
  geometry = familyGeometry(owner.THREE,family,quality);
  cache.set(shape,geometry);
 }
 return geometry;
}
// Consecutive opaque temporary shapes use unique material IDs and immutable
// unit geometry. Their sort order is fixed even when a definition finishes
// loading between frames. Only the render pass borrows this combined mesh.
// Selection, projection, frame bounds and refinement keep the actual sources.
function prepareProxyDraws(system,chunk,sources) {
 // These pages contain only consecutively-created opaque materials. Allocate
 // the draw right here, before the next page or exact mesh gets its material
 // id. Preserve the order of paints, including coplanar loading shapes.
 if(system.terrain?.indoor&&sources.length>1){
  const first=sources[0],family=first.userData.family;
  if((family==='creations'||family==='loose')&&sources.every(s=>s.userData.family===family&&
     s.geometry===first.geometry&&s.material.scraplabProxyTint&&!s.instanceColor)){
   const capacity=sources.reduce((n,s)=>n+s.count,0);
   if(capacity<=4096){
    const ink=new system.THREE.MeshBasicMaterial({color:0xffffff,depthWrite:true,fog:false});
    const run={chunk,sources:new Set(sources),capacity,mask:[],prior:[],batch:null,ink};
    (system.proxyDraws??=new Set()).add(run);
    for(const s of sources)s.scraplabProxyRun=run;
    return;
   }
  }
 }
 let start=0;
 while(start<sources.length){
  const first=sources[start],m=first.material;
  let stop=start+1,capacity=first.count;
  if(!m.transparent&&m.side===system.THREE.FrontSide){
   while(stop<sources.length){
    const next=sources[stop],other=next.material;
    if(next.geometry!==first.geometry||other!==m||
       !other.color.equals(m.color)||other.transparent||other.side!==m.side||
       capacity+next.count>4096)break;
    capacity+=next.count;stop++;
   }
  }
  if(stop-start>=2){
   const run={chunk,sources:new Set(sources.slice(start,stop)),capacity,mask:[],prior:[],batch:null};
   (system.proxyDraws??=new Set()).add(run);
   for(const s of run.sources)s.scraplabProxyRun=run;
  }
  start=stop;
 }
}
function releaseProxyDraw(system,source){
 const run=source.scraplabProxyRun;
 if(!run)return;
 source.scraplabProxyRun=null;
 run.sources.delete(source);run.prior.length=0;
 if(run.sources.size>=2){
  if(run.batch?.material===source.material)run.batch.material=run.sources.values().next().value.material;
  return;
 }
 for(const s of run.sources)s.scraplabProxyRun=null;
 system.proxyDraws.delete(run);
 run.batch?.dispose();run.ink?.dispose();
 run.batch=null;
}
function packProxyDraw(system,run,camera,frustum,skipped,identity){
 const {sources,chunk}=run,T=system.THREE;
 const first=sources.values().next().value,material=first.material;
 if(material.transparent||material.side!==T.FrontSide||!material.depthWrite)return;
 const prior=run.prior,mask=run.mask;
 let count=0,dirty=false;
 for(const source of sources){
  // Reuse the frustum result for fixed, identity-world loading shapes.
  // Borrow visibility only for the duration of the same overhead draw.
  if(identity&&source.visible&&source.frustumCulled&&source.userData.assetFixedProxy&&
     source.boundingSphere&&!frustum.intersectsSphere(source.boundingSphere)&&
     source.parent===chunk.group&&!source.children.length&&!source.matrixAutoUpdate&&
     !source.matrixWorldNeedsUpdate&&source.matrixWorld.equals(identity)&&source.matrix.equals(identity)&&
     !chunk.group.matrixWorldNeedsUpdate&&!chunk.group.matrixAutoUpdate&&
     chunk.group.matrix.equals(identity)&&chunk.group.matrixWorld.equals(identity)){
   skipped.push(source);source.visible=false;continue;
  }
  const m=source.material;
  if(source.parent!==chunk.group||source.geometry!==first.geometry||source.renderOrder||
     source.matrixAutoUpdate||!source.isInstancedMesh||m.transparent||!m.depthWrite||
     m.side!==material.side||m.opacity!==material.opacity||!run.ink&&!m.color.equals(material.color)||
     run.ink&&(source.instanceColor||!m.scraplabProxyTint||m.map||m.wireframe)||
     source.onBeforeRender!==T.Object3D.prototype.onBeforeRender||
     source.onAfterRender!==T.Object3D.prototype.onAfterRender){mask.length=0;return}
  if(!source.visible||!m.visible||!source.layers.test(camera.layers)||
     (source.frustumCulled&&!frustum.intersectsObject(source)))continue;
  if(source!==prior[mask.length])dirty=true;
  if(run.ink&&!source.scraplabDrawColor?.equals(m.color))dirty=true;
  mask.push(source);
  count+=source.count;
 }
 if(mask.length<2||count>run.capacity){mask.length=0;return}
 let batch=run.batch;
 if(!batch){
  batch=run.batch=new T.InstancedMesh(first.geometry,run.ink||material,run.capacity);
  if(run.ink)batch.instanceColor=new T.InstancedBufferAttribute(new Float32Array(run.capacity*3),3).setUsage(T.DynamicDrawUsage);
  batch.instanceMatrix.setUsage(T.DynamicDrawUsage);
  batch.matrixAutoUpdate=false;batch.frustumCulled=false;
  batch.userData={scraplabLoadingDraw:true};
 }
 if(dirty||prior.length!==mask.length){
  let at=0;
  prior.length=0;
  for(const source of mask){
   batch.instanceMatrix.array.set(source.instanceMatrix.array,at);
   if(run.ink){
    const tint=source.material.color;
    (source.scraplabDrawColor??=new T.Color()).copy(tint);
    for(let i=0;i<source.count;i++)batch.setColorAt(at/16+i,tint);
   }
   at+=source.count*16;prior.push(source);
  }
  batch.count=count;
  batch.instanceMatrix.needsUpdate=true;
  if(run.ink)batch.instanceColor.needsUpdate=true;
 }
 if(run.ink)run.ink.opacity=material.opacity;else batch.material=mask[0].material;
 for(const source of mask)source.visible=false;
 // A batcher can already have swapped this child array. Borrow that exact
 // array for this draw and unwind in reverse order before its parent restores.
 run.children=chunk.group.children;
 batch.parent=chunk.group;
 run.children.push(batch);
 return true;
}
// Loading footprints are planar quads. Preserve the back/front sequence by
// combining only consecutive meshes with the same unambiguous facing. A mixed
// or edge-on surface is an ordering barrier, as are the terrain line layers.
function outlineFacing(g){
 const a=g.attributes.position.array, ix=g.index.array;
 let facing=0;
 for(let i=0;i<ix.length;i+=3){
  const j=ix[i]*3,k=ix[i+1]*3,h=ix[i+2]*3;
  const ax=a[k]-a[j],ay=a[k+1]-a[j+1],az=a[k+2]-a[j+2];
  const bx=a[h]-a[j],by=a[h+1]-a[j+1],bz=a[h+2]-a[j+2];
  const nx=ay*bz-az*by,ny=az*bx-ax*bz,nz=ax*by-ay*bx;
  const sign=Math.sign(ny);
  if(!(ny*ny>.01*(nx*nx+nz*nz))||(facing&&facing!==sign))return 0;
  facing=sign;
 }
 return facing;
}
function outlinePage(T,slots,index,vertices,list,first,end,paired=false){
 let slot=slots[index];
 if(!slot||slot.pos.count<vertices){
  const capacity=2**Math.ceil(Math.log2(Math.max(vertices,64)));
  const g=new T.BufferGeometry(),pos=new T.BufferAttribute(new Float32Array(capacity*3),3).setUsage(T.DynamicDrawUsage);
  const uv=new Float32Array(capacity*2),ix=new Uint16Array(capacity*1.5);
  for(let v=0,j=0;v<capacity;v+=4){
   uv[v*2+2]=uv[v*2+4]=uv[v*2+5]=uv[v*2+7]=1;
   ix[j++]=v;ix[j++]=v+1;ix[j++]=v+2;ix[j++]=v;ix[j++]=v+2;ix[j++]=v+3;
  }
  g.setAttribute('position',pos);g.setAttribute('footprintUv',new T.BufferAttribute(uv,2));
  g.setIndex(new T.BufferAttribute(ix,1));g.boundingSphere=new T.Sphere();
  const face=paired?new T.BufferAttribute(new Uint8Array(capacity),1).setUsage(T.DynamicDrawUsage):null;
  if(face)g.setAttribute('footprintFront',face);
  slot?.g.dispose();
  slots[index]=slot={g,pos,face,ids:[]};
 }
 const {g,pos,ids,face}=slot;
 let dirty=ids.length!==end-first;
 for(let i=first;!dirty&&i<end;i++)dirty=ids[i-first]!==list[i].mesh.geometry.id;
 if(dirty){
  let at=0;ids.length=end-first;
  for(let i=first;i<end;i++){
   const source=list[i].mesh.geometry;
   ids[i-first]=source.id;
   // Match each original mesh's complete back draw followed by its
   // complete front draw, even for mixed or almost edge-on placements.
   const xyz=source.attributes.position.array;
   pos.array.set(xyz,at);
   if(paired){
    face.array.fill(0,at/3,(at+xyz.length)/3);
    at+=xyz.length;
    pos.array.set(xyz,at);
    face.array.fill(1,at/3,(at+xyz.length)/3);
   }
   at+=xyz.length;
  }
  pos.clearUpdateRanges();pos.addUpdateRange(0,at);pos.needsUpdate=true;
  if(face){face.clearUpdateRanges();face.addUpdateRange(0,at/3);face.needsUpdate=true}
  g.setDrawRange(0,vertices*1.5);
  g.boundingSphere.copy(list[first].mesh.geometry.boundingSphere);
 }
 return g;
}
function renderLoadingOutlines(system,camera,frustum,draw){
 const outlines=system.loadingOutlines;
 if(!outlines||outlines.size<3||!camera.isOrthographicCamera||
    Math.abs(camera.matrixWorld.elements[9])<.999999||system.terrain?.mode!=='GAME MAP'||
    system.terrain.lines?.children.some(line=>line.visible))return draw();
 const T=system.THREE,slots=system.outlineSlots??=[],identity=system.proxyIdentity??=new T.Matrix4();
 const point=system.outlinePoint??=new T.Vector3(),list=[];
 for(const mesh of outlines){
  if(!mesh.visible||!mesh.parent?.visible)continue;
  const g=mesh.geometry,s=g.boundingSphere;
  if(!s||mesh.material!==system.proxyOutline||!mesh.frustumCulled||mesh.renderOrder!==5||
     mesh.layers.mask!==1||mesh.parent.renderOrder!==0||!mesh.matrixWorld.equals(identity))return draw();
  if(!frustum.intersectsSphere(s))continue;
  const facing=mesh.scraplabOrientation??=outlineFacing(g);
  list.push({mesh,z:point.copy(s.center).applyMatrix4(system.proxyProjection).z,facing});
 }
 if(list.length<3)return draw();
 list.sort((a,b)=>b.z-a.z||a.mesh.id-b.mesh.id);
 const changed=[],hidden=[];
 try{
  let page=0;
  for(let i=0;i<list.length&&page<8;){
   const first=i++,{mesh,facing}=list[first];
   const m=mesh.material;
   // Other order-5 draws (terrain lines) were excluded above. Keep the
   // unmodified two-pass path for small sets and unfamiliar material state.
   if(list.length>=10&&m.transparent&&m.side===T.DoubleSide&&!m.forceSinglePass&&
      m.visible&&!m.depthWrite&&!m.depthTest&&m.blending===T.NormalBlending&&
      m.alphaTest===0&&m.map===null&&m.alphaMap===null){
    let size=mesh.geometry.attributes.position.count;
    while(i<list.length&&size+list[i].mesh.geometry.attributes.position.count<=16384)
     size+=list[i++].mesh.geometry.attributes.position.count;
    if(i-first<2)continue;
    const material=system.pairedOutline??=createProxyOutline(T,true);
    material.opacity=m.opacity;material.color=m.color;
    const g=outlinePage(T,system.pairedSlots??=[],page++,size*2,list,first,i,true);
    changed.push(mesh,mesh.geometry,m);mesh.geometry=g;mesh.material=material;
    for(let j=first+1;j<i;j++){hidden.push(list[j].mesh);list[j].mesh.visible=false}
    continue;
   }
   if(!facing)continue;
   let count=mesh.geometry.attributes.position.count;
   while(i<list.length&&list[i].facing===facing){
    const size=list[i].mesh.geometry.attributes.position.count;
    if(count+size>16384)break;
    count+=size;i++;
   }
   if(i-first<2)continue;
   const g=outlinePage(T,slots,page++,count,list,first,i);
   changed.push(mesh,mesh.geometry,m);mesh.geometry=g;
   for(let j=first+1;j<i;j++){hidden.push(list[j].mesh);list[j].mesh.visible=false}
  }
  return draw();
 }finally{
  for(let i=0;i<changed.length;i+=3){changed[i].geometry=changed[i+1];changed[i].material=changed[i+2]}
  for(const mesh of hidden)mesh.visible=true;
 }
}
export function renderProxyShapes(system,camera,draw){
 if((!system.proxyDraws?.size&&!system.loadingOutlines?.size)||!system.root.visible||system.visibilityAlpha<.999||
    camera.isArrayCamera||system.drawingProxies)return draw();
 const T=system.THREE;
 camera.updateWorldMatrix(true,false);
 const frustum=(system.proxyFrustum??=new T.Frustum()).setFromProjectionMatrix(
  (system.proxyProjection??=new T.Matrix4()).multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse),
  camera.coordinateSystem,camera.reversedDepth);
 const active=system.activeProxyDraws??=[],skipped=system.outsideProxyDraws??=[];
 const identity=camera.isOrthographicCamera&&system.renderBatcher?.active&&(system.proxyIdentity??=new T.Matrix4());
 system.drawingProxies=true;
 try{
  for(const run of system.proxyDraws||[])if(run.chunk.group.visible&&packProxyDraw(system,run,camera,frustum,skipped,identity))active.push(run);
  return renderLoadingOutlines(system,camera,frustum,draw);
 }finally{
  for(let i=active.length-1;i>=0;i--){
   const run=active[i],children=run.children;
   if(children[children.length-1]===run.batch)children.pop();
   else{const at=children.indexOf(run.batch);if(at>=0)children.splice(at,1)}
   run.children=null;run.batch.parent=null;
   for(const source of run.mask)source.visible=true;
   run.mask.length=0;
  }
  for(const source of skipped)source.visible=true;
  active.length=skipped.length=0;
  system.drawingProxies=false;
 }
}
export function createProxyOutline(T,paired=false) {
 const material=new T.MeshBasicMaterial({color:0x68dded,transparent:true,opacity:.8,depthTest:false,depthWrite:false,side:T.DoubleSide});
 material.onBeforeCompile=shader=>{
  shader.vertexShader='attribute vec2 footprintUv; varying vec2 vFootprintUv;\n'+shader.vertexShader;
  shader.vertexShader=shader.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nvFootprintUv = footprintUv;');
  shader.fragmentShader='varying vec2 vFootprintUv;\n'+shader.fragmentShader;
  shader.fragmentShader=shader.fragmentShader.replace('#include <color_fragment>',`#include <color_fragment>
   vec2 edgeDistance = min(vFootprintUv, 1.0 - vFootprintUv) / max(fwidth(vFootprintUv), vec2(0.00001));
   float border = 1.0 - smoothstep(1.0, 2.0, min(edgeDistance.x, edgeDistance.y));
   diffuseColor.a *= border;
  `);
  if(paired){
   shader.vertexShader='attribute float footprintFront; flat out float vFront;\n'+shader.vertexShader
    .replace('#include <begin_vertex>','#include <begin_vertex>\nvFront = footprintFront;');
   // Face selection is left to the GPU's own rasterization rules. Never
   // guess the winding of a clipped or subpixel triangle on the CPU.
   shader.fragmentShader='flat in float vFront;\n'+shader.fragmentShader
    .replace('diffuseColor.a *= border;','diffuseColor.a *= border;\nif ((vFront > .5) != gl_FrontFacing) discard;');
  }
 };
 if(paired){
  material.forceSinglePass=true;
  material.customProgramCacheKey=()=> 'scraplab-decal-loading-paired-v1';
  return material;
 }
 material.customProgramCacheKey=()=> 'scraplab-decal-loading-outline-v1';
 return proxyPasses(T,material);
}
function proxyPasses(T,material){
 const passes=[T.FrontSide,T.BackSide].map(side=>{
  const pass=material.clone();
  pass.side=side;
  pass.color=material.color;
  pass.onBeforeCompile=material.onBeforeCompile;
  pass.customProgramCacheKey=material.customProgramCacheKey;
  return pass;
 });
 Object.defineProperty(material,'scraplabPasses',{value:passes});
 material.addEventListener('dispose',()=>{for (const pass of passes) pass.dispose()});
 return material;
}
function scenePosition(THREE,p,heightScale=1,out=new THREE.Vector3()){return out.set(number(p?.x??p?.X),number(p?.z??p?.Z)*heightScale,-number(p?.y??p?.Y))}
function sceneQuaternion(THREE,r,out=new THREE.Quaternion()){return out.set(number(r?.x),number(r?.z),-number(r?.y),number(r?.w,1)).normalize()}
function authoredModelDefinition(def){return/^(ASSET|HARVESTABLE|KINEMATIC)$/.test(String(def?.kind||'').toUpperCase())}
function shapeModelDefinition(def){return/^SHAPE_(?:PART|WEDGE|BLOCK)$/.test(String(def?.kind||'').toUpperCase())}
function externalModelBasisDefinition(def){const kind=String(def?.kind||'').toUpperCase(),parametric=(kind==='SHAPE_BLOCK'||kind==='SHAPE_WEDGE')&&def?.diffuse;return authoredModelDefinition(def)||shapeModelDefinition(def)&&!parametric}
function modelQuaternion(THREE,r,def){const world=sceneQuaternion(THREE,r);return externalModelBasisDefinition(def)?world.multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1,0,0),-Math.PI/2)):world}
function proxyQuaternion(THREE,r,def){const world=sceneQuaternion(THREE,r);return externalModelBasisDefinition(def)?world.multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1,0,0),-Math.PI/2)):world}
function exactModelScale(THREE,item,def,unit=1){return externalModelBasisDefinition(def)?new THREE.Vector3(unit*signedScale(item.scale.x),unit*signedScale(item.scale.y),unit*signedScale(item.scale.z)):new THREE.Vector3(unit*signedScale(item.scale.x),unit*signedScale(item.scale.z),unit*signedScale(item.scale.y))}
function exactModelPivotOffset(THREE,item,def,bounds,unit=1,q=null){const offset=new THREE.Vector3();if(!externalModelBasisDefinition(def)||!def?.metricBounds||!bounds||bounds.isEmpty?.())return offset;const actualCenter=bounds.getCenter(new THREE.Vector3()).multiplyScalar(unit),actualMin=bounds.min.clone().multiplyScalar(unit),actualMax=bounds.max.clone().multiplyScalar(unit),expectedCenter=new THREE.Vector3(number(def.centerX),number(def.centerY),number(def.centerZ)),expectedHalf=new THREE.Vector3(safeDimension(def.width)*.5,safeDimension(def.height)*.5,safeDimension(def.depth)*.5),expectedMin=expectedCenter.clone().sub(expectedHalf),expectedMax=expectedCenter.clone().add(expectedHalf);for(const axis of['x','y','z'])if(actualMax[axis]<expectedMin[axis]||actualMin[axis]>expectedMax[axis])offset[axis]=expectedCenter[axis]-actualCenter[axis];offset.multiply(new THREE.Vector3(signedScale(item.scale.x),signedScale(item.scale.y),signedScale(item.scale.z)));return offset.applyQuaternion(q||modelQuaternion(THREE,item.rotation,def))}
function exactModelPlacementOffset(THREE,item,def,bounds,unit=1,q=null){if(shapeModelDefinition(def))return new THREE.Vector3();const rotation=q||modelQuaternion(THREE,item.rotation,def);if(!String(item?.sourceKind||'').startsWith('CREATION_'))return exactModelPivotOffset(THREE,item,def,bounds,unit,rotation);if(!bounds||bounds.isEmpty?.())return new THREE.Vector3();return bounds.getCenter(new THREE.Vector3()).multiplyScalar(unit).multiply(exactModelScale(THREE,item,def,1)).applyQuaternion(rotation).multiplyScalar(-1)}
// A saved building's origin can be several rooms away from the arrival
// point. Prioritize the part of the measured volume near the camera and
// the current section. This is scheduling only, never a visibility test.
function loadingPriority(terrain,view,group){
 const d=group.def,extent=terrain.extent?.LoadingBounds?.[d.id];
 const a=extent?.[0]??(Math.abs(d.centerX||0)+d.width*.5);
 const b=extent?.[1]??(Math.abs(d.centerY||0)+d.height*.5);
 const c=extent?.[2]??(Math.abs(d.centerZ||0)+d.depth*.5);
 const high=terrain.high??Infinity,low=terrain.low??-Infinity;
 const focus=Number.isFinite(terrain.planeZ)?terrain.planeZ:terrain.focus?.z;
 const {x:cx,y:cy}=view.center;
 let score=0;
 for(const item of group.items){
  const p=item.position,q=item.rotation,s=item.scale;
  if(!p||!q||!s)continue;
  const u=a*Math.abs(s.x),v=b*Math.abs(s.y),w=c*Math.abs(s.z);
  const {x,y,z,w:r}=q,n=2/(x*x+y*y+z*z+r*r||1);
  const hx=Math.abs(1-n*(y*y+z*z))*u+Math.abs(n*(x*y-r*z))*v+Math.abs(n*(x*z+r*y))*w;
  const hy=Math.abs(n*(x*y+r*z))*u+Math.abs(1-n*(x*x+z*z))*v+Math.abs(n*(y*z-r*x))*w;
  const hz=Math.abs(n*(x*z-r*y))*u+Math.abs(n*(y*z+r*x))*v+Math.abs(1-n*(x*x+y*y))*w;
  if(p.z-hz>high+.1||p.z+hz<low-.1)continue;
  const dx=Math.max(0,Math.abs(p.x-cx)-hx),dy=Math.max(0,Math.abs(p.y-cy)-hy);
  const dz=Number.isFinite(focus)?Math.max(0,Math.abs(p.z-focus)-hz):0;
  const area=Math.min(25,hx)*Math.min(25,hy);
  const local=(1+Math.log2(1+area))/(1+(dx*dx+dy*dy+2*dz*dz)/49);
  if(local>score)score=local;
 }
 return score;
}
function prioritizeInterior(terrain,view,plan){
 if(!terrain?.indoor||!view?.center||plan.length<2)return;
 // Opaque and translucent surfaces render in separate passes. Preserve
 // the relative order of all blended definitions, including a room shell
 // with one decal, by carrying its priority back to earlier blends.
 let nextBlend=0;
 for(let i=plan.length-1;i>=0;i--){
  const group=plan[i],d=group.def;
  let score=loadingPriority(terrain,view,group);
  if(materialFamily(d)==='BLENDED'||d.submeshes?.some(v=>materialFamily(v)==='BLENDED'))
   score=nextBlend=Math.max(score,nextBlend);
  group.priority=score;
 }
 plan.sort((a,b)=>b.priority-a.priority);
}
function safeScale(value,minimum=.02,maximum=512){return Math.min(maximum,Math.max(minimum,Math.abs(number(value,1))))}
function signedScale(value,minimum=.0001,maximum=512){const raw=number(value,1),sign=raw<0?-1:1;return sign*Math.min(maximum,Math.max(minimum,Math.abs(raw)))}
function safeDimension(value){return Math.min(512,Math.max(.02,Math.abs(number(value,1))))}
// Registered part vertices are authored in quarter-metre game blocks. Their
// occupancy hull can be wider than the visible mesh and is never a scale ruler.
function modelUnit(def,size){if(shapeModelDefinition(def))return .25;const ratios=[def.width/Math.max(.001,size.x),def.height/Math.max(.001,size.y),def.depth/Math.max(.001,size.z)].filter(value=>Number.isFinite(value)&&value>0).sort((a,b)=>a-b),median=ratios[Math.floor(ratios.length/2)]||1,clamp=value=>Math.max(.0001,Math.min(1000,value));if(String(def?.kind||'').toUpperCase()!=='ASSET'||!def?.metricBounds)return 1;if(median>=.04&&median<=25)return 1;const snapped=clamp(10**Math.round(Math.log10(median))),consistent=ratios.filter(value=>value/snapped>=.2&&value/snapped<=5).length;return consistent>=2?snapped:1}
function horizontalSurfaceQuaternion(THREE,r){const q=sceneQuaternion(THREE,r),axis=new THREE.Vector3(1,0,0).applyQuaternion(q);axis.y=0;if(axis.lengthSq()<1e-8)axis.set(1,0,0);else axis.normalize();const yaw=Math.atan2(-axis.z,axis.x),turn=new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0,1,0),yaw),plane=new THREE.Quaternion().setFromEuler(new THREE.Euler(-Math.PI/2,0,0));return turn.multiply(plane)}
// A pool is one world-scale surface, even when it crosses many pages.
function liquidScale(v){return safeScale(v,.02,16384)}
function liquidVolume(THREE,p,heightScale=1){const center=scenePosition(THREE,p.position,heightScale);center.y+=number(p.visualOffset?.z)+.012;const rotation=horizontalSurfaceQuaternion(THREE,p.rotation);return{center,inverse:rotation.clone().invert(),halfX:liquidScale(p.scale.x)*.5,halfY:liquidScale(p.scale.z)*.5}}
function submergedByLiquid(THREE,p,volumes,heightScale=1){const point=scenePosition(THREE,p.position,heightScale);for(const volume of volumes){const local=point.clone().sub(volume.center).applyQuaternion(volume.inverse);if(Math.abs(local.x)<=volume.halfX+.05&&Math.abs(local.y)<=volume.halfY+.05&&point.y<volume.center.y-.05)return true}return false}
function nativeTreeDefinition(def){if(!def?.mesh||def.family!=='vegetation')return false;const name=String(def.name||'').toLowerCase(),kind=String(def.kind||'').toUpperCase();return(kind==='HARVESTABLE'&&/(tree|birch|spruce|pine|leafy)/.test(name))||/(gianttree|smallbirch)/.test(name)||kind==='SHAPE_PART'&&/(harvests trees)/.test(name)}
function cutoutCropDefinition(def){if(!def?.mesh||def.family!=='vegetation')return false;const name=String(def.name||'').toLowerCase(),kind=String(def.kind||'').toUpperCase(),cutout=(def.submeshes||[]).some(value=>String(value?.renderMode||'').toUpperCase()==='CUTOUT');return kind==='HARVESTABLE'&&cutout&&/(corn|farmable|crop|plant)/.test(name)}
function containsBounds(outer,inner){return!!outer&&!!inner&&outer.x0<=inner.x0&&outer.x1>=inner.x1&&outer.y0<=inner.y0&&outer.y1>=inner.y1}
function guardedViewport(bounds,detail){const guard=detail==='close'?128:256;return{x0:bounds.x0-guard,x1:bounds.x1+guard,y0:bounds.y0-guard,y1:bounds.y1+guard}}
function residentViewport(bounds,detail){const margin=detail==='close'?512:768,quant=detail==='close'?256:512;return{x0:Math.floor((bounds.x0-margin)/quant)*quant,x1:Math.ceil((bounds.x1+margin)/quant)*quant,y0:Math.floor((bounds.y0-margin)/quant)*quant,y1:Math.ceil((bounds.y1+margin)/quant)*quant}}
function geometryRangeBounds(THREE,geometry,start,count){const position=geometry?.getAttribute?.('position');if(!position?.count)return null;const index=geometry.index,end=Math.min(Math.max(0,start+count),index?index.count:position.count),point=new THREE.Vector3(),box=new THREE.Box3();for(let offset=Math.max(0,start);offset<end;offset++){const vertex=index?index.getX(offset):offset;if(!Number.isInteger(vertex)||vertex<0||vertex>=position.count)continue;point.fromBufferAttribute(position,vertex);if(Number.isFinite(point.x)&&Number.isFinite(point.y)&&Number.isFinite(point.z))box.expandByPoint(point)}if(box.isEmpty())return null;return{box,sphere:box.getBoundingSphere(new THREE.Sphere())}}
function geometryView(THREE,source,start,count,bounds){const view=new THREE.BufferGeometry();if(source.index)view.setIndex(source.index);for(const[name,attribute]of Object.entries(source.attributes||{}))view.setAttribute(name,attribute);view.morphAttributes=source.morphAttributes||{};view.morphTargetsRelative=!!source.morphTargetsRelative;view.setDrawRange(start,Number.isFinite(count)?count:Infinity);view.boundingBox=bounds?.box?.clone()||null;view.boundingSphere=bounds?.sphere?.clone()||null;return view}
function hasCutoutAlpha(texture){
 const stored=nativeBacking(texture?.image);
 if(stored)return stored.cutout;
 const data=texture?.image?.data;if(!data||data.length<4||data.length%4)return false;
 const stride=Math.max(4,Math.floor(data.length/(4096*4))*4);
 // Match the original sparse sample positions, including non-power-of-two
 // images where a reversed row could otherwise sample a different texel.
 const row=texture.userData?.scraplabNativeRows?texture.image.width*4:0;
 let minimum=255,maximum=0;
 for(let i=3;i<data.length;i+=stride){
  const index=row?i+(texture.image.height-1-2*Math.floor(i/row))*row:i;
  const alpha=data[index];minimum=Math.min(minimum,alpha);maximum=Math.max(maximum,alpha);
 }
 return minimum<=96&&maximum>=160&&maximum-minimum>=64;
}
function hasPackedDiffuse(texture){const data=texture?.image?.data;if(!data||data.length<4||data.length%4)return false;const stride=Math.max(4,Math.floor(data.length/(4096*4))*4);let samples=0,rgb=0,alphaMinimum=255,alphaMaximum=0;for(let i=0;i<data.length;i+=stride){rgb+=Math.max(data[i],data[i+1],data[i+2]);alphaMinimum=Math.min(alphaMinimum,data[i+3]);alphaMaximum=Math.max(alphaMaximum,data[i+3]);samples++}return samples>0&&rgb/samples<8&&alphaMaximum>8&&alphaMaximum-alphaMinimum>6}
function textureReady(texture){
 const image=texture?.image,width=number(image?.width),height=number(image?.height);
 const bytes=nativeBacking(image)?.bytes??image?.data?.length;
 return width>0&&height>0&&(bytes==null||bytes>=width*height)
}
function prepareRedChannelAlphaMap(texture){const image=texture?.image,width=number(image?.width),height=number(image?.height),data=image?.data;if(!texture||width<=0||height<=0||!data||data.length<width*height*4)return false;texture.userData=texture.userData||{};if(texture.userData.scraplabRedMaskReady)return true;for(let index=0;index<width*height*4;index+=4)data[index+1]=data[index];texture.userData.scraplabRedMaskReady=true;texture.needsUpdate=true;return true}
// A separate Texture object can borrow a Three Source without bumping the
// pixel version. Initialize the view *before* sharing the source.
function textureView(source){
 const texture=new source.constructor();
 texture.copy({...source,source:texture.source});texture.source=source.source;
 return bindNativeView(texture);
}
function materialTextureView(THREE,source,repeatX=1,repeatY=1,channel=0){
 if(!source)return{texture:null,owned:false};
 const untiled=Math.abs(repeatX-1)<1e-6&&Math.abs(repeatY-1)<1e-6;
 if(untiled&&source.channel===channel)return{texture:source,owned:false};
 // Texture.copy marks its Source dirty. UV/channel-only views must initialize
 // their own texture version without marking unchanged shared pixels dirty;
 // otherwise each streamed material reuploads the same installed image.
 const texture=textureView(source);
 texture.channel=channel;texture.wrapS=texture.wrapT=THREE.RepeatWrapping;
 texture.repeat.set(repeatX,repeatY);return{texture,owned:true};
}

// UvMaterial uses two distinct layouts: trim relief on UV0, color on UV1.
// ASG channels and authored AO are shared by trim, parts and lit scenery.
function installTrimShader(material,detailNormal,vertexOcclusion){
 const gloss=material.specularMap?.userData?.scraplabGlossRG===true;
 if(detailNormal)Object.defineProperty(material,'scraplabTextureDependencies',{value:[detailNormal],configurable:true});
 const previousCompile=material.onBeforeCompile.bind(material),previousKey=material.customProgramCacheKey.bind(material);
 material.vertexColors=!!vertexOcclusion;
 if(detailNormal?.channel===1)material.defines={...material.defines,USE_UV1:''};
 material.onBeforeCompile=shader=>{
  previousCompile(shader);
  if(vertexOcclusion){
   // FBXLoader converts vertex RGB from sRGB. These red values are scalar AO,
   // so undo that conversion at vertices before interpolation, not per pixel.
   shader.vertexShader=shader.vertexShader.replace('#include <color_vertex>',`#include <color_vertex>
    vColor.rgb = mix(12.92 * vColor.rgb, 1.055 * pow(max(vColor.rgb, vec3(0.0)), vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), vColor.rgb));`);
   shader.fragmentShader=shader.fragmentShader.replace('#include <color_fragment>','diffuseColor.rgb *= clamp(vColor.r, 0.0, 1.0);');
  }
  shader.fragmentShader=shader.fragmentShader.replace('#include <specularmap_fragment>',`#include <specularmap_fragment>
   #ifdef USE_SPECULARMAP
    ${gloss?'texelSpecular.gb = texelSpecular.rg;':''}
    specularStrength = texelSpecular.g;
   #endif`);
  shader.fragmentShader=shader.fragmentShader.replace('#include <lights_phong_fragment>',`#include <lights_phong_fragment>
   #ifdef USE_SPECULARMAP
    material.specularShininess = max(1.0, exp2(texelSpecular.b * 8.0));
   #endif`);
  if(detailNormal){
   detailNormal.updateMatrix();
   shader.uniforms.scraplabDetailNormal={value:detailNormal};
   shader.uniforms.scraplabDetailTransform={value:detailNormal.matrix};
   shader.vertexShader='varying vec2 vScraplabDetailUv; uniform mat3 scraplabDetailTransform;\n'+shader.vertexShader;
   shader.vertexShader=shader.vertexShader.replace('#include <uv_vertex>',`#include <uv_vertex>\nvScraplabDetailUv = (scraplabDetailTransform * vec3(${detailNormal.channel===1?'uv1':'uv'}, 1.0)).xy;`);
   shader.fragmentShader='varying vec2 vScraplabDetailUv; uniform sampler2D scraplabDetailNormal;\n'+shader.fragmentShader;
   shader.fragmentShader=shader.fragmentShader.replace('#include <normal_fragment_maps>',`#include <normal_fragment_maps>
    vec3 detailN = texture2D(scraplabDetailNormal, vScraplabDetailUv).xyz * 2.0 - 1.0;
    detailN.xy *= normalScale;
    // Build the secondary frame from its own UV derivatives; never reuse
    // the trim frame across differently oriented color/detail islands.
    mat3 detailFrame = getTangentFrame(-vViewPosition, normal, vScraplabDetailUv);
    #ifdef DOUBLE_SIDED
     detailFrame[0] *= faceDirection; detailFrame[1] *= faceDirection;
    #endif
    normal = normalize(detailFrame * detailN);`);
  }
 };
 material.customProgramCacheKey=()=>`${previousKey()}|trim-v1|detail${detailNormal?.channel??'none'}|ao${!!vertexOcclusion}${gloss?'|gloss-rg':''}`;
 material.userData.scraplabTrimMaterial=true;
 return material;
}
// installSceneryLighting already uses diffuseColor alone for the orthographic
// camera. Give that branch its own draw-time program so Three need not update
// light, normal or ASG specular uniforms per material in the overhead map.
// Resolve only after Three has sorted by the *original* material id. Never
// replace source materials in the scene, decal receivers, or perspective view.
export function installOverheadScenery(renderer){
 renderer.scraplabOverhead=true;
 renderer.scraplabDepthTarget=null;
 const direct=renderer.renderBufferDirect;
 renderer.renderBufferDirect=function(camera,scene,geometry,material,object,group){
  // Only particle softness consumes this auxiliary pass. Preserve the exact
  // shaders and alpha tests of every depth writer. Nested/color passes,
  // including water refraction, continue through the ordinary path.
  if(this.scraplabDepthTarget&&this.getRenderTarget()===this.scraplabDepthTarget&&
     (!material.depthWrite||!material.depthTest||
      (material.transparent&&!(material.alphaTest>0)&&!material.userData?.scraplabLiquidSurface)))return;
  if(object.scraplabSceneryDraw&&material===object.material)
   return direct.call(this,camera,scene,geometry,object.scraplabSceneryDraw,object,group);
  // Three renders transparent double-sided surfaces back then front and
  // increments the material version on every side switch. Supply a stable
  // compiled variant to each draw without combining or reordering the passes.
  const pass=material.scraplabPasses?.[material.side];
  if(pass&&material.userData.scraplabLiquidSurface)pass.depthWrite=material.depthWrite;
  if(pass&&material.transparent&&!material.forceSinglePass&&pass.map===material.map&&
     pass.alphaMap===material.alphaMap&&material.onBeforeCompile===pass.onBeforeCompile&&
     pass.alphaTest===material.alphaTest&&pass.depthWrite===material.depthWrite&&
     pass.depthTest===material.depthTest&&pass.blending===material.blending){
   pass.opacity=material.opacity;
   return direct.call(this,camera,scene,geometry,pass,object,group);
  }
  const map=camera.isOrthographicCamera&&material.scraplabOverhead;
  if(map&&!material.transparent&&material.opacity>=.999&&material.depthWrite&&
     material.map===map.map&&material.alphaMap===map.alphaMap&&material.side===map.side&&
     material.alphaTest===map.alphaTest&&material.onBeforeCompile===map.sourceCompile){
   map.opacity=material.opacity;
   return direct.call(this,camera,scene,geometry,map,object,group);
  }
  return direct.call(this,camera,scene,geometry,material,object,group);
 };
}

function installSceneryLighting(material){
 const previousCompile=material.onBeforeCompile.bind(material),previousKey=material.customProgramCacheKey.bind(material);
 material.onBeforeCompile=shader=>{
  previousCompile(shader);
  // The overhead map keeps its original unlit pixels. Branch before normal
  // and light evaluation so Map does not pay for perspective surface shading.
  // isOrthographic is supplied by Three for each draw, including batched draws.
  const first='#include <normal_fragment_begin>',last='#include <opaque_fragment>',start=shader.fragmentShader.indexOf(first),end=shader.fragmentShader.indexOf(last);
  if(start<0||end<start)throw Error('Scenery lighting shader is missing its surface-lighting section');
  const shaded=shader.fragmentShader.slice(start,end).replace('vec3 outgoingLight =','outgoingLight =');
  shader.fragmentShader=shader.fragmentShader.slice(0,start)+'vec3 outgoingLight = diffuseColor.rgb;\nif (!isOrthographic) {\n'+shaded+'\n}\n'+shader.fragmentShader.slice(end);
  shader.fragmentShader=shader.fragmentShader.replace('diffuseColor.rgb *= clamp(vColor.r, 0.0, 1.0);','if (!isOrthographic) diffuseColor.rgb *= clamp(vColor.r, 0.0, 1.0);');
 };
 material.customProgramCacheKey=()=>`${previousKey()}|scenery-perspective-v1`;
 material.userData.scraplabPerspectiveLighting=true;
 return material;
}
function installFoliageLighting(THREE,material){
 const previousCompile=material.onBeforeCompile.bind(material),previousKey=material.customProgramCacheKey.bind(material);
 material.onBeforeCompile=shader=>{
  previousCompile(shader);
  // Thin leaf cards receive light through both faces. Solid-surface Phong
  // clips their backlighting and makes the dark ground hemisphere show as
  // black patches that change when the camera flips a double-sided normal.
  // Use symmetric wrapped diffuse and two-sided ambient, retaining native
  // normal/specular maps. Parts retain their original lit overhead response;
  // ordinary scenery already skips these functions in the overhead branch.
  const direct=THREE.ShaderChunk.lights_phong_pars_fragment.replace(
   'float dotNL = saturate( dot( geometryNormal, directLight.direction ) );',
   'float dotNL = isOrthographic ? saturate(dot(geometryNormal, directLight.direction)) : (abs(dot(geometryNormal, directLight.direction)) + 0.5) / 1.5;');
  const ambient=THREE.ShaderChunk.lights_pars_begin.replace(
   'float hemiDiffuseWeight = 0.5 * dotNL + 0.5;',
   'float hemiDiffuseWeight = isOrthographic ? 0.5 * dotNL + 0.5 : 0.5 + 0.25 * abs(dotNL);');
  shader.fragmentShader=shader.fragmentShader.replace('#include <lights_phong_pars_fragment>',direct)
   .replace('#include <lights_pars_begin>',ambient);
 };
 material.customProgramCacheKey=()=>`${previousKey()}|thin-foliage-v1`;
 material.userData.scraplabFoliageLighting=true;
 return material;
}
const BLOCK_METERS=.25;
function blockTilingValue(value){return Math.max(.0001,Math.min(1024,Math.abs(number(value,1))||1))}
function blockCellSpan(meters,scale=1){return Math.max(.0001,Math.min(131068,Math.abs(number(meters,BLOCK_METERS)*number(scale,1))/BLOCK_METERS))}
function blockGridSize(width,depth,height,scale={x:1,y:1,z:1}){return{x:blockCellSpan(width,scale.x),y:blockCellSpan(depth,scale.y),z:blockCellSpan(height,scale.z)}}
function createWedgeGeometry(THREE){
 const positions=[],uvs=[];
 const point=(x,y,z)=>[x,y,z],a=point(-.5,-.5,-.5),b=point(.5,-.5,-.5),c=point(.5,-.5,.5),d=point(-.5,-.5,.5),e=point(-.5,.5,-.5),f=point(-.5,.5,.5);
 const triangle=(p0,p1,p2,t0,t1,t2)=>{positions.push(...p0,...p1,...p2);uvs.push(...t0,...t1,...t2)};
 const quad=(p0,p1,p2,p3)=>{triangle(p0,p1,p2,[0,0],[1,0],[1,1]);triangle(p0,p2,p3,[0,0],[1,1],[0,1])};
 quad(a,b,c,d);       // bottom
 quad(a,d,f,e);       // vertical high end
 triangle(a,e,b,[0,0],[0,1],[1,0]);
 triangle(d,c,f,[0,0],[1,0],[0,1]);
 triangle(e,f,c,[0,0],[0,1],[1,1]);
 triangle(e,c,b,[0,0],[1,1],[1,0]); // slope-distance by depth
 const geometry=new THREE.BufferGeometry();
 geometry.setAttribute('position',new THREE.Float32BufferAttribute(positions,3));
 geometry.setAttribute('uv',new THREE.Float32BufferAttribute(uvs,2));
 // Native wedges rise at game -Y and extrude along X (game Z is up).
 // Rotate the former X/Z ramp basis before applying anisotropic saved bounds.
 geometry.rotateY(Math.PI/2);geometry.computeVertexNormals();
 const p=geometry.getAttribute('position'),n=geometry.getAttribute('normal'),uv=geometry.getAttribute('uv');
 for(let i=0;i<p.count;i++){
  const x=p.getX(i),y=p.getY(i),z=p.getZ(i),nx=n.getX(i),ny=n.getY(i),nz=n.getZ(i);
  if(Math.abs(ny)>.25&&Math.abs(nz)>.25)uv.setXY(i,x+.5,.5-z);
  else if(Math.abs(nx)>.5)uv.setXY(i,nx>0?.5-z:z+.5,y+.5);
  else if(Math.abs(ny)>.5)uv.setXY(i,x+.5,ny>0?z+.5:.5-z);
  else uv.setXY(i,nz>0?x+.5:.5-x,y+.5);
 }
 geometry.computeBoundingBox();geometry.computeBoundingSphere();
 geometry.userData=geometry.userData||{};geometry.userData.scraplabParametricWedge=true;
 return geometry
}
function blockUvCoordinates(uv,normal,origin,size,tiling=1){const tile=blockTilingValue(tiling),n={x:number(normal?.x),y:number(normal?.y),z:number(normal?.z)},o={x:number(origin?.x),y:number(origin?.y),z:number(origin?.z)},s={x:Math.max(.0001,number(size?.x,1)),y:Math.max(.0001,number(size?.y,1)),z:Math.max(.0001,number(size?.z,1))};let span,phase;if(Math.abs(n.x)>=Math.abs(n.y)&&Math.abs(n.x)>=Math.abs(n.z)){span={x:s.y,y:s.z};phase=n.x>=0?{x:o.y,y:o.z}:{x:-(o.y+s.y),y:o.z}}else if(Math.abs(n.y)>=Math.abs(n.z)){span={x:s.x,y:s.y};phase=n.y>=0?{x:o.x,y:o.y}:{x:o.x,y:-(o.y+s.y)}}else{span={x:s.x,y:s.z};phase=n.z>=0?{x:o.x,y:o.z}:{x:-(o.x+s.x),y:o.z}}return{x:(number(uv?.x)*span.x+phase.x)/tile,y:(number(uv?.y)*span.y+phase.y)/tile}}
function wedgeUvCoordinates(uv,normal,origin,size,tiling=1){const n={x:number(normal?.x),y:number(normal?.y),z:number(normal?.z)},o={x:number(origin?.x),y:number(origin?.y)},s={x:Math.max(.0001,number(size?.x,1)),y:Math.max(.0001,number(size?.y,1)),z:Math.max(.0001,number(size?.z,1))},sloped=Math.abs(n.z)>.25&&Math.abs(n.y)>.25&&Math.abs(n.x)<.25;if(!sloped)return blockUvCoordinates(uv,n,origin,s,tiling);const tile=blockTilingValue(tiling);return{x:(number(uv?.x)*s.x+o.x)/tile,y:(number(uv?.y)*Math.hypot(s.y,s.z)+o.y)/tile}}
function installBlockUvAttributes(THREE,geometry,items,width,depth,height,tiling){const normal=geometry.getAttribute('normal'),faces=new Float32Array(normal.array),origins=new Float32Array(items.length*3),sizes=new Float32Array(items.length*3),tiles=new Float32Array(items.length);geometry.setAttribute('scraplabBlockFace',new THREE.BufferAttribute(faces,3));for(let index=0;index<items.length;index++){const item=items[index],origin=item.textureGridOrigin||{},size=blockGridSize(item.visualWidth>0?item.visualWidth:width,item.visualDepth>0?item.visualDepth:depth,item.visualHeight>0?item.visualHeight:height,item.scale);origins[index*3]=number(origin.x);origins[index*3+1]=number(origin.y);origins[index*3+2]=number(origin.z);sizes[index*3]=size.x;sizes[index*3+1]=size.y;sizes[index*3+2]=size.z;tiles[index]=blockTilingValue(tiling)}geometry.setAttribute('scraplabBlockOrigin',new THREE.InstancedBufferAttribute(origins,3));geometry.setAttribute('scraplabBlockSize',new THREE.InstancedBufferAttribute(sizes,3));geometry.setAttribute('scraplabBlockTiling',new THREE.InstancedBufferAttribute(tiles,1));geometry.userData=geometry.userData||{};geometry.userData.scraplabBlockUv=true;return geometry}
function installBlockUvShader(material){const previousCompile=material.onBeforeCompile?.bind(material),previousKey=material.customProgramCacheKey?.bind(material);material.onBeforeCompile=shader=>{previousCompile?.(shader);shader.vertexShader=shader.vertexShader.replace('#include <common>',`#include <common>
#if defined( USE_MAP ) && defined( USE_INSTANCING )
attribute vec3 scraplabBlockFace;
attribute vec3 scraplabBlockOrigin;
attribute vec3 scraplabBlockSize;
attribute float scraplabBlockTiling;
#endif`).replace('#include <uv_vertex>',`#include <uv_vertex>
#if defined( USE_MAP ) && defined( USE_INSTANCING )
vec3 scraplabFace = scraplabBlockFace;
vec2 scraplabSpan;
vec2 scraplabPhase;
if ( abs( scraplabFace.z ) > 0.25 && abs( scraplabFace.y ) > 0.25 && abs( scraplabFace.x ) < 0.25 ) {
 scraplabSpan = vec2( scraplabBlockSize.x, length( vec2( scraplabBlockSize.y, scraplabBlockSize.z ) ) );
 scraplabPhase = vec2( scraplabBlockOrigin.x, scraplabBlockOrigin.y );
} else if ( abs( scraplabFace.x ) >= abs( scraplabFace.y ) && abs( scraplabFace.x ) >= abs( scraplabFace.z ) ) {
 scraplabSpan = vec2( scraplabBlockSize.y, scraplabBlockSize.z );
 scraplabPhase = scraplabFace.x >= 0.0 ? vec2( scraplabBlockOrigin.y, scraplabBlockOrigin.z ) : vec2( -( scraplabBlockOrigin.y + scraplabBlockSize.y ), scraplabBlockOrigin.z );
} else if ( abs( scraplabFace.y ) >= abs( scraplabFace.z ) ) {
 scraplabSpan = vec2( scraplabBlockSize.x, scraplabBlockSize.y );
 scraplabPhase = scraplabFace.y >= 0.0 ? vec2( scraplabBlockOrigin.x, scraplabBlockOrigin.y ) : vec2( scraplabBlockOrigin.x, -( scraplabBlockOrigin.y + scraplabBlockSize.y ) );
} else {
 scraplabSpan = vec2( scraplabBlockSize.x, scraplabBlockSize.z );
 scraplabPhase = scraplabFace.z >= 0.0 ? vec2( scraplabBlockOrigin.x, scraplabBlockOrigin.z ) : vec2( -( scraplabBlockOrigin.x + scraplabBlockSize.x ), scraplabBlockOrigin.z );
}
vec2 scraplabGridUv = ( uv * scraplabSpan + scraplabPhase ) / max( 0.0001, scraplabBlockTiling );
vMapUv = ( mapTransform * vec3( scraplabGridUv, 1.0 ) ).xy;
#ifdef USE_ALPHAMAP
vAlphaMapUv = ( alphaMapTransform * vec3( scraplabGridUv, 1.0 ) ).xy;
#endif
#ifdef USE_NORMALMAP
vNormalMapUv = ( normalMapTransform * vec3( scraplabGridUv, 1.0 ) ).xy;
#endif
#ifdef USE_SPECULARMAP
vSpecularMapUv = ( specularMapTransform * vec3( scraplabGridUv, 1.0 ) ).xy;
#endif
#endif`);
 if(material.scraplabBoxPlanes)sectionBlockShader(shader,material);
 };
 material.customProgramCacheKey=()=>`${previousKey?previousKey():''}-scraplab-block-grid-uv-v2${material.scraplabBoxPlanes?'|solid-section-v1':''}`;
 material.userData=material.userData||{};material.userData.scraplabBlockGridUv=true;return material
}
// Installed single-UV FBX files can still use materials that sample UV1.
// Their compiled game buffers supply (0,0) for that absent channel. Preserve
// every authored coordinate; default only absent/unassigned values, never
// copy UV0 over UV1 (which would select the wrong trim/paint palette).
function completeModelUvs(THREE,geometry,definition){
 const required=(definition.submeshes||[]).some(v=>[v.diffuseUvChannel,v.asgUvChannel,v.normalUvChannel,v.detailNormalUvChannel].includes(1));
 if(required&&!geometry.getAttribute('uv1'))geometry.setAttribute('uv1',new THREE.BufferAttribute(new Float32Array(geometry.getAttribute('position').count*2),2));
 for(const name of Object.keys(geometry.attributes).filter(name=>/^uv\d*$/.test(name))){
  const attribute=geometry.getAttribute(name);
  for(let i=0;i<attribute.count;i++)if(!Number.isFinite(attribute.getX(i))||!Number.isFinite(attribute.getY(i)))attribute.setXY(i,0,0);
 }
}
function materialFamily(visual,painted=false,packed=false){const role=String(visual?.visualRole||'SURFACE').toUpperCase(),name=channelKey(visual?.material);if(role==='EFFECT_ONLY')return'EFFECT_ONLY';const mode=String(visual?.renderMode||'OPAQUE').toUpperCase();if(mode==='CUTOUT')return'CUTOUT';if(mode==='DECAL_BLEND'||mode==='GLASS_BLEND'||mode==='TRANSPARENT_BLEND')return'BLENDED';if(name.includes('uvmaterial'))return painted?'UV_PAINTED':'UV_PACKED';if(painted&&/^(?:\dpose|poseanim|skelanim)?difasg/.test(name))return'PAINTED_PACKED';if(packed)return'PACKED';return painted?'PAINTED_RGB':'RGB'}
function ensureProjectedUv(THREE,geometry){if(geometry?.getAttribute?.('uv'))return false;const position=geometry?.getAttribute?.('position');if(!position?.count)return false;geometry.computeBoundingBox();const box=geometry.boundingBox,size=new THREE.Vector3();box.getSize(size);const normal=geometry.getAttribute('normal'),uv=new Float32Array(position.count*2),span=(value)=>Math.max(1e-6,value);for(let index=0;index<position.count;index++){const x=position.getX(index),y=position.getY(index),z=position.getZ(index),nx=Math.abs(normal?.getX(index)||0),ny=Math.abs(normal?.getY(index)||0),nz=Math.abs(normal?.getZ(index)||0);let u,vv;if(nx>=ny&&nx>=nz){u=(z-box.min.z)/span(size.z);vv=(y-box.min.y)/span(size.y)}else if(ny>=nx&&ny>=nz){u=(x-box.min.x)/span(size.x);vv=(z-box.min.z)/span(size.z)}else{u=(x-box.min.x)/span(size.x);vv=(y-box.min.y)/span(size.y)}uv[index*2]=u;uv[index*2+1]=vv}geometry.setAttribute('uv',new THREE.BufferAttribute(uv,2));return true}
function finiteGeometry(geometry){const position=geometry?.getAttribute?.('position');if(!position?.count)return false;geometry.computeBoundingBox();const box=geometry.boundingBox;return!!box&&[box.min.x,box.min.y,box.min.z,box.max.x,box.max.y,box.max.z].every(Number.isFinite)}
function liquidAppearance(def){
 const raw=String(def?.liquidKind||'WATER').toUpperCase();
 // Some installed sets spell this asset "undegroundwater" and classify
 // the material as ordinary Water. Keep its dedicated depth lookup.
 const kind=raw==='WATER'&&/unde(?:r)?ground\s*water/i.test(def?.name||'')?'UNDERGROUND WATER':raw;
 const fallback='#'+(LIQUID_COLORS[kind]||LIQUID_COLORS.WATER).toString(16).padStart(6,'0');
 const color=cssColor(def?.liquidColor)||fallback;
 const defaultOpacity=kind==='OIL'?.98:kind==='CHEMICAL'?.78:.62;
 const opacity=Math.max(.18,Math.min(1,number(def?.liquidOpacity,defaultOpacity)||defaultOpacity));
 const colors=def?.liquidDepthColors,alphas=def?.liquidDepthAlphas;
 // Reject the entire table if a row is malformed. Removing one element
 // would shift every following alpha relative to its authored colour.
 if(colors?.length>=2&&colors.length<=4096&&colors.length===alphas?.length&&
    colors.every(c=>Number.isInteger(c)&&c>=0&&c<=0xffffff)&&
    alphas.every(a=>Number.isInteger(a)&&a>=0&&a<=255))
  return {kind,color,opacity,colors,alphas,definition:def.id};
 return {kind,color,opacity};
}
function liquidBasemapMaterial(THREE,terrain,appearance={kind:'WATER',color:'#2088b7'}){
 const map=terrain?.gameMaterial?.map,basemap=terrain?.basemap;if(!map||!basemap)return null;
 const kind=String(appearance?.kind||'WATER').toUpperCase(),fallback=cssColor(appearance?.color)||'#2088b7',material=new THREE.ShaderMaterial({uniforms:{uOverview:{value:map},uMapBounds:{value:new THREE.Vector4(basemap.worldMinX,basemap.worldMinY,basemap.worldMaxX-basemap.worldMinX,basemap.worldMaxY-basemap.worldMinY)},uOpacity:{value:0},uFallback:{value:new THREE.Color(fallback)},uProtectBlack:{value:kind.includes('WATER')?1:0}},vertexShader:`uniform vec4 uMapBounds;varying vec2 vMapUv;void main(){\nvec4 placed=vec4(position,1.0);\n#ifdef USE_INSTANCING\nplaced=instanceMatrix*placed;\n#endif\nvec4 world=modelMatrix*placed;vMapUv=(world.xz*vec2(1.0,-1.0)-uMapBounds.xy)/uMapBounds.zw;gl_Position=projectionMatrix*viewMatrix*world;}`,fragmentShader:`uniform sampler2D uOverview;uniform float uOpacity;uniform vec3 uFallback;uniform float uProtectBlack;varying vec2 vMapUv;void main(){vec3 liquid=texture2D(uOverview,clamp(vMapUv,vec2(0.0),vec2(1.0))).rgb;float luminance=dot(liquid,vec3(.2126,.7152,.0722)),invalid=(1.0-smoothstep(.012,.035,luminance))*uProtectBlack;liquid=mix(liquid,uFallback,invalid);gl_FragColor=vec4(liquid,uOpacity);\n#include <tonemapping_fragment>\n#include <colorspace_fragment>\n}`,transparent:true,depthTest:true,depthWrite:false,side:THREE.DoubleSide,toneMapped:false,polygonOffset:true,polygonOffsetFactor:-2,polygonOffsetUnits:-2});material.userData.scraplabLiquidBasemap=true;material.userData.scraplabWaterBlackGuard=kind.includes('WATER');return material
}
// WebGL samples SRGB textures in linear space on the accelerated path. Use
// channel dominance rather than an SRGB absolute-blue cutoff so deep Water
// does not lose depth ownership while lighter shallow Water keeps it.
function liquidDepthMaterial(THREE,terrain,appearance={kind:'WATER'}){
 const map=terrain?.gameMaterial?.map,basemap=terrain?.basemap,water=String(appearance?.kind||'WATER').toUpperCase().includes('WATER');
 if(!water||!map||!basemap)return new THREE.MeshBasicMaterial({colorWrite:false,depthTest:true,depthWrite:true,side:THREE.DoubleSide});
 const material=new THREE.ShaderMaterial({uniforms:{uOverview:{value:map},uMapBounds:{value:new THREE.Vector4(basemap.worldMinX,basemap.worldMinY,basemap.worldMaxX-basemap.worldMinX,basemap.worldMaxY-basemap.worldMinY)}},vertexShader:`uniform vec4 uMapBounds;varying vec2 vMapUv;void main(){vec4 placed=vec4(position,1.0);\n#ifdef USE_INSTANCING\nplaced=instanceMatrix*placed;\n#endif\nvec4 world=modelMatrix*placed;vMapUv=(world.xz*vec2(1.0,-1.0)-uMapBounds.xy)/uMapBounds.zw;gl_Position=projectionMatrix*viewMatrix*world;}`,fragmentShader:`uniform sampler2D uOverview;varying vec2 vMapUv;void main(){vec3 sampleColor=texture2D(uOverview,clamp(vMapUv,vec2(0.0),vec2(1.0))).rgb;float waterLike=step(sampleColor.r*1.50,sampleColor.b)*step(sampleColor.g*1.18,sampleColor.b)*step(.018,sampleColor.b);if(waterLike<.5)discard;gl_FragColor=vec4(0.0);}`,colorWrite:false,depthTest:true,depthWrite:true,side:THREE.DoubleSide});
 material.userData.scraplabWaterMaskedDepth=true;material.userData.scraplabWaterMaskColorSpace='LINEAR_SRGB_SAFE_V2';return material
}
// The raster is below submerged geometry. Baked mode needs both color and
// depth at the authored surface; a depth-only pass would leave holes or retain
// already drawn underwater color. Reuse its shoreline mask to preserve land.
export function bakedWaterMaterial(THREE,terrain,appearance){
 if(!terrain?.gameMaterial?.map||!terrain?.basemap)return null;
 const material=liquidDepthMaterial(THREE,terrain,appearance);
 if(!material.isShaderMaterial){material.dispose();return null}
 material.fragmentShader=material.fragmentShader.replace('gl_FragColor=vec4(0.0);','gl_FragColor=vec4(sampleColor,1.0);\n#include <colorspace_fragment>\n');
 material.colorWrite=true;material.toneMapped=false;
 material.userData.scraplabBakedWater=true;return material;
}
function foliageVisual(def,visual){return def?.family==='vegetation'&&/(leaves|leaf|foliage|foilage|bush|plant)/.test(channelKey(`${visual?.name||''}${visual?.material||''}${visual?.colorChannel||''}`))}
function stablePaletteColor(def,item){const palette=(def?.colorPalette||[]).map(cssColor).filter(Boolean);if(!palette.length)return null;const seed=String(item?.stableId||item?.uuid||item?.name||def?.id||''),offset=seed.length?2166136261:0;let hash=offset;for(let index=0;index<seed.length;index++){hash^=seed.charCodeAt(index);hash=Math.imul(hash,16777619)}return palette[(hash>>>0)%palette.length]}
function installPackedDiffuseShader(material,packed,declaredAlpha,asgMask=false,paint=null,foliage=false,family=''){
 const painted=!!paint?.scraplabPaintResolved,materialKind=family||materialFamily({},painted,packed);
 material.onBeforeCompile=shader=>{
  if(painted){shader.uniforms.scraplabPaintColor={value:paint.clone()};shader.fragmentShader=shader.fragmentShader.replace('#include <common>','#include <common>\nuniform vec3 scraplabPaintColor;')}
  // Diffuse alpha is a paint mask on opaque game materials, not luminance.
  // ASG red owns cutout coverage; never let the independent paint mask erase it.
  const color=painted?'vec4 scraplabPaintSample = texture2D(map, vMapUv);\ndiffuseColor.rgb = mix(scraplabPaintColor, scraplabPaintSample.rgb, scraplabPaintSample.a);\n':'';
  const coverage=painted||!declaredAlpha||asgMask?'diffuseColor.a = opacity;\n':'';
  // ASG cutouts read the existing red channel. Keep the original green and
  // blue samples intact on the same source for specular lighting.
  if(asgMask)shader.fragmentShader=shader.fragmentShader.replace('#include <alphamap_fragment>',
   '#ifdef USE_ALPHAMAP\n diffuseColor.a *= texture2D( alphaMap, vAlphaMapUv ).r;\n#endif');
  shader.fragmentShader=shader.fragmentShader.replace('#include <map_fragment>',`#include <map_fragment>\n${color}${coverage}`);
 };
 material.customProgramCacheKey=()=>`scraplab-cartographic-texture-v16-${materialKind}-${painted?'paint-mask':'native'}-${declaredAlpha?'cutout':'solid'}-${asgMask?'asg':'diffuse'}`;
 material.userData.scraplabPaintMask=painted;material.userData.scraplabPaintMode=paint?.scraplabPaintMode||'NONE';return material;
}
function disposeMaterial(material){for(const value of(Array.isArray(material)?material:[material])){for(const texture of value?.userData?.scraplabOwnedTextures||[])texture?.dispose?.();value?.dispose?.()}}
function qualityRank(value){return value==='HIGH'?3:value==='BALANCED'?2:1}
async function identityHash(items){if(!globalThis.crypto?.subtle)throw new Error('Web Crypto SHA-256 is unavailable');const text=items.map(item=>String(item?.stableId||'')).join('\n'),data=new TextEncoder().encode(text),digest=await globalThis.crypto.subtle.digest('SHA-256',data);return[...new Uint8Array(digest)].map(value=>value.toString(16).padStart(2,'0')).join('')}

// Projected decals share the surface collection with water. They never
// become water in place, so a blend edit only needs the other surfaces.
// Keep insertion order for both the ordered projection and the liquid pass.
class ChunkSurfaces extends Set{
 constructor(){super();this.blendTargets=new Set()}
 add(mesh){if(!mesh.userData?.assetDecal)this.blendTargets.add(mesh);return super.add(mesh)}
 delete(mesh){this.blendTargets.delete(mesh);return super.delete(mesh)}
 clear(){this.blendTargets.clear();super.clear()}
}

// Chunk membership is the publication boundary for finalized model buffers.
// Model/block refiners publish immutable geometry. Unit-shape placeholders
// also have fixed placement until removal, but use their own projection
// membership so a proxy swap never reindexes a whole model family.
class ChunkMeshes extends Set{
 constructor(){super();this.staticModels=new Set();this.staticFamilies=new Map();this.proxyFamilies=new Map();this.other=new Set();this.dynamicReceivers=new Set();this.hoverTargets=new Set();this.modelRevision=0}
 add(mesh){
  if(this.has(mesh))return this;
  super.add(mesh);
  const d=mesh.userData;
  if(d.assetStaticPlacement){
   this.staticModels.add(mesh);this.rayKey=null;this.modelRevision++;
   let family=this.staticFamilies.get(d.family);
   if(!family)this.staticFamilies.set(d.family,family={members:new Set(),ordered:[],applied:null});
   family.members.add(mesh);family.ordered?.push(mesh);family.applied=null;
  }
  else {
   this.other.add(mesh);
   if(!d.assetFixedProxy&&!excludedReceiver(mesh))this.dynamicReceivers.add(mesh);
   if(d.assetFixedProxy){
    let family=this.proxyFamilies.get(d.family);
    if(!family)this.proxyFamilies.set(d.family,family={members:new Set(),ordered:[]});
    family.members.add(mesh);family.ordered?.push(mesh);
   }
  }
  // Family and liquid kind are fixed when a representation is published.
  // Visibility, debug mode and the water policy still resolve at pick time.
  if(d.assetLiquid||d.assetLiquidPickable||hasMapTooltip({layer:d.family}))this.hoverTargets.add(mesh);
  return this;
 }
 delete(mesh){
  if(!super.delete(mesh))return false;
  if(this.staticModels.delete(mesh)){
   this.rayKey=null;this.modelRevision++;
   const key=mesh.userData.family,family=this.staticFamilies.get(key);
   family.members.delete(mesh);family.ordered=null;
   if(!family.members.size)this.staticFamilies.delete(key);
  }
  if(mesh.userData.assetFixedProxy){
   const key=mesh.userData.family,family=this.proxyFamilies.get(key);
   family.members.delete(mesh);family.ordered=null;
   if(!family.members.size)this.proxyFamilies.delete(key);
  }
  this.other.delete(mesh);this.dynamicReceivers.delete(mesh);this.hoverTargets.delete(mesh);return true;
 }
 // Only finalized placement meshes share this broad phase. A tall or offset
 // creation can extend well outside the chunk that owns it, so use its true
 // world-space sphere, never the 256 m page rectangle. Liquids, proxies and
 // evolving projectors always retain their own unchanged Three ray tests.
 prepareRayBounds(T,group,revision){
  if(!this.staticModels.size||!group?.matrixWorld)return null;
  let key=this.rayKey;
  if(!key||key.revision!==revision||!key.world.equals(group.matrixWorld)){
   const box=new T.Box3(),sphere=new T.Sphere();
   key=this.rayKey={revision,world:group.matrixWorld.clone(),box};
   for(const mesh of this.staticModels){
    if(!mesh.isInstancedMesh||mesh.matrixAutoUpdate||mesh.parent!==group||
       mesh.raycast!==T.InstancedMesh.prototype.raycast||!mesh.matrixWorld.equals(key.world)){
     key.box=null;break;
    }
    if(!mesh.boundingSphere)mesh.computeBoundingSphere();
    sphere.copy(mesh.boundingSphere).applyMatrix4(mesh.matrixWorld);
    if(!Number.isFinite(sphere.radius)||sphere.radius<0||
       !Number.isFinite(sphere.center.x+sphere.center.y+sphere.center.z)){
     key.box=null;break;
    }
    box.expandByPoint(sphere.center.addScalar(-sphere.radius));
    box.expandByPoint(sphere.center.addScalar(2*sphere.radius));
   }
   if(key.box)box.expandByScalar(.0001);
  }
  return key.box;
 }
 rayCandidates(T,group,ray,revision){
  const box=ray?.intersectsBox&&this.prepareRayBounds(T,group,revision);
  return box&&!ray.intersectsBox(box)?this.other:this;
 }
 clear(){this.rayKey=null;super.clear();this.staticModels.clear();this.staticFamilies.clear();this.proxyFamilies.clear();this.other.clear();this.dynamicReceivers.clear();this.hoverTargets.clear();this.modelRevision++}
}

// A material can own several native textures. Decal cutouts also retain
// coverage resources from other chunks. Index those references by identity
// and keep eviction proportional to idle entries, even when the live scene
// alone exceeds the configured budget.
class AssetResourceMap extends Map {
 constructor(lookup=false){
  super();
  this.usedBytes=0;
  this.unowned=new Set();
  this.byValue=lookup?new Map():null;
 }
 set(key,record){
  if(this.has(key))this.delete(key);
  if(record.key==null)record.key=key;
  super.set(key,record);
  if(!record.refs)this.unowned.add(key);
  this.track(key,record);
  return this;
 }
 track(key,record){
  this.usedBytes+=record.bytes||0;
  if(!this.byValue||!record.value)return;
  let keys=this.byValue.get(record.value);
  if(!keys)this.byValue.set(record.value,keys=new Set());
  keys.add(key);
 }
 untrack(key,record){
  this.usedBytes-=record.bytes||0;
  const keys=this.byValue?.get(record.value);
  if(keys&&keys.delete(key)&&!keys.size)this.byValue.delete(record.value);
 }
 delete(key){
  const record=this.get(key);
  if(!record)return false;
  this.untrack(key,record);
  this.unowned.delete(key);
  return super.delete(key);
 }
 clear(){
  super.clear();
  this.usedBytes=0;this.unowned.clear();this.byValue?.clear();
 }
 publish(record,value,bytes){
  // A pending loader may finish after its scene was retired.
  const live=this.get(record.key)===record;
  if(live)this.untrack(record.key,record);
  record.value=value;record.bytes=bytes;
  if(live)this.track(record.key,record);
 }
 retain(record,key){
  if(!record.refs)this.unowned.delete(key);
  record.refs++;
 }
 retainValue(value,owner){
  const keys=this.byValue.get(value);
  if(!keys||!owner)return;
  for(const key of keys)if(!owner.has(key)){
   owner.add(key);this.retain(this.get(key),key);
  }
 }
 release(key){
  const record=this.get(key);
  if(!record||record.refs<=0)return;
  record.refs--;
  if(!record.refs)this.unowned.add(key);
 }
 candidates(){
  const list=[];
  for(const key of this.unowned){
   const record=this.get(key);
   if(!record.promise&&!record.refs)list.push(record);
  }
  // lastUsed is the strictly increasing acquisition sequence, independent
  // of when a material or a projected surface relinquished ownership.
  return list.sort((a,b)=>a.lastUsed-b.lastUsed);
 }
}

function readReach(region,manifest,mask=-1){
 const {X:x,Y:y,Reach:entries}=region||{};
 const {x0,x1,y0,y1,size}=manifest;
 if(!Number.isSafeInteger(x)||!Number.isSafeInteger(y)||x%size||y%size||
    x<x0||x>=x1||y<y0||y>=y1||!entries||typeof entries!=='object'||Array.isArray(entries))return null;
 const reach=[];
 for(const [family,box] of Object.entries(entries)){
  const bit=FAMILY_ORDER.indexOf(family);
  if(bit<0||!(mask&(1<<bit))||!Array.isArray(box)||box.length!==4||
     !box.every(Number.isSafeInteger)||box[0]>x||box[1]>y||box[2]<x+size||box[3]<y+size||
     x-box[0]>65536||y-box[1]>65536||box[2]-x-size>65536||box[3]-y-size>65536)return null;
  reach.push({bit:1<<bit,box});
 }
 return reach.length?reach:null;
}

export function surfaceRegions(raw,manifest){
 if(!Array.isArray(raw)||!raw.length||raw.length>4096)return null;
 const seen=new Set(),out=[];
 for(const region of raw){
  const reach=readReach(region,manifest);
  if(!reach)continue;
  const {X:x,Y:y}=region,key=x+':'+y;
  if(seen.has(key))return null;
  seen.add(key);out.push({x,y,reach});
 }
 return out.length?out:null;
}

function footprintHits(region,mask,x0,y0,x1,y1){
 let found;
 if(region.reach)for(const {bit,box} of region.reach){
  if(bit&mask&&box[0]<x1&&box[2]>x0&&box[1]<y1&&box[3]>y0)
   (found??=[]).push(box);
 }
 return found;
}

// A saved interior can have kilometres of empty space between two regions.
// Only trust a complete, world-local list. A missing or inconsistent entry
// keeps the rectangular scan, including all of its ordinary safety checks.
export function interiorRegions(terrain,manifest){
 const v=terrain?.indoor&&terrain.extent;
 if(!v?.Placements||!Array.isArray(v.Regions)||v.Regions.length>4096)return null;
 const counts=new Map(),seen=new Set(),regions=[];
 const {x0,x1,y0,y1,size}=manifest;
 for(const region of v.Regions){
  const {X:x,Y:y,Counts:values}=region||{};
  if(!Number.isSafeInteger(x)||!Number.isSafeInteger(y)||x%size||y%size||
     x<x0||x>=x1||y<y0||y>=y1||!values||seen.has(x+':'+y))return null;
  seen.add(x+':'+y);
  let mask=0;
  for(const [key,count] of Object.entries(values)){
   const bit=FAMILY_ORDER.indexOf(key);
   if(bit<0||!Number.isSafeInteger(count)||count<=0)return null;
   mask|=1<<bit;
   counts.set(key,(counts.get(key)||0)+count);
  }
  if(!mask)return null;
  const r={x,y,mask};
  if(values.creations&&!values.ground)r.otherCount=Object.values(values).reduce((a,b)=>a+b,0)-values.creations;
  if(region.Reach!=null){
   r.reach=readReach(region,manifest,mask);
   if(!r.reach)return null;
  }
  regions.push(r);
 }
 if(counts.size!==Object.keys(v.Placements).length)return null;
 let total=0;
 for(const [key,n]of counts){
  if(n!==v.Placements[key])return null;
  total+=n;
 }
 const continuous=regions.length<=160&&total<=250000;
 // A broad filter may already be loading an entire building. A small number
 // of hidden, dry scenery objects shouldn't restart the identical structure.
 const continuing=new Set();
 if(continuous&&counts.get('creations')>=8192)for(const region of regions)
  if(region.otherCount<=48)continuing.add(region.x+':'+region.y);
 return {regions:regions.sort((a,b)=>a.y-b.y||a.x-b.x),continuous,continuing};
}

export class WorldAssetSystem{
 constructor(THREE,parent,terrain,status,water=null){
  this.rays=new PlacementRays(THREE);
  this.THREE=THREE;this.parent=parent;this.terrain=terrain;this.water=water;this.status=status||(()=>{});this.root=new THREE.Group();this.root.name='Persistent Scrap Mechanic world-asset chunks';parent.add(this.root);
  this.root.matrixAutoUpdate=false;
  this.decalProjection=new DecalProjectionRefresh(this);
  this.resourceIdentities={};this.decodePool=new AssetDecodePool();this.definitions=new Map();this.chunks=new Map();this.fetchQueue=[];this.refineQueue=[];this.fetching=0;this.refining=0;this.decalsInFlight=0;this.maximumFetches=4;this.refinementLimit=this.decodePool.limit>=4?8:4;this.maximumRefinements=this.refinementLimit;
  this.ready=false;this.failed='';this.detail='summary';this.quality='HIGH';this.heightScale=1;this.visibleFamilies=new Set(FAMILY_ORDER);this.terrainVisible=true;this.desiredKeys=new Set();this.visibleKeys=new Set();this.chunkManifest=null;this.disposed=false;this.streamingActive=false;this.overviewSuppressed=true;this.visibilityAlpha=0;this.transitionFrom=0;this.transitionTarget=0;this.transitionStarted=0;this.reducedMotion=false;this.lastAppliedFadeAlpha=-1;this.terrainDetailBlend=0;this.root.visible=false;
  this.modelResources=new AssetResourceMap();this.textureResources=new AssetResourceMap(true);this.materialResources=new AssetResourceMap(true);this.modelBudget=384*1024*1024;this.textureBudget=512*1024*1024;this.materialBudget=4096;this.retryDelay=5000;this.retryWakeTimer=null;this.retryWakeAt=0;this.fbx=new FBXLoader();this.fbx.loadTextures=false;this.collada=new ColladaLoader();this.collada.loadTextures=false;this.tga=new TGALoader();this.sequence=0;
  this.modelVisibilityRevision=0;this.renderBatcher=new AssetRenderBatcher(THREE,this);
  // The extra residency is bounded independently of normal visible uploads.
  // Avoid speculative GPU allocations on low-memory devices.
  const memory=globalThis.navigator?.deviceMemory??0;
  this.textureReadiness=new TextureReadinessQueue({
   prefetchLimit:(memory>=8?768:memory>=6?256:0)*1024*1024,
   prefetchView:t=>this.THREE.REVISION==='185'&&(t.constructor===this.THREE.DataTexture||t.constructor===this.THREE.Texture)?textureView(t):null,
   protectedSources:()=>{
    const ids=new Set();
    for(const c of this.chunks.values())if(c.desired&&!c.disposed&&c.hintedSources)for(const id of c.hintedSources)ids.add(id);
    return ids;
   }
  });
  this.stats={definitions:0,meshDefinitions:0,texturedDefinitions:0,proxyDefinitions:0,placements:0,receivedPlacements:0,expectedPlacements:0,exactPlacements:0,fallbackPlacements:0,submergedCulled:0,submergedRetained:0,models:0,proxies:0,decals:0,liquids:0,liveLiquids:0,liquidDetailBlend:0,blueprints:0,desiredChunks:0,visibleChunks:0,queuedChunks:0,fetchingChunks:0,proxyReadyChunks:0,refiningChunks:0,completeChunks:0,failedChunks:0,failedDefinitions:0,cachedChunks:0,pageRequests:0,pageCacheHits:0,retries:0,chunkEvictions:0,resourceEvictions:0,modelLoads:0,textureLoads:0,materialLoads:0,modelReuseHits:0,textureReuseHits:0,materialReuseHits:0,invariantFailures:0,staleResponses:0,pausedRequests:0,abortedStaleRequests:0,cacheReuses:0,overviewSuppressed:true,detail:'SUMMARY',truncated:false}
 }
 static chunkInfo(raw){
  if(v(raw,'success','Success')===false)throw new Error(v(raw,'error','Error')||'asset chunk manifest unavailable');
  const info={
   schema:number(v(raw,'schemaVersion','SchemaVersion'))|0,
   scene:String(v(raw,'sceneFingerprint','SceneFingerprint')||''),
   binary:v(raw,'binaryVersion','BinaryVersion')===1,
   size:number(v(raw,'chunkSize','ChunkSize'))|0,pageSize:number(v(raw,'pageSize','PageSize'))|0,
   x0:number(v(raw,'worldMinX','WorldMinX')),x1:number(v(raw,'worldMaxX','WorldMaxX')),
   y0:number(v(raw,'worldMinY','WorldMinY')),y1:number(v(raw,'worldMaxY','WorldMaxY'))
  };
  if(info.schema!==1||info.size!==128||info.pageSize!==1500||!(info.x1>info.x0&&info.y1>info.y0))
   throw new Error('asset chunk manifest is incompatible');
  return info;
 }
 matchesManifests([raw,chunkRaw]){
  if(!this.ready||this.disposed||!this.chunkManifest?.scene||!this.catalogFingerprint||
     v(raw,'success','Success')===false||
     v(raw,'catalogFingerprint','CatalogFingerprint')!==this.catalogFingerprint)return false;
  const info=WorldAssetSystem.chunkInfo(chunkRaw);
  for(const k of Object.keys(info))if(info[k]!==this.chunkManifest[k])return false;

  // Unit models and world effects publish extra routes to resourceIdentities.
  // Compare exactly the original world routes, including additions and
  // deletions. Keep requesting the manifest so the host registers its files.
  const next=v(raw,'resourceIdentities','ResourceIdentities')||{};
  if(Object.keys(next).length!==this.worldRoutes.length)return false;
  for(const route of this.worldRoutes)if(!Object.hasOwn(next,route)||
    this.resourceIdentities[route]!==next[route])return false;

  const defs=v(raw,'definitions','Definitions');
  if(!Array.isArray(defs))return false;
  const ids=new Set();
  for(const def of defs){
   const current=this.definitions.get(String(v(def,'definitionId','DefinitionId')||''));
   const high=String(v(v(def,'highDetail','HighDetail'),'definitionId','DefinitionId')||'');
   if(!current||ids.has(current.id)||current.highDetailId!==high)return false;
   ids.add(current.id);
   if(high){
    if(ids.has(high)||!this.definitions.has(high))return false;
    ids.add(high);
   }
  }
  return ids.size===this.definitions.size;
 }
 static requestManifests(signal,api='api/'){
  return Promise.all([mapJson(api+'world-assets/manifest',{signal}),mapJson(api+'world-assets/chunk-manifest',{signal})]);
 }
 async initialize({signal,manifests,api='api/'}={}){
  this.api=api;
  try{
   const[raw,chunkRaw]=manifests??await WorldAssetSystem.requestManifests(signal,api);
   if(this.disposed)throw new Error('Asset system disposed');
   signal?.throwIfAborted();
   if(v(raw,'success','Success')===false)throw new Error(v(raw,'error','Error')||'asset manifest unavailable');
   this.chunkManifest=WorldAssetSystem.chunkInfo(chunkRaw);
   this.interiorIndex=interiorRegions(this.terrain,this.chunkManifest);
   this.surfaceRegions=this.terrain?.indoor?null:surfaceRegions(v(chunkRaw,'extendedRegions','ExtendedRegions'),this.chunkManifest);
   this.catalogFingerprint=v(raw,'catalogFingerprint','CatalogFingerprint');
   this.resourceIdentities=v(raw,'resourceIdentities','ResourceIdentities')||{};
   this.worldRoutes=Object.keys(this.resourceIdentities);
    const rawDefinitions=(v(raw,'definitions','Definitions')||[]).flatMap(d=>{const high=v(d,'highDetail','HighDetail');return high?[d,high]:[d]});
    for(const rawDef of rawDefinitions){const rawSubmeshes=v(rawDef,'submeshes','Submeshes')||[],rawRegion=v(rawDef,'atlasRegion','AtlasRegion')||[],rawPalette=v(rawDef,'colorPalette','ColorPalette')||[],rawDepthColors=v(rawDef,'liquidDepthColors','LiquidDepthColors')||[],rawDepthAlphas=v(rawDef,'liquidDepthAlphas','LiquidDepthAlphas')||[],defaults=v(rawDef,'defaultColorMap','DefaultColorMap')||{},defaultColorMap={};for(const[key,value]of Object.entries(defaults))defaultColorMap[key]=String(value||'');const d={id:String(v(rawDef,'definitionId','DefinitionId')||''),uuid:String(v(rawDef,'uuid','Uuid')||'').toLowerCase(),name:String(v(rawDef,'name','Name')||'World Asset'),family:String(v(rawDef,'family','Family')||'structures'),kind:String(v(rawDef,'sourceKind','SourceKind')||'ASSET'),source:String(v(rawDef,'source','Source')||''),visualKind:String(v(rawDef,'visualKind','VisualKind')||'MODEL_OR_PROXY'),visible:v(rawDef,'visible','Visible')!==false,liquidKind:String(v(rawDef,'liquidKind','LiquidKind')||''),liquidColor:String(v(rawDef,'liquidColor','LiquidColor')||''),liquidOpacity:number(v(rawDef,'liquidOpacity','LiquidOpacity')),liquidDepthColors:rawDepthColors.map(value=>cssColor(value)?parseInt(value.slice(1),16):value),liquidDepthAlphas:rawDepthAlphas,colorPalette:rawPalette.map(value=>String(value||'')).filter(cssColor),atlasRegion:rawRegion.map(x=>number(x)|0),atlasColumns:number(v(rawDef,'atlasColumns','AtlasColumns'))|0,atlasRows:number(v(rawDef,'atlasRows','AtlasRows'))|0,model:String(v(rawDef,'modelRoute','ModelRoute')||''),modelFormat:String(v(rawDef,'modelFormat','ModelFormat')||'').toUpperCase(),poseModel:String(v(rawDef,'poseModelRoute','PoseModelRoute')||''),diffuse:String(v(rawDef,'diffuseRoute','DiffuseRoute')||''),asg:String(v(rawDef,'asgRoute','AsgRoute')||''),normal:String(v(rawDef,'normalRoute','NormalRoute')||''),parentBlockUuid:String(v(rawDef,'parentBlockUuid','ParentBlockUuid')||'').toLowerCase(),wedgeFrameSize:v(rawDef,'wedgeFrameSize','WedgeFrameSize')??null,wedgeBorderDiffuse:String(v(rawDef,'wedgeBorderDiffuseRoute','WedgeBorderDiffuseRoute')||''),wedgeBorderAsg:String(v(rawDef,'wedgeBorderAsgRoute','WedgeBorderAsgRoute')||''),wedgeBorderNormal:String(v(rawDef,'wedgeBorderNormalRoute','WedgeBorderNormalRoute')||''),material:String(v(rawDef,'material','Material')||''),alpha:!!v(rawDef,'alphaCutout','AlphaCutout'),blockTiling:blockTilingValue(v(rawDef,'blockTiling','BlockTiling')),mesh:!!v(rawDef,'meshSupported','MeshSupported'),width:Math.max(.02,number(v(rawDef,'width','Width'),4)),depth:Math.max(.02,number(v(rawDef,'depth','Depth'),4)),height:Math.max(.02,number(v(rawDef,'height','Height'),4)),centerX:number(v(rawDef,'boundsCenterX','BoundsCenterX')),centerY:number(v(rawDef,'boundsCenterY','BoundsCenterY')),centerZ:number(v(rawDef,'boundsCenterZ','BoundsCenterZ')),metricBounds:!!v(rawDef,'metricBounds','MetricBounds'),boundsSource:String(v(rawDef,'boundsSource','BoundsSource')||''),coverage:String(v(rawDef,'coverage','Coverage')||'PROXY'),defaultColorMap,submeshes:rawSubmeshes.map(s=>({index:number(v(s,'index','Index'))|0,name:String(v(s,'name','Name')||''),material:String(v(s,'material','Material')||''),diffuse:String(v(s,'diffuseRoute','DiffuseRoute')||''),asg:String(v(s,'asgRoute','AsgRoute')||''),normal:String(v(s,'normalRoute','NormalRoute')||''),colorChannel:String(v(s,'colorChannel','ColorChannel')||''),alpha:!!v(s,'alphaCutout','AlphaCutout'),renderMode:String(v(s,'renderMode','RenderMode')||'OPAQUE').toUpperCase(),visualRole:String(v(s,'visualRole','VisualRole')||'SURFACE').toUpperCase(),textureTiling:(v(s,'textureTiling','TextureTiling')||[]).map(value=>number(value,1)),hidden:!!v(s,'hidden','Hidden')}))};d.highDetailId=String(v(v(rawDef,'highDetail','HighDetail'),'definitionId','DefinitionId')||'');this.definitions.set(d.id,d)}
   for(const rawDef of rawDefinitions){const definition=this.definitions.get(String(v(rawDef,'definitionId','DefinitionId')||'')),rawSubmeshes=v(rawDef,'submeshes','Submeshes')||[];for(let index=0;index<(definition?.submeshes?.length||0);index++){const raw=rawSubmeshes[index]||{},visual=definition.submeshes[index];visual.flow=v(raw,'flow','Flow')||null;visual.metalProfile=String(v(raw,'metalProfile','MetalProfile')||'');visual.surfaceLighting=v(raw,'surfaceLighting','SurfaceLighting')!==false;visual.foliageLighting=!!v(raw,'foliageLighting','FoliageLighting');visual.diffuseUvChannel=number(v(raw,'diffuseUvChannel','DiffuseUvChannel'))===1?1:0;visual.asgUvChannel=number(v(raw,'asgUvChannel','AsgUvChannel'))===1?1:0;visual.normalUvChannel=number(v(raw,'normalUvChannel','NormalUvChannel'))===1?1:0;visual.detailNormalUvChannel=number(v(raw,'detailNormalUvChannel','DetailNormalUvChannel'))===1?1:0;visual.detailNormal=String(v(raw,'detailNormalRoute','DetailNormalRoute')||'');visual.trimMaterial=!!v(raw,'trimMaterial','TrimMaterial');visual.vertexOcclusion=!!v(raw,'vertexOcclusion','VertexOcclusion')}}

   this.stats.definitions=this.definitions.size;this.stats.meshDefinitions=[...this.definitions.values()].filter(x=>x.mesh).length;this.stats.texturedDefinitions=[...this.definitions.values()].filter(x=>!!x.diffuse).length;this.stats.proxyDefinitions=[...this.definitions.values()].filter(x=>x.visible&&!x.mesh).length;this.ready=true;this.status(`${this.definitions.size.toLocaleString()} DEFINITIONS · PERSISTENT CHUNKS READY`)
  }catch(error){if(signal?.aborted)throw error;this.failed=error?.message||String(error);console.error('ScrapLab world assets unavailable:',error);this.status(`WORLD ASSET FALLBACK · ${this.failed}`)}
 }
  normalizePlacement(raw){
   // Keep named access sites monomorphic for each scanner schema. A
   // shared dynamic-key accessor ran millions of times on cold routes.
   const p=raw?.position??raw?.Position,r=raw?.rotation??raw?.Rotation,s=raw?.scale??raw?.Scale;
   const o=raw?.visualOffset??raw?.VisualOffset,t=raw?.textureGridOrigin??raw?.TextureGridOrigin;
   const rawMap=raw?.colorMap??raw?.ColorMap,colorMap={};
   if(rawMap)for(const key of Object.keys(rawMap))colorMap[key]=String(rawMap[key]||'');
   return{
    stableId:String((raw?.stableId??raw?.StableId)||''),
    uuid:String((raw?.uuid??raw?.Uuid)||''),
    definitionId:String((raw?.definitionId??raw?.DefinitionId)||''),
    name:String((raw?.name??raw?.Name)||'World Asset'),
    contextName:String((raw?.contextName??raw?.ContextName)||''),
    family:String((raw?.family??raw?.Family)||'structures'),
    sourceKind:String((raw?.sourceKind??raw?.SourceKind)||'ASSET'),
    source:String((raw?.source??raw?.Source)||'INSTALLED GAME'),
    position:{x:number((p?.x??p?.X)),y:number((p?.y??p?.Y)),z:number((p?.z??p?.Z))},
    rotation:{x:number((r?.x??r?.X)),y:number((r?.y??r?.Y)),z:number((r?.z??r?.Z)),w:number((r?.w??r?.W),1)},
    scale:{x:number((s?.x??s?.X),1),y:number((s?.y??s?.Y),1),z:number((s?.z??s?.Z),1)},
    visualOffset:{x:number((o?.x??o?.X)),y:number((o?.y??o?.Y)),z:number((o?.z??o?.Z))},
    textureGridOrigin:{x:number((t?.x??t?.X)),y:number((t?.y??t?.Y)),z:number((t?.z??t?.Z))},
    visualWidth:Math.max(0,number((raw?.visualWidth??raw?.VisualWidth))),
    visualDepth:Math.max(0,number((raw?.visualDepth??raw?.VisualDepth))),
    visualHeight:Math.max(0,number((raw?.visualHeight??raw?.VisualHeight))),
    visualShapeCount:number((raw?.visualShapeCount??raw?.VisualShapeCount))|0,
    visualExpectedShapeCount:number((raw?.visualExpectedShapeCount??raw?.VisualExpectedShapeCount))|0,
    visualPublishedShapeCount:number((raw?.visualPublishedShapeCount??raw?.VisualPublishedShapeCount))|0,
    visualUnresolvedShapeCount:number((raw?.visualUnresolvedShapeCount??raw?.VisualUnresolvedShapeCount))|0,
    cellX:number((raw?.cellX??raw?.CellX))|0,
    cellY:number((raw?.cellY??raw?.CellY))|0,
    color:String((raw?.color??raw?.Color)||''),
    decalLayer:number((raw?.decalLayer??raw?.DecalLayer))|0,
    jointLength:number((raw?.jointLength??raw?.JointLength)),colorMap,
    proxy:!!(raw?.proxy??raw?.Proxy)
   };
  }
  update(bounds,zoom,quality,visible,options={}){
   if(options.cameraRevision!==this.refinementCamera){
    this.refinementCamera=options.cameraRevision;this.refinementMotionUntil=performance.now()+70;
   }
   this.renderBatcher?.setWarmContext(options.renderer,options.scene,options.camera);
   if(!this.ready||this.disposed)return;
   if(this.quality!==quality){
    const compactChanged=!!this.terrain?.indoor&&((this.quality==='LOW')!==(quality==='LOW'));
    this.qualityRevision=(this.qualityRevision||0)+1;
    for(const chunk of this.chunks.values()){
     for(const id of chunk.refinedDefinitions)
      if(compactChanged&&chunk.appearances?.has(id)||this.definitions.get(id)?.highDetailId)
       chunk.refinedDefinitions.delete(id);
     chunk.refinedRank=0;
    }
   }
   this.quality=quality;this.syncStructureSides();this.view=options.view;this.reducedMotion=!!options.reducedMotion;
   this.visibleFamilies=new Set(FAMILY_ORDER.filter(value=>visible.has(value)));this.terrainVisible=visible.has('terrain');
   const continuous=!!this.interiorIndex?.continuous,close=continuous||zoom>=5;
   const requestedEnvironment=ENVIRONMENT_FAMILIES.filter(value=>this.visibleFamilies.has(value));
   const requestedPhysical=close?PHYSICAL_FAMILIES.filter(value=>this.visibleFamilies.has(value)):[];
   if(this.terrainVisible&&!this.terrain?.indoor&&!requestedEnvironment.includes('ground'))requestedEnvironment.push('ground');
   if(continuous)this.streamingActive=true;
   else if(this.streamingActive&&zoom<=ASSET_HIDE_ZOOM)this.streamingActive=false;
   else if(!this.streamingActive&&zoom>=ASSET_SHOW_ZOOM)this.streamingActive=true;
   if(!requestedEnvironment.length&&!requestedPhysical.length)this.streamingActive=false;
   this.overviewSuppressed=!this.streamingActive&&zoom<ASSET_SHOW_ZOOM;
   this.stats.overviewSuppressed=this.overviewSuppressed;
   this.setTransitionTarget(this.streamingActive?1:0,performance.now(),this.reducedMotion);
   if(quality==='LOW'&&!this.terrain?.indoor&&!requestedEnvironment.length){requestedPhysical.length=0;this.streamingActive=false;this.overviewSuppressed=zoom<ASSET_SHOW_ZOOM;this.stats.overviewSuppressed=this.overviewSuppressed;this.setTransitionTarget(0,performance.now(),this.reducedMotion)}
   if(!this.streamingActive){this.detail='summary';this.stats.detail='SUMMARY';this.suppressStreaming();this.applyFade();this.updateStats();return}
   const detail=close&&(quality!=='LOW'||this.terrain?.indoor)?'close':'region',requested=[...requestedEnvironment];if(detail==='close')requested.push(...requestedPhysical);this.requestedFamilies=new Set(requested);const residentIndex=this.residentPhysicalSupersets(detail,requested,true);this.detail=detail;this.stats.detail=detail.toUpperCase();this.root.visible=true;
   const visibleChunks=this.chunkKeys(bounds,detail,0,requested,true,residentIndex);
   this.renderKeys=this.view?.perspective?new Set():null;
   const desiredChunks=this.chunkKeys(bounds,detail,1,requested,true,residentIndex,this.renderKeys);
   const center=options.view?.center||{x:(bounds.x0+bounds.x1)/2,y:(bounds.y0+bounds.y1)/2};this.visibleKeys=new Set(visibleChunks.map(item=>item.key));this.desiredKeys=new Set(desiredChunks.map(item=>item.key));
   for(const item of desiredChunks){let chunk=this.chunks.get(item.key),reentered=false;if(!chunk){chunk=this.createChunk(item,detail);this.chunks.set(item.key,chunk)}else reentered=!chunk.desired;chunk.desired=true;if(reentered&&chunk.placements.length){this.stats.cacheReuses++;if(chunk.coverageComplete)this.stats.pageCacheHits++}chunk.lastUsed=++this.sequence;chunk.priority=(this.visibleKeys.has(item.key)?0:1000000)+Math.hypot(item.x+this.chunkManifest.size/2-center.x,item.y+this.chunkManifest.size/2-center.y);chunk.group.visible=true;if(chunk.state==='QUEUED')this.queueFetch(chunk);if(chunk.coverageComplete&&this.needsRefinement(chunk)&&qualityRank(quality)>chunk.refinedRank&&chunk.state!=='REFINING'&&chunk.retryAt<=Date.now())this.queueRefine(chunk)}
   for(const chunk of this.chunks.values()){if(!this.desiredKeys.has(chunk.key)){chunk.desired=false;chunk.priority=Number.MAX_SAFE_INTEGER;chunk.group.visible=false}}this.activateEligibleRetries();this.refreshVisibility();this.sortQueues();this.evictChunks();
   if(desiredChunks.length&&(requestedEnvironment.includes('roads')||requestedEnvironment.includes('ground')))this.decalProjection?.receivers?.primeTerrain?.(this);
   this.pump();this.applyFade();this.updateStats()
  }
  setTransitionTarget(target,now,reducedMotion){if(target===this.transitionTarget)return;this.transitionFrom=this.visibilityAlpha;this.transitionTarget=target;this.transitionStarted=now;if(reducedMotion)this.visibilityAlpha=target}
  suppressStreaming(){
   this.desiredKeys.clear();for(const chunk of this.chunks.values()){chunk.desired=false;chunk.priority=Number.MAX_SAFE_INTEGER;if(chunk.fetchController){chunk.fetchController.abort();chunk.fetchController=null;this.stats.abortedStaleRequests++}}
   const paused=this.fetchQueue.length+this.refineQueue.length;this.stats.pausedRequests+=paused;for(const chunk of this.fetchQueue)chunk.queuedFetch=false;for(const chunk of this.refineQueue)chunk.queuedRefine=false;this.fetchQueue=[];this.refineQueue=[];this.refreshVisibility()
  }
  applyFade(){
   const alpha=Math.max(0,Math.min(1,this.visibilityAlpha));
   this.root.visible=this.transitionTarget>0||alpha>.001;
   if(!this.root.visible){this.visibleKeys.clear();this.refreshVisibility()}
   if(Math.abs(alpha-this.lastAppliedFadeAlpha)<.0001)return;
   this.lastAppliedFadeAlpha=alpha;
   const seen=new Set();
   for(const chunk of this.chunks.values())for(const mesh of chunk.meshes)this.applyMeshFade(mesh,seen);
  }
  applyMeshFade(mesh,seen){
   const alpha=Math.max(0,Math.min(1,this.visibilityAlpha));
   for(const material of Array.isArray(mesh.material)?mesh.material:[mesh.material]){
    if(!material||seen?.has(material)||material.userData?.scraplabBakedWater)continue;
    seen?.add(material);
    if(material.uniforms?.uOpacity&&material.userData?.scraplabAdaptiveWater){
     material.uniforms.uOpacity.value=Math.max(0,number(mesh.userData?.assetLiquidBaseOpacity,1)*this.terrainDetailBlend*alpha);
     material.depthWrite=material.uniforms.uOpacity.value>.002;continue;
    }
    material.userData??={};
    const base=material.userData.scraplabAssetFadeBase??={opacity:number(material.opacity,1),transparent:!!material.transparent,depthWrite:material.depthWrite!==false};
    material.opacity=base.opacity*alpha;
    if(material.userData.scraplabFlow)material.uniforms.uOpacity.value=material.opacity;
    material.depthWrite=base.depthWrite&&alpha>=.999;
    const transparent=base.transparent||alpha<.999;
    // Opacity and depth writes are uniforms/render state. Only crossing the
    // opaque/transparent boundary changes shader defines. Re-invalidating every
    // resident material when one decal arrives made streaming recheck thousands
    // of programs each frame.
    if(material.transparent!==transparent){material.transparent=transparent;material.needsUpdate=true}
   }
  }
  animate(now=performance.now(),reducedMotion=this.reducedMotion){
   if(this.flowClock){
    if(!reducedMotion&&this.lastFlow!=null)this.flowClock.value+=Math.min(.1,Math.max(0,(now-this.lastFlow)*.001));
    this.lastFlow=now;
   }
   this.decalProjection?.update(now);const previous=this.visibilityAlpha;if(reducedMotion)this.visibilityAlpha=this.transitionTarget;else if(Math.abs(this.visibilityAlpha-this.transitionTarget)>.001){const progress=Math.max(0,Math.min(1,(number(now)-this.transitionStarted)/ASSET_FADE_MS)),eased=progress*progress*(3-2*progress);this.visibilityAlpha=this.transitionFrom+(this.transitionTarget-this.transitionFrom)*eased;if(progress>=1)this.visibilityAlpha=this.transitionTarget}this.applyFade();return Math.abs(previous-this.visibilityAlpha)>.0001}
  // A turn must not pause already requested nearby work. Retention is restricted
  // to background requests inside the current bounded prefetch rectangle;
  // renderKeys keep offscreen chunks out of rendering and receiver traversal.
  residentPhysicalSupersets(detail,families,allowScenery=false){
   // The scanner filters immutable anchors before paging. A verified chunk
   // can also answer a narrower visibility request without evicting the full
   // models. Keep the water and projector payloads exact, including their
   // embedded occlusion meshes. Receiver visibility is updated separately.
   const result=new Map(),wanted=new Set(families);
   // All verified interior decal meshes, including their loading outlines,
   // belong to roads. Their projection refresh and pickers both honor that
   // layer. Indoors, ground also gates both halves of a liquid (including
   // its pick quad). Baked/raster water has separate ownership rules.
   const indoor=allowScenery&&this.terrain?.indoor;
   const gatedPools=indoor&&!this.terrain.basemapReady;
   const reusable=indoor?FAMILY_ORDER:allowScenery?['vegetation','structures','rocks',...PHYSICAL_FAMILIES]:PHYSICAL_FAMILIES;
   if(reusable.every(f=>wanted.has(f)))return result;
   for(const chunk of this.chunks.values()){
    // An exact family match always uses its canonical cache key. Only a
    // strict superset can supply an alternative address.
    if(chunk.families?.length<=families.length)continue;
    if(chunk.disposed||chunk.detail!==detail||chunk.sceneFingerprint!==this.chunkManifest.scene)continue;
   const key=chunk.x+':'+chunk.y;
   // Continue the original request, including its own page and final
   // hashes. Only visible families can draw, project or receive a pick.
   // Never resume a suspended prefix or start a wider read here.
   const loading=indoor&&detail==='close'&&chunk.desired&&wanted.has('creations')&&
    this.interiorIndex?.continuing?.has(key)&&!chunk.lastError&&!chunk.liquids.length&&
    this.networkAvailable!==false&&!chunk.refinementFailures?.size&&
    (chunk.state==='QUEUED'&&chunk.queuedFetch&&!chunk.receivedPages.size||
     chunk.state==='FETCHING'&&chunk.fetchController&&!chunk.fetchController.signal.aborted||
     chunk.coverageComplete&&(chunk.state==='PROXY_READY'||chunk.state==='REFINING'));
   if(!loading&&(chunk.state!=='COMPLETE'||!chunk.baseReady||!chunk.coverageComplete||chunk.expectedCount<0||chunk.receivedIds.size!==chunk.expectedCount||chunk.placements.length!==chunk.expectedCount))continue;
    if(!families.every(f=>chunk.families.includes(f))||chunk.families.some(f=>!wanted.has(f)&&!reusable.includes(f)))continue;
    if(allowScenery&&(chunk.liquids.some(p=>!wanted.has(p.family)&&!(gatedPools&&p.family==='ground'))||chunk.decals.some(p=>!wanted.has(p.family)&&!(indoor&&p.family==='roads'&&(chunk.decalsReady||loading)))||
        chunk.blueprints.some(p=>p.family!=='structures')))continue;
    const previous=result.get(key);
    if(!previous||chunk.families.length<previous.families.length||chunk.families.length===previous.families.length&&chunk.key<previous.key)result.set(key,chunk);
   }
   // Rebuilt once per synchronous update, bounded by the resident chunk count.
   // No cache survives completion, disposal, quality or world changes.
   return result;
  }
  projectChunkKeys(rect,ring,retainRequests,rendered){
   if(!this.view?.perspective)return rect;
   const size=this.chunkManifest.size,margin=ring*size,result=[];
   for(const item of rect){
    const {x,y,key}=item;
    if(this.view.intersects(x-margin,y-margin,x+size+margin,y+size+margin)||
       item.reach?.some(box=>this.view.intersects(box[0],box[1],box[2],box[3]))){
     result.push(item);rendered?.add(key);
    }else if(retainRequests&&ring>0&&this.chunks.has(key)){
     // Keep a previously requested neighbour loading across a quick turn.
     // It never enters the draw set solely because it has a pending request.
     result.push(item);
    }
   }
   return result;
  }
  chunkKeys(bounds,detail,ring,families,retainRequests=true,residentIndex=null,rendered=null){
   const {size,x0,x1,y0,y1}=this.chunkManifest;
   // In an indexed interior we enumerate only existing addresses. A mesh
   // can reach past the outermost address even with its centre offscreen.
   const index=this.interiorIndex;
   const minimumX=Math.max(index?-Infinity:x0,Math.floor(bounds.x0/size)*size-ring*size);
   const maximumX=Math.min(index?Infinity:x1-size,Math.floor((bounds.x1-.000001)/size)*size+ring*size);
   const minimumY=Math.max(index?-Infinity:y0,Math.floor(bounds.y0/size)*size-ring*size);
   const maximumY=Math.min(index?Infinity:y1-size,Math.floor((bounds.y1-.000001)/size)*size+ring*size);
   // Cache only an immutable rectangle of addresses. Recheck the live
   // frustum and pending work every frame, including unaltered bounds.
   const reusable=residentIndex?.size===0&&(ring===0||ring===1);
   if(reusable){
    const old=this.chunkRectangles?.[ring];
    if(old&&old.minimumX===minimumX&&old.maximumX===maximumX&&old.minimumY===minimumY&&old.maximumY===maximumY&&
       old.index===index&&old.surface===this.surfaceRegions&&old.size===size&&old.detail===detail&&old.families.length===families.length&&
       old.families.every((v,i)=>families[i]===v))return this.projectChunkKeys(old.result,ring,retainRequests,rendered);
   }
   const prefix=detail+':'+[...families].sort().join('+')+':',result=[];
   const append=(x,y,reach)=>{
    const exact=prefix+x+':'+y;
    const key=!residentIndex?.size||this.chunks.has(exact)?exact:residentIndex.get(x+':'+y)?.key||exact;
    const item={x,y,families:[...families],key};
    if(reach)item.reach=reach;
    result.push(item);
   };
   if(index){
    let mask=0;
    for(const family of families)mask|=1<<FAMILY_ORDER.indexOf(family);
    for(const region of index.regions){
     if(!(region.mask&mask))continue;
     const {x,y}=region;
     // Keep a single owner even for multiple visible families.
     const reach=footprintHits(region,mask,minimumX,minimumY,maximumX+size,maximumY+size);
     if(reach||x>=minimumX&&x<=maximumX&&y>=minimumY&&y<=maximumY)append(x,y,reach);
    }
   }else{
    const extended=this.surfaceRegions;
    const columns=1+(maximumX-minimumX)/size;
    for(let y=minimumY;y<=maximumY;y+=size)for(let x=minimumX;x<=maximumX;x+=size)append(x,y);
    if(extended&&columns>0&&maximumY>=minimumY){
     let mask=0,added=false;
     for(const family of families)mask|=1<<FAMILY_ORDER.indexOf(family);
     for(const region of extended){
      const reach=footprintHits(region,mask,minimumX,minimumY,maximumX+size,maximumY+size);
      if(!reach)continue;
      const {x,y}=region;
      if(x>=minimumX&&x<=maximumX&&y>=minimumY&&y<=maximumY){
       result[((y-minimumY)*columns+x-minimumX)/size].reach=reach;
      }else{append(x,y,reach);added=true}
     }
     if(added)result.sort((a,b)=>a.y-b.y||a.x-b.x);
    }
   }
   if(reusable){
    this.chunkRectangles??=[];
    this.chunkRectangles[ring]={index,surface:this.surfaceRegions,minimumX,maximumX,minimumY,maximumY,size,detail,families:[...families],result};
   }
   return this.projectChunkKeys(result,ring,retainRequests,rendered);
  }
  createChunk(item,detail){this.decalProjection?.invalidate?.(true);const group=new this.THREE.Group();group.matrixAutoUpdate=false;
   // Three updates descendants even when the entire chunk will fail its
   // visibility test. Skip this walk only during the private draw pass.
   // Picking, projection, explicit force and parent changes stay eager.
   if(!this.chunkDrawUpdate){
    const update=this.THREE.Group.prototype.updateMatrixWorld,owner=this;
    this.chunkDrawUpdate=function(force){
     if(!force&&this.visible===false&&!this.matrixAutoUpdate&&!this.matrixWorldNeedsUpdate&&owner.renderBatcher?.active)return;
     return update.call(this,force)
    };
   }
   group.updateMatrixWorld=this.chunkDrawUpdate;
   group.name=`Asset chunk ${item.x},${item.y} ${detail}`;this.root.add(group);return{key:item.key,x:item.x,y:item.y,detail,sceneFingerprint:this.chunkManifest?.scene,families:[...(item.families||[])],group,state:'QUEUED',desired:true,priority:0,lastUsed:++this.sequence,pageCount:0,expectedCount:-1,contentHash:'',receivedPages:new Set(),receivedIds:new Set(),placements:[],visiblePlacements:[],ordinary:[],decals:[],liquids:[],blueprints:[],waterVolumes:[],meshes:new ChunkMeshes(),proxyMeshes:new Set(),exactMeshes:new Set(),surfaceMeshes:new ChunkSurfaces(),proxyByDefinition:new Map(),proxyIds:new Set(),exactIds:new Set(),culledIds:new Set(),submergedIds:new Set(),refinedDefinitions:new Set(),refinementFailures:new Map(),modelKeys:new Set(),textureKeys:new Set(),materialKeys:new Set(),coverageComplete:false,baseReady:false,decalsReady:false,refinedRank:0,retryAt:0,lastError:'',disposed:false,queuedFetch:false,queuedRefine:false,fetchController:null}}
  setConnectionAvailable(available){
   if(this.networkAvailable===available)return;this.networkAvailable=available;
   if(!available){this.pausedDecals?.clear();if(this.retryWakeTimer)clearTimeout(this.retryWakeTimer);this.retryWakeTimer=null;this.retryWakeAt=0;for(const chunk of this.chunks.values())chunk.fetchController?.abort()}
   else{for(const chunk of this.chunks.values())chunk.retryAt=0;this.activateEligibleRetries();this.sortQueues();this.pump()}
  }
  queueFetch(chunk){if(chunk.queuedFetch||chunk.disposed||!chunk.desired||!this.streamingActive)return;chunk.queuedFetch=true;this.fetchQueue.push(chunk)}
  queueRefine(chunk){if(chunk.queuedRefine||chunk.disposed||!chunk.desired||!this.streamingActive||!chunk.coverageComplete)return;chunk.queuedRefine=true;if(chunk.state!=='REFINING')chunk.state='PROXY_READY';this.refineQueue.push(chunk)}
  sortQueues(){this.fetchQueue.sort((a,b)=>a.priority-b.priority||a.key.localeCompare(b.key));const tier=chunk=>(this.visibleKeys.has(chunk.key)?0:2)+(chunk.decals.length&&!chunk.decalsReady?0:1);this.refineQueue.sort((a,b)=>tier(a)-tier(b)||a.priority-b.priority||a.key.localeCompare(b.key))}
  needsRefinement(chunk){if(!chunk?.coverageComplete)return false;if(chunk.decals.length)return true;if(this.quality==='LOW')return !!this.terrain?.indoor&&chunk.detail==='close'&&!!chunk.ordinary.length;if(chunk.detail==='close')return true;return chunk.detail==='region'&&chunk.ordinary.some(item=>{const def=this.definitions.get(item.definitionId);return nativeTreeDefinition(def)||cutoutCropDefinition(def)})}
  activateEligibleRetries(){const now=Date.now();for(const chunk of this.chunks.values()){if(chunk.disposed||!chunk.desired||chunk.retryAt>now)continue;if(!chunk.coverageComplete&&chunk.state!=='FETCHING'){chunk.state='QUEUED';this.queueFetch(chunk)}else if(chunk.coverageComplete&&this.needsRefinement(chunk)&&qualityRank(this.quality)>chunk.refinedRank&&chunk.state!=='REFINING')this.queueRefine(chunk)}this.scheduleRetryWake()}
  scheduleRetryWake(){if(this.networkAvailable===false||this.disposed)return;const now=Date.now();let earliest=Infinity;for(const chunk of this.chunks.values()){if(chunk.disposed||!chunk.desired||chunk.retryAt<=now)continue;if(!chunk.coverageComplete||this.needsRefinement(chunk)&&qualityRank(this.quality)>chunk.refinedRank)earliest=Math.min(earliest,chunk.retryAt)}if(!Number.isFinite(earliest)){if(this.retryWakeTimer){clearTimeout(this.retryWakeTimer);this.retryWakeTimer=null;this.retryWakeAt=0}return}if(this.retryWakeTimer&&this.retryWakeAt<=earliest)return;if(this.retryWakeTimer)clearTimeout(this.retryWakeTimer);this.retryWakeAt=earliest;this.retryWakeTimer=setTimeout(()=>{this.retryWakeTimer=null;this.retryWakeAt=0;if(this.disposed)return;this.activateEligibleRetries();this.sortQueues();this.pump();this.updateStats()},Math.max(1,earliest-now))}
  takeReadyFetch(){const now=Date.now();for(let index=0;index<this.fetchQueue.length;index++){const chunk=this.fetchQueue[index];if(chunk.disposed||chunk.coverageComplete||!chunk.desired||!this.streamingActive){this.fetchQueue.splice(index--,1);chunk.queuedFetch=false;continue}if(chunk.retryAt>now)continue;this.fetchQueue.splice(index,1);chunk.queuedFetch=false;return chunk}this.scheduleRetryWake();return null}
  takeRefinement(){
   // Give the first visible roads priority. Once enough jobs are feeding
   // both projection workers, use remaining lanes for textures and models.
   // Never let offscreen prefetch jump a visible item, or idle a free lane.
   const queue=this.refineQueue,first=queue[0];
   if(this.decalsInFlight>=Math.ceil(this.maximumRefinements/2)&&first.decals.length&&!first.decalsReady){
    const visible=this.visibleKeys.has(first.key);
    for(let i=1;i<queue.length;i++){
     const next=queue[i];
     if(visible&&!this.visibleKeys.has(next.key))break;
     if(!next.decals.length||next.decalsReady)return queue.splice(i,1)[0];
    }
   }
   return queue.shift()
  }
  pump(){if(!this.streamingActive||this.networkAvailable===false||this.disposed)return;while(this.fetching<this.maximumFetches&&this.fetchQueue.length){const chunk=this.takeReadyFetch();if(!chunk)break;if(chunk.retryAt>0){this.stats.retries++;chunk.retryAt=0}this.fetching++;this.loadChunk(chunk).catch(error=>{if(error?.name==='AbortError'){chunk.state=chunk.coverageComplete?'PROXY_READY':'QUEUED';return}this.failChunk(chunk,error)}).finally(()=>{this.fetching--;this.pump();this.updateStats()})}this.sortQueues();while(this.refining<this.maximumRefinements&&this.refineQueue.length){const chunk=this.takeRefinement();chunk.queuedRefine=false;if(chunk.disposed||!chunk.desired||!chunk.coverageComplete||qualityRank(this.quality)<=chunk.refinedRank)continue;if(chunk.retryAt>Date.now()){this.scheduleRetryWake();continue}if(chunk.retryAt>0){this.stats.retries++;chunk.retryAt=0}const decalPass=chunk.decals.length&&!chunk.decalsReady;
   this.refining++;if(decalPass)this.decalsInFlight++;
   this.refineChunk(chunk,this.quality,true).catch(error=>this.failChunk(chunk,error,true)).finally(()=>{
    this.refining--;if(decalPass)this.decalsInFlight--;this.pump();this.updateStats()
   })}this.scheduleRetryWake()}
 async readChunkPage(chunk,index,signal,binary){
  const query=new URLSearchParams({x:chunk.x,y:chunk.y,detail:chunk.detail,families:chunk.families.join(','),page:index});
  const page=await mapJson((this.api||'api/')+'world-assets/chunk'+(binary?'.bin':'')+'?'+query,{signal,binary});
  this.stats.pageRequests++;
  if(signal.aborted||this.disposed||chunk.disposed||!chunk.desired||!this.streamingActive)return null;
  const raw=binary?decodePlacementPage(page):page;
  if(v(raw,'success','Success')===false)throw new Error(v(raw,'error','Error')||`chunk ${chunk.key} is unavailable`);
  const scene=String(v(raw,'sceneFingerprint','SceneFingerprint')||''),
   returnedPage=number(v(raw,'pageIndex','PageIndex'))|0,pageCount=number(v(raw,'pageCount','PageCount'))|0,
   expected=number(v(raw,'expectedCount','ExpectedCount'))|0,contentHash=String(v(raw,'contentHash','ContentHash')||''),
   pageHash=String(v(raw,'pageHash','PageHash')||'').toLowerCase();
  if(scene!==this.chunkManifest.scene||returnedPage!==index||pageCount<=index||expected<0||!contentHash)
   throw new Error(`chunk ${chunk.key} returned inconsistent metadata`);
  const placements=(v(raw,'placements','Placements')||[]).map(item=>this.normalizePlacement(item))
   .filter(item=>item.stableId&&this.definitions.get(item.definitionId)?.visible!==false);
  const verified=await identityHash(placements);
  if(verified!==pageHash)throw new Error(`chunk ${chunk.key} page ${index} failed its content hash`);
  return {pageCount,expected,contentHash,placements};
 }
 async loadChunk(chunk){
  chunk.state='FETCHING';
  // Preserve one active request per chunk. Binary interiors with many pages
  // can borrow two extra page reads in total, including their async hashes.
  const binary=this.chunkManifest?.binary,limit=binary&&this.terrain?.indoor?2:0;
  const controller=new AbortController(),pending=[];
  chunk.fetchController=controller;this.extraPages??=0;
  let index=0;
  const fill=()=>{
   while(!pending.length||this.extraPages<limit){
    while(chunk.receivedPages.has(index))index++;
    if(index>=(chunk.pageCount||1))break;
    if(pending.length)this.extraPages++;
    const ready=this.readChunkPage(chunk,index,controller.signal,binary).then(page=>({page}),error=>({error}));
    pending.push({index,ready});index++;
   }
  };
  const stale=()=>controller.signal.aborted||this.disposed||chunk.disposed||!chunk.desired||!this.streamingActive||this.networkAvailable===false;
  try{
   if(stale()){chunk.state='QUEUED';return}
   fill();
   while(pending.length){
    const {index,ready}=pending[0],{page,error}=await ready;
    pending.shift();if(pending.length)this.extraPages--;
    if(this.disposed||chunk.disposed)return;
    if(stale()||!error&&!page){this.stats.staleResponses++;chunk.state='QUEUED';return}
    if(error)throw error;
    const {pageCount,expected,contentHash,placements}=page;
    if(chunk.pageCount&&chunk.pageCount!==pageCount||chunk.expectedCount>=0&&chunk.expectedCount!==expected||
       chunk.contentHash&&chunk.contentHash!==contentHash)throw new Error(`chunk ${chunk.key} changed while loading`);
    const ids=new Set();
    for(const item of placements){
     if(ids.has(item.stableId)||chunk.receivedIds.has(item.stableId))throw new Error(`chunk ${chunk.key} duplicated ${item.stableId}`);
     ids.add(item.stableId)
    }
    if(chunk.receivedIds.size+ids.size>expected)throw new Error(`chunk ${chunk.key} exceeded its declared size`);
    chunk.pageCount=pageCount;chunk.expectedCount=expected;chunk.contentHash=contentHash;
    for(const id of ids)chunk.receivedIds.add(id);
    if(this.terrain?.indoor){
     chunk.byFamily??=new Map();
     for(const item of placements){
      let rows=chunk.byFamily.get(item.family);
      if(!rows){rows=[];chunk.byFamily.set(item.family,rows)}
      rows.push(item);
     }
    }
    chunk.receivedPages.add(index);chunk.placements.push(...placements);
    this.appendProxyPage(chunk,placements);chunk.baseReady=true;
    this.status(`ASSET CHUNK ${chunk.x}, ${chunk.y} · PAGE ${index+1}/${pageCount}`);
    if(limit)fill();
    await yieldTurn();
    if(this.disposed||chunk.disposed)return;
    if(stale()){chunk.state='QUEUED';return}
    if(!limit)fill()
   }
   if(chunk.receivedIds.size!==chunk.expectedCount)throw new Error(`chunk ${chunk.key} expected ${chunk.expectedCount} objects but received ${chunk.receivedIds.size}`);
   const completeHash=await identityHash(chunk.placements);
   if(this.disposed||chunk.disposed)return;
   if(stale()){chunk.state='QUEUED';return}
   if(completeHash!==chunk.contentHash)throw new Error(`chunk ${chunk.key} failed its complete content hash`);
   chunk.coverageComplete=true;chunk.state='PROXY_READY';
   if(this.needsRefinement(chunk))this.queueRefine(chunk);
   else{chunk.state='COMPLETE';chunk.refinedRank=qualityRank(this.quality);this.verifyChunk(chunk)}
  }finally{
   if(pending.length){this.extraPages-=pending.length-1;controller.abort()}
   if(chunk.fetchController===controller)chunk.fetchController=null
  }
 }
 appendProxyPage(chunk,placements){const liquids=placements.filter(item=>this.definitions.get(item.definitionId)?.visualKind==='LIQUID');if(liquids.length){chunk.liquids.push(...liquids);chunk.waterVolumes.push(...liquids.filter(item=>String(this.definitions.get(item.definitionId)?.liquidKind||'WATER').toUpperCase().includes('WATER')).map(item=>liquidVolume(this.THREE,item,this.heightScale)));this.renderLiquids(liquids,chunk)}const accepted=placements.filter(item=>this.definitions.get(item.definitionId)?.visualKind!=='LIQUID');for(const item of accepted)if(submergedByLiquid(this.THREE,item,chunk.waterVolumes,this.heightScale))chunk.submergedIds.add(item.stableId);const blueprints=accepted.filter(item=>item.sourceKind==='BLUEPRINT'),decals=accepted.filter(item=>this.definitions.get(item.definitionId)?.visualKind==='DECAL'),ordinary=accepted.filter(item=>item.sourceKind!=='BLUEPRINT'&&this.definitions.get(item.definitionId)?.visualKind!=='DECAL');chunk.blueprints.push(...blueprints);chunk.decals.push(...decals);chunk.ordinary.push(...ordinary);chunk.visiblePlacements.push(...blueprints,...decals,...ordinary);
  // The creation summary only depends on a small slice of these placements.
  // Keep the original membership checks so refinement/rollback is reflected.
  chunk.creationOwners??=new Map();
  for(const p of accepted)if(p.family==='creations'&&String(p.sourceKind||'').startsWith('CREATION_')){
   const owner=physicalCreationOwnerId(p);
   if(!owner)continue;
   let pieces=chunk.creationOwners.get(owner);
   if(!pieces)chunk.creationOwners.set(owner,pieces=[]);
   pieces.push(p.stableId);
  }
  this.renderBlueprints(blueprints,chunk);this.renderDecalProxies(decals,chunk);this.renderProxies(ordinary,this.quality,chunk.detail,chunk);this.applyFamilyVisibility(chunk)}
 failChunk(chunk,error,refinement=false){if(chunk.disposed)return;chunk.lastError=error?.message||String(error);chunk.retryAt=Date.now()+this.retryDelay;chunk.state='SAFE_FALLBACK';console.warn(`World asset ${refinement?'refinement':'chunk'} ${chunk.key} retained safe content:`,error);if(!refinement&&!chunk.coverageComplete&&chunk.desired)this.queueFetch(chunk);this.scheduleRetryWake();this.verifyChunk(chunk)}
  async refineChunk(chunk,quality,splitDecalPass=false){
   if(chunk.disposed)return;
   chunk.state='REFINING';
   const revision=this.qualityRevision||0,rank=qualityRank(quality);
   const firstDecals=splitDecalPass&&chunk.decals.length&&!chunk.decalsReady;
   let head;
   try{
    if(firstDecals&&this.terrain?.indoor&&chunk.detail==='close')head=this.primeInterior(chunk,quality);
    if(!await this.refineDecals(chunk))return this.pauseRefinement(chunk);
    chunk.decalsReady=true;
    const models=quality!=='LOW'||this.terrain?.indoor&&chunk.detail==='close';
    if(revision!==(this.qualityRevision||0)||
       firstDecals&&!head&&!chunk.refinementFailures.size&&models&&chunk.ordinary.length)
     return this.pauseRefinement(chunk);
    if(models&&chunk.detail==='close'&&!await this.refineTexturedBlocks(chunk))return this.pauseRefinement(chunk);
    if(revision!==(this.qualityRevision||0))return this.pauseRefinement(chunk);
    if(models&&(chunk.detail==='close'||chunk.detail==='region')){
     const early=head;head=null;
     if(!await this.refineModels(chunk,quality,early))return this.pauseRefinement(chunk);
    }
    if(chunk.disposed)return;
    if(revision!==(this.qualityRevision||0))return this.pauseRefinement(chunk);
    if(chunk.refinementFailures.size){
     chunk.state='SAFE_FALLBACK';chunk.retryAt=Date.now()+this.retryDelay;
     this.scheduleRetryWake();this.verifyChunk(chunk);return;
    }
    chunk.refinedRank=Math.max(chunk.refinedRank,rank);chunk.state='COMPLETE';this.verifyChunk(chunk);
    // Amortize sphere collection across arriving pages. A click before this
    // point still uses the exact current set and builds bounds on demand.
    chunk.meshes?.prepareRayBounds?.(this.THREE,chunk.group,this.renderBatcher?.transformRevision);
    this.status(`${this.presentCount().toLocaleString()} OBJECTS PRESENT · ${this.exactCount().toLocaleString()} EXACT DETAIL`);
   }catch(error){chunk.state='SAFE_FALLBACK';throw error}
   finally{if(head)await this.drainReads(head.pending)}
  }
  pauseRefinement(chunk){if(chunk.disposed)return;chunk.state='PROXY_READY';if(chunk.desired&&this.needsRefinement(chunk)){this.queueRefine(chunk);this.sortQueues()}}
  shouldPauseRefinement(chunk){return this.networkAvailable===false||chunk.disposed||!chunk.desired||(!this.visibleKeys.has(chunk.key)&&this.refineQueue.some(value=>!value.disposed&&this.visibleKeys.has(value.key)))}
  recordRefinementFailure(chunk,id,error){if(this.disposed||chunk.disposed)return;const message=error?.message||String(error);chunk.refinementFailures.set(id,message);chunk.lastError=message;console.warn(`World asset ${id} retained its safe proxy and will retry:`,error)}
  clearRefinementFailure(chunk,id){chunk.refinementFailures.delete(id);if(!chunk.refinementFailures.size)chunk.lastError=''}
  async refineTexturedBlocks(chunk){
   const definitions=new Map(),revision=this.qualityRevision||0;
   for(const item of chunk.ordinary){
    const def=this.definitions.get(item.definitionId),parametric=def?.kind==='SHAPE_BLOCK'||def?.kind==='SHAPE_WEDGE';
    if(!parametric||!def.diffuse||chunk.refinedDefinitions.has(def.id))continue;
    if(!definitions.has(def.id))definitions.set(def.id,{def,items:[]});
    definitions.get(def.id).items.push(item)
   }
   for(const group of definitions.values()){
    if(this.shouldPauseRefinement(chunk)||revision!==(this.qualityRevision||0))return false;
    const staged=[],lease=this.terrain?.indoor?this.appearanceLease():chunk;
    try{
     const subgroups=new Map(),wedge=group.def.kind==='SHAPE_WEDGE',visual=group.def.submeshes?.find(v=>!v.hidden)||group.def;
     // A parametric shape has unit geometry. Preserve the original depth
     // sorting of blended shapes. Opaque and cutout shapes carry their
     // physical extent and continuous grid UVs in the instance attributes.
     const sorted=materialFamily(visual)==='BLENDED';
     const frame=wedge&&group.def.wedgeBorderDiffuse?await wedgeMaps(this,group.def,visual,lease):null;
     if(chunk.disposed||this.disposed||revision!==(this.qualityRevision||0))return false;
     // One tilted or mirrored member must not open the cut faces of every
     // vertical box of the same paint. Test the exact uploaded Float32 values.
     const partition=this.terrain?.indoor&&!wedge&&group.items.length>1&&
      String(visual.renderMode||'OPAQUE').toUpperCase()==='OPAQUE';
     const matrices=partition?new Float32Array(group.items.length*16):null;
     const dummy=new this.THREE.Object3D(),transform=item=>{
      const width=item.visualWidth>0?item.visualWidth:group.def.width,
       depth=item.visualDepth>0?item.visualDepth:group.def.depth,height=item.visualHeight>0?item.visualHeight:group.def.height;
      scenePosition(this.THREE,item.position,this.heightScale,dummy.position);
      sceneQuaternion(this.THREE,item.rotation,dummy.quaternion);
      dummy.scale.set(width*signedScale(item.scale.x),height*signedScale(item.scale.z),depth*signedScale(item.scale.y));
      dummy.updateMatrix();return dummy.matrix;
     };
     for(let row=0;row<group.items.length;row++){
      const item=group.items[row],offset=row*16;
      if(matrices)transform(item).toArray(matrices,offset);
      const paint=this.paintColor(item,null,group.def,new this.THREE.Color());
      const color=paint.scraplabPaintResolved?'#'+paint.getHexString():'NATIVE';
      const bounds=sorted?[item.visualWidth||group.def.width,item.visualDepth||group.def.depth,item.visualHeight||group.def.height].join('|'):'';
      const key=item.family+'|'+bounds+'|'+paint.scraplabPaintMode+'|'+color+
       (matrices&&!canSectionBlock(matrices,offset)?'|mesh':'');
      let subgroup=subgroups.get(key);
      if(!subgroup)subgroups.set(key,subgroup={family:item.family,paint,items:[],offsets:matrices?[]:null});
      subgroup.items.push(item);subgroup.offsets?.push(offset)
     }
     for(const subgroup of subgroups.values()){
      const material=installBlockUvShader(await this.materialFor(group.def,visual,subgroup.paint,lease)),baseGeometry=wedge?createWedgeGeometry(this.THREE):new this.THREE.BoxGeometry(1,1,1);
      if(frame){
       frameWedge(this.THREE,baseGeometry,{x:1,y:1,z:1},frame.width);
       if(baseGeometry.attributes.scraplabFrame)installWedgeFrame(material,frame,subgroup.paint);
      }
      const geometry=installBlockUvAttributes(this.THREE,baseGeometry,subgroup.items,group.def.width,group.def.depth,group.def.height,group.def.blockTiling),mesh=new this.THREE.InstancedMesh(geometry,material,subgroup.items.length);
      material.userData.scraplabPainted=subgroup.paint.scraplabPaintResolved;
      mesh.userData={assetPlacements:subgroup.items,assetExact:true,assetStaticPlacement:true,assetBlockGridUv:true,assetParametricWedge:wedge,assetBlockTiling:group.def.blockTiling,family:subgroup.family};
      for(let i=0;i<subgroup.items.length;i++){
       mesh.setMatrixAt(i,matrices?dummy.matrix.fromArray(matrices,subgroup.offsets[i]):transform(subgroup.items[i]))
      }
      if(this.terrain?.indoor)installBlockSection(this.THREE,mesh,this.terrain.planes);
      mesh.count=subgroup.items.length;mesh.instanceMatrix.needsUpdate=true;mesh.computeBoundingSphere?.();staged.push(mesh)
     }
     await this.renderBatcher?.warmup(staged);
     if(!await this.prepareTextures(staged,chunk,revision)){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);return false}
     if(this.disposed||chunk.disposed||revision!==(this.qualityRevision||0)){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);return false}
     if(lease!==chunk){lease.meshes=staged;this.replaceAppearance(chunk,group.def.id,lease)}
     for(const mesh of staged)this.attachExact(chunk,mesh);
     await this.transitionDefinition(chunk,group.def.id,group.items);chunk.refinedDefinitions.add(group.def.id);this.clearRefinementFailure(chunk,group.def.id)
    }catch(error){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);this.recordRefinementFailure(chunk,group.def.id,error)}
    finally{if(lease!==chunk)this.finishAppearance(chunk,group.def.id,lease)}
    await this.yieldRefinement()
   }
   return true
  }
  // Small and full interior appearances share the placement page. Publish
  // a material/LOD replacement in one turn, then drop only its old lease.
  // The parent chunk still owns liquid, decal and proxy resources.
  appearanceLease(){
   return {compactInterior:this.quality==='LOW',modelKeys:new Set(),materialKeys:new Set(),textureKeys:new Set()};
  }
  replaceAppearance(chunk,id,lease){
   const current=chunk.appearances??=new Map();
   const old=current.get(id);
   if(old){
    for(const mesh of old.meshes){
     chunk.group.remove(mesh);chunk.meshes.delete(mesh);chunk.exactMeshes.delete(mesh);
     this.disposeOwnedMesh(mesh,chunk.group);
    }
    this.releaseResources(old,{immediate:true});
   }
   current.set(id,lease);
  }
  finishAppearance(chunk,id,lease){
   if(lease!==chunk&&chunk.appearances?.get(id)!==lease)
    this.releaseResources(lease,{immediate:true});
  }
  primeInterior(chunk,quality){
   if(!this.view?.center||!this.decodePool||this.decodePool.disabled||
      !chunk.ordinary.length||!this.visibleKeys.has(chunk.key))return;
   const {x,y}=this.view.center,span=this.chunkManifest.size;
   if(x<chunk.x||y<chunk.y||x>=chunk.x+span||y>=chunk.y+span)return;
   const limit=this.decodePool.limit*2,revision=this.qualityRevision||0;
   this.readAhead??=0;
   if(this.readAhead>=limit)return;
   const stopped=()=>this.disposed||revision!==(this.qualityRevision||0)||this.shouldPauseRefinement(chunk);
   const plan=this.modelPlan(chunk,quality),pending=[];
   // The verified centre page can be preparing decals while neighbours
   // occupy all spare model reads. Use the same budget and pass the same
   // promises to the normal publication loop. No speculative second load.
   for(let i=0;i<Math.min(plan.length,limit-1)&&this.readAhead<limit;i++){
    const entry=plan[i];
    if(!(entry.priority>.5)||entry.items.length>512)break;
    pending.push(this.prepareRead(entry,stopped));
   }
   if(pending.length)return {plan,pending};
  }
  modelPlan(chunk,quality){
   const priorityOnly=chunk.detail==='region',groups=new Map();
   for(const item of chunk.ordinary){
    const def=this.definitions.get(item.definitionId),parametric=(def?.kind==='SHAPE_BLOCK'||def?.kind==='SHAPE_WEDGE')&&def?.diffuse;
    if(!def?.mesh||!def.model||chunk.refinedDefinitions.has(def.id)||parametric||
       priorityOnly&&!(nativeTreeDefinition(def)||cutoutCropDefinition(def)))continue;
    if(!groups.has(def.id))groups.set(def.id,{id:def.id,
     def:quality==='HIGH'&&def.highDetailId?this.definitions.get(def.highDetailId)||def:def,items:[]});
    groups.get(def.id).items.push(item);
   }
   const plan=[...groups.values()];
   for(const value of plan){
    const d=value.def;
    value.score=(nativeTreeDefinition(d)?100:cutoutCropDefinition(d)?90:0)+
     (d.family==='structures'?30:d.family==='roads'?20:0)+
     Math.log2(value.items.length+1)*4+Math.log2(Math.max(.01,d.width*d.depth*d.height)+1);
   }
   plan.sort((a,b)=>b.score-a.score||a.id.localeCompare(b.id));
   prioritizeInterior(this.terrain,this.view,plan);
   return plan;
  }
  async refineModels(chunk,quality,early=null){
   const revision=this.qualityRevision||0,plan=early?.plan??this.modelPlan(chunk,quality),pending=early?.pending??[];
   let paused=false;
   const stopped=()=>paused||=revision!==(this.qualityRevision||0)||this.shouldPauseRefinement(chunk);
   // Several chunks already run in parallel. Spare reads matter most on a lone
   // large floor. Limit additional owners across all lanes, even on a turn.
   const limit=this.terrain?.indoor&&this.decodePool&&!this.decodePool.disabled?this.decodePool.limit*2:0;
   let next=pending.length;
   try{
    for(let index=0;index<plan.length;index++){
     const candidate=plan[index];
     if(stopped())return false;
     const request=pending.shift();
     if(request)this.readAhead--;
     const publishing=this.refineDefinition(candidate,chunk,request);
     if(limit){
      this.readAhead??=0;
      next=Math.max(next,index+1);
      while(next<plan.length&&pending.length<limit-1&&this.readAhead<limit){
       pending.push(this.prepareRead(plan[next++],stopped));
      }
     }
     const success=await publishing;
     if(!success&&!chunk.refinementFailures?.has(candidate.id))return false;
     if(success&&revision===(this.qualityRevision||0)){
      chunk.refinedDefinitions.add(candidate.id);this.clearRefinementFailure(chunk,candidate.id)
     }
     await this.yieldRefinement()
    }
    return !paused&&revision===(this.qualityRevision||0)
   }finally{
    if(pending.length)await this.drainReads(pending);
   }
  }
  prepareRead(entry,stopped){
   const lease=this.appearanceLease();
   // Observe errors immediately. Only this definition's turn can turn them
   // into a visible fallback, retry or stale cancellation.
   const ready=this.resolveAppearance(entry,lease,stopped).then(async value=>{
    if(value?.bindings?.length&&entry.priority>.5&&this.renderBatcher?.warmContext&&!stopped()){
     // Match the exact instance layout without building a new draw object
     // or allocating its matrices. Recheck the live key at publication.
     const draws=value.bindings.map(b=>({geometry:b.geometry,material:b.material,
      isInstancedMesh:true,instanceColor:null,morphTexture:null}));
     await this.renderBatcher.warmup(draws);
    }
    return {value};
   }).catch(error=>({error}));
   this.readAhead++;
   return {lease,ready};
  }
  async drainReads(pending){
   // A worker may still be acquiring a texture. Drain before returning its
   // resource keys so late results cannot retain an abandoned appearance.
   await Promise.all(pending.map(async({lease,ready})=>{
    await ready;this.releaseResources(lease,{immediate:true});this.readAhead--;
   }));
  }
  yieldRefinement(){
   // Share a work slice across all refinement lanes. Cached definitions must
   // not each consume an animation frame, but large runs still yield to input
   // and painting instead of forming an unbounded chain of microtasks.
   if(this.refinementYield)return this.refinementYield;
   const time=performance.now(),budget=time<this.refinementMotionUntil?1.15:4;
   if(this.refinementSliceStart!=null&&time-this.refinementSliceStart<budget)return;
   this.refinementYield=yieldTurn().then(()=>{this.refinementSliceStart=performance.now();this.refinementYield=null});
   return this.refinementYield;
  }
  prepareEffectTextures(textures,current){
   // Mesh effects and emitters can introduce two 16 MiB sheets on a
   // single draw. Share the regular visible upload budget and cancellation
   // path. Generated per-frame data stays on the usual immediate path.
   const renderer=this.renderBatcher?.warmContext?.renderer;
   if(!renderer||!this.textureReadiness)return true;
   return this.textureReadiness.prepare(renderer,textures,{current,priority:()=>0});
  }
  prepareTextures(meshes,chunk,revision){
   const renderer=this.renderBatcher?.warmContext?.renderer;
   if(!renderer||!this.textureReadiness)return true;
   const current=()=>!this.disposed&&!chunk.disposed&&chunk.desired&&this.streamingActive&&revision===(this.qualityRevision||0);
   const hint=targets=>{
    if(!this.textureReadiness.prefetchLimit||!current()||this.quality!=='HIGH')return;
    const nearby=targets.filter(mesh=>this.visibleFamilies.has(mesh.userData?.family));
    if(!nearby.length)return;
    const textures=materialTextures(renderer,nearby),ids=chunk.hintedSources??=new Set();
    for(const t of textures)ids.add(t.source.id);
    this.textureReadiness.prefetch(renderer,textures,{current,priority:()=>chunk.priority});
   };
   if(!this.visibleKeys?.has(chunk.key)){hint(meshes);return true}
   const select=stagedMeshVisibility(this.THREE,meshes,chunk.group,()=>this.renderBatcher?.warmContext?.camera,mesh=>this.applyMeshVisibility(mesh)),eligible=select(),stats=this.textureReadiness.stats;
   stats.stagedMeshes+=meshes.length;stats.eligibleMeshes+=eligible?.length||0;
   stats.frustumRejectedMeshes+=select.reasons.frustum;stats.visibilityRejectedMeshes+=select.reasons.ancestor+select.reasons.layer+select.reasons.object+select.reasons.material;
   if(!eligible?.length){hint(meshes);return true}
   const owners=new Map(),textures=materialTextures(renderer,eligible,owners);
  let visible=new Set(eligible),initial=true;
   if(eligible.length<meshes.length)hint(meshes.filter(mesh=>!visible.has(mesh)));
  return this.textureReadiness.prepare(renderer,textures,{current,required:()=>{if(initial){initial=false;return visible.size>0}visible=new Set(this.visibleKeys.has(chunk.key)?select()||[]:[]);return visible.size>0},textureRequired:texture=>{for(const mesh of owners.get(texture))if(visible.has(mesh))return true;return false},priority:()=>chunk.priority||0});
  }
 async resolveAppearance({def,items},lease,stopped){
   const source=await this.acquireModel(def,lease),physical=[],bounds=new this.THREE.Box3();let effectParts=0;
   if(stopped())return null;
   for(const part of source.parts){const visual=part.resolvedVisual||this.visualFor(def,part);if(visual?.hidden||String(visual?.visualRole||'SURFACE').toUpperCase()==='EFFECT_ONLY'){effectParts++;continue}physical.push({part,visual});if(part.bounds?.box)bounds.union(part.bounds.box)}
   if(!physical.length||bounds.isEmpty())throw new Error('The selected installed LOD contains no physical visible mesh parts');
   const size=new this.THREE.Vector3();bounds.getSize(size);
   const unit=modelUnit(def,size),posedSources=new Map();
   if(def.poseModel)for(const item of items)if(item.sourceKind==='CREATION_JOINT'&&!posedSources.has(item.jointLength))posedSources.set(item.jointLength,await this.acquireJointPose(def,source,item.jointLength,lease));
   const bindings=[];
   for(const{part,visual}of physical){
    if(stopped())return null;
    const tintGroups=new Map();
    for(const item of items){const tint=this.paintColor(item,visual,def,new this.THREE.Color()),key=`${item.family}|#${tint.getHexString()}|${item.sourceKind==='CREATION_JOINT'?item.jointLength:''}`;if(!tintGroups.has(key))tintGroups.set(key,{family:item.family,tint,items:[]});tintGroups.get(key).items.push(item)}
    for(const tintGroup of tintGroups.values()){
     const posed=posedSources.get(tintGroup.items[0].jointLength),geometry=posed?posed.parts[source.parts.indexOf(part)].view:part.view,material=await this.acquireMaterial(def,visual,tintGroup.tint,lease);
     bindings.push({geometry,material,tintGroup,part});
    }
   }
   return {bindings,unit,bounds,effectParts,multiple:physical.length>1};
 }
 async refineDefinition(candidate,chunk,request){
  const{id,items,def}=candidate,staged=[],revision=this.qualityRevision||0;
  const lease=request?.lease||(this.terrain?.indoor?this.appearanceLease():chunk);
  const stopped=()=>this.disposed||chunk.disposed||revision!==(this.qualityRevision||0)||!!request&&this.shouldPauseRefinement(chunk);
  try{
   const result=request?await request.ready:{value:await this.resolveAppearance(candidate,lease,stopped)};
   if(stopped())return false;
   if(result.error)throw result.error;
   if(!result.value)return false;
   const {bindings,unit,bounds,effectParts,multiple}=result.value;
   const placementMatrices=multiple?new Map():null,dummy=new this.THREE.Object3D();
   for(const {geometry,material,tintGroup,part} of bindings){
     const mesh=new this.THREE.InstancedMesh(geometry,material,tintGroup.items.length);
     mesh.userData={assetPlacements:tintGroup.items,assetExact:true,assetStaticPlacement:true,assetDefinitionId:id,assetSharedGeometry:true,assetSharedMaterial:true,assetProjectedUv:!!part.projectedUv,assetEffectPartsSkipped:effectParts,assetModelUnit:unit,family:tintGroup.family};
     for(let i=0;i<tintGroup.items.length;i++){
      const item=tintGroup.items[i];let matrix=placementMatrices?.get(item);
      if(!matrix){
       const q=modelQuaternion(this.THREE,item.rotation,def);
       dummy.position.copy(scenePosition(this.THREE,item.position,this.heightScale)).add(exactModelPlacementOffset(this.THREE,item,def,bounds,unit,q));
       dummy.quaternion.copy(q);dummy.scale.copy(exactModelScale(this.THREE,item,def,unit));dummy.updateMatrix();
       // All parts share this placement transform. Store the same Float32
       // values setMatrixAt would upload, scoped to this refinement only.
       if(!placementMatrices){mesh.setMatrixAt(i,dummy.matrix);continue}
       matrix=dummy.matrix.toArray(new Float32Array(16));placementMatrices.set(item,matrix);
      }
      mesh.instanceMatrix.array.set(matrix,i*16);
     }
     mesh.count=tintGroup.items.length;mesh.instanceMatrix.needsUpdate=true;staged.push(mesh);
   }
   await this.renderBatcher?.warmup(staged);
   if(!await this.prepareTextures(staged,chunk,revision)){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);return false}
   if(chunk.disposed||revision!==(this.qualityRevision||0)){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);return false}
   if(lease!==chunk){lease.meshes=staged;this.replaceAppearance(chunk,id,lease)}
   else for(const mesh of [...chunk.exactMeshes])if(mesh.userData.assetDefinitionId===id){chunk.group.remove(mesh);chunk.meshes.delete(mesh);chunk.exactMeshes.delete(mesh);this.disposeOwnedMesh(mesh,chunk.group)}
   for(const mesh of staged)this.attachExact(chunk,mesh);
   await this.transitionDefinition(chunk,id,items);return true;
  }catch(error){for(const mesh of staged)this.disposeOwnedMesh(mesh,mesh.parent,true);this.recordRefinementFailure(chunk,id,error);return false}
  finally{if(lease!==chunk)this.finishAppearance(chunk,id,lease)}
 }
  async refineDecals(chunk){
   const groups=new Map(),defs=new Map(),staged=[];
   for(const item of chunk.decals){
    const def=this.definitions.get(item.definitionId);
    if(!def?.diffuse||def.atlasRegion.length!==4||def.atlasColumns<=0||def.atlasRows<=0||chunk.refinedDefinitions.has(def.id))continue;
    const layer=number(item.decalLayer)|0,key=`${layer}|${def.diffuse}`;
    if(!groups.has(key))groups.set(key,{route:def.diffuse,layer,items:[]});
    groups.get(key).items.push(item);
    if(!defs.has(def.id))defs.set(def.id,[]);defs.get(def.id).push(item);
   }
   if(!groups.size)return true;
   let paused=false;
   const interrupt=()=>{paused=true;return false};
   try{
    const batches=[...groups.values()].sort((a,b)=>a.layer-b.layer||a.route.localeCompare(b.route));
    const textures=await Promise.all(batches.map(group=>this.acquireTexture(group.route,true,'clamp',chunk)));
    if(this.shouldPauseRefinement(chunk))return false;
    // Streaming a new decal batch must share the same incremental receiver
    // cache as refreshes, rather than rebuilding every visible instance here.
    const receiverIndex=this.decalProjection.receivers.update(this);
    for(let index=0;index<batches.length;index++){
     const group=batches[index];
     if(this.shouldPauseRefinement(chunk))return interrupt();
     const texture=textures[index],query=receiverIndex.query(group.items,this.heightScale);
     const signature=query.projectionSignature??query.signature;
     const saved=this.pausedDecals?.take(chunk,group.items,texture,signature);
     if(saved){
      // Recreate only the shell in the current material/layer sequence.
      // Mesh IDs are the final tie-breaker for equal depth and order.
      const mesh=new this.THREE.Mesh(saved.geometry,saved.material);
      mesh.userData=saved.userData;mesh.renderOrder=saved.renderOrder;
      accelerateProjectedPicks(this.THREE,mesh);
      staged.push(mesh);
      await this.yieldRefinement();
      continue;
     }
     const cancelled=()=>this.shouldPauseRefinement(chunk),result=await (this.decalProjection?.project?this.decalProjection.project(group.items,this.definitions,query.receivers,this.heightScale,cancelled):projectDecalGeometry(this.THREE,group.items,this.definitions,query.receivers,this.heightScale,cancelled));
     if(!result)return interrupt();
     result.masks=coalesceProjectedDecalGroups(result.geometry,result.masks);
     retainDecalReceivers(this,chunk,result.masks);
     const geometry=result.geometry,material=projectedDecalMaterials(this.THREE,texture,result.masks,geometry);
     const mesh=new this.THREE.Mesh(geometry,material);
     accelerateProjectedPicks(this.THREE,mesh);
     mesh.renderOrder=decalRenderOrder(group.layer);
     mesh.userData={assetFacePlacements:geometry.userData.assetFacePlacements,assetExact:true,
      assetDecal:true,assetDecalLayer:group.layer,decalItems:group.items,decalTexture:texture,decalProjectionVersion:0,decalReceiverSignature:signature,decalWantedSignature:signature,family:'roads'};
     staged.push(mesh);await this.yieldRefinement();
    }
    await warmProjectedDecals(this,staged);
    await nextFrame();if(this.shouldPauseRefinement(chunk))return interrupt();
    // A definition can span layers: publish all of them before dropping its
    // fallback, so a failed/pending atlas cannot silently remove other pieces.
    for(const mesh of staged)this.attachExact(chunk,mesh,true);
    staged.length=0;
    for(const[id,items]of defs){this.markExact(chunk,items);this.removeProxyDefinition(chunk,id);
     chunk.refinedDefinitions.add(id);this.clearRefinementFailure(chunk,id)}
    return true;
   }catch(error){for(const id of defs.keys())this.recordRefinementFailure(chunk,id,error);return true}
   finally{
    if(!paused)this.pausedDecals?.clear(chunk);
    for(const mesh of staged){
     if(paused&&(this.pausedDecals??=new PausedDecalStages(this)).hold(chunk,mesh))continue;
     this.disposeOwnedMesh(mesh,mesh.parent,true);
    }
   }
  }

 renderProxies(placements,quality,detail,chunk){
  if(!placements.length)return;
  const T=this.THREE,draws=[],groups=new Map();
  for(const item of placements){
   const family=item.family,blueprint=item.sourceKind.startsWith('BLUEPRINT_'),physical=item.sourceKind.startsWith('CREATION_');
   const base=`#${(FAMILY_COLORS[family]||0xe0a45a).toString(16).padStart(6,'0')}`;
   const tint=physical?(cssColor(item.color)||base):blueprint?visiblePaint(item.color,'#b17a45'):base,key=`${item.definitionId}|${family}|${tint}`;
   let group=groups.get(key);
   if(!group){group={definitionId:item.definitionId,def:this.definitions.get(item.definitionId)||{},family,tint,items:[]};groups.set(key,group)}
   group.items.push(item);
  }
  // Each page owns its scratch. Compose directly to avoid Object3D's Euler
  // callbacks and per-placement arrays while the camera crosses chunk edges.
  const position=new T.Vector3(),scale=new T.Vector3(),center=new T.Vector3(),matrix=new T.Matrix4(),q=new T.Quaternion();
  const groundRotation=new T.Quaternion().setFromEuler(new T.Euler(-Math.PI/2,0,0));
  const authoredRotation=new T.Quaternion().setFromAxisAngle(new T.Vector3(1,0,0),-Math.PI/2);
  for(const group of groups.values()){
   const {def,items,family}=group,surface=family==='ground'||family==='roads',externalBasis=!surface&&externalModelBasisDefinition(def);
   const geometry=sharedProxyShape(this,family,quality);
   // The two fixed surface tints fade with the whole asset layer. Keep
   // their separate front and back shaders alive when a page is replaced.
   // Custom-painted surfaces keep individual ownership.
   const shared=surface&&group.tint==='#'+(FAMILY_COLORS[family]||0xe0a45a).toString(16).padStart(6,'0');
   const surfaces=shared?(this.proxySurfaces??=new Map()):null;
   let material=surfaces?.get(family);
   // Only consecutive fixed shapes with identical state. This does not
   // merge IDs across an intervening draw, a tint or a family change.
   const previous=draws[draws.length-1];
   if(!surface&&previous?.geometry===geometry&&previous.userData.family===family&&
      previous.material.scraplabProxyTint===group.tint){
    material=previous.material;
    material.scraplabProxyOwners++;
   }
   if(!material){
    material=new T.MeshBasicMaterial({color:group.tint,transparent:surface,opacity:surface?.48:.82,depthWrite:true,fog:false,side:surface?T.DoubleSide:T.FrontSide});
    if(surface)proxyPasses(T,material);
    else {material.scraplabProxyTint=group.tint;material.scraplabProxyOwners=1}
    if(shared)surfaces.set(family,material);
   }
   const mesh=new T.InstancedMesh(geometry,material,items.length);
   mesh.userData={assetPlacements:items,assetProxy:true,assetSharedGeometry:true,assetSharedMaterial:shared,assetFixedProxy:true,family};
   for(let i=0;i<items.length;i++){
    const item=items[i],physical=item.sourceKind.startsWith('CREATION_'),s=item.scale;
    const width=safeDimension((item.visualWidth>0?item.visualWidth:def.width)*(physical?1:safeScale(s.x)));
    const depth=safeDimension((item.visualDepth>0?item.visualDepth:def.depth)*(physical?1:safeScale(externalBasis?s.z:s.y)));
    const height=safeDimension((item.visualHeight>0?item.visualHeight:def.height)*(physical?1:safeScale(externalBasis?s.y:s.z)));
    scenePosition(T,item.position,this.heightScale,position);
    if(item.sourceKind==='CREATION_JOINT')position.add(scenePosition(T,item.visualOffset,this.heightScale,center));
    sceneQuaternion(T,item.rotation,q);
    if(surface){
     position.y+=.04;q.multiply(groundRotation);scale.set(width,depth,1);
    }else{
     if(!physical&&externalBasis)q.multiply(authoredRotation);
     if(!physical&&!item.sourceKind.startsWith('BLUEPRINT_')){
      center.set(number(def.centerX)*signedScale(s.x),number(def.centerY)*signedScale(externalBasis?s.y:s.z),number(def.centerZ)*signedScale(externalBasis?s.z:s.y));
      position.add(center.applyQuaternion(q));
     }
     scale.set(width,height,depth);
    }
    matrix.compose(position,q,scale);mesh.instanceMatrix.array.set(matrix.elements,i*16);
   }
   mesh.instanceMatrix.needsUpdate=true;mesh.computeBoundingSphere?.();this.attachProxy(chunk,group.definitionId,mesh,items);draws.push(mesh);
  }
  prepareProxyDraws(this,chunk,draws);
 }
 renderBlueprints(items,chunk){if(!items.length)return;const groups=new Map();for(const item of items){const tint=visiblePaint(item.color,'#d9b25c');if(!groups.has(tint))groups.set(tint,[]);groups.get(tint).push(item)}for(const[tint,group]of groups){const geometry=new this.THREE.BoxGeometry(1,1,1),material=new this.THREE.MeshBasicMaterial({color:tint,wireframe:true,transparent:true,opacity:.68,depthTest:true,depthWrite:false}),mesh=new this.THREE.InstancedMesh(geometry,material,group.length),dummy=new this.THREE.Object3D();mesh.userData={assetPlacements:group,assetBlueprintOutline:true,assetProxy:true,family:'structures'};for(let i=0;i<group.length;i++){const item=group[i],q=sceneQuaternion(this.THREE,item.rotation),offset=new this.THREE.Vector3(item.visualOffset.x,item.visualOffset.z,-item.visualOffset.y).applyQuaternion(q);dummy.position.copy(scenePosition(this.THREE,item.position,this.heightScale)).add(offset);dummy.quaternion.copy(q);dummy.scale.set(item.visualWidth*safeScale(item.scale.x),item.visualHeight*safeScale(item.scale.z),item.visualDepth*safeScale(item.scale.y));dummy.updateMatrix();mesh.setMatrixAt(i,dummy.matrix)}mesh.count=group.length;mesh.instanceMatrix.needsUpdate=true;mesh.computeBoundingSphere?.();this.renderBatcher?.invalidate(mesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(mesh);chunk.meshes.add(mesh);chunk.proxyMeshes.add(mesh);for(const item of group)chunk.proxyIds.add(item.stableId)}}
 renderDecalProxies(items,chunk){
  const groups=new Map();for(const item of items){if(!groups.has(item.definitionId))groups.set(item.definitionId,[]);groups.get(item.definitionId).push(item)}
  for(const [id,group] of groups){
   // A decal's scale is already its size in metres. Road-family fallback
   // dimensions belong to physical road objects, never to this footprint.
   const geometry=createDecalGeometry(this.THREE,group,this.definitions,this.heightScale);
   // Loading is an overlay: the authored anchor can sit below the terrain.
   // Independent UVs keep the border rectangular for every atlas region.
   const footprintUv=[];for(let i=0;i<group.length;i++)footprintUv.push(0,0,1,0,1,1,0,1);
   geometry.setAttribute('footprintUv',new this.THREE.Float32BufferAttribute(footprintUv,2));
   // Use the same shader for each outline while retaining sorted, two-sided passes.
   const material = this.proxyOutline ??= createProxyOutline(this.THREE);
   const mesh=new this.THREE.Mesh(geometry,material);mesh.userData={assetPlacements:group,assetFacePlacements:geometry.userData.assetFacePlacements,assetProxy:true,assetDecalProxy:true,assetSharedMaterial:true,family:'roads'};
   mesh.renderOrder=5;
   (this.loadingOutlines??=new Set()).add(mesh);
   this.attachProxy(chunk,id,mesh,group);
  }
 }
 async refineLava(mesh,chunk,def){
  const visual=def.submeshes?.find(s=>s.flow?.Kind==='POOL');
  if(!visual)return;
  try{
   const material=await this.acquireMaterial(def,visual,new this.THREE.Color(0xffffff),chunk);
   if(this.disposed||chunk.disposed||!mesh.parent||!chunk.meshes.has(mesh))return;
   const old=mesh.material;
   material.userData.scraplabLiquidSurface=true;
   mesh.material=material;mesh.userData.assetSharedMaterial=true;
   this.applyMeshFade(mesh);this.renderBatcher?.invalidate(mesh,chunk.group,true);
   disposeMaterial(old);
  }catch(error){
   if(!this.disposed&&!chunk.disposed)console.warn('Lava flow unavailable, keeping installed surface color',error);
  }
 }
 renderLiquids(items,chunk){
  const groups=new Map();
  for(const item of items){const def=this.definitions.get(item.definitionId)||{},appearance=liquidAppearance(def),key=`${item.definitionId}|${appearance.color}|${appearance.opacity}`;if(!groups.has(key))groups.set(key,{def,appearance,items:[]});groups.get(key).items.push(item)}
  for(const value of groups.values()){
   const group=value.items.sort((a,b)=>a.stableId.localeCompare(b.stableId)),appearance=value.appearance,geometry=new this.THREE.PlaneGeometry(1,1),depthMaterial=liquidDepthMaterial(this.THREE,this.terrain,appearance),depthMesh=new this.THREE.InstancedMesh(geometry,depthMaterial,group.length),dummy=new this.THREE.Object3D(),isWater=appearance.kind.includes('WATER'),baked=this.terrain?.basemapReady&&(this.terrain?.basemap?.bakedLiquidKinds||[]).includes(appearance.kind),rasterOwned=!!this.terrain?.basemapReady&&(isWater||baked);
   depthMaterial.colorWrite=false;depthMaterial.depthWrite=false;depthMaterial.depthTest=false;depthMaterial.visible=false;
   depthMesh.userData={assetPlacements:group,assetLiquidDepth:true,assetOcclusionOnly:true,assetLiquidPickable:true,assetLiquidAppearance:appearance,assetLiquidRasterOwned:rasterOwned,assetLiquidBaked:baked,family:'ground'};
   for(let i=0;i<group.length;i++){const item=group[i];dummy.position.copy(scenePosition(this.THREE,item.position,this.heightScale));dummy.position.y+=number(item.visualOffset?.z)+.012;dummy.quaternion.copy(horizontalSurfaceQuaternion(this.THREE,item.rotation));dummy.scale.set(liquidScale(item.scale.x),liquidScale(item.scale.z),1);dummy.updateMatrix();depthMesh.setMatrixAt(i,dummy.matrix)}
   depthMesh.count=group.length;depthMesh.instanceMatrix.needsUpdate=true;depthMesh.computeBoundingSphere?.();depthMesh.renderOrder=1;this.renderBatcher?.invalidate(depthMesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(depthMesh);chunk.meshes.add(depthMesh);chunk.surfaceMeshes.add(depthMesh);for(const item of group)chunk.exactIds.add(item.stableId);
   const bakedMaterial=isWater&&rasterOwned?bakedWaterMaterial(this.THREE,this.terrain,appearance):null;
   if(bakedMaterial){
    const bakedMesh=new this.THREE.InstancedMesh(geometry.clone(),bakedMaterial,group.length);
    bakedMesh.instanceMatrix.copy(depthMesh.instanceMatrix);bakedMesh.instanceMatrix.needsUpdate=true;bakedMesh.computeBoundingSphere?.();
    bakedMesh.userData={assetBakedWater:true,assetOcclusionOnly:true,family:'ground'};
    installPlacementCull(bakedMesh,true);
    bakedMesh.renderOrder=1;this.renderBatcher?.invalidate(bakedMesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(bakedMesh);chunk.meshes.add(bakedMesh);chunk.surfaceMeshes.add(bakedMesh);this.applyMeshVisibility(bakedMesh);
   }
   const lookupPool=!!appearance.colors&&['CHEMICAL','OIL'].includes(appearance.kind);
   const adaptiveWater=(isWater||lookupPool)&&!!this.water,material=adaptiveWater?this.water.createMaterial(appearance):new this.THREE.MeshBasicMaterial({color:appearance.color,transparent:appearance.opacity<1||rasterOwned,opacity:rasterOwned?0:appearance.opacity,depthTest:true,depthWrite:!rasterOwned,depthFunc:this.THREE.LessDepth,side:this.THREE.DoubleSide,toneMapped:false,polygonOffset:isWater,polygonOffsetFactor:-2,polygonOffsetUnits:-2}),mesh=new this.THREE.InstancedMesh(geometry.clone(),material,group.length);
   material.userData.scraplabLiquidSurface=true;
   if(!adaptiveWater&&material.transparent)proxyPasses(this.THREE,material);
   mesh.userData={assetPlacements:group,assetLiquid:true,assetLiquidAppearance:appearance,assetLiquidCloseOwned:rasterOwned,assetLiquidUsesBasemap:rasterOwned,assetLiquidBaseOpacity:adaptiveWater?1:appearance.opacity,assetAdaptiveWater:adaptiveWater,assetPond:lookupPool,assetSharedMaterial:adaptiveWater,assetWaterWantedVisible:false,family:'ground'};
   for(let i=0;i<group.length;i++){const item=group[i];dummy.position.copy(scenePosition(this.THREE,item.position,this.heightScale));dummy.position.y+=number(item.visualOffset?.z)+(isWater?.02:0);dummy.quaternion.copy(horizontalSurfaceQuaternion(this.THREE,item.rotation));dummy.scale.set(liquidScale(item.scale.x),liquidScale(item.scale.z),1);dummy.updateMatrix();mesh.setMatrixAt(i,dummy.matrix)}mesh.count=group.length;mesh.instanceMatrix.needsUpdate=true;mesh.computeBoundingSphere?.();installPlacementCull(mesh,true);mesh.renderOrder=adaptiveWater?20:4;mesh.visible=!rasterOwned;this.renderBatcher?.invalidate(mesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(mesh);chunk.meshes.add(mesh);chunk.surfaceMeshes.add(mesh);if(adaptiveWater){
    this.applyMeshFade(mesh);
    this.water.register(mesh);
   }
   else if(appearance.kind==='LAVA')this.refineLava(mesh,chunk,value.def);
  }
 }
 attachProxy(chunk,definitionId,mesh,items){mesh.updateMatrix();mesh.matrixAutoUpdate=false;this.renderBatcher?.invalidate(mesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(mesh);chunk.meshes.add(mesh);this.rays?.prepare(mesh);chunk.proxyMeshes.add(mesh);if(!chunk.proxyByDefinition.has(definitionId))chunk.proxyByDefinition.set(definitionId,new Set());chunk.proxyByDefinition.get(definitionId).add(mesh);for(const item of items)chunk.proxyIds.add(item.stableId);this.applyMeshFade(mesh);this.applyMeshVisibility(mesh)}
 attachExact(chunk,mesh,surface=false){
  // Installed node transforms can advance the position version before
  // range bounds are computed. Stamp the final shared geometry once.
  if(mesh.userData?.assetStaticPlacement)installPlacementCull(mesh);
  mesh.updateMatrix();mesh.matrixAutoUpdate=false;this.renderBatcher?.invalidate(mesh,chunk.group,true);this.decalProjection?.invalidate?.(true);chunk.group.add(mesh);chunk.meshes.add(mesh);this.rays?.prepare(mesh);chunk.exactMeshes.add(mesh);if(surface)chunk.surfaceMeshes.add(mesh);this.applyMeshFade(mesh);this.applyMeshVisibility(mesh)}
 async transitionDefinition(chunk,definitionId,items){
  if(chunk.disposed)return;
  // Exact meshes and their shader programs are ready before this transaction.
  // Publish their representation and retire the proxy in the same turn; a
  // render-frame wait here serialized thousands of otherwise cached models.
  this.markExact(chunk,items);this.removeProxyDefinition(chunk,definitionId);
 }
 markExact(chunk,items){for(const item of items){chunk.exactIds.add(item.stableId);chunk.proxyIds.delete(item.stableId)}}
 removeProxyDefinition(chunk,definitionId){const meshes=chunk.proxyByDefinition.get(definitionId);if(!meshes)return;for(const mesh of meshes){chunk.group.remove(mesh);chunk.meshes.delete(mesh);chunk.proxyMeshes.delete(mesh);this.disposeOwnedMesh(mesh,chunk.group)}chunk.proxyByDefinition.delete(definitionId)}
 detailedWaterVisible(){
  if(this.terrain?.indoor)return this.visibleFamilies.has('ground');
  return this.terrainVisible&&this.terrainDetailBlend>.002&&(!this.water||this.water.mode!=='BAKED')}
 setTerrainDetailBlend(value){const next=Math.max(0,Math.min(1,number(value)));this.terrainDetailBlend=next;for(const chunk of this.chunks.values())for(const mesh of chunk.surfaceMeshes.blendTargets??chunk.surfaceMeshes){if(mesh.userData?.assetBakedWater){this.applyMeshVisibility(mesh);continue}if(!mesh.userData?.assetLiquidCloseOwned&&!(this.terrain?.indoor&&mesh.userData?.assetAdaptiveWater))continue;const opacity=number(mesh.userData.assetLiquidBaseOpacity,.62)*next*this.visibilityAlpha;mesh.material.opacity=opacity;if(!mesh.material.transparent){mesh.material.transparent=true;mesh.material.needsUpdate=true}mesh.material.depthWrite=opacity>.002;if(mesh.material.uniforms?.uOpacity)mesh.material.uniforms.uOpacity.value=opacity;this.applyMeshVisibility(mesh)}}
 applyMeshVisibility(mesh){
  if(this.terrain?.indoor&&(mesh.userData?.assetLiquidPickable||mesh.userData?.assetLiquid)){
   mesh.visible=this.visibleFamilies.has('ground');
   return;
  }
  if(mesh.userData?.assetBakedWater){mesh.visible=this.terrainVisible&&!this.detailedWaterVisible();return}if(mesh.userData?.assetLiquidCloseOwned){const wanted=mesh.userData.assetAdaptiveWater&&!mesh.userData.assetPond?this.detailedWaterVisible():this.terrainDetailBlend>.002&&this.visibleFamilies.has(mesh.userData?.family);mesh.userData.assetWaterWantedVisible=wanted;mesh.visible=wanted;return}mesh.visible=!!mesh.userData?.assetOcclusionOnly||this.visibleFamilies.has(mesh.userData?.family)}
 applyFamilyVisibility(chunk){
  const meshes=chunk.meshes;
  // Only finalized block/model meshes have an immutable family. Their layer
  // policy is one boolean per family. Liquids and temporary meshes still
  // evaluate their own visibility rules, including the terrain blend.
  if(meshes.staticFamilies){
   for(const [name,family]of meshes.staticFamilies){
    const shown=this.visibleFamilies.has(name);
    if(family.applied===shown)continue;
    let changed=false;
    for(const mesh of family.members)if(mesh.visible!==shown){mesh.visible=shown;changed=true}
    if(changed){meshes.modelRevision++;this.modelVisibilityRevision++}
    family.applied=shown;
   }
   for(const mesh of meshes.other)this.applyMeshVisibility(mesh);
   return;
  }
  for(const mesh of meshes){
   const previous=mesh.visible;this.applyMeshVisibility(mesh);
   if(mesh.userData.assetStaticPlacement&&previous!==mesh.visible){chunk.meshes.modelRevision++;this.modelVisibilityRevision++}
  }
 }
 refreshVisibility(){
  // Camera movement changes chunk visibility, not every part's layer policy.
  // Newly published meshes still receive that policy through their attach path
  // or the membership count; water blend updates own their surface visibility.
  const policy=[...this.visibleFamilies].sort().join('|')+`/${this.terrainVisible}/${this.detailedWaterVisible()}/${this.terrainDetailBlend>.002}`;
  for(const chunk of this.chunks.values()){
   chunk.group.visible=this.root.visible&&(this.desiredKeys.has(chunk.key)||!this.streamingActive&&this.visibilityAlpha>.001&&this.visibleKeys.has(chunk.key))&&(!this.view?.perspective||!this.renderKeys||this.renderKeys.has(chunk.key));
   if(chunk.visibilityPolicy!==policy||chunk.visibilityMeshCount!==chunk.meshes.size){this.applyFamilyVisibility(chunk);chunk.visibilityPolicy=policy;chunk.visibilityMeshCount=chunk.meshes.size}
  }
 }
  verifyChunk(chunk){let failures=0;for(const item of[...chunk.visiblePlacements,...chunk.liquids]){const proxy=chunk.proxyIds.has(item.stableId),exact=chunk.exactIds.has(item.stableId);if(proxy===exact)failures++}if(failures){this.stats.invariantFailures+=failures;chunk.state='SAFE_FALLBACK';console.error(`World asset chunk ${chunk.key} violated ${failures} representation invariants`)}return failures===0}
 paintColor(item,visual,def,target){
  target.set('#ffffff');target.scraplabPaintResolved=false;target.scraplabPaintMode='NONE';target.scraplabPaintProfile=String(visual?.metalProfile||'');
  const apply=(value,mode)=>{if(!cssColor(value))return false;target.set(value);target.scraplabPaintResolved=true;target.scraplabPaintMode=mode;return true},physical=physicalPaintSource(item?.sourceKind),channel=visual?.colorChannel,mode=String(visual?.renderMode||'OPAQUE').toUpperCase();
  // Glass in a part keeps its authored color. A declared custom channel is
  // independent of the owning shape's paint; paintable glass blocks retain paint.
  if(physical&&def?.kind==='SHAPE_PART'&&/^(GLASS_BLEND|TRANSPARENT_BLEND)$/.test(mode)){
   if(channel){const colors={...(def?.defaultColorMap||{}),...(item?.colorMap||{})};for(const[key,value]of Object.entries(colors))if(channelKey(key)===channelKey(channel)&&apply(value,'AUTHORED_CHANNEL'))break}
   return target;
  }
  if(physical){apply(item?.color,'PHYSICAL_SHAPE')||apply((def?.colorPalette||[]).map(cssColor).find(Boolean),'PHYSICAL_DEFAULT');return target}
  if(!channel)return target;
  if(apply(item?.color,'AUTHORED_PLACEMENT'))return target;
  const wanted=channelKey(channel),colors={...(def?.defaultColorMap||{}),...(item?.colorMap||{})};
  for(const[key,value]of Object.entries(colors))if(channelKey(key)===wanted&&apply(value,'AUTHORED_CHANNEL'))return target;
  apply(stablePaletteColor(def,item),'AUTHORED_PALETTE');return target;
 }
 visualFor(def,part){const names=[part?.materialName,part?.name,part?.geometryName].map(channelKey).filter(Boolean);let visual=(def.submeshes||[]).find(item=>/^submesh-\d+$/.test(item.name)&&item.index===part?.index)||(def.submeshes||[]).find(item=>names.includes(channelKey(item.material))||names.includes(channelKey(item.name)));if(!visual)visual=(def.submeshes||[]).find(item=>names.some(name=>name.includes(channelKey(item.name))||channelKey(item.name).includes(name)));if(!visual)visual=(def.submeshes||[]).find(item=>{const channel=channelKey(item.colorChannel);return channel&&names.some(name=>name===channel||name.endsWith(channel)||name.includes(channel))});if(!visual&&Number.isInteger(part?.index))visual=(def.submeshes||[]).find(item=>item.index===part.index);visual=visual||(def.submeshes||[]).find(item=>!item.hidden&&String(item.visualRole||'SURFACE').toUpperCase()!=='EFFECT_ONLY')||(def.submeshes||[]).find(item=>!item.hidden)||(def.submeshes||[])[0]||def;if(part?.geometry&&!visual.hidden&&String(visual.visualRole||'SURFACE').toUpperCase()!=='EFFECT_ONLY'){for(const [route,channel] of [[visual.diffuse||def.diffuse,visual.diffuseUvChannel],[(visual.trimMaterial||String(visual.renderMode).toUpperCase()==='CUTOUT')&&(visual.asg||def.asg),visual.asgUvChannel],[visual.trimMaterial&&(visual.normal||def.normal),visual.normalUvChannel],[visual.trimMaterial&&visual.detailNormal,visual.detailNormalUvChannel]])if(route&&channel===1&&!part.geometry.getAttribute('uv1'))throw new Error(`Installed material ${visual.material} requires missing uv1 coordinates on ${part.name}`)}return visual?.vertexOcclusion&&!part?.geometry?.getAttribute('color')?{...visual,vertexOcclusion:false}:visual}
 async materialFor(def,visual,tint,textureOwner){
  if(visual.flow){
   const flow=await flowMaterial(this.THREE,this,visual,textureOwner,tint);
   if(flow)return flow;
  }
  if(visual.trimMaterial&&String(visual.renderMode||'OPAQUE').toUpperCase()==='OPAQUE')return this.trimMaterialFor(def,visual,tint,textureOwner);
  const T=this.THREE,owned=[],tiling=visual.textureTiling||[],repeatX=Math.max(.0001,Math.min(1024,Math.abs(number(tiling[0],1)))),repeatY=Math.max(.0001,Math.min(1024,Math.abs(number(tiling[1],1))));
  const view=async(route,color,channel=0,purpose='native')=>{
   if(!route)return null;
   const source=await this.acquireTexture(route,color,'repeat',textureOwner,purpose);
   if(!textureReady(source))throw Error(`Installed texture decoded without pixels: ${route}`);
   const value=materialTextureView(T,source,repeatX,repeatY,channel);if(value.owned)owned.push(value.texture);return value.texture;
  };
  try{
   const mode=String(visual.renderMode||'OPAQUE').toUpperCase(),cutout=mode==='CUTOUT',decal=mode==='DECAL_BLEND',glass=mode==='GLASS_BLEND',blended=decal||glass||mode==='TRANSPARENT_BLEND';
   const foliage=foliageVisual(def,visual),scenery=authoredModelDefinition(def)&&visual.surfaceLighting!==false&&!blended,lit=(shapeModelDefinition(def)||scenery)&&!blended;
   // Independent installed slots share the bounded fetch/decode pipeline.
   // Wait for every result before throwing so late texture views cannot escape
   // this material's cleanup when another slot fails.
   // Registered glass blocks and wedges still use the ordinary block
   // paint mask. Plain glass has an all-zero diffuse. The glass pass owns
   // its transparency, independently of the optional pattern in the mask.
   const glassBlock=glass&&(def.kind==='SHAPE_BLOCK'||def.kind==='SHAPE_WEDGE');
   const coverageRoute=cutout&&(visual.asg||def.asg),lightingRoute=lit&&(visual.asg??def.asg);
   const share=coverageRoute&&coverageRoute===lightingRoute;
   const loaded=await Promise.allSettled([
    view(visual.diffuse||def.diffuse,true,visual.diffuseUvChannel),
    coverageRoute?view(coverageRoute,false,visual.asgUvChannel):null,
    lit?view(visual.normal??def.normal,false,visual.normalUvChannel):null,
    !share&&lightingRoute?view(lightingRoute,false,visual.asgUvChannel,'gloss'):null
   ]);
   for(const result of loaded)if(result.status==='rejected')throw result.reason;
   const [map,alphaMap,normalMap,specular]=loaded.map(result=>result.value),specularMap=share?alphaMap:specular,asgMask=!!alphaMap,painted=!!map&&(glassBlock||tint?.scraplabPaintResolved===true&&!blended),family=materialFamily(visual,painted,false);
   const options={color:painted?0xffffff:(tint||0xffffff),map,alphaMap,transparent:blended,opacity:glass?.25:1,alphaTest:cutout?(asgMask?.42:hasCutoutAlpha(map)?.35:.18):decal?.035:0,depthTest:true,depthWrite:!blended,side:T.DoubleSide,polygonOffset:decal,polygonOffsetFactor:decal?-2:0,polygonOffsetUnits:decal?-2:0};
   if(lit){options.normalMap=normalMap;options.normalScale=new T.Vector2(1,-1);options.specularMap=specularMap;options.specular=0x555555;options.shininess=30}
   const material=lit?new T.MeshPhongMaterial(options):new T.MeshBasicMaterial(options);
   material.userData={scraplabAsgMask:asgMask,scraplabRenderMode:mode,scraplabPainted:painted,scraplabPaintDeclared:paintedMaterialProfile(visual)||!!visual.colorChannel,scraplabPaintProfile:String(visual.metalProfile||''),scraplabFoliage:foliage,scraplabMaterialFamily:family,scraplabNativeCutout:cutout&&!!map&&!painted,scraplabTextureTiling:[repeatX,repeatY],scraplabOwnedTextures:owned,scraplabSurfaceLighting:lit};
   if(glass)material.forceSinglePass=true;
   if(blended&&!glass){
    const passes=[T.FrontSide,T.BackSide].map(side=>{
     const pass=new T.MeshBasicMaterial({...options,side});
     pass.color=material.color;pass.scraplabStaticUV=true;return pass;
    });
    Object.defineProperty(material,'scraplabPasses',{value:passes});
    material.addEventListener('dispose',()=>{for(const pass of passes)pass.dispose()});
   }
   if(glassBlock){
    const paint=(tint||new T.Color(0xffffff)).clone();paint.scraplabPaintResolved=true;
    paint.scraplabPaintMode=tint?.scraplabPaintMode||'BLOCK_GLASS';
    installPackedDiffuseShader(material,false,false,false,paint,false,family);
   }else if(!blended)installPackedDiffuseShader(material,false,cutout,asgMask,painted?tint:null,foliage,family);
   if(scenery){
    const overhead=new T.MeshBasicMaterial({map,alphaMap,alphaTest:material.alphaTest,side:material.side});
    overhead.scraplabPaintColor=painted?tint:null;
    overhead.color=material.color;overhead.scraplabStaticUV=true;overhead.onBeforeCompile=material.onBeforeCompile;
    overhead.customProgramCacheKey=material.customProgramCacheKey;
    Object.defineProperty(material,'scraplabOverhead',{value:overhead});
    material.addEventListener('dispose',()=>overhead.dispose());
   }
   if(lit)installTrimShader(material,null,visual.vertexOcclusion);
   if(scenery)installSceneryLighting(material);
   if(lit&&cutout&&visual.foliageLighting)installFoliageLighting(T,material);
   if(scenery)material.scraplabOverhead.sourceCompile=material.onBeforeCompile;
   return material;
  }catch(error){for(const texture of owned)texture.dispose();throw error}
 }
 async trimMaterialFor(def,visual,tint,textureOwner){
  const owned=[];
  const view=async(route,color,channel,repeat=1,purpose='native')=>{
   if(!route)return null;
   const source=await this.acquireTexture(route,color,'repeat',textureOwner,purpose);
   if(!textureReady(source))throw new Error(`Installed trim texture decoded without pixels: ${route}`);
   const result=materialTextureView(this.THREE,source,repeat,repeat,channel||0);
   if(result.owned)owned.push(result.texture);
   return result.texture;
  };
  try{
   // The four-component custom tiling belongs to four texture slots; it is
   // not a two-axis repeat for every map. Trim sheets usually remain at 1.
   const tiling=visual.textureTiling||[],repeat=index=>Math.max(.0001,Math.min(1024,Math.abs(number(tiling[index],1))));
   const normalRoute=visual.normal||def.normal,loaded=await Promise.allSettled([view(visual.diffuse||def.diffuse,true,visual.diffuseUvChannel,repeat(0)),view(normalRoute,false,visual.normalUvChannel,repeat(2)),normalRoute?view(visual.detailNormal,false,visual.detailNormalUvChannel,repeat(3)):null,view(visual.asg||def.asg,false,visual.asgUvChannel,repeat(1),'gloss')]);
   for(const result of loaded)if(result.status==='rejected')throw result.reason;
   const [map,normalMap,detail,specularMap]=loaded.map(result=>result.value);
   const painted=!!map&&tint?.scraplabPaintResolved===true;
   const material=new this.THREE.MeshPhongMaterial({color:painted?0xffffff:(tint||0xffffff),map,normalMap,normalScale:new this.THREE.Vector2(1,-1),specularMap,specular:0x555555,shininess:30,side:this.THREE.DoubleSide,depthTest:true,depthWrite:true});
   material.userData={scraplabOwnedTextures:owned,scraplabPainted:painted,scraplabPaintDeclared:paintedMaterialProfile(visual)||!!visual.colorChannel,scraplabRenderMode:'OPAQUE',scraplabMaterialFamily:painted?'UV_PAINTED':'UV_NATIVE'};
   installPackedDiffuseShader(material,false,false,false,painted?tint:null,false,painted?'UV_PAINTED':'UV_NATIVE');
   if(painted)material.scraplabTrimPaint=tint;
   return installTrimShader(material,detail,visual.vertexOcclusion);
  }catch(error){for(const texture of owned)texture.dispose();throw error}
 }
 syncStructureSides(){if(this.structureSideQuality===this.quality)return;this.structureSideQuality=this.quality;this.decalProjection?.invalidate();for(const r of this.materialResources.values())if(r.value?.userData.scraplabNativeSolidStructure)this.applyStructureSide(r.value);this.renderBatcher?.invalidate()}
 applyStructureSide(material){const side=this.quality==='HIGH'?this.THREE.FrontSide:this.THREE.DoubleSide;if(material.side!==side){material.side=side;material.needsUpdate=true;if(material.scraplabOverhead){material.scraplabOverhead.side=side;material.scraplabOverhead.needsUpdate=true}}}
 async acquireMaterial(def,visual,tint,chunk){const tintKey=`#${tint.getHexString()}`,paintMode=tint.scraplabPaintMode||'NONE',tiling=(visual.textureTiling||[]).map(value=>number(value,1).toFixed(4)).join(','),key=(chunk.compactInterior?'indoor256|':'')+`${def.id}|${visual.index??visual.name??visual.material}|${tintKey}|${paintMode}|${visual.metalProfile||''}|${visual.renderMode}|${visual.diffuse||def.diffuse}|${visual.asg||def.asg}|${tiling}|uv${visual.diffuseUvChannel||0}:${visual.asgUvChannel||0}|surface${visual.surfaceLighting!==false}:foliage${!!visual.foliageLighting}|trim${!!visual.trimMaterial}:${visual.normalUvChannel||0}:${visual.detailNormalUvChannel||0}:${visual.normal||def.normal}:${visual.detailNormal||''}:ao${!!visual.vertexOcclusion}`;return this.acquireResource(this.materialResources,key,chunk.materialKeys,async()=>{const textureOwner={textureKeys:new Set(),compactInterior:chunk.compactInterior};try{const material=await this.materialFor(def,visual,tint,textureOwner);material.scraplabStaticUV=true;material.userData=material.userData||{};Object.defineProperty(material,'scraplabTextureLayout',{value:material.onBeforeCompile});material.userData.scraplabTextureResourceKeys=[...textureOwner.textureKeys];material.userData.scraplabNativeSolidStructure=def.kind==='ASSET'&&def.family==='structures'&&String(visual.renderMode||'OPAQUE').toUpperCase()==='OPAQUE'&&!foliageVisual(def,visual);if(material.userData.scraplabNativeSolidStructure)this.applyStructureSide(material);return material}catch(error){this.releaseTextureKeys(textureOwner.textureKeys);this.pruneResources();throw error}},()=>1,'material')}
 async acquireTexture(route,color,wrap,chunk,purpose='native'){
  if(!route)return null;
  const tga=route.toLowerCase().endsWith('.tga'),small=!!chunk.compactInterior&&tga;
  const key=`${this.resourceIdentities[route]||route}|${wrap}|${color?'srgb':'linear'}|${purpose}`+(small?'|indoor256':'');
  return this.acquireResource(this.textureResources,key,chunk.textureKeys,async()=>{
   const kind=purpose==='asg-red-alpha'?'tga-mask':purpose==='gloss'?'tga-gloss':'tga';
   const data=tga?await this.decodePool.load(kind,route,()=>this.tga.loadAsync(route),
    small?{compactInterior:true,srgb:!!color}:undefined):await new this.THREE.TextureLoader().loadAsync(route);
   const texture=data.isTexture?data:decodedTexture(this.THREE,data);
   if(small&&data.isTexture)texture.image=compactInteriorImage(texture.image,color);
   if(color)texture.colorSpace=this.THREE.SRGBColorSpace;
   if(purpose==='asg-red-alpha'&&!prepareRedChannelAlphaMap(texture))
    throw new Error(`Installed ASG texture has no readable red-channel pixels: ${route}`);
   texture.wrapS=texture.wrapT=wrap==='clamp'?this.THREE.ClampToEdgeWrapping:this.THREE.RepeatWrapping;
   texture.anisotropy=4;
   if(data.packets)installNativeBacking(texture,data,!data.gloss&&hasCutoutAlpha(texture));
   return texture;
  },value=>value?.image?.data?.byteLength||Math.max(4,number(value?.image?.width,1)*number(value?.image?.height,1)*4),'texture')
 }
 async loadModelGroup(def){
  const ogre=def.modelFormat==='MESH',dae=def.modelFormat==='DAE';
  const data=await this.decodePool.load(ogre?'ogre':dae?'dae':'fbx',def.model,async()=>{
   if(dae)return (await this.collada.loadAsync(def.model)).scene;
   if(!ogre)return this.fbx.loadAsync(def.model);
   const response=await fetch(def.model);if(!response.ok)throw Error(`Installed mesh request failed (${response.status})`);
   return decodeOgreMesh(await response.arrayBuffer())
  });
  return Array.isArray(data)?decodedModel(this.THREE,data):data
 }
 async acquireJointPose(def,base,length,chunk){
  const key=`joint-pose|${def.id||def.name||''}|${def.model}|${def.poseModel}|${length}`;
  return this.acquireResource(this.modelResources,key,chunk.modelKeys,async()=>{
   const pose=await this.acquireModel({...def,model:def.poseModel,modelFormat:def.poseModel.toLowerCase().endsWith('.mesh')?'MESH':'FBX'},chunk);
   if(pose.parts.length!==base.parts.length)throw Error('Joint pose has incompatible mesh groups');
   const offBox=new this.THREE.Box3(),onBox=new this.THREE.Box3();for(const p of base.parts)offBox.union(p.bounds.box);for(const p of pose.parts)onBox.union(p.bounds.box);
   const travel=onBox.max.z-offBox.max.z;
   if(Math.abs(travel)<1e-5)throw Error('Joint pose has no axial travel');
   const weight=(length-def.depth)/(.25*travel),parts=[];
   try{
    for(let i=0;i<base.parts.length;i++){
     const off=base.parts[i],on=pose.parts[i],a=off.geometry,b=on.geometry;
     if(a.attributes.position.count!==b.attributes.position.count||a.index?.count!==b.index?.count)throw Error('Joint pose has incompatible vertex topology');
     if(a.index&&a.index.array.some((v,i)=>v!==b.index.array[i]))throw Error('Joint pose index order differs');
     const uv=a.getAttribute('uv'),otherUv=b.getAttribute('uv');
     if(uv&&(!otherUv||uv.count!==otherUv.count||uv.array.some((v,i)=>Math.abs(v-otherUv.array[i])>1e-5)))throw Error('Joint pose UV order differs');
     const geometry=off.view.clone();
     for(const name of ['position','normal']){
      const from=a.getAttribute(name),to=b.getAttribute(name);if(!from||!to||from.count!==to.count)continue;
      const output=geometry.getAttribute(name),point=new this.THREE.Vector3();
      for(let j=0;j<from.count;j++){
       point.set(from.getX(j)+(to.getX(j)-from.getX(j))*weight,from.getY(j)+(to.getY(j)-from.getY(j))*weight,from.getZ(j)+(to.getZ(j)-from.getZ(j))*weight);
       if(name==='normal')point.normalize();output.setXYZ(j,point.x,point.y,point.z);
      }
     }
     geometry.morphAttributes={};geometry.computeBoundingBox();geometry.computeBoundingSphere();
     parts.push({...off,geometry,view:geometry,bounds:{box:geometry.boundingBox,sphere:geometry.boundingSphere}});
    }
    return{parts,poseWeight:weight};
   }catch(error){for(const p of parts)p.geometry.dispose();throw error}
  },value=>value.parts.reduce((bytes,p)=>bytes+Object.values(p.geometry.attributes).reduce((n,a)=>n+a.array.byteLength,0),0),'model');
 }
 async acquireModel(def,chunk){
  const nativeShape=shapeModelDefinition(def),meshLocal=nativeShape||def.modelSpace==='MESH_LOCAL';
  // Ranges carry resolved visuals and UV requirements. Two definitions
  // sharing a source file may use different masks, slots or hidden parts.
  const key=[nativeShape?'native-shape':meshLocal?'mesh-local':'authored',def.model,def.id||def.uuid||def.name||''].join('|');
  return this.acquireResource(this.modelResources,key,chunk.modelKeys,async()=>{
   const group=await this.loadModelGroup(def),parts=[];
   group.updateMatrixWorld(true);
   let fallbackIndex=0,skippedParts=0,joined=0;
   group.traverse(child=>{
    if(!child.isMesh||!child.geometry)return;
    const materials=Array.isArray(child.material)?child.material:[child.material];
    const geometry=child.geometry.clone();
    if(!meshLocal)geometry.applyMatrix4(child.matrixWorld);
    if(!finiteGeometry(geometry)){geometry.dispose();skippedParts++;return}
    const projectedUv=ensureProjectedUv(this.THREE,geometry);
    completeModelUvs(this.THREE,geometry,def);
    const describe=(index,material)=>({index,name:String(child.name||''),geometryName:String(child.geometry.name||''),
     materialName:String(material?.name||''),geometry,projectedUv});
    const put=(part,start,count)=>{
     const bounds=geometryRangeBounds(this.THREE,geometry,start,count);
     if(!bounds){skippedParts++;return false}
     part.drawStart=start;part.drawCount=count;part.bounds=bounds;
     part.view=geometryView(this.THREE,geometry,start,count,bounds);parts.push(part);return true;
    };
    if(materials.length>1&&geometry.groups?.length){
     if(!def.poseModel&&(authoredModelDefinition(def)||def.kind==='SHAPE_PART')){
      joined+=indexModelSurfaces(this.THREE,geometry,index=>{
       if(!materials[index])return false;
       const v=this.visualFor(def,describe(index,materials[index]));
       return !v.hidden&&String(v.visualRole||'SURFACE').toUpperCase()!=='EFFECT_ONLY'&&
        /^(?:OPAQUE|CUTOUT)$/.test(String(v.renderMode||'OPAQUE').toUpperCase());
      });
     }
     const before=parts.length;
     for(const g of geometry.groups){
      if(!g||g.count<=0)continue;
      const index=Number.isInteger(g.materialIndex)?g.materialIndex:0;
      if(put(describe(index,materials[index]),g.start,g.count))fallbackIndex=Math.max(fallbackIndex,index+1);
     }
     if(parts.length===before)geometry.dispose();
    }else{
     const count=geometry.index?.count??geometry.getAttribute('position')?.count??0;
     if(put(describe(fallbackIndex,materials.find(Boolean)),0,count))fallbackIndex++;
     else geometry.dispose();
    }
   });
   if(!parts.length)throw new Error(`${def.modelFormat||'FBX'} contains no finite supported mesh`);
   const batched=batchModelParts(this.THREE,parts,part=>this.visualFor(def,part)),retained=new Set(batched.map(p=>p.geometry));
   for(const part of parts)if(!retained.has(part.geometry)){part.view?.dispose();part.geometry.dispose()}
   group.traverse(child=>{child.geometry?.dispose();for(const material of (Array.isArray(child.material)?child.material:[child.material]))material?.dispose()});
   return {parts:batched,skippedParts,originalPartCount:parts.length+joined,joined};
  },value=>{
   const arrays=new Set();let bytes=0;
   for(const {geometry} of value.parts){
    for(const a of [...Object.values(geometry.attributes||{}),geometry.index]){
     if(a?.array&&!arrays.has(a.array)){arrays.add(a.array);bytes+=a.array.byteLength||0}
    }
   }
   return bytes;
  },'model')
 }
 async acquireResource(cache,key,ownership,loader,estimate,type){
  if(this.disposed)throw new DOMException('Asset system disposed','AbortError');
  let record=cache.get(key);
  if(!record&&this.arrivalArt&&type!=='material'){
   record=this.arrivalArt.take(key,type);
   if(record)cache.set(key,record);
  }
  const loadStat=type==='model'?'modelLoads':type==='material'?'materialLoads':'textureLoads';
  const reuseStat=type==='model'?'modelReuseHits':type==='material'?'materialReuseHits':'textureReuseHits';
  if(record?.value||record?.promise)this.stats[reuseStat]++;
  if(!record){
   record={key,refs:0,value:null,promise:null,error:null,retryAt:0,lastUsed:0,bytes:0,type};
   cache.set(key,record);
  }
  if(!ownership.has(key)){
   ownership.add(key);
   cache.retain(record,key);
  }
  record.lastUsed=++this.sequence;
  if(record.value)return record.value;
  if(record.error&&record.retryAt>Date.now())throw record.error;
  if(!record.promise){
   this.stats[loadStat]++;record.error=null;
   record.promise=Promise.resolve().then(loader).then(value=>{
    cache.publish(record,value,Math.max(0,estimate(value)||0));
    record.promise=null;
    if(this.disposed){
     if(cache.get(key)===record)cache.delete(key);
     record.refs=0;this.disposeResource(record);
     throw new DOMException('Asset system disposed','AbortError');
    }
    this.pruneResources();
    return value;
   }).catch(error=>{
    record.error=error instanceof Error?error:new Error(String(error));
    record.retryAt=Date.now()+this.retryDelay;
    record.promise=null;
    // A close rejects the decode worker after the normal sweep skipped this
    // pending record. No consumer can retry in the retired system.
    if(this.disposed&&cache.get(key)===record)cache.delete(key);
    throw record.error;
   });
  }
  return record.promise;
 }
 releaseTextureKeys(keys){
  for(const key of keys||[]){
   this.textureResources.release(key);
   if(!this.disposed)continue;
   const record=this.textureResources.get(key);
   if(record&&!record.refs&&!record.promise){this.textureResources.delete(key);this.disposeResource(record)}
  }
  keys?.clear?.()
 }
 releaseResources(chunk,{immediate=false,deferPrune=false}={}){
  const models=chunk.modelKeys,materials=chunk.materialKeys,textures=immediate?new Set(chunk.textureKeys):null;
  for(const key of models)this.modelResources.release(key);
  this.releaseTextureKeys(chunk.textureKeys);
  for(const key of materials)this.materialResources.release(key);
  // Bounded sub-systems may release their own unreferenced resources immediately;
  // never flush unrelated scenery or resources still referenced by another owner.
  if(immediate){for(const [cache,keys] of [[this.materialResources,materials],[this.modelResources,models]])for(const key of keys){const record=cache.get(key);if(record&&!record.refs&&!record.promise){for(const texture of record.value?.userData?.scraplabTextureResourceKeys||[])textures.add(texture);cache.delete(key);this.disposeResource(record)}}for(const key of textures){const record=this.textureResources.get(key);if(record&&!record.refs&&!record.promise){this.textureResources.delete(key);this.disposeResource(record)}}}
  chunk.modelKeys.clear();chunk.materialKeys.clear();
  if(!deferPrune)this.pruneResources(this.disposed);
 }
 pruneResources(force=false){
  this.pruneResourceMap(this.modelResources,this.modelBudget,force);
  // A cached material owns references to all of its maps, even once no
  // chunk references the material. Release those owners under texture
  // pressure before deciding which unreferenced textures can actually go.
  const bytes=this.textureResources.usedBytes;
  this.pruneResourceMap(this.materialResources,this.materialBudget,force||bytes>this.textureBudget);
  this.pruneResourceMap(this.textureResources,this.textureBudget,force);
 }
 pruneResourceMap(cache,budget,force){
  if(!cache.unowned.size||(!force&&cache.usedBytes<=budget))return;
  for(const record of cache.candidates()){
   if(!force&&cache.usedBytes<=budget)break;
   if(record.promise||record.refs||cache.get(record.key)!==record)continue;
   cache.delete(record.key);this.disposeResource(record);this.stats.resourceEvictions++;
  }
 }
 disposeResource(record){
  if(this.offerArt?.(record))return;
  if(record.sharing&&--record.sharing.claims>0)return;
  if(record.type==='texture')record.value?.dispose?.();else if(record.type==='material'){this.releaseTextureKeys(record.value?.userData?.scraplabTextureResourceKeys);disposeMaterial(record.value)}else if(record.type==='model'){const geometries=new Set();for(const part of record.value?.parts||[]){geometries.add(part.geometry);geometries.add(part.view)}for(const geometry of geometries)geometry?.dispose?.()}}
 chunkLimit(){return this.quality==='HIGH'?240:this.quality==='BALANCED'?168:112}
 evictChunks(){const limit=this.chunkLimit(),candidates=[...this.chunks.values()].filter(chunk=>!chunk.desired&&chunk.state!=='FETCHING'&&chunk.state!=='REFINING').sort((a,b)=>a.lastUsed-b.lastUsed);while(this.chunks.size>limit&&candidates.length){const chunk=candidates.shift();this.disposeChunk(chunk);this.chunks.delete(chunk.key);this.stats.chunkEvictions++}}
 disposeOwnedMesh(mesh,parent=mesh?.parent,staged=false,retiring=false){
  if(!mesh)return;
  if(mesh.scraplabProxyRun)releaseProxyDraw(this,mesh);
  if(mesh.userData?.assetDecalProxy)this.loadingOutlines?.delete(mesh);
  // Failed or preempted staging can dispose meshes that never joined a
  // chunk. Only those have no borrowed child list or receiver to repair.
  // Partial publication and detached live meshes still invalidate normally.
  if(!retiring&&(!staged||parent||mesh.parent)){
   this.renderBatcher?.invalidate(mesh,parent,true);
   this.decalProjection?.invalidate?.(true);
  }
  if(mesh.userData?.assetAdaptiveWater)this.water?.unregister?.(mesh);
  mesh.dispose?.();
  if(!mesh.userData?.assetSharedGeometry)mesh.geometry?.dispose?.();
  if(!mesh.userData?.assetSharedMaterial){
   if(mesh.userData?.assetFixedProxy&&mesh.material?.scraplabProxyOwners&&
      --mesh.material.scraplabProxyOwners>0)return;
   disposeMaterial(mesh.material);
  }
 }
 disposeChunk(chunk,clearing=false){
  if(!chunk||chunk.disposed)return;
  chunk.disposed=true;this.pausedDecals?.clear(chunk);
  if(chunk.fetchController){chunk.fetchController.abort();chunk.fetchController=null}
  const group=chunk.group;
  const bulk=clearing||chunk.meshes.size>0&&this.renderBatcher?.retireChunk?.(group);
  if(bulk&&!clearing)this.decalProjection?.invalidate?.(true);
  if(group.parent)group.parent.remove(group);
  for(const mesh of chunk.meshes){
   group.remove(mesh);
   this.disposeOwnedMesh(mesh,group,false,bulk);
  }
  chunk.meshes.clear();
  // Complete scene retirement drains every lease in this synchronous
  // turn, so run the cache sweep only after all its owners have released.
  const options=clearing?{deferPrune:true}:undefined;
  if(chunk.appearances){
   for(const lease of chunk.appearances.values())this.releaseResources(lease,options);
   chunk.appearances.clear();
  }
  this.releaseResources(chunk,options);
 }
 hiddenResidentFamilies(chunk){return this.requestedFamilies?FAMILY_ORDER.filter(f=>(chunk.byFamily?chunk.byFamily.has(f):chunk.families?.includes(f))&&!this.requestedFamilies.has(f)):[]}
 chunkPresentationCounts(chunk){
  const counts={placements:chunk.visiblePlacements.length+chunk.liquids.length,receivedPlacements:chunk.receivedIds.size,expectedPlacements:Math.max(0,chunk.expectedCount),exactPlacements:chunk.exactIds.size,fallbackPlacements:chunk.proxyIds.size,submergedRetained:chunk.submergedIds.size,models:chunk.exactMeshes.size,proxies:chunk.proxyMeshes.size,decals:chunk.decals.length,liquids:chunk.liquids.length,liveLiquids:chunk.surfaceMeshes.size,blueprints:chunk.blueprints.length},hidden=this.hiddenResidentFamilies(chunk);
  if(!hidden.length)return counts;
  // Payload, hashes, resource ownership and representation invariants remain
  // complete. Only the current presentation counters omit hidden physical
  // families. Read current sets so refinement and same-size replacements cannot
  // leave a stale cached count behind.
  // Use the live interior index for a small hidden family in a very
  // large structure. Do not allocate a second placement array.
  const groups=chunk.byFamily?hidden.map(f=>chunk.byFamily.get(f)):[chunk.placements];
  for(const rows of groups)for(const item of rows)if(chunk.byFamily||hidden.includes(item.family)){
   counts.placements--;counts.receivedPlacements-=chunk.receivedIds.has(item.stableId)?1:0;counts.expectedPlacements--;
   counts.exactPlacements-=chunk.exactIds.has(item.stableId)?1:0;counts.fallbackPlacements-=chunk.proxyIds.has(item.stableId)?1:0;counts.submergedRetained-=chunk.submergedIds.has(item.stableId)?1:0;
  }
  for(const[key,meshes]of[['models',chunk.exactMeshes],['proxies',chunk.proxyMeshes],['liveLiquids',chunk.surfaceMeshes]])for(const mesh of meshes)if(hidden.includes(mesh.userData?.family))counts[key]--;
  for(const[key,items]of[['decals',chunk.decals],['liquids',chunk.liquids],['blueprints',chunk.blueprints]])for(const item of items)if(hidden.includes(item.family))counts[key]--;
  return counts;
 }
 presentCount(){if(!this.streamingActive)return 0;let count=0;for(const key of this.visibleKeys){const chunk=this.chunks.get(key);if(!chunk?.baseReady)continue;const hidden=this.hiddenResidentFamilies(chunk);count+=chunk.visiblePlacements.length+chunk.liquids.length;if(chunk.byFamily){for(const f of hidden)count-=chunk.byFamily.get(f).length}else if(hidden.length)for(const item of chunk.placements)if(hidden.includes(item.family))count--}return count}
 exactCount(){let count=0;for(const key of this.visibleKeys){const chunk=this.chunks.get(key);if(!chunk)continue;const hidden=this.hiddenResidentFamilies(chunk);count+=chunk.exactIds.size;if(chunk.byFamily){for(const f of hidden)for(const item of chunk.byFamily.get(f))if(chunk.exactIds.has(item.stableId))count--}else if(hidden.length)for(const item of chunk.placements)if(hidden.includes(item.family)&&chunk.exactIds.has(item.stableId))count--}return count}
 updateStats(){
  const visible=this.streamingActive?[...this.visibleKeys].map(key=>this.chunks.get(key)).filter(Boolean):[],all=[...this.chunks.values()],keys=['placements','receivedPlacements','expectedPlacements','exactPlacements','fallbackPlacements','submergedRetained','models','proxies','decals','liquids','liveLiquids','blueprints'];
  for(const key of keys)this.stats[key]=0;for(const chunk of visible){const counts=this.chunkPresentationCounts(chunk);for(const key of keys)this.stats[key]+=counts[key]}
  this.stats.submergedCulled=0;this.stats.liquidDetailBlend=this.terrainDetailBlend;this.stats.desiredChunks=this.desiredKeys.size;this.stats.visibleChunks=this.streamingActive?this.visibleKeys.size:0;this.stats.queuedChunks=all.filter(chunk=>chunk.state==='QUEUED'&&chunk.desired).length;this.stats.fetchingChunks=all.filter(chunk=>chunk.state==='FETCHING'&&chunk.desired).length;this.stats.proxyReadyChunks=all.filter(chunk=>chunk.state==='PROXY_READY').length;this.stats.refiningChunks=all.filter(chunk=>chunk.state==='REFINING'&&chunk.desired).length;this.stats.completeChunks=all.filter(chunk=>chunk.state==='COMPLETE').length;this.stats.failedChunks=all.filter(chunk=>chunk.state==='SAFE_FALLBACK').length;this.stats.failedDefinitions=all.reduce((sum,chunk)=>sum+chunk.refinementFailures.size,0);this.stats.cachedChunks=all.length;this.stats.overviewSuppressed=this.overviewSuppressed;
 }
 rayHits(caster,objects){
  const hits=this.rays.intersect(caster,objects);
  const field=this.terrain?.indoor&&this.terrain.voxels?.field;
  if(field)for(let i=hits.length-1;i>=0;i--){
   const h=hits[i],u=h.object.userData;
   if(!u?.assetLiquid&&!u?.assetLiquidPickable)continue;
   // The separate pick quad has a small depth bias. Sample at the same
   // height as its colour pass, including the ordinary water offset.
   const p=h.point,z=p.y+(u.assetLiquidPickable?
    (u.assetLiquidAppearance?.kind?.includes('WATER') ? .008 : -.012):0);
   if(field.density(p.x,-p.z,z)>=15.5)hits.splice(i,1);
  }
  return hits;
 }
 pickables({hovering=false,debugMode=false,ray=null}={}){
  const result=[];if(!this.root.visible||!this.streamingActive||this.visibilityAlpha<=.35)return result;
  for(const key of this.desiredKeys){const chunk=this.chunks.get(key);if(!chunk?.group.visible)continue;
   const candidates=hovering&&!debugMode?chunk.meshes.hoverTargets??chunk.meshes:
    ray&&chunk.meshes.rayCandidates?chunk.meshes.rayCandidates(this.THREE,chunk.group,ray,this.renderBatcher?.transformRevision):chunk.meshes;
   for(const mesh of candidates){const data=mesh.userData;if(!mesh.visible||data?.assetOcclusionOnly&&!data?.assetLiquidPickable)continue;
    const liquid=!!(data?.assetLiquid||data?.assetLiquidPickable);
    if(liquid)data.assetLiquidPickThrough=String(data.assetLiquidAppearance?.kind||'').includes('WATER')&&this.detailedWaterVisible();
    // Include liquid rays in both operations: the resolver defers clear water
    // and stops at opaque water, rather than hovering through hidden objects.
    if(hovering&&!debugMode&&!liquid&&!hasMapTooltip({layer:data?.family}))continue;
    result.push(mesh)
   }
  }
  return result
 }
  frameForEntity(entity){
   if(!entity?.stableId)return null;
   const T=this.THREE,bounds=new T.Box3(),part=new T.Box3(),matrix=new T.Matrix4();
   for(const chunk of this.chunks.values()){
    if(chunk.disposed||!chunk.group.visible)continue;
    for(const mesh of chunk.meshes){
     if(!mesh.visible||!mesh.isInstancedMesh||mesh.userData.assetOcclusionOnly)continue;
     const items=mesh.userData.assetPlacements;if(!items)continue;
     for(let i=0;i<Math.min(items.length,mesh.count);i++)if(items[i].stableId===entity.stableId){
      mesh.geometry.computeBoundingBox();mesh.updateWorldMatrix(true,false);mesh.getMatrixAt(i,matrix);matrix.premultiply(mesh.matrixWorld);
      bounds.union(part.copy(mesh.geometry.boundingBox).applyMatrix4(matrix));
     }
    }
   }
   if(bounds.isEmpty())return null;
   const center=bounds.getCenter(new T.Vector3()),size=bounds.getSize(new T.Vector3());
   return{position:{x:center.x,y:-center.z,z:center.y},bounds:{x:size.x,y:size.z,z:size.y}};
  }
  entityAt(hit){let item=null;if(hit?.instanceId!=null)item=hit.object?.userData?.assetPlacements?.[hit.instanceId];else if(hit?.faceIndex!=null)item=hit.object?.userData?.assetFacePlacements?.[hit.faceIndex];return this.entityForPlacement(item)}
  entityForPlacement(item){
   if(!item)return null;
   const def=this.definitions.get(item.definitionId);
   const displayName=item.contextName?`${item.contextName} · ${item.name}`:item.name;
   const parent=item.contextName?`\nPARENT PREFAB: ${item.contextName}`:'';
   const physical=item.sourceKind.startsWith('CREATION_');
   const mechanism=item.sourceKind==='KINEMATIC';
   const matched=mechanism&&item.source?.startsWith('SAVED POSE · ');
   const attached=mechanism&&item.source?.startsWith('SAVED PARENT · ');
   const lifecycle=physical?'SAVED PHYSICAL CREATION':mechanism?'MECHANISM':'STATIC ENVIRONMENT';
   const confidence=physical?'EXACT SAVED BODY + SHAPE TRANSFORM':
    mechanism?(matched?'SAVED POSE':attached?'SAVED PARENT':'AUTHORED POSE'):def?.coverage||'VISIBLE SCHEMATIC';
   const note=mechanism&&!matched&&!attached?'\nNo unique saved pose. Showing the installed position.':'';
   return{
    stableId:item.stableId,layer:item.family,name:displayName,family:item.family.toUpperCase(),
    subtype:item.sourceKind,uuid:item.uuid,position:item.position,rotation:item.rotation,scale:item.scale,
    bounds:{x:item.visualWidth||def?.width||4,y:item.visualDepth||def?.height||4,z:item.visualHeight||def?.depth||4},
    worldId:this.terrain?.def?.Id??1,cellX:item.cellX,cellY:item.cellY,source:item.source,confidence,lifecycle,detailRef:'',
    description:`${item.sourceKind} · ${physical?'EXACT PHYSICAL SHAPE':def?.coverage||'HONEST MAP FOOTPRINT'}${parent}\nINTERNAL ASSET: ${item.name}\n${item.uuid||'No registered UUID'}\n${item.source}${note}`
   };
  }
 setVisible(visible){this.root.visible=visible}
 isStreamingActive(){return this.streamingActive}
 isOverviewSuppressed(){return this.overviewSuppressed}
 hasVisibleFrame(){if(!this.root.visible||!this.streamingActive||!this.visibleKeys.size)return false;for(const key of this.visibleKeys){const chunk=this.chunks.get(key);if(!chunk?.coverageComplete)return false}return true}
 hasExactFamily(family){if(!this.root.visible||!this.streamingActive||!this.visibleFamilies.has(family)||!this.visibleKeys.size)return false;let requested=false;for(const key of this.visibleKeys){const chunk=this.chunks.get(key);if(!chunk?.families?.includes(family))continue;requested=true;if(!chunk.coverageComplete)return false}return requested}
 representedPhysicalCreationIds(){
  const result=new Set();
  if(!this.root.visible||!this.streamingActive||!this.visibleFamilies.has('creations'))return result;
  for(const key of this.visibleKeys){
   const chunk=this.chunks.get(key);
   if(!chunk?.baseReady||chunk.group?.visible===false)continue;
   // The placements never change after page validation. Look up each
   // creation once and stop at its first represented piece. The current
   // ownership sets still decide the result during retries and rollbacks.
   if(chunk.creationOwners){
    for(const [owner,ids]of chunk.creationOwners){
     if(result.has(owner))continue;
     for(const id of ids)if(chunk.proxyIds.has(id)||chunk.exactIds.has(id)){
      result.add(owner);break;
     }
    }
    continue;
   }
   for(const item of chunk.creationPlacements||chunk.visiblePlacements||[]){
    if(item.family!=='creations'||!String(item.sourceKind||'').startsWith('CREATION_'))continue;
    if(!chunk.proxyIds?.has(item.stableId)&&!chunk.exactIds?.has(item.stableId))continue;
    const owner=physicalCreationOwnerId(item);if(owner)result.add(owner);
   }
  }
  return result;
 }
 diagnostics(){this.updateStats();return{...this.stats,textureStorage:textureStorage(this.textureResources),pausedDecalBytes:this.pausedDecals?.bytes||0,pausedDecalReuses:this.pausedDecals?.reused||0,gpuTextures:this.textureReadiness?.diagnostics(),renderBatching:this.renderBatcher?.diagnostics(),failed:this.failed,decode:this.decodePool.diagnostics(),decalWorker:this.decalProjection?.projector?.diagnostics?.(),frameSwaps:0,retainedUpdates:this.stats.pageCacheHits,residentWidth:this.visibleKeys.size?this.chunkManifest.size:0,residentHeight:this.visibleKeys.size?this.chunkManifest.size:0,loading:this.stats.fetchingChunks+this.stats.refiningChunks>0,modelResourceCount:this.modelResources.size,textureResourceCount:this.textureResources.size,materialResourceCount:this.materialResources.size,referencedModels:[...this.modelResources.values()].filter(value=>value.refs>0).length,referencedTextures:[...this.textureResources.values()].filter(value=>value.refs>0).length,referencedMaterials:[...this.materialResources.values()].filter(value=>value.refs>0).length,evictableModels:[...this.modelResources.values()].filter(value=>value.refs===0).length,evictableTextures:[...this.textureResources.values()].filter(value=>value.refs===0).length,evictableMaterials:[...this.materialResources.values()].filter(value=>value.refs===0).length,modelBytes:[...this.modelResources.values()].reduce((sum,value)=>sum+value.bytes,0),textureBytes:[...this.textureResources.values()].reduce((sum,value)=>sum+value.bytes,0),incompleteChunkIds:[...this.visibleKeys].filter(key=>!this.chunks.get(key)?.coverageComplete)}}
 releaseReturnDetail(keepModels){
  this.clearExact(keepModels);
 }
 clearExact(keepModels=false){
  // A live parked scene loses its prepared draws before any sources go
  // away. A closing scene has already disposed both systems.
  if(!this.disposed){
   this.renderBatcher?.invalidate();
   this.decalProjection?.invalidate();
  }
  disposeProjectedPages(this);
  if(this.retryWakeTimer){clearTimeout(this.retryWakeTimer);this.retryWakeTimer=null;this.retryWakeAt=0}
  for(const chunk of this.chunks.values())this.disposeChunk(chunk,true);
  this.chunks.clear();this.fetchQueue=[];this.refineQueue=[];
  this.visibleKeys.clear();this.desiredKeys.clear();
  if(keepModels){
   // Parsed geometry is shared between independent chunk arrivals. Do
   // not reserve any additional images or materials on this path.
   this.pruneResourceMap(this.modelResources,96*1024*1024,false);
   this.pruneResourceMap(this.materialResources,0,true);
   this.pruneResourceMap(this.textureResources,0,true);
  }else this.pruneResources(true);
  for (const geometry of this.proxyShapes?.values()||[]) geometry.dispose();
  for (const material of this.proxySurfaces?.values()||[])material.dispose();
  this.proxySurfaces?.clear();
  for(const slot of this.outlineSlots||[])slot.g.dispose();
  for(const slot of this.pairedSlots||[])slot.g.dispose();
  this.pairedSlots=null;this.pairedOutline?.dispose();this.pairedOutline=null;
  this.outlineSlots=null;this.loadingOutlines?.clear();
  this.proxyShapes?.clear(); this.proxyOutline?.dispose(); this.proxyOutline=null;
 }
 dispose(){this.disposed=true;this.arrivalArt?.close();this.pausedDecals?.clear();this.textureReadiness?.dispose();this.renderBatcher?.dispose();this.decodePool?.dispose();this.decalProjection?.dispose();this.clearExact();this.parent.remove(this.root)}
}

export{scenePosition,sceneQuaternion,authoredModelDefinition,shapeModelDefinition,externalModelBasisDefinition,modelQuaternion,proxyQuaternion,exactModelScale,exactModelPivotOffset,exactModelPlacementOffset,modelUnit,signedScale,horizontalSurfaceQuaternion,liquidVolume,liquidBasemapMaterial,liquidDepthMaterial,submergedByLiquid,nativeTreeDefinition,cutoutCropDefinition,textureReady,prepareRedChannelAlphaMap,materialTextureView,blockTilingValue,blockCellSpan,blockGridSize,blockUvCoordinates,wedgeUvCoordinates,createWedgeGeometry,installBlockUvAttributes,installBlockUvShader,liquidAppearance,foliageVisual,stablePaletteColor,materialFamily,completeModelUvs,ensureProjectedUv,finiteGeometry,geometryRangeBounds,containsBounds,guardedViewport,residentViewport,identityHash,physicalCreationOwnerId,physicalPaintSource,paintedMaterialProfile,composePaintedTexel};
