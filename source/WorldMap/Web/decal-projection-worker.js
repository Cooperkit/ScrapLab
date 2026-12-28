import * as T from './vendor/three.module.min.js';
import {projectDecalGeometry} from './decals.js';
import {unpackReceivers,unpackGeometry,packResult,transferBuffers} from './decal-projection-data.js';

const cache=new Map();let active=null,bytes=0,sequence=0;
// This thread never draws the UI. Yield to cancellation messages without the
// nested setTimeout clamp that otherwise leaves the only projection lane idle.
const channel=new MessageChannel();let resume;
channel.port1.onmessage=()=>{const next=resume;resume=null;next?.()};
const yieldTask=()=>new Promise(resolve=>{resume=resolve;channel.port2.postMessage(null)});
const trim=(limit,protectedIds)=>{const evicted=[];if(bytes<=limit)return evicted;for(const[id,entry]of [...cache].sort((a,b)=>a[1].used-b[1].used)){if(bytes<=limit)break;if(protectedIds.has(id))continue;cache.delete(id);entry.geometry.dispose();bytes-=entry.bytes;evicted.push(id)}return evicted};
self.onmessage=async({data})=>{
 if(data.type==='cancel'){if(active?.id===data.id)active.cancelled=true;return}
 if(data.type!=='project'||active)return;
 const job=active={id:data.id,cancelled:false},start=performance.now();let result;
 try{
  for(const description of data.geometries){
   const old=cache.get(description.id);
   if(description.updateCoverage){
    const values=description.attributes.scraplabCloseCovered.array;
    const a=old?.geometry.attributes.scraplabCloseCovered;
    if(!a||values.length!==a.array.length||values.constructor!==a.array.constructor)throw Error('Invalid terrain coverage update');
    a.array=values;a.needsUpdate=true;
    continue;
   }
   if(old){old.geometry.dispose();bytes-=old.bytes}
   const geometry=unpackGeometry(T,description),size=[...Object.values(geometry.attributes),geometry.index].reduce((sum,a)=>sum+(a?.array.byteLength||0),0);
   cache.set(description.id,{geometry,bytes:size,used:++sequence});bytes+=size;
  }
  const required=new Set();
  const receivers=unpackReceivers(T,data.receivers,id=>{
   const entry=cache.get(id);if(!entry)throw Error('Projection geometry cache miss');
   required.add(id);entry.used=++sequence;return entry.geometry;
  },data.materials);
  const evicted=trim(data.byteLimit,required);
  T.ColorManagement.enabled=data.colorManagement.enabled;T.ColorManagement.workingColorSpace=data.colorManagement.workingColorSpace;
  result=await projectDecalGeometry(T,data.items,new Map(data.definitions),receivers,data.heightScale,()=>job.cancelled,{workMs:24,yieldTask});
  const packed=packResult(result);active=null;self.postMessage({id:job.id,result:packed,evicted,bytes,ms:performance.now()-start},transferBuffers(packed));
 }catch(error){active=null;self.postMessage({id:job.id,error:String(error?.stack||error)})}
 finally{result?.geometry.dispose()}
};
