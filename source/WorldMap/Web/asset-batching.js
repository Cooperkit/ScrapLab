// A single FBX node can alternate between two opaque material slots for
// hundreds of short triangle ranges. Three sorts opaque draws by material
// before depth. Gather each slot in first-seen order, preserving that slot's
// original triangle order. Never move attribute data or cross node boundaries.
// Blended draws keep their independent range, sort centre and sidedness.
export function indexModelSurfaces(T,g,canJoin){
 const groups=g.groups,ix=g.index,position=g.getAttribute('position');
 if(!position||groups.length<3||Object.keys(g.morphAttributes||{}).length||
    ix&&(ix.isInterleavedBufferAttribute||ix.itemSize!==1||ix.normalized))return 0;
 const limit=ix?.count??position.count;
 if(limit>3*1024*1024)return 0;
 let end=0;
 const slots=new Map(),runs=[];
 for(const group of groups){
  const {start,count,materialIndex:id}=group;
  if(!Number.isSafeInteger(start)||!Number.isSafeInteger(count)||!Number.isSafeInteger(id)||
     id<0||start!==end||count<=0||count%3||start+count>limit)return 0;
  end+=count;
  if(!slots.has(id))slots.set(id,canJoin(id)?[]:null);
  const run=slots.get(id);
  if(run){if(!run.length)runs.push(run);run.push(group)}
  else runs.push([group]);
 }
 const saved=groups.length-runs.length;
 if(!saved||end!==limit)return 0;
 // Keep the full original vertex buffer and index precision. A new index
 // array is private to the cloned node. The loader's geometry remains intact.
 const array=position.count>=65535?new Uint32Array(end):new Uint16Array(end);
 let at=0;
 const mapped=[];
 for(const run of runs){
  const base=at;
  for(const g of run)for(let n=g.start;n<g.start+g.count;n++){
   const i=ix?ix.array[n]:n;
   if(!Number.isInteger(i)||i<0||i>=position.count)return 0;
   array[at++]=i;
  }
  mapped.push({start:base,count:at-base,materialIndex:run[0].materialIndex});
 }
 g.setIndex(new T.BufferAttribute(array,1));g.groups=mapped;
 return saved;
}

// Merge only consecutive compatible opaque ranges. Preserve triangle ordering
// and every raw attribute (including UV1/normal/vertex AO); never simplify.
export function batchModelParts(T,parts,visualFor){
 const output=[];let run=[],key=null;
 const flush=()=>{
  if(run.length<2){output.push(...run);run=[];return}
  const first=run[0],geometry=new T.BufferGeometry(),count=run.reduce((n,p)=>n+p.drawCount,0);
  for(const [name,source] of Object.entries(first.geometry.attributes)){
   const array=new source.array.constructor(count*source.itemSize);let dest=0;
   for(const part of run){const a=part.geometry.getAttribute(name),ix=part.geometry.index;
    for(let offset=part.drawStart;offset<part.drawStart+part.drawCount;offset++){
     const vertex=ix?ix.getX(offset):offset,start=vertex*a.itemSize;
     for(let c=0;c<a.itemSize;c++)array[dest++]=a.array[start+c];
    }
   }
   const attr=new T.BufferAttribute(array,source.itemSize,source.normalized);attr.gpuType=source.gpuType;geometry.setAttribute(name,attr);
  }
  geometry.computeBoundingBox();geometry.computeBoundingSphere();
  output.push({...first,geometry,view:geometry,drawStart:0,drawCount:count,bounds:{box:geometry.boundingBox,sphere:geometry.boundingSphere},batchedParts:run.reduce((n,p)=>n+(p.batchedParts||1),0)});run=[];
 };
 for(const original of parts){
  const visual=visualFor(original),part={...original,resolvedVisual:visual},g=part.geometry;
  const compatible=!visual?.hidden&&String(visual?.visualRole||'SURFACE').toUpperCase()!=='EFFECT_ONLY'&&String(visual?.renderMode||'OPAQUE').toUpperCase()==='OPAQUE'&&!Object.keys(g.morphAttributes||{}).length&&Object.values(g.attributes).every(a=>!a.isInterleavedBufferAttribute);
  const next=compatible?JSON.stringify([visual,!!part.projectedUv,Object.entries(g.attributes).map(([n,a])=>[n,a.itemSize,a.normalized,a.array.constructor.name,a.gpuType])]):null;
  if(!next||key!==next)flush();
  if(!next){output.push(part);key=null}else{run.push(part);key=next}
 }
 flush();return output;
}

// DECAL_BLEND and GLASS_BLEND on structures are transparent surfaces,
// separate from world-projected decals. Only adjacent draws in Three's final
// transparent list may be folded. Keep the two-sided decal order per mesh
// and the single pass over both faces of glass.
export function detailFaceMaterial(T,source) {
 const m=new T.MeshBasicMaterial({
  transparent:true,depthWrite:false,side:T.DoubleSide,forceSinglePass:true,
  alphaTest:source.alphaTest,map:source.map,opacity:source.opacity,
  polygonOffset:source.polygonOffset,polygonOffsetFactor:source.polygonOffsetFactor,polygonOffsetUnits:source.polygonOffsetUnits
 });
 m.customProgramCacheKey=()=>'scraplab-detail-order-v2';
 m.onBeforeCompile=shader=>{
  shader.vertexShader='flat out vec4 mapDetail;\n'+shader.vertexShader
   .replace('#include <color_vertex>','mapDetail = getBatchingColor(getIndirectIndex(gl_DrawID));');
  shader.fragmentShader='flat in vec4 mapDetail;\n'+shader.fragmentShader
   .replace('#include <color_fragment>',`
    if (mapDetail.w < 1.5 && ((mapDetail.w > 0.5) != gl_FrontFacing)) discard;
    diffuseColor.rgb *= mapDetail.rgb;
   `);
 };
 return m;
}

function compatibleDetail(T,item,identity) {
 const {material:m,object:o,geometry:g}=item;
 const mode=m.userData?.scraplabRenderMode;
 const glass=mode==='GLASS_BLEND'&&m.forceSinglePass&&m.alphaTest===0&&!m.polygonOffset;
 const decal=mode==='DECAL_BLEND'&&m.scraplabPasses&&!m.forceSinglePass&&m.alphaTest===.035&&
    m.polygonOffset&&m.polygonOffsetFactor===-2&&m.polygonOffsetUnits===-2;
 if(!(glass||decal)||!m.isMeshBasicMaterial||
    !o.userData.assetStaticPlacement||!o.userData.assetExact||!o.isInstancedMesh||o.instanceColor||
    o.morphTexture||m.clippingPlanes||m.stencilWrite||m.dithering||m.map?.isVideoTexture||
    o.matrixAutoUpdate||!o.matrixWorld.equals(identity)||item.group||o.layers.mask!==1||
    o.onBeforeRender!==T.Object3D.prototype.onBeforeRender||o.onAfterRender!==T.Object3D.prototype.onAfterRender||
    m.onBeforeRender!==T.Material.prototype.onBeforeRender||m.onBeforeCompile!==T.Material.prototype.onBeforeCompile||
    m.side!==T.DoubleSide||!m.transparent||!m.depthTest||m.depthWrite||
    !m.map||m.alphaMap||m.vertexColors||m.envMap||m.wireframe||
    m.blending!==T.NormalBlending||m.premultipliedAlpha||m.depthFunc!==T.LessEqualDepth||
    !m.toneMapped||!m.fog||!m.colorWrite||m.alphaHash||m.alphaToCoverage||
    m.lightMap||m.aoMap||m.specularMap||o.count<1||o.count>o.instanceMatrix.count)return false;
 const p=g.attributes.position,u=g.attributes.uv;
 return p?.itemSize===3&&u?.itemSize===2&&m.map.channel===0&&!p.isInterleavedBufferAttribute&&
  !u.isInterleavedBufferAttribute&&!p.normalized&&!u.normalized&&p.count===u.count&&
  (!g.index||(!g.index.isInterleavedBufferAttribute&&g.index.itemSize===1&&!g.index.normalized))&&
  p.array instanceof Float32Array&&u.array instanceof Float32Array&&!g.morphAttributes.position;
}

function indexRange(g) {
 return Math.min(g.drawRange.count,(g.index?.count??g.attributes.position.count)-g.drawRange.start);
}

// For a small drawRange the position and UV attributes can still be those
// of the entire building. Copy just the referenced records, once per distinct
// source version. Position and UV are the only attributes of this pass.
function detailGeometry(T,p,u,index,start,n){
 const part=new T.BufferGeometry();
 if(n>=p.count){
  part.setAttribute('position',p);part.setAttribute('uv',u);
  const a=index?index.array.subarray(start,start+n):new Uint32Array(n);
  if(!index)for(let j=0;j<n;j++)a[j]=start+j;
  part.setIndex(new T.BufferAttribute(a,1));return part;
 }
 const pos=new Float32Array(n*3),uv=new Float32Array(n*2),ix=new Uint32Array(n);
 for(let j=0;j<n;j++){
  const s=index?index.array[start+j]:start+j;
  if(!(s>=0&&s<p.count&&Number.isInteger(s)))return null;
  pos[j*3]=p.array[s*3];pos[j*3+1]=p.array[s*3+1];pos[j*3+2]=p.array[s*3+2];
  uv[j*2]=u.array[s*2];uv[j*2+1]=u.array[s*2+1];
  ix[j]=j;
 }
 part.setAttribute('position',new T.BufferAttribute(pos,3));
 part.setAttribute('uv',new T.BufferAttribute(uv,2));
 part.setIndex(new T.BufferAttribute(ix,1));
 return part;
}

// One append-only store of source ranges for the current prepared scene.
// Allow room for rounded texture allocations, 64 independent command lists
// and their staging arrays. Over-capacity runs always draw normally.
const detailBudget=5*1024*1024;
const maxCommands=4096,maxGroups=64,maxVertices=32768,maxIndices=98304;
function selectDetailCommands(renderer,scene,camera,geometry,material,group) {
 this._multiDrawStarts=group.starts;
 this._multiDrawCounts=group.counts;
 this._multiDrawCount=group.size;
 this._indirectTexture=group.order;
}
export class TransparentDetailDraws {
 constructor(T){
  this.T=T;this.identity=new T.Matrix4();this.matrix=new T.Matrix4();this.tint=new T.Vector4();
  this.groups=[];this.view=[];this.builds=0;this.saved=0;this.used=0;
 }
 begin(){
  const b=this.batch=new this.T.BatchedMesh(maxCommands,maxVertices,maxIndices);
  Object.defineProperty(b,'colorTexture',{get(){return this._colorsTexture}});
  this.original=b._indirectTexture;
  this.originalStarts=b._multiDrawStarts;this.originalCounts=b._multiDrawCounts;
  b.frustumCulled=b.perObjectFrustumCulled=b.sortObjects=b.matrixAutoUpdate=false;
  b.name='Ordered transparent detail';b.onBeforeRender=selectDetailCommands;
  this.geometry=new WeakMap();this.placements=new WeakMap();
  this.vertices=0;this.indices=0;this.commands=0;this.used=0;
  this.builds++;
 }
 dispose(){
  const b=this.batch;
  if(!b)return;
  b._indirectTexture=this.original;
  b._multiDrawStarts=this.originalStarts;b._multiDrawCounts=this.originalCounts;
  b.dispose();b.material.dispose();this.original=this.originalStarts=this.originalCounts=null;
  for(const {group,material,other}of this.groups){
   group.order.dispose();material.dispose();material.map=null;
   if(other){other.dispose();other.map=null}
  }
  this.groups.length=this.view.length=0;
  this.geometry=this.placements=this.batch=null;
 }
 pack(item){
  const {geometry:g,object:o,material:m}=item;
  const {position:p,uv:u}=g.attributes,index=g.index;
  let range=this.geometry.get(g);
  if(!range||p!==range.p||u!==range.u||index!==range.index||range.start!==g.drawRange.start||
     range.count!==g.drawRange.count||range.pv!==p.version||range.uv!==u.version||index?.version!==range.iv){
   const n=indexRange(g),start=g.drawRange.start;
   const vertices=Math.min(n,p.count);
   if(n<=0||n%3||!Number.isInteger(start)||start<0||n>maxIndices)return;
   if(this.vertices+vertices>maxVertices||this.indices+n>maxIndices)return;
   const part=detailGeometry(this.T,p,u,index,start,n);
   if(!part)return;
   const id=this.batch.addGeometry(part);
   const offset=this.batch.getGeometryRangeAt(id).start*this.batch.geometry.index.array.BYTES_PER_ELEMENT;
   range={p,u,index,start,count:g.drawRange.count,pv:p.version,uv:u.version,iv:index?.version,id,offset,n};
   this.geometry.set(g,range);this.vertices+=vertices;this.indices+=n;
  }
  let info=this.placements.get(o);
  const passes=m.forceSinglePass?1:2,count=o.count*passes;
  if(!info||info.range!==range||info.capacity<count||info.passes!==passes){
   if(this.commands+count>maxCommands)return;
   info={base:this.commands,capacity:count,range,passes};
   for(let j=0;j<count;j++)this.batch.addInstance(range.id);
   this.commands+=count;
   this.placements.set(o,info);
  }
  const c=m.color;
  if(o.instanceMatrix!==info.matrix||info.version!==o.instanceMatrix.version||info.n!==o.count||
     info.r!==c.r||info.g!==c.g||info.b!==c.b){
   info.n=o.count;info.matrix=o.instanceMatrix;info.version=o.instanceMatrix.version;
   info.r=c.r;info.g=c.g;info.b=c.b;
   let id=info.base;
   for(let front=0;front<passes;front++){
    this.tint.set(c.r,c.g,c.b,passes===1?2:front);
    for(let j=0;j<o.count;j++,id++){
     o.getMatrixAt(j,this.matrix);this.batch.setMatrixAt(id,this.matrix);
     this.batch.setColorAt(id,this.tint);
    }
   }
  }
  return info;
 }
 run(items,at,end){
  if(this.used===maxGroups)return;
  const source=items[at],T=this.T,m=source.material;
  if(!this.batch)this.begin();
  let item=this.groups[this.used];
  if(!item){
   // Each adjacent run keeps a small order texture. Three calls
   // onBeforeRender before binding each group's uniforms and dispatching
   // WEBGL_multi_draw. Only the order changes when a run splits.
   const group={start:0,count:Infinity,materialIndex:0,starts:new Int32Array(maxCommands),counts:new Int32Array(maxCommands),
    order:new T.DataTexture(new Uint32Array(maxCommands),64,64,T.RedIntegerFormat,T.UnsignedIntType)};
   item={id:this.batch.id,object:this.batch,group,material:detailFaceMaterial(T,m)};
   this.groups.push(item);
  }
  const g=item.group,a=g.order.image.data;
  let length=0,dirty=false;
  for(let i=at;i<end;i++){
   const info=this.pack(items[i]);
   if(!info||length+info.passes*info.n>maxCommands)return;
   for(let j=0;j<info.passes*info.n;j++,length++){
    const id=info.base+j;
    if(a[length]!==id){a[length]=id;dirty=true}
    g.starts[length]=info.range.offset;g.counts[length]=info.range.n;
   }
  }
  this.used++;
  if(dirty||!g.order.version)g.order.needsUpdate=true;
  g.size=length;item.geometry=this.batch.geometry;
  if(item.material.alphaTest!==m.alphaTest){
   const old=item.material;item.material=item.other||detailFaceMaterial(T,m);item.other=old;old.map=null;
  }
  item.material.map=m.map;item.material.opacity=m.opacity;
  item.groupOrder=source.groupOrder;item.renderOrder=source.renderOrder;item.z=source.z;
  return item;
 }
 fold(list,buffers,budget){
  const T=this.T,view=this.view;
  let write=0;
  this.saved=0;this.used=0;
  if(budget<detailBudget){this.dispose();return}
  for(let i=0;i<list.length;){
   const at=i++,leader=list[at],m=leader.material;
   if(!compatibleDetail(T,leader,this.identity)){view[write++]=leader;continue}
   while(i<list.length){
    const next=list[i];
    if(m.map!==next.material.map||m.opacity!==next.material.opacity||m.forceSinglePass!==next.material.forceSinglePass||
       next.groupOrder!==leader.groupOrder||next.renderOrder!==leader.renderOrder||
       !compatibleDetail(T,next,this.identity))break;
    i++;
   }
   const merged=i-at>=3&&this.run(list,at,i);
   if(!merged){for(let j=at;j<i;j++)view[write++]=list[j];continue}
   view[write++]=merged;this.saved+=(i-at)*(m.forceSinglePass?1:2)-1;
  }
  if(this.used)buffers.update(this.batch);
  for(let i=this.used;i<this.groups.length;i++)this.groups[i].material.map=null;
  // Keep the source render list intact until all allocations and uploads
  // have succeeded. Never keep a reference to a list entry across frames.
  if(this.used){
   for(let i=0;i<write;i++)list[i]=view[i];
   list.length=write;
  }
  view.length=0;
 }
}
