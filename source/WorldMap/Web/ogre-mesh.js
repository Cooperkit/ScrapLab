// Static installed Ogre 1.8 meshes. Layout reference: OGRECave/ogre,
// OgreMeshFileFormat.h and OgreHardwareVertexBuffer.h (v1.12.13).
// No materials, external paths, skeletons or animation are executed/imported.
export function decodeOgreMesh(buffer) {
 const view=new DataView(buffer);let cursor=0,little=true;
 const need=n=>{if(n<0||cursor+n>view.byteLength)throw Error('Truncated Ogre mesh');};
 const u8=()=>{need(1);return view.getUint8(cursor++);};
 const u16=()=>{need(2);const n=view.getUint16(cursor,little);cursor+=2;return n;};
 const u32=()=>{need(4);const n=view.getUint32(cursor,little);cursor+=4;return n;};
 const line=()=>{const start=cursor;while(u8()!==10)if(cursor-start>4096)throw Error('Ogre string exceeds limit');return new TextDecoder().decode(new Uint8Array(buffer,start,cursor-start-1)).replace(/\r$/,'');};
 const peek=()=>cursor+6<=view.byteLength?view.getUint16(cursor,little):-1;
 const chunk=()=>{const start=cursor,id=u16(),length=u32(),container=[0x3000,0x4000,0x5000,0x5100,0xA000].includes(id);if(length<6||(!container&&length>view.byteLength-start))throw Error('Invalid Ogre chunk length');return{id,end:start+length};};
 need(2);if(view.getUint16(0,true)===0x0010)little=false;
 if(u16()!==0x1000||line()!=='[MeshSerializer_v1.8]')throw Error('Unsupported Ogre mesh version');
 const identity=[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1],parts=[],names=new Map();let shared=null;
 function geometry(){
  if(chunk().id!==0x5000)throw Error('Missing Ogre geometry');
  const count=u32(),elements=[],buffers=new Map();if(!count||count>4000000)throw Error('Invalid Ogre vertex count');
  // Some installed exporters undercount *container* lengths. Consume known
  // children structurally; every leaf, stride and read remains file-bounded.
  while(peek()===0x5100||peek()===0x5200){
   const c=chunk();
   if(c.id===0x5100){while(peek()===0x5110){const e=chunk();elements.push({source:u16(),type:u16(),semantic:u16(),offset:u16(),index:u16()});if(cursor!==e.end)throw Error('Invalid Ogre vertex declaration');}}
   else {const source=u16(),stride=u16(),data=chunk();if(data.id!==0x5210||!stride||stride>256||data.end-cursor!==count*stride)throw Error('Invalid Ogre vertex buffer');buffers.set(source,{start:cursor,stride});cursor=data.end;}
  }
  const attributes={};
  for(const e of elements){
   const name=e.semantic===1?'position':e.semantic===4?'normal':e.semantic===7?(e.index===0?'uv':`uv${e.index}`):e.semantic===5?'color':null;
   if(!name)continue;
   const b=buffers.get(e.source),floats=e.type>=0&&e.type<=3?e.type+1:0,packed=[4,10,11].includes(e.type),size=floats||(packed?4:0);
   if(!b||!size||e.offset+size*(packed?1:4)>b.stride)throw Error('Unsupported Ogre vertex element');
   const itemSize=name==='color'?3:name.startsWith('uv')?2:3;if(size<itemSize)throw Error('Incomplete Ogre vertex element');
   const array=new Float32Array(count*itemSize);
   for(let i=0;i<count;i++)for(let axis=0;axis<itemSize;axis++){
    const at=b.start+i*b.stride+e.offset;
    let n=packed?((view.getUint32(at,little) >>> (e.type===10?16-axis*8:axis*8))&255)/255:view.getFloat32(at+axis*4,little);
    if(!Number.isFinite(n))throw Error('Non-finite Ogre vertex attribute');
    // Ogre stores texture V from the top; our FBX/TGA path uses bottom-origin UVs.
    if(name.startsWith('uv')&&axis===1)n=1-n;
    array[i*itemSize+axis]=n;
   }
   attributes[name]={array,itemSize,normalized:false};
  }
  if(!attributes.position)throw Error('Ogre mesh has no positions');return attributes;
 }
 function submesh(){
  chunk();const material=line(),usesShared=u8(),count=u32(),wide=u8();
  if(count>12000000||count%3)throw Error('Invalid Ogre triangle index count');
  need(count*(wide?4:2));const indices=new Uint32Array(count);for(let i=0;i<count;i++)indices[i]=wide?u32():u16();
  let attributes=null;
  while([0x5000,0x4010,0x4100,0x4200].includes(peek())){
   if(peek()===0x5000){attributes=geometry();continue;}
   const c=chunk();if(c.id===0x4010&&u16()!==4)throw Error('Unsupported Ogre primitive topology');cursor=c.end;
  }
  parts.push({attributes,usesShared,name:'',geometryName:'',materials:[{name:material}],matrix:identity.slice(),index:{array:indices,itemSize:1,normalized:false},groups:[],morphAttributes:{},morphTargetsRelative:false});
 }
 if(chunk().id!==0x3000)throw Error('Missing Ogre mesh');u8();
 while(cursor<view.byteLength){
  const id=peek();
  if(id===0x4000){submesh();continue;}
  if(id===0x5000){shared=geometry();continue;}
  if(id===0xA000){chunk();while(peek()===0xA100){const c=chunk(),index=u16();names.set(index,line());if(cursor!==c.end)throw Error('Invalid Ogre submesh name');}continue;}
  // Remaining chunks hold bounds, skeleton bindings, generated LODs, edges
  // and animation; none changes the static vertex stream/material ownership.
  const c=chunk();cursor=c.end;
 }
 if(!parts.length)throw Error('Ogre mesh contains no submeshes');
 for(let i=0;i<parts.length;i++){
  const p=parts[i];if(p.usesShared)p.attributes=shared;delete p.usesShared;
  if(!p.attributes?.position)throw Error('Missing Ogre shared geometry');
  const count=p.attributes.position.array.length/3;
  for(const index of p.index.array)if(index>=count)throw Error('Ogre index outside vertex buffer');
  p.name=p.geometryName=names.get(i)||`submesh-${i}`;
 }
 return parts;
}
