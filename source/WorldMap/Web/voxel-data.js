// Signed 16 m chunks, one-metre sample centres, Z-up world coordinates.
// This module has no DOM or Three dependency. The worker and the camera read
// the same scalar field, including the halo across world-coordinate zero.
export const SIDE=16, ISO=15.5, GROUP=4;
const X=324,Y=18,Z=1, HALO=18**3;
const offsets=[0,X,Y,X+Y,Z,X+Z,Y+Z,X+Y+Z];
const key=(x,y,z)=>x*4294967296+y*65536+z;
const sameSide=(a,b)=>((a^b)&16)===0;
const edges=[];
for(let c=0;c<8;c++)for(let axis=0;axis<3;axis++)if(!(c&(1<<axis)))edges.push(c,c|(1<<axis),axis);
const masks=new Int16Array(256);
for(let sign=1;sign<255;sign++)for(let e=0;e<12;e++){
 const a=edges[e*3],b=edges[e*3+1];
 if(((sign>>a)^(sign>>b))&1)masks[sign]|=1<<e;
}

// SLV2 retains compact samples on both threads. p is the logical
// sample index within a page, independently of the page's byte offset.
export function pageSample(bytes,c,p){
 const bits=c.bits;
 if(!bits)return bytes[c.start+p];
 const at=p*bits,size=1<<bits;
 return bytes[c.start+((bytes[c.start+size+(at>>3)]>>(at&7))&(size-1))];
}

export class VoxelField {
 constructor(buffer,world){
  if(!buffer||buffer.byteLength<16||buffer.byteLength>172*1024*1024)throw Error('Invalid voxel field size');
  const v=new DataView(buffer),n=v.getUint32(8,true);
  this.world=v.getUint32(4,true);this.base=v.getUint32(12,true);
  const version=v.getUint32(0,true);
  if((version!==0x31564c53&&version!==0x32564c53)||this.world!==world||this.base>255||n>131072)
   throw Error('Invalid voxel field identity');
  this.buffer=buffer;this.bytes=new Uint8Array(buffer);this.chunks=new Map();
  this.min=Infinity;this.max=-Infinity;
  const pages=[];
  let i=16,dense=0;
  for(let j=0;j<n;j++){
   if(i+8>v.byteLength)throw Error('Incomplete voxel header');
   const x=v.getInt16(i,true),y=v.getInt16(i+2,true),z=v.getInt16(i+4,true),
    mode=v.getUint8(i+6),constant=v.getUint8(i+7),name=key(x,y,z);
   if(this.chunks.has(name)||mode>(version===0x31564c53?1:5)||(mode!==0&&constant!==0))
    throw Error('Duplicate or unsupported voxel chunk');
   i+=8;
   if(mode&&++dense>40960)throw Error('Too many detailed voxel chunks');
   let start=0,bits=0;
   if(mode===5){
    if(i+4>v.byteLength)throw Error('Incomplete voxel reference');
    const src=pages[v.getUint32(i,true)];i+=4;
    if(!src)throw Error('Unknown voxel reference');
    start=src.start;bits=src.bits;
   }else if(mode){
    start=i;bits=mode===1?0:1<<(mode-2);
    i+=bits?(1<<bits)+bits*512:4096;
    if(i>v.byteLength)throw Error('Truncated voxel samples');
    pages.push({start,bits});
   }
   this.min=Math.min(this.min,z*16);this.max=Math.max(this.max,(z+1)*16);
   this.chunks.set(name,{x,y,z,start,bits,constant});
  }
  if(i!==v.byteLength)throw Error('Invalid voxel field length');
 }
 raw(x,y,z){
  const c=this.chunks.get(key(x>>4,y>>4,z>>4));
  return !c?this.base:c.start?pageSample(this.bytes,c,((x&15)<<8)+((y&15)<<4)+(z&15)):c.constant;
 }
 density(x,y,z){
  x-=.5;y-=.5;z-=.5;
  const i=Math.floor(x),j=Math.floor(y),k=Math.floor(z);
  x-=i;y-=j;z-=k;
  let v=0;
  for(let n=0;n<8;n++)v+=(n&1?x:1-x)*(n&2?y:1-y)*(n&4?z:1-z)*
   (this.raw(i+(n&1),j+(n>>1&1),k+(n>>2&1))&31);
  return v;
 }
 // A cut through a tunnel must pick the open floor below it, even when
 // the same XY occurs in several vertically separated chambers.
 floor(x,y,ceiling,minimum=this.min-1){
  if(!(ceiling>minimum)||!Number.isFinite(ceiling)||!Number.isFinite(minimum))return null;
  const top=Math.min(this.max+1.5,ceiling);
  let high=top,a=this.density(x,y,high);
  for(let h=Math.floor(top-.500001)+.5,steps=0;h>=minimum&&steps<2048;h--,steps++){
   const b=this.density(x,y,h);
   if(a<ISO&&b>=ISO)return h+(high-h)*(b-ISO)/(b-a);
   a=b;high=h;
  }
  return null;
 }
}

// Vertex normals are the scalar gradient of the shared cell. Four packed
// bytes per vertex contain its normal and the material on the solid side.
class Batch {
 constructor(){
  this.p=new Float32Array(8192*3);this.n=new Int8Array(8192*4);
  this.t=new Uint32Array(8192*6);this.count=this.size=0;
 }
 grow(a){const b=new a.constructor(a.length*2);b.set(a);return b}
 vertex(x,y,z,nx,ny,nz,material){
  const i=this.count++,j=i*3,k=i*4;
  if(j>=this.p.length){this.p=this.grow(this.p);this.n=this.grow(this.n)}
  this.p[j]=x;this.p[j+1]=z;this.p[j+2]=-y;
  const length=Math.sqrt(nx*nx+ny*ny+nz*nz);
  const scale=length>1e-9?127/length:0;
  this.n[k]=Math.round(nx*scale);this.n[k+1]=scale?Math.round(nz*scale):127;
  this.n[k+2]=Math.round(-ny*scale);this.n[k+3]=material;
  return i;
 }
 quad(a,b,c,d){
  if(this.size+6>this.t.length)this.t=this.grow(this.t);
  const i=this.size,t=this.t;
  t[i]=a;t[i+1]=b;t[i+2]=c;t[i+3]=a;t[i+4]=c;t[i+5]=d;
  this.size+=6;
 }
 finish(pages){
  const indices=this.count<65536?new Uint16Array(this.size):new Uint32Array(this.size);
  if(!pages||pages.length<=5)indices.set(this.t.subarray(0,this.size));
  else{
   // Group page indices into four height bands during the final copy.
   // The low two bits of a signed chunk coordinate also work below zero.
   // Page visitation, vertex IDs and the order within each page stay fixed.
   let offset=0;
   for(let layer=0;layer<GROUP;layer++)for(let i=2;i<pages.length;i+=5){
    if(((pages[i]>>4)&(GROUP-1))!==layer)continue;
    const start=pages[i+1],count=pages[i+2];
    indices.set(this.t.subarray(start,start+count),offset);
    pages[i+1]=offset;offset+=count;
   }
  }
  return {positions:this.p.slice(0,this.count*3),surface:this.n.slice(0,this.count*4),indices};
 }
}

export class VoxelMesher {
 constructor(field){
  this.field=field;this.groups=new Map();this.samples=new Uint8Array(HALO);
  this.index=new Int32Array(HALO);this.d=new Int32Array(8);
  const queued=new Set();
  const include=(x,y,z)=>{
   const id=key(x,y,z);if(queued.has(id))return;queued.add(id);
   const gx=Math.floor(x/GROUP),gy=Math.floor(y/GROUP),gz=Math.floor(z/GROUP);
   const tag=key(gx,gy,gz);
   let group=this.groups.get(tag);
   if(!group){group={x:gx*64+32,y:gy*64+32,z:gz*64+32,tag,chunks:[]};this.groups.set(tag,group)}
   group.chunks.push({x,y,z});
  };
  const sign=(x,y,z)=>{
   const c=field.chunks.get(key(x,y,z));return !c?field.base:c.start?-1:c.constant;
  };
  let mask=(field.base&16)?1<<(field.base>>5):0;
  for(const c of field.chunks.values()){
   if(!c.start){
    if(c.constant&16)mask|=1<<(c.constant>>5);
    continue;
   }
   // Collapse equal signs even across different materials. No isosurface
   // can exist between two solid samples or two air samples. The palette
   // includes every stored value, padding with its first entry. Read only
   // those values, never interpret packed indices as additional materials.
   const m=field.bytes[c.start];let mixed=false;
   const entries=c.bits?1<<c.bits:4096;
   for(let i=c.start,end=i+entries;i<end;i++){
    const v=field.bytes[i];
    if(v&16)mask|=1<<(v>>5);
    if(!sameSide(m,v))mixed=true;
    if(mixed&&mask===255)break;
   }
   c.sign=mixed?-1:m;
  }
  this.materialMask=mask;
  const neighbour=(x,y,z)=>{const c=field.chunks.get(key(x,y,z));return c?.sign??sign(x,y,z)};
  for(const c of field.chunks.values()){
   const {x,y,z}=c,v=c.sign??c.constant;
   if(v===-1)include(x,y,z);
   for(let axis=0;axis<3;axis++){
    const a=+(axis===0),b=+(axis===1),d=+(axis===2);
    const lower=neighbour(x-a,y-b,z-d),upper=neighbour(x+a,y+b,z+d);
    if(v===-1||lower===-1||!sameSide(v,lower))include(x-a,y-b,z-d);
    if(upper===-1||!sameSide(v,upper))include(x,y,z);
   }
  }
 }
 halo(x,y,z){
  const {chunks,bytes,base}=this.field,s=this.samples;
  for(let i=-1;i<=1;i++)for(let j=-1;j<=1;j++)for(let k=-1;k<=1;k++){
   const c=chunks.get(key(x+i,y+j,z+k)),from=c?.start??0,v=c?.constant??base;
   const dx=i<0?0:i===0?1:17,dy=j<0?0:j===0?1:17,dz=k<0?0:k===0?1:17;
   const sx=i<0?15:0,sy=j<0?15:0,sz=k<0?15:0;
   const width=i===0?16:1,height=j===0?16:1,depth=k===0?16:1;
   for(let a=0;a<width;a++)for(let b=0;b<height;b++){
    const start=(dx+a)*X+(dy+b)*Y+dz,read=from+(a+sx)*256+(b+sy)*16+sz;
    if(c?.bits){
     for(let n=0;n<depth;n++)s[start+n]=pageSample(bytes,c,read-from+n);
    }
    else if(depth===1)s[start]=from?bytes[read]:v;
    else if(!from)s.fill(v,start,start+16);
    else for(let n=0;n<16;n++)s[start+n]=bytes[read+n];
   }
  }
 }
 point(i,mat){
  const cached=this.index[i];
  if(cached>=0&&this.out.n[cached*4+3]===mat)return cached;
  const s=this.samples,d=this.d;
  let sign=0;
  for(let j=0;j<8;j++){d[j]=s[i+offsets[j]]&31;sign|=(d[j]>>4)<<j}
  let bits=masks[sign],x=0,y=0,z=0,n=0;
  while(bits){
   const e=(31-Math.clz32(bits&-bits))*3,a=edges[e],b=edges[e+1],axis=edges[e+2];
   const u=(ISO-d[a])/(d[b]-d[a]);
   x+=axis===0?u:a&1;y+=axis===1?u:(a>>1)&1;z+=axis===2?u:a>>2;
   bits&=bits-1;n++;
  }
  if(!n)throw Error('Voxel edge has no shared crossing');
  const nx=d[0]+d[2]+d[4]+d[6]-d[1]-d[3]-d[5]-d[7];
  const ny=d[0]+d[1]+d[4]+d[5]-d[2]-d[3]-d[6]-d[7];
  const nz=d[0]+d[1]+d[2]+d[3]-d[4]-d[5]-d[6]-d[7];
  const index=this.out.vertex(this.x+Math.floor(i/X)+x/n,this.y+Math.floor(i%X/Y)+y/n,
   this.z+i%Y+z/n,nx,ny,nz,mat);
  this.index[i]=index;return index;
 }
 edge(i,step,a,b){
  const v=this.samples[i],w=this.samples[i+step];
  if(sameSide(v,w))return;
  const forward=v&16,mat=(forward?v:w)>>5;
  const p=this.point(i,mat),q=this.point(i-a,mat),r=this.point(i-a-b,mat),s=this.point(i-b,mat);
  if(forward)this.out.quad(p,q,r,s);else this.out.quad(p,s,r,q);
 }
 build(group){
  this.out=new Batch();
  const pages=[];
  for(const {x,y,z} of group.chunks){
   const start=this.out.size;
   this.x=x*16-.5;this.y=y*16-.5;this.z=z*16-.5;
   this.halo(x,y,z);this.index.fill(-1);
   for(let a=1;a<=16;a++)for(let b=1;b<=16;b++){
    const start=a*X+b*Y+1;
    for(let i=start;i<start+16;i++){
     this.edge(i,X,Y,Z);this.edge(i,Y,Z,X);this.edge(i,Z,X,Y);
    }
   }
   if(this.out.size>start)pages.push(x*16,y*16,z*16,start,this.out.size-start);
  }
  const result=this.out.finish(this.field.world===1?null:pages);result.pages=new Int32Array(pages);this.out=null;return result;
 }
}
