import {ISO} from './voxel-data.js';
import {PARTICLE_STRIDE,PATH_WIDTH,PATH_STEPS,particleCenter,clamp} from './particle-data.js';

// Physics is a read-only snapshot. Only actual loaded geometry participates.
// The user can inspect a slice through a room without cutting holes in it.
const pause=()=>new Promise(resolve=>setTimeout(resolve,0));
// Bounds belong to the immutable placed source. Validate the transform and
// local bounds before reuse and let the mesh owner govern their lifetime.
const placed=new WeakMap();
let nextIdentity=0;
const pageBytes=256*15*8,maximumPages=256;
const identities=new WeakMap();
function token(obj){
 if(!obj||typeof obj!=='object')return 0;
 let id=identities.get(obj);
 if(!id){id=++nextIdentity;identities.set(obj,id)}
 return id;
}
function collider(m){
 const d=m.userData,mat=m.material;
 return d?.assetExact&&mat?.depthWrite&&!mat.transparent&&!(mat.alphaTest>0)&&
  d.family!=='vegetation'&&!d.assetDecal&&!d.assetLiquid&&!d.assetOcclusionOnly&&d.family!=='ground';
}
function* instances(T,m,deadline){
 const g=m.geometry,b=g.boundingBox;
 if(!b||b.isEmpty())return null;
 const n=m.isInstancedMesh?m.count:1,v=m.instanceMatrix?.version;
 let record=placed.get(m);
 if(record&&record.g===g&&record.version===v&&record.n===n&&record.box===b&&
    record.instances===m.instanceMatrix&&record.world.equals(m.matrixWorld))return record;
 if(!n||n>131072)return null;
 const bounds=new Float64Array(n*6),world=m.matrixWorld.clone(),mat=new T.Matrix4(),combined=new T.Box3(),q=new T.Box3();
 for(let j=0;j<n;j++){
  if((j&255)===0&&performance.now()>=deadline())yield;
  if(m.isInstancedMesh){m.getMatrixAt(j,mat);mat.premultiply(world)}else mat.copy(world);
  q.copy(b).applyMatrix4(mat);
  q.min.toArray(bounds,j*6);q.max.toArray(bounds,j*6+3);
  combined.union(q);
 }
 record={g,box:b,n,instances:m.instanceMatrix,version:v,world,bounds,combined};
 placed.set(m,record);
 return record;
}
export class ContactWorld{
 constructor(T,assets){
  this.T=T;this.assets=assets;this.terrain=assets.terrain;
  this.water=[];this.groups=[];this.deadline=Infinity;this.until=()=>this.deadline;
  this.swept=new T.Box3();this.ray=new T.Ray();this.cells=new Map();this.faceCount=0;this.peak=0;this.facesScanned=0;this.visits=0;
  this.p0=new T.Vector3();this.p1=new T.Vector3();this.p2=new T.Vector3();
  this.point=new T.Vector3();this.bounds=new T.Box3();this.end=new T.Vector3();
  this.delta=new T.Vector3();this.instance=new T.Matrix4();
  this.relative=new T.Vector3();this.test=new T.Vector3();this.segment=new T.Box3();
  for(const ch of assets.chunks?.values()||[]){
   if(ch.disposed||!ch.group||!ch.meshes)continue;
   for(const v of ch.waterVolumes||[])this.water.push(v);
   if(!ch.meshes.staticModels?.size&&!ch.meshes.staticModels?.length)continue;
   const box=ch.meshes.prepareRayBounds?.(T,ch.group,assets.renderBatcher?.transformRevision);
   this.groups.push({ch,box});
  }
 }
 // Compare only physical inputs for the swept volume. IDs are weak and
 // local to this session, so keeping a path cannot keep a chunk alive.
 *signature(box,water){
  const t=this.terrain,parts=[token(t),token(t?.voxels?.field)];
  if(water)for(const v of this.water)parts.push(token(v));
  if(!box.isEmpty()){
   if(!t?.indoor&&t?.closeProfiles){
    const x0=Math.floor((box.min.x-.13)/64),x1=Math.floor((box.max.x+.13)/64);
    const y0=Math.floor((-box.max.z-.13)/64),y1=Math.floor((-box.min.z+.13)/64);
    if((x1-x0+1)*(y1-y0+1)>256)return null;
    for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){
     const cell=t.cellAt(x*64+32,y*64+32);
     parts.push(token(t.closeProfiles.get(cell?.profileId)));
    }
   }
   if(!water){
    let n=0;
    for(const {ch,box:b} of this.groups){
     if(ch.disposed||b&&!box.intersectsBox(b))continue;
     for(const m of ch.meshes.staticModels||[]){
      if((++n&63)===0&&performance.now()>=this.deadline)yield;
      if(ch.disposed)break;
      if(!collider(m))continue;
      const g=m.geometry;
      if(!g.boundingBox)g.computeBoundingBox();
      const rec=yield* instances(this.T,m,this.until);
      if(rec&&box.intersectsBox(rec.combined)){
       parts.push(token(rec),g.drawRange.start,g.drawRange.count);
       if(parts.length>3072)return null;
      }
     }
    }
   }
  }
  return parts.join('/');
 }
 waterAt(p){
  this.swept.expandByPoint(p);
  let highest=-Infinity;
  for(const v of this.water){
   if(v.center.y<=highest)continue;
   const loc=this.relative.copy(p).sub(v.center).applyQuaternion(v.inverse);
   if(Math.abs(loc.x)<=v.halfX+.01&&Math.abs(loc.y)<=v.halfY+.01)highest=v.center.y;
  }
  return highest;
 }
 solid(p){
  const t=this.terrain;
  if(!t)return null;
  const field=t.voxels?.field;
  if(field&&field.density(p.x,-p.z,p.y)>=ISO)return true;
  if(t.indoor)return field?false:null;
  if(!t.cellAt?.(p.x,-p.z))return field?false:null;
  const z=t.heightAt(p.x,-p.z);
  return Number.isFinite(z)?p.y<=z:null;
 }
 normal(p,dir){
  const q=this.test,T=this.T,d=.12;
  const n=new T.Vector3();
  for(const k of ['x','y','z']){
   q.copy(p);q[k]-=d;const a=this.solid(q);
   q[k]+=2*d;const b=this.solid(q);
   if(a!=null&&b!=null)n[k]=Number(a)-Number(b);
  }
  if(!n.lengthSq())n.set(0,1,0);
  n.normalize();return n.dot(dir)>0?n.negate():n;
 }
 // Cache small segment neighbourhoods for the lifetime of this stage.
 // Adjacent sparks test a few of the same faces thousands of times. Keep
 // world coordinates in doubles, and only expand the actual draw ranges.
 *cellFaces(region,hit){
  const {T,bounds,p0,p1,p2,instance}=this;
  const q=new T.Box3();let n=0;
  const pages=[];
  let list=null,used=0;
  for(const {box,ch} of this.groups){
   if(ch.disposed||box&&!region.intersectsBox(box))continue;
   for(const m of ch.meshes.staticModels||[]){
    if((++n&63)===0&&performance.now()>=this.deadline)yield;
    if(ch.disposed)break;
    if(!collider(m))continue;
    const g=m.geometry;
    if(!g.boundingBox)g.computeBoundingBox();
    const rec=yield* instances(T,m,this.until);
    if(!rec||ch.disposed||!region.intersectsBox(rec.combined))continue;
    const {bounds:spans}=rec,ix=g.index,p=g.attributes.position,start=g.drawRange.start;
    const stop=Math.min(ix?ix.count:p.count,start+g.drawRange.count);
    for(let j=0;j<rec.n;j++){
     if((j&255)===255&&performance.now()>=this.deadline)yield;
     bounds.min.fromArray(spans,j*6);bounds.max.fromArray(spans,j*6+3);
     if(!region.intersectsBox(bounds))continue;
     if(m.isInstancedMesh){m.getMatrixAt(j,instance);instance.premultiply(rec.world)}
     else instance.copy(rec.world);
     this.facesScanned+=Math.floor((stop-start)/3);
     for(let k=start;k+2<stop;k+=3){
      if((k-start)%1536===0&&performance.now()>=this.deadline)yield;
      p0.fromBufferAttribute(p,ix?ix.getX(k):k).applyMatrix4(instance);
      p1.fromBufferAttribute(p,ix?ix.getX(k+1):k+1).applyMatrix4(instance);
      p2.fromBufferAttribute(p,ix?ix.getX(k+2):k+2).applyMatrix4(instance);
      q.min.copy(p0).min(p1).min(p2);
      q.max.copy(p0).max(p1).max(p2);
      if(!region.intersectsBox(q))continue;
      if(!list||used===list.length){
       if(pages.length===maximumPages){
        pages.overflow=true;
        if(this.segment.intersectsBox(q))this.testTriangle(hit);
        continue;
       }
       if(this.faceCount+pages.length>=maximumPages){this.cells.clear();this.faceCount=0}
       list=new Float64Array(256*15);pages.push(list);used=0;
       this.peak=Math.max(this.peak,(pages.length+this.faceCount)*pageBytes);
      }
      q.min.toArray(list,used);q.max.toArray(list,used+3);
      p0.toArray(list,used+6);p1.toArray(list,used+9);p2.toArray(list,used+12);
      used+=15;
     }
    }
   }
  }
  if(list)pages[pages.length-1]=list.subarray(0,used);
  return pages;
 }
 testTriangle(hit){
  const {T,ray,p0,p1,p2,point}=this;
  if(!ray.intersectTriangle(p0,p1,p2,false,point))return;
  const distance=point.distanceTo(ray.origin);
  if(distance>=hit.length*hit.at||distance<.001)return;
  hit.at=distance/hit.length;
  hit.normal??=new T.Vector3();
  T.Triangle.getNormal(p0,p1,p2,hit.normal);
  if(hit.normal.dot(this.delta)>0)hit.normal.negate();
 }
 *modelHit(a,b,length){
  if(!this.groups.length)return null;
  const {T,segment,ray,p0,p1,p2,point}=this;
  segment.makeEmpty().expandByPoint(a).expandByPoint(b);
  ray.origin.copy(a);ray.direction.copy(this.delta).multiplyScalar(1/length);
  const {min:lo,max:hi}=segment;
  // Include a half-metre skirt so most short segments can reuse a cell.
  const x=2*Math.floor(lo.x*.5),y=2*Math.floor(lo.y*.5),z=2*Math.floor(lo.z*.5);
  const dx=Math.ceil(Math.max(1,hi.x-x-.5)*.5)*2,dy=Math.ceil(Math.max(1,hi.y-y-.5)*.5)*2,dz=Math.ceil(Math.max(1,hi.z-z-.5)*.5)*2;
  const key=[x,y,z,dx,dy,dz].join('/');
  const hit={length,normal:null,at:1};
  let pages=this.cells.get(key);
  if(!pages){
   const region=new T.Box3(new T.Vector3(x-.5,y-.5,z-.5),new T.Vector3(x+dx+.5,y+dy+.5,z+dz+.5));
   pages=yield* this.cellFaces(region,hit);this.visits++;
   // Overflow faces have already been tested against this ray only.
   if(this.cells.size>=192){this.cells.clear();this.faceCount=0}
   if(!pages.overflow){this.cells.set(key,pages);this.faceCount+=pages.length}
  }
  for(const v of pages){
   if(performance.now()>=this.deadline)yield;
   for(let k=0;k<v.length;k+=15){
    if(v[k]>hi.x||v[k+1]>hi.y||v[k+2]>hi.z||v[k+3]<lo.x||v[k+4]<lo.y||v[k+5]<lo.z)continue;
    p0.fromArray(v,k+6);p1.fromArray(v,k+9);p2.fromArray(v,k+12);
    this.testTriangle(hit);
   }
  }
  return hit.normal?hit:null;
 }
 *trace(a,b,water=false){
  this.swept.expandByPoint(a).expandByPoint(b);
  const len=this.delta.subVectors(b,a).length();
  if(len<.00001)return null;
  let result=null;
  if(water&&b.y>a.y){
   const level=this.waterAt(a);
   if(a.y<level&&level<=b.y)result={at:(level-a.y)/(b.y-a.y),normal:new this.T.Vector3(0,-1,0)};
  }
  if(!water){
   const hit=yield* this.modelHit(a,b,len);
   if(hit)result=hit;
  }
  const steps=Math.min(512,Math.max(1,Math.ceil(len/.42)));
  let before=this.solid(a);
  for(let i=1;i<=steps;i++){
   const at=i/steps;
   if(result&&(i-1)/steps>=result.at)break;
   const solid=this.solid(this.test.lerpVectors(a,b,at));
   if(solid===true&&before===false){
    let low=(i-1)/steps,high=at;
    for(let k=0;k<10;k++){
     const t=(low+high)*.5;
     if(this.solid(this.test.lerpVectors(a,b,t)))high=t;else low=t;
    }
    if(!result||high<result.at){
     const p=new this.T.Vector3().lerpVectors(a,b,low);
     result={at:low,normal:this.normal(p,this.delta)};
    }
    break;
   }
   before=solid;
  }
  return result;
 }
}

// Simulate the residual from the authored trajectory, leaving its analytic
// curve, velocity and drag in the shader. A particle that never hits a
// surface needs no extra GPU samples. Dying particles need one scalar only.
export function trajectory(world,compiled,i,e){
 const iter=traceTrajectory(world,compiled,i,e);
 for(;;){const step=iter.next();if(step.done)return step.value}
}
function* traceTrajectory(world,compiled,i,e){
 const {T}=world,{data,curves,rows}=compiled;
 const o=i*PARTICLE_STRIDE,phase=data[o+7],life=data[o+3];
 const position=t=>new T.Vector3().fromArray(particleCenter(data,i,Math.min(life-.000001,t)-phase,curves,rows));
 const a=position(0),water=e.water_mask==='under_water';
 if(water&&!(a.y<world.waterAt(a)))return {death:.00001};
 // Straight, accelerating droplets and rising bubbles can be swept in
 // one segment and then inverted to find the first contact time.
 if(e.collision==='die'&&!data[o+4]&&!data[o+5]&&!data[o+6]&&
    !e.effects?.some(x=>x.name==='Velocity'&&x.enabled!==false)){
  const b=position(life),hit=yield* world.trace(a,b,water);
  if(!hit)return null;
  const r=a.distanceTo(b)*hit.at;
  let lo=0,hi=life;
  for(let j=0;j<16;j++){
   const t=(lo+hi)*.5;
   if(position(t).distanceTo(a)<r)lo=t;else hi=t;
  }
  return {death:Math.max(.00001,hi)};
 }
 let path=null,last=a.clone(),rest=false,impacts=0;
 const correction=new T.Vector3(),next=new T.Vector3(),dv=new T.Vector3(),step=life/PATH_STEPS;
 const debris=e.particle==='debris',bounce=clamp(Number(e.bounce??(debris?.35:.5)),0,1);
 for(let k=1;k<=PATH_STEPS;k++){
  if((k&7)===0&&performance.now()>=world.deadline)yield;
  const t=k*step,free=position(t);
  if(!rest){
   dv.subVectors(free,last).add(correction);
   next.copy(a).add(dv);
   const hit=t>=Number(e.phasing_time||0)?(yield* world.trace(a,next,water)):null;
   if(hit){
    if(e.collision==='die')return {death:Math.max(.00001,t-step*(1-hit.at))};
    if(!path){
     path=new Float32Array(PATH_WIDTH*4);
     path.set([0,life,life,2]);
     for(let j=0;j<=PATH_STEPS;j++)path[j*4+7]=1;
    }
    a.lerp(next,hit.at).addScaledVector(hit.normal,.002);
    const incoming=dv.dot(hit.normal);
    dv.addScaledVector(hit.normal,-(1+bounce)*Math.min(0,incoming));
    if(debris)dv.multiplyScalar(.78);
    rest=++impacts>=8||debris&&dv.length()<.08;
    if(!rest)a.addScaledVector(dv,1-hit.at);
    correction.copy(dv).sub(free).add(last);
   }else a.copy(next);
   correction.multiplyScalar(Math.exp(-Math.max(0,data[o+27])*step));
  }
  if(path)next.subVectors(a,free).toArray(path,4+k*4);
  last=free;
 }
 return path?{path}:null;
}

export function attachContacts(paths,data,start,contacts){
 for(let j=0;j<contacts.length;j++){
  const hit=contacts[j];
  if(!hit)continue;
  const o=(start+j)*PARTICLE_STRIDE;
  if(hit.death!=null)data[o+44]=-hit.death;
  if(hit.path){paths.push(hit.path);data[o+55]+=2*paths.length}
 }
}

// A revision is published after settling. Chunks can arrive in bursts and
// should not restart all of the effect work on every placement.
export class ParticleContacts{
 constructor(host){
  this.host=host;this.revision=0;this.last=-Infinity;this.fields=0;this.paths=0;this.deaths=0;this.maxStep=0;
  this.cached=new Map();this.used=0;this.reused=0;this.misses=0;this.peak=0;this.scanned=0;this.cellCount=0;
 }
 sourceStamp(){
  const a=this.host.assets,t=a.terrain;
  let count=0,models=0,volumes=0,sequence=0;
  for(const c of a.chunks?.values()||[]){
   if(c.disposed)continue;
   count++;models+=c.meshes?.staticModels?.size||0;volumes+=c.waterVolumes?.length||0;
   sequence=Math.imul(sequence^((c.group?.id||0)+(c.meshes?.modelRevision||0)*97),16777619);
  }
  const water=a.detailedWaterVisible?.()??true;
  return [water,token(t),count,models,volumes,sequence,a.renderBatcher?.transformRevision,token(t?.voxels?.field),t?.closeProfileRevision].join('/');
 }
 update(now){
  if(now-this.last<250)return;
  this.last=now;
  const stamp=this.sourceStamp(),water=this.host.assets.detailedWaterVisible?.()??true;
  if(stamp!==this.pending){this.pending=stamp;this.changed=now}
  if(water!==this.water||stamp!==this.stamp&&now-this.changed>=500){
   if(water!==this.water)this.clear();
   this.stamp=stamp;this.water=water;this.revision++;
   this.host.dirty=true;
  }
 }
 async prepare(selected,current){
  const involved=selected.filter(s=>s.e.contact);
  if(!involved.length)return;
  const h=this.host,revision=this.revision;
  let scene=null,since;
  const source=this.sourceStamp();
  const open=()=>{
   if(scene)return;
   since=performance.now();scene=new ContactWorld(h.T,h.assets);scene.deadline=since+1.6;
   this.fields++;
  };
  const signature=async (box,water)=>{
   open();
   const iter=scene.signature(box,water);
   let step;
   while(!(step=iter.next()).done){
    this.maxStep=Math.max(this.maxStep,performance.now()-since);
    await pause();if(!current())return null;
    since=performance.now();scene.deadline=since+1.6;
   }
   return step.value;
  };
  for(const item of involved){
   if(!current())return;
   const emitter=item.e.motionSource||item.e;
   const key=[item.p.Id??item.p.id,emitter.id,item.count].join('/');
   const cached=this.cached.get(key),water=item.e.water_mask==='under_water';
   if(cached){
    const matches=cached.source===source||cached.signature===await signature(cached.swept,water);
    if(!current())return;
    this.cached.delete(key);
    if(matches){
     item.contacts=cached.contacts;cached.source=source;
     this.cached.set(key,cached);this.reused++;
     continue;
    }
    this.used-=cached.bytes;
   }
   this.misses++;
   open();scene.swept.makeEmpty();
   const sample=h.compile([{...item,e:emitter}],[],[],false,true);
   item.contacts=[];
   for(let i=0;i<item.count;i++){
    if(!current())return;
    const iter=traceTrajectory(scene,sample,i,emitter);
    let step;
    while(!(step=iter.next()).done){
     this.maxStep=Math.max(this.maxStep,performance.now()-since);
     await pause();if(!current())return;
     since=performance.now();scene.deadline=since+1.6;
    }
    const hit=step.value;
    if(hit?.death!=null)this.deaths++;else if(hit?.path)this.paths++;
    item.contacts.push(hit);
    const now=performance.now();
    this.maxStep=Math.max(this.maxStep,now-since);
    if(now>=scene.deadline){await pause();since=performance.now();scene.deadline=since+1.6}
   }
   if(!current()||this.revision!==revision)continue;
   const local=await signature(scene.swept,water);
   if(!current()||this.revision!==revision||local==null||source!==this.sourceStamp())continue;
   const bytes=item.contacts.reduce((total,contact)=>total+64+(contact?.path?.byteLength||0),512+2*(source.length+local.length+key.length));
   if(bytes>4*1024*1024)continue;
   while(this.cached.size&&(this.cached.size>=128||this.used+bytes>4*1024*1024)){
    const oldest=this.cached.keys().next().value;
    this.used-=this.cached.get(oldest).bytes;this.cached.delete(oldest);
   }
   const previous=this.cached.get(key);
   if(previous)this.used-=previous.bytes;
   this.cached.set(key,{bytes,contacts:item.contacts,source,signature:local,swept:scene.swept.clone()});this.used+=bytes;
  }
  if(scene){
   this.peak=Math.max(this.peak,scene.peak);
   this.scanned+=scene.facesScanned;this.cellCount+=scene.visits;
  }
 }
 clear(){this.cached.clear();this.used=0}
 diagnostics(){return {revision:this.revision,staged:this.fields,deaths:this.deaths,bounces:this.paths,maxStep:this.maxStep,
  cacheBytes:this.used,hits:this.reused,misses:this.misses,peakPages:this.peak,triangles:this.scanned,regions:this.cellCount}}
}
