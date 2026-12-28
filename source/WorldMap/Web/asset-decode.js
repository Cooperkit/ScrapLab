// Overlap bounded file I/O inside the workers: forwarding response bodies
// through a busy renderer delays their parsing. Each worker still parses one
// synchronous job at a time, and can service particle work while awaiting I/O.
// Only decoded typed arrays cross back to the renderer, without copying.
const HEAVY_LANE_BYTES=8*1024*1024;
export class AssetDecodePool{
 constructor({WorkerClass=globalThis.Worker,concurrency=globalThis.navigator?.hardwareConcurrency||2,timeoutMs=60000,
  fetchConcurrency=6,bufferBudget=64*1024*1024,retireDelay=4500}={}){
  this.WorkerClass=WorkerClass;// Use independent synchronous parsers on high-core-count machines. Split
  // the same total fetch queue and response buffer budget across all lanes.
  this.limit=Math.max(1,Math.min(concurrency>=12?4:2,concurrency-1));this.timeoutMs=timeoutMs;
  this.slots=[];this.queue=[];this.sequence=0;this.disposed=false;this.disabled=!WorkerClass;
  this.fetchLimit=Math.max(1,Math.min(8,fetchConcurrency));this.fileLimit=Math.ceil(this.fetchLimit/this.limit);this.bufferBudget=Math.max(1,Math.floor(bufferBudget/this.limit));this.jobs=new Map();
  this.retireDelay=retireDelay;this.reapTimer=null;this.idleAt=0;
  this.stats={completed:0,retired:0,created:0,fallbacks:0,decodeMs:0,peakQueued:0,fetches:0,fetchMs:0,fetchedBytes:0,peakBufferedBytes:0,peakFetches:0};
 }
 async load(kind,url,fallback,payload){
  if(this.disposed)throw new DOMException('Asset system disposed','AbortError');
  if(!this.disabled){
   try{return await new Promise((resolve,reject)=>{const job={id:++this.sequence,kind,payload,url:new URL(url,import.meta.url).href,resolve,reject};this.jobs.set(job.id,job);this.queue.push(job);this.trackQueued();this.pump()})}
   catch(error){if(this.disposed)throw error}
  }
  this.stats.fallbacks++;return fallback();
 }
 async run(kind,payload,fallback){
  if(this.disposed)throw new DOMException("Asset system disposed","AbortError");
  if(!this.disabled){try{return await new Promise((resolve,reject)=>{const job={id:++this.sequence,kind,payload,resolve,reject};this.jobs.set(job.id,job);this.queue.push(job);this.trackQueued();this.pump()})}catch(error){if(this.disposed)throw error}}
  this.stats.fallbacks++;return fallback();
 }
 trackQueued(){this.stats.peakQueued=Math.max(this.stats.peakQueued,this.queue.length)}
 finish(job,error,value){if(job.done)return;job.done=true;this.jobs.delete(job.id);clearTimeout(job.timer);if(error)job.reject(error);else job.resolve(value)}
 createSlot(){
  const worker=new this.WorkerClass(new URL('./asset-decode-worker.js',import.meta.url),{type:'module',name:'ScrapLab asset decode'});
  const slot={worker,jobs:new Map(),loads:0,runs:0,peakBufferedBytes:0,downloaded:0};this.slots.push(slot);this.stats.created++;
  worker.onmessage=({data})=>{
   const job=slot.jobs.get(data.id);if(!job)return;slot.jobs.delete(job.id);if(job.url)slot.loads--;else slot.runs--;
   this.stats.fetchMs+=data.fetchMs||0;this.stats.fetchedBytes+=data.fetchedBytes||0;
   slot.peakBufferedBytes=Math.max(slot.peakBufferedBytes,data.peakBufferedBytes||0);
   // Sum worker high-water marks: a conservative bound, not a simultaneous sample.
   this.stats.peakBufferedBytes=Math.max(this.stats.peakBufferedBytes,this.slots.reduce((n,s)=>n+s.peakBufferedBytes,0));
   if(job.url){
    slot.downloaded+=data.fetchedBytes||0;
    this.scheduleRetirement();
   }
   if(data.error)this.finish(job,Error(data.error));else{this.stats.completed++;this.stats.decodeMs+=data.decodeMs||0;this.finish(job,null,data.value)}this.pump();
  };
  worker.onerror=event=>{event.preventDefault?.();this.disable(Error(event.message||'Asset worker failed'))};
  worker.onmessageerror=()=>this.disable(Error('Asset worker transfer failed'));return slot;
 }
 // A large file burst can leave hundreds of MiB of parser, network and
 // runtime storage in otherwise idle workers. Keep short trips warm. CPU
 // tasks (e.g. particle sorting) do not extend the file inactivity timer.
 scheduleRetirement(){
  if(!this.retireDelay||this.disabled||this.disposed)return;
  this.idleAt=performance.now()+this.retireDelay;
  if(this.reapTimer===null&&this.slots.some(s=>s.downloaded>=HEAVY_LANE_BYTES))
   this.armRetirement(this.retireDelay);
 }
 retireIdle(){
  if(this.disposed||this.disabled||!this.slots.some(s=>s.downloaded>=HEAVY_LANE_BYTES))return;
  clearTimeout(this.reapTimer);
  this.idleAt=0;
  this.armRetirement(0);
 }
 armRetirement(ms){
  this.reapTimer=setTimeout(()=>{
   this.reapTimer=null;
   if(this.disabled||this.disposed)return;
   const left=this.idleAt-performance.now();
   if(left>0){this.armRetirement(Math.ceil(left));return}
   if(this.slots.some(s=>s.loads)||this.queue.length){
    this.armRetirement(this.retireDelay);return;
   }
   for(let i=this.slots.length-1;i>=0;i--){
    const s=this.slots[i];
    if(s.jobs.size||s.downloaded<HEAVY_LANE_BYTES)continue;
    this.slots.splice(i,1);
    s.worker.onmessage=s.worker.onerror=s.worker.onmessageerror=null;
    s.worker.terminate();this.stats.retired++;
   }
   if(this.slots.some(s=>s.downloaded>=HEAVY_LANE_BYTES))this.armRetirement(this.retireDelay);
  },ms);
  this.reapTimer.unref?.();
 }
 pump(){
  if(this.disposed||this.disabled)return;
  while(this.queue.length){
   const fileJobs=this.slots.reduce((n,s)=>n+s.loads,0);
   // A queued file cannot block CPU-only work while all file lanes await I/O.
   const index=this.queue.findIndex(job=>job.url?fileJobs<this.fetchLimit:this.slots.length<this.limit||this.slots.some(s=>!s.runs));if(index<0)break;
   const job=this.queue.splice(index,1)[0];let slot=this.slots.filter(s=>job.url?s.loads<this.fileLimit:!s.runs).sort((a,b)=>a.jobs.size-b.jobs.size)[0];
   try{
    if(this.slots.length<this.limit&&(!slot||slot.jobs.size))slot=this.createSlot();
    if(!slot)break;slot.jobs.set(job.id,job);if(job.url)slot.loads++;else slot.runs++;
    job.timer=setTimeout(()=>this.disable(Error('Asset worker timed out')),this.timeoutMs);
    if(job.url){this.stats.fetches++;this.stats.peakFetches=Math.max(this.stats.peakFetches,fileJobs+1)}
    slot.worker.postMessage({id:job.id,kind:job.kind,url:job.url,payload:job.payload,bufferBudget:this.bufferBudget});
   }catch(error){this.disable(error);return}
  }
 }
 disable(error){clearTimeout(this.reapTimer);this.reapTimer=null;this.disabled=true;for(const s of this.slots)s.worker.terminate();this.slots=[];for(const job of this.jobs.values())this.finish(job,error);this.jobs.clear();this.queue=[]}
 diagnostics(){return {...this.stats,workers:this.slots.length,active:this.slots.filter(s=>s.jobs.size).length,queued:this.queue.length,fetching:this.slots.reduce((n,s)=>n+s.loads,0),workerBufferBudget:this.bufferBudget,disabled:this.disabled}}
 dispose(){this.disposed=true;this.disable(new DOMException('Asset system disposed','AbortError'))}
}

// Terrain and water borrow the live generation's decode pool. A snapshot
// can replace the assets while retaining its terrain. In that case the
// still-live canvas request is allowed to finish with the original loader.
export async function loadCanvasTga(system,route){
 const pool=system.decodePool,fallback=()=>system.tga.loadAsync(route);
 if(!pool||pool.disposed)return fallback();
 try{
  const data=await pool.load('tga-canvas',route,fallback);
  return data.isTexture?data:decodedTexture(system.THREE,data);
 }catch(error){
  if(pool.disposed&&!system.disposed&&!system.closeDisposed)return fallback();
  throw error;
 }
}

export function decodedTexture(T,data){
 const texture=new T.DataTexture(data.data,data.width,data.height,data.singleGloss?T.RedFormat:data.gloss?T.RGFormat:undefined);
 if(data.gloss)texture.userData.scraplabGlossRG=true;
 // Match DataTextureLoader defaults as well as TGALoader's parsed flags.
 texture.wrapS=texture.wrapT=T.ClampToEdgeWrapping;texture.magFilter=T.LinearFilter;
 texture.minFilter=data.minFilter??T.LinearFilter;texture.flipY=data.flipY??false;
 if(data.nativeRows)texture.userData.scraplabNativeRows=true;
 if(data.redMask)texture.userData.scraplabRedMaskReady=true;
 texture.generateMipmaps=data.generateMipmaps??false;texture.needsUpdate=true;return texture;
}
export function decodedModel(T,meshes){
 const group=new T.Group();
 const attribute=a=>{const out=new T.BufferAttribute(a.array,a.itemSize,a.normalized);out.name=a.name;out.gpuType=a.gpuType;return out};
 for(const data of meshes){
  const geometry=new T.BufferGeometry();geometry.name=data.geometryName;
  for(const [key,a] of Object.entries(data.attributes))geometry.setAttribute(key,attribute(a));
  if(data.index)geometry.setIndex(attribute(data.index));geometry.groups=data.groups;
  geometry.morphAttributes=Object.fromEntries(Object.entries(data.morphAttributes).map(([key,attrs])=>[key,attrs.map(attribute)]));geometry.morphTargetsRelative=data.morphTargetsRelative;
  const materials=data.materials.map(m=>{const material=new T.MeshBasicMaterial();material.name=m.name;return material});
  const mesh=new T.Mesh(geometry,materials.length===1?materials[0]:materials);mesh.name=data.name;
  mesh.matrixAutoUpdate=false;mesh.matrix.fromArray(data.matrix);group.add(mesh);
 }
 return group;
}
