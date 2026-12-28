import {cameraWorldPerPixel} from './camera.js';
import {decodeCharacter,modelEligibility,modelAppearance,unitModelOrigin,unitModelAngle,unitFootprint,CharacterReservations,UNIT_MODEL_LIMITS,UNIT_MODEL_VERSION,UNIT_MODEL_VISIBILITY,UNIT_MODEL_MAP_VISIBILITY} from './character-data.js';
import {normalizeEffectAsset} from './effect-data.js';
import {UnitIdles} from './unit-idles.js';
import {attachmentTransforms,outfitRanges,bindOutfit} from './unit-surfaces.js';
import {ShaderChunk} from './vendor/three.module.min.js';
import {batchModelParts} from './asset-batching.js';

const fields=asset=>[...(asset.submeshes||[]).flatMap(m=>[m.diffuse,m.asg,m.normal]),asset.diffuse,asset.asg,asset.normal].filter(Boolean);
const owner=()=>({modelKeys:new Set(),materialKeys:new Set(),textureKeys:new Set()});
const tintFor=(T,visual)=>{const tint=new T.Color(visual.painted?visual.color||'#ffffff':'#ffffff');tint.scraplabPaintResolved=!!visual.painted;tint.scraplabPaintMode=visual.painted?'NATIVE_CHARACTER_DEFAULT':'NONE';return tint};

// Independent batch ownership: scenery's batcher must never extract/draw these.
export class UnitModelSystem{
 constructor(T,parent,notify=()=>{}){
  this.T=T;this.idles=new UnitIdles(this);this.parent=parent;this.notify=notify;this.root=new T.Group();this.root.name='saved-unit-native-idle-models';this.root.visible=false;parent.add(this.root);
  this.entries=new Map();this.presented=new Map();this.failures=new Map();this.definitions={};this.ready=false;this.loadingManifest=false;this.disposed=false;this.epoch=0;this.active=0;this.pending=[];this.revision=0;this.lastUpdate=-Infinity;this.lastFrame=0;this.hiddenAt=null;this.lastOptions={};this.lastUnits=[];
  this.frustum=new T.Frustum();this.projection=new T.Matrix4();this.sphere=new T.Sphere();this.dummy=new T.Object3D();this.uploadedTextures=new WeakSet();this.stats={loads:0,cacheHits:0,cancellations:0,published:0,staging:0,peakStaging:0,updateMs:0,animateMs:0,draws:0,instances:0,triangles:0,overBudget:0,firstModelMs:0,peakUploadBytes:0,peakUploadMs:0};
 }
 connect(assets){if(this.assets===assets)return;this.clear();this.failures.clear();this.idles.failures.clear();this.assets=assets;this.ready=false;this.epoch++;this.manifestController?.abort();this.loadingManifest=false}
 async initialize(){
  if(this.ready||this.loadingManifest||!this.assets?.ready||this.disposed||performance.now()<(this.manifestRetry||0))return;
  this.loadingManifest=true;const epoch=this.epoch,controller=new AbortController();this.manifestController=controller;
  try{const response=await fetch('api/unit-models/manifest',{signal:controller.signal});if(!response.ok)throw Error(`Character manifest (${response.status})`);const data=await response.json();if(!data.Success||data.Version!==UNIT_MODEL_VERSION)throw Error(data.Error||'Character catalog unavailable');if(this.disposed||epoch!==this.epoch)return;
   this.definitions=data.Definitions;this.resources=data.Resources;this.reservations=new CharacterReservations(this.resources);for(const [route,r] of Object.entries(this.resources))this.assets.resourceIdentities[route]=r.Identity;this.ready=true;this.error='';this.notify();
  }catch(error){if(epoch===this.epoch&&!controller.signal.aborted){this.error=error.message;this.manifestRetry=performance.now()+5000}}finally{if(epoch===this.epoch)this.loadingManifest=false}
 }
 update(units,options={}){
  const start=performance.now(),T=this.T;this.lastUnits=units;this.lastOptions=options;this.options=options;this.camera=options.camera;this.visible=!!options.visible&&!!(this.camera?.isPerspectiveCamera||this.camera?.isOrthographicCamera)&&!this.disposed;
  this.root.visible=this.visible;
  if(!this.visible){if(this.hiddenAt==null){this.idles.trim();this.idles.playing=0;this.hiddenAt=start;this.epoch++;this.manifestController?.abort();this.loadingManifest=false;this.pending=[];this.revision++;this.presented.clear();for(const entry of [...this.entries.values()])if(entry.prepared&&!entry.ready&&!entry.loading)this.release(entry)}this.stats.instances=this.stats.draws=this.stats.triangles=0;return}
  this.hiddenAt=null;this.initialize();if(!this.ready)return;
  const quality=options.quality||'HIGH';if(this.quality&&this.quality!==quality){this.clear();this.failures.clear()}this.quality=quality;this.limits=UNIT_MODEL_LIMITS[quality]||UNIT_MODEL_LIMITS.HIGH;
  this.camera.updateMatrixWorld();this.projection.copy(this.camera.projectionMatrix);this.projection.elements[0]/=UNIT_MODEL_VISIBILITY.frustumPadding;this.projection.elements[5]/=UNIT_MODEL_VISIBILITY.frustumPadding;this.frustum.setFromProjectionMatrix(this.projection.multiply(this.camera.matrixWorldInverse));
  const orthographic=!!this.camera.isOrthographicCamera,visibility=orthographic?UNIT_MODEL_MAP_VISIBILITY:UNIT_MODEL_VISIBILITY,candidates=[];this.stats.overBudget=0;
  for(const entity of units){const def=this.definitions[entity.uuid];if(!def?.Route||def.FallbackReason||entity.unit?.exactPosition===false)continue;
   const key=modelAppearance(entity,def),entry=this.entries.get(key),bounds=entry?.bounds;
   const height=bounds?bounds.max.y-bounds.min.y:Math.max(.5,def.Height*1.3);
   const extent=orthographic?(bounds?Math.max(bounds.max.x-bounds.min.x,bounds.max.z-bounds.min.z):Math.max(.5,def.Radius*2)):height;
   // The map's projected footprint is independent of position. Reject a
   // subpixel candidate before computing its world center and distance.
   // A retained model still needs the ordinary leave-grace test.
   const was=this.presented.get(entity.stableId);
   if(orthographic&&!was&&extent/(options.worldPerPixel||1)<visibility.preloadPixels)continue;
   const radius=bounds?bounds.getSize(this.extentScratch??=new T.Vector3()).length()*.5:Math.max(def.Radius*2,height);
   const origin=unitModelOrigin(entity),center=bounds?unitFootprint(entity,bounds,this.centerScratch??={}):null;
   this.sphere.center.set(origin.x+(center?.x??0),origin.y+(bounds?(bounds.min.y+bounds.max.y)*.5:height*.5),origin.z+(center?.z??0));this.sphere.radius=radius;
   const pixels=extent/cameraWorldPerPixel(this.camera,this.sphere.center,options.viewportHeight,options.worldPerPixel||1);
   const inside=this.frustum.intersectsSphere(this.sphere);
   if(!inside&&!was)continue;
   const distance=Math.max(0,(orthographic?Math.hypot(this.camera.position.x-this.sphere.center.x,this.camera.position.z-this.sphere.center.z):this.camera.position.distanceTo(this.sphere.center))-radius);
   const preload=inside&&(orthographic||distance<=UNIT_MODEL_VISIBILITY.preloadDistance)&&pixels>=visibility.preloadPixels;
   if(!preload&&!was)continue;
   let eligible=modelEligibility({distance,pixels,visible:inside,retained:!!was,orthographic});if(was&&!eligible){was.leavingAt??=start;eligible=start-was.leavingAt<UNIT_MODEL_VISIBILITY.leaveGraceMs}else if(was)was.leavingAt=null;
   if(!preload&&!eligible)continue;
   // Keep the selected visible character first. A preload that has no
   // visible instance must never deny a selected inspector preview.
   const selected=entity.stableId===options.selectedId;
   const priority=eligible?(selected?-1:was?0:1):selected?2:3;
   candidates.push({entity,def,key,distance,pixels,eligible,entry,priority});
  }
  candidates.sort((a,b)=>a.priority-b.priority||a.distance-b.distance||a.entity.stableId.localeCompare(b.entity.stableId));
  const wanted=new Map(),next=new Map();let instances=0,draws=0;const groups=new Set();
  for(const item of candidates){if(!wanted.has(item.key))wanted.set(item.key,item);const entry=item.entry;if(!item.eligible||!entry?.ready)continue;
   const extra=groups.has(item.key)?0:entry.parts.length;if(instances>=this.limits.instances||draws+extra>this.limits.draws){this.stats.overBudget++;continue}groups.add(item.key);draws+=extra;instances++;
   next.set(item.entity.stableId,{...item,started:this.presented.get(item.entity.stableId)?.started??start,leavingAt:this.presented.get(item.entity.stableId)?.leavingAt??null});entry.used=start;
  }
  for(const entry of this.entries.values()){entry.keptIdle=entry.idleIds;entry.idleIds=null}
  for(const item of next.values()){
   const entry=item.entry;
   const id=item.entity.stableId,was=entry.keptIdle?.has(id);
   if(item.distance<=(was?72:64)&&item.pixels>=(was?21:26))(entry.idleIds??=new Set()).add(id);
  }
  const portrait=options.portrait,def=portrait&&this.definitions[portrait.uuid];
  if(def?.Route&&!def.FallbackReason){
   const key=modelAppearance(portrait,def);
   if((wanted.get(key)?.priority??Infinity)>2)
    wanted.set(key,{key,def,entity:portrait,portraitOnly:true,priority:2});
  }
  this.wanted=wanted;const oldSignature=this.signature;this.signature=[...next.values()].map(x=>`${x.entity.stableId}:${x.key}:${x.entity.position.x},${x.entity.position.y},${x.entity.position.z},${unitModelAngle(x.entity)}`).join('|');this.presented=next;
  if(oldSignature!==this.signature)this.publishInstances();
  this.retireAt=Infinity;
  for(const entry of this.entries.values())if(!wanted.has(entry.key)&&!entry.loading){if(start-entry.used>10000)this.release(entry);else this.retireAt=Math.min(this.retireAt,entry.used+10001)}
  this.pending=[...wanted.values()].filter(x=>!this.entries.has(x.key)&&!this.failures.has(x.key));
  if(portrait)this.pending.sort((a,b)=>a.priority-b.priority);
  this.pump();this.lastUpdate=start;this.stats.updateMs=performance.now()-start;
 }
 attachment(item){if(!item.def.Attachments?.length)return null;return item.def.Attachments.find(x=>x.Kind==='SPINE'||x.Seed===item.entity.unit?.seedType)||null}
 route(route){return this.quality==='HIGH'?route:this.resources[route]?.LowRoute||route}
 visual(visual){return{...visual,diffuse:this.route(visual.diffuse),asg:this.route(visual.asg),normal:this.route(visual.normal),detailNormal:this.route(visual.detailNormal)}}
 pump(){
  if(!this.visible||!this.ready||this.disposed||!this.limits)return;
  while(this.active<this.limits.loads&&this.pending.length){const item=this.pending.shift();if(this.entries.has(item.key)||!this.wanted?.has(item.key))continue;
   const attachment=this.attachment(item);if(item.def.Attachments?.length&&!attachment){this.failures.set(item.key,'Saved crop appearance is unresolved');continue}
   const asset=attachment?normalizeEffectAsset(attachment.Asset):null;if(asset){asset.modelSpace='MESH_LOCAL';asset.submeshes=asset.submeshes.map(s=>this.visual(s))}const extra=asset?fields(asset):[],reservation={...item.def,Textures:item.def.Textures.map(r=>this.route(r))};
   let reserved=this.reservations.reserve(item.key,reservation,extra,this.limits);
   if(!reserved&&item.priority<2&&this.reservations.geometry+reservation.GeometryReservation+2*1048576>this.limits.geometry){
    this.idles.trim();reserved=this.reservations.reserve(item.key,reservation,extra,this.limits);
   }
   if(!reserved){
    const priority=e=>this.wanted.get(e.key)?.priority??4;
    const lower=[...this.entries.values()].filter(e=>!e.loading&&priority(e)>item.priority);
    lower.sort((a,b)=>priority(b)-priority(a)||a.used-b.used);
    for(const entry of lower){
     this.release(entry);
     reserved=this.reservations.reserve(item.key,reservation,extra,this.limits);
     if(reserved)break;
    }
    if(!reserved){this.stats.overBudget++;continue}
   }
   const entry={key:item.key,def:item.def,attachment,asset,owner:owner(),assets:this.assets,reservations:this.reservations,parts:[],ready:false,loading:true,used:performance.now(),requested:performance.now(),epoch:this.epoch};this.entries.set(item.key,entry);this.active++;this.stats.loads++;this.stats.staging++;this.stats.peakStaging=Math.max(this.stats.peakStaging,this.stats.staging);
   this.load(entry).catch(error=>{if(!this.disposed&&entry.epoch===this.epoch&&error.name!=='AbortError')this.failures.set(entry.key,error.message);this.release(entry)}).finally(()=>{entry.loading=false;this.active--;this.stats.staging--;if(this.visible)this.notify()});
  }
 }
 async load(entry){
  const T=this.T,assets=entry.assets,decoded=await assets.decodePool.load('character',entry.def.Route,async()=>{const response=await fetch(entry.def.Route);if(!response.ok)throw Error(`Native pose unavailable (${response.status})`);return decodeCharacter(await response.arrayBuffer())});
  this.check(entry);const {metadata,vertices,trim}=decoded;if(metadata.Id!==entry.def.Id)throw Error('Character pose identity mismatch');entry.bounds=new T.Box3(new T.Vector3(...metadata.Minimum),new T.Vector3(...metadata.Maximum));
  for(const {start,end,count} of outfitRanges(metadata.Parts,entry.def.Wardrobe)){
   const group=metadata.Parts.slice(start,end),p=group[0],visual=this.visual(p.Material);
   const loaded=await Promise.allSettled(group.map((part,i)=>{
    const index=start+i,v=this.visual(part.Material);
    const def={id:`character:${entry.def.Id}:${index}`,kind:'SHAPE_PART',family:'robots',diffuse:v.diffuse,asg:v.asg,normal:v.normal};
    return assets.acquireMaterial(def,{...v,index,normal:v.occlusionInNormalSlot?'':v.normal},tintFor(T,v),entry.owner);
   }));
   this.check(entry);
   for(const result of loaded)if(result.status==='rejected')throw result.reason;
   const surfaces=loaded.map(result=>result.value),material=surfaces[0];
   // Material sharing remains owned by the existing resource manager. Character
   // instances own only the geometry/reveal buffer and a disposable material clone.
   const clone=material.clone();clone.onBeforeCompile=material.onBeforeCompile;clone.customProgramCacheKey=material.customProgramCacheKey;clone.userData={...material.userData,scraplabOwnedTextures:[]};clone.side=visual.doubleSided?T.DoubleSide:T.FrontSide;
   if(visual.occlusionInNormalSlot&&visual.normal){clone.aoMap=await assets.acquireTexture(visual.normal,false,'repeat',entry.owner);this.check(entry);clone.aoMap.channel=0;clone.aoMapIntensity=1;}
   if(material.scraplabTextureDependencies)clone.scraplabTextureDependencies=material.scraplabTextureDependencies;
   installCharacterShader(clone,visual);bindOutfit(clone,surfaces,group.map(item=>item.Count));
   const geometry=new T.BufferGeometry(),interleaved=new T.InterleavedBuffer(vertices.subarray(p.Start*8,(p.Start+count)*8),8);
   geometry.setAttribute('position',new T.InterleavedBufferAttribute(interleaved,3,0));geometry.setAttribute('normal',new T.InterleavedBufferAttribute(interleaved,3,3));geometry.setAttribute('uv',new T.InterleavedBufferAttribute(interleaved,2,6));
   if(visual.trimMaterial){
    const second=new T.InterleavedBuffer(trim.subarray(p.TrimStart,p.TrimStart+p.Count*3),3);
    geometry.setAttribute('uv1',new T.InterleavedBufferAttribute(second,2,0));
    if(visual.vertexOcclusion)geometry.setAttribute('color',new T.InterleavedBufferAttribute(second,1,2));
   }
   geometry.computeBoundingBox();geometry.computeBoundingSphere();entry.parts.push({geometry,material:clone,count,start:p.Start,owned:true,local:new T.Matrix4()});
  }
  if(entry.attachment){
   const source=await assets.acquireModel(entry.asset,entry.owner);this.check(entry);const locals=attachmentTransforms(T,metadata,entry.attachment);
   // FBX geometry is still in native units; the effect declares quarter-metre scale.
   // Native crates alternate materials across many tiny FBX ranges. Group only
   // opaque ranges by their exact visual binding, retaining every triangle/UV.
   const groups=new Map();for(const part of source.parts){const visual=assets.visualFor(entry.asset,part),key=visual.renderMode==='OPAQUE'?JSON.stringify(visual):Symbol();if(!groups.has(key))groups.set(key,[]);groups.get(key).push(part)}
   const merged=[...groups.values()].flatMap(parts=>batchModelParts(T,parts,p=>assets.visualFor(entry.asset,p))),originals=new Set(source.parts.map(p=>p.geometry));entry.transientGeometry=new Set(merged.filter(p=>!originals.has(p.geometry)).map(p=>p.geometry));entry.attachmentSources=source.parts;
   for(const part of merged){const visual=part.resolvedVisual||assets.visualFor(entry.asset,part),tint=new T.Color().setRGB(...entry.attachment.Color.slice(0,3));tint.scraplabPaintResolved=true;tint.scraplabPaintMode='NATIVE_CHARACTER_DEFAULT';const material=await assets.acquireMaterial(entry.asset,visual,tint,entry.owner);this.check(entry);const clone=material.clone();clone.onBeforeCompile=material.onBeforeCompile;clone.customProgramCacheKey=material.customProgramCacheKey;clone.userData={...material.userData,scraplabOwnedTextures:[]};installCharacterShader(clone,{});entry.parts.push({geometry:part.view,material:clone,count:part.drawCount,owned:!originals.has(part.geometry),attachment:true,local:locals[0],locals})}
  }
  let bytes=(vertices.byteLength+(trim?.byteLength||0))*2;const buffers=new Set();for(const part of [...entry.parts.filter(p=>p.attachment),...(entry.attachmentSources||[])])for(const a of [...Object.values(part.geometry.attributes),part.geometry.index].filter(Boolean)){const array=a.isInterleavedBufferAttribute?a.data.array:a.array;if(!buffers.has(array)){buffers.add(array);bytes+=array.byteLength*2}}if(!entry.reservations.resize(entry.key,bytes,this.limits))throw Error('Character geometry budget exceeded');
  entry.baseBytes=bytes;entry.bodyVertices=vertices.length/8;
  // Character clones add an instance reveal attribute and a different paint
  // shader. Precompile the actual instanced variants before first presentation.
  // No visibility changes or instance buffers are needed to compile them.
  this.check(entry);
  if(assets.renderBatcher?.warmup)await assets.renderBatcher.warmup(entry.parts.map(({geometry,material})=>({
   geometry,material,isInstancedMesh:true,instanceColor:null,morphTexture:null
  })));
  // Queue GPU publication; one complete appearance per animation frame.
  this.check(entry);entry.uploads=[...new Set(entry.parts.flatMap(p=>['map','normalMap','specularMap','alphaMap','emissiveMap','aoMap'].map(k=>p.material[k]).filter(Boolean).concat(p.material.scraplabTextureDependencies||[])))];
  for(const part of entry.parts)if(part.attachment)for(const local of part.locals)entry.bounds.union(part.geometry.boundingBox.clone().applyMatrix4(local));
  entry.prepared=true;entry.loading=false;entry.used=performance.now();this.notify();
 }
 check(entry){if(this.disposed||entry.epoch!==this.epoch||this.assets!==entry.assets||!this.visible){this.stats.cancellations++;throw new DOMException('Character request superseded','AbortError')}}
 // The selection panel can request a still even when the map is far
 // above the character. Use the same bounded view as a future map instance.
 ensurePartMesh(part){
    const T=this.T;
    const copies=part.locals?.length||1,capacity=this.limits.instances*copies;
    if(!part.mesh){const mesh=new T.InstancedMesh(part.geometry,part.material,capacity);mesh.instanceMatrix.setUsage(T.DynamicDrawUsage);mesh.frustumCulled=false;mesh.castShadow=false;mesh.userData={unitModel:true,unitEntities:[]};part.mesh=mesh;mesh.count=0;mesh.visible=false;
     // A view owns its reveal attribute, including for shared attachment geometry.
     const geometry=new T.BufferGeometry();for(const [key,attribute] of Object.entries(part.geometry.attributes))geometry.setAttribute(key,attribute);if(part.geometry.index)geometry.setIndex(part.geometry.index);geometry.setDrawRange(part.geometry.drawRange.start,part.geometry.drawRange.count);geometry.boundingBox=part.geometry.boundingBox;geometry.boundingSphere=part.geometry.boundingSphere;geometry.setAttribute('unitReveal',new T.InstancedBufferAttribute(new Float32Array(capacity),1));geometry.attributes.unitReveal.array.fill(1);mesh.geometry=geometry;this.root.add(mesh)}
    return part.mesh;
 }
 portraitPart(entry,part){
  const mesh=this.ensurePartMesh(part);
  return entry.motion?.parts.find(p=>p.mesh===mesh)?.source||mesh.geometry;
 }
 portrait(entity){
  const def=this.definitions[entity.uuid];
  if(!this.ready||!this.visible)return this.error||!this.visible?false:null;
  if(!def?.Route||def.FallbackReason||!this.limits)return false;
  const key=modelAppearance(entity,def),entry=this.entries.get(key);
  if(entry?.ready)return entry;
  if(this.failures.has(key))return false;
  // An earlier request can still own a reservation while decoding. Its
  // completion wakes update() and lets the pending portrait claim space.
  return entry||this.pending.some(item=>item.key===key)||this.active&&this.wanted?.has(key)?null:false;
 }
 publishInstances(){
  const T=this.T;for(const entry of this.entries.values()){entry.items=[];for(const part of entry.parts)if(part.mesh){part.mesh.count=0;part.mesh.visible=false}}
  for(const item of this.presented.values())item.entry.items.push(item);
  let triangles=0;for(const entry of this.entries.values()){
   if(!entry.ready||!entry.items.length)continue;
   if(entry.attachment)entry.angles=entry.items.map(item=>unitModelAngle(item.entity));
   for(const part of entry.parts){
    const copies=part.locals?.length||1;
    this.ensurePartMesh(part);
    const mesh=part.mesh;mesh.count=entry.items.length*copies;mesh.visible=true;mesh.userData.unitEntities.length=mesh.count;
    const matrix=this.matrixScratch??=new T.Matrix4();
    entry.items.forEach((item,index)=>{
     const p=unitModelOrigin(item.entity);
     this.dummy.position.set(p.x,p.y,p.z);this.dummy.rotation.set(0,unitModelAngle(item.entity),0);this.dummy.updateMatrix();
     for(let k=0;k<copies;k++){
      mesh.setMatrixAt(index*copies+k,matrix.multiplyMatrices(this.dummy.matrix,part.locals?.[k]??part.local));
      mesh.userData.unitEntities[index*copies+k]=item.entity;
     }
    });
    mesh.boundingSphere=null;mesh.instanceMatrix.needsUpdate=true;triangles+=part.count/3*mesh.count;
   }
  }
  this.stats.instances=this.presented.size;this.stats.draws=[...this.entries.values()].reduce((n,e)=>n+(e.ready&&e.items.length?e.parts.length:0),0);this.stats.triangles=triangles;this.revision++;this.notify();
 }
 animate(now,reducedMotion){
  const start=performance.now();if(this.disposed)return false;
  if(!this.visible){if(this.hiddenAt!=null&&now-this.hiddenAt>10000&&this.entries.size)this.clear();return false}
  if(!this.ready){this.initialize();return false}
  const entry=[...this.entries.values()].find(e=>e.prepared&&!e.ready&&e.epoch===this.epoch);
  if(entry){let uploaded=0;const start=performance.now();while(entry.uploads.length){const texture=entry.uploads[0];if(this.uploadedTextures.has(texture)){entry.uploads.shift();continue}const bytes=(texture.image?.width||1)*(texture.image?.height||1)*4;if(uploaded&&uploaded+bytes>4*1048576)break;this.options.renderer?.initTexture(texture);entry.uploads.shift();this.uploadedTextures.add(texture);uploaded+=bytes;if(uploaded>=4*1048576)break;}this.stats.peakUploadBytes=Math.max(this.stats.peakUploadBytes,uploaded);this.stats.peakUploadMs=Math.max(this.stats.peakUploadMs,performance.now()-start);
   if(!entry.uploads.length){entry.ready=true;this.stats.published++;if(!this.stats.firstModelMs)this.stats.firstModelMs=performance.now()-entry.requested;this.update(this.lastUnits,this.lastOptions);this.notify()}}
  let transitioning=false;for(const value of this.entries.values())if(value.ready&&value.items?.length)for(const part of value.parts){const attribute=part.mesh?.geometry.attributes.unitReveal;if(!attribute)continue;let changed=false;value.items.forEach((item,index)=>{const alpha=reducedMotion?1:Math.min(1,(now-item.started)/160);const copies=part.locals?.length||1;if(attribute.array[index*copies]!==alpha){attribute.array.fill(alpha,index*copies,(index+1)*copies);changed=true}if(alpha<1)transitioning=true});if(changed)attribute.needsUpdate=true}
  if(transitioning){this.revision++;this.notify()}
  // A settled camera still retires resources after leaving their preload region.
  // Schedule by deadline so idle frames do not rescan the spatial candidate set.
  if(now>=this.retireAt||now-this.lastUpdate>200&&(this.pending.length||[...this.presented.values()].some(x=>x.leavingAt!=null)))this.update(this.lastUnits,this.lastOptions);
  this.idles.tick(now,reducedMotion);
  this.stats.animateMs=performance.now()-start;return transitioning;
 }
 marker(entity){const item=this.presented.get(entity.stableId);if(!item?.entry.ready)return null;const alpha=this.options.reducedMotion?1:Math.min(1,(performance.now()-item.started)/160),bounds=item.entry.bounds,center=unitFootprint(entity,bounds,this.centerScratch??={});return{scale:1-.4*alpha,height:unitModelOrigin(entity).y+bounds.max.y+.15,mapX:center.x,mapZ:center.minZ}}
 pickables(){if(!this.visible)return[];return[...this.entries.values()].flatMap(e=>e.parts.map(p=>p.mesh).filter(m=>m?.visible&&m.count))}
 release(entry){if(entry.released)return;entry.released=true;this.idles.drop(entry);const geometries=new Set(entry.transientGeometry||[]);for(const part of entry.parts){if(part.mesh){this.root.remove(part.mesh);part.mesh.dispose();part.mesh.geometry.dispose()}if(part.owned)geometries.add(part.geometry);part.material.dispose()}for(const geometry of geometries)geometry.dispose();entry.assets.releaseResources(entry.owner,{immediate:true});entry.reservations.release(entry.key);if(this.entries.get(entry.key)===entry)this.entries.delete(entry.key);let removed=false;for(const [id,item] of this.presented)if(item.key===entry.key){this.presented.delete(id);removed=true}if(removed){this.signature='';this.publishInstances()}this.revision++}
 clear(){this.epoch++;this.pending=[];this.wanted=null;this.presented.clear();for(const entry of [...this.entries.values()])if(!entry.loading)this.release(entry);this.signature='';this.stats.instances=this.stats.draws=this.stats.triangles=0;this.revision++}
 diagnostics(){return{...this.stats,ready:this.ready,error:this.error||'',visible:this.visible,resident:this.entries.size,pending:this.pending.length,active:this.active,geometryBytes:this.reservations?.geometry||0,textureBytes:this.reservations?.textures||0,peakGeometryBytes:this.reservations?.peakGeometry||0,peakTextureBytes:this.reservations?.peakTextures||0,fallbacks:Object.values(this.definitions).filter(d=>d.FallbackReason).map(d=>({name:d.Name,reason:d.FallbackReason})),failures:[...this.failures].map(([key,reason])=>({key,reason})),idles:this.idles.diagnostics(),facingKnown:[...this.presented.values()].filter(item=>Number.isFinite(item.entity.unit?.savedYaw)).length,pose:this.idles.playing?'INSTALLED IDLE LOOP':'NATIVE STATIC IDLE'}}
 dispose(){this.disposed=true;this.manifestController?.abort();this.clear();this.parent.remove(this.root)}
}

export function installCharacterShader(material,visual){
 const compile=material.onBeforeCompile.bind(material),key=material.customProgramCacheKey.bind(material);
 material.onBeforeCompile=shader=>{compile(shader);shader.vertexShader=shader.vertexShader.replace('#include <common>','#include <common>\nattribute float unitReveal; varying float vUnitReveal;').replace('#include <begin_vertex>','#include <begin_vertex>\nvUnitReveal=unitReveal;');shader.fragmentShader=shader.fragmentShader.replace('#include <common>','#include <common>\nvarying float vUnitReveal;').replace('#include <alphatest_fragment>','#include <alphatest_fragment>\nif(fract(dot(floor(gl_FragCoord.xy),vec2(0.754877666,0.569840296)))>=vUnitReveal)discard;');
  if(visual.gradient){
   const color=(v,fallback)=>Array.isArray(v)&&v.length>=3&&v.slice(0,3).every(Number.isFinite)?v.slice(0,3):fallback;
   // Characters without a declared gradient get a neutral hair ramp.
   shader.uniforms.unitHairStart={value:color(visual.gradientStart,[.018,.015,.014])};
   shader.uniforms.unitHairEnd={value:color(visual.gradientEnd,[.13,.105,.09])};
   shader.fragmentShader='uniform vec3 unitHairStart,unitHairEnd;\n'+shader.fragmentShader.replace('#include <map_fragment>',`
    float unitRamp=texture2D(map,vMapUv).r;
    unitRamp=unitRamp<=.0031308?unitRamp*12.92:1.055*pow(unitRamp,1./2.4)-.055;
    diffuseColor.rgb*=mix(unitHairStart,unitHairEnd,clamp(unitRamp,0.,1.));`);
  }
  // Native MatCap RGB is a lighting lookup, not an ordinary UV diffuse map.
  if(visual.matcap){shader.fragmentShader=shader.fragmentShader.replace('#include <map_fragment>',ShaderChunk.map_fragment).replace(/texture2D\(\s*map,\s*vMapUv\s*\)/g,'texture2D(map,normalize(vNormal).xy*0.495+0.5)');}
 };material.customProgramCacheKey=()=>`${key()}|character-pose-v2|${!!visual.matcap}|${!!visual.gradient}`;return material;
}
