import {coveragePatch,packReceivers,geometryInputs,sameInputs,geometryBytes,packGeometry,unpackResult} from './decal-projection-data.js';

const MAX_BYTES=128*1048576;
const itemInputs=i=>[i.stableId,i.definitionId,i.color,i.position?.x,i.position?.y,i.position?.z,i.rotation?.x,i.rotation?.y,i.rotation?.z,i.rotation?.w,i.scale?.x,i.scale?.y,i.scale?.z];
const materialInputs=m=>[m.id,m.side,m.alphaTest,m.map?.channel,m.alphaMap?.channel];
export class DecalProjectionPool{
 constructor(T,project,{workerFactory,bytes=MAX_BYTES,timeout=30000}={}){
  this.T=T;this.project=project;this.bytes=bytes;this.timeout=timeout;this.workerFactory=workerFactory;this.queue=[];this.active=null;this.worker=null;this.disabled=false;this.disposed=false;
  this.geometries=new WeakMap();this.resident=new Set();this.nextGeometry=0;this.nextJob=0;
  this.stats={jobs:0,completed:0,cancelled:0,fallbacks:0,failures:0,uploadedBytes:0,workerBytes:0,peakWorkerBytes:0,peakQueue:0,projectionMs:0,prepareMs:0,error:''};
 }
 diagnostics(){return{...this.stats,active:!!this.active,queued:this.queue.length,available:!this.disabled,byteLimit:this.bytes}}
 ensure(){
  if(this.worker)return true;if(this.disabled||this.disposed)return false;
  try{
   if(!this.workerFactory&&typeof Worker!=='function'){this.disabled=true;return false}
   const worker=this.workerFactory?this.workerFactory():new Worker(new URL('./decal-projection-worker.js',import.meta.url),{type:'module'});
   worker.onmessage=event=>{if(this.worker===worker)this.complete(event.data)};worker.onerror=event=>{event.preventDefault?.();if(this.worker===worker)this.fail(new Error(event.message||'Decal worker failed'))};worker.onmessageerror=()=>{if(this.worker===worker)this.fail(new Error('Decal worker response could not be decoded'))};this.worker=worker;return true;
  }catch(error){this.disabled=true;this.stats.error=String(error.message||error);return false}
 }
 run(items,definitions,receivers,heightScale=1,cancelled=()=>false){
  if(this.disposed||cancelled())return Promise.resolve(null);
  this.ensure();
  return new Promise((resolve,reject)=>{this.queue.push({id:++this.nextJob,items,definitions,receivers,heightScale,cancelled,resolve,reject});this.stats.jobs++;this.stats.peakQueue=Math.max(this.stats.peakQueue,this.queue.length);this.drain()});
 }
 fallback(job){
  if(this.disposed||job.cancelled())return Promise.resolve(null);this.stats.fallbacks++;
  return this.project(this.T,job.items,job.definitions,job.receivers,job.heightScale,()=>this.disposed||job.cancelled());
 }
 startFallback(job){
  this.active=job;job.fallback=true;
  Promise.resolve().then(()=>this.fallback(job)).then(result=>{
   if(this.active!==job){result?.geometry.dispose();return}
   if(this.disposed||job.cancelled()){result?.geometry.dispose();job.resolve(null)}else job.resolve(result);
  },error=>{if(this.active===job)job.reject(error)}).finally(()=>{if(this.active===job){this.active=null;this.drain()}});
 }
 snapshot(job){
  const start=performance.now(),unique=new Map();let bytes=0;
  for(const r of job.receivers)if(!unique.has(r.geometry)){const size=geometryBytes(r.geometry);unique.set(r.geometry,size);bytes+=size}
  // Oversize jobs use the original cooperative path without losing coverage.
  if(bytes>this.bytes)return null;
  // Cache identical source attributes within this message. The logical
  // geometry limit above still bounds the complete job on the worker.
  const additions=[],ids=new Map(),copies={attributes:new Map(),buffers:[],bytes:0};
  job.snapshots=[];
  for(const g of unique.keys()){
   const inputs=geometryInputs(g);let entry=this.geometries.get(g);
   if(!entry||!sameInputs(entry.inputs,inputs)){
    const patch=entry&&this.resident.has(entry.id)&&coveragePatch(g,entry.inputs,inputs);
    if(patch){
     additions.push({id:entry.id,updateCoverage:true,attributes:{scraplabCloseCovered:patch}});
     copies.buffers.push(patch.array.buffer);copies.bytes+=patch.array.byteLength;entry.inputs=inputs;
    }else{
     entry={id:++this.nextGeometry,inputs};this.geometries.set(g,entry);
    }
   }
   job.snapshots.push({geometry:g,inputs});
   ids.set(g,entry.id);if(!this.resident.has(entry.id))additions.push(packGeometry(g,entry.id,copies));
  }
  const materials=[],materialIds=new Map();
  const mask=m=>{if(!materialIds.has(m)){materialIds.set(m,materials.length);materials.push(m)}return materialIds.get(m)};
  const receivers=packReceivers(job.receivers,g=>ids.get(g),mask);
  job.materials=materials;job.materialInputs=materials.map(materialInputs);job.itemInputs=job.items.map(itemInputs);
  const defs=new Map();for(const item of job.items){const d=job.definitions.get(item.definitionId);if(d&&!defs.has(item.definitionId))defs.set(item.definitionId,{atlasRegion:d.atlasRegion,atlasColumns:d.atlasColumns,atlasRows:d.atlasRows})}
  const payload={type:'project',id:job.id,byteLimit:this.bytes,geometries:additions,receivers,
   materials:materials.map((m,i)=>({id:m.id,side:m.side,alphaTest:m.alphaTest,map:m.map?{channel:m.map.channel}:null,alphaMap:m.alphaMap?{channel:m.alphaMap.channel}:null,workerMask:i})),
   items:job.items.map((item,i)=>({stableId:item.stableId,definitionId:item.definitionId,position:item.position,rotation:item.rotation,scale:item.scale,color:item.color,workerOwner:i})),definitions:[...defs],heightScale:job.heightScale,
   colorManagement:{enabled:this.T.ColorManagement.enabled,workingColorSpace:this.T.ColorManagement.workingColorSpace}};
  job.transfers=copies.buffers;this.stats.uploadedBytes+=copies.bytes;this.stats.prepareMs+=performance.now()-start;return payload;
 }
 drain(){
  if(this.active||this.disposed)return;
  while(this.queue.length){
   const job=this.queue.shift();if(job.cancelled()){this.stats.cancelled++;job.resolve(null);continue}
   if(this.disabled){this.startFallback(job);return}
   this.active=job;let payload;
   try{payload=this.snapshot(job)}catch(error){this.fail(error);return}
   if(!payload){this.startFallback(job);return}
   for(const g of payload.geometries)this.resident.add(g.id);
   job.timer=setTimeout(()=>this.fail(new Error('Decal projection worker timed out')),this.timeout);
   job.poll=setInterval(()=>{if(job.cancelled()&&!job.cancelSent){job.cancelSent=true;this.stats.cancelled++;this.worker?.postMessage({type:'cancel',id:job.id})}},32);
   const transfers=job.transfers;job.transfers=null;
   transfers.push(payload.receivers.buffer);
   try{this.worker.postMessage(payload,transfers)}catch(error){this.fail(error)}return;
  }
 }
 clearJob(job){clearTimeout(job?.timer);clearInterval(job?.poll)}
 complete(message){
  const job=this.active;if(!job||job.fallback||message.id!==job.id)return;
  if(message.error){this.fail(new Error(message.error));return}
  this.clearJob(job);this.active=null;for(const id of message.evicted||[])this.resident.delete(id);
  this.stats.workerBytes=message.bytes||0;this.stats.peakWorkerBytes=Math.max(this.stats.peakWorkerBytes,this.stats.workerBytes);this.stats.projectionMs+=message.ms||0;
  const changed=job.snapshots.some(s=>!sameInputs(s.inputs,geometryInputs(s.geometry)))||job.materials.some((m,i)=>!sameInputs(job.materialInputs[i],materialInputs(m)))||job.items.length!==job.itemInputs.length||job.items.some((item,i)=>!sameInputs(job.itemInputs[i],itemInputs(item)));
  try{if(this.disposed||job.cancelled()||job.cancelSent||changed)job.resolve(null);else{job.resolve(unpackResult(this.T,message.result,job.items,job.materials));this.stats.completed++}}catch(error){job.reject(error)}
  this.drain();
 }
 fail(error){
  if(this.disabled||this.disposed)return;
  const job=this.active;this.clearJob(job);this.active=null;this.worker?.terminate();this.worker=null;this.disabled=true;this.resident.clear();this.stats.workerBytes=0;this.stats.failures++;this.stats.error=String(error?.message||error);
  if(job)this.startFallback(job);else this.drain();
 }
 dispose(){
  if(this.disposed)return;this.disposed=true;this.worker?.terminate();this.worker=null;this.clearJob(this.active);this.active?.resolve(null);this.active=null;for(const job of this.queue)job.resolve(null);this.queue.length=0;this.resident.clear();this.geometries=new WeakMap();this.stats.workerBytes=0;
 }
}

// Two independent projection lanes keep message delivery and a large projector
// from blocking every asset-refinement slot. Input caches have a combined cap;
// failed lanes share one cooperative fallback queue on the rendering thread.
export class DecalProjectionWorkers{
 constructor(T,project,{count=(globalThis.navigator?.hardwareConcurrency||4)>=6?2:1,bytes=(count>1?192:128)*1048576,
  now=()=>performance.now(),setTimer=(fn,ms)=>setTimeout(fn,ms),clearTimer=id=>clearTimeout(id),...options}={}){
  count=Math.max(1,Math.min(2,count));this.peakQueue=0;this.disposed=false;let fallback=Promise.resolve();
  this.queue=[];this.busy=new Set();this.jobs=0;this.cancelled=0;this.now=now;this.setTimer=setTimer;this.clearTimer=clearTimer;
  this.viewInputs=null;this.motionUntil=-Infinity;this.resumeTimer=null;this.draining=false;
  const serialized=(...args)=>{const result=fallback.then(()=>project(...args));fallback=result.catch(()=>{});return result};
  this.lanes=Array.from({length:count},()=>new DecalProjectionPool(T,serialized,{...options,bytes:Math.floor(bytes/count)}));
 }
 noteView(view,time=this.now()){
  if(this.disposed)return;
  if(view){
   const b=view.bounds,c=view.center,camera=view.camera;
   // Copy values: view objects and camera matrices are mutated in place. New
   // wrappers around the same camera do not constitute navigation. Initial
   // loading remains parallel until an actual subsequent view change.
   const inputs=[!!view.perspective,b?.x0,b?.x1,b?.y0,b?.y1,c?.x,c?.y,c?.z,
    ...(camera?.matrixWorld?.elements||[]),...(camera?.projectionMatrix?.elements||[])];
   if(this.viewInputs&&!sameInputs(this.viewInputs,inputs))this.motionUntil=time+180;
   this.viewInputs=inputs;
  }
  this.drain(time);
 }
 concurrency(time=this.now()){return time<this.motionUntil?1:this.lanes.length}
 run(items,definitions,receivers,heightScale=1,cancelled=()=>false){
  if(this.disposed||cancelled())return Promise.resolve(null);
  return new Promise((resolve,reject)=>{
   this.queue.push({items,definitions,receivers,heightScale,cancelled,resolve,reject});this.jobs++;
   this.peakQueue=Math.max(this.peakQueue,this.queue.length);this.drain();
  });
 }
 drain(time=this.now()){
  if(this.disposed||this.draining)return;this.draining=true;
  try{
   // Observe canceled queued work even when all dispatch slots are occupied.
   this.queue=this.queue.filter(job=>{
    try{if(!job.cancelled())return true;this.cancelled++;job.resolve(null)}catch(error){job.reject(error)}return false;
   });
   const limit=this.concurrency(time);
   while(this.queue.length&&this.busy.size<limit){
    const healthy=this.lanes.filter(lane=>!lane.disabled),available=healthy.length?healthy:this.lanes,
     lane=available.find(value=>!this.busy.has(value));
    // A healthy occupied worker is preferable to starting new UI fallbacks.
    if(!lane)break;
    const job=this.queue.shift();this.busy.add(lane);
    let task;try{task=lane.run(job.items,job.definitions,job.receivers,job.heightScale,job.cancelled)}catch(error){this.busy.delete(lane);job.reject(error);continue}
    Promise.resolve(task).then(result=>{
     try{if(this.disposed||job.cancelled()){result?.geometry.dispose();job.resolve(null)}else job.resolve(result)}
     catch(error){result?.geometry.dispose();job.reject(error)}
    },error=>job.reject(error)).finally(()=>{this.busy.delete(lane);this.drain()});
   }
   if(this.queue.length&&limit<this.lanes.length){
    // Keep one timer rather than rescheduling on every drag frame. If motion
    // extends the deadline, the earlier wake simply schedules its remainder.
    if(this.resumeTimer===null)this.resumeTimer=this.setTimer(()=>{this.resumeTimer=null;this.drain()},Math.max(1,this.motionUntil-time));
   }else if(this.resumeTimer!==null){this.clearTimer(this.resumeTimer);this.resumeTimer=null}
  }finally{this.draining=false}
 }
 diagnostics(){
  const states=this.lanes.map(l=>l.diagnostics()),result={};
  for(const key of ['jobs','completed','cancelled','fallbacks','failures','uploadedBytes','workerBytes','peakWorkerBytes','projectionMs','prepareMs','queued','byteLimit'])result[key]=states.reduce((n,s)=>n+s[key],0);
  return{...result,jobs:this.jobs,cancelled:result.cancelled+this.cancelled,queued:result.queued+this.queue.length,
   active:this.busy.size>0,activeWorkers:this.busy.size,concurrency:this.concurrency(),moving:this.concurrency()===1&&this.lanes.length>1,
   available:states.some(s=>s.available),workers:this.lanes.filter(l=>l.worker).length,peakQueue:this.peakQueue,error:states.map(s=>s.error).filter(Boolean).join('; ')};
 }
 dispose(){
  if(this.disposed)return;this.disposed=true;if(this.resumeTimer!==null)this.clearTimer(this.resumeTimer);this.resumeTimer=null;
  for(const job of this.queue)job.resolve(null);this.queue.length=0;for(const lane of this.lanes)lane.dispose();this.busy.clear();
 }
}
