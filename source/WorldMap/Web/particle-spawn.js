import {vector} from './particle-data.js';

const limit=32768,maximum=4*1024*1024;
const yieldTask=()=>new Promise(resolve=>setTimeout(resolve,0));

// Positions are mesh-local. Particle authoring files often contain a large
// node translation to put the editor reference next to the real geometry.
// Convert the mesh basis (X,Y,Z) to the game's X,-Z,Y in metres.
export async function surfaceTable(T,parts,extent,scale,current=()=>true){
 const a=new T.Vector3(),b=new T.Vector3(),c=new T.Vector3(),n=new T.Vector3(),u=new T.Vector3(),v=new T.Vector3();
 const weights=new T.Vector3(...scale);
 const triangles=parts.reduce((total,part)=>total+Math.floor(part.drawCount/3),0);
 if(!Number.isSafeInteger(triangles)||triangles<1||triangles>limit)throw Error('Unsupported particle emission triangle count');
 const rows=new Float32Array(triangles*12),area=new Float64Array(triangles);
 let sum=0,count=0,last=performance.now();
 for(const part of parts){
  const g=part.geometry,p=g.attributes.position,at=(vertex,out)=>{
   const i=g.index?g.index.getX(vertex):vertex;
   return out.set(p.getX(i)*extent[0]*.25,-p.getZ(i)*extent[1]*.25,p.getY(i)*extent[2]*.25);
  };
  const end=part.drawStart+part.drawCount;
  for(let j=part.drawStart;j+2<end;j+=3){
   if((j-part.drawStart)%1536===0&&performance.now()-last>=3){
    await yieldTask();if(!current())return null;last=performance.now();
   }
   at(j,a);at(j+1,b).sub(a);at(j+2,c).sub(a);
   const w=n.crossVectors(u.copy(b).multiply(weights),v.copy(c).multiply(weights)).length();
   if(!(w>1e-10&&Number.isFinite(w)))continue;
   area[count]=sum+=w;
   const i=count++*12;
   a.toArray(rows,i);b.toArray(rows,i+3);c.toArray(rows,i+6);
   n.normalize().divide(weights).toArray(rows,i+9);
  }
 }
 if(!count||!Number.isFinite(sum))throw Error('Invalid emission surface');
 return {rows,area,count,sum,bytes:rows.byteLength+area.byteLength};
}

export function sampleSurface(table,local,heading,rng){
 const {rows,area,count,sum}=table;
 const t=rng()*sum;
 let lo=0,hi=count-1;
 while(lo<hi){const mid=(lo+hi)>>1;if(area[mid]<=t)lo=mid+1;else hi=mid}
 const i=lo*12,u=Math.sqrt(rng()),v=rng()*u,w=u-v;
 local.x+=rows[i]+w*rows[i+3]+v*rows[i+6];
 local.y+=rows[i+1]+w*rows[i+4]+v*rows[i+7];
 local.z+=rows[i+2]+w*rows[i+5]+v*rows[i+8];
 if(heading)heading.fromArray(rows,i+9).normalize();
}

export class EmissionSurfaces{
 constructor(T,assets){this.T=T;this.assets=assets;this.bytes=0;this.cache=new Map()}
 async prepare(selected,current){
  for(const entry of selected){
   const e=entry.e;
   if(e.type!=='mesh')continue;
   const file=e.emission_mesh,sc=entry.p.scale||entry.p.Scale;
   const scale=[sc?.X??sc?.x,sc?.Y??sc?.y,sc?.Z??sc?.z].map(n=>Math.max(.001,Math.abs(n??1)));
   const extent=vector(e.emission_mesh_scale,[1,1,1]);
   const key=[file,...extent,...scale].join('|');
   let table=this.cache.get(key);
   if(!table){
    const owner={modelKeys:new Set(),textureKeys:new Set(),materialKeys:new Set()};
    try{
     const model=await this.assets.acquireModel({kind:'ASSET',model:file,modelSpace:'MESH_LOCAL',id:file,
      mesh:true,submeshes:[],modelFormat:'FBX'},owner);
     if(!current())return;
     table=await surfaceTable(this.T,model.parts,extent,scale,current);
     if(!table||!current())return;
    }finally{this.assets.releaseResources(owner,{immediate:true})}
    while(this.cache.size&&(this.bytes+table.bytes>maximum||this.cache.size>=24)){
     const oldest=this.cache.keys().next().value;
     this.bytes-=this.cache.get(oldest).bytes;this.cache.delete(oldest);
    }
    this.bytes+=table.bytes;this.cache.set(key,table);
   }
   entry.surface=table;
  }
 }
 clear(){this.cache.clear();this.bytes=0}
}
