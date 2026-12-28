export const MIN_ZOOM=.45;
// 512× frames roughly sixteen vertical world metres in the fixed map window.
// A single 0.25 m block is therefore large enough to inspect without turning
// the one-metre terrain tile set into an unbounded GPU/cache workload.
export const MAX_ZOOM=512;

export function clampMapZoom(value){
 const number=Number(value);
 return Math.max(MIN_ZOOM,Math.min(MAX_ZOOM,Number.isFinite(number)?number:1));
}

export function scaleMapZoom(current,factor){
 return clampMapZoom(Number(current)*Number(factor));
}

export function scanHasDisplayableBasemap(status){
 return !!(status?.basemapReady??status?.BasemapReady)||!!(status?.terminal??status?.Terminal);
}

// Hover is for things the player can act on. Scenery and diagnostic cells
// remain available through deliberate click inspection, without hover noise.
const TOOLTIP_LAYERS=new Set(['drops','robots','raids','creations','loose','portals','landmarks','beacons']);
export function hasMapTooltip(entity,debugMode=false){
 return !!entity&&(debugMode||TOOLTIP_LAYERS.has(entity.layer));
}

// These four projected shadows share the surface they darken. Keep a
// shadow selectable by itself and in debug mode. A painted marking is a
// real target even if it happens to be coplanar.
const INDOOR_SHADOWS=new Set([
 'd6f29f91-6ede-4dd4-bdf1-076786b884a6','9ec03e91-22b8-400c-bd6a-de2b085bf3fc',
 '13f33694-74d0-4b6a-9fc3-1ff35c9edd67','bd3139d9-aca2-46b6-b944-c4beeb7c363b'
]);
// Installed housing -> saved function for the part unlock station and
// caster output. Neither a nearby building nor a different part qualifies.
const INDOOR_HOUSINGS=new Map([
 ['e0a4271c-75e6-4be8-9ea8-5379324f3907','87f60f59-fae9-419c-9189-29c75432b84e'],
 ['0bb9e478-bcaf-4904-a247-abbbc1bd28ba','0c08480b-9ae3-41ec-9ae9-820fcd90f572']
]);
function pairedPart(housing,part){
 if(part?.subtype!=='CREATION_PART'||part.layer!=='creations'||part.worldId!==housing.worldId||
    INDOOR_HOUSINGS.get(housing.uuid)!==part.uuid)return false;
 const a=housing.position,b=part.position;
 return !!a&&!!b&&(a.x-b.x)**2+(a.y-b.y)**2<=1.1**2&&Math.abs(a.z-b.z)<=2.6;
}

export function firstMapEntityHit(hits,assetEntityAt,hovering=false,debugMode=false,indoor=false){
 const inspect=indoor&&!hovering&&!debugMode;
 let liquidFallback=null,shadow=null,housing=null,limit=0;
 for(const hit of hits){
  if((shadow||housing)&&!(hit.distance<=limit))break;
  const data=hit.object?.userData;
  const entity=data?.assetPlacements||data?.assetFacePlacements
   ?assetEntityAt(hit)
   :hit.instanceId!=null?data?.visibleEntities?.[hit.instanceId]:null;
  if(!entity)continue;
  if(housing){
   if(entity.stableId&&entity.stableId===housing.stableId)continue;
   return pairedPart(housing,entity)?entity:housing;
  }
  if(data?.assetLiquid||data?.assetLiquidPickable){
   if(shadow)return shadow;
   if(data.assetLiquidPickThrough){
    if(!liquidFallback&&(!hovering||hasMapTooltip(entity,debugMode)))liquidFallback=entity;
    continue;
   }
   // Baked/opaque water remains an occluder even while quiet on hover.
   return !hovering||hasMapTooltip(entity,debugMode)?entity:null;
  }
  if(inspect){
   if(data?.assetDecal&&entity.subtype==='DECAL'&&INDOOR_SHADOWS.has(entity.uuid)){
    if(!shadow){shadow=entity;limit=hit.distance+.002}
    continue;
   }
   if(shadow&&!(data?.assetPlacements||data?.assetFacePlacements))return shadow;
   if(entity.subtype==='ASSET'&&INDOOR_HOUSINGS.has(entity.uuid)){
    housing=entity;shadow=null;limit=hit.distance+2;continue;
   }
  }
  if(!hovering||hasMapTooltip(entity,debugMode))return entity;
 }
 return housing||shadow||liquidFallback;
}

// A snapshot can exceed 40 MiB. Read one ordered series of small JSON
// records and keep yielding while a previous generation is on screen.
// A disconnected server can never publish a partial dataset.
async function readSnapshotPages(body,signal,onSnapshotPage){
 const reader=body.getReader(),decoder=new TextDecoder('utf-8',{fatal:true});
 let snapshot,arrays,counts,field=0,complete=false,tail='',deadline=performance.now()+3;
 const invalid=()=>{throw new Error('Incomplete or invalid map snapshot sequence')};
 function record(line){
  if(complete)invalid();
  const part=JSON.parse(line);
  if(!snapshot){
   if(!part||!Array.isArray(part.Layers))invalid();
   snapshot=part;
   arrays=[part.TerrainCells,part.TerrainSurfaceProfiles,...part.Layers.map(layer=>layer.Entities)];
  }else if(!counts){
   if(!Array.isArray(part)||part.length!==arrays.length)invalid();
   counts=part;
   for(let i=0;i<counts.length;i++){
    const a=arrays[i],n=counts[i];
    if(!Number.isSafeInteger(n)||n<0||(a===null?n!==0:!Array.isArray(a)||a.length!==0))invalid();
   }
  }else{
   while(field<arrays.length&&(arrays[field]?.length??0)===counts[field])field++;
   if(field===arrays.length){
    if(part!==true)invalid();
    complete=true;return;
   }
   const target=arrays[field];
   if(!Array.isArray(part)||!part.length||part.length>512||target.length+part.length>counts[field])invalid();
   // The caller may index this page into a detached dataset. If the
   // terminator is missing, no consumer is allowed to publish that dataset.
   onSnapshotPage?.(snapshot,field,target.length,part);
   target.push(...part);
  }
 }
 try{
  for(;;){
   const {value,done}=await reader.read();
   if(done)break;
   const text=tail+decoder.decode(value,{stream:true});
   let start=0,end;
   while((end=text.indexOf('\n',start))!==-1){
    if(performance.now()>=deadline){
     await (globalThis.scheduler?.yield?.()??new Promise(resolve=>setTimeout(resolve,0)));
     signal.throwIfAborted();deadline=performance.now()+3;
    }
    record(text.slice(start,end));start=end+1;
   }
   tail=text.slice(start);
  }
  if(!complete||tail||decoder.decode())invalid();
  signal.throwIfAborted();
  return snapshot;
 }catch(error){
  await reader.cancel().catch(()=>{});throw error;
 }finally{reader.releaseLock()}
}

// A timeout includes reading the body, not just receipt of HTTP headers.
export async function mapJson(url,{signal,timeout=15000,snapshotPages=false,onSnapshotPage,binary=false}={}){
 const controller=new AbortController(),abort=()=>controller.abort();
 if(signal?.aborted)controller.abort();else signal?.addEventListener('abort',abort,{once:true});
 const timer=setTimeout(abort,timeout);
 try{
  const address=snapshotPages?url+'?pages=1':url;
  const response=await fetch(address,{cache:'no-store',signal:controller.signal});
  if(!response.ok)throw new Error(`Map request failed (${response.status}): ${url}`);
  if(binary)return await response.arrayBuffer();
  if(snapshotPages&&response.headers?.get('content-type')?.startsWith('application/x-ndjson'))
   return await readSnapshotPages(response.body,controller.signal,onSnapshotPage);
  const data=await response.json();
  if((data?.success??data?.Success)===false)throw new Error(data.error??data.Error??'Map data unavailable');
  return data
 }
 finally{clearTimeout(timer);signal?.removeEventListener('abort',abort)}
}

export function sameScanGeneration(a,b){
 const get=(o,k)=>o?.[k]??o?.[k[0].toUpperCase()+k.slice(1)];
 return get(a,'operationId')===get(b,'operationId')&&Number(get(a,'generation'))===Number(get(b,'generation'));
}

export function mapTexture(THREE,url,{signal,timeout=15000}={}){
 return new Promise((resolve,reject)=>{
  let settled=false;const finish=(error,texture)=>{if(settled){texture?.dispose();return}settled=true;clearTimeout(timer);signal?.removeEventListener('abort',abort);if(error)reject(error);else resolve(texture)},abort=()=>finish(new Error('Map texture loading was cancelled or timed out.')),timer=setTimeout(abort,timeout);
  if(signal?.aborted){abort();return}signal?.addEventListener('abort',abort,{once:true});
  new THREE.TextureLoader().load(url,texture=>finish(null,texture),undefined,error=>finish(error instanceof Error?error:new Error('Map texture unavailable.')));
 });
}

// One detached replacement at a time. Superseded work can finish only to be
// disposed; it can never publish over a newer scene or after the window closes.
export class MapRefreshTransaction{
 constructor(){this.serial=0;this.controller=null;this.disposed=false}
 async run(prepare,commit,dispose){
  if(this.disposed)return false;this.controller?.abort();const controller=new AbortController();this.controller=controller;const serial=++this.serial;let staged;
  try{staged=await prepare(controller.signal);if(this.disposed||serial!==this.serial||controller.signal.aborted)return false;commit(staged);staged=null;return true}
  finally{if(staged)dispose(staged);if(serial===this.serial)this.controller=null}
 }
 dispose(){this.disposed=true;this.serial++;this.controller?.abort();this.controller=null}
}
