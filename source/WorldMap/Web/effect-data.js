import {clamp,vector,color,curvePoints,sampleCurve,CURVE_SAMPLES} from './particle-data.js';

export const EFFECT_LIMITS={
 HIGH:{instances:1024,triangles:250000,draws:24,renderables:64,solidDraws:16,bytes:160*1024*1024,lights:4},
 BALANCED:{instances:512,triangles:100000,draws:12,renderables:32,solidDraws:8,bytes:32*1024*1024,lights:2},
 LOW:{instances:128,triangles:25000,draws:6,renderables:12,solidDraws:4,bytes:16*1024*1024,lights:0}
};
export const field=(o,k)=>o?.[k]??o?.[k[0].toUpperCase()+k.slice(1)];
export const point=p=>['x','y','z'].map(k=>Number(field(p,k))||0);
export const eligible=(p,time=.5)=>{const r=field(p,'timeOfDay');if(!r||r.length!==2)return true;const inside=r[0]<=r[1] ? time>=r[0]&&time<=r[1] : time>=r[0]||time<=r[1];return inside!==!!field(p,'inverseTimeOfDay')};
export function effectColor(value,fallback=[1,1,1,1]){
 if(typeof value==='string'){const hex=value.replace(/^#/,'');if(/^[0-9a-f]{6}([0-9a-f]{2})?$/i.test(hex))return [0,2,4,6].map((i,j)=>i<hex.length?parseInt(hex.slice(i,i+2),16)/255:fallback[j]);}
 return color(value,fallback);
}
// Some projected meshes author the glow color only on their main laser
// material. A white additive default would saturate every overlapping cloud.
// Use that primary material as a bounded fallback, without enabling any
// disabled operator or overriding a child's own color source.
export function tintLaserClouds(components,emitters){
 for(const e of emitters||[]){
  if(e.birth?.particle!=='mesh'||e.blend!==1||!e.glowStrength||e.color!=null||
     e.start_color||e.gradient||(e.params&2)||e.effects?.some(op=>op.name==='Color'&&op.toggle!==false&&op.enabled!==false))continue;
  const parent=components.find(c=>c.kind==='mesh'&&c.id===e.birth.id);
  const laser=parent?.slots?.[0]?.custom?.laser,base=laser?.baseColor;
  if(!(laser?.glowStrength>0&&base?.length===4&&base[3]>0)||!base.every(Number.isFinite))continue;
  const layers=Math.max(1,e.subSchedule?.per||1);
  e.tint=[base[0],base[1],base[2],Math.min(1/layers,base[3]*laser.glowStrength)];
 }
}

// Certain flying effects are authored as one moving body with pairs
// of opposing, one-slot wing surfaces. They need a common trajectory,
// including the contact path, even when one sheet disables its own
// velocity operators. Never infer a group from proximity alone.
export function joinWingMotion(components,sheets){
 if(!sheets?.length)return false;
 const bodies=components.filter(c=>c.kind==='mesh'&&c.emitter?.slots===1&&c.emitter.contact);
 if(bodies.length!==1)return false;
 const body=bodies[0].emitter;
 const stationary=e=>!e.birth&&e.keep_local&&e.velocity.every(x=>!x)&&e.force.every(x=>!x)&&
  e.slots===1&&e.contact&&e.collision==='bounce'&&e.life[1]===0&&e.chance===1;
 if(!stationary(body))return false;
 const root=body.id.slice(0,body.id.lastIndexOf(':')+1);
 const wings=sheets.filter(e=>e.id.startsWith(root)&&e.billboard===4);
 if(!root||wings.length!==4)return false;
 const motion=e=>(e.effects||[]).filter(op=>op.name==='Velocity');
 const ref=motion(body);
 const same=(a,b)=>a.length===b.length&&a.every((n,i)=>n===b[i]);
 if(!ref.length||!wings.every(e=>{
  if(!stationary(e)||!same(body.life,e.life)||e.clockRate!==body.clockRate||
     e.delay!==body.delay||e.effect_delay!==body.effect_delay||e.quality!==body.quality||
     !same(e.euler,body.euler)||!same(e.offset,body.offset)||!same(e.effectDirection,body.effectDirection)||
     Math.hypot(...e.pos.map((x,i)=>x-body.pos[i]))>.04)return false;
  const ops=motion(e);
  return ops.length===ref.length&&ops.every((o,i)=>o.axis===ref[i].axis&&
   o.repeat_time===ref[i].repeat_time&&o.control_point?.length===ref[i].control_point?.length)&&
   wings.some(other=>Math.hypot(...other.dir.map((v,i)=>v+e.dir[i]))<.0001);
 }))return false;
 let reach=body.extent;
 for(let i=0;i<CURVE_SAMPLES;i++){
  const at=(2*CURVE_SAMPLES+i)*4;
  reach=Math.max(reach,Math.hypot(body.curve[at],body.curve[at+1],body.curve[at+2])*body.life[0]);
  for(const e of wings){
   e.curve[at]=body.curve[at];e.curve[at+1]=body.curve[at+1];e.curve[at+2]=body.curve[at+2];
  }
 }
 body.extent=reach;
 for(const e of wings){e.motionSource=body;e.worldMotion=body.worldMotion;e.extent=Math.max(e.extent,reach)}
 return true;
}

export function particleTint(e,override){
 if(!(e.params&2)||override==null)return e.tint;
 const amount=clamp(Number(e.color_fraction??1),0,1);
 const value=effectColor(override,e.tint);
 return e.tint.map((x,i)=>x+(value[i]-x)*amount);
}
export function parameters(c,p){return {...c.defaults,...field(p,'parameters')}}
export function timeline(curve,time,fallback){
 const points=(curve?.timeline||[]).filter(p=>Number.isFinite(p.time)).map(p=>[p.time,p.value]).sort((a,b)=>a[0]-b[0]);if(!points.length)return fallback;
 const end=points.at(-1)[0],t=Math.max(0,time)*Number(curve.speed??1),phase=curve.loop&&end>0?t%end:Math.min(t,end);return sampleCurve(points,phase,fallback);
}
export function normalizeEffectAsset(raw){
 const d={};for(const [k,v] of Object.entries(raw||{}))d[k[0].toLowerCase()+k.slice(1)]=v;
 d.id=d.definitionId;d.model=d.modelRoute;d.poseModel=d.poseModelRoute;d.diffuse=d.diffuseRoute;d.normal=d.normalRoute;d.asg=d.asgRoute;d.kind='ASSET';d.family='structures';d.mesh=!!d.meshSupported;
 d.submeshes=(d.submeshes||[]).map(raw=>{const s={};for(const[k,v]of Object.entries(raw))s[k[0].toLowerCase()+k.slice(1)]=v;s.diffuse=s.diffuseRoute;s.asg=s.asgRoute;s.normal=s.normalRoute;s.detailNormal=s.detailNormalRoute;s.alpha=s.alphaCutout;return s});return d;
}
export function componentRoutes(c){const d=c.asset;return [...new Set([d.model,c.emitter?.emission_mesh,...(c.poses||[d.poseModel]),...d.submeshes.flatMap(s=>[s.diffuse,s.asg,s.normal,s.detailNormal]),...(c.slots||[]).flatMap(s=>Object.values(s.textures||{}))].filter(Boolean))]}
// A sculpted splash, its additional animated sheets and its spray share
// the same local units. This does not change the position of the tile anchor.
export function splashUnits(components){
 const local=new Set();
 for(const c of components)if(c.kind==='mesh'&&c.asset?.submeshes?.some(s=>/^(?:Lavapuddle_Scroll_alpha_pose|[0-9]+pose_LcapAsgLcapMasked_scroll_alpha)/i.test(s.material)))
  local.add(String(c.id).split(':',2).join(':'));
 for(const c of components)if(c.kind==='mesh'&&local.has(String(c.id).split(':',2).join(':')))c.emitter.systemUnit=.25;
}
// Selection and particle initialization must agree. Some effects are anchored
// in another room, with the actual emitter 20+ metres from the tile node.
export function areaScale(e,scale){
 if(e.systemUnit)scale=scale.map(v=>v*e.systemUnit);
 if(e.birth?.areaHandle)e=e.birth;
 if(!e.areaHandle)return scale;
 return scale.map((v,i)=>Math.abs(v)>=8&&Math.abs(Math.abs(v)-Math.max(...e.box.map(Math.abs)))<.001&&
  scale.some(n=>Math.abs(n)<=1)?Math.sign(v):v);
}
// Renderable components and the emitters around them use the same local
// Z axis. A placement rotates the assembled effect into the world.
export function componentRotation(T,angles,direction){
 const q=new T.Quaternion().setFromEuler(new T.Euler(...angles.map(v=>v*Math.PI/180)));
 if(direction[0]===0&&direction[1]===0&&direction[2]>=0)return q;
 const dir=new T.Vector3(...direction).normalize();
 return q.multiply(new T.Quaternion().setFromUnitVectors(new T.Vector3(0,0,1),dir));
}
const origins=new WeakMap();
export function emitterCenter(T,out,p,e,x,y,z){
 if(!e.moved)return out.set(x,z,-y);
 let list=origins.get(p);
 if(!list)origins.set(p,list=new WeakMap());
 let at=list.get(e);
 if(!at){
  const r=field(p,'rotation')||{},q=new T.Quaternion(+field(r,'x')||0,+field(r,'y')||0,+field(r,'z')||0,field(r,'w')??1).normalize();
  const sc=new T.Vector3(...areaScale(e,point(field(p,'scale'))).map(v=>Math.max(.001,Math.abs(v))));
  const off=new T.Vector3(...e.offset).multiply(sc).applyQuaternion(q);
  const eq=componentRotation(T,e.euler,e.effectDirection);
  const origin=new T.Vector3(...e.pos);
  if(e.birth)origin.add(new T.Vector3(...e.birth.pos));
  off.add(origin.multiply(sc).applyQuaternion(q.multiply(eq)));
  at=new T.Vector3(x+off.x,z+off.z,-y-off.y);list.set(e,at);
 }
 return out.copy(at);
}

export function meshMotion(e){
 const frames=new Float32Array(CURVE_SAMPLES*4),turns=new Float32Array(frames.length);
 const ops=(e.effects||[]).filter(o=>o.toggle!==false&&o.enabled!==false),anim=ops.find(o=>o.name==='TextureAnimator');
 const points=o=>curvePoints({...o,control_point:o?.graph||o?.control_point});
 const atlas=points(anim),poses=[0,1,2].map(i=>ops.find(o=>o.name==='Pose'&&(o.index??0)===i));
 const rotations=['x','y','z'].map(axis=>ops.find(o=>o.name==='RotationOverTime'&&o.axis===axis));
 const posesAt=poses.map(points),turnsAt=rotations.map(points);
 for(let i=0;i<CURVE_SAMPLES;i++){
  const t=i/(CURVE_SAMPLES-1);
  frames[i*4]=anim?.use_graph?clamp(sampleCurve(atlas,t,0),0,1):-1;
  for(let axis=0;axis<3;axis++){
   frames[i*4+1+axis]=clamp(sampleCurve(posesAt[axis],t,0),0,1);
   turns[i*4+axis]=sampleCurve(turnsAt[axis],t,0)*Math.PI/180;
  }
 }
 return {frames,turns,posePeriods:poses.map(o=>o?.repeat?Math.max(.01,Number(o.time)||1):0),
  turnPeriods:rotations.map(o=>o?.repeat_over_time?Math.max(.01,Number(o.repeat_time)||1):0)};
}
export function meshCurve(e){return meshMotion(e).frames}

// Reservation counts the union of active, retained and preparing resources.
// A replacement may not temporarily double the configured effect allowance.
export class EffectReservations{
 constructor(resources={}){this.resources=resources;this.owners=new Map()}
 bytes(extra=[]){const paths=new Set(extra);for(const set of this.owners.values())for(const p of set)paths.add(p);let bytes=0;const seen=new Set();for(const p of paths){const r=this.resources[p],id=field(r,'identity')||p;if(!seen.has(id)){seen.add(id);bytes+=Number(field(r,'reservation')||0)}}return bytes}
 reserve(owner,paths,limit){if(this.bytes(paths)>limit)return false;this.owners.set(owner,new Set(paths));return true}
 release(owner){this.owners.delete(owner)}
}

// Select against the target view, independently of the previous room's
// allocation. The live reservation below still guards the staging overlap.
export function groupBuffers(c,budget){
 return c.projector?16384+128*(budget.instances/2)*budget.solidDraws:c.cost?.buffers||0;
}
export function planEffects(sorted,budget,resources){
 const groups=new Map(),ids=new Set(),failed=new Set(),lightItems=[];
 const lightCounts={pointLight:0,spotLight:0};
 let instances=0,solids=0,projectors=0,triangles=0,draws=0,solidDraws=0,bytes=0,skipped=0;
 for(const item of sorted){
  const {c,key}=item;
  if(c.kind.endsWith('Light')){
   if(lightCounts[c.kind]<budget.lights/2){lightCounts[c.kind]++;lightItems.push(item)}
   continue;
  }
  const mesh=c.kind==='mesh',shared=mesh||!!c.projector;
  let count=mesh?Math.min(c.emitter.slots,budget.instances-instances):1;
  if(shared&&c.cost?.triangles>0)count=Math.min(count,Math.floor((budget.triangles-triangles)/c.cost.triangles));
  if(failed.has(key)||count<=0||(c.projector?(projectors>=budget.instances/2||instances>=budget.instances):
   !mesh&&solids>=budget.renderables)){skipped++;continue}
  let group=groups.get(key);
  const drawsNeeded=group?0:c.cost?.draws??Math.max(1,c.asset.submeshes.filter(s=>!s.hidden).length);
  if((mesh?draws+drawsNeeded>budget.draws:solidDraws+drawsNeeded>budget.solidDraws)||!group&&drawsNeeded===0){
   failed.add(key);skipped++;continue;
  }
  let extra=group?0:groupBuffers(c,budget);
  if(!group){
   // Hash identity is based on the installed file, not its per-world alias.
   const files=c.files??=new Map(componentRoutes(c).map(route=>{
    const data=resources[route];
    return [field(data,'identity')||route,Number(field(data,'reservation')||0)];
   }));
   for(const [id,size] of files)if(!ids.has(id))extra+=size;
  }
  if(!c.projector){
   extra+=16384;
   const size=c.emitter?.birth||c.emitter?.contact?4096:1024;
   count=Math.min(count,Math.floor((budget.bytes-bytes-extra)/size));
   if(count>0)extra+=count*size;
  }
  if(count<=0||bytes+extra>budget.bytes){skipped++;if(!group)failed.add(key);continue}
  if(!group){
   for(const id of c.files.keys())ids.add(id);
   groups.set(key,group={key,c,items:[]});
   if(mesh)draws+=drawsNeeded;else solidDraws+=drawsNeeded;
  }
  bytes+=extra;
  if(mesh)skipped+=c.emitter.slots-count;
  if(shared){instances+=count;triangles+=count*(c.cost?.triangles||0)}else solids++;
  if(c.projector)projectors++;
  group.items.push({...item,count});
 }
 return {groups,lightItems,skipped,bytes,draws,solidDraws,triangles};
}
