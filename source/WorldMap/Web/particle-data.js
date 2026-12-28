// Native compact and legacy particle data. This module has no DOM or Three.js
// objects, so normalization and depth ordering also run in the shared workers.
export const PARTICLE_LIMITS={HIGH:{slots:8192,emitters:256,textures:12,bytes:64*1024*1024},BALANCED:{slots:4096,emitters:128,textures:12,bytes:48*1024*1024},LOW:{slots:1024,emitters:48,textures:8,bytes:24*1024*1024}};
export const CURVE_SAMPLES=128,PARTICLE_STRIDE=64,PATH_STEPS=64,PATH_WIDTH=PATH_STEPS+2;
export const emitterMatchesHealth=(e,health)=>e.health_equal!=null?Number(health)===e.health_equal:!(e.health_excluded||[]).includes(Number(health));
const num=(v,d=0)=>Number.isFinite(+v)?+v:d;
export const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
export function vector(v,d=[0,0,0]){return Array.isArray(v)?d.map((x,i)=>num(v[i],x)):v&&typeof v==='object'?d.map((x,i)=>num(v[['x','y','z','w'][i]],x)):[...d]}
export function color(v,d=[1,1,1,1]){return Array.isArray(v)?d.map((x,i)=>num(v[i],x)):v&&typeof v==='object'?d.map((x,i)=>num(v[['r','g','b','a'][i]],x)):[...d]}
export function distribution(e,key,fallback=0){const v=e[key];return Array.isArray(v)?[num(v[0],fallback),Math.abs(num(v[1]))]:v!=null?[num(v,fallback),0]:[num(e[key+'_val'],fallback),Math.abs(num(e[key+'_delta']))]}
export function curvePoints(op,isColor=false){return (op?.control_point||[]).slice(0,128).map(p=>[clamp(num(p[0]??p.time),0,1),isColor?color(p[1]??p.color):num(p[1]??p.scale)]).sort((a,b)=>a[0]-b[0])}
export function sampleCurve(points,t,fallback=1){if(!points.length)return fallback;if(t<=points[0][0])return points[0][1];for(let i=1;i<points.length;i++){const [a,x]=points[i-1],[b,y]=points[i];if(t<=b){const f=(t-a)/Math.max(1e-6,b-a);return Array.isArray(x)?x.map((v,j)=>v+(y[j]-v)*f):x+(y-x)*f}}return points.at(-1)[1]}
function cameraDistanceFade(op){
 if(!op||op.enabled===false)return null;
 const points=curvePoints(op),curve=new Float32Array(CURVE_SAMPLES);
 // Native graphs describe visibility from the outer start distance toward
 // the inner end distance. Keep their shape instead of substituting smoothstep.
 for(let i=0;i<CURVE_SAMPLES;i++){const t=i/(CURVE_SAMPLES-1);curve[i]=clamp(sampleCurve(points,t,1-t),0,1)}
 return{startDistance:Math.max(0,num(op.startDistance,5)),endDistance:Math.max(0,num(op.endDistance,0)),curve};
}
// Bound both the worker message size and the synchronous fallback. Empty
// effect definitions keep their place, even at a batch boundary.
export async function normalizeEmitters(pool,input,signal){
 const output=[];
 for(let offset=0;offset<input.length;offset+=64){
  signal?.throwIfAborted();
  const batch=input.slice(offset,offset+64);
  const values=await pool.run('particle-normalize',batch,()=>batch.map(normalizeEmitter));
  signal?.throwIfAborted();
  if(values.length!==batch.length)throw Error('Incomplete particle definition batch');
  output.push(...values);
 }
 return output;
}
// Inspect only immutable mixed sheets. Several use white even under
// fully transparent pixels. Others carry an authored RGB coverage ramp.
// Unclear, opaque or packed data should keep ordinary alpha coverage.
export function associatedSheet(rgba){
 if(!rgba||rgba.length<16||rgba.length%4||rgba.BYTES_PER_ELEMENT!==1)return false;
 const pixels=rgba.length/4,n=Math.min(2048,pixels);
 let zero=0,transitions=0,matches=0;
 for(let i=0;i<n;i++){
  const o=(n===pixels?i:Math.floor((i*.618033988749895%1)*pixels))*4;
  const a=rgba[o+3],c=Math.max(rgba[o],rgba[o+1],rgba[o+2]);
  if(a===0){
   if(c>8)return false;
   zero++;
  }else if(a<219){
   if(Math.abs(a-c)<=32)matches++;
   transitions++;
  }
 }
 return zero>=Math.max(2,n*.01)&&transitions>=Math.max(2,n*.01)&&matches>=transitions*.95;
}

// Integrate the actual linear segments before sampling the result. A
// short period can fit hundreds of times into a single lifetime. Sampling
// velocity at the output grid first would alias those cycles into drift.
function addVelocity(op,life,local,world){
 const p=curvePoints(op);
 if(!p.length)return;
 const out=op.local===false?world:local;
 const axis=op.axis==='z'?1:op.axis==='y'?2:0,sign=axis===2?-1:1;
 if(p[0][0]>0)p.unshift([0,p[0][1]]);
 if(p.at(-1)[0]<1)p.push([1,p.at(-1)[1]]);
 const sum=[0];
 for(let j=1;j<p.length;j++){
  const [a,x]=p[j-1],[b,y]=p[j];
  sum.push(sum[j-1]+(b-a)*(x+y)*.5);
 }
 const cycles=op.repeat_over_time?life/Math.max(.01,num(op.repeat_time,1)):1;
 const span=sum.at(-1);
 let k=0;
 for(let i=0;i<CURVE_SAMPLES;i++){
  const at=cycles*i/(CURVE_SAMPLES-1),whole=Math.floor(at),t=at-whole;
  if(t<p[k][0])k=0;
  while(k+1<p.length&&p[k+1][0]<=t)k++;
  const [a,x]=p[k],[b,y]=p[k+1]||p[k],dt=t-a;
  const tail=dt>0?dt*(x+.5*(y-x)*dt/(b-a)):0;
  out[i*3+axis]+=sign*(whole*span+sum[k]+tail)/cycles;
 }
}

export function normalizeEmitter(raw){
 const life=distribution(raw,'time_to_live',1),rate=clamp(num(raw.emission_rate,1),0,2048),quota=clamp(Math.floor(num(raw.max_particles??raw.visual_particle_quota,raw.emission_mode==='single'?1:0)),0,8192);
 // Long stationary decorations are seeded once across their lifespan.
 // Their brief emission window is not an instruction to burst each frame.
 const persistent=raw.persistent_burst===true;
 // A slow one-slot orbit can legitimately last several minutes.
 // Preserve its distance and the phase of long stationary decorations
 // without raising quotas or relaxing the ordinary contact/burst limits.
 const decoration=life[0]+life[1]>120&&life[0]>0&&life[1]<life[0]&&
  (raw.emission_mode==='single'||raw.emission_mode==='loop'&&quota>0&&quota<=32)&&
  !raw.birth&&!raw.sub&&!raw.force_vector&&!raw.collision&&raw.particle!=='debris'&&
  distribution(raw,'velocity').every(x=>!x);
 const maxLife=persistent?960:decoration?1024:120;
 const burst=raw.emission_mode==='burst'&&!persistent,duration=Math.max(.02,num(raw.duration,.1)),period=Math.max(.02,num(raw.duration)+num(raw.repeat_delay)),perBurst=Math.ceil(rate*duration),cohorts=burst?Math.max(1,Math.ceil((life[0]+life[1])/period)):1;
 const ops=(raw.effects||[]).filter(x=>x.toggle!==false&&x.enabled!==false),colors=ops.filter(x=>x.name==='Color'),scales=ops.filter(x=>x.name==='Scale'),velocities=ops.filter(x=>x.name==='Velocity'),cutoff=ops.find(x=>x.name==='Cutoff'),anim=ops.find(x=>x.name==='TextureAnimator'),fade=ops.find(x=>x.name==='CameraDistanceFade');
 // Compact native files store rows first; legacy files name the axes.
 const tiles=raw.tiles||[raw.texture_coords_rows||1,raw.texture_coords_columns||1],rows=clamp(Math.floor(num(tiles[0],1)),1,32),cols=clamp(Math.floor(num(tiles[1],1)),1,32);
 const e={...raw,maxLife,life:[clamp(life[0],.02,persistent?900:maxLife),clamp(life[1],0,60)],rate,quota,slots:Math.min(quota,raw.emission_mode==='single'?1:burst?perBurst*cohorts:Math.ceil(rate*Math.max(.02,life[0]+life[1]))),
  burst,period,duration,perBurst,cohorts,chance:raw.spawn_chance==null?1:clamp(num(raw.spawn_chance,1),0,1),
  emissionAngle:distribution(raw,'angle'),circleAngle:num(raw.circle_angle),
  rotation_axis:vector(raw.rotation_axis,[0,1,0]),mesh_size:vector(raw.mesh_size,[1,1,1]),
  width:distribution(raw,'width',1),height:distribution(raw,'height',1),depth:distribution(raw,'depth',1),rotation:distribution(raw,'rotation'),spin:distribution(raw,'rotation_speed'),velocity:distribution(raw,'velocity'),friction:distribution(raw,'friction'),
  pos:vector(raw.position),force:vector(raw.force_vector),dir:vector(raw.direction,[0,0,1]),tint:color(raw.color),box:vector(raw.box,[num(raw.box_width,.5),num(raw.box_depth,.5),num(raw.box_height,.5)]),
  offset:vector(raw.effect_offset),euler:vector(raw.effect_rotation),effectDirection:vector(raw.effect_direction,[0,0,1]),
  blend:raw.scene_blend==='subtract'?3:raw.scene_blend==='blend_add'?2:['addative','additive'].includes(raw.scene_blend)?1:0,
  billboard:raw.billboard_type==='axial_self'?1:
   raw.billboard_type==='sprite'&&vector(raw.direction).some(v=>Math.abs(v)>1e-6)?4:0,
  origin:raw.billboard_origin==='top_center'?-.5:raw.billboard_origin==='bottom_center'?.5:0,
  cols,rows,start:clamp(Math.floor(num(anim?.start_texture_coords_range)),0,cols*rows-1),end:clamp(Math.floor(num(anim?.end_texture_coords_range,cols*rows)),1,cols*rows),fps:anim?clamp(num(anim.fps,30),0,120):0,repeat:anim?.repeat!==false,
  frameMode:anim?.mode==='random_still_frame'?'random_still_frame':'over_time',cameraFade:cameraDistanceFade(fade),
  // A legacy non-glowing smoke emitter still contains glow_strength:7. Only
  // the authored switch enables emission; stale strength is not an enable flag.
  glowStrength:raw.glow===true?clamp(num(raw.glow_strength,1),0,8):0,glowMasked:raw.glow_masked===true,
  // Defaults read from the installed ParticleEditor's JSON loader. Authored
  // values (including zero) take precedence.
  flatness:clamp(num(raw.flatness,.01),0,1),translucency:clamp(num(raw.translucency,.08),0,1),unlit:raw.unlit===true,
  soft:clamp(192/Math.max(1,num(raw.soft_particles_bias,1024)),.015,8),near:fade&&fade.enabled!==false?Math.max(.1,num(fade.startDistance,5)):0,
  normalTexture:raw.normal===true,textureKey:raw.diffuse+'|'+(raw.normal===true?'normal':'color'),
  quality:raw.min_quality||raw.system_quality||'low',curve:new Float32Array(CURVE_SAMPLES*4*4)};
 // Native length occupies a full byte. Active fades have 255 values,
 // with the remaining byte value reserved for disabling the contour.
 // A repeat period is measured in seconds. The existing curve atlas
 // keeps all 128 samples for each pulse, even on a 730-second particle.
 const periodRate=op=>op?.repeat===true&&num(op.time)>0?1/Math.max(.01,num(op.time)):0;
 if(!raw.mesh&&!raw.renderable&&raw.particle!=='mesh'&&raw.particle!=='debris'){
  const colorRate=periodRate(colors.at(-1)),scaleRate=periodRate(scales[0]),cutRate=periodRate(cutoff);
  const sharedScale=scales.every(op=>periodRate(op)===scaleRate)?scaleRate:0;
  if(colorRate||sharedScale||cutRate)e.curveRates=[colorRate,sharedScale,cutRate];
 }
 const cutLength=cutoff?Math.round(clamp(num(cutoff.length,1),0,1)*255)/255:1;
 const cutFade=cutoff?Math.max(.00001,Math.round(clamp(num(cutoff.fade,.001),0,1)*254)/254):.001;
 const cp=colors.map(x=>curvePoints(x,true)),sp=scales.map(x=>curvePoints(x)),cut=curvePoints(cutoff);
 const motion=velocities.length?new Float64Array(CURVE_SAMPLES*3):null;
 if(velocities.some(op=>op.local===false))e.worldMotion=new Float32Array(CURVE_SAMPLES*3);
 for(const op of velocities)addVelocity(op,e.life[0],motion,e.worldMotion);
 let reach=0;
 for(let i=0;i<CURVE_SAMPLES;i++){
  const t=i/(CURVE_SAMPLES-1);let c=[1,1,1,1],sx=1,sy=1,sz=1;
  for(const p of cp)c=sampleCurve(p,t,c);
  if(!cp.length&&raw.start_color==='gradient')c=sampleCurve(curvePoints(raw.gradient,true),t,c);
  scales.forEach((op,j)=>{const n=sampleCurve(sp[j],t,1);if(op.axis==='x-scale')sx*=n;else if(op.axis==='y-scale')sy*=n;else if(op.axis==='z-scale')sz*=n;else{sx*=n;sy*=n;sz*=n}});
  e.curve.set(c,i*4);e.curve.set([sx,sy,cutoff?sampleCurve(cut,t,1):1,cutFade],(CURVE_SAMPLES+i)*4);
  const at=(CURVE_SAMPLES*2+i)*4;
  if(motion){
   const k=3*i,w=e.worldMotion;
   e.curve[at]=motion[k];e.curve[at+1]=motion[k+1];e.curve[at+2]=motion[k+2];
   reach=Math.max(reach,Math.hypot(motion[k],motion[k+1],motion[k+2])+(w?Math.hypot(w[k],w[k+1],w[k+2]):0));
  }
  e.curve[at+3]=cutLength;
  e.curve.set([cutoff?1:0,e.chance,e.normalTexture?1:0,sz],(CURVE_SAMPLES*3+i)*4);
 }
 // The box supplies an absolute emission area on long, narrow volume
 // nodes. The placement stores that extent again as its editor handle.
 e.contact=raw.collision==='die'||raw.collision==='bounce'||raw.particle==='debris';
 if(raw.particle==='debris'){
  e.friction=[clamp(num(raw.debris_linear_damping,.1),0,5),0];
  e.angularDrag=clamp(num(raw.debris_angular_damping,.1),0,5);
 }
 e.areaHandle=e.type==='box'&&e.box.some(v=>Math.abs(v)>=8);
 e.moved=e.offset.some(Boolean)||e.pos.some(Boolean);
 e.extent=Math.max(e.width[0]+e.width[1],e.height[0]+e.height[1],e.depth[0]+e.depth[1],
  (e.life[0]+e.life[1])*(Math.abs(e.velocity[0])+e.velocity[1]),
  e.type==='box'?Math.hypot(...e.box)*.5:e.type==='cylinder'?Math.hypot(num(e.cylinder_height),Math.max(num(e.cylinder_radius_start),num(e.cylinder_radius_end))):num(e.sphere_radius||e.cone_radius||e.radius));
 if(e.type==='mesh')e.extent=Math.max(e.extent,80);
 e.extent+=reach*(e.life[0]+e.life[1]);
 if(raw.birth){
  const parent=normalizeEmitter({...raw.birth,birth:null,effect_rotation:e.euler,effect_direction:e.effectDirection,effect_delay:raw.effect_delay});
  e.birth=parent;
  const span=parent.burst?parent.period*parent.cohorts:Math.max(parent.life[0],parent.slots/Math.max(.01,parent.rate));
  const full=burst?Math.max(1,Math.ceil(rate*duration)):Infinity;
  const sparse=full<=1||duration<life[0]+life[1];
  const per=Math.min(quota,Math.max(1,Math.ceil(rate*(life[0]+life[1]))),full);
  const cycles=burst&&sparse?Math.max(1,Math.ceil((life[0]+life[1])/span)):1;
  e.subSchedule={per,span,cycles,sparse:burst&&sparse};
  e.slots=rate>0?Math.min(8192,per*cycles*parent.slots):0;
  e.extent+=parent.extent+Math.hypot(...parent.pos);
  e.moved||=parent.moved;
  if(parent.quality==='high'||parent.quality==='medium'&&e.quality==='low')e.quality=parent.quality;
 }
 return e;
}

// Inverse CDF of a circular frustum with cross-section proportional to r².
// The limit for an untapered cylinder is a uniform sample along the axis.
export function sampleCylinder(e,t,u){
 const start=Math.max(0,num(e.cylinder_radius_start)),end=Math.max(0,num(e.cylinder_radius_end,start)),slope=end-start;
 const radius=Math.abs(slope)<1e-6?start:Math.cbrt((1-t)*start**3+t*end**3);
 const at=Math.abs(slope)<1e-6?t:(radius-start)/slope;
 return [radius*Math.sqrt(u),(at-.5)*num(e.cylinder_height),slope];
}
export function seededRandom(text){let h=2166136261;for(const c of text)h=Math.imul(h^c.charCodeAt(0),16777619);return()=>{h+=0x6D2B79F5;let t=h;t=Math.imul(t^(t>>>15),t|1);t^=t+Math.imul(t^(t>>>7),t|61);return((t^(t>>>14))>>>0)/4294967296}}
export function rotate(q,v){const [x,y,z,w]=q,[a,b,c]=v,ix=w*a+y*c-z*b,iy=w*b+z*a-x*c,iz=w*c+x*b-y*a,iw=-x*a-y*b-z*c;return[ix*w-iw*x-iy*z+iz*y,iy*w-iw*y-iz*x+ix*z,iz*w-iw*z-ix*y+iy*x]}
export function particleCenter(data,index,time,curves,rows,paths=null){
 const o=index*PARTICLE_STRIDE,life=data[o+3],age=((time+data[o+7])%data[o+11]+data[o+11])%data[o+11],a=Math.min(age,life),f=data[o+27],decay=f>.0001?(1-Math.exp(-f*a))/f:a,acc=f>.0001?(a-decay)/f:.5*a*a,t=clamp(a/life,0,1)*(CURVE_SAMPLES-1),k=Math.floor(t),mix=t-k,row=Math.round(data[o+20])*4+2;
 const m=[0,1,2].map(j=>{const lo=curves[(row*CURVE_SAMPLES+k)*4+j]||0,hi=curves[(row*CURVE_SAMPLES+Math.min(k+1,CURVE_SAMPLES-1))*4+j]||0;return(lo+(hi-lo)*mix)*life*data[o+40+j]});
 const rotated=rotate(Array.from(data.subarray(o+36,o+40)),m);
 const result=[0,1,2].map(j=>data[o+j]+data[o+4+j]*decay+data[o+8+j]*acc+rotated[j]);
 if(data[o+58]>=2){
  const base=(Math.round(rows*.8+data[o+20])*CURVE_SAMPLES+k)*4;
  for(let j=0;j<3;j++){
   const at=base+1+j,lo=curves[at],hi=k===CURVE_SAMPLES-1?lo:curves[at+4];
   result[j]+=(lo+(hi-lo)*mix)*life*data[o+40+j];
  }
 }
 const track=Math.floor(data[o+55]/2)-1;
 if(paths&&track>=0){
  const start=track*PATH_WIDTH*4,cycle=paths[start+1];
  const phase=paths[start+3]>1.5?Math.min(.999999,age/cycle):(time+paths[start]-(paths[start+3]<.5?age:0))/cycle;
  const u=(phase-Math.floor(phase))*PATH_STEPS;
  const base=start+4+Math.floor(u)*4,frac=u-Math.floor(u);
  for(let j=0;j<3;j++)result[j]+=paths[base+j]+(paths[base+4+j]-paths[base+j])*frac;
 }
 return result;
}
export function particleOrder({data,curves,rows,count,time,view,paths}){
 const depths=new Float64Array(count);for(let i=0;i<count;i++){const p=particleCenter(data,i,time,curves,rows,paths);depths[i]=view[2]*p[0]+view[6]*p[1]+view[10]*p[2]+view[14]+data[i*PARTICLE_STRIDE+46]}
 const order=Array.from({length:count},(_,i)=>i).sort((a,b)=>depths[a]-depths[b]||a-b);return new Float32Array(order);
}
