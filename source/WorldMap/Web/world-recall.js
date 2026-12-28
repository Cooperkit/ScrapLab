// One optional detailed return, sized against complete source pixels before
// compression. The host provides only a coarse allowance.
// Headroom for admitting a second view is higher than the eviction threshold.
const MiB=1024*1024;
export function returnDetailPlan(assets,allowance,kind,deviceMemory){
 const bytes=assets.textureResources.usedBytes+assets.modelResources.usedBytes;
 let count=0,draws=0;
 for(const c of assets.chunks.values()){
  count+=c.placements.length;draws+=c.meshes.size;
 }
 if(bytes<=192*MiB&&count<=32000&&draws<=12000)return 'small';
 if(![1,2,3].includes(allowance)||!(deviceMemory>=8))return 'clear';
 // Don't keep partially received or mutable heavy data through travel.
 if(bytes<=1664*MiB&&count<=32000&&draws<=12000&&!assets.refining&&!assets.fetching&&
    (allowance===3||allowance===2&&kind==='warehouse')&&
    [...assets.chunks.values()].every(c=>!c.disposed&&c.state==='COMPLETE'&&c.coverageComplete))
  return 'full';
 return 'models';
}

function reserveLevel(status){
 const level=status?.ReturnDetail??status?.returnDetail;
 return [1,2,3].includes(level)?level:0;
}

// The session handles timeouts and deduplicates checks. A late reply can
// never evict an active world, even after another round trip to the same ID.
export class ReturnDetailGuard{
 constructor(session,owner,current){
  this.session=session;this.owner=owner;this.current=current;
  this.serial=0;this.timer=null;this.watch=null;
 }
 admit(assets,kind,status,deviceMemory=globalThis.navigator?.deviceMemory){
  this.stop();
  assets.decodePool.retireIdle();
  const plan=returnDetailPlan(assets,reserveLevel(status),kind,deviceMemory);
  if(plan==='small'||plan==='full')assets.pruneResources(true);
  else assets.releaseReturnDetail(plan==='models');
  if(plan==='full'){this.watch=assets;this.arm()}
  return plan;
 }
 next(kind,status){
  if(!this.watch)return;
  const level=reserveLevel(status);
  if(level<3&&!(level===2&&kind==='warehouse'))this.release(level>0);
  else this.arm();
 }
 arm(){
  clearTimeout(this.timer);
  this.start=performance.now();
  const pass=++this.serial;
  this.timer=setTimeout(()=>this.poll(pass),800);
 }
 async poll(pass){
  if(pass!==this.serial||!this.watch)return;
  const active=this.current();
  if(!active||this.owner()!==this.watch){this.stop();return}
  const busy=performance.now()-this.start<1500||active.fetching||active.refining;
  if(busy&&this.session.state==='connected'){
   try{await this.session.check()}catch{}
  }
  if(pass!==this.serial)return;
  if(!reserveLevel(this.session.status)||this.session.state!=='connected'){
   this.release(false);return;
  }
  // At rest, inspect the existing heartbeat without extra network traffic.
  this.timer=setTimeout(()=>this.poll(pass),busy?800:3000);
 }
 release(models){
  const assets=this.watch;
  this.stop();
  if(assets&&!assets.disposed&&assets===this.owner()&&assets!==this.current())
   assets.releaseReturnDetail(models);
 }
 stop(){
  clearTimeout(this.timer);this.timer=null;this.watch=null;this.serial++;
 }
}


// A handoff lasts for the arrival only. Moving the final owner of an
// installed texture also preserves its live sampler if it has been drawn.
// Never copy a scene, lease, paint, animation, selection or placement.
const sourceId=/^[0-9a-f]{64}$/i;
function sharedModel(key,from,to){
 const [category,route,id,extra]=key.split('|');
 if(extra!==undefined||category!=='authored'&&category!=='native-shape'||!route||!id)return false;
 const a=from.definitions.get(id),b=to.definitions.get(id),identity=to.resourceIdentities[route];
 return !!a&&!!b&&a.model===route&&b.model===route&&sourceId.test(identity)&&
  identity===from.resourceIdentities[route]&&JSON.stringify(a)===JSON.stringify(b);
}

class ArrivalArt{
 constructor(owner,session){
  this.owner=owner;this.session=session;
  this.items=new Map();this.bytes=0;this.used=0;this.hits=0;this.offered=0;
  this.held=0;this.started=performance.now();
 }
 start(){
  if(!this.items.size)return;
  this.owner.arrivalArt=this;
  this.timer=setTimeout(()=>this.poll(),850);
 }
 async poll(){
  if(!this.items.size)return;
  const owner=this.owner;
  const loading=owner.fetching||owner.refining||owner.readAhead||owner.refineQueue.length||owner.fetchQueue.length;
  if(!loading||performance.now()-this.started>4800||this.session.state!=='connected'){
   this.close();return;
  }
  try{await this.session.check()}catch{}
  if(!this.items.size)return;
  if(this.session.state!=='connected'||!reserveLevel(this.session.status)){this.close();return}
  this.timer=setTimeout(()=>this.poll(),850);
 }
 add(record){
  this.items.set(record.key,record);this.bytes+=record.bytes;this.offered+=record.bytes;
 }
 take(key,type){
  const record=this.items.get(key);
  if(record?.type!==type)return null;
  this.items.delete(key);this.bytes-=record.bytes;this.used+=record.bytes;this.hits++;
  if(!this.items.size)this.stop();
  return record;
 }
 stop(){
  clearTimeout(this.timer);
  if(this.owner.arrivalArt===this)this.owner.arrivalArt=null;
  this.owner.arrivalStats={offered:this.offered,used:this.used,hits:this.hits,held:this.held};
 }
 close(){
  this.stop();
  for(const record of this.items.values())this.owner.disposeResource(record);
  this.items.clear();this.bytes=0;
 }
}

export function transferInteriorArt(from,to,status,session,quality,release,deviceMemory=globalThis.navigator?.deviceMemory){
 const tier=reserveLevel(status);
 if(!tier||!(deviceMemory>=8)||!from?.ready||!to?.ready||!from.terrain?.indoor||!to.terrain?.indoor||
   !from.catalogFingerprint||from.catalogFingerprint!==to.catalogFingerprint||from===to||
   from.fetching||from.refining||from.disposed||to.disposed||to.arrivalArt||session.state!=='connected')return release?.();
 from.arrivalArt?.close();
 const incoming=new ArrivalArt(to,session);
 const matching=new Set(to.worldRoutes.map(route=>to.resourceIdentities[route]).filter(id=>sourceId.test(id)));
 const cap=[0,256,896,1408][tier]*MiB;
 // A tiled material or a private preview can be the only live owner of
 // this exact Source and sampler pair. Acquire its existing GL reference
 // before that view is released. Never force the upload of a missing one.
 const queue=from.textureReadiness,renderer=queue?.renderer;
 const hold=from.THREE.REVISION==='185'&&renderer?.initTexture&&
  renderer===to.renderBatcher?.warmContext?.renderer&&
  queue.properties===renderer.properties&&!queue.lost();
 const selected=new Set();
 let bytes=0;
 for(const r of from.modelResources.values()){
  if(!r.value||r.promise||r.error||!(r.bytes>0)||bytes+r.bytes>128*MiB||
    selected.size>=512||to.modelResources.has(r.key)||!sharedModel(r.key,from,to))continue;
  bytes+=r.bytes;selected.add(r);
 }
 for(const r of from.textureResources.values()){
  const t=r.value;
  if(!t?.isDataTexture||r.promise||r.error||!(r.bytes>0)||r.bytes+bytes>cap||
    selected.size>=1536||!t.userData?.scraplabNativeRows||t.version!==1||t.source?.version!==1||
    t.mipmaps?.length||to.textureResources.has(r.key)||
    (quality==='LOW')!==r.key.endsWith('|indoor256')||
    !matching.has(r.key.split('|',1)[0]))continue;
  if(hold&&!queue.ready(t)&&queue.cachedSource(t)){
   try{renderer.initTexture(t);incoming.held+=r.bytes}catch{continue}
  }
  bytes+=r.bytes;selected.add(r);
 }
 if(!release){
  // The source world still owns its reference. The second record is a
  // separate cache entry with independent leases and its own LRU age.
  for(const r of selected){
   r.sharing??={claims:1};
   r.sharing.claims++;
   incoming.add({...r,refs:0,lastUsed:0});
  }
  incoming.start();
  return;
 }
 from.offerArt=record=>{
  if(record.refs||record.promise||!selected.delete(record))return false;
  incoming.add(record);
  return true;
 };
 try{return release()}
 finally{from.offerArt=null;incoming.start()}
}
// At most one settled return in addition to the active interior.
// The detached surface is deliberately ineligible for double reservation.
export function interiorBudget(slot,kind,status,quality,target,deviceMemory=globalThis.navigator?.deviceMemory){
 const {assets:a,terrain:t,particles:p,units:u}=slot,level=reserveLevel(status);
 const mine=kind==='underground'||kind==='arena',prior=t?.def?.Kind;
 const compatible=mine?prior==='underground'||prior==='arena':
  prior===kind&&(kind==='warehouse'||kind==='dungeon');
 if(!t?.indoor||!compatible||
    !(deviceMemory>=8)||level<2||a.quality!==quality||!a.ready||a.disposed||a.fetching||a.refining||
    a.readAhead||a.arrivalArt?.bytes||a.retryWakeTimer||a.chunks.size>96||!a.chunks.size||
    a.textureReadiness?.requests.size||p?.requests.size||p?.pendingKey||p?.effects?.loading||
    p?.effects?.pending?.length||u?.models?.loadingManifest||u?.models?.active)return false;
 const v=t.voxels,large=level===3&&mine;
 if(v&&(!v.finished||v.error||v.loaders||!v.paint?.spec||v.paint.ready!==v.paint.total||
     !(v.retainedBytes<=(large?272:208)*MiB)))return false;
 // This is an upper admission bound, never a reason to omit visible art.
 // Larger or unclassified destinations always use the fresh loader.
 if(!(target?.definitions?.size<=(large?512:mine?304:416)))return false;
 if(!a.desiredKeys?.size||a.fetchQueue?.length||a.refineQueue?.length||a.extraPages)return false;
 let count=0,draws=0,desired=0;
 for(const c of a.chunks.values()){
  if(c.disposed||c.lastError||c.refinementFailures?.size||c.fetchController||c.queuedFetch||c.queuedRefine)return false;
  if(c.desired!==a.desiredKeys.has(c.key))return false;
  if(c.desired)desired++;
  if(c.state!=='COMPLETE'||!c.coverageComplete){
   // A layer change pauses obsolete pages until that family is requested
   // again. Never admit a visible or in-flight group on that basis.
   if(c.desired||c.group?.visible!==false||a.visibleKeys.has(c.key)||a.renderKeys?.has(c.key))return false;
   if(c.state!=='QUEUED'&&!(c.state==='PROXY_READY'&&c.coverageComplete))return false;
  }
  count+=c.placements.length;draws+=c.meshes.size;
 }
 if(desired!==a.desiredKeys.size)return false;
 const bytes=a.textureResources.usedBytes+a.modelResources.usedBytes;
 return bytes<=(large?1960:1120)*MiB&&count<=128000&&draws<=4500;
}

export class InteriorRecall{
 constructor(session,current,dispose,interacting=()=>false){
  this.session=session;this.current=current;this.dispose=dispose;this.interacting=interacting;
  this.item=null;this.timer=null;this.serial=0;
 }
 store(scene){
  this.clear();
  // Budget admission and transfer are synchronous. A suspended request
  // may own a hash-checked prefix of a larger chunk. Never park that
  // prefix. Drop it via the normal eviction path so reactivation starts
  // from page zero and verifies the entire placement list.
  const a=scene.assets;
  for(const c of a.chunks.values())if(!c.desired&&c.state==='QUEUED'){
   a.disposeChunk(c);a.chunks.delete(c.key);a.stats.chunkEvictions++;
  }
  this.item=scene;this.start=performance.now();
  a.decodePool.retireIdle();
  this.arm(++this.serial,850);
 }
 find(id,snapshot,quality){
  const item=this.item;
  return item&&item.terrain.def.Id===id&&(item.fixture.SnapshotId??item.fixture.snapshotId)===snapshot&&
    item.assets.quality===quality&&!item.assets.disposed&&this.session.state==='connected'?item:null;
 }
 arm(pass,ms){this.timer=setTimeout(()=>this.poll(pass),ms)}
 async poll(pass){
  if(!this.item||pass!==this.serial)return;
  const a=this.current(),busy=performance.now()-this.start<2500||a?.fetching||a?.refining;
  if(busy&&this.session.state==='connected'){
   try{await this.session.check()}catch{}
  }
  if(!this.item||pass!==this.serial)return;
  const age=performance.now()-this.start;
  if(this.session.state!=='connected'||reserveLevel(this.session.status)<2||
     this.item.assets.quality!==this.current()?.quality||age>=120000||
     age>=90000&&!busy&&!this.interacting())this.clear();
  else this.arm(pass,busy?850:2700);
 }
 clear(taking=null){
  clearTimeout(this.timer);this.timer=null;this.serial++;
  const item=this.item;this.item=null;
  if(item&&item.assets!==taking&&item.assets!==this.current())this.dispose(item);
 }
}
