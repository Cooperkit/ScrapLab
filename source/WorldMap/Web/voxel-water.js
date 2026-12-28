// Only the Overworld has both a height map and an edited voxel volume.
// Near the camera, scenery supplies the real water quads. Farther out it
// stops streaming, while baked water stays in the raster. An index of the
// exact same footprints keeps submerged faces out of that opaque view.
const bucket=(i,j)=>(i&127)+128*(j&127);
const inside=(r,x,y)=>{
 const dx=x-r[0],dy=y-r[1];
 return Math.abs(dx*r[3]+dy*r[4])<=r[5]&&Math.abs(dy*r[3]-dx*r[4])<=r[6];
};
export class VoxelWater {
 constructor(T,water){
  const lists=this.lists=new Map();
  let records=0;
  if(water.length>32768)throw Error('Too many voxel water volumes');
  for(const row of water){
   if(!Array.isArray(row)||row.length!==7||!row.every(Number.isFinite))throw Error('Invalid water volume');
   const r=Float32Array.from(row),[x,y,z,nx,ny,w,h]=r;
   if(Math.abs(x)>1e6||Math.abs(y)>1e6||Math.abs(z)>1e6||Math.abs(nx*nx+ny*ny-1)>.001||
      !(w>0&&h>0&&w<=256&&h<=256))throw Error('Invalid water dimensions');
   const rx=Math.abs(nx)*w+Math.abs(ny)*h+.005,ry=Math.abs(ny)*w+Math.abs(nx)*h+.005;
   for(let i=Math.floor((x-rx)/64);i<=Math.floor((x+rx)/64);i++){
    for(let j=Math.floor((y-ry)/64);j<=Math.floor((y+ry)/64);j++){
     const id=bucket(i,j);
     let list=lists.get(id);
     if(!list)lists.set(id,list=[]);
     list.push(r);
     if(++records>1000000)throw Error('Oversize water index');
    }
   }
  }
  // Collisions only add candidates. CPU and shader always test the exact
  // oriented rectangle. Addresses and counts are representable in float32.
  const height=Math.ceil((16384+records*2)/512),data=new Float32Array(512*height*4);
  let index=16384;
  for(const [id,list] of lists){
   data[id*4]=index;data[id*4+1]=list.length;
   for(const row of list){data.set(row,index*4);index+=2}
  }
  this.texture=new T.DataTexture(data,512,height,T.RGBAFormat,T.FloatType);
  this.texture.needsUpdate=true;
  this.enabled={value:true};
 }
 at(x,y){return this.lists.get(bucket(Math.floor(x/64),Math.floor(y/64)))}
 covers(point){
  if(!this.enabled.value)return false;
  const x=point.x,y=-point.z,items=this.at(x,y);
  if(items)for(const r of items)if(point.y<r[2]&&inside(r,x,y))return true;
  return false;
 }
 // A convex footprint containing the entire mesh bounds is a proof that
 // the draw is empty. A partial intersection uses per-fragment clipping.
 encloses({min:l,max:h}){
  const items=this.at(l.x,-l.z);
  if(items)for(const r of items)if(h.y<r[2]&&inside(r,l.x,-l.z)&&inside(r,l.x,-h.z)&&
    inside(r,h.x,-l.z)&&inside(r,h.x,-h.z))return true;
  return false;
 }
 dispose(){this.texture.dispose();this.lists.clear()}
}

export const WATER_CLIP=`
uniform highp sampler2D slWaterColumns;
uniform bool slBaked;
vec4 waterData(int i){
 return texelFetch(slWaterColumns,ivec2(i&511,i>>9),0);
}
bool belowWater(vec3 p){
 ivec2 cell=ivec2(floor(p.xy/64.0))&ivec2(127);
 vec2 span=waterData(cell.x+(cell.y<<7)).xy;
 int first=int(span.x);
 for(int i=0;i<int(span.y);i++){
  vec4 origin=waterData(first+i*2);
  if(p.z>=origin.z)continue;
  vec3 size=waterData(first+i*2+1).xyz;
  vec2 d=p.xy-origin.xy;
  if(abs(dot(d,vec2(origin.w,size.x)))<=size.y&&abs(dot(d,vec2(-size.x,origin.w)))<=size.z)return true;
 }
 return false;
}
`;

// A cut through solid rock exposes the back of rectangular fluid volumes.
// Sample the two adjacent slices at native metre centres, preserving both
// 5-bit densities. The linear sampler provides the other two axes. X and Y
// refer to the game world, independent of the quad's own rotation and scale.
export function poolMask(T,field,mesh,remaining=1048576){
 if(!field||!mesh.isInstancedMesh||!mesh.count||mesh.count>512)return null;
 const a=mesh.instanceMatrix.array,count=mesh.count,rows=[];
 let width=0,height=0;
 for(let i=0;i<count*16;i+=16){
  const x=a[i+12],y=-a[i+14],z=a[i+13]-.5;
  const w=(Math.abs(a[i])+Math.abs(a[i+4]))*.5,h=(Math.abs(a[i+2])+Math.abs(a[i+6]))*.5;
  if(![x,y,z,w,h].every(Number.isFinite)||Math.abs(a[i+1])+Math.abs(a[i+5])>.001)return null;
  const u=Math.floor(x-w-.5),v=Math.floor(y-h-.5),k=Math.floor(z);
  const cols=Math.ceil(x+w-.5)-u+1,lines=Math.ceil(y+h-.5)-v+1;
  rows.push({u,v,k,dz:z-k,cols,lines,offset:height});
  width=Math.max(width,cols);height+=lines;
  if(width>2048||height>2048||width*height>remaining)return null;
 }
 const bytes=new Uint8Array(width*height*2),origins=new Float32Array(count*3);
 let hasStone=false;
 for(let i=0;i<count;i++){
  const {u,v,k,dz,cols,lines,offset}=rows[i];
  origins.set([-u,offset-v,dz],i*3);
  for(let j=0;j<lines;j++){
   let p=(offset+j)*width*2;
   for(let x=u;x<u+cols;x++){
    const lo=field.raw(x,v+j,k)&31,hi=field.raw(x,v+j,k+1)&31;
    bytes[p++]=lo*8;bytes[p++]=hi*8;
    if(lo+(hi-lo)*dz>=15.5)hasStone=true;
   }
  }
 }
 if(!hasStone)return null;
 const image=new T.DataTexture(bytes,width,height,T.RGFormat,T.UnsignedByteType);
 image.minFilter=image.magFilter=T.LinearFilter;image.generateMipmaps=false;
 image.unpackAlignment=1;image.needsUpdate=true;
 mesh.geometry.setAttribute('slPoolOffset',new T.InstancedBufferAttribute(origins,3));
 return {image,width,height,size:width*height};
}

export const POOL_VERTEX=`
#ifdef SL_VOXEL_POOL
 attribute vec3 slPoolOffset;
 uniform vec2 slPoolScale;
 varying vec3 slPoolCoord;
#endif
`;
export const POOL_COORD=`
#ifdef SL_VOXEL_POOL
 slPoolCoord=vec3((world.xz*vec2(1.,-1.)+slPoolOffset.xy)*slPoolScale,slPoolOffset.z);
#endif
`;
export const POOL_FRAGMENT=`
#ifdef SL_VOXEL_POOL
 uniform highp sampler2D slPool;
 varying vec3 slPoolCoord;
#endif
`;
export const POOL_CLIP=`
#ifdef SL_VOXEL_POOL
 vec2 pair=texture2D(slPool,slPoolCoord.xy).rg;
 if(mix(pair.x,pair.y,slPoolCoord.z)>=124./255.)discard;
#endif
`;
