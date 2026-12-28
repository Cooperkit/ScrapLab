import {CURVE_SAMPLES,PARTICLE_STRIDE,PATH_WIDTH,PATH_STEPS,particleCenter} from './particle-data.js';

// A row is one parent, regardless of how many particles it emits. Store
// position relative to the child's shared effect anchor, in render space.
// Positive mode follows the parent. Zero takes its location at emission.
export const PATH_VERTEX=`
// The sign of the atlas flip still controls mirroring. Its magnitude
// contains an independent 24-bit seed. One decision for the whole life
// of a slot, regardless of sorting, camera or frame rate.
bool emitted(float seed,float chance,float cycle){
 if(chance>=1.)return true;
 uint x=uint(int(abs(seed))-1+int(cycle))&0xffffffu;
 x^=x>>16u;x*=0x7feb352du;
 x^=x>>15u;x*=0x846ca68bu;
 x^=x>>16u;
 return float(x>>8u)<chance*16777216.;
}
// Pack tracks after ordinary curves to stay inside the original 16 samplers.
// A track can straddle two rows. Fetch by index before interpolating.
vec4 pathSample(int index){
 return texelFetch(uCurves,ivec2(index%${CURVE_SAMPLES},int(uCurveRows)+index/${CURVE_SAMPLES}),0);
}
vec4 trackAt(float slotCode,float age){
 float row=floor(slotCode*.5)-1.;
 if(row<0.)return vec4(0.,0.,0.,1.);
 int start=int(row)*${PATH_WIDTH};
 vec4 meta=pathSample(start);
 float birth=uTime+meta.x-age;
 float t=meta.w>1.5?min(.999999,age/meta.y):fract((meta.w<.5?birth:uTime+meta.x)/meta.y);
 float u=t*${PATH_STEPS}.;
 int i=start+1+min(int(u),${PATH_STEPS-1});
 vec4 d=mix(pathSample(i),pathSample(i+1),fract(u));
 if(meta.w<1.5){
  // Trajectory correction uses xyz. Two spare w values match the
  // parent's emission at the child's birth, even after detachment.
  float seed=pathSample(start+1).w;
  d.a=mod(birth,meta.y)>meta.z?0.:1.;
  if(seed<0.&&!emitted(seed,pathSample(start+2).w,floor(birth/meta.y)))d.a=0.;
 }
 return d;
}`;

export function attachBirth(host,paths,data,start,count,p,e){
 const parent=e.birth,n=Math.min(parent.slots,count),{per,cycles,sparse}=e.subSchedule;
 if(!n)return;
 const origin={...p,Position:{X:0,Y:0,Z:0},position:null};
 const sampled=host.compile([{p:origin,e:parent,count:parent.slots}],[],[],false,true);
 const source=sampled.data,first=paths.length;
 for(let j=0;j<n;j++){
  const o=j*PARTICLE_STRIDE,phase=source[o+7],cycle=source[o+11],life=source[o+3];
  const path=new Float32Array(PATH_WIDTH*4);
  path.set([phase,cycle,Math.min(life,e.burst?e.duration+Number(e.delay||0):life),e.keep_local===false?0:1]);
  for(let k=0;k<=PATH_STEPS;k++){
   const t=Math.min(life,cycle*(k/PATH_STEPS),cycle-.000001);
   const pos=particleCenter(source,j,t-phase,sampled.curves,sampled.rows);
   path.set(pos,4+k*4);path[7+k*4]=1;
  }
  if(parent.chance<1){path[7]=-Math.abs(source[o+34]);path[11]=parent.chance}
  paths.push(path);
 }
 // Distribute capped slots across parents first. The timing is stable even
 // when only a prefix can be shown in a crowded scene.
 for(let j=0;j<count;j++){
  const index=j%n,entry=Math.floor(j/n),o=(start+j)*PARTICLE_STRIDE;
  const row=paths[first+index],delay=Number(e.delay||0);
  let cycle,offset;
  if(sparse){
   cycle=row[1]*cycles;
   offset=Math.floor(entry/per)*row[1]+(entry%per+.5)*Math.min(e.duration/per,1/Math.max(.01,e.rate));
  }else{
   cycle=Math.max(data[o+3],per/Math.max(.01,e.rate));
   offset=(entry+.5)*cycle/per;
  }
  data[o+7]=row[0]-delay-offset;
  data[o+11]=cycle;
  data[o+55]+=2*(first+index+1);
 }
}

export function addTracks(curves,rows){
 if(!rows.length)return {packed:curves};
 const size=rows.length*PATH_WIDTH*4,stride=CURVE_SAMPLES*4;
 const packed=new Float32Array(curves.length+Math.ceil(size/stride)*stride);
 packed.set(curves);
 const paths=packed.subarray(curves.length,curves.length+size);
 for(let i=0;i<rows.length;i++)paths.set(rows[i],i*PATH_WIDTH*4);
 return {packed,paths};
}

function shiftSeed(seed,cycles){
 return Math.sign(seed)*(1+((Math.abs(seed)-1+cycles)&0xffffff));
}
// A mixed billboard draw has one wall clock. Convert each native slot
// to seconds after contacts and parent paths have been evaluated in the
// authored time domain. Mesh draws have a separate clock per system.
// Distance, age fraction, atlas phase and velocity integrals stay the same.
export function retimeSlots(data,start,count,paths,firstPath,rate){
 if(!(rate>0)||rate===1)return;
 for(let i=start*PARTICLE_STRIDE,end=i+count*PARTICLE_STRIDE;i<end;i+=PARTICLE_STRIDE){
  data[i+3]/=rate;data[i+7]/=rate;data[i+11]/=rate; // life, age offset, cycle
  data[i+15]*=rate;data[i+27]*=rate;data[i+32]*=rate; // spin, drag, atlas
  if(data[i+44]<0)data[i+44]/=rate; // a hit, never a camera distance
  for(let axis=0;axis<3;axis++){
   data[i+4+axis]*=rate;
   data[i+8+axis]*=rate*rate;
   // Integrated velocity curves multiply by elapsed lifetime in seconds.
   data[i+40+axis]*=rate;
   if((data[i+22]&2)!==0)data[i+49+axis]*=rate;
  }
 }
 for(let i=firstPath;i<paths.length;i++){
  // Collision tracks can be cached and shared across several draws.
  const row=paths[i]=paths[i].slice();
  row[0]/=rate;row[1]/=rate;row[2]/=rate;
 }
}

export function advanceClocks(data,start,count,dt,curves){
 for(let i=start;i<start+count;i++){
  const o=i*PARTICLE_STRIDE,time=data[o+7]+dt,period=data[o+11];
  if(curves[((data[o+20]*4+3)*CURVE_SAMPLES)*4+1]<1)
   data[o+34]=shiftSeed(data[o+34],Math.floor(time/period));
  data[o+7]=time%period;
 }
}
export function advanceTracks(data,dt){
 for(let row=0;row<data.length;row+=PATH_WIDTH*4){
  if(data[row+3]>=1.5)continue;
  const time=data[row]+dt,period=data[row+1];
  if(data[row+7]<0)data[row+7]=shiftSeed(data[row+7],Math.floor(time/period));
  data[row]=time%period;
 }
}
export function rebasePaths(draw,dt){
 const data=draw.paths;
 if(!data)return;
 advanceTracks(data,dt);
 draw.uniforms.uCurves.value.needsUpdate=true;
}
