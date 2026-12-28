import {LinearMipmapLinearFilter} from './vendor/three.module.min.js';
import {clusterAmbient} from './room-lights.js';
import {particleOrder,normalizeEmitter} from './particle-data.js';
import {FBXLoader} from './vendor/loaders/FBXLoader.js';
import {ColladaLoader} from './vendor/loaders/ColladaLoader.js';
import {TGALoader} from './vendor/loaders/TGALoader.js';
import {decodeOgreMesh} from './ogre-mesh.js';
import {decodeIdle} from './unit-idle-data.js';
import {decodeCharacter} from './character-data.js';

// Await several file requests concurrently, but keep all parser calls
// synchronous: FBXLoader has module-scoped parser state. CPU-only jobs can run
// whenever these requests yield; no raw file callbacks run on the renderer.
const fbx=new FBXLoader();fbx.loadTextures=false;
const tga=new TGALoader();
import {decodeTrueColor,keepNativePackets,compactInteriorImage,compactZeroGloss} from './tga-source.js';
// Dedicated workers do not provide DOMParser. Supply only the read-only XML
// tree operations used by the pinned Three COLLADA parser and composer.
// Unsupported syntax throws back to the browser loader. No DTD, external
// entities, network references or scripts are evaluated here.
class ModelNode{
 constructor(name,type=1,text=''){
  this.nodeName=name;this.nodeType=type;this.childNodes=[];this.props=Object.create(null);this.text=text;
 }
 getAttribute(k){return this.props[k]??null}
 hasAttribute(k){return this.props[k]!==undefined}
 setAttribute(k,v){this.props[k]=v}
 get textContent(){
  if(this.nodeType===3)return this.text;
  if(this.childNodes.length===1)return this.childNodes[0].textContent;
  let out='';for(const child of this.childNodes)out+=child.textContent;
  return out
 }
 getElementsByTagName(name,into=[]){
  for(const child of this.childNodes)if(child.nodeType===1){
   if(child.nodeName===name||name==='*')into.push(child);
   child.getElementsByTagName(name,into);
  }
  return into
 }
 querySelector(selector){
  const match=/^\[(sid|id)="([^"]+)"\]$/.exec(selector);
  if(!match)throw Error('Use native COLLADA selector');
  return this.getElementsByTagName('*').find(n=>n.getAttribute(match[1])===match[2])||null
 }
}
function unescapeXml(value){
 if(!value.includes('&'))return value;
 if(/&(?!(?:amp|lt|gt|apos|quot|#[0-9]+|#x[\da-fA-F]+);)/.test(value))throw Error('Unsupported XML entity');
 return value.replace(/&([^;]+);/g,(_,name)=>{
  if(name.startsWith('#'))return String.fromCodePoint(name[1]==='x'?parseInt(name.slice(2),16):Number(name.slice(1)));
  return {amp:'&',lt:'<',gt:'>',apos:"'",quot:'"'}[name]
 })
}
class ModelXmlParser{
 parseFromString(input){
  const text=input.replace(/\r\n?/g,'\n'),doc=new ModelNode('#document',9),stack=[doc];
  const open=/<([a-zA-Z_][\w.:-]*)/y,close=/<\/([a-zA-Z_][\w.:-]*)\s*>/y;
  const attr=/\s+([a-zA-Z_][\w.:-]*)\s*=\s*(?:"([^"<]*)"|'([^'<]*)')/y,end=/\s*(\/?)>/y;
  let i=0,nodes=0;
  while(i<text.length){
   const parent=stack[stack.length-1];
   if(text[i]!=='<'){
    let j=text.indexOf('<',i);if(j<0)j=text.length;
    const data=text.slice(i,j);
    if(parent===doc){if(data.trim())throw Error('Invalid COLLADA document')}
    else parent.childNodes.push(new ModelNode('#text',3,unescapeXml(data)));
    i=j;continue;
   }
   if(text.startsWith('<!--',i)||text.startsWith('<?',i)){
    const comment=text[i+1]==='!',token=comment?'-->':'?>',j=text.indexOf(token,i+(comment?4:2));
    if(j<0)throw Error('Truncated COLLADA metadata');
    i=j+token.length;continue;
   }
   if(text[i+1]==='/'){
    close.lastIndex=i;const match=close.exec(text);
    if(!match||parent===doc||match[1]!==parent.nodeName)throw Error('Invalid COLLADA closing tag');
    stack.pop();i=close.lastIndex;continue;
   }
   open.lastIndex=i;const match=open.exec(text);
   if(!match||stack.length>160||++nodes>500000)throw Error('Use native COLLADA parser');
   const node=new ModelNode(match[1]);i=open.lastIndex;
   for(;;){
    end.lastIndex=i;const done=end.exec(text);
    if(done){i=end.lastIndex;if(!done[1])stack.push(node);break}
    attr.lastIndex=i;const pair=attr.exec(text);
    if(!pair||node.hasAttribute(pair[1]))throw Error('Invalid COLLADA attribute');
    node.setAttribute(pair[1],unescapeXml((pair[2]??pair[3]).replace(/[\t\n]/g,' ')));
    i=attr.lastIndex;
   }
   parent.childNodes.push(node);
  }
  if(stack.length!==1||doc.childNodes.length!==1||doc.childNodes[0].nodeName!=='COLLADA')
   throw Error('Incomplete COLLADA document');
  return doc
 }
}
function decodeCollada(buffer,path){
 const text=new TextDecoder('utf-8',{fatal:true}).decode(buffer);
 // Three's parse and compose are synchronous. Never span a worker message
 // or await with the XML adapter installed.
 const native=globalThis.DOMParser;
 try{
  if(!native)globalThis.DOMParser=ModelXmlParser;
  const loader=new ColladaLoader();loader.loadTextures=false;
  return loader.parse(text,path).scene;
 }finally{
  if(!native)delete globalThis.DOMParser;
 }
}

let reservedBytes=0,bufferedBytes=0,peakBufferedBytes=0;const bodies=[];
function reserveBody(bytes,budget){return new Promise(resolve=>{bodies.push({bytes,budget,resolve});pumpBodies()})}
function pumpBodies(){
 while(bodies.length){
  const {bytes,budget,resolve}=bodies[0];if(reservedBytes&&reservedBytes+bytes>budget)return;
  bodies.shift();reservedBytes+=bytes;
  resolve(()=>{reservedBytes-=bytes;pumpBodies()});
 }
}
self.onmessage=async({data:{id,kind,url,payload,buffer:inputBuffer,bufferBudget=32*1024*1024}})=>{
 let release,heldBytes=0,fetchMs=0,fetchedBytes=0;
 try{
  if(kind==='room-lights'){
   const started=performance.now(),value=clusterAmbient(payload);
   self.postMessage({id,value,decodeMs:performance.now()-started},value?[value.data.buffer]:[]);return;
  }
  if(kind==='particle-order'||kind==='particle-normalize'){
   const started=performance.now(),value=kind==='particle-order'?particleOrder(payload):payload.map(normalizeEmitter);
   self.postMessage({id,value,decodeMs:performance.now()-started},kind==='particle-order'?[value.buffer]:value.map(e=>e.curve.buffer));return;
  }
  let buffer=inputBuffer;
  if(!buffer){
   const fetchStarted=performance.now(),response=await fetch(url);if(!response.ok)throw Error(`Asset request failed (${response.status})`);
   const header=response.headers.get('content-length'),length=header==null?NaN:Number(header);
   // Unknown lengths reserve the whole budget; one oversize file is allowed
   // through an otherwise empty gate, so it cannot deadlock the queue.
   release=await reserveBody(Number.isFinite(length)&&length>=0?Math.max(1,length):bufferBudget,bufferBudget);
   buffer=await response.arrayBuffer();heldBytes=buffer.byteLength;bufferedBytes+=heldBytes;peakBufferedBytes=Math.max(peakBufferedBytes,bufferedBytes);
   fetchMs=performance.now()-fetchStarted;fetchedBytes=buffer.byteLength;
  }
  const started=performance.now(),transfers=new Set();let value;
  const attribute=a=>{transfers.add(a.array.buffer);return {array:a.array,itemSize:a.itemSize,normalized:a.normalized,name:a.name,gpuType:a.gpuType}};
  if(kind==='unit-idle'){
   value=decodeIdle(buffer);transfers.add(buffer);
  }else if(kind==='character'){
   value=decodeCharacter(buffer);transfers.add(value.vertices.buffer);
  }else if(kind==='tga-canvas'){
   // Canvas atlases consume top-to-bottom pixels before the GPU flip.
   // Preserve the loader's row order and all four channels, including height.
   value=decodeTrueColor(new Uint8Array(buffer),false,true)||tga.parse(buffer);
   if(value.flipY&&value.minFilter===undefined)value.minFilter=LinearMipmapLinearFilter;
   transfers.add(value.data.buffer);
  }else if(kind==='tga'||kind==='tga-mask'||kind==='tga-gloss'){
   const header=new Uint8Array(buffer),mask=kind==='tga-mask';
   if(header.byteLength<18)throw Error('Incomplete TGA header');
   // Opaque ASG uses the authored G and B only. Keep all channels for
   // cutouts, alpha masks, normals, atlases and the general loader.
   value=decodeTrueColor(header,mask,false,kind==='tga-gloss');
   if(value){
    value.minFilter=LinearMipmapLinearFilter;
    if(!payload?.compactInterior){
     compactZeroGloss(value);
     if(keepNativePackets(value,header))transfers.add(buffer);
    }
   }else{
    // Toggle only this private response. Restore its header even on errors.
    header[17]^=0x20;
    try{value=tga.parse(buffer)}finally{header[17]^=0x20}
    value.flipY=false;value.nativeRows=true;
    if(mask){
     const pixels=value.data;
     for(let i=0;i<pixels.length;i+=4)pixels[i+1]=pixels[i];
     value.redMask=true;
    }
   }
   if(payload?.compactInterior)value=compactZeroGloss(compactInteriorImage(value,payload.srgb));
   transfers.add(value.data.buffer);
  }else if(kind==='ogre'){
   value=decodeOgreMesh(buffer);
   for(const part of value){for(const a of Object.values(part.attributes))transfers.add(a.array.buffer);if(part.index)transfers.add(part.index.array.buffer)}
  }else if(kind==='fbx'||kind==='dae'){
   const path=url.slice(0,url.lastIndexOf('/')+1);
   const group=kind==='dae'?decodeCollada(buffer,path):fbx.parse(buffer,path);
   group.updateMatrixWorld(true);value=[];
   group.traverse(child=>{
    if(!child.isMesh||!child.geometry)return;
    const g=child.geometry;
    // Exotic/interleaved inputs keep the established main-thread path.
    if(Object.values(g.attributes).some(a=>a.isInterleavedBufferAttribute))throw Error('Interleaved model requires the main loader');
    value.push({name:child.name,geometryName:g.name,matrix:child.matrixWorld.toArray(),
     materials:(Array.isArray(child.material)?child.material:[child.material]).map(m=>({name:m?.name||''})),
     attributes:Object.fromEntries(Object.entries(g.attributes).map(([k,a])=>[k,attribute(a)])),
     index:g.index?attribute(g.index):null,groups:g.groups,
     morphAttributes:Object.fromEntries(Object.entries(g.morphAttributes).map(([k,attrs])=>[k,attrs.map(attribute)])),morphTargetsRelative:g.morphTargetsRelative});
   });
  }else throw Error('Unknown asset decode kind');
  self.postMessage({id,value,decodeMs:performance.now()-started,fetchMs,fetchedBytes,peakBufferedBytes},[...transfers]);
 }catch(error){self.postMessage({id,error:error?.message||String(error),fetchMs,fetchedBytes,peakBufferedBytes})}
 finally{bufferedBytes-=heldBytes;release?.()}
};
