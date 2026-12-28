// Lossless worker snapshots. Source buffers are never transferred or detached.
// Projection uses only these attributes; final face owners/materials are resolved
// back to the original main-thread objects after the result returns.
const names=['position','uv','uv1','scraplabCloseCovered'];
const arrays={Float32Array,Float64Array,Uint8Array,Uint8ClampedArray,Int8Array,Uint16Array,Int16Array,Uint32Array,Int32Array};
export function geometryInputs(g){
 const result=[g.drawRange.start,g.drawRange.count,g.index,g.boundingBox?.min.x,g.boundingBox?.min.y,g.boundingBox?.min.z,g.boundingBox?.max.x,g.boundingBox?.max.y,g.boundingBox?.max.z];
 // Keep only the coverage revision in the final slot. An in-place revision
 // can reuse the worker's spatial index when every other input still matches.
 const coverage=g.attributes.scraplabCloseCovered;
 for(const a of [g.attributes.position,g.attributes.uv,g.attributes.uv1,g.index,coverage])
  result.push(a,a?.array||a?.data?.array,a?.count,a?.itemSize,a?.normalized,a?.offset,a?.data?.stride,a?.version??a?.data?.version);
 return result;
}
export const sameInputs=(a,b)=>a?.length===b.length&&a.every((v,i)=>v===b[i]);
export function coveragePatch(g,previous,inputs){
 const c=g.attributes.scraplabCloseCovered;
 if(!c||c.isInterleavedBufferAttribute||c.isFloat16BufferAttribute||c.itemSize!==1||
    previous.length!==inputs.length||previous.at(-1)===inputs.at(-1))return null;
 for(let i=0;i<inputs.length-1;i++)if(previous[i]!==inputs[i])return null;
 return copyAttribute(c);
}

// One transferable record per receiver instead of structured cloning four
// nested arrays per instance. All doubles are copied losslessly.
export function packReceivers(sources,geometryId,materialId){
 const result=new Float64Array(sources.length*40);
 let offset=0;
 for(const s of sources){
  result[offset]=geometryId(s.geometry);result[offset+1]=materialId(s.material);
  s.matrix.toArray(result,offset+2);s.inverse.toArray(result,offset+18);
  s.bounds.min.toArray(result,offset+34);s.bounds.max.toArray(result,offset+37);
  offset+=40;
 }
 return result;
}
export function unpackReceivers(T,packed,resolve,materials){
 const result=[];
 for(let i=0;i<packed.length;i+=40)result.push({
  geometry:resolve(packed[i]),material:materials[packed[i+1]],
  matrix:new T.Matrix4().fromArray(packed,i+2),inverse:new T.Matrix4().fromArray(packed,i+18),
  bounds:new T.Box3(new T.Vector3().fromArray(packed,i+34),new T.Vector3().fromArray(packed,i+37))
 });
 return result;
}

// Model parts can use hundreds of draw ranges into one source. Sharing the
// immutable transfer copy preserves each range's attributes and bounds.
// Never share buffers between messages, as postMessage detaches them.
function copyAttribute(a,copies=null){
 if(!a)return null;
 const existing=copies?.attributes.get(a);
 if(existing)return existing;
 let data,normalized=a.normalized;
 if(!a.isInterleavedBufferAttribute&&!a.isFloat16BufferAttribute&&arrays[a.array?.constructor.name])data=new a.array.constructor(a.array);
 else{data=new Float64Array(a.count*a.itemSize);normalized=false;const getters=['getX','getY','getZ','getW'];for(let i=0;i<a.count;i++)for(let c=0;c<a.itemSize;c++)data[i*a.itemSize+c]=a[getters[c]](i)}
 const output={array:data,itemSize:a.itemSize,normalized:!!normalized};
 if(copies){
  copies.attributes.set(a,output);
  copies.buffers.push(data.buffer);copies.bytes+=data.byteLength;
 }
 return output;
}
export function packGeometry(g,id,copies=null){
 const attributes={};for(const name of names)if(g.attributes[name])attributes[name]=copyAttribute(g.attributes[name],copies);
 return{id,attributes,index:copyAttribute(g.index,copies),start:g.drawRange.start,count:g.drawRange.count,bounds:g.boundingBox?[...g.boundingBox.min.toArray(),...g.boundingBox.max.toArray()]:null};
}
export function geometryBytes(g){return [...names.map(n=>g.attributes[n]),g.index].reduce((sum,a)=>sum+(a?(a.isInterleavedBufferAttribute||a.isFloat16BufferAttribute?a.count*a.itemSize*8:a.array.byteLength):0),0)}
export function unpackGeometry(T,data){
 const g=new T.BufferGeometry();for(const[name,a]of Object.entries(data.attributes))g.setAttribute(name,new T.BufferAttribute(a.array,a.itemSize,a.normalized));
 if(data.index)g.setIndex(new T.BufferAttribute(data.index.array,data.index.itemSize,data.index.normalized));g.setDrawRange(data.start,data.count);if(data.bounds)g.boundingBox=new T.Box3(new T.Vector3(...data.bounds.slice(0,3)),new T.Vector3(...data.bounds.slice(3)));else g.computeBoundingBox();return g;
}
// The worker can prove that both receiver channels contain identical floats,
// or that a complete projector uses just one exact RGBA. Compare bits before
// transfer. A single changed corner rules out the corresponding optimization.
const drawStreams=new WeakMap();
function sharedStreams(g){
 const {position,color,receiverUv,receiverMaskUv}=g.attributes;
 if(!(position?.count>=4096))return 0;
 const words=(a,size)=>!a?.normalized&&a?.itemSize===size&&a.count===position.count&&
    a.array instanceof Float32Array&&!a.isInterleavedBufferAttribute?
    new Uint32Array(a.array.buffer,a.array.byteOffset,size*a.count):null;
 const c=words(color,4),u=words(receiverUv,2),m=words(receiverMaskUv,2);
 let solid=!!c,same=!!(u&&m);
 if(c)for(let i=4;i<c.length;i++)if(c[i]!==c[i&3]){solid=false;break}
 if(same)for(let i=0;i<u.length;i++)if(u[i]!==m[i]){same=false;break}
 return (solid?1:0)|(same?2:0);
}
// Most wide projectors start with a large unmasked terrain range. Only the
// following triangles sample the receiving surface's UVs. Prove disjoint
// index ranges in the worker. Rebase just the short tail for WebGL, which
// has no base-vertex argument. Keep CPU indexes and all pick data intact.
function receiverTail(g,masks){
 const n=g.attributes.position?.count,index=g.index?.array,first=g.groups[0];
 if(n<32768||!index||g.groups.length<2||first.start!==0||first.count<3||
    first.count%3||first.count>=index.length||!masks[first.materialIndex]||
    masks[first.materialIndex].alphaTest>0)return;
 const offset=first.count,base=index[offset];
 if(base<n*.75||base>=n||index.length-offset>offset/2)return;
 for(let i=0;i<offset;i++)if(index[i]>=base)return;
 const rest=n-base<65535?new Uint16Array(index.length-offset):new Uint32Array(index.length-offset);
 for(let i=offset;i<index.length;i++){
  const id=index[i];
  if(id<base||id>=n)return;
  rest[i-offset]=id-base;
 }
 return {base,offset,rest};
}
function splitStreams(T,g,view,{base,offset,rest}){
 const part=(start,end,masked)=>{
  const b=view.isInstancedBufferGeometry?new T.InstancedBufferGeometry():new T.BufferGeometry();
  if(b.isInstancedBufferGeometry)b.instanceCount=1;
  b.boundingBox=g.boundingBox;b.boundingSphere=g.boundingSphere;
  const sliced=new Map();
  for(const [key,a]of Object.entries(view.attributes)){
   if(!masked&&(key==='receiverUv'||key==='receiverMaskUv'))continue;
   if(a.isInstancedBufferAttribute){b.setAttribute(key,a);continue}
   if(!sliced.has(a))sliced.set(a,new T.BufferAttribute(a.array.subarray(start*a.itemSize,end*a.itemSize),a.itemSize,a.normalized));
   b.setAttribute(key,sliced.get(a));
  }
  return b;
 };
 const front=part(0,base,false),tail=part(base,g.attributes.position.count,true);
 front.setIndex(new T.BufferAttribute(g.index.array.subarray(0,offset),1));
 tail.setIndex(new T.BufferAttribute(rest,1));
 return {front,tail,offset,full:front.groups,holder:{geometry:tail}};
}
// The groups can be coalesced after transfer. Keep their exact sequence and
// the original object's sort key. One extra group field selects WebGL storage.
function currentSplit(g,split){
 const {front,holder,offset}=split,groups=g.groups;
 front.groups=split.full;
 if(g.drawRange.start!==0||g.drawRange.count<g.index.count||
    groups.length<2||groups[0].count!==offset||groups[0].materialIndex!==0)return;
 let next=0;
 for(let i=0;i<groups.length;i++){
  const s=groups[i];
  if(s.start!==next||s.count%3||s.count<=0)return;
  next+=s.count;
  const start=i?s.start-offset:0;
  let d=front.groups[i];
  if(!d){
   d={start,count:s.count,materialIndex:s.materialIndex};
   if(i)d.scraplabReceiverRange=holder;
   front.groups.push(d);
  }else{d.start=start;d.count=s.count;d.materialIndex=s.materialIndex}
 }
 front.groups.length=groups.length;
 if(next===g.index.count)return front;
}
function prepareDrawStreams(T,g,flags,tail){
 if(!(flags||tail)||T.REVISION!=='185')return;
 const attrs=g.attributes,{color,receiverUv}=attrs;
 // Keep full CPU attributes and owner/index data for ray tests and export.
 // The render view aliases their buffers. One instance with an exact float4
 // color uses the same vertex shader and interpolation as repeated attributes.
 const view=flags&1?new T.InstancedBufferGeometry():new T.BufferGeometry();
 if(flags&1)view.instanceCount=1;
 view.index=g.index;view.groups=g.groups;view.drawRange=g.drawRange;
 view.boundingBox=g.boundingBox;view.boundingSphere=g.boundingSphere;
 view.attributes={...attrs};
 if(flags&1)view.attributes.color=new T.InstancedBufferAttribute(color.array.slice(0,4),4);
 if(flags&2)view.attributes.receiverMaskUv=receiverUv;
 const checks=Object.keys(attrs).map(key=>({key,a:attrs[key],data:attrs[key].array}));
 const split=tail&&splitStreams(T,g,view,tail);
 drawStreams.set(g,{view,checks,split});
 const dispose=()=>{
  g.removeEventListener('dispose',dispose);
  drawStreams.delete(g);view.dispose();split?.front.dispose();split?.tail.dispose();
 };
 g.addEventListener('dispose',dispose);
}
export function projectedDrawGeometry(g,allowSplit=false){
 const entry=drawStreams.get(g);
 if(!entry)return;
 const {view,checks}=entry;
 if(view.index!==g.index||g.index?.version||view.drawRange!==g.drawRange||
    view.boundingSphere!==g.boundingSphere||view.boundingBox!==g.boundingBox)return;
 for(const {key,a,data} of checks)if(g.attributes[key]!==a||a.version||a.array!==data)return;
 if(allowSplit&&entry.split){const front=currentSplit(g,entry.split);if(front)return front}
 view.groups=g.groups;
 return view;
}
export function packResult(result){
 if(!result)return null;
 const g=result.geometry,attributes={};for(const[name,a]of Object.entries(g.attributes))attributes[name]={array:a.array,itemSize:a.itemSize,normalized:a.normalized};
 const faces=g.userData.assetFacePlacements,owners=new Uint32Array(faces.length);
 for(let i=0;i<faces.length;i++)owners[i]=faces[i].workerOwner;
 const box=g.boundingBox,sphere=g.boundingSphere;
 const bounds=box&&sphere?[...box.min.toArray(),...box.max.toArray(),...sphere.center.toArray(),sphere.radius]:null;
 return{streams:sharedStreams(g),tail:receiverTail(g,result.masks),attributes,bounds,pages:pickPages.get(g)?.boxes,index:g.index?.array,groups:g.groups.map(v=>({...v})),owners,masks:result.masks.map(m=>m.workerMask)};
}
export function unpackResult(T,data,items,materials){
 if(!data)return null;const g=new T.BufferGeometry();
 for(const[name,a]of Object.entries(data.attributes))g.setAttribute(name,new T.BufferAttribute(a.array,a.itemSize,a.normalized));
 if(data.index)g.setIndex(new T.BufferAttribute(data.index,1));for(const group of data.groups)g.addGroup(group.start,group.count,group.materialIndex);
 // The worker already computed exact bounds after packing. Keep the sort key
 // and raycast sphere without two further full vertex scans on the UI thread.
 if(data.bounds?.length===10){
  const vec=offset=>new T.Vector3().fromArray(data.bounds,offset);
  g.boundingBox=new T.Box3(vec(0),vec(3));g.boundingSphere=new T.Sphere(vec(6),data.bounds[9]);
 }else{g.computeBoundingBox();g.computeBoundingSphere()}
 const owners=new Array(data.owners.length);for(let i=0;i<owners.length;i++)owners[i]=items[data.owners[i]];
 if(data.pages)indexProjectedFaces(g,data.pages);
 g.userData.assetFacePlacements=owners;g.userData.projectedTriangles=data.owners.length;
 prepareDrawStreams(T,g,data.streams,data.tail);
  return{geometry:g,masks:data.masks.map(i=>materials[i])};
}
export function transferBuffers(data){
 const found=new Set(),visit=v=>{if(ArrayBuffer.isView(v)){found.add(v.buffer);return}if(v&&typeof v==='object')for(const child of Object.values(v))visit(child)};visit(data);return [...found];
}

// Consecutive batches of 64 triangles. Build with the worker's final Float32
// positions. No index reorder, approximate picks or duplicate geometry. Native
// Mesh.raycast still performs its regular sphere, box and near/far checks.
const pageLength=3*64,pickPages=new WeakMap();
export function indexProjectedFaces(g,boxes=null){
 const index=g.index,position=g.attributes.position;
 if(!index||index.count<pageLength*4||index.count%3||position.itemSize!==3)return;
 const n=Math.ceil(index.count/pageLength)*6,ids=index.array,xyz=position.array;
 if(!boxes){
  boxes=new Float32Array(n);
  for(let i=0,k=0;i<index.count;k+=6){
   let x0=Infinity,y0=Infinity,z0=Infinity,x1=-Infinity,y1=-Infinity,z1=-Infinity;
   const end=Math.min(index.count,i+pageLength);
   for(;i<end;i++){
    const p=ids[i]*3,x=xyz[p],y=xyz[p+1],z=xyz[p+2];
    x0=Math.min(x0,x);y0=Math.min(y0,y);z0=Math.min(z0,z);
    x1=Math.max(x1,x);y1=Math.max(y1,y);z1=Math.max(z1,z);
   }
   if(!Number.isFinite(x0+y0+z0+x1+y1+z1))return;
   boxes[k]=x0;boxes[k+1]=y0;boxes[k+2]=z0;
   boxes[k+3]=x1;boxes[k+4]=y1;boxes[k+5]=z1;
  }
 }
 if(boxes instanceof Float32Array&&boxes.length===n)
  pickPages.set(g,{boxes,index,position,ids,xyz,iv:index.version,pv:position.version});
}

export function accelerateProjectedPicks(T,mesh){
 // r185 calls this hook with the already-transformed local ray. On a renderer
 // without that contract the untouched native implementation is sufficient.
 const raw=T.Mesh.prototype._computeIntersections;
 if(typeof raw!=='function'||raw.length!==3||mesh._computeIntersections!==raw)return;
 const box=new T.Box3();
 mesh._computeIntersections=function(caster,hits,ray){
  const g=this.geometry,p=pickPages.get(g),range=g.drawRange;
  if(!p||!ray?.intersectsBox||range.start!==0||range.count<p.index.count||
     p.index!==g.index||p.position!==g.attributes.position||p.xyz!==p.position.array||
     p.ids!==p.index.array||p.iv!==p.index.version||p.pv!==p.position.version||
     this.getVertexPosition!==T.Mesh.prototype.getVertexPosition||this.morphTargetInfluences)
   return raw.call(this,caster,hits,ray);
  // Projection groups are ordered and triangle aligned. Merge adjacent hit
  // pages and use the original indexed offsets so ties and face IDs survive.
  const boxes=p.boxes,limit=range.count;
  let begin=-1;
  try{
   for(let k=0,start=0;k<=boxes.length;k+=6,start+=pageLength){
    if(k<boxes.length){
     box.min.fromArray(boxes,k);box.max.fromArray(boxes,k+3);box.expandByScalar(.0001);
     if(ray.intersectsBox(box)){if(begin<0)begin=start;continue}
    }
    if(begin<0)continue;
    range.start=begin;range.count=Math.min(start,p.index.count)-begin;
    raw.call(this,caster,hits,ray);begin=-1;
   }
  }finally{range.start=0;range.count=limit}
 };
}
