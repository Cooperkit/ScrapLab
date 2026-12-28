// Exact image uploads are shared across refinement lanes and complete before
// publication. This queue owns no textures; material/chunk owners retain them.
import {nativeBacking} from './tga-source.js';
const samplerKey=t=>[t.wrapS,t.wrapT,t.wrapR||0,t.magFilter,t.minFilter,t.anisotropy,t.internalFormat,t.format,t.type,t.generateMipmaps,t.premultiplyAlpha,t.flipY,t.unpackAlignment,t.colorSpace].join(',');
const textureBytes=t=>nativeBacking(t.image)?.bytes||t.image?.data?.byteLength||Math.max(1,t.image?.width||1)*Math.max(1,t.image?.height||1)*4;
const renderMaterials=mesh=>Array.isArray(mesh.material)?mesh.geometry?.groups?mesh.geometry.groups.map(group=>mesh.material[group.materialIndex]):mesh.material:[mesh.material];
// A fragmented model can have thousands of draw ranges but only a few
// materials. Enumerate dependencies once per distinct material in this
// synchronous selection. Do not cache mutable uniforms across publications.
export function materialTextures(renderer,meshes,owners=null){
 const textures=new Set(),seen=new Map();
 for(const mesh of meshes)for(const material of renderMaterials(mesh)){
  if(!material||material.visible===false)continue;
  let list=seen.get(material);
  if(!list){
   list=[];seen.set(material,list);
   const add=value=>{
    if(value?.isTexture&&!value.isRenderTargetTexture){
     textures.add(value);if(owners&&!list.includes(value))list.push(value);
    }else if(Array.isArray(value))for(const item of value)add(item);
   };
   // The installed Basic/Phong shader contract only adds detail maps.
   // Read its live bindings directly instead of allocating arrays for
   // every Three property and built-in uniform on each streamed part.
   if(material.scraplabTextureLayout && material.onBeforeCompile===material.scraplabTextureLayout && !material.uniforms){
    add(material.map);add(material.alphaMap);add(material.normalMap);add(material.specularMap);
    add(material.aoMap);add(material.lightMap);add(material.envMap);add(material.emissiveMap);
    add(material.bumpMap);add(material.displacementMap);add(material.scraplabTextureDependencies);
   }else{
    for(const value of Object.values(material))if(value?.isTexture)add(value);
    add(material.scraplabTextureDependencies);
    for(const uniforms of [material.uniforms,renderer?.properties?.get(material)?.uniforms])
     for(const uniform of Object.values(uniforms||{}))add(uniform?.value);
   }
  }
  if(owners)for(const texture of list){
   let targets=owners.get(texture);
   if(!targets)owners.set(texture,targets=new Set());
   targets.add(mesh);
  }
 }
 return [...textures];
}

// Use the renderer's object-sphere culling rules before staged meshes have a
// parent. Cached spheres are the same bounds Three would compute on first use.
// Unknown camera/geometry contexts keep the original lazy upload path.
export function stagedMeshVisibility(T,meshes,parent,getCamera,applyVisibility=()=>{}){
 const frustum=new T.Frustum(),projection=new T.Matrix4(),world=new T.Matrix4();
 const select=()=>{
  const camera=getCamera(),reasons=select.reasons={ancestor:0,layer:0,object:0,material:0,frustum:0,unknown:0};
  if(!camera?.projectionMatrix?.isMatrix4||!camera?.matrixWorldInverse?.isMatrix4||!camera?.layers||!parent?.matrixWorld?.isMatrix4){reasons.unknown=meshes.length;return null}
  for(let p=parent;p;p=p.parent)if(p.visible===false){reasons.ancestor=meshes.length;return[]}
  camera.updateWorldMatrix?.(true,false);parent.updateWorldMatrix?.(true,false);
  projection.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);
  frustum.setFromProjectionMatrix(projection,camera.coordinateSystem??T.WebGLCoordinateSystem,camera.reversedDepth);
  const eligible=[];
  for(const mesh of meshes){
   applyVisibility(mesh);
   if(mesh.visible===false){reasons.object++;continue}
   if(!mesh.layers?.test(camera.layers)){reasons.layer++;continue}
   if(!renderMaterials(mesh).some(m=>m&&m.visible!==false)){reasons.material++;continue}
   if(mesh.frustumCulled===false){eligible.push(mesh);continue}
   if(!mesh.geometry||!mesh.matrix?.isMatrix4){reasons.unknown++;return null}
   if(mesh.matrixAutoUpdate)mesh.updateMatrix();
   if(mesh.matrixWorldAutoUpdate===false)world.copy(mesh.matrixWorld);else world.multiplyMatrices(parent.matrixWorld,mesh.matrix);
   let sphere;
   if(mesh.boundingSphere!==undefined){if(mesh.boundingSphere===null)mesh.computeBoundingSphere();sphere=mesh.boundingSphere}
   else{if(mesh.geometry.boundingSphere===null)mesh.geometry.computeBoundingSphere();sphere=mesh.geometry.boundingSphere}
   if(!sphere){reasons.unknown++;return null}
   if(frustum.intersectsObject({boundingSphere:sphere,matrixWorld:world}))eligible.push(mesh);else reasons.frustum++;
  }
  return eligible;
 };
 return select;
}

export class TextureReadinessQueue{
 constructor({workMs=4,prefetchLimit=0,prefetchView,protectedSources,byteBudget=8*1024*1024,now=()=>performance.now(),requestFrame=callback=>requestAnimationFrame(callback),cancelFrame=id=>cancelAnimationFrame(id)}={}){
  this.prefetchView=prefetchView;this.protectedSources=protectedSources;
  this.previews=new Map();this.nearby=new Map();this.speculativeBytes=0;this.prefetchLimit=prefetchLimit;
  this.workMs=workMs;this.byteBudget=byteBudget;this.now=now;this.requestFrame=requestFrame;this.cancelFrame=cancelFrame;
  this.requests=new Set();this.jobs=new Map();this.known=new Map();this.sources=new WeakMap();this.epoch=0;this.sequence=0;this.disposed=false;this.frame=null;
  this.stats={bands:0,bandMs:0,peakBandMs:0,discardedTransfers:0,transferFallbacks:0,stagedUploads:0,retiredHints:0,retiredHintBytes:0,prefetched:0,prefetchedBytes:0,peakSpeculativeBytes:0,prefetchSkipped:0,prefetchFailures:0,requests:0,uploads:0,cachedBindings:0,bytes:0,uploadMs:0,peakUploadMs:0,peakSliceMs:0,peakSliceBytes:0,cancellations:0,failures:0,contextResets:0,stagedMeshes:0,eligibleMeshes:0,frustumRejectedMeshes:0,visibilityRejectedMeshes:0};
 }
 setRenderer(renderer){
  if(this.renderer===renderer){if(renderer&&this.properties!==renderer.properties){this.properties=renderer.properties;this.resetContext()}return}
  for(const request of [...this.requests])this.finish(request,false);
  this.renderer?.domElement?.removeEventListener?.('webglcontextlost',this.onLost);
  this.renderer?.domElement?.removeEventListener?.('webglcontextrestored',this.onRestored);
  this.clearKnown();this.renderer=renderer;this.properties=renderer?.properties;this.epoch++;
  this.onLost=()=>{this.resetContext();this.schedule()};
  this.onRestored=()=>{this.properties=renderer.properties;this.resetContext();this.schedule()};
  renderer?.domElement?.addEventListener?.('webglcontextlost',this.onLost);
  renderer?.domElement?.addEventListener?.('webglcontextrestored',this.onRestored);
 }
 clearKnown(){this.discardTransfer();this.clearNearby();for(const record of this.previews.values())this.releaseCredit(record);this.speculativeBytes=0;for(const [texture,entry] of this.known)texture.removeEventListener?.('dispose',entry.listener);this.known.clear();this.sources=new WeakMap()}
 resetContext(){this.epoch++;this.stats.contextResets++;this.clearKnown();for(const request of this.requests)for(const texture of request.textures)if(request.textureRequired(texture))this.enqueue(texture,request)}
 lost(){return !!this.renderer?.getContext?.()?.isContextLost?.()}
 ready(texture){const p=this.renderer.properties.get(texture);return texture.version<=0||!!p.__webglTexture&&p.__version===texture.version}
 forget(texture){const entry=this.known.get(texture);if(!entry)return;texture.removeEventListener?.('dispose',entry.listener);entry.record.textures.delete(texture);if(!entry.record.textures.size){this.releaseCredit(entry.record);if(entry.keys.get(entry.key)===entry.record)entry.keys.delete(entry.key)}this.known.delete(texture)}
 remember(texture){
  const p=this.renderer.properties.get(texture);if(!p.__webglTexture||p.__version!==texture.version)return;
  const source=texture.source,key=samplerKey(texture),old=this.known.get(texture);
  if(old?.key===key&&old.record.handle===p.__webglTexture&&old.record.version===source.version)return;
  this.forget(texture);let keys=this.sources.get(source);if(!keys)this.sources.set(source,keys=new Map());
  let record=keys.get(key);if(!record||record.handle!==p.__webglTexture)keys.set(key,record={handle:p.__webglTexture,version:source.version,textures:new Set()});
  record.version=source.version;record.textures.add(texture);
  const listener=()=>this.forget(texture);texture.addEventListener?.('dispose',listener);this.known.set(texture,{keys,key,record,listener});
 }
 cachedSource(texture){
  const record=this.sources.get(texture.source)?.get(samplerKey(texture));
  return !!record&&record.textures.size>0&&record.version===texture.source.version&&this.renderer.properties.get(texture.source).__version===texture.source.version;
 }
 // The pinned renderer can fill one private texture across frames before
 // the normal first binding. A different sampler, source mutation, disposal
 // or context reset cancels the reservation. No live mesh sees the handle.
 discardTransfer(){
  const item=this.transfer;if(!item)return;
  this.transfer=null;
  item.texture.removeEventListener('dispose',item.cancel);
  item.job.dispose();
  if(!item.job.taken)this.stats.discardedTransfers++;
 }
 advanceTransfer(texture,bytes){
  if(bytes<=this.byteBudget||!this.renderer.scraplabStageTexture||!texture.userData?.scraplabNativeRows)return null;
  const key=samplerKey(texture);
  if(this.transfer&&(this.transfer.texture!==texture||this.transfer.key!==key||!this.transfer.job.valid(texture)))this.discardTransfer();
  try{
   const start=this.now();
   if(!this.transfer){
    const job=this.renderer.scraplabStageTexture(texture);
    if(!job)return null;
    const cancel=()=>this.discardTransfer();
    this.transfer={texture,key,job,cancel};
    texture.addEventListener('dispose',cancel);
   }
   const part=this.transfer;
   part.bytes=part.job.advance(this.byteBudget);
   if(this.transfer!==part)return null;
   const elapsed=this.now()-start;
   this.stats.bandMs+=elapsed;
   this.stats.peakBandMs=Math.max(this.stats.peakBandMs,elapsed);
   this.stats.bands++;
   return part;
  }catch{
   this.discardTransfer();
   this.stats.transferFallbacks++;
   return null;
  }
 }
 bind(texture,part=null){
  const cached=this.cachedSource(texture),before=this.now();
  if(part){
   try{
    if(!cached&&part.job.valid(texture)&&part.key===samplerKey(texture)){
     part.job.publish(this.renderer,texture);
     if(part.job.taken)this.stats.stagedUploads++;
    }else this.renderer.initTexture(texture);
   }finally{this.discardTransfer()}
  }else this.renderer.initTexture(texture);
  const ms=this.now()-before;
  this.remember(texture);
  const record=this.known.get(texture)?.record;
  if(record?.preview&&record.preview.view!==texture)this.releaseCredit(record);
  if(cached)this.stats.cachedBindings++;else{this.stats.uploads++;this.stats.bytes+=textureBytes(texture);this.stats.uploadMs+=ms;this.stats.peakUploadMs=Math.max(this.stats.peakUploadMs,ms)}
  return cached?0:textureBytes(texture);
 }
 // Staged objects outside the frustum can reach a draw on the next camera
 // change without another refinement. Opportunistically bind their decoded
 // maps, behind all visible requests. Neither publication nor visibility ever
 // waits on this path. Each source/sampler gets charged once, including mips.
 prefetch(renderer,textures,owner){
  if(!this.prefetchLimit||this.disposed||!renderer?.initTexture||!renderer.properties)return;
  this.setRenderer(renderer);
  for(const texture of textures){
   if(!texture?.isTexture||texture.isRenderTargetTexture||this.ready(texture)||this.jobs.has(texture))continue;
   if(this.previews.size&&this.sources.get(texture.source)?.get(samplerKey(texture))?.preview&&this.cachedSource(texture))continue;
   const old=this.nearby.get(texture);
   if(old){
    if(!old.owner.current()||owner.priority()<old.owner.priority())old.owner=owner;
    continue;
   }
   const cancel=()=>this.cancelNearby(texture);
   texture.addEventListener?.('dispose',cancel);
   this.nearby.set(texture,{texture,owner,cancel});
  }
  this.schedule();
 }
 cancelNearby(texture){
  const entry=this.nearby.get(texture);
  if(entry){texture.removeEventListener?.('dispose',entry.cancel);this.nearby.delete(texture)}
 }
 clearNearby(){for(const texture of this.nearby.keys())this.cancelNearby(texture)}
 releaseCredit(record){
  if(!record?.prefetchBytes)return;
  this.speculativeBytes-=record.prefetchBytes;record.prefetchBytes=0;
  if(record.preview){
   const {view,original,cancel}=record.preview;
   record.preview=null;this.previews.delete(record.handle);
   original.removeEventListener('dispose',cancel);
   this.forget(view);view.dispose();
  }
 }
 // Only private views are disposable hints. Three r185 reference-counts
 // source/sampler handles. Disposing this extra view never disposes a mesh's
 // own texture and never touches decoded pixels. A first draw or visible
 // request takes over the handle. Under pressure, release old regions first.
 holdPreview(record,view,original){
  const cancel=()=>this.releaseCredit(record);
  record.preview={view,original,cancel};
  this.previews.set(record.handle,record);
  original.addEventListener('dispose',cancel);
 }
 makeRoom(cost,protectedIds){
  for(const record of this.previews.values()){
   if(this.speculativeBytes+cost<=this.prefetchLimit)break;
   if(protectedIds.has(record.preview.original.source.id))continue;
   this.stats.retiredHints++;this.stats.retiredHintBytes+=record.prefetchBytes;
   this.releaseCredit(record);
  }
 }
 // Once a prefetched binding is in an actual draw it belongs to the normal
 // GPU working set. Read the completed list sparingly, only while more hints
 // could benefit. Renderer lists are optional and never retained.
 noteDraws(scene,time){
  if(!this.speculativeBytes||!this.nearby.size||time<this.nextCheck)return;
  this.nextCheck=time+150;
  const lists=this.renderer?.renderLists?.get?.(scene,0);
  if(!lists)return;
  for(const list of [lists.opaque,lists.transparent])if(list)for(let i=0;i<list.length;i++){
   const m=list[i].material;
   this.noteBinding(m.map);this.noteBinding(m.alphaMap);
   this.noteBinding(m.specularMap);this.noteBinding(m.normalMap);
   if(m.scraplabTextureDependencies)for(const t of m.scraplabTextureDependencies)this.noteBinding(t);
  }
 }
 noteBinding(t){
  if(!t)return;
  const entry=this.known.get(t);
  if(entry)this.releaseCredit(entry.record);
  else if(this.previews.size&&this.sources.has(t.source)){
   const p=this.renderer.properties.get(t);
   if(p.__webglTexture&&p.__version===t.version)this.releaseCredit(this.previews.get(p.__webglTexture));
  }
 }
 drainNearby(started,bytes,uploads){
  // No full-queue sort and no texture allocations here. A disposed or
  // withdrawn owner just loses its hint. Normal first-use still works.
  const epoch=this.epoch;let protectedIds;
  for(const [texture,job] of this.nearby){
   if(this.now()-started>=Math.min(this.workMs,2)||this.lost()||this.epoch!==epoch)break;
   if(!job.owner.current()||this.ready(texture)){this.cancelNearby(texture);continue}
   const estimate=this.cachedSource(texture)?0:textureBytes(texture);
   const cost=texture.generateMipmaps?Math.ceil(estimate*4/3):estimate;
   if(uploads&&bytes+estimate>this.byteBudget)break;
   if(!estimate&&this.sources.get(texture.source)?.get(samplerKey(texture))?.preview){this.cancelNearby(texture);continue}
   if(cost<=this.prefetchLimit&&this.speculativeBytes+cost>this.prefetchLimit&&this.previews.size&&this.protectedSources)
    this.makeRoom(cost,protectedIds??=this.protectedSources());
   if(this.speculativeBytes+cost>this.prefetchLimit){this.cancelNearby(texture);this.stats.prefetchSkipped++;continue}
   const part=this.advanceTransfer(texture,estimate);
   if(part&&!part.job.done){bytes+=part.bytes;break}
   this.cancelNearby(texture);
   let view=null;
   try{
    view=estimate?this.prefetchView?.(texture):null;
    const target=view||texture,size=this.bind(target,part),record=this.known.get(target)?.record;
    if(this.lost()||this.epoch!==epoch)break;
    if(size&&record){
     if(view){this.holdPreview(record,view,texture);view=null}
     bytes+=part?.bytes??size;uploads++;
     if(!record.prefetchBytes){record.prefetchBytes=cost;this.speculativeBytes+=cost}
     this.stats.prefetchedBytes+=size;this.stats.prefetched++;
     this.stats.peakSpeculativeBytes=Math.max(this.stats.peakSpeculativeBytes,this.speculativeBytes);
    }
   }catch{this.stats.prefetchFailures++}
   finally{if(view){this.forget(view);view.dispose()}}
   if(bytes>=this.byteBudget)break;
  }
  return bytes;
 }
 prepare(renderer,textures,{current=()=>true,required=()=>true,textureRequired=()=>true,priority=()=>0}={}){
  if(this.disposed||!current())return Promise.resolve(false);
  if(!required())return Promise.resolve(true);
  if(!renderer?.initTexture||!renderer.properties)return Promise.resolve(true);
  this.setRenderer(renderer);this.stats.requests++;
  const unique=[...new Set(textures)].filter(t=>t?.isTexture&&!t.isRenderTargetTexture),pending=[],epoch=this.epoch;
  if(!unique.length)return Promise.resolve(current());
  // Already uploaded views and identical source/sampler bindings are immediate.
  // UV-only views must not each acquire a new animation-frame delay.
  if(!this.lost())for(const texture of unique){if(!textureRequired(texture))continue;this.cancelNearby(texture);if(this.ready(texture)){this.remember(texture);this.releaseCredit(this.known.get(texture)?.record);continue}if(this.cachedSource(texture)){this.bind(texture);continue}pending.push(texture)}
  else pending.push(...unique.filter(textureRequired));
  if(this.lost()||epoch!==this.epoch){pending.length=0;pending.push(...unique.filter(textureRequired))}
  if(!pending.length)return Promise.resolve(current());
  return new Promise((resolve,reject)=>{const request={textures:unique,current,required,textureRequired,priority,resolve,reject,done:false};this.requests.add(request);for(const texture of pending)this.enqueue(texture,request);this.schedule()});
 }
 enqueue(texture,request){let job=this.jobs.get(texture);if(!job)this.jobs.set(texture,job={texture,requests:new Set(),sequence:++this.sequence});job.requests.add(request)}
 finish(request,value,error){
  if(request.done)return;request.done=true;this.requests.delete(request);
  for(const [texture,job] of this.jobs){job.requests.delete(request);if(!job.requests.size)this.jobs.delete(texture)}
  if(error){this.stats.failures++;request.reject(error)}else{if(!value)this.stats.cancellations++;request.resolve(value)}
 }
 complete(request){
  if(request.done)return;if(!request.current()){this.finish(request,false);return}if(!request.required()){this.finish(request,true);return}if(this.lost())return;
  let pending=false;for(const texture of request.textures)if(request.textureRequired(texture)&&!this.ready(texture)){this.enqueue(texture,request);pending=true}
  if(!pending)this.finish(request,true);
 }
 schedule(){if(this.disposed||this.frame!==null||!this.requests.size&&!this.nearby.size)return;this.frame=this.requestFrame(()=>{this.frame=null;this.drain()})}
 drain(){
  if(this.disposed)return;this.setRenderer(this.renderer);
  for(const request of [...this.requests])if(!request.current())this.finish(request,false);else if(!request.required())this.finish(request,true);
  if(this.lost()){this.schedule();return}
  const started=this.now(),epoch=this.epoch;let bytes=0,uploads=0,processed=0;
  const ordered=[...this.jobs.values()].sort((a,b)=>Math.min(...[...a.requests].map(r=>r.priority()))-Math.min(...[...b.requests].map(r=>r.priority()))||a.sequence-b.sequence);
  for(const job of ordered){
   if(!this.jobs.has(job.texture))continue;
   for(const request of [...job.requests])if(!request.current())this.finish(request,false);else if(!request.required())this.finish(request,true);else if(!request.textureRequired(job.texture)){job.requests.delete(request);if(!job.requests.size)this.jobs.delete(job.texture);this.complete(request)}
   if(!job.requests.size)continue;
   const texture=job.texture,ready=this.ready(texture),cached=ready||this.cachedSource(texture),estimate=cached?0:textureBytes(texture);
   if(processed>0&&this.now()-started>=this.workMs||uploads>0&&bytes+estimate>this.byteBudget)break;
   try{
    const part=this.advanceTransfer(texture,estimate);
    if(part&&!part.job.done){bytes+=part.bytes;break}
    const charged=ready?0:this.bind(texture,part);if(ready)this.remember(texture);
    if(this.lost()||epoch!==this.epoch)break;
    if(charged){bytes+=part?.bytes??charged;uploads++}
    this.jobs.delete(texture);for(const request of [...job.requests])this.complete(request);
   }catch(error){for(const request of [...job.requests])this.finish(request,false,error)}
   processed++;
   if(uploads>0&&bytes>=this.byteBudget)break;
  }
  if(!this.requests.size&&this.nearby.size&&bytes<this.byteBudget)bytes=this.drainNearby(started,bytes,uploads);
  if(this.transfer&&!this.jobs.has(this.transfer.texture)&&!this.nearby.has(this.transfer.texture))this.discardTransfer();
  this.stats.peakSliceMs=Math.max(this.stats.peakSliceMs,this.now()-started);this.stats.peakSliceBytes=Math.max(this.stats.peakSliceBytes,bytes);this.schedule();
 }
 diagnostics(){return{...this.stats,pendingRequests:this.requests.size,pendingTextures:this.jobs.size,nearby:this.nearby.size,speculativeBytes:this.speculativeBytes,prefetchLimit:this.prefetchLimit,workMs:this.workMs,byteBudget:this.byteBudget}}
 dispose(){if(this.disposed)return;this.disposed=true;if(this.frame!==null)this.cancelFrame(this.frame);this.frame=null;for(const request of [...this.requests])this.finish(request,false);this.setRenderer(null);this.clearKnown()}
}
