import {VoxelField,VoxelMesher} from './voxel-data.js';

// The UI returns one credit per mounted batch of transferred buffers.
// Empty groups are consumed here without a round trip.
let mesher,queue;
function order(p){
 const d=g=>(g.x-p.x)**2+(g.y-p.y)**2+1.5*(g.z-p.z)**2;
 queue.sort((a,b)=>d(b)-d(a));
}
function send(){
 if(!mesher)return;
 let bytes=0;
 const batches=[],transfer=[];
 do{
  const next=queue.pop();
  if(!next)break;
  const {positions,surface,indices,pages}=mesher.build(next);
  if(!indices.length)continue;
  batches.push({positions,surface,indices,pages,x:next.x,y:next.y,z:next.z});
  transfer.push(positions.buffer,surface.buffer,indices.buffer,pages.buffer);
  bytes+=positions.byteLength+surface.byteLength+indices.byteLength;
 }while(bytes<1200000&&batches.length<20);
 const last=queue.length===0;
 self.postMessage({batches,last},transfer);
 if(last){mesher=null;self.close()}
}
self.onmessage=event=>{
 try{
  const m=event.data;
  if(m.start){
   mesher=new VoxelMesher(new VoxelField(m.buffer,m.world));
   queue=[...mesher.groups.values()];order(m.focus);
   self.postMessage({mask:mesher.materialMask,groups:queue.length});
   for(let i=0;i<4;i++)send();
  }else if(mesher){
   if(m.focus)order(m.focus);
   if(m.ready)send();
  }
 }catch(error){self.postMessage({error:String(error.message||error)});self.close()}
};
