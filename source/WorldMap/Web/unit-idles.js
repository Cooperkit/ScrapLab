import {decodeIdle,idlePositions,followJoint} from './unit-idle-data.js';

// The palette is indexed by original bind, shared by all instances of a
// character. Linear interpolation happens between adjacent authored poses.
// No animation event, forward motion, game AI or simulation runs here.
const declarations=`
uniform highp sampler2D unitPalette;
attribute vec3 unitRest;
attribute vec3 unitNormal;
attribute vec4 unitJoints;
attribute vec4 unitWeights;
attribute vec4 unitExtra;
attribute float unitFrame;
mat3x4 readPose(int bone, int frame) {
 ivec2 at=ivec2(3*bone,frame);
 return mat3x4(texelFetch(unitPalette,at,0),texelFetch(unitPalette,at+ivec2(1,0),0),texelFetch(unitPalette,at+ivec2(2,0),0));
}
mat3x4 samplePose(float joint,float w) {
 int frame=int(unitFrame); float blend=fract(unitFrame);
 mat3x4 a=readPose(int(joint),frame);
 mat3x4 b=readPose(int(joint),frame+1);
 return w*((1.0-blend)*a+blend*b);
}
mat3x4 bodyPose(){
 vec2 tail=unitExtra.zw*(1.0/65535.0);
 float total=dot(unitWeights,vec4(1.0))+tail.x+tail.y;
 mat3x4 pose=samplePose(unitJoints.x,unitWeights.x);
 if(unitWeights.y>0.0)pose+=samplePose(unitJoints.y,unitWeights.y);
 if(unitWeights.z>0.0)pose+=samplePose(unitJoints.z,unitWeights.z);
 if(unitWeights.w>0.0)pose+=samplePose(unitJoints.w,unitWeights.w);
 if(tail.x>0.0)pose+=samplePose(unitExtra.x,tail.x);
 if(tail.y>0.0)pose+=samplePose(unitExtra.y,tail.y);
 return pose*(1.0/max(.00001,total));
}
`;

function animatedSurface(source,texture){
 const material=source.clone();
 material.userData={...source.userData,scraplabOwnedTextures:[]};
 const compile=source.onBeforeCompile.bind(source);
 material.customProgramCacheKey=()=>source.customProgramCacheKey()+'|saved-idle-v1';
 material.onBeforeCompile=shader=>{
  compile(shader);
  shader.uniforms.unitPalette={value:texture};
  shader.vertexShader=declarations+shader.vertexShader
   .replace('#include <uv_vertex>','#include <uv_vertex>\nmat3x4 unitPose=bodyPose();')
   .replace('#include <beginnormal_vertex>','#include <beginnormal_vertex>\nobjectNormal=normalize(inverse(mat3(unitPose))*(unitNormal*2.0-1.0));')
   .replace('#include <begin_vertex>','#include <begin_vertex>\ntransformed=vec4(unitRest,1.0)*unitPose;');
 };
 return material;
}

function animatedPick(T,part,motion,geometry){
 const {data:d,frames,box}=motion;
 const world=new T.Matrix4(),local=new T.Matrix4(),inverse=new T.Matrix4(),ray=new T.Ray();
 const shape=new T.BufferGeometry(),scratch=new T.Mesh(shape,part.material),hits=[];
 const points=new T.BufferAttribute(new Float32Array(3*part.count),3);
 shape.setAttribute('position',points);
 shape.setAttribute('uv',geometry.attributes.uv);
 shape.boundingBox=box;shape.boundingSphere=geometry.boundingSphere;
 let last=-1;
 return function(raycaster,intersections){
  for(let i=0;i<this.count;i++){
   this.getMatrixAt(i,local);world.multiplyMatrices(this.matrixWorld,local);
   ray.copy(raycaster.ray).applyMatrix4(inverse.copy(world).invert());
   if(!ray.intersectsBox(box))continue;
   const frame=frames.array[i];
   if(frame!==last){idlePositions(d,frame,part.start,part.count,points.array);last=frame}
   scratch.matrixWorld.copy(world);
   scratch.raycast(raycaster,hits);
   for(const hit of hits){hit.object=this;hit.instanceId=i;intersections.push(hit)}
   hits.length=0;
  }
 };
}

function preparePart(T,part,motion){
 const {data:d,texture,box,frames}=motion,mesh=part.mesh,source=mesh.geometry;
 const start=part.start,count=part.count;
 const geometry=new T.BufferGeometry();
 for(const [k,a] of Object.entries(source.attributes))geometry.setAttribute(k,a);
 geometry.boundingBox=box;geometry.boundingSphere=box.getBoundingSphere(new T.Sphere());
 const skin=new T.InterleavedBuffer(d.skin.subarray(start*16,(start+count)*16),16);
 geometry.setAttribute('unitRest',new T.BufferAttribute(d.rest.subarray(3*start,3*(start+count)),3));
 geometry.setAttribute('unitNormal',new T.InterleavedBufferAttribute(skin,3,0,true));
 geometry.setAttribute('unitJoints',new T.InterleavedBufferAttribute(skin,4,4,false));
 geometry.setAttribute('unitWeights',new T.InterleavedBufferAttribute(skin,4,8,true));
 geometry.setAttribute('unitExtra',new T.InterleavedBufferAttribute(skin,4,12,false));
 geometry.setAttribute('unitFrame',frames);
 return {mesh,source,surface:part.material,originalRay:mesh.raycast,geometry,material:animatedSurface(part.material,texture),
  raycast:animatedPick(T,part,motion,geometry)};
}

function selectGeometry(motion,active){
 if(motion.active===active)return;
 for(const p of motion.parts){
  p.mesh.geometry=active?p.geometry:p.source;
  p.mesh.material=active?p.material:p.surface;
  p.mesh.raycast=active?p.raycast:p.originalRay;
  p.mesh.boundingSphere=null;
 }
 motion.active=active;
}
function releaseMotion(motion){
 if(!motion)return;
 selectGeometry(motion,false);
 for(const p of motion.parts){p.geometry.dispose();p.material.dispose()}
 motion.texture.dispose();
}

function eligible(entry){
 return entry.def.MotionRoute&&entry.ready&&entry.items?.length&&entry.idleIds?.size;
}
function phaseDelay(id){
 let delay=0;for(let k=0;k<id.length;k++)delay=(delay*31+id.charCodeAt(k))&65535;
 return ((delay*277)%1501);
}

export class UnitIdles{
 constructor(owner){
  this.owner=owner;this.busy=null;this.last=null;this.next=0;this.playing=0;this.failures=new Map();
  this.revision=0;this.loads=0;this.uploadMs=0;
 }
 allowed(){
  const o=this.owner;
  return o.visible&&o.ready&&o.camera?.isPerspectiveCamera&&!o.options.reducedMotion&&
   !o.disposed&&!globalThis.document?.hidden;
 }
 async load(entry,bytes,token){
  const o=this.owner,T=o.T,res=entry.reservations;
  const current=()=>entry.idleToken===token&&!entry.released&&o.entries.get(entry.key)===entry&&this.allowed();
  let staging=null,done=false;
  try{
   const route=entry.def.MotionRoute;
   const d=await entry.assets.decodePool.load('unit-idle',route,async()=>{
    const response=await fetch(route);if(!response.ok)throw Error('No verified loop');
    return decodeIdle(await response.arrayBuffer());
   });
   if(!current())return;
   if(d.id!==entry.def.Id||d.count!==entry.bodyVertices||!!entry.attachment!==(d.follow>=0))throw Error('Idle identity mismatch');
   // CPU buffer, VBOs, matrix texture and the on-demand picking cache.
   const extra=d.palette.buffer.byteLength*2+12*d.count;
   if(!res.resize(entry.key,bytes+extra,o.limits))return;
   const texture=new T.DataTexture(d.palette,d.bones*3,d.frames,T.RGBAFormat,T.FloatType);
   texture.minFilter=T.NearestFilter;texture.magFilter=T.NearestFilter;texture.generateMipmaps=false;texture.needsUpdate=true;
   const frames=new T.InstancedBufferAttribute(new Float32Array(o.limits.instances),1);
   frames.setUsage(T.DynamicDrawUsage);
   const box=new T.Box3(new T.Vector3(...d.min),new T.Vector3(...d.max));
   staging={data:d,texture,frames,box,parts:[],active:false,time:0,used:performance.now(),delays:new Map()};
   for(const part of entry.parts)if(!part.attachment)staging.parts.push(preparePart(T,part,staging));
   if(entry.attachment){
    staging.position=new T.Matrix4();staging.bone=new T.Matrix4();
    staging.offset=new T.Matrix4().makeTranslation(...entry.attachment.Offset).scale(new T.Vector3(...entry.attachment.Scale));
   }
   const batcher=entry.assets.renderBatcher;
   if(batcher?.warmup)await batcher.warmup(staging.parts.map(({geometry,material})=>({
    geometry,material,isInstancedMesh:true,instanceColor:null,morphTexture:null
   })));
   if(!current())return;
   entry.motion=staging;staging=null;done=true;this.loads++;
  }catch(error){if(current()&&error.name!=='AbortError')this.failures.set(entry.key,error.message)}
  finally{
   releaseMotion(staging);
   if(!done&&entry.idleToken===token&&!entry.released)res.resize(entry.key,bytes,o.limits);
   if(this.busy===token)this.busy=null;
  }
 }

 stop(entry){
  const m=entry.motion;if(!m?.active)return;
  selectGeometry(m,false);
  if(entry.attachment)this.placeAttachment(entry,m,true);
  this.revision++;
 }
 drop(entry){
  if(!entry.idleToken)return;
  this.stop(entry);
  releaseMotion(entry.motion);entry.motion=null;entry.idleToken=null;
  if(!entry.released&&entry.baseBytes)entry.reservations.resize(entry.key,entry.baseBytes,this.owner.limits);
 }
 trim(){
  for(const entry of this.owner.entries.values())this.drop(entry);
  this.next=performance.now()+600;
 }
 placeAttachment(entry,m,reset=false){
  const o=this.owner;
  for(const part of entry.parts){
   if(!part.attachment)continue;
   for(let i=0;i<entry.items.length;i++){
    m.position.makeRotationY(entry.angles[i]);
    const pos=entry.items[i].entity.position;
    m.position.setPosition(pos.x,pos.z,-pos.y);
    const local=reset?part.local:followJoint(m.data,m.frames.array[i],m.bone).multiply(m.offset);
    part.mesh.setMatrixAt(i,m.position.multiply(local));
   }
   part.mesh.instanceMatrix.needsUpdate=true;part.mesh.boundingSphere=null;
  }
 }
 tick(now,reduced){
  const o=this.owner,enabled=!reduced&&this.allowed(),dt=this.last===null?0:Math.max(0,Math.min(100,now-this.last));
  this.last=enabled?now:null;this.playing=0;
  let load=null;
  for(const entry of o.entries.values()){
   if(!enabled||!eligible(entry)){
    if(entry.motion){
     this.stop(entry);
     if(now-entry.motion.used>3000||reduced)this.drop(entry);
    }
    continue;
   }
   const m=entry.motion;
   if(!m){
    if(!this.busy&&!o.active&&!this.failures.has(entry.key)&&now>=this.next&&
      (!load||entry.items[0].priority<load.items[0].priority))load=entry;
    continue;
   }
   if(!m.uploaded){
    const start=performance.now();
    o.options.renderer.initTexture(m.texture);
    this.uploadMs=Math.max(this.uploadMs,performance.now()-start);m.uploaded=true;
   }
   m.used=now;m.time+=dt;
   if(!m.active){selectGeometry(m,true);this.revision++}
   const n=m.data.frames-1,cycle=m.data.seconds*1000;
   let changed=false;
   for(const id of m.delays.keys())if(!entry.idleIds.has(id))m.delays.delete(id);
   for(let i=0;i<entry.items.length;i++){
    const key=entry.items[i].entity.stableId;
    if(!entry.idleIds.has(key)){
     if(m.frames.array[i]!==0){m.frames.array[i]=0;changed=true}
     continue;
    }
    let origin=m.delays.get(key);
    if(origin===undefined){origin=m.time+phaseDelay(key);m.delays.set(key,origin)}
    const t=Math.max(0,m.time-origin)%cycle;
    const frame=Math.fround(Math.min(n-.0001,t*n/cycle));
    if(frame!==m.frames.array[i]){m.frames.array[i]=frame;changed=true}
    this.playing++;
   }
   if(changed)m.frames.needsUpdate=true;
   if(entry.attachment)this.placeAttachment(entry,m);
  }
  if(load){
   this.next=now+400;
   const bytes=load.baseBytes;
   if(!bytes||!load.reservations.resize(load.key,bytes+44*load.bodyVertices+4*1048576+128,o.limits))return;
   const token=this.busy=load.idleToken={};
   this.load(load,bytes,token);
  }
 }
 diagnostics(){return {playing:this.playing,loads:this.loads,preparing:!!this.busy,peakUploadMs:this.uploadMs,
  failures:[...this.failures].map(([key,reason])=>({key,reason}))}}
}
