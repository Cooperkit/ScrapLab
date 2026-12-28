import {field,point,parameters,effectColor,eligible} from './effect-data.js';
import {rotate} from './particle-data.js';

const CELLS=65536,LOOKUPS=131072,MAX_CLUSTER=64,WIDTH=256;
const linear=x=>x<=.04045?x/12.92:((x+.055)/1.055)**2.4;
const volume=v=>v[0]*v[1]*v[2];
const steps=[12,16,24,32,48,64,96,128,192,256,384,512,1024,2048,4096,8192,16384];

// This list is separate from visible effect cells. A light hundreds of metres
// across can still reach the camera even if its source is several cells away.
export function ambientAnchors(manifest){
 const components=field(manifest,'components')||{},rows=[];
 for(const p of field(manifest,'ambientAnchors')||[]){
  if(!field(p,'position')||field(p,'inactive'))continue;
  for(const c of components[field(p,'effect')]||[]){
   if(c.kind!=='ambientLight')continue;
   const s={...c.settings,...parameters(c,p)};
   const radius=Number(s.radius),power=Number(s.intensity);
   const color=effectColor(s.color).slice(0,3);
   if(!(power>0&&power<=64&&radius>=.01&&radius<=4096&&color.every(x=>x>=0&&x<=1)))continue;
   const pos=point(field(p,'position')),scale=field(p,'scale'),q=field(p,'rotation');
   if(c.offset?.some(x=>x!==0)){
    const factor=scale?point(scale):[1,1,1];
    const r=rotate([...point(q),Number(field(q,'w')??1)],c.offset.map((x,i)=>x*factor[i]));
    for(let i=0;i<3;i++)pos[i]+=r[i];
   }
   const [x,y,z]=pos;
   if(!pos.every(a=>Math.abs(a)<=131072))continue;
   // Index the exact position consumed by the floating-point sampler.
   // Rounding only after bucketing can disagree at a boundary or centre.
   rows.push({position:[x,z,-y].map(Math.fround),radius,power,rgb:color.map(linear),
    timeOfDay:field(p,'timeOfDay'),inverseTimeOfDay:!!field(p,'inverseTimeOfDay')});
   if(rows.length===1024)return rows;
  }
 }
 return rows;
}

function bounds(lamps,step){
 const lo=[Infinity,Infinity,Infinity],hi=[-Infinity,-Infinity,-Infinity];
 let visits=0;
 for(const {position,radius} of lamps){
  let work=1;
  for(let j=0;j<3;j++){
   const a=Math.floor((position[j]-radius)/step),b=Math.ceil((position[j]+radius)/step);
   lo[j]=Math.min(lo[j],a);hi[j]=Math.max(hi[j],b);work*=b-a;
  }
  visits+=work;
 }
 const dims=hi.map((v,i)=>v-lo[i]);
 if(!visits||volume(dims)>CELLS||visits>LOOKUPS)return null;
 return {dims,origin:lo.map(v=>v*step)};
}

// Precompute broad phase only. Exact lamp distances are evaluated at each
// receiver, including the depth axis, with no 2D leakage between levels.
// Identical clusters share one short run of lamp pairs in the same texture.
export function clusterAmbient(lamps){
 if(!lamps.length)return null;
 if(lamps.length>1024)throw Error('Too many room lamps');
 for(const step of steps){
  const box=bounds(lamps,step);
  if(!box)continue;
  const {dims,origin}=box,total=volume(dims),buckets=new Array(total);
  const width=dims[0],plane=width*dims[1];
  let largest=0;
  for(let i=0;i<lamps.length;i++){
   const {position,radius}=lamps[i];
   const local=position.map((p,j)=>(p-origin[j])/step),reach=radius/step;
   const lo=local.map(v=>Math.max(0,Math.floor(v-reach)));
   const hi=local.map((v,j)=>Math.min(dims[j],Math.ceil(v+reach)));
   for(let z=lo[2];z<hi[2];z++){
    const dz=Math.max(0,Math.abs(z+.5-local[2])-.5);
    for(let y=lo[1];y<hi[1];y++){
     const dy=Math.max(0,Math.abs(y+.5-local[1])-.5);
     const left=reach*reach-dz*dz-dy*dy;
     if(left<=0)continue;
     const base=z*plane+y*width;
     for(let x=lo[0];x<hi[0];x++){
      const dx=Math.max(0,Math.abs(x+.5-local[0])-.5);
      if(dx*dx>=left)continue;
      const set=buckets[base+x]??=[];
      set.push(i);largest=Math.max(largest,set.length);
     }
    }
   }
  }
  if(largest>MAX_CLUSTER)throw Error('Overlapping lamp limit exceeded');
  const shared=new Map(),offsets=new Uint32Array(total);
  let pixels=total;
  for(let i=0;i<total;i++){
   const subset=buckets[i];if(!subset)continue;
   const key=subset.join(',');
   let addr=shared.get(key);
   if(!addr){addr=pixels;shared.set(key,addr);pixels+=subset.length*2}
   offsets[i]=addr;
  }
  if(pixels>LOOKUPS)continue;
  const height=Math.ceil(pixels/WIDTH),data=new Float32Array(WIDTH*4*height);
  for(let i=0;i<total;i++)if(offsets[i]){
   let at=offsets[i]*4;
   const subset=buckets[i];
   data[i*4]=offsets[i];data[i*4+1]=subset.length;
   if(data[at+3])continue;
   for(const j of subset){
    const r=lamps[j];
    data.set(r.position,at);data[at+3]=1/(r.radius*r.radius);
    data.set(r.rgb,at+4);data[at+7]=r.power;at+=8;
   }
  }
  return {data,width:WIDTH,height,origin,dims,step,largest,clusters:shared.size,count:lamps.length};
 }
 throw Error('Room lighting exceeds spatial limits');
}

export class RoomLights {
 constructor(T,manifest,pool){
  this.T=T;this.pool=pool;this.lamps=ambientAnchors(manifest);
  this.scheduled=this.lamps.some(x=>x.timeOfDay?.length===2);
  this.diagnostics={anchors:this.lamps.length};
 }
 select(time){
  if(!this.lamps.length||this.disposed||this.time===time)return;
  this.time=time;
  const active=this.scheduled?this.lamps.filter(l=>eligible(l,time)):this.lamps;
  if(this.active?.length===active.length&&active.every((v,i)=>this.active[i]===v))return;
  this.active=active;this.release();
  if(active.length&&!this.running)this.prepare(active);
 }
 async prepare(request){
  this.running=true;
  try{
   const bake=()=>clusterAmbient(request);
   const page=await (this.pool?.run?this.pool.run('room-lights',request,bake):bake());
   if(this.disposed||this.active!==request||!page)return;
   const T=this.T,{data,width,height,origin,dims,step,count,largest,clusters}=page;
   const tex=this.texture=new T.DataTexture(data,width,height,T.RGBAFormat,T.FloatType);
   tex.minFilter=tex.magFilter=T.NearestFilter;tex.generateMipmaps=false;tex.needsUpdate=true;
   this.origin=origin;this.dims=dims;this.scale=1/step;
   Object.assign(this.diagnostics,{count,largest,clusters,step,bytes:data.byteLength});
  }catch(error){
   if(!this.disposed&&this.active===request)this.diagnostics.error=error.message;
  }finally{
   this.running=false;
   if(!this.disposed&&this.active!==request&&this.active?.length)this.prepare(this.active);
  }
 }
 bind(u,time){
  this.select(time);
  if(!this.texture)return;
  u.uRoom.value=this.texture;
  u.roomBox.value.set(...this.origin,this.scale);
  u.roomSize.value.fromArray(this.dims);
 }
 release(){
  this.texture?.dispose();this.texture=null;
  this.diagnostics={anchors:this.lamps.length,count:0,bytes:0};
 }
 dispose(){this.disposed=true;this.release();this.active=null;this.lamps=[];this.pool=null}
}

// The room profile works in the existing linear composite. Approximate a
// receiver normal from the depth surface. Adjacent pixels on a silhouette
// need a finite fallback when the depth gradient vanishes. Evaluate before
// bloom, fog and grading, leaving icons and the sky outside the volume.
export const ROOM_LIGHTS=`
uniform sampler2D uRoom;
uniform vec4 roomBox;
uniform vec3 roomSize;
vec4 lightRow(int n){
 return texelFetch(uRoom,ivec2(n%256,n/256),0);
}
vec3 localIrradiance(vec3 p,float distanceToEye){
 vec3 area=cross(dFdx(p),dFdy(p));
 vec3 n=area*inversesqrt(max(dot(area,area),1.e-20));
 vec3 cell=floor((p-roomBox.xyz)*roomBox.w);
 if(any(lessThan(cell,vec3(0.)))||any(greaterThanEqual(cell,roomSize)))return vec3(0.);
 int id=int(cell.x+roomSize.x*(cell.y+roomSize.y*cell.z));
 ivec2 list=ivec2(lightRow(id).xy);
 vec3 peak=vec3(0.);
 for(int k=0;k<64;k++){
  if(k>=list.y)break;
  vec4 lamp=lightRow(list.x+2*k);
  vec3 diff=lamp.xyz-p;
  float d2=dot(diff,diff),r2=d2*lamp.w;
  if(r2>=1.)continue;
  vec4 color=lightRow(list.x+2*k+1);
  float facing=abs(dot(n,diff))*inversesqrt(max(.000001,d2));
  float response=(.5+.5*facing)*(1.-r2*r2);
  peak=max(peak,color.rgb*(color.w*response));
 }
 // The map already has a fixed fill light. Scale that diffuse contribution
 // and fade toward the installed fog range rather than adding emissive RGB.
 return peak*(.46*(1.-smoothstep(.15,.8,distanceToEye/max(1.,mist.y))));
}
`;
