import {VoxelSurvey,surveyBounds,materialLabel} from './voxel-survey.js';
import {VoxelField} from './voxel-data.js';
import {VoxelWater} from './voxel-water.js';
import {VoxelMaterial} from './voxel-material.js';
import {mapJson} from './view.js';

const PARTIAL_TEXTURES='Some voxel textures use their installed palette only.';
// Retain successful geometry and layer reads. Bound both attempts and
// concurrency, and never hold a world alive through a pending retry timer.
async function voxelRead(url,options,expected=0){
 const signal=options.signal;
 for(let attempt=0;;attempt++){
  try{
   const result=await mapJson(url,options);
   if(expected&&result.byteLength!==expected)throw Error('Incomplete voxel data');
   return result;
  }catch(error){
   signal.throwIfAborted();
   if(attempt>=2)throw error;
   await new Promise((resolve,reject)=>{
    const cancel=()=>{clearTimeout(timer);reject(signal.reason)};
    const timer=setTimeout(()=>{signal.removeEventListener('abort',cancel);resolve()},attempt?700:200);
    signal.addEventListener('abort',cancel,{once:true});
   });
  }
 }
}

export class VoxelSurface {
 constructor(T,parent,api,info,focus){
  this.T=T;this.api=api;this.info=info;this.focus=focus;
  this.group=new T.Group();this.group.name='Saved voxel surfaces';parent.add(this.group);
  this.group.matrixAutoUpdate=false;
  this.queue=[];this.finished=false;this.error='';this.disposed=false;
  this.controller=new AbortController();this.revision=0;this.triangles=0;this.meshBytes=0;
  this.textureFailures=new Set();this.loaders=0;
  this.low=-Infinity;this.high=Infinity;
  this.caster=new T.Raycaster();this.box=new T.Box3();this.hits=[];
 }
 async build(signal){
  const cancel=()=>this.dispose();
  if(signal?.aborted)signal.throwIfAborted();
  signal?.addEventListener('abort',cancel,{once:true});
  try{
   const options={signal:this.controller.signal,timeout:30000};
   const [buffer,spec]=await Promise.all([
    voxelRead(this.api+'voxels.bin',{...options,binary:true},this.info.Field.Bytes),
    voxelRead(this.api+'voxel-materials',options).catch(()=>null)
   ]);
   options.signal.throwIfAborted();
   const f=this.field=new VoxelField(buffer,this.info.Id);
   this.extent=surveyBounds(f);
   if(this.info.Id===1&&this.info.Field.Water?.length)this.water=new VoxelWater(this.T,this.info.Field.Water);
   if(f.chunks.size!==this.info.Field.Chunks||buffer.byteLength!==this.info.Field.Bytes)throw Error('Voxel data changed during loading');
   await new Promise((resolve,reject)=>{
    this.reject=reject;
    const ready=()=>{resolve();this.reject=null};
    const worker=this.worker=new Worker(new URL('./voxel-worker.js',import.meta.url),{type:'module'});
    const fail=reason=>{
     this.error=reason||'Could not build cave surfaces';
     this.reject?.(Error(this.error));this.reject=null;
     worker.terminate();this.worker=null;
    };
    worker.onerror=e=>fail(e.message);
    worker.onmessage=({data:m})=>{
     if(this.disposed)return;
     if(m.error){fail(m.error);return}
     if(m.mask!=null){
      const ids=new Set();
      for(let i=0;i<8;i++)if(m.mask&(1<<i))ids.add(i);
      this.groups=m.groups;
      try{this.paint=new VoxelMaterial(this.T,spec,ids,this.water)}
      catch(error){fail(error.message);return}
      if(spec)this.pumpTextures();
      else this.error='Installed voxel material set missing. Geometry remains available.';
      return;
     }
     this.queue.push(m);
     if(this.reject){this.update();ready()}
    };
    const copy=buffer.slice(0);
    worker.postMessage({start:true,buffer:copy,world:f.world,focus:this.focus},[copy]);
   });
  }finally{signal?.removeEventListener('abort',cancel)}
 }
 pumpTextures(){
  while(!this.disposed&&this.loaders<3&&this.paint?.queue.length){
   const i=this.paint.queue.shift();
   this.loaders++;
   this.loadTexture(i).finally(()=>{this.loaders--;this.pumpTextures()});
  }
 }
 retryTextures(){
  if(this.disposed||!this.paint?.spec||!this.textureFailures.size)return;
  for(const i of this.textureFailures){
   if(!this.paint.queue.includes(i))this.paint.queue.push(i);
  }
  this.textureFailures.clear();this.pumpTextures();
 }
 async loadTexture(i){
  const signal=this.controller.signal,paint=this.paint;
  try{
   const bytes=await voxelRead(this.api+'voxel-layer.bin?layer='+i,
    {signal,binary:true,timeout:30000},paint.spec.Width**2*8);
   if(signal.aborted)return;
   paint.upload(i,bytes);this.revision++;
   if(paint.ready===paint.total&&this.error===PARTIAL_TEXTURES)this.error='';
  }catch(error){
   if(signal.aborted)return;
   this.textureFailures.add(i);
   if(!this.error)this.error=PARTIAL_TEXTURES;
  }
  paint.failed=this.textureFailures.size;
 }
 refocus(p){
  if(!this.worker||this.finished)return;
  if(Math.hypot(p.x-this.focus.x,p.y-this.focus.y,p.z-this.focus.z)<32)return;
  this.focus=p;this.worker.postMessage({focus:p});
 }
 surveyAt(height){
  if(!this.extent)return;
  if(height==null){
   if(!this.survey)return;
   this.survey.dispose();this.survey=null;
  }else{
   this.survey??=new VoxelSurvey(this.T,this);
   this.survey.move(height);
  }
  this.revision++;
 }
 sectionMesh(m){
  const {low,high}=this,{bottom,top,pages}=m.userData;
  m.visible=bottom<=high&&top>=low;
  const g=m.geometry;
  g.scraplabVoxelRange=null;
  if(!m.visible||bottom>=low&&top<=high||this.info.Id===1)return;
  let first=Infinity,end=0;
  for(let i=2;i<pages.length;i+=5){
   // Surface-net quads reach half a metre into a neighbouring sample.
   if(pages[i]-.56>high||pages[i]+16.56<low)continue;
   first=Math.min(first,pages[i+1]);
   end=Math.max(end,pages[i+1]+pages[i+2]);
  }
  if(!end)first=0;
  if(first||end<g.index.count)g.scraplabVoxelRange={first,count:end-first,high,low};
 }
 cut(low,high){
  if(this.low===low&&this.high===high)return;
  this.low=low;this.high=high;
  for(const m of this.group.children)this.sectionMesh(m);
  this.revision++;
 }
 // Height following is independent of the terrain texture, authored
 // elevations and the indoor inspection plane. Use the same triangles as
 // picking so a buried edit cannot lift the orbit above a real surface.
 top(x,y,ground){
  if(this.info.Id!==1||!this.field||!this.group.visible||this.field.max+1<=ground)return ground;
  const old=this.lastTop;
  if(old&&old.x===x&&old.y===y&&old.revision===this.revision)return Math.max(ground,old.z);
  const ray=this.vertical??=new this.T.Ray();
  ray.origin.set(x,this.field.max+2,-y);
  ray.direction.set(0,-1,0);
  const hit=this.intersect(ray),z=hit?.point.y??-Infinity;
  this.lastTop={x,y,z,revision:this.revision};
  return Math.max(ground,z);
 }
 setBaked(enabled){
  if(!this.water||this.water.enabled.value===enabled)return;
  this.water.enabled.value=enabled;
  if(this.paint)this.paint.material.uniformsNeedUpdate=true;
  for(const m of this.group.children)if(m.userData.submerged)m.visible=!enabled;
  this.revision++;
 }
 mount({positions,surface,indices,pages,x,y,z}){
  const T=this.T,g=new T.BufferGeometry();
  g.setAttribute('position',new T.BufferAttribute(positions,3));
  g.setAttribute('fieldNormal',new T.BufferAttribute(surface,4));
  g.setIndex(new T.BufferAttribute(indices,1));
  const min=new T.Vector3(Infinity,Infinity,Infinity),max=new T.Vector3(-Infinity,-Infinity,-Infinity);
  for(let i=0;i<pages.length;i+=5){
   min.x=Math.min(min.x,pages[i]-.5);max.x=Math.max(max.x,pages[i]+16.5);
   min.y=Math.min(min.y,pages[i+2]-.5);max.y=Math.max(max.y,pages[i+2]+16.5);
   min.z=Math.min(min.z,-pages[i+1]-16.5);max.z=Math.max(max.z,-pages[i+1]+.5);
  }
  g.boundingBox=new T.Box3(min,max);g.boundingSphere=g.boundingBox.getBoundingSphere(new T.Sphere());
  const mesh=new T.Mesh(g,this.paint.material);mesh.matrixAutoUpdate=false;
  mesh.name='Voxel group '+x+','+y+','+z;
  mesh.userData={bottom:min.y,top:max.y,pages};
  this.sectionMesh(mesh);
  if(this.water){
   g.computeBoundingBox();
   if(this.water.encloses(g.boundingBox)){
    mesh.userData.submerged=true;
    if(this.water.enabled.value)mesh.visible=false;
   }
  }
  this.group.add(mesh);this.triangles+=indices.length/3;
  this.meshBytes+=positions.byteLength+surface.byteLength+indices.byteLength+pages.byteLength;
 }
 update(){
  if(!this.queue.length||this.disposed)return;
  const message=this.queue.shift();
  for(const batch of message.batches)this.mount(batch);
  if(message.last){
   this.worker?.terminate();this.worker=null;this.finished=true;
  }else this.worker?.postMessage({ready:true});
  this.revision++;
 }
 intersect(ray){
  if(!this.group.visible||!this.field)return null;
  const caster=this.caster,box=this.box,hits=this.hits;
  caster.ray.copy(ray);
  let closest=this.survey?.intersect(ray)??null;
  for(const mesh of this.group.children){
   const g=mesh.geometry;
   if(!mesh.visible||!ray.intersectsBox(g.boundingBox))continue;
   const a=mesh.userData.pages;
   try{
    for(let i=0;i<a.length;i+=5){
     const x=a[i],y=a[i+1],z=a[i+2];
     if(z-.5>this.high||z+16.5<this.low)continue;
     box.min.set(x-.5,Math.max(z-.5,this.low),-y-16.5);
     box.max.set(x+16.5,Math.min(z+16.5,this.high),-y+.5);
     if(!ray.intersectsBox(box))continue;
     g.setDrawRange(a[i+3],a[i+4]);
     hits.length=0;mesh.raycast(caster,hits);
     for(const hit of hits){
      if(hit.point.y>this.high||hit.point.y<this.low||closest&&hit.distance>=closest.distance)continue;
      if(this.water?.covers(hit.point))continue;
      closest=hit;
     }
    }
   }finally{g.setDrawRange(0,Infinity)}
  }
  hits.length=0;
  return closest;
 }
 describe(hit){
  const p=hit.point,id=hit.survey?.index??hit.object.geometry.attributes.fieldNormal.getW(hit.face.a);
  const m=this.paint.spec?.Materials?.[id];
  const x=Math.floor(p.x/64),y=Math.floor(-p.z/64),j=Math.floor(p.x),k=Math.floor(-p.z),l=Math.floor(p.y);
  const material=materialLabel(this.paint.spec,id);
  const stats=this.info.Field;
  const mix=hit.survey?.blend<1&&this.survey?.band.mixLabel(p.x,-p.z,this.paint.spec);
  const survey=hit.survey?'Solid section at '+this.high+' m · Density '+hit.survey.density.toFixed(2)+' / 31. '+(hit.survey.tied?'Multiple solid materials have equal weight here.':'This cross-section shows the dominant solid material.'):'The selected point is on the rendered surface.';
  return {stableId:[hit.survey?'strata':'voxel',this.info.Id,j,k,hit.survey?this.high:l,id].join(':'),worldId:this.info.Id,layer:'terrain',family:'VOXEL TERRAIN',
   name:material.toUpperCase(),subtype:hit.survey?'SOLID SECTION':m?.Hard?'BEDROCK':'VOXEL SURFACE',uuid:'',cellX:x,cellY:y,
   position:{x:p.x,y:-p.z,z:p.y},rotation:{x:0,y:0,z:0,w:1},bounds:{x:1,y:1,z:1},
   terrainFacts:{'Material ID':String(id),'Voxel chunk':[Math.floor(j/16),Math.floor(k/16),Math.floor(l/16)].join(', '),
    ...(m?{Hardness:m.Hard?'Indestructible':'Breakable'}:{}),
    ...(hit.survey?{'Survey height':this.high+' m','Density':hit.survey.density.toFixed(2)+' / 31'}:{}),
    ...(mix?{'Section blend':mix}:{})},
   lifecycle:'SAVED WORLD',source:'INSTALLED TILE + SAVED VOXELS',
   confidence:stats.Paths?'RECONSTRUCTED · APPROXIMATE VEIN EDGES':'RECONSTRUCTED SURFACE',
   description:material+' · Material '+id+' · Chunk '+[Math.floor(j/16),Math.floor(k/16),Math.floor(l/16)].join(', ')+
    '\n'+survey+' '+stats.Samples.toLocaleString()+' saved density and material edits apply across this world.'};
 }
 get retainedBytes(){
  return this.meshBytes+(this.field?.buffer?.byteLength||0)+(this.survey?.band?.data?.byteLength||0)+
   (this.paint?.colors?.image.data.byteLength||0)+(this.paint?.details?.image.data.byteLength||0);
 }
 diagnostics(){
  return {groups:this.group.children.length,finished:this.finished,triangles:this.triangles,retainedBytes:this.retainedBytes,fieldBytes:this.field?.buffer?.byteLength,
   textureCount:this.paint?.total,loaded:this.paint?.ready,failed:this.paint?.failed,queued:this.queue.length,error:this.error};
 }
 dispose(){
  if(this.disposed)return;
  this.disposed=true;this.controller.abort();this.reject?.(new DOMException('World changed','AbortError'));
  this.reject=null;this.worker?.terminate();this.worker=null;
  this.survey?.dispose();this.survey=null;
  this.water?.dispose();this.water=null;
  this.group.removeFromParent();
  for(const m of this.group.children)m.geometry.dispose();
  this.group.clear();this.paint?.dispose();this.paint=null;
  this.queue.length=0;this.hits.length=0;this.field=null;
 }
}
